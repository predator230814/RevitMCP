namespace BimIt.Revit.Addin.Assistant;

/// <summary>
/// Sends queued outcome batches one at a time. A flush that starts while another
/// is in progress is kept and runs after it. A failed send leaves the batch unsent.
/// </summary>
internal sealed class ControlledWriteOutcomeSender
{
    private readonly object _gate = new();
    private readonly ControlledWriteOutcomeLog _log;
    private readonly Func<string, CancellationToken, Task<bool>> _send;
    private readonly TimeSpan _timeout;
    private Task _tail = Task.CompletedTask;
    private bool _snapshotRequested;

    public ControlledWriteOutcomeSender(
        ControlledWriteOutcomeLog log,
        Func<string, CancellationToken, Task<bool>> send,
        TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(send);
        _log = log;
        _send = send;
        _timeout = timeout ?? TimeSpan.FromSeconds(2);
    }

    public Task Notify(bool snapshot)
    {
        lock (_gate)
        {
            if (snapshot)
            {
                _snapshotRequested = true;
            }

            var next = _tail.ContinueWith(
                static (_, state) => ((ControlledWriteOutcomeSender)state!).DrainOnceAsync(),
                this,
                CancellationToken.None,
                TaskContinuationOptions.RunContinuationsAsynchronously,
                TaskScheduler.Default).Unwrap();
            _tail = next.ContinueWith(
                static completed => { _ = completed.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            return next;
        }
    }

    private async Task DrainOnceAsync()
    {
        bool snapshot;
        lock (_gate)
        {
            snapshot = _snapshotRequested;
            _snapshotRequested = false;
        }

        if (!_log.TryTake(snapshot, out var generation, out var through, out var payload) || payload is null)
        {
            return;
        }

        bool accepted;
        try
        {
            using var timeout = new CancellationTokenSource(_timeout);
            accepted = await _send(payload, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
            accepted = false;
        }

        if (accepted)
        {
            _log.MarkSent(generation, through);
        }
    }
}
