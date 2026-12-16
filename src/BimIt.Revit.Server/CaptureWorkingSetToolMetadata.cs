namespace BimIt.Revit.Server;

internal static class CaptureWorkingSetToolMetadata
{
    public const string Name = "revit_capture_working_set";

    public const string Title = "Capture a temporary working set";

    public const string Description =
        "Stores identities in the add-in for this server process and document, leaves the Revit model and the selection unchanged, and does not return the member list. The return value of the C# body is a small aggregate. The set is the staged snapshot of host element_ref and linked_element_ref values, not a visibility claim and not a Revit workset. document_id comes from revit_get_context. The local Revit opt-in must be enabled. The source sees doc, elementRef, linkedElementRef, capturedHost, capturedLinked, captureMembers, and the fixed usings. A second captureMembers call stores nothing.";
}
