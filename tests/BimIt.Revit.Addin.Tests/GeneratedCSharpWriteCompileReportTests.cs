using System.Text.Json;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class GeneratedCSharpWriteCompileReportTests
{
    [Fact]
    public void Compile_failure_is_a_structured_result_and_opens_no_transaction()
    {
        var diagnostics = new List<CompilerDiagnostic>
        {
            CompilerDiagnostic.Create("CS1061", 4, 12, "'Document' does not contain a definition for 'NotAMember'"),
            CompilerDiagnostic.Create("CS0001", 1, 1, "see C:\\secret\\Compiler.cs"),
            CompilerDiagnostic.Create("CS0002", 2, 1, "at BimIt.Revit.Addin.Secret()")
        };
        for (var i = 0; i < 8; i++)
        {
            diagnostics.Add(CompilerDiagnostic.Create("CS" + (2000 + i), i + 2, 3, "member " + i));
        }

        var compilation = CSharpQueryCompilation.From(CompilerCallResult.Ok(new CompilerResponse
        {
            Outcome = CompilerOutcomes.CompileFailed,
            SourceSha256 = new string('a', 64),
            Diagnostics = diagnostics
        }));
        var result = GeneratedCSharpWriteCompileReport.ToResult("doc.NotAMember();", compilation);

        Assert.Equal("compile_failed", result.Status);
        Assert.Equal("compile", result.Phase);
        Assert.False(result.TransactionStarted);
        Assert.Equal("not_presented", result.PresentationStatus);
        Assert.Equal(new string('a', 64), result.SourceSha256);
        Assert.NotNull(result.Diagnostics);
        Assert.Equal(8, result.Diagnostics!.Count);
        Assert.Equal("CS1061", result.Diagnostics[0].Id);
        Assert.Equal("error", result.Diagnostics[0].Severity);
        Assert.Equal(4, result.Diagnostics[0].Line);
        Assert.Equal(12, result.Diagnostics[0].Column);
        Assert.Contains("NotAMember", result.Diagnostics[0].Message);
        var json = JsonSerializer.Serialize(result, ContractJson.Options);
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\\\\", json, StringComparison.Ordinal);
        Assert.DoesNotContain(" at ", json, StringComparison.Ordinal);

        var service = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs"));
        var preview = service[service.IndexOf("PreviewAsync", StringComparison.Ordinal)..service.IndexOf("ApplyAsync", StringComparison.Ordinal)];
        var compile = preview.IndexOf("CompileGeneratedCSharpWrite", StringComparison.Ordinal);
        var enqueue = preview.IndexOf("EnqueueAsync", StringComparison.Ordinal);
        var present = preview.IndexOf("PresentReviewAsync", StringComparison.Ordinal);
        Assert.True(compile >= 0 && enqueue > compile);
        Assert.Contains("GeneratedCSharpWriteCompileReport.ToResult", preview[..enqueue], StringComparison.Ordinal);
        Assert.True(present > enqueue);
        var approval = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Approval", "ApprovalMessages.cs"));
        Assert.DoesNotContain("generated-csharp-write-attempt", approval, StringComparison.Ordinal);
    }

    [Fact]
    public void Policy_rejection_is_a_structured_violation_and_opens_no_transaction()
    {
        var compilation = CSharpQueryCompilation.From(CompilerCallResult.Ok(new CompilerResponse
        {
            Outcome = CompilerOutcomes.PolicyRejected,
            SourceSha256 = new string('b', 64),
            Diagnostics = [CompilerDiagnostic.Create(CompilerResultCodes.PolicyRejected, 2, 8, "Transaction assignment is outside the generated C# write policy.")]
        }));
        var result = GeneratedCSharpWriteCompileReport.ToResult("return new Transaction(doc, \"x\");", compilation);

        Assert.Equal("policy_rejected", result.Status);
        Assert.Equal("policy", result.Phase);
        Assert.False(result.TransactionStarted);
        var violation = Assert.Single(result.Violations!);
        Assert.Equal("Transaction assignment", violation.Rule);
        Assert.Equal(2, violation.Line);
        Assert.Equal(8, violation.Column);
        Assert.Contains("generated C# write policy", violation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_compile_failure_may_be_repaired()
    {
        var compilation = CSharpQueryCompilation.From(CompilerCallResult.Ok(new CompilerResponse
        {
            Outcome = CompilerOutcomes.CompileFailed,
            SourceSha256 = new string('a', 64),
            Diagnostics = [CompilerDiagnostic.Create("CS1061", 4, 12, "'ElementId' does not contain a definition for 'IntegerValue'")]
        }));

        Assert.True(GeneratedCSharpWriteCompileReport.ToResult("x", compilation).RepairAllowed);
    }

    [Theory]
    [InlineData(true, "System.Reflection is outside the read-only query policy.")]
    [InlineData(true, "dynamic is outside the read-only query policy.")]
    [InlineData(true, "Transaction is outside the read-only query policy.")]
    [InlineData(true, "Activator is outside the read-only query policy.")]
    [InlineData(false, "Save is outside the read-only query policy.")]
    [InlineData(false, "SynchronizeWithCentral is outside the read-only query policy.")]
    [InlineData(false, "Unload is outside the read-only query policy.")]
    [InlineData(false, "LoadFrom is outside the read-only query policy.")]
    [InlineData(false, "Export is outside the read-only query policy.")]
    [InlineData(false, "System.IO is outside the read-only query policy.")]
    [InlineData(false, "System.Net is outside the read-only query policy.")]
    [InlineData(false, "System.Diagnostics is outside the read-only query policy.")]
    [InlineData(false, "Autodesk.Revit.UI is outside the read-only query policy.")]
    [InlineData(false, "NewFamilyInstance is outside the generated C# write policy.")]
    [InlineData(false, "Name assignment is outside the generated C# write policy.")]
    public void A_policy_rejection_is_repairable_only_when_it_names_an_implementation_choice(bool repairable, string message)
    {
        var compilation = CSharpQueryCompilation.From(CompilerCallResult.Ok(new CompilerResponse
        {
            Outcome = CompilerOutcomes.PolicyRejected,
            SourceSha256 = new string('b', 64),
            Diagnostics = [CompilerDiagnostic.Create(CompilerResultCodes.PolicyRejected, 2, 8, message)]
        }));

        Assert.Equal(repairable, GeneratedCSharpWriteCompileReport.ToResult("x", compilation).RepairAllowed);
    }

    [Fact]
    public void One_forbidden_effect_among_repairable_violations_stops_the_repair()
    {
        var compilation = CSharpQueryCompilation.From(CompilerCallResult.Ok(new CompilerResponse
        {
            Outcome = CompilerOutcomes.PolicyRejected,
            SourceSha256 = new string('b', 64),
            Diagnostics =
            [
                CompilerDiagnostic.Create(CompilerResultCodes.PolicyRejected, 2, 8, "dynamic is outside the read-only query policy."),
                CompilerDiagnostic.Create(CompilerResultCodes.PolicyRejected, 3, 8, "SaveAs is outside the read-only query policy."),
            ]
        }));

        Assert.False(GeneratedCSharpWriteCompileReport.ToResult("x", compilation).RepairAllowed);
    }

    [Fact]
    public void Every_denied_effect_rule_is_named_by_the_generated_csharp_write_policy_analyzer()
    {
        var analyzer = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.CompilerHost", "QueryPolicyAnalyzer.cs"));
        foreach (var rule in GeneratedCSharpWriteCompileReport.DeniedEffectRules)
        {
            Assert.Contains("\"" + rule + "\"", analyzer, StringComparison.Ordinal);
        }
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }
}
