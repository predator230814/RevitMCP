using System.Text.Json;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Server.Tests;

public sealed class GeneratedCSharpWriteModelResultTests
{
    [Fact]
    public void A_successful_preview_keeps_the_external_client_contract()
    {
        var result = Failure("previewed", "complete");
        var json = GeneratedCSharpWriteModelResult.Json(result);
        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.GetProperty("rolled_back").GetBoolean());
        Assert.Equal("not_started", document.RootElement.GetProperty("transaction_status").GetString());
        Assert.True(document.RootElement.TryGetProperty("intent_ref", out _));
        Assert.True(document.RootElement.TryGetProperty("source_sha256", out _));
        Assert.True(document.RootElement.TryGetProperty("lines", out _));
    }

    [Fact]
    public void Compile_failure_keeps_the_diagnostic_and_drops_transport_noise()
    {
        var result = Failure("compile_failed", "compile");
        var json = GeneratedCSharpWriteModelResult.Json(result);
        using var document = JsonDocument.Parse(json);
        Assert.Equal("compile_failed", document.RootElement.GetProperty("status").GetString());
        Assert.Equal("compile", document.RootElement.GetProperty("phase").GetString());
        var diagnostic = document.RootElement.GetProperty("diagnostics")[0];
        Assert.Equal("CS1061", diagnostic.GetProperty("id").GetString());
        Assert.Equal(4, diagnostic.GetProperty("line").GetInt32());
        Assert.Equal(12, diagnostic.GetProperty("column").GetInt32());
        Assert.Contains("NotAMember", diagnostic.GetProperty("message").GetString());
        Assert.False(document.RootElement.TryGetProperty("intent_ref", out _));
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Policy_rejection_keeps_the_violation()
    {
        var result = new PreviewGeneratedCSharpWriteResult
        {
            IntentRef = "",
            RolledBack = true,
            TransactionStatus = "not_started",
            SourceSha256 = "abc",
            PolicyVersion = 1,
            RevitApiName = "",
            RevitApiVersion = "",
            ScriptResult = "",
            AddedCount = 0,
            ModifiedCount = 0,
            DeletedCount = 0,
            Lines = [],
            ChangeGeneration = 0,
            PresentationStatus = "not_presented",
            Status = "policy_rejected",
            Phase = "policy",
            Violations = [new GeneratedCSharpWriteViolation { Rule = "Transaction assignment", Line = 2, Column = 8, Message = "Transaction assignment is outside the generated C# write policy." }]
        };
        var json = GeneratedCSharpWriteModelResult.Json(result);
        using var document = JsonDocument.Parse(json);
        Assert.Equal("policy_rejected", document.RootElement.GetProperty("status").GetString());
        Assert.Equal("Transaction assignment", document.RootElement.GetProperty("violations")[0].GetProperty("rule").GetString());
    }

    [Fact]
    public void Runtime_failure_projects_the_bounded_runtime_fields_only()
    {
        var result = new PreviewGeneratedCSharpWriteResult
        {
            IntentRef = "",
            RolledBack = true,
            TransactionStatus = "rolled_back",
            SourceSha256 = "abc",
            PolicyVersion = 1,
            RevitApiName = "RevitAPI",
            RevitApiVersion = "26.5.0.0",
            ScriptResult = "",
            AddedCount = 0,
            ModifiedCount = 0,
            DeletedCount = 0,
            Lines = [],
            ChangeGeneration = 0,
            PresentationStatus = "not_presented",
            Status = "commit_failed",
            Phase = "inner_commit",
            TransactionStarted = true,
            Runtime = new GeneratedCSharpWriteRuntimeDiagnostic
            {
                Message = "Transaction.Commit returned RolledBack.",
                RevitStatus = "RolledBack",
                TransactionGroupStarted = true,
                TransactionStarted = true,
                RollbackAttempted = true,
                RollbackSucceeded = true,
            }
        };
        var json = GeneratedCSharpWriteModelResult.Json(result);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("commit_failed", root.GetProperty("status").GetString());
        Assert.Equal("inner_commit", root.GetProperty("phase").GetString());
        Assert.Equal("RolledBack", root.GetProperty("revit_status").GetString());
        Assert.Equal("Transaction.Commit returned RolledBack.", root.GetProperty("message").GetString());
        Assert.True(root.GetProperty("transaction_group_started").GetBoolean());
        Assert.True(root.GetProperty("transaction_started").GetBoolean());
        Assert.False(root.GetProperty("inner_transaction_committed").GetBoolean());
        Assert.False(root.GetProperty("impact_captured").GetBoolean());
        Assert.True(root.GetProperty("rollback_attempted").GetBoolean());
        Assert.True(root.GetProperty("rollback_succeeded").GetBoolean());
        Assert.False(root.TryGetProperty("exception_type", out _));
        Assert.False(root.TryGetProperty("loop_budget", out _));

        var exceeded = GeneratedCSharpWriteModelResult.Json(new PreviewGeneratedCSharpWriteResult
        {
            IntentRef = "",
            RolledBack = true,
            TransactionStatus = "rolled_back",
            SourceSha256 = "abc",
            PolicyVersion = 1,
            RevitApiName = "",
            RevitApiVersion = "",
            ScriptResult = "",
            AddedCount = 0,
            ModifiedCount = 0,
            DeletedCount = 0,
            Lines = [],
            ChangeGeneration = 0,
            PresentationStatus = "not_presented",
            Status = "loop_budget_exceeded",
            Phase = "execute",
            TransactionStarted = true,
            Runtime = new GeneratedCSharpWriteRuntimeDiagnostic { LoopBudget = 5_000_000, LoopCharges = 5_000_001, Message = "exceeded" }
        });
        using var budget = JsonDocument.Parse(exceeded);
        Assert.Equal("loop_budget_exceeded", budget.RootElement.GetProperty("status").GetString());
        Assert.Equal(5_000_000, budget.RootElement.GetProperty("loop_budget").GetInt32());
        Assert.Equal(5_000_001, budget.RootElement.GetProperty("loop_charges").GetInt32());
        Assert.False(budget.RootElement.GetProperty("repair_allowed").GetBoolean());
        Assert.False(budget.RootElement.TryGetProperty("external_effect_observed", out _));

        var repairable = GeneratedCSharpWriteModelResult.Json(new PreviewGeneratedCSharpWriteResult
        {
            IntentRef = "",
            RolledBack = true,
            TransactionStatus = "rolled_back",
            SourceSha256 = "abc",
            PolicyVersion = 1,
            RevitApiName = "",
            RevitApiVersion = "",
            ScriptResult = "",
            AddedCount = 0,
            ModifiedCount = 0,
            DeletedCount = 0,
            Lines = [],
            ChangeGeneration = 0,
            PresentationStatus = "not_presented",
            Status = "execution_failed",
            Phase = "execute",
            TransactionStarted = true,
            RepairAllowed = true,
            Runtime = new GeneratedCSharpWriteRuntimeDiagnostic { RollbackAttempted = true, RollbackSucceeded = true, ExternalEffectObserved = false }
        });
        using var repair = JsonDocument.Parse(repairable);
        Assert.True(repair.RootElement.GetProperty("repair_allowed").GetBoolean());
        Assert.False(repair.RootElement.GetProperty("external_effect_observed").GetBoolean());
        Assert.False(root.TryGetProperty("intent_ref", out _));
        Assert.False(root.TryGetProperty("revit_api_name", out _));
        Assert.False(root.TryGetProperty("runtime", out _));
    }

    private static PreviewGeneratedCSharpWriteResult Failure(string status, string phase)
    {
        return new PreviewGeneratedCSharpWriteResult
        {
            IntentRef = "",
            RolledBack = true,
            TransactionStatus = "not_started",
            SourceSha256 = "abc",
            PolicyVersion = 1,
            RevitApiName = "",
            RevitApiVersion = "",
            ScriptResult = "",
            AddedCount = 0,
            ModifiedCount = 0,
            DeletedCount = 0,
            Lines = [],
            ChangeGeneration = 0,
            PresentationStatus = "not_presented",
            Status = status,
            Phase = phase,
            Diagnostics = [new GeneratedCSharpWriteDiagnostic { Id = "CS1061", Severity = "error", Line = 4, Column = 12, Message = "'Document' does not contain a definition for 'NotAMember'" }]
        };
    }
}
