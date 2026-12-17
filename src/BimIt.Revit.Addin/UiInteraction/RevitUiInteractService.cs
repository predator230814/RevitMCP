using BimIt.Revit.Addin.WorkingSets;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.Execution;
using BimIt.Revit.Addin.Identity;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.UiInteraction;

/// <summary>
/// CAP-0022 <c>revit.ui_interact</c>. Trusted product code, run through EXEC-0001. It changes only the Revit selection
/// and the active view's zoom. It opens no transaction, creates no controlled-write intent, and calls no PostCommand,
/// pick, or view-activation API.
/// </summary>
internal sealed class RevitUiInteractService : IRevitUiInteractService, IRevitSelectWorkingSetService
{
    private readonly RevitExecutionDispatcher _dispatcher;
    private readonly BridgeInstanceMetadata _metadata;
    private readonly OpenDocumentIdentityService _identity;

    public RevitUiInteractService(
        RevitExecutionDispatcher dispatcher,
        BridgeInstanceMetadata metadata,
        OpenDocumentIdentityService identity)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(identity);
        _dispatcher = dispatcher;
        _metadata = metadata;
        _identity = identity;
    }

    public async Task<UiInteractResult> InteractAsync(UiInteractRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var validated = UiInteractRequestValidator.Validate(request);
        try
        {
            return await _dispatcher.EnqueueAsync(application => Execute(application, validated), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (BridgeException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new BridgeException(
                CapabilityErrorCodes.ExecutionFailed,
                "The Revit UI interaction could not be executed.");
        }
    }

    public Task<UiInteractResult> SelectWorkingSetAsync(SelectWorkingSetRequest request, CancellationToken cancellationToken)
    {
        return _dispatcher.EnqueueAsync(application =>
        {
            var selection = WorkingSetSelection.Admit(WorkingSetRegistry.Shared, request);
            return Execute(application, selection, reportTargetIdentities: false);
        }, cancellationToken);
    }

    private UiInteractResult Execute(UIApplication application, ValidatedUiInteractRequest request, bool reportTargetIdentities = true)
    {
        var uiDocument = application.ActiveUIDocument;
        if (uiDocument is null)
        {
            throw new BridgeException(
                CapabilityErrorCodes.NoActiveDocument,
                "No active Revit document is available.");
        }

        var host = new RevitUiInteractHost(uiDocument, _identity.GetId(uiDocument.Document));
        return UiInteractExecutor.Execute(host, request, _metadata.InstanceId, reportTargetIdentities);
    }
}

/// <summary>Revit implementation of <see cref="IUiInteractHost"/> for one execution on the Revit API thread.</summary>
internal sealed class RevitUiInteractHost : IUiInteractHost
{
    private static readonly HashSet<ViewType> ElementViews =
    [
        ViewType.FloorPlan,
        ViewType.CeilingPlan,
        ViewType.EngineeringPlan,
        ViewType.AreaPlan,
        ViewType.Elevation,
        ViewType.Section,
        ViewType.Detail,
        ViewType.ThreeD,
        ViewType.DraftingView,
        ViewType.Legend,
        ViewType.DrawingSheet,
    ];

    private readonly UIDocument _uiDocument;
    private readonly Document _document;
    private readonly Dictionary<string, ElementId> _resolved = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Reference> _linkedReferences = new(StringComparer.Ordinal);
    private readonly LinkedElementResolver _linkedResolver;
    private List<Document>? _linkDocuments;

    public RevitUiInteractHost(UIDocument uiDocument, string documentId)
    {
        _uiDocument = uiDocument;
        _document = uiDocument.Document;
        DocumentId = documentId;
        _linkedResolver = new LinkedElementResolver(LinkedHandleRegistry.Shared, new RevitLinkedModelProbe(_document, documentId));
    }

    public string DocumentId { get; }

    public int DocumentGeneration => DocumentChangeProbe.Generation;

    public UiSelectionSnapshot CaptureSelection()
    {
        var ids = _uiDocument.Selection.GetElementIds().ToList();
        var references = _uiDocument.Selection.GetReferences().ToList();
        // Linked-model and subelement selections are Reference-based. Restoring them by id would lose them.
        var hasNonHost = references.Any(reference =>
            reference.ElementReferenceType != ElementReferenceType.REFERENCE_TYPE_NONE
            || reference.LinkedElementId != ElementId.InvalidElementId);
        return new UiSelectionSnapshot(new RevitSelectionState(ids, references, hasNonHost), ToRefs(ids).Count);
    }

    public IReadOnlySet<string> ReadSelectionRefs()
    {
        return ToRefs(_uiDocument.Selection.GetElementIds());
    }

    public UiTargetKind Resolve(string elementRef)
    {
        var element = _document.GetElement(elementRef);
        if (element is not null && string.Equals(element.UniqueId, elementRef, StringComparison.Ordinal))
        {
            if (element is ElementType)
            {
                return UiTargetKind.ElementType;
            }

            _resolved[elementRef] = element.Id;
            return UiTargetKind.Element;
        }

        foreach (var link in LinkDocuments())
        {
            if (link.GetElement(elementRef) is not null)
            {
                return UiTargetKind.LinkedElement;
            }
        }

        return UiTargetKind.NotFound;
    }

    public void ReplaceSelection(IReadOnlyList<string> resolvedRefs)
    {
        _uiDocument.Selection.SetElementIds(Ids(resolvedRefs));
    }

    /// <summary>
    /// ADR-0032. Resolve the reference and create its Revit <see cref="Reference"/> now, before any selection change.
    /// The reference is created only from the live linked element proved to belong to that instance's loaded document.
    /// </summary>
    public LinkedResolution ResolveLinked(string linkedElementRef)
    {
        var resolution = _linkedResolver.Resolve(linkedElementRef);
        if (!resolution.IsResolved)
        {
            return resolution;
        }

        var reference = RevitLinkedSelection.TryCreateReference(
            _document,
            resolution.LinkInstanceUniqueId,
            resolution.LinkedElementUniqueId);
        if (reference is null)
        {
            return new LinkedResolution(LinkedResolveOutcome.ReferenceUnavailable);
        }

        _linkedReferences[linkedElementRef] = reference;
        return resolution;
    }

    public LinkedSelectionReadout ReadLinkedSelection()
    {
        return RevitLinkedSelection.Read(_uiDocument, _linkedResolver);
    }

    public void ReplaceSelection(IReadOnlyList<string> resolvedRefs, IReadOnlyList<string> resolvedLinkedRefs)
    {
        if (resolvedLinkedRefs.Count == 0)
        {
            ReplaceSelection(resolvedRefs);
            return;
        }

        // A mixed or linked selection is Reference-based. Every reference was created and proved during resolution.
        var references = new List<Reference>(resolvedRefs.Count + resolvedLinkedRefs.Count);
        foreach (var id in Ids(resolvedRefs))
        {
            references.Add(new Reference(_document.GetElement(id)));
        }

        foreach (var linkedRef in resolvedLinkedRefs)
        {
            references.Add(_linkedReferences[linkedRef]);
        }

        _uiDocument.Selection.SetReferences(references);
    }

    public bool RestoreSelection(UiSelectionSnapshot snapshot)
    {
        var state = (RevitSelectionState)snapshot.Token;
        if (state.HasNonHostReferences)
        {
            _uiDocument.Selection.SetReferences(state.References);
        }
        else
        {
            _uiDocument.Selection.SetElementIds(state.Ids);
        }

        // Read it back. Same element ids, and for a Reference-based selection the same references.
        var ids = new HashSet<ElementId>(_uiDocument.Selection.GetElementIds());
        if (!ids.SetEquals(state.Ids))
        {
            return false;
        }

        if (!state.HasNonHostReferences)
        {
            return true;
        }

        // The same references, or no claim: a signature that cannot identify a reference exactly is not a restoration.
        var now = Signature(_uiDocument.Selection.GetReferences());
        var before = Signature(state.References);
        return now is not null && before is not null && now.SequenceEqual(before, StringComparer.Ordinal);
    }

    public UiActiveView? ActiveView
    {
        get
        {
            var view = _uiDocument.ActiveView;
            if (view is null || !view.IsValidObject || view.UniqueId is not string viewRef)
            {
                return null;
            }

            return new UiActiveView(viewRef, !view.IsTemplate && ElementViews.Contains(view.ViewType));
        }
    }

    public IReadOnlyList<string> VisibleInActiveView(IReadOnlyList<string> resolvedRefs)
    {
        var view = _uiDocument.ActiveView;
        var ids = Ids(resolvedRefs);
        if (view is null || ids.Count == 0)
        {
            return [];
        }

        // Collector membership is only the first filter: it also returns elements outside the crop region.
        var candidates = new HashSet<ElementId>(
            new FilteredElementCollector(_document, view.Id)
                .WherePasses(new ElementIdSetFilter(ids))
                .ToElementIds());
        var shown = new List<string>();
        foreach (var elementRef in resolvedRefs)
        {
            var id = _resolved[elementRef];
            if (candidates.Contains(id) && ShowsInView(view, _document.GetElement(id)))
            {
                shown.Add(elementRef);
            }
        }

        return shown;
    }

    public IReadOnlyList<string> ZoomActiveView(IReadOnlyList<string> visibleRefs)
    {
        var view = _uiDocument.ActiveView;
        var uiView = view is null
            ? null
            : _uiDocument.GetOpenUIViews().FirstOrDefault(candidate => candidate.ViewId == view.Id);
        if (view is null || uiView is null || visibleRefs.Count == 0)
        {
            return [];
        }

        // Work in the view's own coordinates so the same code serves plans, sections, elevations, and 3D views.
        var toModel = ViewTransform(view);
        var toView = toModel.Inverse;
        var boxes = new List<(string Ref, BoundingBoxXYZ Box)>();
        foreach (var elementRef in visibleRefs)
        {
            var box = _document.GetElement(_resolved[elementRef])?.get_BoundingBox(view);
            if (box is not null)
            {
                boxes.Add((elementRef, box));
            }
        }

        if (boxes.Count == 0)
        {
            return [];
        }

        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (_, box) in boxes)
        {
            foreach (var corner in Corners(box))
            {
                var point = toView.OfPoint(corner);
                minX = Math.Min(minX, point.X);
                minY = Math.Min(minY, point.Y);
                maxX = Math.Max(maxX, point.X);
                maxY = Math.Max(maxY, point.Y);
            }
        }

        var pad = Math.Max(Math.Max(maxX - minX, maxY - minY) * 0.1, 1.0);
        uiView.ZoomAndCenterRectangle(
            toModel.OfPoint(new XYZ(minX - pad, minY - pad, 0)),
            toModel.OfPoint(new XYZ(maxX + pad, maxY + pad, 0)));

        // What is true now: read the viewport back and keep only the targets whose center is inside it.
        var zoom = uiView.GetZoomCorners();
        if (zoom.Count < 2)
        {
            return [];
        }

        var first = toView.OfPoint(zoom[0]);
        var second = toView.OfPoint(zoom[1]);
        double left = Math.Min(first.X, second.X), right = Math.Max(first.X, second.X);
        double bottom = Math.Min(first.Y, second.Y), top = Math.Max(first.Y, second.Y);
        var framed = new List<string>();
        foreach (var (elementRef, box) in boxes)
        {
            var center = toView.OfPoint(toWorld(box, (box.Min + box.Max) / 2));
            if (center.X >= left && center.X <= right && center.Y >= bottom && center.Y <= top)
            {
                framed.Add(elementRef);
            }
        }

        return framed;

        static XYZ toWorld(BoundingBoxXYZ box, XYZ local) => (box.Transform ?? Transform.Identity).OfPoint(local);
    }

    private static bool ShowsInView(View view, Element? element)
    {
        if (element is null || element.IsHidden(view))
        {
            return false;
        }

        if (element.Category is { } category
            && view.CanCategoryBeHidden(category.Id)
            && view.GetCategoryHidden(category.Id))
        {
            return false;
        }

        // No geometry in this view, for example outside the view range.
        var box = element.get_BoundingBox(view);
        if (box is null)
        {
            return false;
        }

        return !view.CropBoxActive || IntersectsCrop(view, box);
    }

    private static bool IntersectsCrop(View view, BoundingBoxXYZ box)
    {
        var crop = view.CropBox;
        if (crop is null)
        {
            return true;
        }

        var toCrop = crop.Transform.Inverse;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var corner in Corners(box))
        {
            var point = toCrop.OfPoint(corner);
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }

        return maxX >= crop.Min.X && minX <= crop.Max.X && maxY >= crop.Min.Y && minY <= crop.Max.Y;
    }

    private static Transform ViewTransform(View view)
    {
        var transform = Transform.Identity;
        transform.BasisX = view.RightDirection;
        transform.BasisY = view.UpDirection;
        transform.BasisZ = view.ViewDirection;
        transform.Origin = view.Origin;
        return transform;
    }

    /// <summary>The eight corners of the box in model coordinates.</summary>
    private static IEnumerable<XYZ> Corners(BoundingBoxXYZ box)
    {
        var transform = box.Transform ?? Transform.Identity;
        foreach (var x in new[] { box.Min.X, box.Max.X })
        {
            foreach (var y in new[] { box.Min.Y, box.Max.Y })
            {
                foreach (var z in new[] { box.Min.Z, box.Max.Z })
                {
                    yield return transform.OfPoint(new XYZ(x, y, z));
                }
            }
        }
    }

    /// <summary>
    /// An exact, ordered identity for each reference, or null when one cannot be established. The stable representation
    /// is preferred. A whole element (no subelement) is also identified exactly by its link instance and linked element
    /// ids. A subelement is not: a coarse key could equate two different faces, so it makes the signature unavailable.
    /// </summary>
    private List<string>? Signature(IEnumerable<Reference> references)
    {
        var signatures = new List<string>();
        foreach (var reference in references)
        {
            string? text = null;
            try
            {
                text = reference.ConvertToStableRepresentation(_document);
            }
            catch (Exception)
            {
                if (reference.ElementReferenceType == ElementReferenceType.REFERENCE_TYPE_NONE)
                {
                    text = "whole:" + reference.ElementId + ":" + reference.LinkedElementId;
                }
            }

            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            signatures.Add(text);
        }

        signatures.Sort(StringComparer.Ordinal);
        return signatures;
    }

    private sealed record RevitSelectionState(List<ElementId> Ids, List<Reference> References, bool HasNonHostReferences);

    private List<ElementId> Ids(IReadOnlyList<string> resolvedRefs)
    {
        return resolvedRefs.Select(elementRef => _resolved[elementRef]).ToList();
    }

    private HashSet<string> ToRefs(ICollection<ElementId> ids)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (_document.GetElement(id)?.UniqueId is string elementRef)
            {
                refs.Add(elementRef);
            }
        }

        return refs;
    }

    private List<Document> LinkDocuments()
    {
        if (_linkDocuments is not null)
        {
            return _linkDocuments;
        }

        var documents = new List<Document>();
        foreach (var instance in new FilteredElementCollector(_document).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>())
        {
            var linked = instance.GetLinkDocument();
            if (linked is not null && !documents.Contains(linked))
            {
                documents.Add(linked);
            }
        }

        _linkDocuments = documents;
        return documents;
    }
}
