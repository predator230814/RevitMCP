using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Autodesk.Revit.DB;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// ADR-0030 and ADR-0033 trusted execution context, frozen at preview. Identities only, never live Revit objects.
/// Host element and view identities are ADR-0006 <c>element_ref</c> values (currently <c>Element.UniqueId</c>).
/// Host selection order is the CAP-0010 order: unique refs sorted ordinally. Linked pairs are unique by
/// (link instance UniqueId, linked element UniqueId) and sorted ordinally by that pair.
/// </summary>
internal sealed class GeneratedWriteContextSnapshot
{
    public const int DigestSchemaVersion = 2;

    private GeneratedWriteContextSnapshot(
        string documentId,
        string activeViewRef,
        string activeViewName,
        ImmutableArray<string> selectedElementRefs,
        ImmutableArray<LinkedContextEntry> linkedSelection)
    {
        DocumentId = documentId;
        ActiveViewRef = activeViewRef;
        ActiveViewName = activeViewName;
        SelectedElementRefs = selectedElementRefs;
        LinkedSelection = linkedSelection;
        LinkInstanceCount = linkedSelection.Select(entry => entry.LinkInstanceUniqueId).Distinct(StringComparer.Ordinal).Count();
        Digest = ComputeDigest(documentId, activeViewRef, selectedElementRefs, linkedSelection);
    }

    public string DocumentId { get; }

    public string ActiveViewRef { get; }

    /// <summary>Display only for the human review. Not part of identity or the digest.</summary>
    public string ActiveViewName { get; }

    public ImmutableArray<string> SelectedElementRefs { get; }

    public int SelectedCount => SelectedElementRefs.Length;

    /// <summary>ADR-0033 whole linked elements, in snapshot order. Never merged into <see cref="SelectedElementRefs"/>.</summary>
    public ImmutableArray<LinkedContextEntry> LinkedSelection { get; }

    public int LinkedCount => LinkedSelection.Length;

    public int LinkInstanceCount { get; }

    /// <summary>Lower-case SHA-256 over the canonical identity text. Bound into the intent fingerprint.</summary>
    public string Digest { get; }

    public static GeneratedWriteContextSnapshot Create(
        string documentId,
        string activeViewRef,
        string? activeViewName,
        IEnumerable<string> selectedElementRefs,
        IEnumerable<LinkedContextEntry>? linkedSelection = null)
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
            ImmutableArray.Create(ordered),
            OrderLinked(linkedSelection ?? []));
    }

    private static ImmutableArray<LinkedContextEntry> OrderLinked(IEnumerable<LinkedContextEntry> entries)
    {
        var byPair = new Dictionary<(string, string), LinkedContextEntry>();
        var byInstance = new Dictionary<string, LinkedContextEntry>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry, nameof(entries));
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.LinkInstanceUniqueId, nameof(entries));
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.SourceFingerprint, nameof(entries));
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.LinkedElementUniqueId, nameof(entries));
            if (!LinkTransformCanonical.IsFinite(entry.Transform))
            {
                throw new ArgumentException("A linked context transform must be finite.", nameof(entries));
            }

            // One capture reads each link instance once, so every pair of an instance carries the same link facts.
            if (byInstance.TryGetValue(entry.LinkInstanceUniqueId, out var sibling)
                && (!string.Equals(sibling.SourceFingerprint, entry.SourceFingerprint, StringComparison.Ordinal)
                    || !LinkTransformCanonical.Same(sibling.Transform, entry.Transform)))
            {
                throw new ArgumentException("Pairs of one link instance must share its source fingerprint and transform.", nameof(entries));
            }

            byInstance.TryAdd(entry.LinkInstanceUniqueId, entry);
            byPair.TryAdd((entry.LinkInstanceUniqueId, entry.LinkedElementUniqueId), entry);
        }

        var ordered = byPair.Values.ToList();
        ordered.Sort(static (left, right) =>
        {
            var instance = string.CompareOrdinal(left.LinkInstanceUniqueId, right.LinkInstanceUniqueId);
            return instance != 0 ? instance : string.CompareOrdinal(left.LinkedElementUniqueId, right.LinkedElementUniqueId);
        });
        return [.. ordered];
    }

    private static string ComputeDigest(
        string documentId,
        string activeViewRef,
        ImmutableArray<string> selected,
        ImmutableArray<LinkedContextEntry> linked)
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

        text.Append("linked\n").Append(linked.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var entry in linked)
        {
            text.Append(entry.LinkInstanceUniqueId).Append('\n');
            text.Append(entry.SourceFingerprint).Append('\n');
            text.Append(LinkTransformCanonical.Format(entry.Transform)).Append('\n');
            text.Append(entry.LinkedElementUniqueId).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).ToLowerInvariant();
    }
}

