using System.Text.Json.Serialization;

namespace BimIt.Revit.Contracts;

/// <summary>
/// CAP-0022 action names. Strings rather than an enum so an unknown action from a newer peer is a validation error, not a
/// serialization failure.
/// </summary>
public static class UiInteractActions
{
    /// <summary>Replace the current Revit selection with exactly the referenced host elements.</summary>
    public const string Select = "select";

    /// <summary>Clear the current Revit selection.</summary>
    public const string ClearSelection = "clear_selection";

    /// <summary>Zoom the active view to the referenced host elements that it shows. Never switches views.</summary>
    public const string Focus = "focus";

    public static IReadOnlyList<string> All { get; } = [Select, ClearSelection, Focus];

    public static bool IsKnown(string? action) => action is Select or ClearSelection or Focus;

    public static bool TakesTargets(string? action) => action is Select or Focus;
}

/// <summary>Outcome values reported in <see cref="UiInteractResult.Outcome"/>.</summary>
public static class UiInteractOutcomes
{
    public const string Selected = "selected";

    public const string Cleared = "cleared";

    public const string Focused = "focused";

    public const string PartiallyFocused = "partially_focused";

    public const string NotVisibleInActiveView = "not_visible_in_active_view";
}

/// <summary>Item-level reasons a target cannot be used. Reported only in error details; nothing is changed.</summary>
public static class UiInteractTargetReasons
{
    /// <summary>The reference does not resolve to an element of the active host document: stale, deleted, or foreign.</summary>
    public const string NotFound = "not_found";

    /// <summary>The reference belongs to an element inside a loaded Revit link. Linked-child selection is not supported.</summary>
    public const string LinkedElement = "linked_element";

    /// <summary>The reference is an element type, which is not a selectable model or annotation instance.</summary>
    public const string ElementType = "element_type";

    /// <summary>A linked-element reference (<c>le1.</c>) was passed in the host-only <c>element_refs</c>. Use <c>linked_element_refs</c>.</summary>
    public const string LinkedRefInElementRefs = "linked_ref_in_element_refs";

    /// <summary>A <c>linked_element_refs</c> value is not a well-formed linked-element reference.</summary>
    public const string LinkedRefMalformed = "linked_ref_malformed";

    /// <summary>The link handle is unknown to this Revit session, or was issued for another host document.</summary>
    public const string LinkNotFound = "link_not_found";

    /// <summary>The link instance still exists but has no loaded linked document.</summary>
    public const string LinkNotLoaded = "link_not_loaded";

    /// <summary>The linked document is no longer the source the reference was issued for (replaced, or saved again).</summary>
    public const string LinkSourceChanged = "link_source_changed";

    /// <summary>The element no longer exists in the linked document.</summary>
    public const string LinkedElementNotFound = "linked_element_not_found";

    /// <summary>The linked element is an element type.</summary>
    public const string LinkedElementType = "linked_element_type";

    /// <summary>The linked element is a link instance of the linked model (nested links are out of scope).</summary>
    public const string LinkedNestedLink = "linked_nested_link";

    /// <summary>Revit cannot produce a selectable reference for the linked element.</summary>
    public const string LinkedReferenceUnavailable = "linked_reference_unavailable";
}

/// <summary>
/// Input bounds. A request above them is rejected whole; nothing is truncated. See CAP-0022 "Bounds".
/// </summary>
public static class UiInteractBounds
{
    /// <summary>
    /// The most element references one call accepts. A read result handed to an agent is at most
    /// <see cref="ReadResultBudget.MaxCharacters"/> characters, and a current element_ref costs about 48 JSON characters,
    /// so one complete analysis result carries at most about 2,500 refs. 2,000 refs is about 96,000 request characters.
    /// </summary>
    public const int MaxElementRefs = 2_000;

    /// <summary>Transport bound on one opaque reference. Not a format: current refs are 45 characters.</summary>
    public const int MaxElementRefLength = 256;

