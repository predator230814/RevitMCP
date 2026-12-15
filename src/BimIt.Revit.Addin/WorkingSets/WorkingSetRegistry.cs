using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.WorkingSets;

/// <summary>
/// Addin-owned immutable working sets (ADR-0038). Membership is identity strings. The lock covers purge, lookup,
/// publication, release, and document close. There is no list operation and no background sweeper.
/// </summary>
internal sealed class WorkingSetRegistry
{
    public const int MaxMembers = 10_000;

    public const int MaxSetsPerSessionDocument = 8;

    public const int MaxSets = 16;

    public const int MaxTombstones = 16;

    public const int MaxSessions = 16;

    public const int MaxClosedDocuments = 16;

    public const int MaxInFlight = 16;

    public static readonly TimeSpan IdleLifetime = TimeSpan.FromMinutes(30);

    public static WorkingSetRegistry Shared { get; } = new();

    private readonly object _gate = new();
    private readonly Dictionary<string, WorkingSetRecord> _sets = new(StringComparer.Ordinal);
    private readonly HashSet<string> _sessions = new(StringComparer.Ordinal);
    private readonly List<string> _tombstones = [];
    private readonly List<string> _closedDocuments = [];
    private readonly List<WorkingSetFlight> _flights = [];
    private long _epoch;
    private readonly Func<TimeSpan> _monotonic;
    private readonly Func<DateTimeOffset> _wall;
    private readonly Func<string> _newSetId;
    private bool _stopped;

    public WorkingSetRegistry()
        : this(DefaultMonotonic, static () => DateTimeOffset.UtcNow, DefaultSetId)
    {
    }

    internal WorkingSetRegistry(Func<TimeSpan> monotonic, Func<DateTimeOffset> wall, Func<string> newSetId)
    {
        ArgumentNullException.ThrowIfNull(monotonic);
        ArgumentNullException.ThrowIfNull(wall);
        ArgumentNullException.ThrowIfNull(newSetId);
        _monotonic = monotonic;
        _wall = wall;
        _newSetId = newSetId;
    }