/// <summary>
/// One frozen linked pair (ADR-0033): the host link instance, the source it showed at preview, where it was placed, and the
/// whole element of its linked document. No path, handle or live object.
/// </summary>
internal sealed record LinkedContextEntry(
    string LinkInstanceUniqueId,
    string SourceFingerprint,
    PatternLinkTransform Transform,
    string LinkedElementUniqueId);

/// <summary>
/// ADR-0033 canonical transform: the 12 <c>GetTotalTransform()</c> values in <see cref="PatternLinkTransform.Values"/> order,
/// each as 16 lower-case hex digits of its IEEE-754 bits with <c>-0</c> written as <c>+0</c>. Freshness compares this text
/// exactly. There is no tolerance.
/// </summary>
internal static class LinkTransformCanonical
{
    public static string Format(PatternLinkTransform transform)
    {
        return string.Join(
            ",",
            transform.Values.Select(static value =>
                BitConverter.DoubleToInt64Bits(value == 0.0 ? 0.0 : value).ToString("x16", CultureInfo.InvariantCulture)));
    }

    public static bool IsFinite(PatternLinkTransform transform)
    {
        return transform.Values.All(double.IsFinite);
    }

    public static bool Same(PatternLinkTransform left, PatternLinkTransform right)
    {
        return string.Equals(Format(left), Format(right), StringComparison.Ordinal);
    }
}

/// <summary>
/// What the capture rule needs to know about the link instance and linked element behind one whole linked reference.
/// Free of live Revit objects so the classification is unit-testable.
/// </summary>
internal readonly record struct LinkedReferenceFacts(
    LinkedLinkStatus Link,
    string SourceFingerprint,
    LinkedElementKind Element,
    string LinkInstanceUniqueId,
    string LinkedElementUniqueId,
    PatternLinkTransform Transform);

/// <summary>
/// One entry of <c>Selection.GetReferences()</c>, reduced to the facts the capture rule needs.
/// <paramref name="HostElementRef"/> is the host element the reference's <c>ElementId</c> names (the link instance for a
/// linked reference), when it resolves. <paramref name="LinkedFacts"/> is set only for a whole linked reference.
/// </summary>
internal readonly record struct SelectionReferenceObservation(
    bool Linked,
    bool Subelement,
    string? HostElementRef = null,
    LinkedReferenceFacts? LinkedFacts = null);

/// <param name="UnsupportedReasons">Counts by reason when unsupported selection members caused the failure.</param>
/// <param name="StaleReason">The first failed check when a frozen identity no longer resolves.</param>
internal readonly record struct GeneratedWriteContextFailure(
    string Code,
    string Message,
    IReadOnlyDictionary<string, int>? UnsupportedReasons = null,
    string? StaleReason = null);

internal static class GeneratedWriteContextCodes
{
    /// <summary>The selection or active view could not be captured as a host identity at preview.</summary>
    public const string Unavailable = "CSHARP_WRITE_CONTEXT_UNAVAILABLE";

    /// <summary>A frozen identity no longer resolves in the host document at apply.</summary>
    public const string Stale = "CSHARP_WRITE_CONTEXT_STALE";
}

