namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// CAP-0021 post-write verification specialized from ADR-0008 decision 15.
/// Authoritative evidence is host <c>DocumentChanged</c> impact observed during apply,
/// compared to the preview intent census. The generated script result is never proof.
/// </summary>
internal static class GeneratedCSharpWriteImpactVerification
{
    public static bool Matches(
        int expectedAdded,
        int expectedDeleted,
        int observedAdded,
        int observedDeleted,
        int otherDocumentEvents)
    {
        return otherDocumentEvents == 0
            && observedAdded == expectedAdded
            && observedDeleted == expectedDeleted;
    }
}
