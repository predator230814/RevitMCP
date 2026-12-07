using BimIt.Revit.Addin.Inspection;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class LinkedSelectionShaperTests
{
    private static LinkedSelectionReadout Readout(
        string[]? whole = null,
        int unsupported = 0,
        Dictionary<string, int>? reasons = null,
        int hostSubelements = 0)
        => new(whole ?? [], unsupported, reasons ?? [], hostSubelements);

    [Fact]
    public void Nothing_selected_is_empty()
    {
        var info = LinkedSelectionShaper.Shape(0, LinkedSelectionReadout.Empty, 25);

        Assert.Equal(LinkedSelectionKinds.Empty, info.SelectionKind);
        Assert.Equal(0, info.SelectedCount);
        Assert.False(info.Truncated);
        Assert.Empty(info.LinkedElementRefs);
        Assert.Equal(0, info.UnsupportedCount);
        Assert.Empty(info.UnsupportedReasons);
    }

    [Fact]
    public void Host_only_linked_only_and_mixed_are_told_apart()
    {
        Assert.Equal(LinkedSelectionKinds.Host, LinkedSelectionShaper.Shape(2, LinkedSelectionReadout.Empty, 25).SelectionKind);
        Assert.Equal(LinkedSelectionKinds.Linked, LinkedSelectionShaper.Shape(0, Readout(["le1.aaaaaaaaaaaa.x"]), 25).SelectionKind);
        Assert.Equal(LinkedSelectionKinds.Mixed, LinkedSelectionShaper.Shape(1, Readout(["le1.aaaaaaaaaaaa.x"]), 25).SelectionKind);
    }

    [Fact]
    public void A_linked_subelement_alone_is_a_linked_selection_with_no_refs_and_an_accurate_reason()
    {
        var info = LinkedSelectionShaper.Shape(0, Readout(unsupported: 2, reasons: new() { ["subelement"] = 2 }), 25);

        Assert.Equal(LinkedSelectionKinds.Linked, info.SelectionKind);
        Assert.Empty(info.LinkedElementRefs);
        Assert.Equal(2, info.UnsupportedCount);
        Assert.Equal(2, info.UnsupportedReasons["subelement"]);
    }

    [Fact]
    public void A_host_subelement_makes_a_host_selection_and_is_counted_but_not_listed()
    {
        var info = LinkedSelectionShaper.Shape(0, Readout(hostSubelements: 1), 25);

        Assert.Equal(LinkedSelectionKinds.Host, info.SelectionKind);
        Assert.Equal(1, info.UnsupportedCount);
        Assert.Equal(1, info.UnsupportedReasons[LinkedSelectionUnsupportedReasons.HostSubelement]);
        Assert.Empty(info.LinkedElementRefs);
    }

    [Fact]
    public void Reasons_merge_host_subelements_and_are_ordinal_sorted_and_counts_add_up()
    {
        var info = LinkedSelectionShaper.Shape(
            3,
            Readout(["le1.aaaaaaaaaaaa.x"], unsupported: 3, reasons: new() { ["subelement"] = 1, ["element_type"] = 2 }, hostSubelements: 2),
            25);

        Assert.Equal(LinkedSelectionKinds.Mixed, info.SelectionKind);
        Assert.Equal(5, info.UnsupportedCount);
        Assert.Equal(new[] { "element_type", "host_subelement", "subelement" }, info.UnsupportedReasons.Keys.ToArray());
        Assert.Equal(info.UnsupportedCount, info.UnsupportedReasons.Values.Sum());
    }

    [Fact]
    public void Refs_are_limited_and_truncation_is_reported_with_the_full_count()
    {
        var refs = Enumerable.Range(0, 7).Select(index => "le1.aaaaaaaaaaaa.e" + index).ToArray();

        var info = LinkedSelectionShaper.Shape(0, Readout(refs), 3);

        Assert.Equal(7, info.SelectedCount);
        Assert.True(info.Truncated);
        Assert.Equal(3, info.LinkedElementRefs.Count);
    }

    [Fact]
    public void Host_counts_are_never_changed_by_linked_shaping()
    {
        var host = GetSelectionShaper.Shape(["a", "b"], 25);
        var info = LinkedSelectionShaper.Shape(host.SelectedCount, Readout(["le1.aaaaaaaaaaaa.x"]), 25);

        Assert.Equal(2, host.SelectedCount);
        Assert.Equal(["a", "b"], host.ElementRefs);
        Assert.Equal(1, info.SelectedCount);
    }
}
