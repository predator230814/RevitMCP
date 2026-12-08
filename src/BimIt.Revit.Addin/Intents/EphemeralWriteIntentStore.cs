using System.Security.Cryptography;

namespace BimIt.Revit.Addin.Intents;

internal enum IntentStoreCreateStatus
{
    Created,
    CapacityReached,
    Rejected
}

internal readonly record struct IntentCreateResult(
    IntentStoreCreateStatus Status,
    string? IntentRef,
    string? IntentFingerprint,
    DateTimeOffset? ExpiresAt);

internal sealed class EphemeralWriteIntentStore
{
    internal const int LiveCapacity = 64;
    internal const int MaxRandomDraws = 8;
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>Generated-write fingerprint schema. 3 covers the ADR-0033 linked context digest (schema 2) and write policy 7.</summary>
    internal const int GeneratedCSharpWriteFingerprintSchemaVersion = 3;

    private readonly object _gate = new();
    private readonly Dictionary<string, StoredIntent> _entries = new(StringComparer.Ordinal);
    private readonly TimeProvider _clock;
    private readonly Func<byte[]> _randomBytes;
    private bool _closed;

    public EphemeralWriteIntentStore(TimeProvider? clock = null, Func<byte[]>? randomBytes = null)
    {
        _clock = clock ?? TimeProvider.System;
        _randomBytes = randomBytes ?? (() => RandomNumberGenerator.GetBytes(32));
    }

    public IntentCreateResult TryCreate(IntentDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (!IntentCanonicalEncoder.TryEncode(
                draft,
                out var instanceId,
                out var documentId,
                out var items,
                out _,
                out var fingerprint))
        {
            return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
        }

        lock (_gate)
        {
            if (_closed || _clock.TimestampFrequency <= 0)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            PurgeExpiredCore();
            if (_entries.Count >= LiveCapacity)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.CapacityReached, null, null, null);
            }

