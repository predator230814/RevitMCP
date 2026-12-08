using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.Inspection;

/// <summary>
/// CAP-0010 / ADR-0032: shapes the <c>linked</c> block. Pure, so the counting and truncation rules are unit-tested
/// without Revit. Host counts are passed in unchanged and never modified.
/// </summary>
internal static class LinkedSelectionShaper
{
    public static LinkedSelectionInfo Shape(int hostSelectedCount, LinkedSelectionReadout readout, int limit)
    {
        ArgumentNullException.ThrowIfNull(readout);

        // The readout is already unique and ordinal-sorted. Shape again so the rule lives in one place.
        var shaped = GetSelectionShaper.Shape(readout.WholeRefs, limit);
        var hostPresent = hostSelectedCount > 0 || readout.HostSubelementCount > 0;
        var linkedPresent = readout.HasLinkedContent;
        var kind = (hostPresent, linkedPresent) switch
        {
            (true, true) => LinkedSelectionKinds.Mixed,
            (true, false) => LinkedSelectionKinds.Host,
            (false, true) => LinkedSelectionKinds.Linked,
            _ => LinkedSelectionKinds.Empty,
        };

        return new LinkedSelectionInfo
        {
            SelectionKind = kind,
            SelectedCount = shaped.SelectedCount,
            Truncated = shaped.Truncated,
            LinkedElementRefs = shaped.ElementRefs,
            UnsupportedCount = readout.UnsupportedCount + readout.HostSubelementCount,
            UnsupportedReasons = WithHostSubelements(readout),
        };
    }

    private static IReadOnlyDictionary<string, int> WithHostSubelements(LinkedSelectionReadout readout)
    {
        var reasons = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var pair in readout.UnsupportedReasons)
        {
            reasons[pair.Key] = pair.Value;
        }

        if (readout.HostSubelementCount > 0)
        {
            reasons[LinkedSelectionUnsupportedReasons.HostSubelement] = readout.HostSubelementCount;
        }

        return reasons;
    }
}