    public static bool IsSessionToken(string? token)
    {
        return token is not null
            && token.Length == 64
            && token.All(static character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    public static bool IsSetId(string? setId)
    {
        return setId is not null
            && setId.Length == 68
            && setId.StartsWith("ws1.", StringComparison.Ordinal)
            && IsSessionToken(setId[4..]);
    }

    public WorkingSetRead Read(string? token, string? activeDocumentId, string? setId)
    {
        if (!IsSetId(setId) || !IsSessionToken(token))
        {
            return WorkingSetRead.Missing();
        }

        var admitted = token!;
        var id = setId!;
        lock (_gate)
        {
            if (_stopped || IsReleased_NoLock(admitted))
            {
                return WorkingSetRead.Missing();
            }

            _sets.TryGetValue(id, out var record);
            if (record is null || !string.Equals(record.Token, admitted, StringComparison.Ordinal))
            {
                PurgeExpired_NoLock(except: null);
                return WorkingSetRead.Missing();
            }

            if (!string.Equals(record.DocumentId, activeDocumentId, StringComparison.Ordinal))
            {
                PurgeExpired_NoLock(except: id);
                return WorkingSetRead.Mismatch(record);
            }

            if (IsExpired_NoLock(record))
            {
                _sets.Remove(id);
                PurgeExpired_NoLock(except: null);
                return WorkingSetRead.Expired(record);
            }

            PurgeExpired_NoLock(except: id);
            return WorkingSetRead.Present(Copy(record));
        }
    }

    public WorkingSetFinish Finish(
        string? token,
        string? activeDocumentId,
        string? sourceSetId,
        bool captureInvoked,
        IReadOnlyList<string>? hostMembers,
        IReadOnlyList<string>? linkedMembers,
        WorkingSetFlight? lease = null)
    {
        if (!IsSessionToken(token))
        {
            return WorkingSetFinish.Fail(WorkingSetCodes.NotFound);
        }

        var admitted = token!;
        if (string.IsNullOrWhiteSpace(sourceSetId))
        {
            sourceSetId = null;
        }

        lock (_gate)
        {
            if (_stopped || IsReleased_NoLock(admitted))
            {
                return WorkingSetFinish.Fail(WorkingSetCodes.NotFound);
            }

            if (lease is not null && (lease.Left || lease.Denied || !string.Equals(lease.Token, admitted, StringComparison.Ordinal)))
            {
                return WorkingSetFinish.Fail(WorkingSetCodes.NotFound);
            }

            if (lease?.DocumentClosed == true || IsClosed_NoLock(activeDocumentId))
            {
                return WorkingSetFinish.Fail(CSharpQueryDocumentClosed);
            }

            WorkingSetRecord? source = null;
            if (!string.IsNullOrEmpty(sourceSetId))
            {
                var read = ClassifyOwned_NoLock(admitted, activeDocumentId, sourceSetId);
                if (read.Code != Ok)
                {
                    return WorkingSetFinish.Fail(read.Code);
                }

                source = _sets[sourceSetId];
            }
            else if (!captureInvoked)
            {
                return WorkingSetFinish.Fail(WorkingSetCodes.NotBound);
            }

            WorkingSetRecord? inserted = null;
            if (captureInvoked)
            {
                PurgeExpired_NoLock(except: source?.SetId);
                var host = hostMembers ?? [];
                var linked = linkedMembers ?? [];
                var newSession = !_sessions.Contains(admitted);
                if (host.Count + linked.Count > MaxMembers
                    || CountLive_NoLock(admitted, activeDocumentId) >= MaxSetsPerSessionDocument
                    || CountLive_NoLock(null, null) >= MaxSets
                    || (newSession && _sessions.Count >= MaxSessions))
                {
                    return WorkingSetFinish.Fail(WorkingSetCodes.Capacity);
                }

                string? setId = null;
                for (var attempt = 0; attempt < 8; attempt++)
                {
                    var candidate = _newSetId();
                    if (IsSetId(candidate) && !_sets.ContainsKey(candidate))
                    {
                        setId = candidate;
                        break;
                    }
                }

                if (setId is null)
                {
                    return WorkingSetFinish.Fail(CSharpQueryExecutionFailed);
                }

                var now = _monotonic();
                inserted = new WorkingSetRecord(
                    setId,
                    admitted,
                    activeDocumentId ?? "",
                    host.ToArray(),
                    linked.ToArray(),
                    Digest(host, linked),
                    now,
                    _wall() + IdleLifetime);
                _sets.Add(setId, inserted);
                if (newSession)
                {
                    _sessions.Add(admitted);
                }
            }

            WorkingSetSourceSummary? renewed = null;
            if (source is not null && _sets.ContainsKey(source.SetId) && !IsExpired_NoLock(source))
            {
                source.Origin = _monotonic();
                source.ExpiresAt = _wall() + IdleLifetime;
                renewed = SummaryOf(source);
            }

            return new WorkingSetFinish(Ok, inserted is null ? null : CaptureOf(inserted), renewed);
        }
    }

    public void Release(string? token)
    {
        if (!IsSessionToken(token))
        {
            return;
        }

        var admitted = token!;
        lock (_gate)
        {
            if (_stopped)
            {
                return;
            }

            foreach (var id in _sets.Where(pair => string.Equals(pair.Value.Token, admitted, StringComparison.Ordinal)).Select(pair => pair.Key).ToArray())
            {
                _sets.Remove(id);
            }

            _sessions.Remove(admitted);
            foreach (var flight in _flights)
            {
                if (!flight.Left && string.Equals(flight.Token, admitted, StringComparison.Ordinal))
                {
                    flight.Denied = true;
                }
            }

            if (IsReleased_NoLock(admitted))
            {
                return;
            }

            _tombstones.Add(admitted);
            if (_tombstones.Count > MaxTombstones)
            {
                _epoch++;
                _tombstones.Clear();
            }
        }
    }

    public WorkingSetAdmission Enter(string? token, string? documentId)
    {
        if (!IsSessionToken(token))
        {
            return WorkingSetAdmission.Fail(WorkingSetCodes.NotFound);
        }

        var admitted = token!;
        lock (_gate)
        {
            if (_stopped || IsReleased_NoLock(admitted))
            {
                return WorkingSetAdmission.Fail(WorkingSetCodes.NotFound);
            }

            if (IsClosed_NoLock(documentId))
            {
                return WorkingSetAdmission.Fail(CSharpQueryDocumentClosed);
            }

            if (_flights.Count >= MaxInFlight)
            {
                return WorkingSetAdmission.Fail(WorkingSetCodes.Capacity);
            }

            var flight = new WorkingSetFlight(admitted, documentId);
            _flights.Add(flight);
            return WorkingSetAdmission.Ok(flight);
        }
    }

    public void Leave(WorkingSetFlight? flight)
    {
        if (flight is null || flight.Left)
        {
            return;
        }

        lock (_gate)
        {
            flight.Left = true;
            _flights.Remove(flight);
        }
    }

    public WorkingSetDocumentSuspension Detach(string documentId)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentId);
        lock (_gate)
        {
            var taken = _sets.Where(pair => string.Equals(pair.Value.DocumentId, documentId, StringComparison.Ordinal)).Select(pair => pair.Value).ToArray();
            foreach (var record in taken)
            {
                _sets.Remove(record.SetId);
            }

            return new WorkingSetDocumentSuspension(documentId, taken);
        }
    }

