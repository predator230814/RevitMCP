using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.LinkedModel;

/// <summary>
/// Revit implementation of <see cref="ILinkedModelProbe"/> for one execution on the Revit API thread. It reads facts
/// only. It creates and selects no reference.
/// </summary>
internal sealed class RevitLinkedModelProbe : ILinkedModelProbe
{
    private readonly Document _host;

    public RevitLinkedModelProbe(Document host, string hostDocumentId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrEmpty(hostDocumentId);
        _host = host;
        HostDocumentId = hostDocumentId;
    }

    public string HostDocumentId { get; }

    public LinkedLinkFacts GetLink(string linkInstanceUniqueId)
    {
        var instance = Instance(linkInstanceUniqueId);
        if (instance is null)
        {
            return LinkedLinkFacts.Missing;
        }

        var linked = instance.GetLinkDocument();
        if (linked is null)
        {
            return new LinkedLinkFacts(LinkedLinkStatus.NotLoaded, "");
        }

        var fingerprint = SourceFingerprint(linked, _host.GetElement(instance.GetTypeId()));
        return fingerprint.Length == 0
            ? new LinkedLinkFacts(LinkedLinkStatus.NotLoaded, "")
            : new LinkedLinkFacts(LinkedLinkStatus.Loaded, fingerprint);
    }

    public LinkedElementKind Classify(string linkInstanceUniqueId, string linkedElementUniqueId)
    {
        var linked = Instance(linkInstanceUniqueId)?.GetLinkDocument();
        var element = linked?.GetElement(linkedElementUniqueId);
        return Classify(linked, element, linkedElementUniqueId);
    }

    internal static LinkedElementKind Classify(Document? linked, Element? element, string linkedElementUniqueId)
    {
        if (linked is null
            || element is null
            || !element.IsValidObject
            || !string.Equals(element.UniqueId, linkedElementUniqueId, StringComparison.Ordinal)
            || !element.Document.Equals(linked))
        {
            return LinkedElementKind.NotFound;
        }

        return element switch
        {
            ElementType => LinkedElementKind.ElementType,
            RevitLinkInstance => LinkedElementKind.NestedLink,
            _ => LinkedElementKind.Element,
        };
    }

    /// <summary>
    /// The identity of the linked source content: document lineage, version, save count, and the link type. The
    /// <c>CreationGUID</c> alone is not unique across files, so the version fields are part of the identity. A replaced
    /// file, or the same file saved again and reloaded, changes it. No path is read.
    /// </summary>
    internal static string SourceFingerprint(Document linked, Element? linkType)
    {
        try
        {
            var version = Document.GetDocumentVersion(linked);
            return string.Join(
                "|",
                linked.CreationGUID.ToString("N"),
                version.VersionGUID.ToString("N"),
                version.NumberOfSaves,
                linkType?.UniqueId ?? "");
        }
        catch (Exception)
        {
            return "";
        }
    }

    private RevitLinkInstance? Instance(string uniqueId)
    {
        var instance = _host.GetElement(uniqueId) as RevitLinkInstance;
        return instance is not null
            && instance.IsValidObject
            && string.Equals(instance.UniqueId, uniqueId, StringComparison.Ordinal)
            ? instance
            : null;
    }
}

/// <summary>What <c>Selection.GetReferences()</c> says about linked-model content, as ADR-0032 needs it.</summary>
internal sealed record LinkedSelectionReadout(
    IReadOnlyList<string> WholeRefs,
    int UnsupportedCount,
    IReadOnlyDictionary<string, int> UnsupportedReasons,
    int HostSubelementCount)
{
    public static LinkedSelectionReadout Empty { get; } = new([], 0, new Dictionary<string, int>(), 0);

    /// <summary>True when any linked-model reference (whole or not) is selected.</summary>
    public bool HasLinkedContent => WholeRefs.Count > 0 || UnsupportedCount > 0;

    /// <summary>True when selecting by ids alone would lose part of the selection.</summary>
    public bool HasNonHostContent => HasLinkedContent || HostSubelementCount > 0;
}

