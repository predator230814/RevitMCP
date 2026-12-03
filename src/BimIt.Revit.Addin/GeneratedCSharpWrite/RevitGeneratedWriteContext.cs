using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.CSharpQuery;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Revit adapter for the ADR-0030 trusted execution context. Runs only inside the Revit execution
/// dispatcher. The generated source never receives <see cref="UIDocument"/>; it receives native
/// <see cref="Element"/> and <see cref="View"/> objects resolved from the frozen snapshot.
/// </summary>
internal static class RevitGeneratedWriteContext
{
    /// <summary>
    /// Captures the host selection and active view identities immediately before preview.
    /// Membership comes from <c>Selection.GetElementIds()</c> (CAP-0010 surface). <c>GetReferences()</c>
    /// is consulted only to fail closed on linked-model or subelement selections, which that surface
    /// would otherwise hide or report as the host link instance.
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
            references.Add(new SelectionReferenceObservation(
                Linked: reference.LinkedElementId != ElementId.InvalidElementId,
                Subelement: reference.ElementReferenceType != ElementReferenceType.REFERENCE_TYPE_NONE));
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
                out failure);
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
}
