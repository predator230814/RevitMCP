using System.Reflection;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.Execution;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Addin.WorkingSets;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class WorkingSetRegistryTests
{
    [Fact]
    public void Host_capture_stores_distinct_identities_and_the_copier_does_not_receive_them()
    {
        var registry = Create();
        var hosts = Enumerable.Range(0, 51).Select(index => "host-" + index.ToString("000")).ToArray();
        hosts[50] = hosts[0];
        var stage = new WorkingSetCaptureStage();
        stage.Capture(
            hosts.Select(id => new WorkingSetHostVisit(true, id, true)),
            [],
            static () => { },
            new LinkedElementResolver(new LinkedHandleRegistry(), Probe()));
        Assert.Equal(50, stage.HostMembers.Count);
        var published = registry.Finish(Token(registry, 1), "doc-a", null, true, stage.HostMembers.ToArray(), []);

        Assert.True(published.Succeeded);
        Assert.Equal(50, published.WorkingSet!.MemberCount);
        Assert.Equal(50, published.WorkingSet.HostCount);
        Assert.Equal(0, published.WorkingSet.LinkedCount);
        Assert.StartsWith("ws1.", published.WorkingSet.SetId, StringComparison.Ordinal);
        Assert.Equal(68, published.WorkingSet.SetId.Length);
        Assert.Null(published.SourceSet);

        var stored = registry.Read(Token(registry, 1), "doc-a", published.WorkingSet.SetId);
        Assert.True(stored.Found);
        Assert.Equal(50, stored.HostMembers.Length);
        Assert.Equal(hosts[0], stored.HostMembers[0]);
        Assert.DoesNotContain(stored.HostMembers.Skip(1), member => member == hosts[0]);

        var copied = CSharpQueryResultCopier.Copy(1, null);
        Assert.Equal("1", copied.Json);
        Assert.DoesNotContain("host-", copied.Json, StringComparison.Ordinal);
    }

    [Fact]
    public void Linked_capture_keeps_two_instances_of_one_linked_element_and_rejects_a_foreign_host_visit()
    {
        var probe = Probe();
        var resolver = new LinkedElementResolver(new LinkedHandleRegistry(), probe);
        var stage = new WorkingSetCaptureStage();
        stage.Capture(
            [],
            [
                Pair("link-a", "wall-1"),
                Pair("link-b", "wall-1"),
            ],
            static () => { },
            resolver);

        Assert.False(stage.Rejected);
        Assert.Equal(2, stage.LinkedMembers.Count);
        Assert.NotEqual(stage.LinkedMembers[0], stage.LinkedMembers[1]);
        Assert.All(stage.LinkedMembers, member => Assert.StartsWith("le1.", member, StringComparison.Ordinal));
        Assert.DoesNotContain("wall-1", stage.LinkedMembers);

        var registry = Create();
        var published = registry.Finish(Token(registry, 1), "doc-a", null, true, [], stage.LinkedMembers.ToArray());
        Assert.Equal(2, published.WorkingSet!.LinkedCount);
        Assert.Equal(stage.LinkedMembers, registry.Read(Token(registry, 1), "doc-a", published.WorkingSet.SetId).LinkedMembers);

        var rejected = new WorkingSetCaptureStage();
        rejected.Capture(
            [new WorkingSetHostVisit(true, "wall-1", false)],
            [],
            static () => { },
            resolver);
        Assert.True(rejected.Rejected);
        Assert.Equal("host_element_not_found", rejected.Reason);
        Assert.Empty(rejected.HostMembers);
        Assert.Equal(2, registry.Read(Token(registry, 1), "doc-a", published.WorkingSet.SetId).LinkedMembers.Length);
    }

    [Fact]
    public void Reuse_renews_only_after_success_and_a_derivative_leaves_the_source_intact()
    {
        var clock = new ManualClock();
        var registry = Create(clock);
        var first = registry.Finish(Token(registry, 1), "doc-a", null, true, ["host-a", "host-b"], []);
        var originalExpiry = registry.Read(Token(registry, 1), "doc-a", first.WorkingSet!.SetId).ExpiresAt;

        clock.Monotonic += TimeSpan.FromMinutes(29);
        clock.Wall += TimeSpan.FromMinutes(1);
        var reused = registry.Finish(Token(registry, 1), "doc-a", first.WorkingSet.SetId, false, null, null);
        Assert.True(reused.Succeeded);
        Assert.Null(reused.WorkingSet);
        Assert.Equal(2, reused.SourceSet!.MemberCount);
        Assert.Equal(first.WorkingSet.MembershipSha256, reused.SourceSet.MembershipSha256);
        var renewed = registry.Read(Token(registry, 1), "doc-a", first.WorkingSet.SetId);
        Assert.Equal(["host-a", "host-b"], renewed.HostMembers);
        Assert.Equal(clock.Wall + WorkingSetRegistry.IdleLifetime, renewed.ExpiresAt);
        Assert.NotEqual(originalExpiry, renewed.ExpiresAt);

        var derivative = registry.Finish(Token(registry, 1), "doc-a", first.WorkingSet.SetId, true, ["host-c"], []);
        Assert.True(derivative.Succeeded);
        Assert.Equal(["host-a", "host-b"], registry.Read(Token(registry, 1), "doc-a", first.WorkingSet.SetId).HostMembers);
        Assert.Equal(["host-c"], registry.Read(Token(registry, 1), "doc-a", derivative.WorkingSet!.SetId).HostMembers);
        Assert.NotEqual(first.WorkingSet.SetId, derivative.WorkingSet.SetId);
    }

    [Fact]
    public void Stale_resolution_and_an_oversized_result_leave_the_deadline_unchanged()
    {
        var probe = Probe();
        var resolver = new LinkedElementResolver(new LinkedHandleRegistry(), probe);
        var stage = new WorkingSetCaptureStage();
        stage.Capture([], [Pair("link-a", "wall-1")], static () => { }, resolver);
        var registry = Create();
        var published = registry.Finish(Token(registry, 1), "doc-a", null, true, ["host-a"], stage.LinkedMembers.ToArray());
        var before = registry.Read(Token(registry, 1), "doc-a", published.WorkingSet!.SetId).ExpiresAt;

        probe.Links["link-a"] = new LinkedLinkFacts(LinkedLinkStatus.Loaded, "fp-b");
        var stale = WorkingSetReuseGuard.Reject([], stage.LinkedMembers, static _ => true, resolver);
        Assert.Equal("link_source_changed", stale!.Value.Reason);
        Assert.Equal(before, registry.Read(Token(registry, 1), "doc-a", published.WorkingSet.SetId).ExpiresAt);

        var deleted = WorkingSetReuseGuard.Reject(["host-a"], [], static _ => false, resolver);
        Assert.Equal("host_element_not_found", deleted!.Value.Reason);
        Assert.Equal(before, registry.Read(Token(registry, 1), "doc-a", published.WorkingSet.SetId).ExpiresAt);

        var oversized = Enumerable.Repeat("x", 1025).ToArray();
        var copy = Assert.Throws<CSharpQueryCopyException>(() => CSharpQueryResultCopier.Copy(oversized, null));
        Assert.Equal(CSharpQueryCodes.ResultTooLarge, copy.Code);
        Assert.Equal(before, registry.Read(Token(registry, 1), "doc-a", published.WorkingSet.SetId).ExpiresAt);
    }

    [Fact]
    public void Budget_repeat_and_cancel_before_start_publish_nothing()
    {
        var registry = Create();
        var budget = new CSharpQueryBudget(1);
        var stage = new WorkingSetCaptureStage();
        Assert.Throws<CSharpQueryBudgetExceededException>(() => stage.Capture(
            [new WorkingSetHostVisit(true, "host-a", true), new WorkingSetHostVisit(true, "host-b", true)],
            [],
            budget.Charge,
            new LinkedElementResolver(new LinkedHandleRegistry(), Probe())));
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(registry, 1), "doc-a", "ws1." + new string('a', 64)).Code);

        var repeated = new WorkingSetCaptureStage();
        var resolver = new LinkedElementResolver(new LinkedHandleRegistry(), Probe());
        repeated.Capture([], [], static () => { }, resolver);
        var again = Assert.Throws<WorkingSetCaptureException>(() => repeated.Capture([], [], static () => { }, resolver));
        Assert.Equal(WorkingSetCodes.CaptureRepeated, again.Code);

        var signal = new RecordingEventSignal();
        var queue = new RevitExecutionQueue<object>(signal);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        void EnqueueCancelled() => _ = queue.EnqueueAsync(_ => 0, cancelled.Token);
        Assert.Throws<OperationCanceledException>(EnqueueCancelled);

        using var beforeStart = new CancellationTokenSource();
        var ran = false;
        var pending = queue.EnqueueAsync(_ =>
        {
            ran = true;
            return 0;
        }, beforeStart.Token);
        beforeStart.Cancel();
        queue.ExecutePending(new object());
        Assert.False(ran);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(registry, 1), "doc-a", "ws1." + new string('b', 64)).Code);
        _ = pending;
    }

    [Fact]
    public void A_cancel_after_TryBegin_still_publishes_one_unlisted_set()
    {
        var registry = Create();
        var signal = new RecordingEventSignal();
        var queue = new RevitExecutionQueue<object>(signal);
        using var cts = new CancellationTokenSource();
        WorkingSetFinish published = default;
        var pending = queue.EnqueueAsync(_ =>
        {
            cts.Cancel();
            published = registry.Finish(Token(registry, 1), "doc-a", null, true, ["host-a"], []);
            return 0;
        }, cts.Token);
        queue.ExecutePending(new object());

        Assert.True(published.Succeeded);
        Assert.True(registry.Read(Token(registry, 1), "doc-a", published.WorkingSet!.SetId).Found);
        Assert.DoesNotContain(
            typeof(WorkingSetRegistry).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
            method => method.Name.Contains("List", StringComparison.Ordinal) || method.Name.Contains("Enumerate", StringComparison.Ordinal));
        _ = pending;
    }

    [Fact]
    public void Sessions_documents_expiry_and_capacity_follow_the_accepted_rules()
    {
        var clock = new ManualClock();
        var registry = Create(clock);
        var owned = registry.Finish(Token(registry, 1), "doc-a", null, true, ["host-a"], []);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(registry, 2), "doc-a", owned.WorkingSet!.SetId).Code);
        Assert.Equal(WorkingSetCodes.DocumentMismatch, registry.Read(Token(registry, 1), "doc-b", owned.WorkingSet.SetId).Code);
        Assert.True(registry.Read(Token(registry, 1), "doc-a", owned.WorkingSet.SetId).Found);

        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(registry, 1), "doc-a", "not-a-set").Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish("not-a-token", "doc-a", null, true, ["host-b"], []).Code);
        registry.Release("not-a-token");
        Assert.Equal(2, registry.LiveLeaseCount);

        registry.Release(Token(registry, 9));
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(registry, 9), "doc-a", null, true, ["host-b"], []).Code);
        Assert.True(registry.Read(Token(registry, 1), "doc-a", owned.WorkingSet.SetId).Found);

        clock.Monotonic = WorkingSetRegistry.IdleLifetime;
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(registry, 2), "doc-a", owned.WorkingSet.SetId).Code);
        var fresh = Create();
        var live = fresh.Finish(Token(fresh, 1), "doc-a", null, true, ["host-a"], []);
        var freshClock = new ManualClock();
        var expiring = Create(freshClock);
        var expired = expiring.Finish(Token(expiring, 1), "doc-a", null, true, ["host-a"], []);
        freshClock.Monotonic = WorkingSetRegistry.IdleLifetime;
        var entered = expiring.Enter(Token(expiring, 1), "doc-a");
        Assert.True(entered.Accepted);
        expiring.Leave(entered.Flight);
        Assert.Equal(WorkingSetCodes.Expired, expiring.Read(Token(expiring, 1), "doc-a", expired.WorkingSet!.SetId).Code);
        Assert.Equal(WorkingSetCodes.NotFound, expiring.Read(Token(expiring, 1), "doc-a", expired.WorkingSet.SetId).Code);
        Assert.Equal(WorkingSetCodes.NotFound, expiring.Read(Token(expiring, 2), "doc-a", expired.WorkingSet.SetId).Code);
        _ = live;

        var capacityClock = new ManualClock();
        var capped = Create(capacityClock);
        var first = default(WorkingSetFinish);
        for (var index = 0; index < WorkingSetRegistry.MaxSetsPerSessionDocument; index++)
        {
            var published = capped.Finish(Token(capped, 1), "doc-a", null, true, ["host-" + index], []);
            Assert.True(published.Succeeded);
            if (index == 0)
            {
                first = published;
            }
        }

        var beforeCapacity = capped.Read(Token(capped, 1), "doc-a", first.WorkingSet!.SetId).ExpiresAt;
        capacityClock.Wall += TimeSpan.FromMinutes(5);
        capacityClock.Monotonic += TimeSpan.FromMinutes(5);
        var ninth = capped.Finish(Token(capped, 1), "doc-a", first.WorkingSet.SetId, true, ["host-extra"], []);
        Assert.Equal(WorkingSetCodes.Capacity, ninth.Code);
        Assert.Equal(beforeCapacity, capped.Read(Token(capped, 1), "doc-a", first.WorkingSet.SetId).ExpiresAt);
        Assert.True(capped.Finish(Token(capped, 1), "doc-b", null, true, ["host-other"], []).Succeeded);
        for (var index = 2; LiveCount(capped) < WorkingSetRegistry.MaxSets; index++)
        {
            Assert.True(capped.Finish(Token(capped, 1), "doc-extra-" + index, null, true, ["host-" + index], []).Succeeded);
        }

        var overflow = capped.Finish(Token(capped, 2), "doc-overflow", null, true, ["pad"], []);
        Assert.Equal(WorkingSetCodes.Capacity, overflow.Code);
        Assert.True(capped.Read(Token(capped, 1), "doc-a", first.WorkingSet!.SetId).Found);
    }

    [Fact]
    public void Document_close_does_not_release_the_lease()
    {
        var registry = Create();
        registry.Release(new string('e', 64));
        Assert.Equal(0, registry.LiveLeaseCount);
        var token = Token(registry, 3);
        var published = registry.Finish(token, "doc-a", null, true, ["host-a"], []);
        var suspension = registry.Detach("doc-a");
        registry.Forget("doc-a", suspension);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(token, "doc-a", published.WorkingSet!.SetId).Code);
        Assert.Equal("CSHARP_QUERY_DOCUMENT_NOT_READY", registry.Finish(token, "doc-a", null, true, ["host-b"], []).Code);
        Assert.True(registry.Finish(token, "doc-b", null, true, ["host-c"], []).Succeeded);

        var restored = Create();
        var kept = restored.Finish(Token(restored, 3), "doc-a", null, true, ["host-a"], []);
        var pending = restored.Detach("doc-a");
        restored.Restore(pending);
        Assert.True(restored.Read(Token(restored, 3), "doc-a", kept.WorkingSet!.SetId).Found);

        var settled = restored.Detach("doc-a");
        restored.Forget("doc-a", settled);
        restored.Restore(settled);
        Assert.Equal(WorkingSetCodes.NotFound, restored.Read(Token(restored, 3), "doc-a", kept.WorkingSet.SetId).Code);
    }

    [Fact]
    public void Empty_sets_digests_collisions_and_shutdown_are_explicit()
    {
        var registry = Create();
        var empty = registry.Finish(Token(registry, 1), "doc-a", null, true, [], []);
        Assert.True(empty.Succeeded);
        Assert.Equal(0, empty.WorkingSet!.MemberCount);
        Assert.Equal(WorkingSetRegistry.Digest([], []), empty.WorkingSet.MembershipSha256);
        Assert.Equal(WorkingSetRegistry.Digest(["b", "a"], []), WorkingSetRegistry.Digest(["a", "b"], []));
        Assert.Equal(WorkingSetRegistry.Digest(["b", "a"], ["c"]), WorkingSetRegistry.Digest(["c"], ["a", "b"]));
        Assert.Equal(WorkingSetCodes.NotBound, registry.Finish(Token(registry, 1), "doc-a", null, false, null, null).Code);
        var tooMany = Enumerable.Range(0, WorkingSetRegistry.MaxMembers + 1).Select(index => "member-" + index).ToArray();
        Assert.Equal(WorkingSetCodes.Capacity, registry.Finish(Token(registry, 1), "doc-c", null, true, tooMany, []).Code);
        Assert.True(registry.Read(Token(registry, 1), "doc-a", empty.WorkingSet.SetId).Found);
        Assert.True(registry.Finish(Token(registry, 1), "doc-a", "   ", true, ["host-a"], []).Succeeded);

        var fixedId = "ws1." + new string('c', 64);
        var colliding = new WorkingSetRegistry(static () => TimeSpan.Zero, static () => DateTimeOffset.UnixEpoch, () => fixedId);
        var first = colliding.Finish(Token(colliding, 1), "doc-a", null, true, ["host-a"], []);
        var second = colliding.Finish(Token(colliding, 1), "doc-a", null, true, ["host-b"], []);
        Assert.Equal(fixedId, first.WorkingSet!.SetId);
        Assert.Equal("CSHARP_QUERY_EXECUTION_FAILED", second.Code);
        Assert.Equal(["host-a"], colliding.Read(Token(colliding, 1), "doc-a", fixedId).HostMembers);

        registry.Stop();
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(registry, 1), "doc-a", null, true, ["host-z"], []).Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(registry, 1), "doc-a", empty.WorkingSet.SetId).Code);
    }

    [Fact]
    public void Capture_does_not_touch_selection_and_uses_the_existing_document_gate()
    {
        var source = File.ReadAllText(Path.Combine(Root(), "src", "BimIt.Revit.Addin", "WorkingSets", "RevitCaptureWorkingSetService.cs"));
        Assert.Contains("CSharpQueryDocumentGate.Decide", source, StringComparison.Ordinal);
        Assert.Contains("document.IsFamilyDocument", source, StringComparison.Ordinal);
        Assert.Contains("document.IsModifiable", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetElementIds", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetReferences", source, StringComparison.Ordinal);
        Assert.DoesNotContain(".Selection", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Release_during_an_in_flight_capture_stays_denied_through_later_session_churn()
    {
        var registry = Create();
        var released = Token(registry, 1);
        var admission = registry.Enter(released, "doc-a");
        Assert.True(admission.Accepted);
        registry.Release(released);
        for (var wave = 0; wave < 3; wave++)
        {
            var opened = new string[WorkingSetRegistry.MaxSessions];
            for (var index = 0; index < opened.Length; index++)
            {
                var issued = registry.Issue();
                Assert.True(issued.Issued, issued.Code);
                opened[index] = issued.Token!;
            }

            Assert.Equal(WorkingSetCodes.Capacity, registry.Issue().Code);
            foreach (var token in opened)
            {
                registry.Release(token);
            }
        }

        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(released, "doc-a", null, true, ["host-a"], [], admission.Flight).Code);
        Assert.Equal(0, registry.StoredSetCount);
        registry.Leave(admission.Flight);
        var again = registry.Enter(released, "doc-a");
        Assert.False(again.Accepted);
        Assert.Equal(WorkingSetCodes.SessionEnded, again.Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(released, "doc-a", null, true, ["again"], []).Code);

        var fresh = registry.Issue();
        Assert.True(fresh.Issued, fresh.Code);
        Assert.True(registry.Finish(fresh.Token, "doc-a", null, true, ["host-fresh"], []).Succeeded);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(released, "doc-a", "ws1." + new string('a', 64)).Code);
        Assert.Equal(1, registry.StoredSetCount);
    }

    [Fact]
    public void Abandoned_leases_free_capacity_and_a_released_lease_does_not_return()
    {
        var clock = new ManualClock();
        var registry = Create(clock);
        var tokens = new string[WorkingSetRegistry.MaxSessions];
        for (var index = 0; index < tokens.Length; index++)
        {
            tokens[index] = Token(registry, index + 1);
            Assert.True(registry.Finish(tokens[index], "doc-" + index, null, true, ["host"], []).Succeeded);
        }

        Assert.Equal(WorkingSetCodes.Capacity, registry.Issue().Code);
        clock.Monotonic += TimeSpan.FromMinutes(31);
        var recovered = registry.Issue();
        Assert.True(recovered.Issued, recovered.Code);
        var published = registry.Finish(recovered.Token, "doc-new", null, true, ["host"], []);
        Assert.True(published.Succeeded);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(tokens[0], "doc-again", null, true, ["host"], []).Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(tokens[0], "doc-0", "ws1." + new string('b', 64)).Code);
        Assert.True(registry.Read(recovered.Token, "doc-new", published.WorkingSet!.SetId).Found);
        Assert.Equal(1, registry.StoredSetCount);

        var held = Create();
        var live = Token(held, 1);
        var existing = held.Finish(live, "doc-a", null, true, ["host-a"], []);
        held.Release(live);
        Assert.Equal(WorkingSetCodes.NotFound, held.Finish(live, "doc-a", null, true, ["host"], []).Code);
        var replacement = held.Issue();
        Assert.True(replacement.Issued, replacement.Code);
        Assert.NotEqual(live, replacement.Token);
        Assert.True(held.Finish(replacement.Token, "doc-a", null, true, ["host-b"], []).Succeeded);
        Assert.Equal(WorkingSetCodes.NotFound, held.Read(live, "doc-a", existing.WorkingSet!.SetId).Code);
        Assert.Equal(WorkingSetCodes.NotFound, held.Read(replacement.Token, "doc-a", existing.WorkingSet.SetId).Code);
    }

    [Fact]
    public void Cancelled_close_restore_preserves_reserved_capacity()
    {
        var open = Create();
        var live = open.Finish(Token(open, 1), "doc-a", null, true, ["host-a"], []);
        var gone = open.Finish(Token(open, 2), "doc-a", null, true, ["host-b"], []);
        var pending = open.Detach("doc-a");
        open.Release(Token(open, 2));
        open.Restore(pending);
        Assert.True(open.Read(Token(open, 1), "doc-a", live.WorkingSet!.SetId).Found);
        Assert.Equal(WorkingSetCodes.NotFound, open.Read(Token(open, 2), "doc-a", gone.WorkingSet!.SetId).Code);
        Assert.Equal(1, open.StoredSetCount);

        var registry = Create();
        var keptToken = Token(registry, 1);
        var releasedToken = Token(registry, 2);
        var otherToken = Token(registry, 3);
        var kept = registry.Finish(keptToken, "doc-a", null, true, ["host-a"], []);
        var released = registry.Finish(releasedToken, "doc-a", null, true, ["host-b"], []);
        var other = registry.Finish(otherToken, "doc-b", null, true, ["host-c"], []);
        var suspension = registry.Detach("doc-a");
        registry.Release(releasedToken);
        var added = 0;
        while (true)
        {
            var pad = registry.Finish(otherToken, "doc-fill-" + added, null, true, ["pad"], []);
            if (!pad.Succeeded)
            {
                Assert.Equal(WorkingSetCodes.Capacity, pad.Code);
                break;
            }

            added++;
        }

        Assert.Equal(WorkingSetRegistry.MaxSets - 2, added);
        registry.Restore(suspension);
        Assert.Equal(WorkingSetRegistry.MaxSets, registry.StoredSetCount);
        Assert.True(registry.Read(keptToken, "doc-a", kept.WorkingSet!.SetId).Found);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(releasedToken, "doc-a", released.WorkingSet!.SetId).Code);
        Assert.True(registry.Read(otherToken, "doc-b", other.WorkingSet!.SetId).Found);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(otherToken, "doc-a", kept.WorkingSet.SetId).Code);
    }

    [Fact]
    public void Closed_document_bookkeeping_stays_bounded_for_an_in_flight_capture()
    {
        var registry = Create();
        var admission = registry.Enter(Token(registry, 1), "doc-target");
        Assert.True(admission.Accepted);
        registry.Forget("doc-target", registry.Detach("doc-target"));
        for (var index = 0; index < WorkingSetRegistry.MaxClosedDocuments; index++)
        {
            registry.Forget("doc-closed-" + index, null);
        }

        Assert.Equal(WorkingSetRegistry.MaxClosedDocuments, registry.ClosedDocumentCount);
        Assert.Equal(
            "CSHARP_QUERY_DOCUMENT_NOT_READY",
            registry.Finish(Token(registry, 1), "doc-target", null, true, ["host"], [], admission.Flight).Code);
        Assert.Equal(0, registry.StoredSetCount);
        registry.Leave(admission.Flight);
    }

    [Fact]
    public void Drop_checks_owner_and_document_and_prevents_late_publication()
    {
        var registry = Create();
        var owner = Token(registry, 1);
        var source = registry.Finish(owner, "a", null, true, ["x"], []).WorkingSet!.SetId;
        var derivative = registry.Finish(owner, "a", source, true, ["x"], []).WorkingSet!.SetId;
        Assert.Equal(WorkingSetCodes.NotFound, registry.Drop(Token(registry, 2), "a", source));
        Assert.Equal(WorkingSetCodes.DocumentMismatch, registry.Drop(owner, "b", source));
        var flight = registry.Enter(owner, "a").Flight;
        Assert.True(registry.Read(owner, "a", source).Found);
        Assert.Equal(WorkingSetRegistry.Ok, registry.Drop(owner, "a", source));
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(owner, "a", source, true, ["x"], [], flight).Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Drop(owner, "a", source));
        Assert.True(registry.Read(owner, "a", derivative).Found);
        registry.Leave(flight);
    }

    [Fact]
    public void Drop_suspended_set_frees_capacity_after_cancelled_close()
    {
        var registry = Create();
        var owner = Token(registry, 1);
        var ids = Enumerable.Range(0, WorkingSetRegistry.MaxSetsPerSessionDocument)
            .Select(_ => registry.Finish(owner, "a", null, true, ["x"], []).WorkingSet!.SetId).ToArray();
        var suspension = registry.Detach("a");
        Assert.Equal(WorkingSetRegistry.Ok, registry.Drop(owner, "a", ids[0]));
        registry.Restore(suspension);
        Assert.False(registry.Read(owner, "a", ids[0]).Found);
        Assert.True(registry.Read(owner, "a", ids[1]).Found);
        Assert.True(registry.Finish(owner, "a", null, true, ["x"], []).Succeeded);
    }

    [Fact]
    public void Expired_drop_reports_expiry_once()
    {
        var clock = new ManualClock();
        var registry = Create(clock);
        var owner = Token(registry, 1);
        var id = registry.Finish(owner, "a", null, true, ["x"], []).WorkingSet!.SetId;
        clock.Monotonic += WorkingSetRegistry.IdleLifetime;
        Assert.Equal(WorkingSetCodes.Expired, registry.Drop(owner, "a", id));
        Assert.Equal(WorkingSetCodes.NotFound, registry.Drop(owner, "a", id));
    }

    private static WorkingSetRegistry Create(ManualClock? clock = null)
    {
        clock ??= new ManualClock();
        var sequence = 0;
        return new WorkingSetRegistry(
            () => clock.Monotonic,
            () => clock.Wall,
            () => "ws1." + (++sequence).ToString("x64"));
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WorkingSetRegistry, Dictionary<int, string>> Slots = new();

    private static string Token(WorkingSetRegistry registry, int slot)
    {
        var slots = Slots.GetOrCreateValue(registry);
        if (slots.TryGetValue(slot, out var token))
        {
            return token;
        }

        var issued = registry.Issue();
        Assert.True(issued.Issued, issued.Code);
        token = issued.Token!;
        slots[slot] = token;
        return token;
    }

    private static int LiveCount(WorkingSetRegistry registry) =>
        ((System.Collections.IDictionary)typeof(WorkingSetRegistry)
            .GetField("_sets", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(registry)!).Count;

    private static FakeProbe Probe()
    {
        var probe = new FakeProbe("doc-a");
        probe.Links["link-a"] = new LinkedLinkFacts(LinkedLinkStatus.Loaded, "fp-a");
        probe.Links["link-b"] = new LinkedLinkFacts(LinkedLinkStatus.Loaded, "fp-a");
        return probe;
    }

    private static LinkedPairFacts Pair(string instance, string element) =>
        new(true, true, true, true, LinkedElementKind.Element, instance, element);

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }

    private sealed class ManualClock
    {
        public TimeSpan Monotonic { get; set; }

        public DateTimeOffset Wall { get; set; } = new(2026, 12, 15, 15, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeProbe(string hostDocumentId) : ILinkedModelProbe
    {
        public string HostDocumentId { get; } = hostDocumentId;

        public Dictionary<string, LinkedLinkFacts> Links { get; } = new(StringComparer.Ordinal);

        public LinkedLinkFacts GetLink(string linkInstanceUniqueId) =>
            Links.TryGetValue(linkInstanceUniqueId, out var facts) ? facts : LinkedLinkFacts.Missing;

        public LinkedElementKind Classify(string linkInstanceUniqueId, string linkedElementUniqueId) =>
            LinkedElementKind.Element;
    }
}
