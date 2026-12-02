using System.Globalization;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.Identity;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

internal enum PreviewSessionStatus
{
    Ready,
    PreflightFailed,
    GroupStartFailed,
    InnerStartFailed,
    LoadFailed,
    LoopBudgetExceeded,
    ExecutionFailed,
    CommitFailed,
    CaptureFailed,
    RollbackFailed,
    VerifyFailed,
    LinkedDocumentModified,
}

/// <summary>
/// Transaction states are the Revit <c>TransactionStatus</c> names reported by the host.
/// </summary>
internal interface IGeneratedWritePreviewHost
{
    bool HostIsModified { get; }

    bool GroupCreated { get; }

    bool InnerCreated { get; }

    void Prepare();

    string StartGroup();

    string StartInner();

    string CommitInner();

    void ObserveCommittedState(DocumentChangeProbe.Scope scope);

    string RollBackGroup();

    string Abort();

    void DisposeHost();

    bool AddedElementsAreGone(IReadOnlyList<string> ids);

    bool DeletedElementsAreBack(IReadOnlyList<string> ids);

    string GroupStatus();

    string InnerStatus();

    /// <summary>
    /// Whether the host document still has any open transaction.
    /// </summary>
    bool TransactionOpen { get; }

    int CountExisting(IReadOnlyList<string> ids);

    /// <summary>
    /// How many of these ids the element-id snapshot taken before the preview contains.
    /// </summary>
    int CountInBefore(IReadOnlyList<string> ids);

    /// <summary>
    /// Ids present now and absent from the snapshot before the preview, and the reverse.
    /// </summary>
    (int Extra, int Missing) CompareWithBefore();
}

/// <summary>
/// What the preview session observed, step by step. A flag is set only after the step
/// was seen to happen. An exception does not imply that a transaction was not opened.
/// </summary>
internal sealed class GeneratedWritePreviewLifecycle
{
    public const string Started = "Started";
    public const string Committed = "Committed";
    public const string RolledBack = "RolledBack";

    public string Phase { get; set; } = "preflight";

    public bool PreflightCompleted { get; set; }

    public bool GroupCreated { get; set; }

    public string? GroupStartStatus { get; set; }

    public bool GroupStarted => GroupStartStatus == Started;

    public bool InnerCreated { get; set; }

    public string? InnerStartStatus { get; set; }

    public bool InnerStarted => InnerStartStatus == Started;

    public bool AssemblyLoaded { get; set; }

    public bool EntryInvoked { get; set; }

    public bool EntryReturned { get; set; }

    public int? LoopBudget { get; set; }

    public int? LoopCharges { get; set; }

    public bool LoopBudgetExceeded { get; set; }

    public long? EntryMilliseconds { get; set; }

    public string? CommitStatus { get; set; }

    public bool InnerCommitted => CommitStatus == Committed;

    public int DocumentChangedEvents { get; set; }

    public bool ImpactCaptured { get; set; }

    public bool RollbackAttempted { get; set; }

    public string? RollbackStatus { get; set; }

    public bool? RollbackSucceeded { get; set; }

    /// <summary>
    /// Checked only after a rolled-back execution failure. Null means not checked or the check failed.
    /// </summary>
    public bool? ExternalEffectObserved { get; set; }

    public bool? IsModifiedBefore { get; set; }

    public bool? IsModifiedAfterCommit { get; set; }

    public bool? IsModifiedAfterRollback { get; set; }

    public bool? IsModifiedAtEnd { get; set; }

    public string? GroupStatusAfterCommit { get; set; }

    public int EventsAfterRollback { get; set; }

    public List<string> Operations { get; } = [];

    /// <summary>
    /// Every rollback check, evaluated even after an earlier one fails.
    /// </summary>
    public List<RollbackCheck> Checks { get; } = [];

    public string? RevitStatus { get; set; }

    public string? FailureMessage { get; set; }

    public Exception? Exception { get; set; }

    public List<string> Events { get; } = [];

    public void Note(string text)
    {
        Events.Add(DateTimeOffset.UtcNow.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + text);
    }

