using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Autodesk.Revit.DB;
using BimIt.Revit.Addin.CSharpQuery;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// ADR-0030 trusted execution context, frozen at preview. Identities only, never live Revit objects.
/// Element and view identities are ADR-0006 <c>element_ref</c> values (currently <c>Element.UniqueId</c>).
/// Selection order is the CAP-0010 order: unique refs sorted ordinally.
/// </summary>
internal sealed class GeneratedWriteContextSnapshot
{
    public const int DigestSchemaVersion = 1;

    private GeneratedWriteContextSnapshot(
        string documentId,
        string activeViewRef,
        string activeViewName,
        ImmutableArray<string> selectedElementRefs)
    {
        DocumentId = documentId;
        ActiveViewRef = activeViewRef;
        ActiveViewName = activeViewName;
        SelectedElementRefs = selectedElementRefs;
        Digest = ComputeDigest(documentId, activeViewRef, selectedElementRefs);
    }

    public string DocumentId { get; }

    public string ActiveViewRef { get; }

    /// <summary>Display only for the human review. Not part of identity or the digest.</summary>
    public string ActiveViewName { get; }

    public ImmutableArray<string> SelectedElementRefs { get; }

    public int SelectedCount => SelectedElementRefs.Length;

    /// <summary>Lower-case SHA-256 over the canonical identity text. Bound into the intent fingerprint.</summary>
    public string Digest { get; }

    public static GeneratedWriteContextSnapshot Create(
        string documentId,
        string activeViewRef,
        string? activeViewName,
        IEnumerable<string> selectedElementRefs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(activeViewRef);
        ArgumentNullException.ThrowIfNull(selectedElementRefs);
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (var elementRef in selectedElementRefs)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(elementRef, nameof(selectedElementRefs));
            unique.Add(elementRef);
        }

        var ordered = unique.ToArray();
        Array.Sort(ordered, StringComparer.Ordinal);
        return new GeneratedWriteContextSnapshot(
            documentId,
            activeViewRef,
            string.IsNullOrWhiteSpace(activeViewName) ? "" : activeViewName.Trim(),
            ImmutableArray.Create(ordered));
    }

    private static string ComputeDigest(string documentId, string activeViewRef, ImmutableArray<string> selected)
    {
        var text = new StringBuilder();
        text.Append("bimit.generated_write_context.v").Append(DigestSchemaVersion.ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("document\n").Append(documentId).Append('\n');
        text.Append("active_view\n").Append(activeViewRef).Append('\n');
        text.Append("selected\n").Append(selected.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var elementRef in selected)
        {
            text.Append(elementRef).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).ToLowerInvariant();
    }
}

/// <summary>One entry of <c>Selection.GetReferences()</c>, reduced to the facts the capture rule needs.</summary>
internal readonly record struct SelectionReferenceObservation(bool Linked, bool Subelement);

internal readonly record struct GeneratedWriteContextFailure(string Code, string Message);

internal static class GeneratedWriteContextCodes
{
    /// <summary>The selection or active view could not be captured as a host identity at preview.</summary>
    public const string Unavailable = "CSHARP_WRITE_CONTEXT_UNAVAILABLE";

    /// <summary>A frozen identity no longer resolves in the host document at apply.</summary>
    public const string Stale = "CSHARP_WRITE_CONTEXT_STALE";
}

/// <summary>
/// Pure capture and resolution rules. The Revit-facing adapter supplies observations and lookups.
/// </summary>
internal static class GeneratedWriteContextRules
{
    /// <param name="selectedElementRefs">
    /// One entry per id from <c>Selection.GetElementIds()</c>: the resolved host element_ref, or null when
    /// the id does not resolve to a host element with an ADR-0006 identity.
    /// </param>
    /// <param name="references">One entry per <c>Selection.GetReferences()</c> item.</param>
    public static bool TryCapture(
        string documentId,
        string? activeViewRef,
        string? activeViewName,
        IReadOnlyList<string?> selectedElementRefs,
        IReadOnlyList<SelectionReferenceObservation> references,
        out GeneratedWriteContextSnapshot? snapshot,
        out GeneratedWriteContextFailure failure)
    {
        snapshot = null;
        failure = default;
        if (string.IsNullOrWhiteSpace(documentId))
        {
            failure = new GeneratedWriteContextFailure(GeneratedWriteContextCodes.Unavailable, "The host document identity is not available.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(activeViewRef))
        {
            failure = new GeneratedWriteContextFailure(
                GeneratedWriteContextCodes.Unavailable,
                "Revit has no active view in the host document. Open a view and preview again.");
            return false;
        }

        foreach (var reference in references)
        {
            if (reference.Linked)
            {
                failure = new GeneratedWriteContextFailure(
                    GeneratedWriteContextCodes.Unavailable,
                    "The Revit selection contains an element inside a linked model. Generated write receives host elements only. Select host elements and preview again.");
                return false;
            }

            if (reference.Subelement)
            {
                failure = new GeneratedWriteContextFailure(
                    GeneratedWriteContextCodes.Unavailable,
                    "The Revit selection contains a subelement, face, or edge reference. Generated write receives whole host elements only. Select whole elements and preview again.");
                return false;
            }
        }

        foreach (var elementRef in selectedElementRefs)
        {
            if (string.IsNullOrWhiteSpace(elementRef))
            {
                failure = new GeneratedWriteContextFailure(
                    GeneratedWriteContextCodes.Unavailable,
                    "A selected item does not resolve to a host element. Change the selection and preview again.");
                return false;
            }
        }

        snapshot = GeneratedWriteContextSnapshot.Create(documentId, activeViewRef, activeViewName, selectedElementRefs!);
        return true;
    }

    /// <summary>
    /// Resolves fresh native objects for every frozen identity. Never consults the live selection or view.
    /// <paramref name="lookup"/> returns a valid host element for an element_ref, or null.
    /// </summary>
    public static bool TryResolve(
        GeneratedWriteContextSnapshot snapshot,
        string hostDocumentId,
        Func<string, Element?> lookup,
        out GeneratedWriteExecutionInputs? inputs,
        out GeneratedWriteContextFailure failure)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(lookup);
        inputs = null;
        failure = default;
        if (!string.Equals(snapshot.DocumentId, hostDocumentId, StringComparison.Ordinal))
        {
            failure = new GeneratedWriteContextFailure(
                GeneratedWriteContextCodes.Stale,
                "The captured selection belongs to a different Revit document. Nothing was applied.");
            return false;
        }

        if (lookup(snapshot.ActiveViewRef) is not View view)
        {
            failure = new GeneratedWriteContextFailure(
                GeneratedWriteContextCodes.Stale,
                "The view captured at preview no longer exists in the host document. Nothing was applied.");
            return false;
        }

        var elements = new Element[snapshot.SelectedCount];
        for (var index = 0; index < elements.Length; index++)
        {
            if (lookup(snapshot.SelectedElementRefs[index]) is not { } element)
            {
                failure = new GeneratedWriteContextFailure(
                    GeneratedWriteContextCodes.Stale,
                    "An element selected at preview no longer exists in the host document. Nothing was applied.");
                return false;
            }

            elements[index] = element;
        }

        inputs = new GeneratedWriteExecutionInputs(Array.AsReadOnly(elements), view);
        return true;
    }
}
