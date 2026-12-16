using BimIt.Revit.Assistant;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantMcpRotationTests
{
    [Fact]
    public async Task An_admitted_call_never_observes_the_replacement_client()
    {
        var gate = new AssistantMcpCallGate(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(10));
        var previous = new object();
        var replacement = new object();
        Assert.True(gate.TryPublish(previous));
        Assert.Equal(AssistantMcpAdmission.Admitted, gate.TryAdmit(out var pinned));
        Assert.Same(previous, pinned);

        var replacementStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseReplacement = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = new List<object>();
        var rotation = gate.RotateAsync(
            async _ =>
            {
                replacementStarted.TrySetResult();
                await releaseReplacement.Task;
                return replacement;
            },
            client =>
            {
                if (client is not null)
                {
                    disposed.Add(client);
                }

                return ValueTask.CompletedTask;
            },
            CancellationToken.None);

        var sawClosed = false;
        for (var attempt = 0; attempt < 50 && !sawClosed; attempt++)
        {
            if (gate.TryAdmit(out _) == AssistantMcpAdmission.NotReady)
            {
                sawClosed = true;
                break;
            }

            gate.Complete();
            await Task.Delay(10);
        }

        Assert.True(sawClosed);
        Assert.Same(previous, pinned);
        gate.Complete();
        await replacementStarted.Task;
        releaseReplacement.TrySetResult();
        Assert.True(await rotation);
        Assert.Contains(previous, disposed);
        Assert.Equal(AssistantMcpAdmission.Admitted, gate.TryAdmit(out var next));
        Assert.Same(replacement, next);
        gate.Complete();
    }

    [Fact]
    public async Task Cancelled_rotation_fails_closed_and_does_not_restore_the_previous_client()
    {
        var gate = new AssistantMcpCallGate(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(10));
        var previous = new object();
        Assert.True(gate.TryPublish(previous));
        Assert.Equal(AssistantMcpAdmission.Admitted, gate.TryAdmit(out _));
        var disposed = new List<object>();
        using var cancellation = new CancellationTokenSource();
        var rotation = gate.RotateAsync(
            _ => throw new InvalidOperationException("The replacement client must not start."),
            client =>
            {
                if (client is not null)
                {
                    disposed.Add(client);
                }

                return ValueTask.CompletedTask;
            },
            cancellation.Token);

        cancellation.Cancel();
        Assert.False(await rotation);
        Assert.Contains(previous, disposed);
        gate.Complete();
        Assert.Equal(AssistantMcpAdmission.NotReady, gate.TryAdmit(out var client));
        Assert.Null(client);
    }

    [Fact]
    public async Task Failed_rotation_fails_closed_and_does_not_expose_the_previous_client()
    {
        var gate = new AssistantMcpCallGate(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(10));
        var previous = new object();
        Assert.True(gate.TryPublish(previous));
        var disposed = new List<object>();
        var started = false;
        var rotation = await gate.RotateAsync(
            _ =>
            {
                started = true;
                throw new InvalidOperationException("The replacement server did not become ready.");
            },
            client =>
            {
                if (client is not null)
                {
                    disposed.Add(client);
                }

                return ValueTask.CompletedTask;
            },
            CancellationToken.None);

        Assert.True(started);
        Assert.False(rotation);
        Assert.Contains(previous, disposed);
        Assert.Equal(AssistantMcpAdmission.NotReady, gate.TryAdmit(out var client));
        Assert.Null(client);
        Assert.False(gate.TryPublish(previous));
    }
}