/// <summary>
/// Revit access that ADR-0032 adds around <see cref="Selection"/>. Every Revit reference is created from a live element
/// that was proved to belong to the loaded linked document of the named link instance. Revit 2026.5 terminates the
/// process inside <c>Selection.SetReferences</c> for a link reference whose element is not in the instance's document, so
/// nothing is passed to it that this class has not proved (see LINKED_MODEL_REVIT_API_PROBES.md).
/// </summary>
internal static class RevitLinkedSelection
{
    /// <summary>
    /// Read the linked-model part of the selection. Linked children are not in <c>GetElementIds()</c>, so this reads
    /// <c>GetReferences()</c>. Whole linked elements get an ADR-0032 reference. Everything else is counted by reason.
    /// </summary>
    public static LinkedSelectionReadout Read(UIDocument uiDocument, LinkedElementResolver resolver)
    {
        var host = uiDocument.Document;
        var whole = new HashSet<string>(StringComparer.Ordinal);
        var reasons = new Dictionary<string, int>(StringComparer.Ordinal);
        var unsupported = 0;
        var hostSubelements = 0;

        foreach (var reference in uiDocument.Selection.GetReferences())
        {
            var wholeElement = reference.ElementReferenceType == ElementReferenceType.REFERENCE_TYPE_NONE;
            if (reference.LinkedElementId == ElementId.InvalidElementId)
            {
                // A host reference. Whole host elements are in GetElementIds(); only subelements are counted here.
                if (!wholeElement)
                {
                    hostSubelements++;
                }

                continue;
            }

            if (!wholeElement)
            {
                Count(reasons, LinkedSelectionUnsupportedReasons.Subelement);
                unsupported++;
                continue;
            }

            var reason = TryIssue(host, resolver, reference, out var linkedRef);
            if (linkedRef is not null)
            {
                whole.Add(linkedRef);
            }
            else
            {
                Count(reasons, reason);
                unsupported++;
            }
        }

        var ordered = whole.ToList();
        ordered.Sort(StringComparer.Ordinal);
        return new LinkedSelectionReadout(ordered, unsupported, reasons, hostSubelements);
    }

    /// <summary>
    /// Create the Revit reference for a resolved linked element, or null when it cannot be proved safe. The element is
    /// looked up in the linked document of the named instance and must belong to that document.
    /// </summary>
    public static Reference? TryCreateReference(Document host, string linkInstanceUniqueId, string linkedElementUniqueId)
    {
        try
        {
            var instance = host.GetElement(linkInstanceUniqueId) as RevitLinkInstance;
            var linked = instance?.GetLinkDocument();
            var element = linked?.GetElement(linkedElementUniqueId);
            if (instance is null
                || linked is null
                || RevitLinkedModelProbe.Classify(linked, element, linkedElementUniqueId) != LinkedElementKind.Element)
            {
                return null;
            }

            var reference = new Reference(element!).CreateLinkReference(instance);
            return reference is not null
                && reference.ElementId == instance.Id
                && reference.LinkedElementId == element!.Id
                && reference.ElementReferenceType == ElementReferenceType.REFERENCE_TYPE_NONE
                    ? reference
                    : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string TryIssue(Document host, LinkedElementResolver resolver, Reference reference, out string? linkedRef)
    {
        linkedRef = null;
        var instance = host.GetElement(reference.ElementId) as RevitLinkInstance;
        if (instance is null || !instance.IsValidObject)
        {
            return LinkedSelectionUnsupportedReasons.LinkNotFound;
        }

        var linked = instance.GetLinkDocument();
        if (linked is null)
        {
            return LinkedSelectionUnsupportedReasons.LinkNotLoaded;
        }

        var element = linked.GetElement(reference.LinkedElementId);
        if (element is null || !element.IsValidObject)
        {
            return LinkedSelectionUnsupportedReasons.ElementNotFound;
        }

        switch (RevitLinkedModelProbe.Classify(linked, element, element.UniqueId ?? ""))
        {
            case LinkedElementKind.ElementType:
                return LinkedSelectionUnsupportedReasons.ElementType;
            case LinkedElementKind.NestedLink:
                return LinkedSelectionUnsupportedReasons.NestedLink;
            case LinkedElementKind.Element:
                break;
            default:
                return LinkedSelectionUnsupportedReasons.ElementNotFound;
        }

        linkedRef = resolver.Issue(instance.UniqueId ?? "", element.UniqueId ?? "");
        return linkedRef is null ? LinkedSelectionUnsupportedReasons.ReferenceUnavailable : "";
    }

    private static void Count(Dictionary<string, int> reasons, string reason)
    {
        reasons[reason] = reasons.TryGetValue(reason, out var current) ? current + 1 : 1;
    }
}
