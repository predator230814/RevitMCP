namespace BimIt.Revit.Assistant;

internal enum AssistantMcpAdmission
{
    Admitted,
    NotInitialized,
    NotReady
}

/// <summary>
/// Pins each admitted call to the client that accepted it. Rotation never hands that call the replacement.
/// A failed or cancelled rotation disposes the previous client and stays closed until a later rotation succeeds.
/// </summary>
internal sealed class AssistantMcpCallGate
{
    private readonly object _gate = new();
    private readonly TimeSpan _idleTimeout;
    private readonly TimeSpan _poll;
    private object? _client;
    private int _inFlight;
    private bool _rotating;
    private bool _failedClosed;

    public AssistantMcpCallGate()
        : this(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(20))
    {
    }

    internal AssistantMcpCallGate(TimeSpan idleTimeout, TimeSpan poll)
    {
        if (idleTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(idleTimeout));
        }

        if (poll <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(poll));
        }

        _idleTimeout = idleTimeout;
        _poll = poll;
    }

    public AssistantMcpAdmission TryAdmit(out object? client)
    {
        lock (_gate)
        {
            if (_rotating || _failedClosed)
            {
                client = null;
                return AssistantMcpAdmission.NotReady;
            }

            if (_client is null)
            {
                client = null;
                return AssistantMcpAdmission.NotInitialized;
            }

            client = _client;
            _inFlight++;
            return AssistantMcpAdmission.Admitted;
        }
    }

    public void Complete()
    {
        lock (_gate)
        {
            if (_inFlight > 0)
            {
                _inFlight--;
            }
        }
    }

    public bool TryPublish(object client)
    {
        ArgumentNullException.ThrowIfNull(client);
        lock (_gate)
        {
            if (_rotating || _failedClosed)
            {
                return false;
            }

            _client = client;
            return true;
        }
    }

    public object? Detach()
    {
        lock (_gate)
        {
            var client = _client;
            _client = null;
            _failedClosed = true;
            _rotating = false;
            return client;
        }
    }

    public async Task<bool> RotateAsync(
        Func<CancellationToken, Task<object?>> startNext,
        Func<object?, ValueTask> dispose,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(startNext);
        ArgumentNullException.ThrowIfNull(dispose);
        object? previous;
        lock (_gate)
        {
            if (_rotating)
            {
                return false;
            }

            _rotating = true;
            previous = _client;
            _client = null;
        }

        try
        {
            await WaitForIdleAsync(cancellationToken).ConfigureAwait(false);
            await DisposeQuietly(dispose, previous).ConfigureAwait(false);
            previous = null;
            var next = await startNext(cancellationToken).ConfigureAwait(false);
            if (next is null)
            {
                FailClosed();
                return false;
            }

            lock (_gate)
            {
                _client = next;
                _failedClosed = false;
                _rotating = false;
            }

            return true;
        }
        catch (Exception)
        {
            await DisposeQuietly(dispose, previous).ConfigureAwait(false);
            FailClosed();
            return false;
        }
    }

    private async Task WaitForIdleAsync(CancellationToken cancellationToken)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        while (true)
        {
            lock (_gate)
            {
                if (_inFlight == 0)
                {
                    return;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (System.Diagnostics.Stopwatch.GetElapsedTime(started) >= _idleTimeout)
            {
                return;
            }

            await Task.Delay(_poll, cancellationToken).ConfigureAwait(false);
        }
    }

    private void FailClosed()
    {
        lock (_gate)
        {
            _client = null;
            _failedClosed = true;
            _rotating = false;
        }
    }

    private static async Task DisposeQuietly(Func<object?, ValueTask> dispose, object? client)
    {
        if (client is null)
        {
            return;
        }

        try
        {
            await dispose(client).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The previous client is already abandoned. Disposal failure still leaves the gate closed.
        }
    }
}