/// <summary>BRIDGE-0029 reasons. Shared names reuse the C1 vocabulary.</summary>
internal static class GeneratedWriteContextReasons
{
    public const string Subelement = LinkedSelectionUnsupportedReasons.Subelement;
    public const string LinkNotFound = LinkedSelectionUnsupportedReasons.LinkNotFound;
    public const string LinkNotLoaded = LinkedSelectionUnsupportedReasons.LinkNotLoaded;
    public const string ElementNotFound = LinkedSelectionUnsupportedReasons.ElementNotFound;
    public const string ElementType = LinkedSelectionUnsupportedReasons.ElementType;
    public const string NestedLink = LinkedSelectionUnsupportedReasons.NestedLink;
    public const string ReferenceUnavailable = LinkedSelectionUnsupportedReasons.ReferenceUnavailable;
    public const string TransformUnavailable = "transform_unavailable";
    public const string SelectionInconsistent = "selection_inconsistent";

    public const string DocumentMismatch = "document_mismatch";
    public const string ActiveViewNotFound = "active_view_not_found";
    public const string HostElementNotFound = "host_element_not_found";
    public const string StaleLinkNotFound = UiInteractTargetReasons.LinkNotFound;
    public const string StaleLinkNotLoaded = UiInteractTargetReasons.LinkNotLoaded;
    public const string LinkSourceChanged = UiInteractTargetReasons.LinkSourceChanged;
    public const string LinkTransformChanged = "link_transform_changed";
    public const string LinkedElementNotFound = UiInteractTargetReasons.LinkedElementNotFound;
    public const string LinkedElementType = UiInteractTargetReasons.LinkedElementType;
    public const string LinkedNestedLink = UiInteractTargetReasons.LinkedNestedLink;
}

/// <summary>
/// Live linked facts for apply-time resolution (ADR-0033 section 4). The Revit implementation never reads the selection.
/// </summary>
internal interface IGeneratedWriteLinkedLookup
{
    /// <summary>The valid host link instance with that UniqueId, or null.</summary>
    RevitLinkInstance? GetInstance(string linkInstanceUniqueId);

    LinkedLinkFacts GetLink(string linkInstanceUniqueId);

    /// <summary>The current total transform, or null when it cannot be read.</summary>
    PatternLinkTransform? GetTransform(string linkInstanceUniqueId);

    /// <summary>The element of that instance's loaded linked document, classified as ADR-0032 section 2 does.</summary>
    LinkedElementKind GetElement(string linkInstanceUniqueId, string linkedElementUniqueId, out Element? element);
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

        var reasons = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var linked = new List<LinkedContextEntry>();
        var hostWhole = new HashSet<string>(StringComparer.Ordinal);
        foreach (var reference in references)
        {
            if (!reference.Linked && !reference.Subelement && reference.HostElementRef is { Length: > 0 } hostRef)
            {
                hostWhole.Add(hostRef);
            }
        }

        var hostIds = new HashSet<string>(selectedElementRefs.OfType<string>(), StringComparer.Ordinal);
        foreach (var reference in references)
        {
            if (reference.Subelement)
            {
                Count(reasons, GeneratedWriteContextReasons.Subelement);
                continue;
            }

            if (!reference.Linked)
            {
                continue;
            }

            // A link instance must never stand in for its linked child: if Selection.GetElementIds() reports the instance
            // and nothing selected the instance as a whole, the selection is inconsistent.
            if (reference.HostElementRef is { Length: > 0 } instanceRef
                && hostIds.Contains(instanceRef)
                && !hostWhole.Contains(instanceRef))
            {
                Count(reasons, GeneratedWriteContextReasons.SelectionInconsistent);
                continue;
            }

            var reason = Classify(reference.LinkedFacts, out var entry);
            if (entry is not null)
            {
                linked.Add(entry);
            }
            else
            {
                Count(reasons, reason);
            }
        }

        if (reasons.Count > 0)
        {
            failure = new GeneratedWriteContextFailure(
                GeneratedWriteContextCodes.Unavailable,
                "The Revit selection contains members that generated write cannot receive ("
                    + string.Join(", ", reasons.Select(item => item.Key + ": " + item.Value.ToString(CultureInfo.InvariantCulture)))
                    + "). Nothing was dropped. Select whole host elements or whole elements of loaded links, and preview again.",
                reasons);
            return false;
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

        snapshot = GeneratedWriteContextSnapshot.Create(documentId, activeViewRef, activeViewName, selectedElementRefs!, linked);
        return true;
    }

