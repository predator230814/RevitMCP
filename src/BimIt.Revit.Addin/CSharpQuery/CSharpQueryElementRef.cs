using Autodesk.Revit.DB;

namespace BimIt.Revit.Addin.CSharpQuery;

/// <summary>
/// The trusted <c>elementRef</c> delegate handed to generated C#. An <c>element_ref</c> is a host
/// <see cref="Element.UniqueId"/> (ADR-0006). A <c>UniqueId</c> from any other document, a linked model above all, is
/// ambiguous and would be read as a host ref, so the delegate is bound to the host document of the execution (ADR-0032).
/// </summary>
internal static class CSharpQueryElementRef
{
    public const string NullElement = "element-ref-null";

    /// <summary>
    /// Returned for an element owned by a document other than the host. It names no element, so no host lookup resolves
    /// it. A linked element is referenced with the <c>linkedElementRef</c> helper of read policy 6 instead.
    /// </summary>
    public const string ForeignDocument = "element-ref-foreign-document";

    public static Func<Element, string> ForHost(Document host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return element => Reference(host, element);
    }

    public static string Reference(Document host, Element? element)
    {
        if (element is null)
        {
            return NullElement;
        }

        try
        {
            return Decide(element.IsValidObject, element.UniqueId, element.IsValidObject && host.Equals(element.Document));
        }
        catch (Exception)
        {
            return NullElement;
        }
    }

    /// <summary>The ownership rule, free of Revit types so it is unit-testable.</summary>
    internal static string Decide(bool isValid, string? uniqueId, bool ownedByHost)
    {
        if (!isValid || string.IsNullOrEmpty(uniqueId))
        {
            return NullElement;
        }

        return ownedByHost ? uniqueId : ForeignDocument;
    }
}
