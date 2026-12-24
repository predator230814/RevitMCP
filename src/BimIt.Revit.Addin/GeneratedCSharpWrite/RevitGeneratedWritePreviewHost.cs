using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.Compatibility;
using BimIt.Revit.Addin.Identity;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Opens the preview group on the host document only. Reads elements after the inner
/// commit and before the group rollback. A temporary updater and the startup
/// <c>DocumentChanged</c> handler both contribute ids. An element-id census supplies
/// created and deleted ids when those events do not.
/// </summary>
internal sealed class RevitGeneratedWritePreviewHost : IGeneratedWritePreviewHost
{
    private static readonly Guid UpdaterGuid = new("b7c1d2e3-4f50-4a61-9c72-8d0e1f2a3b4c");

    private readonly Document _document;
    private readonly PreviewChangeUpdater _updater;
    private readonly WriteImpactEvidence _evidence = new(canRecover: RevitImpactReader.CanRecover);
    private TransactionGroup? _group;
    private Transaction? _inner;
    private HashSet<string> _before = new(StringComparer.Ordinal);
    private bool _updaterRegistered;

    public RevitGeneratedWritePreviewHost(UIApplication application, Document document)
    {
        _document = document;
        _updater = new PreviewChangeUpdater(application.ActiveAddInId, UpdaterGuid);
    }

    private bool UpdaterAvailable => _updater.Available;

    public List<ObservedWriteObject> Created { get; } = [];

    public List<ObservedWriteObject> Modified { get; } = [];

    public List<ObservedWriteObject> Deleted { get; } = [];

    public int CensusAdded { get; private set; }

    public int UpdaterAdded { get; private set; }

    public int UpdaterModified { get; private set; }

    public bool HostIsModified => _document.IsModified;

    public bool GroupCreated => _group is not null;

    public bool InnerCreated => _inner is not null;

    public void Prepare()
    {
        _before = Collect(_document);
        RegisterUpdater();
    }

    public string StartGroup()
    {
        _group = new TransactionGroup(_document, GeneratedCSharpWriteService.PreviewTransactionName);
        return _group.Start().ToString();
    }

    public string StartInner()
    {
        _inner = new Transaction(_document, GeneratedCSharpWriteService.PreviewTransactionName);
        return _inner.Start().ToString();
    }

    public string CommitInner()
    {
        return _inner is null ? "NotCreated" : _inner.Commit().ToString();
    }

    public void ObserveCommittedState(DocumentChangeProbe.Scope scope)
    {
        UnregisterUpdater();
        UpdaterAdded = _updater.Added.Count;
        UpdaterModified = _updater.Modified.Count;
        DocumentChangeProbe.Supplement(scope, _updater.Added, _updater.Modified, _updater.Deleted);
        var after = Collect(_document);
        var added = new List<string>();
        var deleted = new List<string>();
        foreach (var id in after)
        {
            if (!_before.Contains(id))
            {
                added.Add(id);
            }
        }

        foreach (var id in _before)
        {
            if (!after.Contains(id))
            {
                deleted.Add(id);
            }
        }

        CensusAdded = added.Count;
        DocumentChangeProbe.Supplement(scope, added, null, deleted);
        Created.AddRange(Describe(scope.Added.Ids));
        Modified.AddRange(Describe(scope.Modified.Ids));
        Deleted.AddRange(Describe(scope.Deleted.Ids));
        _evidence.Capture(scope.Modified.Ids, ReadImpact);
    }

    private ImpactSnapshot? ReadImpact(string id, ImpactBudget budget) =>
        TryId(id, out var elementId) ? RevitImpactReader.Read(_document, elementId, budget) : null;

    // Called only on the Ready path, after the group and both transaction wrappers are closed.
    public IReadOnlyList<ElementEvidence> CompareRestored() => _evidence.CompareRestored(ReadImpact);

    public string RollBackGroup()
    {
        if (_group is null)
        {
            return "NotCreated";
        }

        if (_group.GetStatus() == TransactionStatus.Started)
        {
            return _group.RollBack().ToString();
        }

        return _group.GetStatus().ToString();
    }

    public string Abort()
    {
        try
        {
            if (_inner?.GetStatus() == TransactionStatus.Started)
            {
                _inner.RollBack();
            }
        }
        catch
        {
        }

        if (_group is null)
        {
            return "NotCreated";
        }

        if (_group.GetStatus() == TransactionStatus.Started)
        {
            return _group.RollBack().ToString();
        }

        return _group.GetStatus().ToString();
    }

    public void DisposeHost()
    {
        UnregisterUpdater();
        _inner?.Dispose();
        _group?.Dispose();
        _inner = null;
        _group = null;
    }

    public string InnerStatus() => _inner is null ? "NotCreated" : _inner.GetStatus().ToString();

    public bool TransactionOpen => _document.IsModifiable;

    public bool AddedElementsAreGone(IReadOnlyList<string> ids)
    {
        foreach (var id in ids)
        {
            if (!TryId(id, out var elementId) || _document.GetElement(elementId) is not null)
            {
                return false;
            }
        }

        return true;
    }

    public bool DeletedElementsAreBack(IReadOnlyList<string> ids)
    {
        foreach (var id in ids)
        {
            if (!TryId(id, out var elementId) || _document.GetElement(elementId) is null)
            {
                return false;
            }
        }

        return true;
    }

    public string GroupStatus() => _group is null ? "NotCreated" : _group.GetStatus().ToString();