    /// <summary>ADR-0033 section 2, steps 1 to 5. Returns the reason, or an empty string and the entry when accepted.</summary>
    internal static string Classify(LinkedReferenceFacts? observed, out LinkedContextEntry? entry)
    {
        entry = null;
        if (observed is not { } facts)
        {
            return GeneratedWriteContextReasons.ReferenceUnavailable;
        }

        switch (facts.Link)
        {
            case LinkedLinkStatus.NotFound:
                return GeneratedWriteContextReasons.LinkNotFound;
            case LinkedLinkStatus.NotLoaded:
                return GeneratedWriteContextReasons.LinkNotLoaded;
        }

        if (string.IsNullOrEmpty(facts.SourceFingerprint))
        {
            return GeneratedWriteContextReasons.LinkNotLoaded;
        }

        switch (facts.Element)
        {
            case LinkedElementKind.ElementType:
                return GeneratedWriteContextReasons.ElementType;
            case LinkedElementKind.NestedLink:
                return GeneratedWriteContextReasons.NestedLink;
            case LinkedElementKind.ReferenceUnavailable:
                return GeneratedWriteContextReasons.ReferenceUnavailable;
            case LinkedElementKind.Element:
                break;
            default:
                return GeneratedWriteContextReasons.ElementNotFound;
        }

        if (!LinkedElementRefCodec.IsSafeUniqueId(facts.LinkInstanceUniqueId)
            || !LinkedElementRefCodec.IsSafeUniqueId(facts.LinkedElementUniqueId))
        {
            return GeneratedWriteContextReasons.ReferenceUnavailable;
        }

        if (!LinkTransformCanonical.IsFinite(facts.Transform))
        {
            return GeneratedWriteContextReasons.TransformUnavailable;
        }

        entry = new LinkedContextEntry(facts.LinkInstanceUniqueId, facts.SourceFingerprint, facts.Transform, facts.LinkedElementUniqueId);
        return "";
    }

    /// <summary>
    /// Resolves fresh native objects for every frozen identity. Never consults the live selection or view.
    /// <paramref name="lookup"/> returns a valid host element for an element_ref, or null.
    /// <paramref name="linkedLookup"/> is required when the snapshot holds linked pairs.
    /// </summary>
    public static bool TryResolve(
        GeneratedWriteContextSnapshot snapshot,
        string hostDocumentId,
        Func<string, Element?> lookup,
        out GeneratedWriteExecutionInputs? inputs,
        out GeneratedWriteContextFailure failure,
        IGeneratedWriteLinkedLookup? linkedLookup = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(lookup);
        inputs = null;
        failure = default;
        if (!string.Equals(snapshot.DocumentId, hostDocumentId, StringComparison.Ordinal))
        {
            failure = Stale(
                GeneratedWriteContextReasons.DocumentMismatch,
                "The captured selection belongs to a different Revit document. Nothing was applied.");
            return false;
        }

        if (lookup(snapshot.ActiveViewRef) is not View view)
        {
            failure = Stale(
                GeneratedWriteContextReasons.ActiveViewNotFound,
                "The view captured at preview no longer exists in the host document. Nothing was applied.");
            return false;
        }

        var elements = new Element[snapshot.SelectedCount];
        for (var index = 0; index < elements.Length; index++)
        {
            if (lookup(snapshot.SelectedElementRefs[index]) is not { } element)
            {
                failure = Stale(
                    GeneratedWriteContextReasons.HostElementNotFound,
                    "An element selected at preview no longer exists in the host document. Nothing was applied.");
                return false;
            }

            elements[index] = element;
        }

        var linked = new (RevitLinkInstance LinkInstance, Element Element)[snapshot.LinkedCount];
        if (linked.Length > 0)
        {
            if (linkedLookup is null)
            {
                failure = Stale(
                    GeneratedWriteContextReasons.StaleLinkNotFound,
                    "BIM-IT could not read the link captured at preview. Nothing was applied.");
                return false;
            }

            if (!TryResolveLinked(snapshot, linkedLookup, linked, out failure))
            {
                return false;
            }
        }

        inputs = new GeneratedWriteExecutionInputs(Array.AsReadOnly(elements), view, Array.AsReadOnly(linked));
        return true;
    }

