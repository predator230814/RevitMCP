using System.Text.Json;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.UiInteraction;

/// <summary>How one requested element_ref resolves in the active host document.</summary>
internal enum UiTargetKind
{
    /// <summary>A host element that can be selected or focused.</summary>
    Element,

    /// <summary>No host element: stale, deleted, never existed, or from another document.</summary>
    NotFound,

    /// <summary>An element inside a loaded Revit link. Linked-child selection is out of scope.</summary>
    LinkedElement,

    /// <summary>An element type. Not a selectable instance.</summary>
    ElementType,
}

/// <summary>An opaque copy of the Revit selection, used to restore it. <see cref="ResolvedCount"/> follows CAP-0010.</summary>
internal sealed record UiSelectionSnapshot(object Token, int ResolvedCount);

/// <summary>The active view, as focus needs it.</summary>
internal sealed record UiActiveView(string ViewRef, bool CanShowElements);

/// <summary>
/// The Revit UI surface CAP-0022 needs, inside one EXEC-0001 execution. The production implementation is
/// <c>RevitUiInteractHost</c>. It exposes no transaction, no intent store, and no document mutation.
/// </summary>
internal interface IUiInteractHost
{
    string DocumentId { get; }

    /// <summary>Process-wide document-change generation (<c>DocumentChangeProbe</c>). Any model change moves it.</summary>
    int DocumentGeneration { get; }

    UiSelectionSnapshot CaptureSelection();

    /// <summary>The current selection as distinct host element_refs (CAP-0010 semantics).</summary>
    IReadOnlySet<string> ReadSelectionRefs();

    UiTargetKind Resolve(string elementRef);

    /// <summary>Replace the selection with exactly these resolved refs. An empty list clears it.</summary>
    void ReplaceSelection(IReadOnlyList<string> resolvedRefs);

    /// <summary>
    /// ADR-0032. Resolve one linked-element reference without changing the selection. A resolved outcome means a Revit
    /// reference for exactly that link instance and linked element has been created and proved, so nothing can fail
    /// later for that target. The default is for hosts without linked-model support: nothing resolves.
    /// </summary>
    LinkedResolution ResolveLinked(string linkedElementRef) => new(LinkedResolveOutcome.LinkNotFound);

    /// <summary>
    /// ADR-0032. The linked-model part of the current selection: whole linked elements as references, plus a count of
    /// everything that is not a whole element (linked subelements, host subelements, unknown content).
    /// </summary>
    LinkedSelectionReadout ReadLinkedSelection() => LinkedSelectionReadout.Empty;

    /// <summary>
    /// ADR-0032. Replace the selection with exactly these resolved host refs and resolved linked refs. Linked refs must
    /// have been resolved first. The default supports host refs only.
    /// </summary>
    void ReplaceSelection(IReadOnlyList<string> resolvedRefs, IReadOnlyList<string> resolvedLinkedRefs)
    {
        if (resolvedLinkedRefs.Count > 0)
        {
            throw new NotSupportedException("This host cannot select linked elements.");
        }

        ReplaceSelection(resolvedRefs);
    }

    /// <summary>
    /// Put the captured selection back and read it again. Returns true only when the read-back equals the snapshot,
    /// including linked-model and subelement references. A call that returns is not a restoration.
    /// </summary>
    bool RestoreSelection(UiSelectionSnapshot snapshot);

    UiActiveView? ActiveView { get; }

    /// <summary>
    /// The subset of resolved refs that the active view actually shows: not hidden, not cropped out, with geometry in
    /// the view. Collector membership alone is not enough (it includes elements outside the crop region).
    /// </summary>
    IReadOnlyList<string> VisibleInActiveView(IReadOnlyList<string> resolvedRefs);

    /// <summary>
    /// Zoom the active UIView to these refs. Never asks Revit to search for or open another view. Returns the refs
    /// observed inside the viewport after the zoom, read back from Revit. Not the refs that were asked for.
    /// </summary>
    IReadOnlyList<string> ZoomActiveView(IReadOnlyList<string> visibleRefs);
}

