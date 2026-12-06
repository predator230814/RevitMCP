using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Assistant;

/// <summary>
/// Assistant-process copy of add-in generated-write outcomes. Provider-neutral.
/// A notice is not approval and is not shown until the next person-started turn.
/// </summary>
internal sealed class AssistantWriteOutcomeLedger
{
    private readonly object _gate = new();
    private readonly string _instanceId;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private int _epoch = 1;
    private int _nextId = 1;

    public AssistantWriteOutcomeLedger(string instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("An exact instance_id is required.", nameof(instanceId));
        }

        _instanceId = instanceId;
    }

    public bool Accept(string? instanceId, string? payload)
    {
        if (!string.Equals(instanceId, _instanceId, StringComparison.Ordinal)
            || !ControlledWriteOutcomeWire.TryParse(payload, out var snapshot, out var notices))
        {
            return false;
        }

        lock (_gate)
        {
            if (snapshot)
            {
                _entries.Clear();
            }

            foreach (var notice in notices.OrderBy(item => item.Sequence))
            {
                Merge(notice);
            }
        }

        return true;
    }

    public void OnNewChat()
    {
        lock (_gate)
        {
            _epoch++;
            var terminal = _entries.Where(pair => pair.Value.Rank >= 50).Select(pair => pair.Key).ToArray();
            foreach (var key in terminal)
            {
                _entries.Remove(key);
            }

            foreach (var entry in _entries.Values)
            {
                entry.Epoch = _epoch;
                entry.Seen = false;
            }
        }
    }

    public void MarkCurrentUnseen()
    {
        lock (_gate)
        {
            foreach (var entry in _entries.Values)
            {
                if (entry.Epoch == _epoch)
                {
                    entry.Seen = false;
                }
            }
        }
    }

    public string? Peek(out SeenNotice[] delivered)
    {
        lock (_gate)
        {
            var pending = _entries.Values
                .Where(entry => entry.Epoch == _epoch && !entry.Seen)
                .OrderBy(entry => entry.Sequence)
                .ToArray();
            if (pending.Length == 0)
            {
                delivered = [];
                return null;
            }

            var text = AssistantWriteOutcomePrompt.Format(pending, out var included);
            delivered = pending.Take(included).Select(entry => new SeenNotice(entry.Id, entry.Sequence)).ToArray();
            return text;
        }
    }

    public void MarkSeen(IReadOnlyList<SeenNotice> delivered)
    {
        lock (_gate)
        {
            foreach (var notice in delivered)
            {
                var entry = _entries.Values.FirstOrDefault(item => item.Id == notice.Id);
                if (entry is not null && entry.Epoch == _epoch && entry.Sequence == notice.Sequence)
                {
                    entry.Seen = true;
                }
            }
        }
    }

    private void Merge(ControlledWriteOutcomeWire.ControlledWriteOutcomeNotice notice)
    {
        var rank = ControlledWriteOutcomeWire.Rank(notice.Outcome);
        if (_entries.TryGetValue(notice.IntentRef, out var existing))
        {
            if (notice.Sequence < existing.Sequence)
            {
                return;
            }

            if (notice.Sequence == existing.Sequence)
            {
                return;
            }

            if (rank < existing.Rank)
            {
                return;
            }

            existing.Sequence = notice.Sequence;
            existing.Outcome = notice.Outcome;
            existing.Rank = rank;
            existing.DocumentId = notice.DocumentId;
            existing.Summary = notice.Summary;
            existing.Epoch = _epoch;
            existing.Seen = false;
            return;
        }

        if (_entries.Count >= ControlledWriteOutcomeWire.MaxNotices)
        {
            var oldest = _entries.Values.OrderBy(entry => entry.Sequence).First();
            _entries.Remove(oldest.IntentRef);
        }

        _entries[notice.IntentRef] = new Entry
        {
            Id = _nextId++,
            Sequence = notice.Sequence,
            Outcome = notice.Outcome,
            Rank = rank,
            IntentRef = notice.IntentRef,
            DocumentId = notice.DocumentId,
            Summary = notice.Summary,
            Epoch = _epoch,
        };
    }

    internal readonly record struct SeenNotice(int Id, int Sequence);

    internal sealed class Entry
    {
        public int Id { get; init; }

        public int Sequence { get; set; }

        public string Outcome { get; set; } = "";

        public int Rank { get; set; }

        public string IntentRef { get; set; } = "";

        public string DocumentId { get; set; } = "";

        public string? Summary { get; set; }

        public int Epoch { get; set; }

        public bool Seen { get; set; }
    }
}
