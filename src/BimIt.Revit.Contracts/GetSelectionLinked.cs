using System.Text.Json.Serialization;

namespace BimIt.Revit.Contracts;

/// <summary>ADR-0032 / CAP-0010: how the current selection divides between the host and loaded Revit links.</summary>
public static class LinkedSelectionKinds
{
    /// <summary>No host element and no linked reference of any kind is selected.</summary>
    public const string Empty = "empty";

    /// <summary>Only host elements are selected.</summary>
    public const string Host = "host";

    /// <summary>Only linked-model references are selected (whole elements and/or unsupported subelements).</summary>
    public const string Linked = "linked";

    /// <summary>Host elements and linked-model references are both selected.</summary>
    public const string Mixed = "mixed";
}

/// <summary>
/// Why a selected linked-model reference is not reported as a whole linked element. Counted, never silently dropped.
/// </summary>
public static class LinkedSelectionUnsupportedReasons
{
    /// <summary>A face, edge, or other subelement reference (<c>ElementReferenceType</c> is not NONE). Not selectable by CAP-0022.</summary>
    public const string Subelement = "subelement";

    /// <summary>The selected linked element is itself a link instance of the linked model (nested link).</summary>
    public const string NestedLink = "nested_link";

    /// <summary>The link instance of the reference has no loaded linked document.</summary>
    public const string LinkNotLoaded = "link_not_loaded";

    /// <summary>The link instance of the reference is not an instance of the active document.</summary>
    public const string LinkNotFound = "link_not_found";

    /// <summary>The linked element no longer exists in the linked document.</summary>
    public const string ElementNotFound = "element_not_found";

    /// <summary>The linked element is an element type, not a model or annotation instance.</summary>
    public const string ElementType = "element_type";

    /// <summary>A face, edge, or other subelement reference of a <b>host</b> element. Not a linked reference.</summary>
    public const string HostSubelement = "host_subelement";

    /// <summary>Revit could not provide a stable reference for the element.</summary>
    public const string ReferenceUnavailable = "reference_unavailable";
}

/// <summary>
/// CAP-0010 <c>linked</c> block, present only when the request set <c>include_linked</c>. Linked children are
/// never placed in the host-only <c>element_refs</c> array.
/// </summary>
public sealed class LinkedSelectionInfo
{
    [JsonPropertyName("selection_kind")]
    public required string SelectionKind { get; init; }

    /// <summary>Unique supported whole linked elements, before <c>limit</c>.</summary>
    [JsonPropertyName("selected_count")]
    public required int SelectedCount { get; init; }

    [JsonPropertyName("truncated")]
    public required bool Truncated { get; init; }

    /// <summary>ADR-0032 linked-element references, ordinal-sorted, at most <c>limit</c>.</summary>
    [JsonPropertyName("linked_element_refs")]
    public required IReadOnlyList<string> LinkedElementRefs { get; init; }

    /// <summary>Selected linked-model references that are not whole supported elements. Always exact.</summary>
    [JsonPropertyName("unsupported_count")]
    public required int UnsupportedCount { get; init; }

    /// <summary>Reason to count. Keys are <see cref="LinkedSelectionUnsupportedReasons"/> values. Empty when none.</summary>
    [JsonPropertyName("unsupported_reasons")]
    public required IReadOnlyDictionary<string, int> UnsupportedReasons { get; init; }
}
