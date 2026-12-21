using BimIt.Revit.Addin.Assistant;
using BimIt.Revit.Assistant.Ipc;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class ControlledWriteOutcomeDeliveryTests
{
    [Fact]
    public void Repeated_rejection_is_ignored_but_a_different_proposal_is_recorded()
    {
        var log = new ControlledWriteOutcomeLog();
        Assert.True(log.Record("rejected", "intent-a", "doc-a", null));
        Assert.False(log.Record("rejected", "intent-a", "doc-a", null));
        Assert.True(log.Record("rejected", "intent-b", "doc-a", null));
    }

    [Fact]
    public void A_delayed_presentation_notice_does_not_replace_a_terminal_outcome()
    {
        var log = new ControlledWriteOutcomeLog();
        Assert.True(log.Record("applied_verified", "intent-1", "doc-a", "Appliqué"));
        Assert.False(log.Record("presentation_requested", "intent-1", "doc-a", "Encore demandé"));
        Assert.False(log.Record("presentation_busy", "intent-1", "doc-a", "Occupé"));

        Assert.True(log.TryTake(snapshot: true, out _, out _, out var payload));
        Assert.Contains("applied_verified", payload, StringComparison.Ordinal);
        Assert.DoesNotContain("presentation_requested", payload, StringComparison.Ordinal);
        Assert.DoesNotContain("presentation_busy", payload, StringComparison.Ordinal);
    }

    [Fact]
    public void A_duplicate_lower_sequence_is_not_how_the_log_stores_a_newer_equal_rank()
    {
        var log = new ControlledWriteOutcomeLog();
        Assert.True(log.Record("awaiting_approval", "intent-1", "doc-a", "first-summary"));
        Assert.True(log.Record("awaiting_approval", "intent-1", "doc-a", "second-summary"));
        Assert.True(log.TryTake(snapshot: true, out _, out var through, out var payload));
        Assert.Equal(2, through);
        Assert.Contains("second-summary", payload, StringComparison.Ordinal);
        Assert.DoesNotContain("first-summary", payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_flush_started_while_another_is_sending_still_delivers_the_later_notice()
    {
        var log = new ControlledWriteOutcomeLog();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var payloads = new List<string>();
        var sender = new ControlledWriteOutcomeSender(log, async (payload, _) =>
        {
            lock (payloads)
            {
                payloads.Add(payload);
            }

            if (payloads.Count == 1)
            {
                started.TrySetResult();
                await release.Task;
            }

            return true;
        });

        Assert.True(log.Record("awaiting_approval", "intent-1", "doc-a", null));
        var first = sender.Notify(snapshot: false);
        await started.Task;
        Assert.True(log.Record("applied_verified", "intent-2", "doc-a", null));
        var second = sender.Notify(snapshot: false);
        release.TrySetResult();
        await first;
        await second;

        Assert.Equal(2, payloads.Count);
        Assert.Contains("intent-1", payloads[0], StringComparison.Ordinal);
        Assert.Contains("intent-2", payloads[1], StringComparison.Ordinal);
        Assert.False(log.HasUnsent);
    }

    [Fact]
    public async Task A_rejected_acknowledgement_leaves_the_notice_pending()
    {
        var log = new ControlledWriteOutcomeLog();
        var sender = new ControlledWriteOutcomeSender(log, (_, _) => Task.FromResult(false));
        Assert.True(log.Record("presentation_busy", "intent-busy", "doc-a", "Pas affiché"));
        await sender.Notify(snapshot: false);
        Assert.True(log.HasUnsent);
        Assert.True(log.TryTake(snapshot: true, out _, out _, out var payload));
        Assert.Contains("presentation_busy", payload, StringComparison.Ordinal);
    }
}
