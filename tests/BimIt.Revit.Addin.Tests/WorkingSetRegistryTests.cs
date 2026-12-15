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
        var published = registry.Finish(Token(1), "doc-a", null, true, stage.HostMembers.ToArray(), []);

        Assert.True(published.Succeeded);
        Assert.Equal(50, published.WorkingSet!.MemberCount);
        Assert.Equal(50, published.WorkingSet.HostCount);
        Assert.Equal(0, published.WorkingSet.LinkedCount);
        Assert.StartsWith("ws1.", published.WorkingSet.SetId, StringComparison.Ordinal);
        Assert.Equal(68, published.WorkingSet.SetId.Length);
        Assert.Null(published.SourceSet);

        var stored = registry.Read(Token(1), "doc-a", published.WorkingSet.SetId);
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
        var published = registry.Finish(Token(1), "doc-a", null, true, [], stage.LinkedMembers.ToArray());
        Assert.Equal(2, published.WorkingSet!.LinkedCount);
        Assert.Equal(stage.LinkedMembers, registry.Read(Token(1), "doc-a", published.WorkingSet.SetId).LinkedMembers);

        var rejected = new WorkingSetCaptureStage();
        rejected.Capture(
            [new WorkingSetHostVisit(true, "wall-1", false)],
            [],
            static () => { },
            resolver);
        Assert.True(rejected.Rejected);
        Assert.Equal("host_element_not_found", rejected.Reason);
        Assert.Empty(rejected.HostMembers);
        Assert.Equal(2, registry.Read(Token(1), "doc-a", published.WorkingSet.SetId).LinkedMembers.Length);
    }

    [Fact]
    public void Reuse_renews_only_after_success_and_a_derivative_leaves_the_source_intact()
    {
        var clock = new ManualClock();
        var registry = Create(clock);
        var first = registry.Finish(Token(1), "doc-a", null, true, ["host-a", "host-b"], []);
        var originalExpiry = registry.Read(Token(1), "doc-a", first.WorkingSet!.SetId).ExpiresAt;

        clock.Monotonic += TimeSpan.FromMinutes(29);
        clock.Wall += TimeSpan.FromMinutes(1);
        var reused = registry.Finish(Token(1), "doc-a", first.WorkingSet.SetId, false, null, null);
        Assert.True(reused.Succeeded);
        Assert.Null(reused.WorkingSet);
        Assert.Equal(2, reused.SourceSet!.MemberCount);
        Assert.Equal(first.WorkingSet.MembershipSha256, reused.SourceSet.MembershipSha256);
        var renewed = registry.Read(Token(1), "doc-a", first.WorkingSet.SetId);
        Assert.Equal(["host-a", "host-b"], renewed.HostMembers);
        Assert.Equal(clock.Wall + WorkingSetRegistry.IdleLifetime, renewed.ExpiresAt);
        Assert.NotEqual(originalExpiry, renewed.ExpiresAt);

        var derivative = registry.Finish(Token(1), "doc-a", first.WorkingSet.SetId, true, ["host-c"], []);
        Assert.True(derivative.Succeeded);
        Assert.Equal(["host-a", "host-b"], registry.Read(Token(1), "doc-a", first.WorkingSet.SetId).HostMembers);
        Assert.Equal(["host-c"], registry.Read(Token(1), "doc-a", derivative.WorkingSet!.SetId).HostMembers);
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
        var published = registry.Finish(Token(1), "doc-a", null, true, ["host-a"], stage.LinkedMembers.ToArray());
        var before = registry.Read(Token(1), "doc-a", published.WorkingSet!.SetId).ExpiresAt;

        probe.Links["link-a"] = new LinkedLinkFacts(LinkedLinkStatus.Loaded, "fp-b");
        var stale = WorkingSetReuseGuard.Reject([], stage.LinkedMembers, static _ => true, resolver);
        Assert.Equal("link_source_changed", stale!.Value.Reason);
        Assert.Equal(before, registry.Read(Token(1), "doc-a", published.WorkingSet.SetId).ExpiresAt);

        var deleted = WorkingSetReuseGuard.Reject(["host-a"], [], static _ => false, resolver);
        Assert.Equal("host_element_not_found", deleted!.Value.Reason);
        Assert.Equal(before, registry.Read(Token(1), "doc-a", published.WorkingSet.SetId).ExpiresAt);

        var oversized = Enumerable.Repeat("x", 1025).ToArray();
        var copy = Assert.Throws<CSharpQueryCopyException>(() => CSharpQueryResultCopier.Copy(oversized, null));
        Assert.Equal(CSharpQueryCodes.ResultTooLarge, copy.Code);
        Assert.Equal(before, registry.Read(Token(1), "doc-a", published.WorkingSet.SetId).ExpiresAt);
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
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(1), "doc-a", "ws1." + new string('a', 64)).Code);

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
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(1), "doc-a", "ws1." + new string('b', 64)).Code);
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
            published = registry.Finish(Token(1), "doc-a", null, true, ["host-a"], []);
            return 0;
        }, cts.Token);
        queue.ExecutePending(new object());

        Assert.True(published.Succeeded);
        Assert.True(registry.Read(Token(1), "doc-a", published.WorkingSet!.SetId).Found);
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
        var owned = registry.Finish(Token(1), "doc-a", null, true, ["host-a"], []);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(2), "doc-a", owned.WorkingSet!.SetId).Code);
        Assert.Equal(WorkingSetCodes.DocumentMismatch, registry.Read(Token(1), "doc-b", owned.WorkingSet.SetId).Code);
        Assert.True(registry.Read(Token(1), "doc-a", owned.WorkingSet.SetId).Found);

        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(1), "doc-a", "not-a-set").Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish("not-a-token", "doc-a", null, true, ["host-b"], []).Code);
        registry.Release("not-a-token");
        Assert.Equal(0, Tombstones(registry));

        registry.Release(Token(9));
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(9), "doc-a", null, true, ["host-b"], []).Code);
        Assert.True(registry.Read(Token(1), "doc-a", owned.WorkingSet.SetId).Found);

        clock.Monotonic = WorkingSetRegistry.IdleLifetime;
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(2), "doc-a", owned.WorkingSet.SetId).Code);
        var fresh = Create();
        var live = fresh.Finish(Token(1), "doc-a", null, true, ["host-a"], []);
        var freshClock = new ManualClock();
        var expiring = Create(freshClock);
        var expired = expiring.Finish(Token(1), "doc-a", null, true, ["host-a"], []);
        freshClock.Monotonic = WorkingSetRegistry.IdleLifetime;
        Assert.Equal(WorkingSetCodes.Expired, expiring.Read(Token(1), "doc-a", expired.WorkingSet!.SetId).Code);
        Assert.Equal(WorkingSetCodes.NotFound, expiring.Read(Token(1), "doc-a", expired.WorkingSet.SetId).Code);
        Assert.Equal(WorkingSetCodes.NotFound, expiring.Read(Token(2), "doc-a", expired.WorkingSet.SetId).Code);
        _ = live;

        var capacityClock = new ManualClock();
        var capped = Create(capacityClock);
        var first = default(WorkingSetFinish);
        for (var index = 0; index < WorkingSetRegistry.MaxSetsPerSessionDocument; index++)
        {
            var published = capped.Finish(Token(1), "doc-a", null, true, ["host-" + index], []);
            Assert.True(published.Succeeded);
            if (index == 0)
            {
                first = published;
            }
        }

        var beforeCapacity = capped.Read(Token(1), "doc-a", first.WorkingSet!.SetId).ExpiresAt;
        capacityClock.Wall += TimeSpan.FromMinutes(5);
        capacityClock.Monotonic += TimeSpan.FromMinutes(5);
        var ninth = capped.Finish(Token(1), "doc-a", first.WorkingSet.SetId, true, ["host-extra"], []);
        Assert.Equal(WorkingSetCodes.Capacity, ninth.Code);
        Assert.Equal(beforeCapacity, capped.Read(Token(1), "doc-a", first.WorkingSet.SetId).ExpiresAt);
        Assert.True(capped.Finish(Token(1), "doc-b", null, true, ["host-other"], []).Succeeded);
        for (var index = 2; LiveCount(capped) < WorkingSetRegistry.MaxSets; index++)
        {
            Assert.True(capped.Finish(Token(1), "doc-extra-" + index, null, true, ["host-" + index], []).Succeeded);
        }

        var overflow = capped.Finish(Token(2), "doc-overflow", null, true, ["pad"], []);
        Assert.Equal(WorkingSetCodes.Capacity, overflow.Code);
        Assert.True(capped.Read(Token(1), "doc-a", first.WorkingSet!.SetId).Found);
    }

    [Fact]
    public void Tombstones_are_bounded_and_document_close_does_not_release_the_token()
    {
        var registry = Create();
        for (var index = 1; index <= WorkingSetRegistry.MaxTombstones + 1; index++)
        {
            registry.Release(Token(index));
        }

        Assert.Equal(1, registry.Epoch);
        Assert.Equal(0, Tombstones(registry));
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(1), "doc-a", null, true, ["host-a"], []).Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(WorkingSetRegistry.MaxTombstones + 1), "doc-a", null, true, ["host-b"], []).Code);
        Assert.True(registry.Finish(Token(90, registry.Epoch), "doc-a", null, true, ["host-fresh"], []).Succeeded);

        var open = Create();
        var published = open.Finish(Token(3), "doc-a", null, true, ["host-a"], []);
        var suspension = open.Detach("doc-a");
        open.Forget("doc-a", suspension);
        Assert.Equal(WorkingSetCodes.NotFound, open.Read(Token(3), "doc-a", published.WorkingSet!.SetId).Code);
        Assert.Equal("CSHARP_QUERY_DOCUMENT_NOT_READY", open.Finish(Token(3), "doc-a", null, true, ["host-b"], []).Code);
        Assert.True(open.Finish(Token(3), "doc-b", null, true, ["host-c"], []).Succeeded);

        var restored = Create();
        var kept = restored.Finish(Token(3), "doc-a", null, true, ["host-a"], []);
        var pending = restored.Detach("doc-a");
        restored.Restore(pending);
        Assert.True(restored.Read(Token(3), "doc-a", kept.WorkingSet!.SetId).Found);

        var settled = restored.Detach("doc-a");
        restored.Forget("doc-a", settled);
        restored.Restore(settled);
        Assert.Equal(WorkingSetCodes.NotFound, restored.Read(Token(3), "doc-a", kept.WorkingSet.SetId).Code);
    }

    [Fact]
    public void Empty_sets_digests_collisions_and_shutdown_are_explicit()
    {
        var registry = Create();
        var empty = registry.Finish(Token(1), "doc-a", null, true, [], []);
        Assert.True(empty.Succeeded);
        Assert.Equal(0, empty.WorkingSet!.MemberCount);
        Assert.Equal(WorkingSetRegistry.Digest([], []), empty.WorkingSet.MembershipSha256);
        Assert.Equal(WorkingSetRegistry.Digest(["b", "a"], []), WorkingSetRegistry.Digest(["a", "b"], []));
        Assert.Equal(WorkingSetRegistry.Digest(["b", "a"], ["c"]), WorkingSetRegistry.Digest(["c"], ["a", "b"]));
        Assert.Equal(WorkingSetCodes.NotBound, registry.Finish(Token(1), "doc-a", null, false, null, null).Code);
        var tooMany = Enumerable.Range(0, WorkingSetRegistry.MaxMembers + 1).Select(index => "member-" + index).ToArray();
        Assert.Equal(WorkingSetCodes.Capacity, registry.Finish(Token(1), "doc-c", null, true, tooMany, []).Code);
        Assert.True(registry.Read(Token(1), "doc-a", empty.WorkingSet.SetId).Found);
        Assert.True(registry.Finish(Token(1), "doc-a", "   ", true, ["host-a"], []).Succeeded);

        var fixedId = "ws1." + new string('c', 64);
        var colliding = new WorkingSetRegistry(static () => TimeSpan.Zero, static () => DateTimeOffset.UnixEpoch, () => fixedId);
        var first = colliding.Finish(Token(1), "doc-a", null, true, ["host-a"], []);
        var second = colliding.Finish(Token(1), "doc-a", null, true, ["host-b"], []);
        Assert.Equal(fixedId, first.WorkingSet!.SetId);
        Assert.Equal("CSHARP_QUERY_EXECUTION_FAILED", second.Code);
        Assert.Equal(["host-a"], colliding.Read(Token(1), "doc-a", fixedId).HostMembers);

        registry.Stop();
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(1), "doc-a", null, true, ["host-z"], []).Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(1), "doc-a", empty.WorkingSet.SetId).Code);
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
        var admission = registry.Enter(Token(1), "doc-a");
        Assert.True(admission.Accepted);
        registry.Release(Token(1));
        for (var index = 2; index <= WorkingSetRegistry.MaxTombstones + 5; index++)
        {
            registry.Release(Token(index));
        }

        Assert.True(registry.Epoch >= 1);
        Assert.InRange(Tombstones(registry), 0, WorkingSetRegistry.MaxTombstones);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(1), "doc-a", null, true, ["host-a"], [], admission.Flight).Code);
        Assert.Equal(0, registry.StoredSetCount);
        registry.Leave(admission.Flight);
        Assert.False(registry.Enter(Token(1), "doc-a").Accepted);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(1), "doc-a", null, true, ["again"], []).Code);

        for (var wave = 0; wave < 3; wave++)
        {
            var epoch = registry.Epoch;
            for (var release = 0; release < WorkingSetRegistry.MaxTombstones + 1; release++)
            {
                registry.Release(Token(1_000 + (wave * 100) + release, epoch));
            }
        }

        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(1), "doc-a", null, true, ["later"], []).Code);
        Assert.True(registry.Finish(Token(7, registry.Epoch), "doc-a", null, true, ["host-fresh"], []).Succeeded);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(1), "doc-a", "ws1." + new string('a', 64)).Code);
    }

    [Fact]
    public void An_unreleased_session_keeps_its_slot_and_a_released_token_does_not_return()
    {
        var clock = new ManualClock();
        var registry = Create(clock);
        for (var index = 1; index <= WorkingSetRegistry.MaxSessions; index++)
        {
            Assert.True(registry.Finish(Token(index), "doc-" + index, null, true, ["host"], []).Succeeded);
        }

        clock.Monotonic += TimeSpan.FromMinutes(31);
        Assert.Equal(WorkingSetCodes.Capacity, registry.Finish(Token(99), "doc-new", null, true, ["host"], []).Code);
        Assert.True(registry.Finish(Token(1), "doc-again", null, true, ["host"], []).Succeeded);
        registry.Release(Token(1));
        Assert.Equal(WorkingSetCodes.NotFound, registry.Finish(Token(1), "doc-again", null, true, ["host"], []).Code);
        Assert.True(registry.Finish(Token(99), "doc-new", null, true, ["host"], []).Succeeded);
    }

    [Fact]
    public void Cancelled_close_restore_preserves_capacity_and_a_released_token()
    {
        var open = Create();
        var live = open.Finish(Token(1), "doc-a", null, true, ["host-a"], []);
        var gone = open.Finish(Token(2), "doc-a", null, true, ["host-b"], []);
        var pending = open.Detach("doc-a");
        open.Release(Token(2));
        open.Restore(pending);
        Assert.True(open.Read(Token(1), "doc-a", live.WorkingSet!.SetId).Found);
        Assert.Equal(WorkingSetCodes.NotFound, open.Read(Token(2), "doc-a", gone.WorkingSet!.SetId).Code);
        Assert.Equal(1, open.StoredSetCount);

        var registry = Create();
        var kept = registry.Finish(Token(1), "doc-a", null, true, ["host-a"], []);
        var released = registry.Finish(Token(2), "doc-a", null, true, ["host-b"], []);
        var other = registry.Finish(Token(3), "doc-b", null, true, ["host-c"], []);
        var suspension = registry.Detach("doc-a");
        registry.Release(Token(2));
        while (registry.StoredSetCount < WorkingSetRegistry.MaxSets)
        {
            Assert.True(registry.Finish(Token(3), "doc-fill-" + registry.StoredSetCount, null, true, ["pad"], []).Succeeded);
        }

        registry.Restore(suspension);
        Assert.Equal(WorkingSetRegistry.MaxSets, registry.StoredSetCount);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(1), "doc-a", kept.WorkingSet!.SetId).Code);
        Assert.Equal(WorkingSetCodes.NotFound, registry.Read(Token(2), "doc-a", released.WorkingSet!.SetId).Code);
        Assert.True(registry.Read(Token(3), "doc-b", other.WorkingSet!.SetId).Found);

        var afterSeal = Create();
        var first = afterSeal.Finish(Token(4), "doc-a", null, true, ["host-a"], []);
        var sealedSuspension = afterSeal.Detach("doc-a");
        afterSeal.Release(Token(4));
        for (var index = 1; index <= WorkingSetRegistry.MaxTombstones + 1; index++)
        {
            afterSeal.Release(Token(10 + index));
        }

        afterSeal.Restore(sealedSuspension);
        Assert.Equal(0, afterSeal.StoredSetCount);
        Assert.Equal(WorkingSetCodes.NotFound, afterSeal.Read(Token(4), "doc-a", first.WorkingSet!.SetId).Code);
    }

    [Fact]
    public void Closed_document_bookkeeping_stays_bounded_for_an_in_flight_capture()
    {
        var registry = Create();
        var admission = registry.Enter(Token(1), "doc-target");
        Assert.True(admission.Accepted);
        registry.Forget("doc-target", registry.Detach("doc-target"));
        for (var index = 0; index < WorkingSetRegistry.MaxClosedDocuments; index++)
        {
            registry.Forget("doc-closed-" + index, null);
        }

        Assert.Equal(WorkingSetRegistry.MaxClosedDocuments, registry.ClosedDocumentCount);
        Assert.Equal(
            "CSHARP_QUERY_DOCUMENT_NOT_READY",
            registry.Finish(Token(1), "doc-target", null, true, ["host"], [], admission.Flight).Code);
        Assert.Equal(0, registry.StoredSetCount);
        registry.Leave(admission.Flight);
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

    private static string Token(int value, long epoch = 0) => epoch.ToString("x8") + value.ToString("x56");

    private static int Tombstones(WorkingSetRegistry registry) =>
        ((List<string>)typeof(WorkingSetRegistry)
            .GetField("_tombstones", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(registry)!).Count;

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
