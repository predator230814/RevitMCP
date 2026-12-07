namespace BimIt.Revit.Server;

internal static class GetSelectionToolMetadata
{
    public const string Name = "revit_get_selection";
    public const string Title = "Get Revit Selection";
    public const string Description =
        "Return a bounded deterministic snapshot of elements currently selected in the active Revit document as opaque element references. element_refs holds host elements only. With include_linked=true the result also has a linked block that reports whole elements selected inside loaded Revit links as separate linked_element_refs, a selection_kind (empty, host, linked, mixed), and the exact count of unsupported linked-model selections (faces, edges, nested links, unloaded links) by reason. Never treat a linked_element_ref as an element_ref.";
}
