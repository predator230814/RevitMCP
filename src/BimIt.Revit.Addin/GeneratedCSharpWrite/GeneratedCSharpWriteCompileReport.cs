using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Turns a compiler or policy failure into a domain result. No Revit transaction is opened for either.
/// </summary>
internal static class GeneratedCSharpWriteCompileReport
{
    public const int MaxDiagnostics = 8;

    public static PreviewGeneratedCSharpWriteResult ToResult(string source, CSharpQueryCompilation compilation)
    {
        var policy = compilation.CompileOutcome == CompilerOutcomes.PolicyRejected
            || compilation.Code == CompilerResultCodes.PolicyRejected;
        var kept = Keep(compilation.Diagnostics);
        if (policy)
        {
            var violations = kept.Select(item => new GeneratedCSharpWriteViolation
            {
                Rule = Rule(item),
                Line = item.Line,
                Column = item.Column,
                Message = item.Message
            }).ToArray();
            if (violations.Length == 0)
            {
                violations =
                [
                    new GeneratedCSharpWriteViolation
                    {
                        Rule = "generated C# write policy",
                        Line = 1,
                        Column = 1,
                        Message = "The generated source uses an operation the generated C# write does not allow. Change the approach and do not open a transaction in the generated source."
                    }
                ];
            }

            return Failure(
                "policy_rejected",
                "policy",
                compilation.SourceSha256,
                transactionStarted: false,
                diagnostics: null,
                violations,
                repairAllowed: !violations.Any(DeniesEffect));
        }

        var diagnostics = kept.Select(item => new GeneratedCSharpWriteDiagnostic
        {
            Id = item.Code,
            Severity = "error",
            Line = item.Line,
            Column = item.Column,
            Message = item.Message
        }).ToArray();
        if (diagnostics.Length == 0)
        {
            diagnostics =
            [
                new GeneratedCSharpWriteDiagnostic
                {
                    Id = string.IsNullOrWhiteSpace(compilation.Code) ? CompilerResultCodes.CompileFailed : compilation.Code,
                    Severity = "error",
                    Line = 1,
                    Column = 1,
                    Message = "The generated C# did not compile. No Revit transaction was opened."
                }
            ];
        }

        return Failure("compile_failed", "compile", compilation.SourceSha256, transactionStarted: false, diagnostics, violations: null, repairAllowed: true);
    }

    /// <summary>
    /// A violation that names an effect the generated-write policy forbids, as opposed to an implementation
    /// choice with an allowed equivalent. Names follow the generated C# write policy analyzer.
    /// </summary>
    internal static bool DeniesEffect(GeneratedCSharpWriteViolation violation)
    {
        return (violation.Message ?? "").Contains("outside the generated C# write policy", StringComparison.Ordinal)
            || DeniedEffectRules.Contains(violation.Rule ?? "");
    }

    internal static readonly IReadOnlySet<string> DeniedEffectRules = new HashSet<string>(StringComparer.Ordinal)
    {
        "Save",
        "SaveAs",
        "SaveAsCloudModel",
        "SaveCloudModel",
        "SaveToProjectAsImage",
        "Close",
        "Export",
        "ExportImage",
        "Import",
        "Link",
        "Print",
        "SynchronizeWithCentral",
        "ReloadLatest",
        "EnableWorksharing",
        "EnableCloudWorksharing",
        "LoadFamily",
        "LoadFamilySymbol",
        "EditFamily",
        "OpenDocumentFile",
        "OpenIFCDocument",
        "OpenSharedParameterFile",
        "ExtractPartAtomFromFamilyFile",
        "PurgeReleasedAPIObjects",
        "Reload",
        "Unload",
        "Load",
        "LoadFrom",
        "PrintManager",
        "TransmissionData",
        "ExternalResourceUtils",
        "ExternalResourceServerUtils",
        "ExternalResourceServiceUtils",
        "IExternalResourceServer",
        "WorksharingUtils",
        "Autodesk.Revit.UI",
        "Autodesk.Revit.ApplicationServices",
        "System.IO",
        "System.Net",
        "System.Diagnostics",
        "Microsoft.Win32",
        "Environment",
    };