    public void Observe(CSharpQueryExecutionObserver observer)
    {
        AssemblyLoaded = observer.Loaded;
        EntryInvoked = observer.EntryInvoked;
        EntryReturned = observer.EntryReturned;
        LoopBudgetExceeded = observer.LoopBudgetExceeded;
        if (observer.EntryInvoked)
        {
            LoopBudget = observer.LoopBudget;
            LoopCharges = observer.LoopCharges;
            EntryMilliseconds = observer.EntryMilliseconds;
        }

        Note("assembly loaded=" + Flag(observer.Loaded)
            + " entry invoked=" + Flag(observer.EntryInvoked)
            + " entry returned=" + Flag(observer.EntryReturned)
            + " loop_charges=" + observer.LoopCharges.ToString(CultureInfo.InvariantCulture)
            + "/" + observer.LoopBudget.ToString(CultureInfo.InvariantCulture)
            + " entry_ms=" + observer.EntryMilliseconds.ToString(CultureInfo.InvariantCulture));
        if (observer.FailedPhase is null)
        {
            return;
        }

        if (observer.LoopBudgetExceeded)
        {
            FailureMessage = "The generated code exceeded the generated C# write loop budget of "
                + observer.LoopBudget.ToString(CultureInfo.InvariantCulture)
                + " iterations. Restructure the source so it iterates fewer elements, for example by narrowing collectors before looping.";
        }

        Phase = observer.FailedPhase == CSharpQueryExecutionObserver.LoadPhase
            ? CSharpQueryExecutionObserver.LoadPhase
            : CSharpQueryExecutionObserver.ExecutePhase;
        Exception ??= observer.Exception;
        Note("kernel failed phase=" + observer.FailedPhase + " exception=" + observer.Exception?.GetType().FullName);
    }

    internal static string Flag(bool value) => value ? "yes" : "no";
}

/// <summary>
/// One rollback check. <c>Gate</c> marks the checks that decide <c>rollback_failed</c>.
/// </summary>
internal sealed record RollbackCheck(
    string Name,
    string Before,
    string AfterCommit,
    string AfterRollback,
    bool Pass,
    bool Gate,
    string Detail);

internal readonly record struct GeneratedWritePreviewSessionResult(
    PreviewSessionStatus Status,
    bool InnerCommitted,
    bool GroupRolledBack,
    bool HostUnchanged,
    int Generation,
    DocumentChangeProbe.Scope Scope,
    GeneratedWritePreviewLifecycle Lifecycle);

