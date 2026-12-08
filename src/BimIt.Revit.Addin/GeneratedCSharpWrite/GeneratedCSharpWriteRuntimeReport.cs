using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

internal sealed record GeneratedCSharpWriteRuntimeFailure(
    string Status,
    string Phase,
    string? Message,
    Exception? Exception,
    GeneratedWritePreviewLifecycle? Lifecycle,
    IReadOnlyDictionary<string, int>? UnsupportedReasons = null);

/// <summary>
/// Turns a runtime preview failure into a bounded model result and a full developer
/// record. Only the developer record carries the stack trace.
/// </summary>
internal static class GeneratedCSharpWriteRuntimeReport
{
    public const string LoopBudgetExceeded = "loop_budget_exceeded";

    private const int MaxMessage = 400;
    private const int MaxTypeName = 160;

    private static readonly Regex StackFrame = new(@"\s+at\s+[\w.`<>\[\]+,]+\(", RegexOptions.CultureInvariant);
    private static readonly Regex WindowsPath = new(@"(?:file:/+)?(?:[A-Za-z]:[\\/]|\\\\)[^\s""'<>|]*", RegexOptions.CultureInvariant);
    private static readonly Regex UnixPath = new(@"(?<![\w.])/(?:[^\s/""'<>|]+/)+[^\s""'<>|]*", RegexOptions.CultureInvariant);
    private static readonly Regex AssemblyFile = new(@"[\w.-]+\.(?:dll|exe|pdb)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static GeneratedCSharpWriteRuntimeFailure FromSession(GeneratedWritePreviewSessionResult outcome)
    {
        var life = outcome.Lifecycle;
        var status = outcome.Status switch
        {
            PreviewSessionStatus.PreflightFailed => "preflight_failed",
            PreviewSessionStatus.GroupStartFailed => "transaction_failed",
            PreviewSessionStatus.InnerStartFailed => "transaction_failed",
            PreviewSessionStatus.LoadFailed => "load_failed",
            PreviewSessionStatus.LoopBudgetExceeded => LoopBudgetExceeded,
            PreviewSessionStatus.ExecutionFailed => "execution_failed",
            PreviewSessionStatus.CommitFailed => "commit_failed",
            PreviewSessionStatus.CaptureFailed => "impact_capture_failed",
            PreviewSessionStatus.RollbackFailed => "rollback_failed",
            PreviewSessionStatus.VerifyFailed => "verify_failed",
            PreviewSessionStatus.LinkedDocumentModified => "linked_document_modified",
            _ => "previewed",
        };
        return new GeneratedCSharpWriteRuntimeFailure(status, life.Phase, life.FailureMessage, life.Exception, life);
    }

    public static PreviewGeneratedCSharpWriteResult ToResult(string sha, GeneratedCSharpWriteRuntimeFailure failure)
    {
        var life = failure.Lifecycle;
        var primary = Unwrap(failure.Exception);
        var inner = primary?.InnerException is null ? null : Unwrap(primary.InnerException);
        var message = (failure.Status == LoopBudgetExceeded ? Clean(failure.Message) : null)
            ?? Clean(primary?.Message)
            ?? Clean(failure.Message)
            ?? "The generated write preview failed in phase " + failure.Phase + ".";
        var transactionStarted = life?.InnerStarted == true;
        var rolledBack = life is null || !life.GroupStarted || life.RollbackSucceeded == true;
        var runtime = new GeneratedCSharpWriteRuntimeDiagnostic
        {
            ExceptionType = TypeName(primary),
            Message = message,
            InnerExceptionType = TypeName(inner),
            InnerMessage = Clean(inner?.Message),
            RevitStatus = life?.RevitStatus,
            LoopBudget = life?.LoopBudget,
            LoopCharges = life?.LoopCharges,
            TransactionGroupStarted = life?.GroupStarted == true,
            TransactionStarted = transactionStarted,
            InnerTransactionCommitted = life?.InnerCommitted == true,
            ImpactCaptured = life?.ImpactCaptured == true,
            RollbackAttempted = life?.RollbackAttempted == true,
            RollbackSucceeded = life?.RollbackSucceeded,
            ExternalEffectObserved = life?.ExternalEffectObserved,
        };
        return GeneratedCSharpWriteCompileReport.Failure(
            failure.Status,
            failure.Phase,
            sha,
            transactionStarted,
            diagnostics: null,
            violations: null,
            runtime,
            rolledBack,
            life is null || !life.GroupStarted ? "not_started" : rolledBack ? "rolled_back" : "rollback_failed",
            RepairAllowed(failure),
            failure.UnsupportedReasons);
    }

    /// <summary>
    /// A corrected source may be previewed only when the generated method itself failed and
    /// the add-in saw the full rollback with nothing left behind. Every other case stops.
    /// </summary>
    internal static bool RepairAllowed(GeneratedCSharpWriteRuntimeFailure failure)
    {
        var life = failure.Lifecycle;
        return failure.Status is "execution_failed" or LoopBudgetExceeded
            && failure.Phase == "execute"
            && life is not null
            && life.GroupStarted
            && life.InnerStarted
            && life.AssemblyLoaded
            && life.EntryInvoked
            && life.CommitStatus is null
            && !life.ImpactCaptured
            && life.RollbackAttempted
            && life.RollbackStatus == GeneratedWritePreviewLifecycle.RolledBack
            && life.RollbackSucceeded == true
            && life.ExternalEffectObserved == false;
    }

    public static string DeveloperText(GeneratedCSharpWriteRuntimeFailure failure)
    {
        var text = new StringBuilder();
        text.Append("status=").Append(failure.Status).Append(" phase=").Append(failure.Phase).AppendLine();
        text.AppendLine("policy=accepted compile=succeeded");
        var life = failure.Lifecycle;
        if (life is not null)
        {
            text.Append("preflight_completed=").Append(Flag(life.PreflightCompleted))
                .Append(" group_created=").Append(Flag(life.GroupCreated))
                .Append(" group_start=").Append(life.GroupStartStatus ?? "none")
                .Append(" inner_created=").Append(Flag(life.InnerCreated))
                .Append(" inner_start=").Append(life.InnerStartStatus ?? "none")
                .AppendLine();
            text.Append("assembly_loaded=").Append(Flag(life.AssemblyLoaded))
                .Append(" entry_invoked=").Append(Flag(life.EntryInvoked))
                .Append(" entry_returned=").Append(Flag(life.EntryReturned))
                .Append(" loop_charges=").Append(life.LoopCharges?.ToString() ?? "none")
                .Append('/').Append(life.LoopBudget?.ToString() ?? "none")
                .Append(" entry_ms=").Append(life.EntryMilliseconds?.ToString() ?? "none")
                .Append(" inner_commit=").Append(life.CommitStatus ?? "none")
                .Append(" document_changed_events=").Append(life.DocumentChangedEvents)
                .Append(" impact_captured=").Append(Flag(life.ImpactCaptured))
                .AppendLine();
            text.Append("rollback_attempted=").Append(Flag(life.RollbackAttempted))
                .Append(" rollback_status=").Append(life.RollbackStatus ?? "none")
                .Append(" rollback_succeeded=").Append(life.RollbackSucceeded is null ? "n/a" : Flag(life.RollbackSucceeded.Value))
                .Append(" external_effect_observed=").Append(life.ExternalEffectObserved is null ? "unknown" : Flag(life.ExternalEffectObserved.Value))
                .AppendLine();
            if (failure.Status != "previewed")
            {
                text.Append("repair_allowed=").AppendLine(Flag(RepairAllowed(failure)));
            }

            text.Append("is_modified before=").Append(Flag(life.IsModifiedBefore))
                .Append(" after_commit=").Append(Flag(life.IsModifiedAfterCommit))
                .Append(" after_rollback=").Append(Flag(life.IsModifiedAfterRollback))
                .Append(" end=").Append(Flag(life.IsModifiedAtEnd))
                .AppendLine();
            if (life.Checks.Count > 0)
            {
                text.AppendLine("rollback_checks: check | before | after_commit | after_rollback | result | gate | detail");
                foreach (var check in life.Checks)
                {
                    text.Append("  ").Append(check.Name)
                        .Append(" | ").Append(check.Before)
                        .Append(" | ").Append(check.AfterCommit)
                        .Append(" | ").Append(check.AfterRollback)
                        .Append(" | ").Append(check.Pass ? "PASS" : "FAIL")
                        .Append(" | ").Append(check.Gate ? "gate" : "log")
                        .Append(" | ").AppendLine(check.Detail);
                }
            }
            foreach (var item in life.Events)
            {
                text.Append("  ").AppendLine(item);
            }
        }

        if (!string.IsNullOrEmpty(failure.Message))
        {
            text.Append("message=").AppendLine(failure.Message);
        }

        if (failure.Exception is not null)
        {
            text.AppendLine("exception:");
            text.AppendLine(failure.Exception.ToString());
        }

        return text.ToString();
    }

    public static string DeveloperText(GeneratedWritePreviewLifecycle life)
    {
        return DeveloperText(new GeneratedCSharpWriteRuntimeFailure("previewed", life.Phase, null, null, life));
    }

    internal static string? Clean(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        var text = CompilerDiagnostic.Flatten(message);
        var frame = StackFrame.Match(text);
        if (frame.Success)
        {
            text = text[..frame.Index];
        }

        text = WindowsPath.Replace(text, "[path]");
        text = UnixPath.Replace(text, "[path]");
        text = AssemblyFile.Replace(text, "[file]");
        text = text.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= MaxMessage ? text : text[..MaxMessage];
    }

    private static Exception? Unwrap(Exception? exception)
    {
        while (exception is TargetInvocationException or AggregateException && exception.InnerException is not null)
        {
            exception = exception.InnerException;
        }

        return exception;
    }

    private static string? TypeName(Exception? exception)
    {
        var name = exception?.GetType().FullName;
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        var builder = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            if (char.IsLetterOrDigit(character) || character is '.' or '_' or '+' or '`')
            {
                builder.Append(character);
            }
        }

        var text = builder.ToString();
        return text.Length <= MaxTypeName ? text : text[..MaxTypeName];
    }

    private static string Flag(bool value) => value ? "yes" : "no";

    private static string Flag(bool? value) => value is null ? "unknown" : Flag(value.Value);
}
