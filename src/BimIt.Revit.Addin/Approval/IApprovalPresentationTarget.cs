namespace BimIt.Revit.Addin.Approval;

/// <summary>
/// One Addin-owned place that can show the current review.
/// Publishing and clearing are presentation. They do not record a decision.
/// </summary>
internal interface IApprovalPresentationTarget
{
    void Publish(string json);

    void Clear();
}

/// <summary>
/// A surface whose show call can succeed before the person can see the review.
/// </summary>
internal interface IApprovalDeliveryTarget : IApprovalPresentationTarget
{
    bool IsDeliverable { get; }
}

internal interface IControlledWriteOutcomePublisher
{
    void Publish(string outcome, string? intentRef, string? documentId, string? summary);
}
