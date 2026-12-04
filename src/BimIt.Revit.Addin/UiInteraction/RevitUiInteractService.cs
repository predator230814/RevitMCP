using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.Execution;
using BimIt.Revit.Addin.Identity;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.UiInteraction;

/// <summary>
/// CAP-0022 <c>revit.ui_interact</c>. Trusted product code, run through EXEC-0001. It changes only the Revit selection
/// and the active view's zoom. It opens no transaction, creates no controlled-write intent, and calls no PostCommand,
/// pick, or view-activation API.
/// </summary>
internal sealed class RevitUiInteractService : IRevitUiInteractService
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

    private UiInteractResult Execute(UIApplication application, ValidatedUiInteractRequest request)
    {
        var uiDocument = application.ActiveUIDocument;
        if (uiDocument is null)
        {
            throw new BridgeException(
                CapabilityErrorCodes.NoActiveDocument,
                "No active Revit document is available.");
        }

        var host = new RevitUiInteractHost(uiDocument, _identity.GetId(uiDocument.Document));
        return UiInteractExecutor.Execute(host, request, _metadata.InstanceId);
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
    private List<Document>? _linkDocuments;

    public RevitUiInteractHost(UIDocument uiDocument, string documentId)
    {
        _uiDocument = uiDocument;
        _document = uiDocument.Document;
        DocumentId = documentId;
    }

    public string DocumentId { get; }

    public int DocumentGeneration => DocumentChangeProbe.Generation;

    public UiSelectionSnapshot CaptureSelection()
    {
        var ids = _uiDocument.Selection.GetElementIds().ToList();
        return new UiSelectionSnapshot(ids, ToRefs(ids).Count);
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

    public void RestoreSelection(UiSelectionSnapshot snapshot)
    {
        _uiDocument.Selection.SetElementIds((List<ElementId>)snapshot.Token);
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

        var visible = new HashSet<ElementId>(
            new FilteredElementCollector(_document, view.Id)
                .WherePasses(new ElementIdSetFilter(ids))
                .ToElementIds());
        return resolvedRefs.Where(elementRef => visible.Contains(_resolved[elementRef])).ToList();
    }

    public void ShowInActiveView(IReadOnlyList<string> visibleRefs)
    {
        // Only ids the active view already shows, so Revit has no reason to look for or open another view.
        _uiDocument.ShowElements(Ids(visibleRefs));
    }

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
