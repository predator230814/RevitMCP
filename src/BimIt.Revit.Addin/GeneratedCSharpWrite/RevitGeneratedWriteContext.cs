using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.Capabilities;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Addin.LinkedModel;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Revit adapter for the ADR-0030 and ADR-0033 trusted execution context. Runs only inside the Revit execution
/// dispatcher. The generated source never receives <see cref="UIDocument"/>; it receives native objects resolved from
/// the frozen snapshot. Linked facts reuse <see cref="RevitLinkedModelProbe"/> and never go through handles.
/// </summary>
internal static class RevitGeneratedWriteContext
{
    /// <summary>
    /// Captures host and linked selection identities and the active view immediately before preview.
    /// Host membership comes from <c>Selection.GetElementIds()</c>. <c>GetReferences()</c> classifies whole host
    /// elements, subelements, and whole linked elements. One unsupported member fails the whole capture.
    /// </summary>
    public static bool TryCapture(
        UIDocument uiDocument,
        string documentId,
        out GeneratedWriteContextSnapshot? snapshot,
        out GeneratedWriteContextFailure failure)
    {
        ArgumentNullException.ThrowIfNull(uiDocument);
        var document = uiDocument.Document;
        var selection = uiDocument.Selection;
        var ids = selection.GetElementIds();
        var selected = new List<string?>(ids.Count);
        foreach (var id in ids)
        {
            var element = document.GetElement(id);
            selected.Add(element is null || !element.IsValidObject || string.IsNullOrEmpty(element.UniqueId)
                ? null
                : element.UniqueId);
        }

        var references = new List<SelectionReferenceObservation>();
        foreach (var reference in selection.GetReferences())
        {
            var linked = reference.LinkedElementId != ElementId.InvalidElementId;
            var subelement = reference.ElementReferenceType != ElementReferenceType.REFERENCE_TYPE_NONE;
            references.Add(new SelectionReferenceObservation(
                linked,
                subelement,
                HostElementRef(document, reference),
                linked && !subelement ? ReadLinkedFacts(document, documentId, reference) : null));
        }

        var view = uiDocument.ActiveView;
        var usable = view is not null && view.IsValidObject && !view.IsTemplate;
        return GeneratedWriteContextRules.TryCapture(
            documentId,
            usable ? view!.UniqueId : null,
            usable ? view!.Name : null,
            selected,
            references,
            out snapshot,
            out failure);
    }

    /// <summary>
    /// Resolves fresh native objects from the frozen identities in the host document. The live
    /// selection and live active view are never read here.
    /// </summary>
    public static bool TryResolve(
        Document host,
        string hostDocumentId,
        GeneratedWriteContextSnapshot snapshot,
        out GeneratedWriteExecutionInputs? inputs,
        out GeneratedWriteContextFailure failure)
    {
        ArgumentNullException.ThrowIfNull(host);
        try
        {
            return GeneratedWriteContextRules.TryResolve(
                snapshot,
                hostDocumentId,
                elementRef =>
                {
                    var element = host.GetElement(elementRef);
                    return element is not null && element.IsValidObject ? element : null;
                },
                out inputs,
                out failure,
                new RevitGeneratedWriteLinkedLookup(host, hostDocumentId));
        }
        catch (Exception)
        {
            // Fail closed. Apply calls this after the approval is consumed, so it must not throw
            // past the audited apply path.
            inputs = null;
            failure = new GeneratedWriteContextFailure(
                GeneratedWriteContextCodes.Stale,
                "BIM-IT could not resolve the captured selection or view in the host document. Nothing was applied.");
            return false;
        }
    }

    private static string? HostElementRef(Document host, Reference reference)
    {
        try
        {
            var element = host.GetElement(reference.ElementId);
            return element is not null && element.IsValidObject && !string.IsNullOrEmpty(element.UniqueId)
                ? element.UniqueId
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// ADR-0032 ownership, read here as facts: the element must be in the loaded linked document of this instance.
    /// A failure to read the instance becomes <see cref="LinkedLinkStatus.NotFound"/>.
    /// </summary>
    private static LinkedReferenceFacts? ReadLinkedFacts(Document host, string documentId, Reference reference)
    {
        try
        {
            var instance = host.GetElement(reference.ElementId) as RevitLinkInstance;
            if (instance is null || !instance.IsValidObject)
            {
                return new LinkedReferenceFacts(
                    LinkedLinkStatus.NotFound,
                    "",
                    LinkedElementKind.NotFound,
                    "",
                    "",
                    PatternLinkTransform.Identity);
            }

            var instanceId = instance.UniqueId ?? "";
            var link = new RevitLinkedModelProbe(host, documentId).GetLink(instanceId);
            var elementKind = LinkedElementKind.NotFound;
            var elementId = "";
            if (link.Status == LinkedLinkStatus.Loaded)
            {
                var linked = instance.GetLinkDocument();
                Element? element = null;
                try
                {
                    element = linked?.GetElement(reference.LinkedElementId);
                }
                catch (Exception)
                {
                    element = null;
                }

                elementId = element?.UniqueId ?? "";
                elementKind = RevitLinkedModelProbe.Classify(linked, element, elementId);
            }

            PatternLinkTransform transform;
            try
            {
                transform = RevitPatternLinkedGeometry.Convert(instance.GetTotalTransform());
            }
            catch (Exception)
            {
                transform = new PatternLinkTransform(double.NaN, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            }

            return new LinkedReferenceFacts(link.Status, link.SourceFingerprint, elementKind, instanceId, elementId, transform);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Apply-time facts for frozen raw identities. Never reads the live selection.</summary>
    private sealed class RevitGeneratedWriteLinkedLookup : IGeneratedWriteLinkedLookup
    {
        private readonly Document _host;
        private readonly RevitLinkedModelProbe _probe;

        public RevitGeneratedWriteLinkedLookup(Document host, string hostDocumentId)
        {
            _host = host;
            _probe = new RevitLinkedModelProbe(host, hostDocumentId);
        }

        public RevitLinkInstance? GetInstance(string linkInstanceUniqueId)
        {
            var instance = _host.GetElement(linkInstanceUniqueId) as RevitLinkInstance;
            return instance is not null
                && instance.IsValidObject
                && string.Equals(instance.UniqueId, linkInstanceUniqueId, StringComparison.Ordinal)
                ? instance
                : null;
        }

        public LinkedLinkFacts GetLink(string linkInstanceUniqueId)
        {
            return _probe.GetLink(linkInstanceUniqueId);
        }

        public PatternLinkTransform? GetTransform(string linkInstanceUniqueId)
        {
            var instance = GetInstance(linkInstanceUniqueId);
            if (instance is null)
            {
                return null;
            }

            try
            {
                var transform = RevitPatternLinkedGeometry.Convert(instance.GetTotalTransform());
                return LinkTransformCanonical.IsFinite(transform) ? transform : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public LinkedElementKind GetElement(string linkInstanceUniqueId, string linkedElementUniqueId, out Element? element)
        {
            element = null;
            var linked = GetInstance(linkInstanceUniqueId)?.GetLinkDocument();
            Element? found = null;
            try
            {
                found = linked?.GetElement(linkedElementUniqueId);
            }
            catch (Exception)
            {
                found = null;
            }

            var kind = RevitLinkedModelProbe.Classify(linked, found, linkedElementUniqueId);
            if (kind == LinkedElementKind.Element)
            {
                element = found;
            }

            return kind;
        }
    }
}
