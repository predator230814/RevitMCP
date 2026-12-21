using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Addin.Assistant;

/// <summary>
/// Process-local generated-write outcomes waiting for the Assistant.
/// A notice is not an approval decision.
/// </summary>
internal sealed class ControlledWriteOutcomeLog
{
    private readonly object _gate = new();
    private readonly List<ControlledWriteOutcomeWire.ControlledWriteOutcomeNotice> _notices = [];
    private int _sequence;
    private int _generation;
    private int _sentSequence;

    public bool Record(string outcome, string? intentRef, string? documentId, string? summary)
    {
        var rank = ControlledWriteOutcomeWire.Rank(outcome);
        if (rank < 0
            || string.IsNullOrWhiteSpace(intentRef)
            || string.IsNullOrWhiteSpace(documentId))
        {
            return false;
        }

        var boundedIntent = intentRef.Length <= ControlledWriteOutcomeWire.MaxIdChars
            ? intentRef
            : intentRef[..ControlledWriteOutcomeWire.MaxIdChars];
        var boundedDocument = documentId.Length <= ControlledWriteOutcomeWire.MaxIdChars
            ? documentId
            : documentId[..ControlledWriteOutcomeWire.MaxIdChars];
        var boundedSummary = string.IsNullOrWhiteSpace(summary)
            ? null
            : summary.Length <= ControlledWriteOutcomeWire.MaxSummaryChars
                ? summary
                : summary[..ControlledWriteOutcomeWire.MaxSummaryChars];
        lock (_gate)
        {
            var existing = _notices.FindIndex(notice => string.Equals(notice.IntentRef, boundedIntent, StringComparison.Ordinal));
            if (existing >= 0 && (rank < ControlledWriteOutcomeWire.Rank(_notices[existing].Outcome)
                || outcome == "rejected" && _notices[existing].Outcome == "rejected"))
            {
                return false;
            }

            _sequence++;
            if (existing >= 0)
            {
                _notices.RemoveAt(existing);
            }

            _notices.Add(new ControlledWriteOutcomeWire.ControlledWriteOutcomeNotice(
                _sequence,
                outcome,
                boundedIntent,
                boundedDocument,
                boundedSummary));
            while (_notices.Count > ControlledWriteOutcomeWire.MaxNotices)
            {
                _notices.RemoveAt(0);
            }

            _generation++;
            return true;
        }
    }

    public bool TryTake(bool snapshot, out int generation, out int throughSequence, out string? payload)
    {
        lock (_gate)
        {
            generation = _generation;
            var batch = snapshot
                ? _notices.ToArray()
                : _notices.Where(notice => notice.Sequence > _sentSequence).ToArray();
            if (batch.Length == 0)
            {
                throughSequence = _sentSequence;
                payload = null;
                return false;
            }

            throughSequence = batch.Max(notice => notice.Sequence);
            payload = ControlledWriteOutcomeWire.Serialize(batch, snapshot);
            return true;
        }
    }

    public bool HasUnsent
    {
        get
        {
            lock (_gate)
            {
                return _notices.Any(notice => notice.Sequence > _sentSequence);
            }
        }
    }

    public void MarkSent(int generation, int throughSequence)
    {
        lock (_gate)
        {
            if (generation != _generation)
            {
                return;
            }

            if (throughSequence > _sentSequence)
            {
                _sentSequence = throughSequence;
            }
        }
    }
}