/// <summary>
/// Commits the generated body inside a host transaction group, lets the host read
/// that state, then rolls the group back. The script does not decide the rollback.
/// Every phase catches its own exception, so the caller receives the failing phase.
/// </summary>
internal static class GeneratedWritePreviewSession
{
    public static GeneratedWritePreviewSessionResult Run(
        IGeneratedWritePreviewHost host,
        Func<GeneratedWritePreviewLifecycle, bool> execute)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(execute);
        var life = new GeneratedWritePreviewLifecycle();
        var generation = DocumentChangeProbe.Generation;
        var scope = DocumentChangeProbe.BeginCapture();
        var unchanged = false;
        try
        {
            bool hostBefore;
            try
            {
                hostBefore = host.HostIsModified;
                life.IsModifiedBefore = hostBefore;
                host.Prepare();
                life.PreflightCompleted = true;
                life.Note("preflight completed");
            }
            catch (Exception ex)
            {
                life.Exception = ex;
                life.Note("preflight threw " + ex.GetType().FullName);
                return Finish(PreviewSessionStatus.PreflightFailed, life, unchanged, generation, scope);
            }

            life.Phase = "transaction_group_start";
            try
            {
                life.GroupStartStatus = host.StartGroup();
            }
            catch (Exception ex)
            {
                life.Exception = ex;
            }

            life.GroupCreated = host.GroupCreated;
            life.Note("group created=" + GeneratedWritePreviewLifecycle.Flag(life.GroupCreated)
                + " start=" + (life.GroupStartStatus ?? "threw"));
            if (!life.GroupStarted)
            {
                life.RevitStatus = life.GroupStartStatus;
                life.FailureMessage ??= "TransactionGroup.Start returned " + (life.GroupStartStatus ?? "no status") + ".";
                Abort(host, life);
                return Finish(PreviewSessionStatus.GroupStartFailed, life, unchanged, generation, scope);
            }

            life.Phase = "transaction_start";
            try
            {
                life.InnerStartStatus = host.StartInner();
            }
            catch (Exception ex)
            {
                life.Exception = ex;
            }

            life.InnerCreated = host.InnerCreated;
            life.Note("inner created=" + GeneratedWritePreviewLifecycle.Flag(life.InnerCreated)
                + " start=" + (life.InnerStartStatus ?? "threw"));
            if (!life.InnerStarted)
            {
                life.RevitStatus = life.InnerStartStatus;
                life.FailureMessage ??= "Transaction.Start returned " + (life.InnerStartStatus ?? "no status") + ".";
                Abort(host, life);
                return Finish(PreviewSessionStatus.InnerStartFailed, life, unchanged, generation, scope);
            }

            life.Phase = "execute";
            bool ran;
            try
            {
                ran = execute(life);
            }
            catch (Exception ex)
            {
                life.Exception ??= ex;
                ran = false;
            }

            life.Note("execute returned=" + GeneratedWritePreviewLifecycle.Flag(ran));
            if (!ran)
            {
                Abort(host, life);
                ObserveAfterAbort(host, life, hostBefore, scope);
                return Finish(
                    life.Phase == CSharpQueryExecutionObserver.LoadPhase
                        ? PreviewSessionStatus.LoadFailed
                        : life.LoopBudgetExceeded
                            ? PreviewSessionStatus.LoopBudgetExceeded
                            : PreviewSessionStatus.ExecutionFailed,
                    life,
                    unchanged,
                    generation,
                    scope);
            }

            life.Phase = "inner_commit";
            try
            {
                life.CommitStatus = host.CommitInner();
            }
            catch (Exception ex)
            {
                life.Exception = ex;
            }

            life.DocumentChangedEvents = scope.Events;
            life.Note("inner commit=" + (life.CommitStatus ?? "threw")
                + " document_changed_events=" + scope.Events.ToString(CultureInfo.InvariantCulture));
            if (!life.InnerCommitted)
            {
                life.RevitStatus = life.CommitStatus;
                life.FailureMessage ??= "Transaction.Commit returned " + (life.CommitStatus ?? "no status") + ".";
                Abort(host, life);
                return Finish(PreviewSessionStatus.CommitFailed, life, unchanged, generation, scope);
            }

            life.IsModifiedAfterCommit = Read(() => host.HostIsModified);
            life.GroupStatusAfterCommit = Read(host.GroupStatus);
            DocumentChangeProbe.Freeze();
            life.Phase = "capture";
            CommitCounts? atCommit;
            try
            {
                host.ObserveCommittedState(scope);
                life.ImpactCaptured = true;
                life.Note("impact captured added=" + scope.Added.Total.ToString(CultureInfo.InvariantCulture)
                    + " modified=" + scope.Modified.Total.ToString(CultureInfo.InvariantCulture)
                    + " deleted=" + scope.Deleted.Total.ToString(CultureInfo.InvariantCulture));
                atCommit = CountAtCommit(host, life, scope);
            }
            catch (Exception ex)
            {
                life.Exception = ex;
                life.Note("capture threw " + ex.GetType().FullName);
                Abort(host, life);
                return Finish(PreviewSessionStatus.CaptureFailed, life, unchanged, generation, scope);
            }

            life.Phase = "rollback";
            life.RollbackAttempted = true;
            try
            {
                life.RollbackStatus = host.RollBackGroup();
            }
            catch (Exception ex)
            {
                life.Exception = ex;
            }

            life.RollbackSucceeded = life.RollbackStatus == GeneratedWritePreviewLifecycle.RolledBack;
            life.IsModifiedAfterRollback = Read(() => host.HostIsModified);
            life.EventsAfterRollback = scope.AllEvents;
            life.Operations.AddRange(scope.Operations);
            life.Note("group rollback=" + (life.RollbackStatus ?? "threw")
                + " is_modified=" + Text(life.IsModifiedAfterRollback)
                + " events=" + scope.AllEvents.ToString(CultureInfo.InvariantCulture)
                + " operations=" + string.Join(",", scope.Operations));
            if (life.RollbackSucceeded != true)
            {
                life.RevitStatus = life.RollbackStatus;
                life.FailureMessage ??= "TransactionGroup.RollBack returned " + (life.RollbackStatus ?? "no status") + ".";
                Abort(host, life);
                return Finish(PreviewSessionStatus.RollbackFailed, life, unchanged, generation, scope);
            }

            life.Phase = "rollback_verify";
            unchanged = life.IsModifiedAfterRollback == hostBefore;
            CheckRollback(host, life, hostBefore, scope, atCommit);
            var failed = life.Checks
                .Where(check => check.Gate && !check.Pass && check.Name != OtherDocumentCheck)
                .Select(check => check.Name)
                .ToList();
            if (failed.Count > 0)
            {
                life.FailureMessage = "The host document did not return to its state before the preview. Failed checks: "
                    + string.Join(", ", failed) + ".";
                return Finish(PreviewSessionStatus.RollbackFailed, life, unchanged, generation, scope);
            }

            life.Phase = "verify";
            if (scope.OtherDocumentEvents > 0)
            {
                life.FailureMessage = "A document other than the host changed during preview.";
                return Finish(PreviewSessionStatus.LinkedDocumentModified, life, unchanged, generation, scope);
            }

            var after = DocumentChangeProbe.Generation;
            if (after != generation)
            {
                life.FailureMessage = "Another document change happened during preview.";
                return Finish(PreviewSessionStatus.RollbackFailed, life, unchanged, after, scope);
            }

            life.Phase = "complete";
            life.Note("preview session complete");
            return Finish(PreviewSessionStatus.Ready, life, unchanged, after, scope);
        }
        finally
        {
            DocumentChangeProbe.EndCapture();
            life.IsModifiedAtEnd = Read(() => host.HostIsModified);
            life.Note("preview end is_modified=" + Text(life.IsModifiedAtEnd));
            try
            {
                host.DisposeHost();
            }
            catch (Exception ex)
            {
                life.Note("dispose threw " + ex.GetType().FullName + ": " + ex.Message);
            }
        }
    }

    private sealed record CommitCounts(int? Added, int? Modified, int? Deleted);

    private static CommitCounts CountAtCommit(
        IGeneratedWritePreviewHost host,
        GeneratedWritePreviewLifecycle life,
        DocumentChangeProbe.Scope scope)
    {
        var counts = new CommitCounts(
            Read(() => host.CountExisting(scope.Added.Ids)),
            Read(() => host.CountExisting(scope.Modified.Ids)),
            Read(() => host.CountExisting(scope.Deleted.Ids)));
        life.Note("after commit is_modified=" + Text(life.IsModifiedAfterCommit)
            + " group=" + (life.GroupStatusAfterCommit ?? "unknown")
            + " added_ids=" + Ids(scope.Added)
            + " modified_ids=" + Ids(scope.Modified)
            + " deleted_ids=" + Ids(scope.Deleted));
        return counts;
    }

    internal const string OtherDocumentCheck = "other_document_events";

    /// <summary>
    /// Evaluates every check and records each one. Revit's own rollback status is the
    /// transactional authority. The gate checks confirm the observable host state around it.
    /// Document.IsModified is telemetry because Revit does not restore it on rollback.
    /// </summary>
    private static void CheckRollback(
        IGeneratedWritePreviewHost host,
        GeneratedWritePreviewLifecycle life,
        bool hostBefore,
        DocumentChangeProbe.Scope scope,
        CommitCounts? atCommit)
    {
        var checks = life.Checks;
        checks.Add(new RollbackCheck(
            "is_modified",
            Text(hostBefore),
            Text(life.IsModifiedAfterCommit),
            Text(life.IsModifiedAfterRollback),
            life.IsModifiedAfterRollback == hostBefore,
            Gate: false,
            "Telemetry only. end=" + Text(Read(() => host.HostIsModified))));
        checks.Add(new RollbackCheck(
            "group_status",
            life.GroupStartStatus ?? "none",
            life.GroupStatusAfterCommit ?? "unknown",
            life.RollbackStatus ?? "none",
            life.RollbackSucceeded == true,
            Gate: true,
            "TransactionGroup.RollBack must return RolledBack."));
        var inner = Read(host.InnerStatus);
        var open = Read(() => host.TransactionOpen);
        checks.Add(new RollbackCheck(
            "inner_transaction_closed",
            "-",
            life.CommitStatus ?? "none",
            (inner ?? "unknown") + " document_transaction_open=" + Text(open),
            inner is not null && inner != "Started" && inner != "Pending" && open == false,
            Gate: true,
            "No transaction may remain open on the host."));
        var rolledBackEvent = life.Operations.Contains("TransactionGroupRolledBack");
        checks.Add(new RollbackCheck(
            "document_changed_events",
            "0",
            life.DocumentChangedEvents.ToString(CultureInfo.InvariantCulture),
            life.EventsAfterRollback.ToString(CultureInfo.InvariantCulture),
            life.DocumentChangedEvents == 0 || rolledBackEvent,
            Gate: false,
            "operations=" + string.Join(",", life.Operations) + " group_rolled_back_event=" + GeneratedWritePreviewLifecycle.Flag(rolledBackEvent)));
        var complete = scope.Added.Total == scope.Added.Ids.Count
            && scope.Modified.Total == scope.Modified.Ids.Count
            && scope.Deleted.Total == scope.Deleted.Ids.Count;
        checks.Add(new RollbackCheck(
            "id_samples_complete",
            "-",
            "added=" + scope.Added.Total + " modified=" + scope.Modified.Total + " deleted=" + scope.Deleted.Total,
            "-",
            complete,
            Gate: true,
            "Every observed id is stored, so each one can be checked."));

        var addedGone = Read(() => host.AddedElementsAreGone(scope.Added.Ids));
        checks.Add(new RollbackCheck(
            "added_elements_gone",
            Present(Read(() => host.CountInBefore(scope.Added.Ids)), scope.Added.Ids.Count),
            Present(atCommit?.Added, scope.Added.Ids.Count),
            Present(Read(() => host.CountExisting(scope.Added.Ids)), scope.Added.Ids.Count),
            addedGone == true,
            Gate: true,
            "ids=" + Ids(scope.Added)));

        var modifiedBefore = Read(() => host.CountInBefore(scope.Modified.Ids));
        var modifiedAfter = Read(() => host.CountExisting(scope.Modified.Ids));
        checks.Add(new RollbackCheck(
            "modified_elements_present",
            Present(modifiedBefore, scope.Modified.Ids.Count),
            Present(atCommit?.Modified, scope.Modified.Ids.Count),
            Present(modifiedAfter, scope.Modified.Ids.Count),
            modifiedBefore is not null && modifiedAfter == modifiedBefore,
            Gate: false,
            "Identity only. The snapshot holds element ids, not values. ids=" + Ids(scope.Modified)));

        var deletedBack = Read(() => host.DeletedElementsAreBack(scope.Deleted.Ids));
        checks.Add(new RollbackCheck(
            "deleted_elements_restored",
            Present(Read(() => host.CountInBefore(scope.Deleted.Ids)), scope.Deleted.Ids.Count),
            Present(atCommit?.Deleted, scope.Deleted.Ids.Count),
            Present(Read(() => host.CountExisting(scope.Deleted.Ids)), scope.Deleted.Ids.Count),
            deletedBack == true,
            Gate: true,
            "ids=" + Ids(scope.Deleted)));

        (int Extra, int Missing)? census = null;
        try
        {
            census = host.CompareWithBefore();
        }
        catch (Exception ex)
        {
            life.Note("census compare threw " + ex.GetType().FullName + ": " + ex.Message);
        }

        checks.Add(new RollbackCheck(
            "element_ids_match_snapshot",
            "snapshot",
            "-",
            census is null ? "unknown" : "extra=" + census.Value.Extra + " missing=" + census.Value.Missing,
            census is { Extra: 0, Missing: 0 },
            Gate: true,
            "All host element ids after the rollback compared with the snapshot before the preview."));

        checks.Add(new RollbackCheck(
            OtherDocumentCheck,
            "0",
            "-",
            scope.OtherDocumentEvents.ToString(CultureInfo.InvariantCulture),
            scope.OtherDocumentEvents == 0,
            Gate: true,
            "DocumentChanged events whose document is not the host."));

        foreach (var check in checks)
        {
            life.Note("check " + check.Name + " result=" + (check.Pass ? "PASS" : "FAIL") + " gate=" + GeneratedWritePreviewLifecycle.Flag(check.Gate));
        }
    }

    private static T? Read<T>(Func<T> read)
        where T : struct
    {
        try
        {
            return read();
        }
        catch
        {
            return null;
        }
    }

    private static string? Read(Func<string> read)
    {
        try
        {
            return read();
        }
        catch
        {
            return null;
        }
    }

    private static string Text(bool? value) => value is null ? "unknown" : GeneratedWritePreviewLifecycle.Flag(value.Value);

    private static string Present(int? count, int total)
    {
        return count is null ? "unknown" : count.Value.ToString(CultureInfo.InvariantCulture) + "/" + total.ToString(CultureInfo.InvariantCulture) + " present";
    }

    private static string Ids(DocumentChangeProbe.IdSample sample)
    {
        var shown = sample.Ids.Take(50).ToList();
        return "[" + string.Join(",", shown) + (sample.Ids.Count > shown.Count ? ",..." : "") + "]";
    }

    private static void Abort(IGeneratedWritePreviewHost host, GeneratedWritePreviewLifecycle life)
    {
        if (!life.GroupStarted)
        {
            return;
        }

        life.RollbackAttempted = true;
        try
        {
            life.RollbackStatus = host.Abort();
        }
        catch (Exception ex)
        {
            life.Note("abort threw " + ex.GetType().FullName + ": " + ex.Message);
        }

        life.RollbackSucceeded = life.RollbackStatus == GeneratedWritePreviewLifecycle.RolledBack;
        life.Note("abort group=" + (life.RollbackStatus ?? "threw"));
    }

    /// <summary>
    /// After a confirmed host-group abort, host DocumentChanged events from the inner
    /// transaction lifecycle are telemetry. Repair is refused only when another document
    /// changed, a transaction remains open, the element-id census shows a residual, or
    /// that residual check could not be completed.
    /// </summary>
    private static void ObserveAfterAbort(
        IGeneratedWritePreviewHost host,
        GeneratedWritePreviewLifecycle life,
        bool hostBefore,
        DocumentChangeProbe.Scope scope)
    {
        if (life.RollbackSucceeded != true)
        {
            return;
        }

        var events = scope.Events;
        var others = scope.OtherDocumentEvents;
        life.DocumentChangedEvents = events;
        life.IsModifiedAfterRollback = Read(() => host.HostIsModified);
        var open = Read(() => host.TransactionOpen);
        (int Extra, int Missing)? census = null;
        try
        {
            census = host.CompareWithBefore();
        }
        catch (Exception ex)
        {
            life.ExternalEffectObserved = null;
            life.Note("after abort census threw " + ex.GetType().FullName + ": " + ex.Message);
            return;
        }

        var residual = census is not { Extra: 0, Missing: 0 };
        life.ExternalEffectObserved = others > 0 || open == true || residual;
        life.Note("after abort document_changed_events=" + events.ToString(CultureInfo.InvariantCulture)
            + " other_document_events=" + others.ToString(CultureInfo.InvariantCulture)
            + " transaction_open=" + Text(open)
            + " census=" + (census is null ? "unknown" : "extra=" + census.Value.Extra + " missing=" + census.Value.Missing)
            + " is_modified before=" + Text(hostBefore) + " now=" + Text(life.IsModifiedAfterRollback));
    }

    private static GeneratedWritePreviewSessionResult Finish(
        PreviewSessionStatus status,
        GeneratedWritePreviewLifecycle life,
        bool unchanged,
        int generation,
        DocumentChangeProbe.Scope scope)
    {
        return new GeneratedWritePreviewSessionResult(
            status,
            life.InnerCommitted,
            life.RollbackSucceeded == true,
            unchanged,
            generation,
            scope,
            life);
    }
}
