using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.UiInteraction;

/// <summary>
/// A CAP-0022 request after shape validation. <see cref="Targets"/> are distinct and ordinal-sorted host element_refs.
/// <see cref="LinkedRefs"/> are the distinct, ordinal-sorted ADR-0032 linked-element references (select only).
/// </summary>
internal sealed record ValidatedUiInteractRequest(
    string? DocumentId,
    string Action,
    IReadOnlyList<string> Targets,
    int RequestedCount,
    IReadOnlyList<string>? LinkedRefs = null,
    int LinkedRequestedCount = 0)
{
    public int DuplicateCount => RequestedCount - Targets.Count;

    /// <summary>Empty for a host-only request.</summary>
    public IReadOnlyList<string> LinkedTargets => LinkedRefs ?? [];

    public int LinkedDuplicateCount => LinkedRequestedCount - LinkedTargets.Count;

    public bool HasLinkedTargets => LinkedTargets.Count > 0;
}

/// <summary>
/// Validates a CAP-0022 request before any Revit access. A request over the declared bound is rejected whole; nothing
/// is truncated. Duplicates are allowed and collapsed, and their count is reported.
/// </summary>
internal static class UiInteractRequestValidator
{
    public static ValidatedUiInteractRequest Validate(UiInteractRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var action = request.Action;
        if (!UiInteractActions.IsKnown(action))
        {
            throw Invalid("The action must be select, clear_selection, or focus.");
        }

        if (!UiInteractActions.TakesTargets(action))
        {
            // clear_selection: no targets. document_id stays an optional active-document guard.
            if (request.ElementRefs is not null || request.LinkedElementRefs is not null)
            {
                throw Invalid("clear_selection takes no element_refs and no linked_element_refs.");
            }

            return new ValidatedUiInteractRequest(request.DocumentId, action!, [], 0);
        }

        // ADR-0032: linked targets are a select-only, separate list. Focus stays host-element-only.
        if (request.LinkedElementRefs is not null && action != UiInteractActions.Select)
        {
            throw Invalid(action + " takes host element_refs only. linked_element_refs are accepted by select.");
        }

        // ADR-0006: an element_ref is meaningful only with the document_id it came from.
        if (request.DocumentId is null)
        {
            throw Invalid(action + " requires the document_id that the element_refs came from.");
        }

        var refs = request.ElementRefs ?? [];
        var linkedRefs = request.LinkedElementRefs ?? [];
        var total = refs.Count + linkedRefs.Count;
        if (total == 0)
        {
            throw Invalid(action + " requires at least one element_ref or linked_element_ref. Use clear_selection to clear the selection.");
        }

        if (total > UiInteractBounds.MaxElementRefs)
        {
            throw new BridgeException(
                CapabilityErrorCodes.UiInteractionTooManyTargets,
                "The request has " + total + " element_refs and linked_element_refs. The maximum is " + UiInteractBounds.MaxElementRefs
                    + ". Nothing was changed. Narrow the request; it is never truncated.",
                JsonSerializer.SerializeToElement(
                    new Dictionary<string, int>
                    {
                        ["requested_count"] = total,
                        ["max_element_refs"] = UiInteractBounds.MaxElementRefs,
                    },
                    ContractJson.Options));
        }

        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (var elementRef in refs)
        {
            if (elementRef is null || elementRef.Length is 0 or > UiInteractBounds.MaxElementRefLength)
            {
                throw Invalid("Every element_ref must be a non-empty opaque reference from an earlier result.");
            }

            unique.Add(elementRef);
        }

        var uniqueLinked = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linkedRef in linkedRefs)
        {
            if (linkedRef is null || linkedRef.Length is 0 or > UiInteractBounds.MaxElementRefLength)
            {
                throw Invalid("Every linked_element_ref must be a non-empty opaque reference from an earlier result.");
            }

            uniqueLinked.Add(linkedRef);
        }

        var targets = unique.ToList();
        targets.Sort(StringComparer.Ordinal);
        var linkedTargets = uniqueLinked.ToList();
        linkedTargets.Sort(StringComparer.Ordinal);
        return new ValidatedUiInteractRequest(request.DocumentId, action!, targets.AsReadOnly(), refs.Count, linkedTargets.AsReadOnly(), linkedRefs.Count);
    }

    private static BridgeException Invalid(string message)
    {
        return new BridgeException(CapabilityErrorCodes.InvalidUiInteraction, "The UI interaction request is invalid. " + message);
    }
}
