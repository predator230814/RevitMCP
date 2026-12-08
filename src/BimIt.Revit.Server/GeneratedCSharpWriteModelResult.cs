using System.Text.Json;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Server;

internal static class GeneratedCSharpWriteModelResult
{
    public static object ForModel(PreviewGeneratedCSharpWriteResult result)
    {
        if (result.Status == "compile_failed")
        {
            return new Dictionary<string, object?>
            {
                ["status"] = "compile_failed",
                ["phase"] = "compile",
                ["source_sha256"] = result.SourceSha256,
                ["repair_allowed"] = result.RepairAllowed,
                ["diagnostics"] = (result.Diagnostics ?? []).Select(item => new Dictionary<string, object?>
                {
                    ["id"] = item.Id,
                    ["severity"] = item.Severity,
                    ["line"] = item.Line,
                    ["column"] = item.Column,
                    ["message"] = item.Message
                }).ToArray()
            };
        }

        if (result.Status == "policy_rejected")
        {
            return new Dictionary<string, object?>
            {
                ["status"] = "policy_rejected",
                ["phase"] = "policy",
                ["source_sha256"] = result.SourceSha256,
                ["repair_allowed"] = result.RepairAllowed,
                ["violations"] = (result.Violations ?? []).Select(item => new Dictionary<string, object?>
                {
                    ["rule"] = item.Rule,
                    ["line"] = item.Line,
                    ["column"] = item.Column,
                    ["message"] = item.Message
                }).ToArray()
            };
        }

        if (!string.IsNullOrEmpty(result.Status) && result.Status != "previewed")
        {
            var runtime = result.Runtime;
            var body = new Dictionary<string, object?>
            {
                ["status"] = result.Status,
                ["phase"] = result.Phase,
                ["source_sha256"] = result.SourceSha256,
            };
            Add(body, "exception_type", runtime?.ExceptionType);
            Add(body, "message", runtime?.Message ?? result.Diagnostics?.FirstOrDefault()?.Message);
            Add(body, "inner_exception_type", runtime?.InnerExceptionType);
            Add(body, "inner_message", runtime?.InnerMessage);
            Add(body, "revit_status", runtime?.RevitStatus);
            Add(body, "loop_budget", runtime?.LoopBudget);
            Add(body, "loop_charges", runtime?.LoopCharges);
            body["transaction_group_started"] = runtime?.TransactionGroupStarted ?? false;
            body["transaction_started"] = runtime?.TransactionStarted ?? result.TransactionStarted;
            body["inner_transaction_committed"] = runtime?.InnerTransactionCommitted ?? false;
            body["impact_captured"] = runtime?.ImpactCaptured ?? false;
            body["rollback_attempted"] = runtime?.RollbackAttempted ?? false;
            Add(body, "rollback_succeeded", runtime?.RollbackSucceeded);
            Add(body, "external_effect_observed", runtime?.ExternalEffectObserved);
            body["repair_allowed"] = result.RepairAllowed;
            if (result.ContextUnsupportedReasons is { Count: > 0 } reasons)
            {
                body["context_unsupported_reasons"] = reasons;
            }

            return body;
        }

        return result;
    }

    private static void Add(Dictionary<string, object?> body, string name, object? value)
    {
        if (value is not null)
        {
            body[name] = value;
        }
    }

    public static string Json(PreviewGeneratedCSharpWriteResult result)
    {
        return JsonSerializer.Serialize(ForModel(result), McpJson.Options);
    }
}