    /// <summary>The most unresolved targets listed in error details. The count is always exact.</summary>
    public const int MaxReportedTargets = 50;
}

public sealed class UiInteractRequest
{
    [JsonPropertyName("document_id")]
    public string? DocumentId { get; init; }

    [JsonPropertyName("action")]
    public string? Action { get; init; }

    [JsonPropertyName("element_refs")]
    public IReadOnlyList<string?>? ElementRefs { get; init; }

    /// <summary>
    /// ADR-0032, protocol 32. Whole elements of loaded top-level Revit links, as ADR-0032 linked-element references.
    /// Never mixed into <see cref="ElementRefs"/>. Accepted by <c>select</c> only.
    /// </summary>
    [JsonPropertyName("linked_element_refs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string?>? LinkedElementRefs { get; init; }
}

public sealed class UiInteractContext
{
    [JsonPropertyName("instance_id")]
    public required string InstanceId { get; init; }

    [JsonPropertyName("document_id")]
    public required string DocumentId { get; init; }
}

public sealed class UiInteractResult
{
    [JsonPropertyName("context")]
    public required UiInteractContext Context { get; init; }

    [JsonPropertyName("action")]
    public required string Action { get; init; }

    [JsonPropertyName("outcome")]
    public required string Outcome { get; init; }

    /// <summary>Number of element_refs in the request, duplicates included. 0 for clear_selection.</summary>
    [JsonPropertyName("requested_count")]
    public required int RequestedCount { get; init; }

    /// <summary>Distinct requested refs (ordinal). All of them resolved, or the call failed without a change.</summary>
    [JsonPropertyName("unique_count")]
    public required int UniqueCount { get; init; }

    [JsonPropertyName("duplicate_count")]
    public required int DuplicateCount { get; init; }

    /// <summary>Revit selection size before the call, counted like CAP-0010 <c>selected_count</c>.</summary>
    [JsonPropertyName("previous_selected_count")]
    public required int PreviousSelectedCount { get; init; }

    /// <summary>Revit selection size read back after the call. select and clear_selection verify it exactly.</summary>
    [JsonPropertyName("selected_count")]
    public required int SelectedCount { get; init; }

    /// <summary>focus only: targets shown in the active view and zoomed to.</summary>
    [JsonPropertyName("focused_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? FocusedCount { get; init; }

    /// <summary>focus only: targets the active view does not show. They were not zoomed to and no other view was opened.</summary>
    [JsonPropertyName("not_visible_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? NotVisibleCount { get; init; }

    /// <summary>focus only: ADR-0006 element_ref of the active view, which focus never changes.</summary>
    [JsonPropertyName("active_view_ref")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ActiveViewRef { get; init; }

    /// <summary>
    /// True when a Revit document change was observed while the interaction ran. Transient interaction opens no
    /// transaction, so a conforming host always reports false.
    /// </summary>
    [JsonPropertyName("document_changed")]
    public required bool DocumentChanged { get; init; }

    /// <summary>
    /// ADR-0032. Distinct linked-element references in the request, after de-duplication. Present only when the
    /// request carried <c>linked_element_refs</c>.
    /// </summary>
    [JsonPropertyName("linked_unique_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LinkedUniqueCount { get; init; }

    /// <summary>
    /// ADR-0032. Whole linked elements selected, read back from <c>Selection.GetReferences()</c>. Present when the
    /// request carried <c>linked_element_refs</c> or the previous selection held linked-model references.
    /// </summary>
    [JsonPropertyName("linked_selected_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LinkedSelectedCount { get; init; }

    /// <summary>
    /// ADR-0032. Linked-model references (whole elements and unsupported subelements) that were selected before the
    /// call. Present when the request carried <c>linked_element_refs</c> or that count is not zero.
    /// </summary>
    [JsonPropertyName("previous_linked_selected_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PreviousLinkedSelectedCount { get; init; }
}
