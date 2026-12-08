using System.Text.Json.Serialization;

namespace BimIt.Revit.Contracts;

public sealed class PreviewGeneratedCSharpWriteRequest
{
    [JsonPropertyName("document_id")]
    public string? DocumentId { get; init; }

    [JsonPropertyName("source")]
    public string? Source { get; init; }
}

public sealed class PreviewGeneratedCSharpWriteResult
{
    [JsonPropertyName("intent_ref")]
    public required string IntentRef { get; init; }

    [JsonPropertyName("rolled_back")]
    public required bool RolledBack { get; init; }

    [JsonPropertyName("transaction_status")]
    public required string TransactionStatus { get; init; }

    [JsonPropertyName("source_sha256")]
    public required string SourceSha256 { get; init; }

    [JsonPropertyName("policy_version")]
    public required int PolicyVersion { get; init; }

    [JsonPropertyName("revit_api_name")]
    public required string RevitApiName { get; init; }

    [JsonPropertyName("revit_api_version")]
    public required string RevitApiVersion { get; init; }

    [JsonPropertyName("script_result")]
    public required string ScriptResult { get; init; }

    [JsonPropertyName("added_count")]
    public required int AddedCount { get; init; }

    [JsonPropertyName("modified_count")]
    public required int ModifiedCount { get; init; }

    [JsonPropertyName("deleted_count")]
    public required int DeletedCount { get; init; }

    [JsonPropertyName("lines")]
    public required IReadOnlyList<string> Lines { get; init; }

    [JsonPropertyName("change_generation")]
    public required long ChangeGeneration { get; init; }

    /// <summary>
    /// Protocol 29 (ADR-0030): number of host elements frozen as <c>selectedElements</c> for this intent.
    /// </summary>
    [JsonPropertyName("selected_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SelectedCount { get; init; }

    /// <summary>
    /// Protocol 29 (ADR-0030): ADR-0006 element_ref of the view frozen as <c>activeView</c> for this intent.
    /// </summary>
    [JsonPropertyName("active_view_ref")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ActiveViewRef { get; init; }

    /// <summary>
    /// Protocol 33 (ADR-0033): number of linked pairs frozen as <c>linkedSelection</c>. 0 for a host-only or empty
    /// selection. Absent when the preview did not capture a context.
    /// </summary>
    [JsonPropertyName("linked_selected_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LinkedSelectedCount { get; init; }

    /// <summary>
    /// Protocol 33: counts by reason when status is <c>context_unavailable</c> because the selection has a member
    /// generated write cannot receive. Absent for a missing or template active view.
    /// </summary>
    [JsonPropertyName("context_unsupported_reasons")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, int>? ContextUnsupportedReasons { get; init; }

    [JsonPropertyName("presentation_status")]
    public required string PresentationStatus { get; init; }

    [JsonPropertyName("status")]
    public string? Status { get; init; }

    [JsonPropertyName("phase")]
    public string? Phase { get; init; }

    [JsonPropertyName("transaction_started")]
    public bool TransactionStarted { get; init; }

    [JsonPropertyName("diagnostics")]
    public IReadOnlyList<GeneratedCSharpWriteDiagnostic>? Diagnostics { get; init; }

    [JsonPropertyName("violations")]
    public IReadOnlyList<GeneratedCSharpWriteViolation>? Violations { get; init; }

    [JsonPropertyName("runtime")]
    public GeneratedCSharpWriteRuntimeDiagnostic? Runtime { get; init; }

    /// <summary>
    /// True only when the add-in knows the failure came from the generated source and left no
    /// effect behind, so a corrected source may be previewed. A missing value means stop.
    /// </summary>
    [JsonPropertyName("repair_allowed")]
    public bool RepairAllowed { get; init; }
}

/// <summary>
/// Bounded runtime failure facts. Messages carry no stack trace and no file path.
/// </summary>
public sealed class GeneratedCSharpWriteRuntimeDiagnostic
{
    [JsonPropertyName("exception_type")]
    public string? ExceptionType { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("inner_exception_type")]
    public string? InnerExceptionType { get; init; }

    [JsonPropertyName("inner_message")]
    public string? InnerMessage { get; init; }

    [JsonPropertyName("revit_status")]
    public string? RevitStatus { get; init; }

    [JsonPropertyName("loop_budget")]
    public int? LoopBudget { get; init; }

    [JsonPropertyName("loop_charges")]
    public int? LoopCharges { get; init; }

    [JsonPropertyName("transaction_group_started")]
    public bool TransactionGroupStarted { get; init; }

    [JsonPropertyName("transaction_started")]
    public bool TransactionStarted { get; init; }

    [JsonPropertyName("inner_transaction_committed")]
    public bool InnerTransactionCommitted { get; init; }

    [JsonPropertyName("impact_captured")]
    public bool ImpactCaptured { get; init; }

    [JsonPropertyName("rollback_attempted")]
    public bool RollbackAttempted { get; init; }

    [JsonPropertyName("rollback_succeeded")]
    public bool? RollbackSucceeded { get; init; }

    /// <summary>
    /// Null when the add-in did not check for document changes after the rollback.
    /// </summary>
    [JsonPropertyName("external_effect_observed")]
    public bool? ExternalEffectObserved { get; init; }
}

public sealed class GeneratedCSharpWriteDiagnostic
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("severity")]
    public string? Severity { get; init; }

    [JsonPropertyName("line")]
    public int Line { get; init; }

    [JsonPropertyName("column")]
    public int Column { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }
}

public sealed class GeneratedCSharpWriteViolation
{
    [JsonPropertyName("rule")]
    public string? Rule { get; init; }

    [JsonPropertyName("line")]
    public int Line { get; init; }

    [JsonPropertyName("column")]
    public int Column { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }
}

public sealed class ApplyGeneratedCSharpWriteRequest
{
    [JsonPropertyName("document_id")]
    public string? DocumentId { get; init; }

    [JsonPropertyName("intent_ref")]
    public string? IntentRef { get; init; }
}

public sealed class ApplyGeneratedCSharpWriteResult
{
    [JsonPropertyName("committed")]
    public required bool Committed { get; init; }

    [JsonPropertyName("transaction_name")]
    public required string TransactionName { get; init; }

    [JsonPropertyName("transaction_status")]
    public required string TransactionStatus { get; init; }

    [JsonPropertyName("source_sha256")]
    public required string SourceSha256 { get; init; }

    [JsonPropertyName("script_result")]
    public required string ScriptResult { get; init; }
}
