using Autodesk.Revit.DB;
using BimIt.Revit.Addin.CSharpQuery;

namespace BimIt.Revit.Addin.LinkedModel;

/// <summary>What Revit says about a (link instance, element) pair that generated C# passed to <c>linkedElementRef</c>.</summary>
internal readonly record struct LinkedPairFacts(
    bool BothValid,
    bool InstanceInHost,
    bool LinkLoaded,
    bool ElementInLinkedDocument,
    LinkedElementKind Kind,
    string? InstanceUniqueId,
    string? ElementUniqueId);

/// <summary>
/// The trusted <c>linkedElementRef</c> delegate of CAP-0020 read policy 6 (ADR-0032). Generated C# passes a link
/// instance and an element. It gets back the opaque linked reference only when the element belongs to the loaded
/// linked document of that instance of the host document. Anything else yields a fixed non-addressable marker. The
/// delegate never throws, never returns a bare <c>UniqueId</c>, and creates no Revit <c>Reference</c>.
/// </summary>
internal static class LinkedElementRefHelper
{
    public const string Unavailable = "linked-element-ref-unavailable";

    public static Func<RevitLinkInstance, Element, string> Create(Document host, string hostDocumentId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrEmpty(hostDocumentId);
        var resolver = new LinkedElementResolver(LinkedHandleRegistry.Shared, new RevitLinkedModelProbe(host, hostDocumentId));
        return (instance, element) => Issue(host, resolver, instance, element);
    }

    internal static string Issue(Document host, LinkedElementResolver resolver, RevitLinkInstance? instance, Element? element)
    {
        if (element is null)
        {
            return CSharpQueryElementRef.NullElement;
        }

        try
        {
            var valid = instance is not null && instance.IsValidObject && element.IsValidObject;
            var inHost = valid && host.Equals(instance!.Document);
            var linked = inHost ? instance!.GetLinkDocument() : null;
            var uniqueId = valid ? element.UniqueId : null;
            var inLinked = linked is not null && linked.Equals(element.Document);
            var kind = inLinked && !string.IsNullOrEmpty(uniqueId)
                ? RevitLinkedModelProbe.Classify(linked, element, uniqueId)
                : LinkedElementKind.NotFound;
            return Decide(
                new LinkedPairFacts(valid, inHost, linked is not null, inLinked, kind, instance?.UniqueId, uniqueId),
                resolver);
        }
        catch (Exception)
        {
            return Unavailable;
        }
    }

    /// <summary>The ownership rule for a (link instance, element) pair, free of Revit types so it is unit-testable.</summary>
    internal static string Decide(LinkedPairFacts facts, LinkedElementResolver resolver)
    {
        if (!facts.BothValid
            || !facts.InstanceInHost
            || !facts.LinkLoaded
            || !facts.ElementInLinkedDocument
            || facts.Kind != LinkedElementKind.Element
            || string.IsNullOrEmpty(facts.InstanceUniqueId)
            || string.IsNullOrEmpty(facts.ElementUniqueId))
        {
            return Unavailable;
        }

        return resolver.Issue(facts.InstanceUniqueId, facts.ElementUniqueId) ?? Unavailable;
    }
}