    /// <summary>ADR-0033 section 4: instance, loaded, same source, same transform, then the element, per pair in order.</summary>
    private static bool TryResolveLinked(
        GeneratedWriteContextSnapshot snapshot,
        IGeneratedWriteLinkedLookup lookup,
        (RevitLinkInstance LinkInstance, Element Element)[] linked,
        out GeneratedWriteContextFailure failure)
    {
        failure = default;
        var instances = new Dictionary<string, RevitLinkInstance>(StringComparer.Ordinal);
        for (var index = 0; index < linked.Length; index++)
        {
            var entry = snapshot.LinkedSelection[index];
            if (!instances.TryGetValue(entry.LinkInstanceUniqueId, out var instance))
            {
                if (!TryResolveInstance(entry, lookup, out instance, out failure))
                {
                    return false;
                }

                instances.Add(entry.LinkInstanceUniqueId, instance!);
            }

            var kind = lookup.GetElement(entry.LinkInstanceUniqueId, entry.LinkedElementUniqueId, out var element);
            var reason = kind switch
            {
                LinkedElementKind.Element when element is not null => null,
                LinkedElementKind.ElementType => GeneratedWriteContextReasons.LinkedElementType,
                LinkedElementKind.NestedLink => GeneratedWriteContextReasons.LinkedNestedLink,
                _ => GeneratedWriteContextReasons.LinkedElementNotFound,
            };
            if (reason is not null)
            {
                failure = Stale(reason, "A linked element selected at preview is no longer available in its link. Nothing was applied.");
                return false;
            }

            linked[index] = (instance!, element!);
        }

        return true;
    }

    private static bool TryResolveInstance(
        LinkedContextEntry entry,
        IGeneratedWriteLinkedLookup lookup,
        out RevitLinkInstance? instance,
        out GeneratedWriteContextFailure failure)
    {
        failure = default;
        instance = lookup.GetInstance(entry.LinkInstanceUniqueId);
        var link = instance is null ? LinkedLinkFacts.Missing : lookup.GetLink(entry.LinkInstanceUniqueId);
        if (instance is null || link.Status == LinkedLinkStatus.NotFound)
        {
            failure = Stale(GeneratedWriteContextReasons.StaleLinkNotFound, "The link captured at preview no longer exists in the host document. Nothing was applied.");
            return false;
        }

        if (link.Status == LinkedLinkStatus.NotLoaded)
        {
            failure = Stale(GeneratedWriteContextReasons.StaleLinkNotLoaded, "The link captured at preview is no longer loaded. Nothing was applied.");
            return false;
        }

        if (!string.Equals(link.SourceFingerprint, entry.SourceFingerprint, StringComparison.Ordinal))
        {
            failure = Stale(GeneratedWriteContextReasons.LinkSourceChanged, "The link captured at preview was reloaded from a different source. Nothing was applied.");
            return false;
        }

        if (lookup.GetTransform(entry.LinkInstanceUniqueId) is not { } transform || !LinkTransformCanonical.Same(transform, entry.Transform))
        {
            failure = Stale(GeneratedWriteContextReasons.LinkTransformChanged, "The link captured at preview was moved. Nothing was applied.");
            return false;
        }

        return true;
    }

    private static GeneratedWriteContextFailure Stale(string reason, string message)
    {
        return new GeneratedWriteContextFailure(GeneratedWriteContextCodes.Stale, message, StaleReason: reason);
    }

    private static void Count(IDictionary<string, int> reasons, string reason)
    {
        reasons[reason] = reasons.TryGetValue(reason, out var current) ? current + 1 : 1;
    }
}