    internal static PreviewGeneratedCSharpWriteResult Failure(
        string status,
        string phase,
        string? sha,
        bool transactionStarted,
        IReadOnlyList<GeneratedCSharpWriteDiagnostic>? diagnostics,
        IReadOnlyList<GeneratedCSharpWriteViolation>? violations,
        GeneratedCSharpWriteRuntimeDiagnostic? runtime = null,
        bool rolledBack = true,
        string? transactionStatus = null,
        bool repairAllowed = false,
        IReadOnlyDictionary<string, int>? contextUnsupportedReasons = null)
    {
        return new PreviewGeneratedCSharpWriteResult
        {
            IntentRef = "",
            RolledBack = rolledBack,
            TransactionStatus = transactionStatus ?? (transactionStarted ? "rolled_back" : "not_started"),
            SourceSha256 = sha ?? "",
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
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
            TransactionStarted = transactionStarted,
            Diagnostics = diagnostics,
            Violations = violations,
            Runtime = runtime,
            RepairAllowed = repairAllowed,
            ContextUnsupportedReasons = contextUnsupportedReasons
        };
    }

    private static List<CompilerDiagnostic> Keep(IReadOnlyList<CompilerDiagnostic> diagnostics)
    {
        var kept = new List<CompilerDiagnostic>();
        foreach (var diagnostic in diagnostics)
        {
            if (kept.Count == MaxDiagnostics)
            {
                break;
            }

            var message = Clean(diagnostic.Message);
            if (message is null || diagnostic.Line < 0 || diagnostic.Column < 0 || !ValidToken(diagnostic.Code))
            {
                continue;
            }

            kept.Add(new CompilerDiagnostic(diagnostic.Code, diagnostic.Line, diagnostic.Column, message));
        }

        return kept;
    }

    private static string? Clean(string? message)
    {
        var text = CompilerDiagnostic.Flatten(message ?? "");
        if (string.IsNullOrWhiteSpace(text)
            || text.Contains('\\')
            || text.Contains('/')
            || text.Contains(" at ", StringComparison.Ordinal)
            || text.StartsWith("at ", StringComparison.Ordinal)
            || text.Contains(".dll", StringComparison.OrdinalIgnoreCase)
            || text.Contains(".cs", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return text.Length <= 160 ? text : text[..160];
    }

    private static string Rule(CompilerDiagnostic diagnostic)
    {
        const string marker = " is outside";
        var index = diagnostic.Message.IndexOf(marker, StringComparison.Ordinal);
        if (index > 0)
        {
            return diagnostic.Message[..index];
        }

        return diagnostic.Code;
    }

    private static bool ValidToken(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 64)
        {
            return false;
        }

        foreach (var character in value)
        {
            var allowed = character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}

internal static class GeneratedCSharpWriteAttemptTrace
{
    public static void Write(string source, PreviewGeneratedCSharpWriteResult result, string? developer = null)
    {
        try
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RevitMCP");
            Directory.CreateDirectory(directory);
            var diagnostics = JsonSerializer.Serialize(new
            {
                result.Diagnostics,
                result.Violations,
                result.Runtime
            });
            var detail = string.IsNullOrEmpty(developer)
                ? ""
                : "----- developer -----" + Environment.NewLine + developer + Environment.NewLine;
            var body = source.Length <= CompilerProtocol.MaxGeneratedWriteSourceCharacters ? source : source[..CompilerProtocol.MaxGeneratedWriteSourceCharacters];
            File.AppendAllText(
                Path.Combine(directory, "generated-csharp-write-attempt.log"),
                DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture)
                + " sha=" + result.SourceSha256
                + " phase=" + result.Phase
                + " status=" + result.Status
                + " transaction_started=" + (result.TransactionStarted ? "yes" : "no")
                + " repair_allowed=" + (result.RepairAllowed ? "yes" : "no")
                + Environment.NewLine
                + diagnostics
                + Environment.NewLine
                + detail
                + "----- source -----"
                + Environment.NewLine
                + body
                + Environment.NewLine
                + "----- end -----"
                + Environment.NewLine
                + Environment.NewLine);
        }
        catch (Exception)
        {
        }
    }
}
