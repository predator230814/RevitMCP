namespace BimIt.Revit.Server;

internal static class RunCSharpQueryToolMetadata
{
    public const string Name = "revit_run_csharp_query";

    public const string Title = "Run bounded Revit C# query";

    public const string Description =
        "Runs one bounded read-only C# method body against the active Revit project. Prefer existing MCP primitives, or revit_lookup and revit_read, when they can answer the question. Use revit_api.symbols only when an API signature is uncertain. document_id comes from revit_get_context. The local Revit opt-in must be enabled. The source sees only the accepted host surface: doc, elementRef, and the fixed usings. elementRef returns the element_ref of a host element, and a fixed non-addressable marker for an element of any other document. On a Bridge protocol 32, 33, or 34 connection the source also sees linkedElementRef(RevitLinkInstance instance, Element element), which returns the opaque linked_element_ref of an element of that loaded link (or a fixed marker when the pair is not provable); pass it to revit_ui_interact linked_element_refs and never as an element_ref. Older connections do not offer linkedElementRef. This is not a general-purpose script runner and does not authorize writes.";
}