    public void Forget(string documentId, WorkingSetDocumentSuspension? suspension)
    {
        lock (_gate)
        {
            if (_stopped)
            {
                return;
            }

            var remaining = _sets.Where(pair => string.Equals(pair.Value.DocumentId, documentId, StringComparison.Ordinal)).Select(pair => pair.Key).ToArray();
            foreach (var id in remaining)
            {
                _sets.Remove(id);
            }

            foreach (var flight in _flights)
            {
                if (!flight.Left && string.Equals(flight.DocumentId, documentId, StringComparison.Ordinal))
                {
                    flight.DocumentClosed = true;
                }
            }

            RememberClosed_NoLock(documentId);
            if (suspension is not null)
            {
                suspension.Settled = true;
            }
        }
    }

    public void Restore(WorkingSetDocumentSuspension suspension)
    {
        ArgumentNullException.ThrowIfNull(suspension);
        lock (_gate)
        {
            if (_stopped || suspension.Settled)
            {
                return;
            }

            ForgetClosed_NoLock(suspension.DocumentId);
            foreach (var record in suspension.Records)
            {
                if (IsReleased_NoLock(record.Token) || _sets.ContainsKey(record.SetId) || _sets.Count >= MaxSets)
                {
                    continue;
                }

                var owned = CountStored_NoLock(record.Token, record.DocumentId);
                if (owned >= MaxSetsPerSessionDocument)
                {
                    continue;
                }

                if (!_sessions.Contains(record.Token))
                {
                    if (_sessions.Count >= MaxSessions)
                    {
                        continue;
                    }

                    _sessions.Add(record.Token);
                }

                _sets.Add(record.SetId, record);
            }

            suspension.Settled = true;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _stopped = true;
            foreach (var flight in _flights)
            {
                flight.Left = true;
                flight.Denied = true;
            }

            _sets.Clear();
            _sessions.Clear();
            _tombstones.Clear();
            _closedDocuments.Clear();
            _flights.Clear();
        }
    }

    internal long Epoch
    {
        get
        {
            lock (_gate)
            {
                return _epoch;
            }
        }
    }

    internal int ClosedDocumentCount
    {
        get
        {
            lock (_gate)
            {
                return _closedDocuments.Count;
            }
        }
    }

    internal int StoredSetCount
    {
        get
        {
            lock (_gate)
            {
                return _sets.Count;
            }
        }
    }

    internal int TombstoneCount
    {
        get
        {
            lock (_gate)
            {
                return _tombstones.Count;
            }
        }
    }

    internal bool IsReleased(string token)
    {
        lock (_gate)
        {
            return IsReleased_NoLock(token);
        }
    }