/// <summary>
/// CAP-0022 behavior, free of Revit types so it is unit-testable. Every target resolves before anything changes, so
/// a request never produces a partial selection. Outcomes are read back from Revit; an API call that returns is not
/// treated as success by itself.
/// </summary>
internal static class UiInteractExecutor
{
    public static UiInteractResult Execute(IUiInteractHost host, ValidatedUiInteractRequest request, string instanceId, bool reportTargetIdentities = true)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(request);
        if (request.DocumentId is not null
            && !string.Equals(request.DocumentId, host.DocumentId, StringComparison.Ordinal))
        {
            throw new BridgeException(
                CapabilityErrorCodes.DocumentContextChanged,
                "The supplied document_id does not match the active document. Nothing was changed.");
        }

        var generation = host.DocumentGeneration;
        var previous = host.CaptureSelection();
        var previousLinked = host.ReadLinkedSelection();
        if (request.Action != UiInteractActions.ClearSelection)
        {
            EnsureResolved(host, request, reportTargetIdentities);
        }

        return request.Action switch
        {
            UiInteractActions.Select => Select(host, request, instanceId, previous, previousLinked, generation),
            UiInteractActions.ClearSelection => Clear(host, request, instanceId, previous, previousLinked, generation),
            UiInteractActions.Focus => Focus(host, request, instanceId, previous, previousLinked, generation),
            _ => throw new BridgeException(CapabilityErrorCodes.InvalidUiInteraction, "The UI interaction request is invalid."),
        };
    }

    private static int LinkedContentCount(LinkedSelectionReadout readout)
    {
        return readout.WholeRefs.Count + readout.UnsupportedCount;
    }

    /// <summary>True when the read-back holds exactly the requested whole linked elements and nothing else non-host.</summary>
    private static bool LinkedMatches(LinkedSelectionReadout observed, IReadOnlyList<string> expected)
    {
        if (observed.UnsupportedCount != 0 || observed.HostSubelementCount != 0 || observed.WholeRefs.Count != expected.Count)
        {
            return false;
        }

        var set = new HashSet<string>(observed.WholeRefs, StringComparer.Ordinal);
        return expected.All(set.Contains);
    }

    private static UiInteractResult Select(
        IUiInteractHost host,
        ValidatedUiInteractRequest request,
        string instanceId,
        UiSelectionSnapshot previous,
        LinkedSelectionReadout previousLinked,
        int generation)
    {
        host.ReplaceSelection(request.Targets, request.LinkedTargets);
        var observed = host.ReadSelectionRefs();
        var observedLinked = host.ReadLinkedSelection();
        if (observed.Count != request.Targets.Count
            || !request.Targets.All(observed.Contains)
            || !LinkedMatches(observedLinked, request.LinkedTargets))
        {
            throw Unverified(
                host,
                previous,
                request.Targets.Count,
                observed.Count,
                request.LinkedTargets.Count,
                LinkedContentCount(observedLinked));
        }

        return Result(host, request, instanceId, UiInteractOutcomes.Selected, previous, previousLinked, observed.Count, observedLinked.WholeRefs.Count, generation);
    }

    private static UiInteractResult Clear(
        IUiInteractHost host,
        ValidatedUiInteractRequest request,
        string instanceId,
        UiSelectionSnapshot previous,
        LinkedSelectionReadout previousLinked,
        int generation)
    {
        host.ReplaceSelection([], []);
        var observed = host.ReadSelectionRefs();
        var observedLinked = host.ReadLinkedSelection();
        if (observed.Count != 0 || !LinkedMatches(observedLinked, []))
        {
            throw Unverified(host, previous, 0, observed.Count, 0, LinkedContentCount(observedLinked));
        }

        return Result(host, request, instanceId, UiInteractOutcomes.Cleared, previous, previousLinked, 0, 0, generation);
    }

    private static UiInteractResult Focus(
        IUiInteractHost host,
        ValidatedUiInteractRequest request,
        string instanceId,
        UiSelectionSnapshot previous,
        LinkedSelectionReadout previousLinked,
        int generation)
    {
        var view = host.ActiveView;
        if (view is null || !view.CanShowElements)
        {
            throw new BridgeException(
                CapabilityErrorCodes.UiInteractionViewUnsupported,
                "The active view cannot show model or annotation elements. Open a plan, section, elevation, 3D, drafting, legend, or sheet view. Nothing was changed.");
        }

        var selectionBefore = host.ReadSelectionRefs();
        var visible = host.VisibleInActiveView(request.Targets);
        IReadOnlyList<string> framed = [];
        if (visible.Count > 0)
        {
            framed = host.ZoomActiveView(visible);
        }

        // Focus is not selection. If Revit changed the selection while zooming, put the previous one back and
        // read it again. A restoration that cannot be verified is reported, never assumed.
        var selectionAfter = host.ReadSelectionRefs();
        var selectionRestoreFailed = false;
        if (!selectionAfter.SetEquals(selectionBefore))
        {
            selectionRestoreFailed = !TryRestore(host, previous);
        }

        var after = host.ActiveView;
        if (after is null || !string.Equals(after.ViewRef, view.ViewRef, StringComparison.Ordinal))
        {
            throw new BridgeException(
                CapabilityErrorCodes.UiInteractionUnverified,
                "Revit changed the active view while focusing. Focus must stay in the active view."
                    + (selectionRestoreFailed ? " The previous selection could not be verified as restored." : ""));
        }

        if (selectionRestoreFailed)
        {
            throw new BridgeException(
                CapabilityErrorCodes.UiInteractionUnverified,
                "Revit changed the selection while zooming and the previous selection could not be verified as restored.",
                JsonSerializer.SerializeToElement(
                    new Dictionary<string, object> { ["previous_selection_restored"] = false },
                    ContractJson.Options));
        }

        if (visible.Count > 0 && framed.Count == 0)
        {
            throw new BridgeException(
                CapabilityErrorCodes.UiInteractionUnverified,
                "The active view shows " + visible.Count + " of the elements, but none was observed inside the viewport after zooming. No focus is claimed.",
                JsonSerializer.SerializeToElement(
                    new Dictionary<string, object> { ["shown_count"] = visible.Count, ["framed_count"] = 0 },
                    ContractJson.Options));
        }

        // focused_count is what was observed inside the viewport, not what was asked for or what the view contains.
        var outcome = framed.Count == 0
            ? UiInteractOutcomes.NotVisibleInActiveView
            : framed.Count == request.Targets.Count
                ? UiInteractOutcomes.Focused
                : UiInteractOutcomes.PartiallyFocused;
        var selected = host.ReadSelectionRefs().Count;
        return Result(
            host,
            request,
            instanceId,
            outcome,
            previous,
            previousLinked,
            selected,
            host.ReadLinkedSelection().WholeRefs.Count,
            generation,
            framed.Count,
            request.Targets.Count - framed.Count,
            view.ViewRef);
    }

    /// <summary>
    /// Resolve every host and linked target before anything changes. A linked reference passed in <c>element_refs</c>
    /// is refused as such, and a bare linked UniqueId never resolves as a host element. The reasons are exact: the
    /// link instance is never substituted for a linked element.
    /// </summary>
    private static void EnsureResolved(IUiInteractHost host, ValidatedUiInteractRequest request, bool reportTargetIdentities)
    {
        var unresolved = new List<(string Key, string Ref, string Reason)>();
        foreach (var target in request.Targets)
        {
            if (LinkedElementRefCodec.IsLinkedElementRef(target))
            {
                unresolved.Add(("element_ref", target, UiInteractTargetReasons.LinkedRefInElementRefs));
                continue;
            }

            var kind = host.Resolve(target);
            if (kind == UiTargetKind.Element)
            {
                continue;
            }

            unresolved.Add(("element_ref", target, kind switch
            {
                UiTargetKind.LinkedElement => UiInteractTargetReasons.LinkedElement,
                UiTargetKind.ElementType => UiInteractTargetReasons.ElementType,
                _ => UiInteractTargetReasons.NotFound,
            }));
        }

        foreach (var target in request.LinkedTargets)
        {
            var resolution = LinkedElementRefCodec.IsLinkedElementRef(target)
                ? host.ResolveLinked(target)
                : new LinkedResolution(LinkedResolveOutcome.Malformed);
            if (resolution.IsResolved)
            {
                continue;
            }

            unresolved.Add(("linked_element_ref", target, resolution.Outcome switch
            {
                LinkedResolveOutcome.LinkNotFound => UiInteractTargetReasons.LinkNotFound,
                LinkedResolveOutcome.LinkNotLoaded => UiInteractTargetReasons.LinkNotLoaded,
                LinkedResolveOutcome.LinkSourceChanged => UiInteractTargetReasons.LinkSourceChanged,
                LinkedResolveOutcome.ElementNotFound => UiInteractTargetReasons.LinkedElementNotFound,
                LinkedResolveOutcome.ElementType => UiInteractTargetReasons.LinkedElementType,
                LinkedResolveOutcome.NestedLink => UiInteractTargetReasons.LinkedNestedLink,
                LinkedResolveOutcome.ReferenceUnavailable => UiInteractTargetReasons.LinkedReferenceUnavailable,
                _ => UiInteractTargetReasons.LinkedRefMalformed,
            }));
        }

        if (unresolved.Count == 0)
        {
            return;
        }

        var requested = request.Targets.Count + request.LinkedTargets.Count;
        var reasons = unresolved
            .GroupBy(item => item.Reason, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var details = new Dictionary<string, object>
        {
            ["requested_unique_count"] = requested,
            ["unresolved_count"] = unresolved.Count,
            ["reasons"] = reasons,
        };
        if (reportTargetIdentities)
        {
            details["targets"] = unresolved
                .Take(UiInteractBounds.MaxReportedTargets)
                .Select(item => new Dictionary<string, string> { [item.Key] = item.Ref, ["reason"] = item.Reason })
                .ToArray();
            details["targets_truncated"] = unresolved.Count > UiInteractBounds.MaxReportedTargets;
        }
        throw new BridgeException(
            CapabilityErrorCodes.UiInteractionTargetsUnresolved,
            unresolved.Count + " of " + requested
                + " targets do not resolve to a selectable element of the active host document or of a loaded link ("
                + string.Join(", ", reasons.Select(pair => pair.Key + ": " + pair.Value))
                + "). Nothing was changed. Linked-model elements are selected with linked_element_refs from revit_get_selection or a linked read; element types cannot be selected; stale references need a fresh analysis.",
            JsonSerializer.SerializeToElement(details, ContractJson.Options));
    }

    private static bool TryRestore(IUiInteractHost host, UiSelectionSnapshot snapshot)
    {
        try
        {
            return host.RestoreSelection(snapshot);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static BridgeException Unverified(
        IUiInteractHost host,
        UiSelectionSnapshot previous,
        int expected,
        int observed,
        int expectedLinked = 0,
        int observedLinked = 0)
    {
        var restored = TryRestore(host, previous);
        var details = new Dictionary<string, object>
        {
            ["expected_selected_count"] = expected,
            ["observed_selected_count"] = observed,
            ["previous_selection_restored"] = restored,
        };
        var linkedNote = "";
        if (expectedLinked > 0 || observedLinked > 0)
        {
            details["expected_linked_selected_count"] = expectedLinked;
            details["observed_linked_selected_count"] = observedLinked;
            linkedNote = " and " + observedLinked + " linked-model references instead of the requested " + expectedLinked;
        }

        return new BridgeException(
            CapabilityErrorCodes.UiInteractionUnverified,
            "Revit reported " + observed + " selected elements instead of the requested " + expected + linkedNote + ". "
                + (restored ? "The previous selection was restored." : "The previous selection could not be restored (or could not be verified as restored)."),
            JsonSerializer.SerializeToElement(details, ContractJson.Options));
    }

    private static UiInteractResult Result(
        IUiInteractHost host,
        ValidatedUiInteractRequest request,
        string instanceId,
        string outcome,
        UiSelectionSnapshot previous,
        LinkedSelectionReadout previousLinked,
        int selected,
        int linkedSelected,
        int generation,
        int? focused = null,
        int? notVisible = null,
        string? activeViewRef = null)
    {
        // Linked fields are additive: a host-only call on a host-only selection returns exactly the legacy result.
        var previousLinkedCount = LinkedContentCount(previousLinked);
        var reportLinked = request.HasLinkedTargets || previousLinkedCount > 0;
        return new UiInteractResult
        {
            Context = new UiInteractContext { InstanceId = instanceId, DocumentId = host.DocumentId },
            Action = request.Action,
            Outcome = outcome,
            RequestedCount = request.RequestedCount,
            UniqueCount = request.Targets.Count,
            DuplicateCount = request.DuplicateCount,
            PreviousSelectedCount = previous.ResolvedCount,
            SelectedCount = selected,
            FocusedCount = focused,
            NotVisibleCount = notVisible,
            ActiveViewRef = activeViewRef,
            DocumentChanged = host.DocumentGeneration != generation,
            LinkedUniqueCount = reportLinked ? request.LinkedTargets.Count : null,
            LinkedSelectedCount = reportLinked ? linkedSelected : null,
            PreviousLinkedSelectedCount = reportLinked ? previousLinkedCount : null,
        };
    }
}