            if (!TryAllocateRef(out var intentRef))
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            var createdAt = _clock.GetUtcNow();
            var expiresAt = createdAt + Lifetime;
            var entry = new IntentEntry(
                intentRef,
                fingerprint,
                IntentCanonicalEncoder.SchemaVersion,
                createdAt,
                expiresAt,
                instanceId,
                documentId,
                items);
            var binding = new ControlledWriteIntentBinding(
                intentRef,
                fingerprint,
                ControlledWriteIntentKind.ParameterUpdates,
                IntentCanonicalEncoder.SchemaVersion,
                createdAt,
                expiresAt,
                instanceId,
                documentId,
                items.Count);
            _entries.Add(intentRef, new StoredIntent(
                new ControlledWriteIntent(binding, entry, null),
                _clock.GetTimestamp()));
            return new IntentCreateResult(IntentStoreCreateStatus.Created, intentRef, fingerprint, expiresAt);
        }
    }

    public IntentCreateResult TryCreateMep(string instanceId, string documentId, MepDevicePlacementIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (!MepDevicePlacementCanonicalEncoder.TryEncode(instanceId, documentId, intent, out _, out var fingerprint))
        {
            return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
        }

        lock (_gate)
        {
            if (_closed || _clock.TimestampFrequency <= 0)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            PurgeExpiredCore();
            if (_entries.Count >= LiveCapacity)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.CapacityReached, null, null, null);
            }

            if (!TryAllocateRef(out var intentRef))
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            var createdAt = _clock.GetUtcNow();
            var expiresAt = createdAt + Lifetime;
            var binding = new ControlledWriteIntentBinding(
                intentRef,
                fingerprint,
                ControlledWriteIntentKind.MepDevicePlacements,
                MepDevicePlacementCanonicalEncoder.SchemaVersion,
                createdAt,
                expiresAt,
                instanceId,
                documentId,
                intent.Items.Count);
            _entries.Add(intentRef, new StoredIntent(
                new ControlledWriteIntent(binding, null, intent),
                _clock.GetTimestamp()));
            return new IntentCreateResult(IntentStoreCreateStatus.Created, intentRef, fingerprint, expiresAt);
        }
    }

    public IntentCreateResult TryCreatePattern(string instanceId, string documentId, PatternMepPlacementIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (!PatternMepPlacementCanonicalEncoder.TryEncode(instanceId, documentId, intent, out _, out var fingerprint))
        {
            return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
        }

        lock (_gate)
        {
            if (_closed || _clock.TimestampFrequency <= 0)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            PurgeExpiredCore();
            if (_entries.Count >= LiveCapacity)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.CapacityReached, null, null, null);
            }

            if (!TryAllocateRef(out var intentRef))
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            var createdAt = _clock.GetUtcNow();
            var expiresAt = createdAt + Lifetime;
            var binding = new ControlledWriteIntentBinding(
                intentRef,
                fingerprint,
                ControlledWriteIntentKind.MepDevicePlacements,
                PatternMepPlacementCanonicalEncoder.SchemaVersion,
                createdAt,
                expiresAt,
                instanceId,
                documentId,
                intent.Items.Count);
            _entries.Add(intentRef, new StoredIntent(
                new ControlledWriteIntent(binding, null, null, intent),
                _clock.GetTimestamp()));
            return new IntentCreateResult(IntentStoreCreateStatus.Created, intentRef, fingerprint, expiresAt);
        }
    }

    public IntentCreateResult TryCreateGeneratedCSharpWrite(string instanceId, string documentId, GeneratedCSharpWriteIntent intent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.AssemblyBytes is null
            || intent.AssemblyBytes.Length == 0
            || intent.Lines is null
            || intent.Lines.Count == 0
            || intent.Preview is null
            || !intent.Preview.RolledBack
            || intent.Context is null
            || !string.Equals(intent.Context.DocumentId, documentId, StringComparison.Ordinal))
        {
            return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
        }

        // Schema 3 (ADR-0033) binds the frozen execution context digest, including linked pairs.
        // Approval snapshots carry this fingerprint, so a different selection, view, link, source or transform
        // is a different approval. The formula is unchanged from schema 2.
        var fingerprint = IntentCanonicalEncoder.ToLowerHex(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(
                documentId + "\n" + intent.SourceSha256 + "\n" + intent.PolicyVersion + "\n" + intent.ChangeGeneration
                + "\n" + intent.Context.Digest)));
        lock (_gate)
        {
            if (_closed || _clock.TimestampFrequency <= 0)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            PurgeExpiredCore();
            if (_entries.Count >= LiveCapacity)
            {
                return new IntentCreateResult(IntentStoreCreateStatus.CapacityReached, null, null, null);
            }

            if (!TryAllocateRef(out var intentRef))
            {
                return new IntentCreateResult(IntentStoreCreateStatus.Rejected, null, null, null);
            }

            var createdAt = _clock.GetUtcNow();
            var expiresAt = createdAt + Lifetime;
            var binding = new ControlledWriteIntentBinding(
                intentRef,
                fingerprint,
                ControlledWriteIntentKind.GeneratedCSharpWrite,
                GeneratedCSharpWriteFingerprintSchemaVersion,
                createdAt,
                expiresAt,
                instanceId,
                documentId,
                intent.Lines.Count);
            _entries.Add(intentRef, new StoredIntent(
                new ControlledWriteIntent(binding, null, null, null, intent),
                _clock.GetTimestamp()));
            return new IntentCreateResult(IntentStoreCreateStatus.Created, intentRef, fingerprint, expiresAt);
        }
    }

    public bool TryGet(string intentRef, out IntentEntry? entry)
    {
        entry = null;
        if (!TryGetControlled(intentRef, out var stored) || stored?.ParameterUpdates is null)
        {
            return false;
        }

        entry = stored.ParameterUpdates;
        return true;
    }

    public bool TryGetControlled(string intentRef, out ControlledWriteIntent? intent)
    {
        intent = null;
        if (intentRef is null)
        {
            return false;
        }

        lock (_gate)
        {
            if (!_entries.TryGetValue(intentRef, out var stored) || IsExpired(stored.MonotonicOrigin))
            {
                return false;
            }

            intent = stored.Intent;
            return true;
        }
    }

    public int ForgetDocument(string documentId)
    {
        ArgumentNullException.ThrowIfNull(documentId);
        lock (_gate)
        {
            var removed = new List<string>();
            foreach (var pair in _entries)
            {
                if (string.Equals(pair.Value.Intent.Binding.DocumentId, documentId, StringComparison.Ordinal))
                {
                    removed.Add(pair.Key);
                }
            }

            foreach (var key in removed)
            {
                _entries.Remove(key);
            }

            return removed.Count;
        }
    }

    public int PurgeExpired()
    {
        lock (_gate)
        {
            return PurgeExpiredCore();
        }
    }

    public int Clear()
    {
        lock (_gate)
        {
            var removed = _entries.Count;
            _entries.Clear();
            _closed = true;
            return removed;
        }
    }

    private int PurgeExpiredCore()
    {
        var removed = new List<string>();
        foreach (var pair in _entries)
        {
            if (IsExpired(pair.Value.MonotonicOrigin))
            {
                removed.Add(pair.Key);
            }
        }

        foreach (var key in removed)
        {
            _entries.Remove(key);
        }

        return removed.Count;
    }

    private bool TryAllocateRef(out string intentRef)
    {
        intentRef = string.Empty;
        for (var draw = 0; draw < MaxRandomDraws; draw++)
        {
            var bytes = _randomBytes();
            if (bytes is null || bytes.Length != 32)
            {
                continue;
            }

            var candidate = IntentCanonicalEncoder.ToLowerHex(bytes);
            if (!_entries.ContainsKey(candidate))
            {
                intentRef = candidate;
                return true;
            }
        }

        return false;
    }

    private bool IsExpired(long origin)
    {
        var now = _clock.GetTimestamp();
        if (now < origin)
        {
            return false;
        }

        var frequency = _clock.TimestampFrequency;
        if (frequency <= 0)
        {
            return true;
        }

        try
        {
            long elapsedTicks;
            checked
            {
                elapsedTicks = (now - origin) * TimeSpan.TicksPerSecond / frequency;
            }

            return elapsedTicks >= Lifetime.Ticks;
        }
        catch (OverflowException)
        {
            return true;
        }
    }

    private sealed class StoredIntent
    {
        public StoredIntent(ControlledWriteIntent intent, long monotonicOrigin)
        {
            Intent = intent;
            MonotonicOrigin = monotonicOrigin;
        }

        public ControlledWriteIntent Intent { get; }

        public long MonotonicOrigin { get; }
    }
}