    public int CountExisting(IReadOnlyList<string> ids)
    {
        var count = 0;
        foreach (var id in ids)
        {
            if (TryId(id, out var elementId) && _document.GetElement(elementId) is not null)
            {
                count++;
            }
        }

        return count;
    }

    public int CountInBefore(IReadOnlyList<string> ids) => ids.Count(_before.Contains);

    public (int Extra, int Missing) CompareWithBefore()
    {
        var now = Collect(_document);
        return (now.Count(id => !_before.Contains(id)), _before.Count(id => !now.Contains(id)));
    }

    private void RegisterUpdater()
    {
        if (!UpdaterAvailable)
        {
            return;
        }

        try
        {
            if (UpdaterRegistry.IsUpdaterRegistered(_updater.GetUpdaterId()))
            {
                UpdaterRegistry.UnregisterUpdater(_updater.GetUpdaterId());
            }

            UpdaterRegistry.RegisterUpdater(_updater, isOptional: true);
            UpdaterRegistry.AddTrigger(
                _updater.GetUpdaterId(),
                _document,
                new LogicalOrFilter(new ElementIsElementTypeFilter(false), new ElementIsElementTypeFilter(true)),
                Element.GetChangeTypeAny());
            _updaterRegistered = true;
        }
        catch
        {
            UnregisterUpdater();
        }
    }

    private void UnregisterUpdater()
    {
        if (!_updaterRegistered)
        {
            return;
        }

        try
        {
            if (UpdaterRegistry.IsUpdaterRegistered(_updater.GetUpdaterId()))
            {
                UpdaterRegistry.UnregisterUpdater(_updater.GetUpdaterId());
            }
        }
        catch
        {
        }

        _updaterRegistered = false;
    }

    private List<ObservedWriteObject> Describe(IReadOnlyList<string> ids)
    {
        var objects = new List<ObservedWriteObject>(ids.Count);
        foreach (var id in ids)
        {
            Element? element = null;
            if (TryId(id, out var elementId))
            {
                try
                {
                    element = _document.GetElement(elementId);
                }
                catch
                {
                    element = null;
                }
            }

            objects.Add(Describe(element, id));
        }

        return objects;
    }

    private static ObservedWriteObject Describe(Element? element, string id)
    {
        if (element is null)
        {
            return new ObservedWriteObject { Kind = ObservedWriteKind.Element };
        }

        var kind = ObservedWriteKind.Element;
        var template = false;
        if (element is ParameterFilterElement)
        {
            kind = ObservedWriteKind.ParameterFilter;
        }
        else if (element is View view)
        {
            try
            {
                template = view.IsTemplate;
            }
            catch
            {
                template = false;
            }

            kind = template ? ObservedWriteKind.ViewTemplate : ObservedWriteKind.View;
        }

        string? name = null;
        try
        {
            name = element.Name;
        }
        catch
        {
            name = null;
        }

        if (string.Equals(name, id, StringComparison.Ordinal))
        {
            name = null;
        }

        string? category = null;
        try
        {
            category = element.Category?.Name;
        }
        catch
        {
            category = null;
        }

        return new ObservedWriteObject
        {
            Kind = kind,
            SheetObject = element switch
            {
                ViewSheet => SheetObjectKind.Sheet,
                Viewport => SheetObjectKind.Viewport,
                ScheduleSheetInstance => SheetObjectKind.SchedulePlacement,
                _ => SheetObjectKind.None,
            },
            Name = name,
            Category = category,
            IsTag = element is IndependentTag,
        };
    }

    /// <summary>
    /// Revit does not iterate a collector without a filter. This filter keeps instances
    /// and types, like the preview updater trigger.
    /// </summary>
    private static HashSet<string> Collect(Document document)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var all = new LogicalOrFilter(new ElementIsElementTypeFilter(false), new ElementIsElementTypeFilter(true));
        foreach (Element element in new FilteredElementCollector(document).WherePasses(all))
        {
            ids.Add(RevitElementIds.Format(element.Id));
        }

        return ids;
    }

    private static bool TryId(string text, out ElementId id)
    {
        id = ElementId.InvalidElementId;
        if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        id = new ElementId(value);
        return true;
    }

    private sealed class PreviewChangeUpdater : IUpdater
    {
        private readonly UpdaterId? _id;

        public PreviewChangeUpdater(AddInId? addInId, Guid guid)
        {
            Available = addInId is not null;
            _id = addInId is null ? null : new UpdaterId(addInId, guid);
        }

        public bool Available { get; }

        public List<string> Added { get; } = [];

        public List<string> Modified { get; } = [];

        public List<string> Deleted { get; } = [];

        public void Execute(UpdaterData data)
        {
            try
            {
                Copy(data.GetAddedElementIds(), Added);
                Copy(data.GetModifiedElementIds(), Modified);
                Copy(data.GetDeletedElementIds(), Deleted);
            }
            catch
            {
            }
        }

        public UpdaterId GetUpdaterId() => _id ?? throw new InvalidOperationException();

        public ChangePriority GetChangePriority() => ChangePriority.Views;

        public string GetUpdaterName() => GeneratedCSharpWriteService.PreviewTransactionName;

        public string GetAdditionalInformation() => "Reads preview changes before the group rolls back.";

        private static void Copy(ICollection<ElementId>? ids, List<string> target)
        {
            if (ids is null)
            {
                return;
            }

            foreach (var id in ids)
            {
                var text = RevitElementIds.Format(id);
                if (!target.Contains(text, StringComparer.Ordinal))
                {
                    target.Add(text);
                }
            }
        }
    }
}