    private WorkingSetRead ClassifyOwned_NoLock(string token, string? activeDocumentId, string setId)
    {
        if (!IsSetId(setId))
        {
            return WorkingSetRead.Missing();
        }

        _sets.TryGetValue(setId, out var record);
        if (record is null || !string.Equals(record.Token, token, StringComparison.Ordinal))
        {
            return WorkingSetRead.Missing();
        }

        if (!string.Equals(record.DocumentId, activeDocumentId, StringComparison.Ordinal))
        {
            return WorkingSetRead.Mismatch(record);
        }

        if (IsExpired_NoLock(record))
        {
            _sets.Remove(setId);
            return WorkingSetRead.Expired(record);
        }

        return WorkingSetRead.Present(Copy(record));
    }

    private void PurgeExpired_NoLock(string? except)
    {
        var expired = _sets.Where(pair => !string.Equals(pair.Key, except, StringComparison.Ordinal) && IsExpired_NoLock(pair.Value)).Select(pair => pair.Key).ToArray();
        foreach (var id in expired)
        {
            _sets.Remove(id);
        }
    }

    private int CountLive_NoLock(string? token, string? documentId)
    {
        return _sets.Values.Count(record =>
            !IsExpired_NoLock(record)
            && (token is null || string.Equals(record.Token, token, StringComparison.Ordinal))
            && (documentId is null || string.Equals(record.DocumentId, documentId, StringComparison.Ordinal)));
    }

    private bool IsExpired_NoLock(WorkingSetRecord record)
    {
        return _monotonic() - record.Origin >= IdleLifetime;
    }

    private bool IsReleased_NoLock(string token)
    {
        if (_tombstones.Contains(token, StringComparer.Ordinal))
        {
            return true;
        }

        var epoch = WorkingSetTokens.EpochOf(token);
        return epoch > _epoch || (epoch < _epoch && !_sessions.Contains(token));
    }

