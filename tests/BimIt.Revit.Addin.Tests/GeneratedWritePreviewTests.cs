using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.CSharpQuery;
using Xunit;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Addin.Identity;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.Tests;

public sealed class GeneratedWritePreviewTests
{
    [Fact]
    public void Preview_commits_the_inner_change_observes_it_then_rolls_the_group_back()
    {
        DocumentChangeProbe.ResetForTests();
        var before = DocumentChangeProbe.Generation;
        var order = new List<string>();
        var host = new FakePreviewHost(order, emitDuringCommit: true);
        var result = GeneratedWritePreviewSession.Run(host, _ =>
        {
            order.Add("execute");
            return true;
        });

        Assert.Equal(
            ["prepare", "group", "inner", "execute", "commit", "observe", "rollback"],
            order);
        Assert.Equal(PreviewSessionStatus.Ready, result.Status);
        var life = result.Lifecycle;
        Assert.Equal("complete", life.Phase);
        Assert.True(life.PreflightCompleted);
        Assert.True(life.GroupCreated);
        Assert.True(life.GroupStarted);
        Assert.True(life.InnerCreated);
        Assert.True(life.InnerStarted);
        Assert.True(life.InnerCommitted);
        Assert.Equal(1, life.DocumentChangedEvents);
        Assert.True(life.ImpactCaptured);
        Assert.True(life.RollbackAttempted);
        Assert.True(life.RollbackSucceeded);
        Assert.Null(life.Exception);
        Assert.True(result.InnerCommitted);
        Assert.True(result.GroupRolledBack);
        Assert.True(result.HostUnchanged);
        Assert.True(host.SeenWhileElementExisted);
        Assert.Empty(host.Elements);
        Assert.Contains("a", result.Scope.Added.Ids);
        Assert.Equal(0, result.Scope.Deleted.Total);
        Assert.Equal(before, result.Generation);
        Assert.Equal(before, DocumentChangeProbe.Generation);

        DocumentChangeProbe.ObserveIds(["later"], [], []);
        Assert.Equal(before + 1, DocumentChangeProbe.Generation);
    }

    [Fact]
    public void Census_ids_are_kept_when_the_commit_event_does_not_arrive_before_rollback()
    {
        DocumentChangeProbe.ResetForTests();
        var order = new List<string>();
        var host = new FakePreviewHost(order, emitDuringCommit: false);
        var result = GeneratedWritePreviewSession.Run(host, _ => true);

        Assert.Equal(PreviewSessionStatus.Ready, result.Status);
        Assert.True(host.SeenWhileElementExisted);
        Assert.Contains("a", result.Scope.Added.Ids);
        Assert.Empty(host.Elements);
        Assert.True(result.GroupRolledBack);
        Assert.True(result.HostUnchanged);
    }

