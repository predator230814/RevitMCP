using System.Text.Json;
using Xunit;

namespace BimIt.Revit.Contracts.Tests;

public sealed class LinkedSelectionContractTests
{
    private const string Handle = "0123456789ab";

    [Fact]
    public void Format_and_parse_round_trip_the_compact_reference()
    {
        var value = LinkedElementRefCodec.Format(Handle, "e3b0c442-98fc-1c14-9afb-f4c8996fb924-0001a2b3");

        Assert.Equal("le1.0123456789ab.e3b0c442-98fc-1c14-9afb-f4c8996fb924-0001a2b3", value);
        Assert.True(LinkedElementRefCodec.IsLinkedElementRef(value));
        Assert.True(LinkedElementRefCodec.TryParse(value, out var handle, out var uniqueId));
        Assert.Equal(Handle, handle);
        Assert.Equal("e3b0c442-98fc-1c14-9afb-f4c8996fb924-0001a2b3", uniqueId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("le1.")]
    [InlineData("le1.0123456789ab")]
    [InlineData("le1.0123456789ab.")]
    [InlineData("le1.0123456789a.abc")]
    [InlineData("le1.0123456789abc.abc")]
    [InlineData("le1.0123456789AB.abc")]
    [InlineData("le1.0123456789xy.abc")]
    [InlineData("le1.0123456789ab:abc")]
    [InlineData("le1.0123456789ab.abc.def")]
    [InlineData("le1.0123456789ab.abc def")]
    [InlineData("le1.0123456789ab.../../etc")]
    [InlineData("le1.0123456789ab.abc\n")]
    [InlineData("LE1.0123456789ab.abc")]
    [InlineData("sr1.l.0123456789ab.abc")]
    [InlineData("e3b0c442-98fc-1c14-9afb-f4c8996fb924-0001a2b3")]
    public void Malformed_or_foreign_values_do_not_parse(string? value)
    {
        Assert.False(LinkedElementRefCodec.TryParse(value, out var handle, out var uniqueId));
        Assert.Equal("", handle);
        Assert.Equal("", uniqueId);
    }

    [Fact]
    public void A_unique_id_longer_than_the_bound_does_not_parse_or_format()
    {
        var longId = new string('a', LinkedElementRefCodec.MaxUniqueIdLength + 1);

        Assert.False(LinkedElementRefCodec.TryParse("le1." + Handle + "." + longId, out _, out _));
        Assert.Throws<ArgumentException>(() => LinkedElementRefCodec.Format(Handle, longId));
        Assert.True(LinkedElementRefCodec.TryParse(
            "le1." + Handle + "." + new string('a', LinkedElementRefCodec.MaxUniqueIdLength), out _, out _));
    }

    [Theory]
    [InlineData("short", "abc")]
    [InlineData("0123456789AB", "abc")]
    [InlineData(Handle, "")]
    [InlineData(Handle, "a.b")]
    public void Format_refuses_unsafe_parts(string handle, string uniqueId)
    {
        Assert.Throws<ArgumentException>(() => LinkedElementRefCodec.Format(handle, uniqueId));
    }

    [Fact]
    public void A_host_element_ref_is_never_a_linked_reference_and_the_reverse_holds()
    {
        Assert.False(LinkedElementRefCodec.IsLinkedElementRef("7a1c2d3e-0000-4000-8000-000000000001-0000a1b2"));
        Assert.True(LinkedElementRefCodec.IsLinkedElementRef("le1.0123456789ab.abc"));
        Assert.False(LinkedElementRefCodec.IsLinkedElementRef(null));
    }

    [Fact]
    public void The_legacy_request_and_result_serialize_without_any_linked_property()
    {
        var request = JsonSerializer.Serialize(new GetSelectionRequest { DocumentId = "doc", Limit = 5 });
        Assert.Equal("""{"document_id":"doc","limit":5}""", request);

        var result = JsonSerializer.Serialize(new GetSelectionResult
        {
            Context = new GetSelectionContext { InstanceId = "i", DocumentId = "d" },
            SelectedCount = 1,
            Truncated = false,
            ElementRefs = ["a"],
        });
        Assert.DoesNotContain("linked", result, StringComparison.Ordinal);

        var ui = JsonSerializer.Serialize(new UiInteractRequest { Action = "select", DocumentId = "d", ElementRefs = ["a"] });
        Assert.DoesNotContain("linked", ui, StringComparison.Ordinal);
    }

    [Fact]
    public void The_linked_request_and_result_use_the_documented_wire_names()
    {
        var request = JsonSerializer.Serialize(new GetSelectionRequest { IncludeLinked = true });
        Assert.Contains("\"include_linked\":true", request, StringComparison.Ordinal);

        var result = JsonSerializer.Serialize(new GetSelectionResult
        {
            Context = new GetSelectionContext { InstanceId = "i", DocumentId = "d" },
            SelectedCount = 0,
            Truncated = false,
            ElementRefs = [],
            Linked = new LinkedSelectionInfo
            {
                SelectionKind = LinkedSelectionKinds.Linked,
                SelectedCount = 1,
                Truncated = false,
                LinkedElementRefs = ["le1.0123456789ab.abc"],
                UnsupportedCount = 0,
                UnsupportedReasons = new Dictionary<string, int>(),
            },
        });
        using var document = JsonDocument.Parse(result);
        var linked = document.RootElement.GetProperty("linked");
        Assert.Equal("linked", linked.GetProperty("selection_kind").GetString());
        Assert.Equal("le1.0123456789ab.abc", linked.GetProperty("linked_element_refs")[0].GetString());
        Assert.Equal(0, document.RootElement.GetProperty("element_refs").GetArrayLength());

        var ui = JsonSerializer.Serialize(new UiInteractRequest
        {
            Action = "select",
            DocumentId = "d",
            LinkedElementRefs = ["le1.0123456789ab.abc"],
        });
        Assert.Contains("\"linked_element_refs\":[\"le1.0123456789ab.abc\"]", ui, StringComparison.Ordinal);
    }
}