    private bool IsClosed_NoLock(string? documentId)
    {
        if (documentId is null)
        {
            return false;
        }

        foreach (var id in _closedDocuments)
        {
            if (string.Equals(id, documentId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void RememberClosed_NoLock(string documentId)
    {
        ForgetClosed_NoLock(documentId);
        _closedDocuments.Add(documentId);
        while (_closedDocuments.Count > MaxClosedDocuments)
        {
            _closedDocuments.RemoveAt(0);
        }
    }

    private void ForgetClosed_NoLock(string documentId)
    {
        for (var index = 0; index < _closedDocuments.Count; index++)
        {
            if (string.Equals(_closedDocuments[index], documentId, StringComparison.Ordinal))
            {
                _closedDocuments.RemoveAt(index);
                return;
            }
        }
    }

    private int CountStored_NoLock(string token, string documentId)
    {
        return _sets.Values.Count(record =>
            string.Equals(record.Token, token, StringComparison.Ordinal)
            && string.Equals(record.DocumentId, documentId, StringComparison.Ordinal));
    }

    private static WorkingSetRecord Copy(WorkingSetRecord record)
    {
        return new WorkingSetRecord(
            record.SetId,
            record.Token,
            record.DocumentId,
            record.HostMembers.ToArray(),
            record.LinkedMembers.ToArray(),
            record.Digest,
            record.Origin,
            record.ExpiresAt);
    }

    private static WorkingSetCaptureSummary CaptureOf(WorkingSetRecord record)
    {
        return new WorkingSetCaptureSummary
        {
            SetId = record.SetId,
            MemberCount = record.HostMembers.Length + record.LinkedMembers.Length,
            HostCount = record.HostMembers.Length,
            LinkedCount = record.LinkedMembers.Length,
            ExpiresAt = Format(record.ExpiresAt),
            MembershipSha256 = record.Digest
        };
    }

    private static WorkingSetSourceSummary SummaryOf(WorkingSetRecord record)
    {
        return new WorkingSetSourceSummary
        {
            MemberCount = record.HostMembers.Length + record.LinkedMembers.Length,
            HostCount = record.HostMembers.Length,
            LinkedCount = record.LinkedMembers.Length,
            MembershipSha256 = record.Digest,
            ExpiresAt = Format(record.ExpiresAt)
        };
    }

    internal static string Digest(IReadOnlyList<string> host, IReadOnlyList<string> linked)
    {
        var ordered = host.Concat(linked).OrderBy(static value => value, StringComparer.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(string.Join('\n', ordered));
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    internal static string Format(DateTimeOffset deadline)
    {
        return deadline.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
    }

    private static TimeSpan DefaultMonotonic()
    {
        return TimeSpan.FromTicks(Environment.TickCount64 * TimeSpan.TicksPerMillisecond);
    }

    private static string DefaultSetId()
    {
        return "ws1." + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    }

    private const string CSharpQueryDocumentClosed = "CSHARP_QUERY_DOCUMENT_NOT_READY";

    private const string CSharpQueryExecutionFailed = "CSHARP_QUERY_EXECUTION_FAILED";

    internal const string Ok = "ok";
}

internal sealed class WorkingSetRecord
{
    public WorkingSetRecord(
        string setId,
        string token,
        string documentId,
        string[] hostMembers,
        string[] linkedMembers,
        string digest,
        TimeSpan origin,
        DateTimeOffset expiresAt)
    {
        SetId = setId;
        Token = token;
        DocumentId = documentId;
        HostMembers = hostMembers;
        LinkedMembers = linkedMembers;
        Digest = digest;
        Origin = origin;
        ExpiresAt = expiresAt;
    }

    public string SetId { get; }

    public string Token { get; }

    public string DocumentId { get; }

    public string[] HostMembers { get; }

    public string[] LinkedMembers { get; }

    public string Digest { get; }

    public TimeSpan Origin { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}

internal sealed class WorkingSetDocumentSuspension
{
    public WorkingSetDocumentSuspension(string documentId, IReadOnlyList<WorkingSetRecord> records)
    {
        DocumentId = documentId;
        Records = records;
    }

    public string DocumentId { get; }

    public IReadOnlyList<WorkingSetRecord> Records { get; }

    public bool Settled { get; set; }
}

internal sealed class WorkingSetFlight
{
    public WorkingSetFlight(string token, string? documentId)
    {
        Token = token;
        DocumentId = documentId;
    }

    public string Token { get; }

    public string? DocumentId { get; }

    public bool Denied { get; set; }

    public bool DocumentClosed { get; set; }

    public bool Left { get; set; }
}

internal readonly record struct WorkingSetAdmission(bool Accepted, string Code, WorkingSetFlight? Flight)
{
    public static WorkingSetAdmission Ok(WorkingSetFlight flight) => new(true, WorkingSetRegistry.Ok, flight);

    public static WorkingSetAdmission Fail(string code) => new(false, code, null);
}

internal readonly record struct WorkingSetRead(
    string Code,
    string[] HostMembers,
    string[] LinkedMembers,
    string? Digest,
    DateTimeOffset? ExpiresAt)
{
    public bool Found => Code == WorkingSetRegistry.Ok;

    public static WorkingSetRead Missing() => new(WorkingSetCodes.NotFound, [], [], null, null);

    public static WorkingSetRead Expired(WorkingSetRecord record) => new(WorkingSetCodes.Expired, [], [], record.Digest, record.ExpiresAt);

    public static WorkingSetRead Mismatch(WorkingSetRecord record) => new(WorkingSetCodes.DocumentMismatch, record.HostMembers, record.LinkedMembers, record.Digest, record.ExpiresAt);

    public static WorkingSetRead Present(WorkingSetRecord record) => new(WorkingSetRegistry.Ok, record.HostMembers, record.LinkedMembers, record.Digest, record.ExpiresAt);
}

internal readonly record struct WorkingSetFinish(string Code, WorkingSetCaptureSummary? WorkingSet, WorkingSetSourceSummary? SourceSet)
{
    public bool Succeeded => Code == WorkingSetRegistry.Ok;

    public static WorkingSetFinish Fail(string code) => new(code, null, null);
}