    [Fact]
    public void Preflight_exception_reports_its_phase_and_type_and_opens_no_transaction()
    {
        DocumentChangeProbe.ResetForTests();
        var order = new List<string>();
        var host = new FakePreviewHost(order, emitDuringCommit: true)
        {
            PrepareThrows = new InvalidOperationException("The collector does not have a filter applied."),
        };
        var ran = false;
        var result = GeneratedWritePreviewSession.Run(host, _ => ran = true);

        Assert.False(ran);
        Assert.Equal(["prepare"], order);
        Assert.Equal(PreviewSessionStatus.PreflightFailed, result.Status);
        var failure = GeneratedCSharpWriteRuntimeReport.FromSession(result);
        Assert.Equal("preflight_failed", failure.Status);
        Assert.Equal("preflight", failure.Phase);
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), failure);
        Assert.Equal("preflight_failed", model.Status);
        Assert.Equal("preflight", model.Phase);
        Assert.False(model.TransactionStarted);
        Assert.Equal("not_started", model.TransactionStatus);
        Assert.NotNull(model.Runtime);
        Assert.Equal("System.InvalidOperationException", model.Runtime.ExceptionType);
        Assert.Equal("The collector does not have a filter applied.", model.Runtime.Message);
        Assert.False(model.Runtime.TransactionGroupStarted);
        Assert.False(model.Runtime.TransactionStarted);
        Assert.False(model.Runtime.RollbackAttempted);
        Assert.Null(model.Runtime.RollbackSucceeded);
    }

    [Fact]
    public void Loop_budget_overrun_during_preview_is_rolled_back_and_reports_the_limit()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRevitApi;
        try
        {
            DocumentChangeProbe.ResetForTests();
            var order = new List<string>();
            var host = new FakePreviewHost(order, emitDuringCommit: true);
            var result = GeneratedWritePreviewSession.Run(host, life =>
            {
                order.Add("execute");
                var observer = new CSharpQueryExecutionObserver();
                var execution = CSharpQueryExecutionKernel.Execute(
                    GeneratedWriteLoopFixtures.AboveFiveMillion(),
                    null,
                    static _ => CSharpQueryElementRef.NullElement,
                    GeneratedCSharpWriteLimits.LoopCharges,
                    observer).Result;
                life.Observe(observer);
                return execution.Success;
            });

            Assert.Equal(["prepare", "group", "inner", "execute", "abort"], order);
            Assert.Equal(PreviewSessionStatus.LoopBudgetExceeded, result.Status);
            Assert.Equal("RolledBack", host.GroupState);
            var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(result));
            Assert.Equal("loop_budget_exceeded", model.Status);
            Assert.Equal("execute", model.Phase);
            Assert.Equal(5_000_000, model.Runtime!.LoopBudget);
            Assert.Equal(5_000_001, model.Runtime.LoopCharges);
            Assert.Contains("loop budget of 5000000 iterations", model.Runtime.Message, StringComparison.Ordinal);
            Assert.Contains("Restructure the source", model.Runtime.Message, StringComparison.Ordinal);
            Assert.False(model.Runtime.ExternalEffectObserved);
            Assert.True(model.RepairAllowed);
            Assert.True(model.Runtime.TransactionGroupStarted);
            Assert.True(model.Runtime.TransactionStarted);
            Assert.False(model.Runtime.InnerTransactionCommitted);
            Assert.True(model.Runtime.RollbackAttempted);
            Assert.True(model.Runtime.RollbackSucceeded);
            Assert.Equal("rolled_back", model.TransactionStatus);
        }
        finally
        {
            AssemblyLoadContext.Default.Resolving -= ResolveRevitApi;
        }
    }

    private static Assembly? ResolveRevitApi(AssemblyLoadContext context, AssemblyName name)
    {
        if (!string.Equals(name.Name, "RevitAPI", StringComparison.Ordinal))
        {
            return null;
        }

        var path = Path.Combine(AppContext.BaseDirectory, "revit-load", "RevitAPI.dll");
        return File.Exists(path) ? Assembly.LoadFrom(path) : null;
    }

    private static byte[] Fixture(string name)
    {
        var resource = typeof(GeneratedWritePreviewTests).Assembly.GetManifestResourceNames()
            .Single(item => item.EndsWith(name, StringComparison.Ordinal));
        using var stream = typeof(GeneratedWritePreviewTests).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException(name);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    [Fact]
    public void Both_census_snapshots_iterate_a_filtered_collector_of_instances_and_types()
    {
        const string filter = "new LogicalOrFilter(new ElementIsElementTypeFilter(false), new ElementIsElementTypeFilter(true))";
        var host = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "RevitGeneratedWritePreviewHost.cs"));
        var prepare = Slice(host, "public void Prepare()", "public string StartGroup()");
        var observe = Slice(host, "public void ObserveCommittedState", "public string RollBackGroup()");
        var collect = Slice(host, "private static HashSet<string> Collect(Document document)", "private static bool TryId");
        var trigger = Slice(host, "UpdaterRegistry.AddTrigger(", "Element.GetChangeTypeAny()");

        Assert.Contains("_before = Collect(_document);", prepare, StringComparison.Ordinal);
        Assert.Contains("var after = Collect(_document);", observe, StringComparison.Ordinal);
        Assert.Contains("var all = " + filter + ";", collect, StringComparison.Ordinal);
        Assert.Contains("new FilteredElementCollector(document).WherePasses(all)", collect, StringComparison.Ordinal);
        Assert.Contains(filter, trigger, StringComparison.Ordinal);
        Assert.DoesNotContain("new FilteredElementCollector(document))", host, StringComparison.Ordinal);
        Assert.Equal(1, host.Split("new FilteredElementCollector(").Length - 1);
    }

    [Fact]
    public void Execution_exception_inside_the_transaction_is_rolled_back_and_reported()
    {
        DocumentChangeProbe.ResetForTests();
        var order = new List<string>();
        var host = new FakePreviewHost(order, emitDuringCommit: true);
        var result = GeneratedWritePreviewSession.Run(host, life =>
        {
            order.Add("execute");
            life.AssemblyLoaded = true;
            life.EntryInvoked = true;
            throw new InvalidOperationException("Revit refused the change.", new ArgumentException("The element id is invalid."));
        });

        Assert.Equal(["prepare", "group", "inner", "execute", "abort"], order);
        Assert.Equal(PreviewSessionStatus.ExecutionFailed, result.Status);
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(result));
        Assert.Equal("execution_failed", model.Status);
        Assert.Equal("execute", model.Phase);
        Assert.True(model.TransactionStarted);
        Assert.Equal("rolled_back", model.TransactionStatus);
        Assert.Equal("System.InvalidOperationException", model.Runtime!.ExceptionType);
        Assert.Equal("Revit refused the change.", model.Runtime.Message);
        Assert.Equal("System.ArgumentException", model.Runtime.InnerExceptionType);
        Assert.Equal("The element id is invalid.", model.Runtime.InnerMessage);
        Assert.True(model.Runtime.TransactionGroupStarted);
        Assert.False(model.Runtime.InnerTransactionCommitted);
        Assert.True(model.Runtime.RollbackAttempted);
        Assert.True(model.Runtime.RollbackSucceeded);
        Assert.False(model.Runtime.ExternalEffectObserved);
        Assert.True(model.RepairAllowed);
        Assert.Contains("repair_allowed=yes", GeneratedCSharpWriteRuntimeReport.DeveloperText(GeneratedCSharpWriteRuntimeReport.FromSession(result)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("rollback_not_confirmed")]
    [InlineData("rollback_left_started")]
    [InlineData("other_document_changed")]
    [InlineData("residual_after_abort")]
    public void Execution_failure_without_a_clean_confirmed_rollback_is_not_repairable(string label)
    {
        DocumentChangeProbe.ResetForTests();
        var host = label switch
        {
            "rollback_not_confirmed" => new FakePreviewHost([], emitDuringCommit: true) { AbortResult = "Pending" },
            "rollback_left_started" => new FakePreviewHost([], emitDuringCommit: true) { AbortResult = "Started" },
            "residual_after_abort" => new FakePreviewHost([], emitDuringCommit: true) { LeaveAddedAfterAbort = true },
            _ => new FakePreviewHost([], emitDuringCommit: true),
        };
        var result = GeneratedWritePreviewSession.Run(host, life =>
        {
            life.AssemblyLoaded = true;
            life.EntryInvoked = true;
            if (label == "other_document_changed")
            {
                DocumentChangeProbe.ObserveIds([], ["9"], [], otherDocument: "other");
            }

            if (label == "residual_after_abort")
            {
                host.Elements.Add("leftover");
            }

            throw new ArgumentException("bad enum value");
        });

        Assert.Equal(PreviewSessionStatus.ExecutionFailed, result.Status);
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(result));
        Assert.Equal("execution_failed", model.Status);
        Assert.False(model.RepairAllowed);
        switch (label)
        {
            case "rollback_not_confirmed":
            case "rollback_left_started":
                Assert.False(model.Runtime!.RollbackSucceeded);
                Assert.Null(model.Runtime.ExternalEffectObserved);
                break;
            default:
                Assert.True(model.Runtime!.RollbackSucceeded);
                Assert.True(model.Runtime.ExternalEffectObserved);
                break;
        }
    }

    [Fact]
    public void A_changed_modified_flag_alone_still_allows_runtime_repair()
    {
        DocumentChangeProbe.ResetForTests();
        var result = GeneratedWritePreviewSession.Run(
            new FakePreviewHost([], emitDuringCommit: true) { ModifiedAfterAbort = false },
            life =>
            {
                life.AssemblyLoaded = true;
                life.EntryInvoked = true;
                throw new ArgumentException("bad enum value");
            });

        Assert.Equal(PreviewSessionStatus.ExecutionFailed, result.Status);
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(result));
        Assert.True(model.Runtime!.RollbackSucceeded);
        Assert.False(model.Runtime.ExternalEffectObserved);
        Assert.True(model.RepairAllowed);
    }

    [Fact]
    public void A_host_document_changed_event_during_abort_still_allows_runtime_repair()
    {
        DocumentChangeProbe.ResetForTests();
        var result = GeneratedWritePreviewSession.Run(
            new FakePreviewHost([], emitDuringCommit: true),
            life =>
            {
                life.AssemblyLoaded = true;
                life.EntryInvoked = true;
                DocumentChangeProbe.ObserveIds(["a"], [], [], "TransactionRolledBack");
                throw new InvalidOperationException("The view type does not support Visibility/Graphics Overriddes.");
            });

        Assert.Equal(PreviewSessionStatus.ExecutionFailed, result.Status);
        Assert.Equal(1, result.Lifecycle.DocumentChangedEvents);
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(result));
        Assert.True(model.Runtime!.RollbackSucceeded);
        Assert.False(model.Runtime.ExternalEffectObserved);
        Assert.True(model.RepairAllowed);
    }

    [Fact]
    public void Load_commit_and_capture_failures_are_never_repairable()
    {
        DocumentChangeProbe.ResetForTests();
        var outside = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true), _ => throw new InvalidOperationException("host"));
        Assert.Equal(PreviewSessionStatus.ExecutionFailed, outside.Status);
        Assert.False(GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(outside)).RepairAllowed);

        DocumentChangeProbe.ResetForTests();
        var load = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true), life =>
        {
            life.Phase = "load";
            return false;
        });
        Assert.Equal(PreviewSessionStatus.LoadFailed, load.Status);
        Assert.False(GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(load)).RepairAllowed);

        DocumentChangeProbe.ResetForTests();
        var commit = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true) { CommitResult = "RolledBack" }, _ => true);
        Assert.False(GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(commit)).RepairAllowed);

        DocumentChangeProbe.ResetForTests();
        var capture = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true) { ObserveThrows = new InvalidOperationException("x") }, _ => true);
        Assert.False(GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(capture)).RepairAllowed);

        DocumentChangeProbe.ResetForTests();
        var preflight = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true) { PrepareThrows = new InvalidOperationException("x") }, _ => true);
        Assert.False(GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(preflight)).RepairAllowed);
    }

    [Fact]
    public void Inner_commit_failure_keeps_the_revit_status_and_rolls_the_group_back()
    {
        DocumentChangeProbe.ResetForTests();
        var order = new List<string>();
        var host = new FakePreviewHost(order, emitDuringCommit: true) { CommitResult = "RolledBack" };
        var result = GeneratedWritePreviewSession.Run(host, _ => true);

        Assert.Equal(["prepare", "group", "inner", "commit", "abort"], order);
        Assert.Equal(PreviewSessionStatus.CommitFailed, result.Status);
        Assert.Equal("RolledBack", host.GroupState);
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(result));
        Assert.Equal("commit_failed", model.Status);
        Assert.Equal("inner_commit", model.Phase);
        Assert.Equal("RolledBack", model.Runtime!.RevitStatus);
        Assert.Equal("Transaction.Commit returned RolledBack.", model.Runtime.Message);
        Assert.Null(model.Runtime.ExceptionType);
        Assert.True(model.Runtime.TransactionStarted);
        Assert.False(model.Runtime.InnerTransactionCommitted);
        Assert.True(model.Runtime.RollbackAttempted);
        Assert.True(model.Runtime.RollbackSucceeded);
    }

    [Fact]
    public void Impact_capture_failure_is_not_reported_as_a_rollback_failure()
    {
        DocumentChangeProbe.ResetForTests();
        var order = new List<string>();
        var host = new FakePreviewHost(order, emitDuringCommit: true)
        {
            ObserveThrows = new InvalidOperationException("The element was deleted."),
        };
        var result = GeneratedWritePreviewSession.Run(host, _ => true);

        Assert.Equal(["prepare", "group", "inner", "commit", "observe", "abort"], order);
        Assert.Equal(PreviewSessionStatus.CaptureFailed, result.Status);
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), GeneratedCSharpWriteRuntimeReport.FromSession(result));
        Assert.Equal("impact_capture_failed", model.Status);
        Assert.Equal("capture", model.Phase);
        Assert.Equal("The element was deleted.", model.Runtime!.Message);
        Assert.True(model.Runtime.InnerTransactionCommitted);
        Assert.False(model.Runtime.ImpactCaptured);
        Assert.True(model.Runtime.RollbackAttempted);
        Assert.True(model.Runtime.RollbackSucceeded);
        Assert.Empty(host.Elements);
    }

    [Fact]
    public void Successful_preview_records_the_full_lifecycle_for_the_developer_log()
    {
        DocumentChangeProbe.ResetForTests();
        var host = new FakePreviewHost([], emitDuringCommit: true);
        var result = GeneratedWritePreviewSession.Run(host, _ => true);
        var text = GeneratedCSharpWriteRuntimeReport.DeveloperText(result.Lifecycle);

        Assert.Equal(PreviewSessionStatus.Ready, result.Status);
        Assert.Equal("previewed", GeneratedCSharpWriteRuntimeReport.FromSession(result).Status);
        Assert.Contains("group_created=yes group_start=Started", text, StringComparison.Ordinal);
        Assert.Contains("inner_created=yes inner_start=Started", text, StringComparison.Ordinal);
        Assert.Contains("inner_commit=Committed document_changed_events=1 impact_captured=yes", text, StringComparison.Ordinal);
        Assert.Contains("rollback_attempted=yes rollback_status=RolledBack rollback_succeeded=yes", text, StringComparison.Ordinal);
    }

    private static readonly string[] AllChecks =
    [
        "is_modified",
        "group_status",
        "inner_transaction_closed",
        "document_changed_events",
        "id_samples_complete",
        "added_elements_gone",
        "modified_elements_present",
        "deleted_elements_restored",
        "element_ids_match_snapshot",
        "other_document_events",
    ];

    [Fact]
    public void A_clean_preview_records_every_rollback_check_and_the_modified_flag_at_each_step()
    {
        DocumentChangeProbe.ResetForTests();
        var result = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true), _ => true);
        var life = result.Lifecycle;

        Assert.Equal(PreviewSessionStatus.Ready, result.Status);
        Assert.Equal(AllChecks, life.Checks.Select(check => check.Name));
        Assert.All(life.Checks, check => Assert.True(check.Pass, check.Name));
        Assert.True(life.IsModifiedBefore);
        Assert.True(life.IsModifiedAfterCommit);
        Assert.True(life.IsModifiedAfterRollback);
        Assert.True(life.IsModifiedAtEnd);
        Assert.Equal("Started", life.GroupStatusAfterCommit);
        Assert.Equal(["TransactionCommitted", "TransactionGroupRolledBack"], life.Operations);
        Assert.Equal(2, life.EventsAfterRollback);
        var added = life.Checks.Single(check => check.Name == "added_elements_gone");
        Assert.Equal("0/1 present", added.Before);
        Assert.Equal("1/1 present", added.AfterCommit);
        Assert.Equal("0/1 present", added.AfterRollback);
        Assert.Contains("ids=[a]", added.Detail, StringComparison.Ordinal);
        Assert.True(life.Checks.Single(check => check.Name == "is_modified").Gate == false);
        Assert.True(life.Checks.Single(check => check.Name == "group_status").Gate);
        Assert.True(life.Checks.Single(check => check.Name == "element_ids_match_snapshot").Gate);
        Assert.True(life.Checks.Single(check => check.Name == "other_document_events").Gate);

        var text = GeneratedCSharpWriteRuntimeReport.DeveloperText(life);
        Assert.Contains("is_modified before=yes after_commit=yes after_rollback=yes end=yes", text, StringComparison.Ordinal);
        Assert.Contains("rollback_checks: check | before | after_commit | after_rollback | result | gate | detail", text, StringComparison.Ordinal);
        Assert.Contains("  added_elements_gone | 0/1 present | 1/1 present | 0/1 present | PASS | gate |", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_changed_modified_flag_with_a_successful_revit_rollback_is_accepted()
    {
        DocumentChangeProbe.ResetForTests();
        var result = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true) { ModifiedAfterRollback = false }, _ => true);
        var life = result.Lifecycle;

        Assert.Equal(PreviewSessionStatus.Ready, result.Status);
        Assert.Equal(AllChecks, life.Checks.Select(check => check.Name));
        Assert.False(life.Checks.Single(check => check.Name == "is_modified").Pass);
        Assert.False(life.Checks.Single(check => check.Name == "is_modified").Gate);
        Assert.All(life.Checks.Where(check => check.Name != "is_modified"), check => Assert.True(check.Pass, check.Name));
        Assert.False(life.IsModifiedAtEnd);
    }

    [Fact]
    public void An_added_element_left_after_rollback_fails_the_state_checks()
    {
        DocumentChangeProbe.ResetForTests();
        var result = GeneratedWritePreviewSession.Run(new FakePreviewHost([], emitDuringCommit: true) { LeaveAddedAfterRollback = true }, _ => true);
        var life = result.Lifecycle;

        Assert.Equal(PreviewSessionStatus.RollbackFailed, result.Status);
        Assert.False(life.Checks.Single(check => check.Name == "added_elements_gone").Pass);
        var census = life.Checks.Single(check => check.Name == "element_ids_match_snapshot");
        Assert.False(census.Pass);
        Assert.Equal("extra=1 missing=0", census.AfterRollback);
        Assert.Contains("Failed checks: added_elements_gone, element_ids_match_snapshot.", life.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rollback_status_other_than_rolled_back_is_refused()
    {
        DocumentChangeProbe.ResetForTests();
        var result = GeneratedWritePreviewSession.Run(
            new FakePreviewHost([], emitDuringCommit: true) { RollbackResult = "Pending" },
            _ => true);

        Assert.Equal(PreviewSessionStatus.RollbackFailed, result.Status);
        Assert.Equal("Pending", result.Lifecycle.RollbackStatus);
        Assert.False(result.Lifecycle.RollbackSucceeded);
    }

    [Fact]
    public void A_document_changed_event_from_another_document_is_refused()
    {
        DocumentChangeProbe.ResetForTests();
        var result = GeneratedWritePreviewSession.Run(
            new FakePreviewHost([], emitDuringCommit: true) { EmitOtherDocument = "Linked.rvt" },
            _ => true);

        Assert.Equal(PreviewSessionStatus.LinkedDocumentModified, result.Status);
        Assert.False(result.Lifecycle.Checks.Single(check => check.Name == "other_document_events").Pass);
        Assert.Equal(1, result.Scope.OtherDocumentEvents);
    }

    [Fact]
    public void Document_identity_accepts_equal_wrappers_that_are_not_the_same_reference()
    {
        var host = new EqualDocument("host");
        var otherWrapper = new EqualDocument("host");
        var stranger = new EqualDocument("link");

        Assert.False(ReferenceEquals(host, otherWrapper));
        Assert.True(RevitDocumentIdentity.Same(otherWrapper, host));
        Assert.False(RevitDocumentIdentity.Same(stranger, host));
        Assert.True(RevitDocumentIdentity.Same(host, host));
        Assert.False(RevitDocumentIdentity.Same(null, host));
    }

    [Fact]
    public void Other_document_events_are_counted_separately_from_host_ids()
    {
        DocumentChangeProbe.ResetForTests();
        DocumentChangeProbe.WatchHost(new EqualDocument("host"));
        try
        {
            var scope = DocumentChangeProbe.BeginCapture();
            DocumentChangeProbe.ObserveIds(["1"], [], []);
            Assert.Equal(0, DocumentChangeProbe.OtherDocumentEvents);
            Assert.Equal(["1"], scope.Added.Ids);

            DocumentChangeProbe.ObserveIds([], ["3"], [], otherDocument: "other");
            Assert.Equal(1, DocumentChangeProbe.OtherDocumentEvents);
            Assert.Equal(1, scope.OtherDocumentEvents);
            Assert.Empty(scope.Modified.Ids);
        }
        finally
        {
            DocumentChangeProbe.EndCapture();
            DocumentChangeProbe.EndWatch();
        }
    }

    [Fact]
    public void Runtime_result_for_the_model_has_no_path_or_stack_but_the_developer_log_keeps_them()
    {
        Exception thrown;
        try
        {
            throw new InvalidOperationException(
                "Could not read C:\\Users\\someone\\secret\\model.rvt via BimIt.Secret.dll\n   at BimIt.Revit.Addin.Secret() in C:\\src\\Secret.cs:line 4");
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        var failure = new GeneratedCSharpWriteRuntimeFailure("execution_failed", "execute", null, thrown, new GeneratedWritePreviewLifecycle());
        var model = GeneratedCSharpWriteRuntimeReport.ToResult(new string('a', 64), failure);
        var json = JsonSerializer.Serialize(model);
        var developer = GeneratedCSharpWriteRuntimeReport.DeveloperText(failure);

        Assert.Equal("Could not read [path] via [file]", model.Runtime!.Message);
        foreach (var forbidden in new[] { "secret", "Secret", ":\\\\", " at ", "line 4", ".dll", ".cs" })
        {
            Assert.DoesNotContain(forbidden, json, StringComparison.Ordinal);
        }

        Assert.Contains("secret", developer, StringComparison.Ordinal);
        Assert.Contains("Runtime_result_for_the_model_has_no_path_or_stack", developer, StringComparison.Ordinal);
    }

    [Fact]
    public void Human_preview_hides_source_hash_policy_and_api_names()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.ParameterFilter, Name = "Filtre exemple" },
            ],
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit A" },
                new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit B" },
            ],
            [],
            """
            {
              "title": "Créer un filtre",
              "linked_source": "Architecture",
              "details": [
                {"label": "Critère", "value": "Résistance demandée"},
                {"label": "Code", "value": "new Transaction(doc, \"hidden\")"}
              ],
              "warnings": ["Vérifier les nomenclatures"],
              "source": "return 1;",
              "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
            }
            """,
            otherDocumentsUnchanged: true);
        var model = new ApprovalReviewRenderModel(
            "session-1",
            DateTimeOffset.Parse("2026-11-30T12:00:00Z"),
            DateTimeOffset.Parse("2026-11-30T12:10:00Z"),
            [],
            generatedCSharpWrite: new ApprovalGeneratedCSharpWriteReviewModel(preview));
        var json = ApprovalReviewJson.SerializeRender(model);
        using var document = JsonDocument.Parse(json);
        var visible = VisibleText(document.RootElement);
        var lines = string.Join('\n', preview.ToLines());

        Assert.Contains("Modification proposée", visible, StringComparison.Ordinal);
        Assert.Contains("Créer 1 filtre de vue", visible, StringComparison.Ordinal);
        Assert.Contains("Modifier 2 gabarits de vue", visible, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Créer 1 filtre", StringComparison.Ordinal));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Modifier 2 gabarits", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("encore appliqué", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("Résistance", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("Modèle lié", StringComparison.Ordinal));
        Assert.Contains("1 filtre de vue créé", visible, StringComparison.Ordinal);
        Assert.Contains("Notifications de modification · gabarits de vue · 2", visible, StringComparison.Ordinal);
        Assert.Contains("0 élément supprimé", visible, StringComparison.Ordinal);
        Assert.Contains("Filtre exemple", visible, StringComparison.Ordinal);
        Assert.Contains("Résistance demandée", visible, StringComparison.Ordinal);
        Assert.Contains("Détails", lines, StringComparison.Ordinal);
        Assert.Contains("Aucune modification du modèle lié", visible, StringComparison.Ordinal);
        Assert.Contains("2 gabarits — afficher la liste", visible, StringComparison.Ordinal);
        Assert.Contains("Gabarit A", visible, StringComparison.Ordinal);
        Assert.Contains("Créer 1 filtre de vue", lines, StringComparison.Ordinal);
        Assert.DoesNotContain("Faits observés", lines, StringComparison.Ordinal);

        foreach (var forbidden in new[]
        {
            "new Transaction",
            "return 1;",
            "sha256",
            "SHA-256",
            "ParameterFilter",
            "GetFilter",
            "1001",
            "policy",
            "Source excerpt",
            "script_result",
        })
        {
            Assert.DoesNotContain(forbidden, visible, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(forbidden, lines, StringComparison.OrdinalIgnoreCase);
        }

        Assert.False(document.RootElement.TryGetProperty("lines", out _));
        Assert.False(document.RootElement.TryGetProperty("source", out _));
    }

    private static string VisibleText(JsonElement element)
    {
        var builder = new StringBuilder();
        AppendVisible(element, builder);
        return builder.ToString();
    }

    private static void AppendVisible(JsonElement element, StringBuilder builder)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    AppendVisible(property.Value, builder);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    AppendVisible(item, builder);
                }

                break;
            case JsonValueKind.String:
                builder.Append(' ');
                builder.Append(element.GetString());
                break;
        }
    }

    [Fact]
    public void Cancel_does_not_approve_the_preview_intent()
    {
        var (store, provider, intentRef) = StoreIntent();
        var review = provider.BeginReview(intentRef, "doc-a", ControlledWriteIntentKind.GeneratedCSharpWrite);
        Assert.Equal(ApprovalReviewStatus.Started, review.Status);

        var dismissed = provider.DismissCurrent(review.SessionRef);
        Assert.Equal(ApprovalDismissStatus.Dismissed, dismissed.Status);
        Assert.Equal(ApprovalCommandStatus.InvalidSession, provider.ApproveCurrent(review.SessionRef, "doc-a").Status);
        Assert.Equal(
            ApprovalConsumeStatus.NotApproved,
            provider.TryConsumeApproved(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite).Status);
        Assert.True(store.TryGetControlled(intentRef, out _));
    }

    [Fact]
    public void Reject_blocks_apply_of_the_same_intent()
    {
        var (_, provider, intentRef) = StoreIntent();
        var review = provider.BeginReview(intentRef, "doc-a", ControlledWriteIntentKind.GeneratedCSharpWrite);
        Assert.Equal(ApprovalCommandStatus.Recorded, provider.RejectCurrent(review.SessionRef, "doc-a").Status);
        Assert.Equal(
            ApprovalConsumeStatus.NotApproved,
            provider.TryConsumeApproved(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite).Status);
        Assert.Equal(
            ApprovalReviewStatus.Terminal,
            provider.BeginReview(intentRef, "doc-a", ControlledWriteIntentKind.GeneratedCSharpWrite).Status);
    }

    [Fact]
    public void Apply_receives_only_the_preview_assembly_and_intent_ref()
    {
        var previewBytes = new byte[] { 1, 2, 3, 4 };
        var otherBytes = new byte[] { 9, 9, 9, 9 };
        var intent = Intent(previewBytes);
        Assert.Equal(previewBytes, GeneratedCSharpWriteApplySelection.Assembly(intent));
        Assert.NotEqual(otherBytes, GeneratedCSharpWriteApplySelection.Assembly(intent));

        var names = typeof(ApplyGeneratedCSharpWriteRequest).GetProperties().Select(property => property.Name).ToArray();
        Assert.Contains("IntentRef", names);
        Assert.Contains("DocumentId", names);
        Assert.DoesNotContain("Source", names);

        var service = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs"));
        var apply = Slice(service, "private ApplyWork ApplyNow", "private CSharpQueryGateDecision Observe");
        var preview = Slice(service, "private PreviewWork PreviewNow", "private bool IsFresh");
        Assert.Contains("AssemblyBytes = compilation.Pe!", preview, StringComparison.Ordinal);
        Assert.Contains("GeneratedCSharpWriteApplySelection.Assembly(intent)", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("CompileGeneratedCSharpWrite", apply, StringComparison.Ordinal);

        var session = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedWritePreviewSession.cs"));
        var commit = session.IndexOf("CommitInner()", StringComparison.Ordinal);
        var observe = session.IndexOf("ObserveCommittedState", StringComparison.Ordinal);
        var rollback = session.IndexOf("RollBackGroup()", StringComparison.Ordinal);
        Assert.True(commit >= 0 && commit < observe && observe < rollback);
        Assert.Equal(GeneratedCSharpWriteService.PreviewTransactionName, DocumentChangeProbe.TracedPreviewTransactionName);
    }

    private static (EphemeralWriteIntentStore Store, RevitLocalApprovalProviderStateMachine Provider, string IntentRef) StoreIntent()
    {
        var store = new EphemeralWriteIntentStore();
        var provider = new RevitLocalApprovalProviderStateMachine(store);
        var created = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent([7, 7, 7, 7]));
        Assert.Equal(IntentStoreCreateStatus.Created, created.Status);
        return (store, provider, created.IntentRef!);
    }

    private static GeneratedCSharpWriteIntent Intent(byte[] assembly)
    {
        var preview = GeneratedWritePreviewBuilder.Build([], [], [], null, otherDocumentsUnchanged: true);
        return new GeneratedCSharpWriteIntent
        {
            Source = "return new { title = \"exemple\" };",
            SourceSha256 = new string('a', 64),
            AssemblyBytes = assembly,
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            Api = new RevitApiIdentity("RevitAPI", "26.5.0.0", "none", 1),
            ChangeGeneration = 0,
            Context = GeneratedWriteContextFixtures.Snapshot(),
            ExpectedAdded = 0,
            ExpectedDeleted = 0,
            ScriptResult = "{}",
            Lines = preview.ToLines(),
            Preview = preview,
        };
    }

    private static string Slice(string source, string start, string end)
    {
        var startIndex = source.IndexOf(start, StringComparison.Ordinal);
        var endIndex = source.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
        Assert.True(startIndex >= 0 && endIndex > startIndex);
        return source[startIndex..endIndex];
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root was not found.");
    }

    private sealed class EqualDocument
    {
        private readonly string _key;

        public EqualDocument(string key) => _key = key;

        public override bool Equals(object? obj) => obj is EqualDocument other && _key == other._key;

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_key);
    }

    private sealed class FakePreviewHost : IGeneratedWritePreviewHost
    {
        private readonly List<string> _order;
        private readonly bool _emitDuringCommit;
        private readonly bool _initialModified;
        private string _innerState = "NotCreated";
        private HashSet<string> _snapshot = new(StringComparer.Ordinal);

        public FakePreviewHost(List<string> order, bool emitDuringCommit)
        {
            _order = order;
            _emitDuringCommit = emitDuringCommit;
            _initialModified = true;
            HostIsModified = true;
        }

        public HashSet<string> Elements { get; } = new(StringComparer.Ordinal);

        public bool SeenWhileElementExisted { get; private set; }

        public bool HostIsModified { get; private set; }

        public bool GroupCreated { get; private set; }

        public bool InnerCreated { get; private set; }

        public bool TransactionOpen { get; private set; }

        public Exception? PrepareThrows { get; init; }

        public string? CommitResult { get; init; }

        public string? RollbackResult { get; init; }

        public Exception? ObserveThrows { get; init; }

        public string GroupState { get; private set; } = "Uninitialized";

        public bool? ModifiedAfterRollback { get; init; }

        public bool LeaveAddedAfterRollback { get; init; }

        public bool LeaveAddedAfterAbort { get; init; }

        public string? EmitOtherDocument { get; init; }

        public string? AbortResult { get; init; }

        public bool? ModifiedAfterAbort { get; init; }

        public void Prepare()
        {
            _order.Add("prepare");
            if (PrepareThrows is not null)
            {
                throw PrepareThrows;
            }

            _snapshot = new HashSet<string>(Elements, StringComparer.Ordinal);
        }

        public string GroupStatus() => GroupState;

        public string InnerStatus() => _innerState;

        public int CountExisting(IReadOnlyList<string> ids) => ids.Count(Elements.Contains);

        public int CountInBefore(IReadOnlyList<string> ids) => ids.Count(_snapshot.Contains);

        public (int Extra, int Missing) CompareWithBefore()
            => (Elements.Count(id => !_snapshot.Contains(id)), _snapshot.Count(id => !Elements.Contains(id)));

        public string StartGroup()
        {
            _order.Add("group");
            GroupCreated = true;
            GroupState = "Started";
            return GroupState;
        }

        public string StartInner()
        {
            _order.Add("inner");
            InnerCreated = true;
            _innerState = "Started";
            TransactionOpen = true;
            return _innerState;
        }

        public string CommitInner()
        {
            _order.Add("commit");
            if (CommitResult is not null)
            {
                _innerState = CommitResult;
                TransactionOpen = false;
                return CommitResult;
            }

            Elements.Add("a");
            HostIsModified = true;
            _innerState = "Committed";
            TransactionOpen = false;
            if (_emitDuringCommit)
            {
                DocumentChangeProbe.ObserveIds(["a"], [], [], "TransactionCommitted");
            }

            if (EmitOtherDocument is not null)
            {
                DocumentChangeProbe.ObserveIds([], ["other"], [], "TransactionCommitted", EmitOtherDocument);
            }

            return _innerState;
        }

        public void ObserveCommittedState(DocumentChangeProbe.Scope scope)
        {
            _order.Add("observe");
            if (ObserveThrows is not null)
            {
                throw ObserveThrows;
            }

            SeenWhileElementExisted = Elements.Contains("a");
            if (!_emitDuringCommit)
            {
                DocumentChangeProbe.Supplement(scope, ["a"], [], []);
            }
        }

        public string RollBackGroup()
        {
            _order.Add("rollback");
            DocumentChangeProbe.ObserveIds([], [], ["a"], "TransactionGroupRolledBack");
            if (!LeaveAddedAfterRollback)
            {
                Elements.Clear();
            }

            HostIsModified = ModifiedAfterRollback ?? _initialModified;
            TransactionOpen = false;
            GroupState = RollbackResult ?? "RolledBack";
            return GroupState;
        }

        public string Abort()
        {
            _order.Add("abort");
            if (!LeaveAddedAfterAbort)
            {
                Elements.Clear();
            }

            HostIsModified = ModifiedAfterAbort ?? _initialModified;
            TransactionOpen = false;
            if (_innerState == "Started")
            {
                _innerState = "RolledBack";
            }

            if (GroupState == "Started")
            {
                GroupState = AbortResult ?? "RolledBack";
            }

            return GroupState;
        }

        public void DisposeHost()
        {
        }

        public bool AddedElementsAreGone(IReadOnlyList<string> ids)
        {
            return ids.All(id => !Elements.Contains(id));
        }

        public bool DeletedElementsAreBack(IReadOnlyList<string> ids) => ids.Count == 0;
    }
}
