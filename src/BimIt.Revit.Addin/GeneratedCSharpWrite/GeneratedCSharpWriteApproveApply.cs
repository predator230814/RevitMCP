namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Generated-write approve-and-apply entry. The trusted Revit-local approval click calls this
/// after the Approved decision is recorded. The model and WebView cannot invent a source.
/// <paramref name="revitApplication"/> is the live <c>UIApplication</c> on the Revit thread.
/// </summary>
internal enum GeneratedWriteFailurePresentation
{
    NotApplied,
    CommittedUnverified,
    Indeterminate,
    AlreadyApplied,
}

internal interface IGeneratedCSharpWriteApproveApply
{
    GeneratedCSharpWriteApproveApplyResult ApplyApprovedLocally(
        string documentId,
        string intentRef,
        object revitApplication);
}

internal sealed class GeneratedCSharpWriteApproveApplyResult
{
    public required bool Applied { get; init; }

    public string? Code { get; init; }

    public required string Title { get; init; }

    public required string Message { get; init; }

    public required IReadOnlyList<string> SummaryLines { get; init; }

    public string? TransactionName { get; init; }

    public string? TransactionStatus { get; init; }

    public string? SourceSha256 { get; init; }

    public string? ScriptResult { get; init; }

    /// <summary>Assistant notification token. Not approval authority.</summary>
    public string? OutcomeToken { get; init; }

    /// <summary>BRIDGE-0029 <c>details.reason</c> for <c>CSHARP_WRITE_CONTEXT_STALE</c>. Absent for other failures.</summary>
    public string? Reason { get; init; }

    public static GeneratedCSharpWriteApproveApplyResult Fail(
        string code,
        string message,
        GeneratedWriteFailurePresentation presentation = GeneratedWriteFailurePresentation.NotApplied,
        string? reason = null)
    {
        var (title, token) = presentation switch
        {
            GeneratedWriteFailurePresentation.CommittedUnverified => (
                "La modification a été validée, mais elle n'est pas confirmée",
                "committed_unverified"),
            GeneratedWriteFailurePresentation.Indeterminate => (
                "Le résultat de l'application n'est pas confirmé",
                "indeterminate"),
            GeneratedWriteFailurePresentation.AlreadyApplied => (
                "Cette modification a déjà été appliquée",
                "applied_verified"),
            _ => ("La modification n'a pas été appliquée", "failed"),
        };
        return new GeneratedCSharpWriteApproveApplyResult
        {
            Applied = false,
            Code = code,
            Title = title,
            Message = message,
            SummaryLines = [message],
            OutcomeToken = token,
            Reason = reason,
        };
    }

    public static GeneratedCSharpWriteApproveApplyResult Ok(
        IReadOnlyList<string> summaryLines,
        string transactionName,
        string transactionStatus,
        string sourceSha256,
        string? scriptResult = null)
    {
        return new GeneratedCSharpWriteApproveApplyResult
        {
            Applied = true,
            Title = "Modification appliquée",
            Message = "",
            SummaryLines = summaryLines,
            OutcomeToken = "applied_verified",
            TransactionName = transactionName,
            TransactionStatus = transactionStatus,
            SourceSha256 = sourceSha256,
            ScriptResult = scriptResult,
        };
    }
}
