namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Generated-write approve-and-apply entry. The trusted Revit-local approval click calls this
/// after the Approved decision is recorded. The model and WebView cannot invent a source.
/// <paramref name="revitApplication"/> is the live <c>UIApplication</c> on the Revit thread.
/// </summary>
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

    public static GeneratedCSharpWriteApproveApplyResult Fail(string code, string message)
    {
        return new GeneratedCSharpWriteApproveApplyResult
        {
            Applied = false,
            Code = code,
            Title = "La modification n'a pas été appliquée",
            Message = message,
            SummaryLines = [message],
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
            TransactionName = transactionName,
            TransactionStatus = transactionStatus,
            SourceSha256 = sourceSha256,
            ScriptResult = scriptResult,
        };
    }
}
