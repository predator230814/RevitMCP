using System.Text.Json;
using Microsoft.Extensions.Hosting;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Server;

/// <summary>
/// One Addin-issued working-set lease per Revit instance. The token is never an MCP argument, a tool result, or a log field.
/// </summary>
internal sealed class WorkingSetSession : IHostedService
{
    private readonly IRevitInstanceDiscovery _discovery;
    private readonly IBridgeClientFactory _clients;
    private readonly ServerTimeouts _timeouts;
    private readonly SemaphoreSlim _mutex = new(1, 1);
    private readonly Dictionary<string, InstanceLease> _leases = new(StringComparer.Ordinal);
    private volatile bool _admissionClosed;
    private int _shutdownWaitEntries;

    public WorkingSetSession(IRevitInstanceDiscovery discovery, IBridgeClientFactory clients, ServerTimeouts timeouts)
    {
        _discovery = discovery;
        _clients = clients;
        _timeouts = timeouts;
    }

    public async Task<string?> ExistingLeaseAsync(string instanceId, CancellationToken cancellationToken)
    {
        await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return !_admissionClosed && _leases.TryGetValue(instanceId, out var lease) && !lease.Revoked
                ? lease.Token : null;
        }
        finally
        {
            _mutex.Release();
        }
    }

    public async Task<string?> LeaseForAsync(
        string instanceId,
        Func<CancellationToken, Task<string>> open,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentNullException.ThrowIfNull(open);
        await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_admissionClosed)
            {
                return null;
            }

            if (_leases.TryGetValue(instanceId, out var held))
            {
                if (held.Revoked)
                {
                    return null;
                }

                if (held.Token is not null)
                {
                    return held.Token;
                }
            }

            var token = await open(cancellationToken).ConfigureAwait(false);
            if (_admissionClosed)
            {
                if (WorkingSetRegistryShape.IsSessionToken(token))
                {
                    await ReleaseUncachedTokenAsync(instanceId, token).ConfigureAwait(false);
                }

                return null;
            }
            if (!WorkingSetRegistryShape.IsSessionToken(token))
            {
                return null;
            }

            if (_leases.TryGetValue(instanceId, out held) && held.Revoked)
            {
                return null;
            }

            _leases[instanceId] = new InstanceLease { Token = token };
            return token;
        }
        finally
        {
            _mutex.Release();
        }
    }

    public async Task NoteEndedAsync(string instanceId, string failedToken, CancellationToken cancellationToken)
    {
        await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_leases.TryGetValue(instanceId, out var held)
                && !held.Revoked
                && string.Equals(held.Token, failedToken, StringComparison.Ordinal))
            {
                held.Token = null;
            }
        }
        finally
        {
            _mutex.Release();
        }
    }

    internal int ShutdownWaitEntries => Volatile.Read(ref _shutdownWaitEntries);

    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        _admissionClosed = true;
        Interlocked.Increment(ref _shutdownWaitEntries);
        try
        {
            await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var discovered = await _discovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);
                foreach (var candidate in discovered)
                {
                    if (candidate.Registration is null
                        || string.IsNullOrWhiteSpace(candidate.Registration.PipeName)
                        || !_leases.TryGetValue(candidate.Registration.InstanceId, out var held)
                        || held.Revoked
                        || held.Token is null)
                    {
                        continue;
                    }

                    var token = held.Token;
                    held.Revoked = true;
                    held.Token = null;
                    try
                    {
                        await ReleaseTokenAsync(candidate.Registration, token, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                        // Best effort. The lease stays revoked here, so this process does not open it again.
                    }
                }
            }
            finally
            {
                _mutex.Release();
            }
        }
        catch (Exception)
        {
        }
    }

    private async Task ReleaseUncachedTokenAsync(string instanceId, string token)
    {
        try
        {
            var discovered = await _discovery.DiscoverAsync(CancellationToken.None).ConfigureAwait(false);
            foreach (var candidate in discovered)
            {
                if (candidate.Registration is null
                    || string.IsNullOrWhiteSpace(candidate.Registration.PipeName)
                    || !string.Equals(candidate.Registration.InstanceId, instanceId, StringComparison.Ordinal))
                {
                    continue;
                }

                await ReleaseTokenAsync(candidate.Registration, token, CancellationToken.None).ConfigureAwait(false);
                return;
            }
        }
        catch (Exception)
        {
            // Best effort. The token is not cached, so this process does not use it.
        }
    }

    private async Task ReleaseTokenAsync(
        RevitInstanceRegistration registration,
        string token,
        CancellationToken cancellationToken)
    {
        await using var client = await _clients
            .ConnectAsync(registration.PipeName, _timeouts.BootstrapTimeout, cancellationToken)
            .ConfigureAwait(false);
        var handshake = await client.HandshakeAsync(
            new BridgeHandshakeRequest
            {
                ExpectedInstanceId = registration.InstanceId,
                SupportedProtocolVersions = BridgeProtocol.SupportedVersions,
                ClientName = "RevitMCP.Server",
                ClientVersion = "0.1.0"
            },
            cancellationToken).ConfigureAwait(false);
        if (!BridgeProtocol.SupportsWorkingSets(handshake.SelectedProtocolVersion))
        {
            return;
        }

        await client.ReleaseWorkingSetsAsync(
            new ReleaseWorkingSetsRequest { SessionToken = token },
            _timeouts.CapabilityTimeout,
            cancellationToken).ConfigureAwait(false);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => ReleaseAsync(cancellationToken);

    internal static JsonElement? SanitizeDetails(JsonElement? details)
    {
        if (details is null || details.Value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? reason = null;
        int? failing = null;
        foreach (var property in details.Value.EnumerateObject())
        {
            if (property.NameEquals("reason") && property.Value.ValueKind == JsonValueKind.String)
            {
                reason = property.Value.GetString();
            }
            else if (property.NameEquals("failing_count") && property.Value.TryGetInt32(out var count))
            {
                failing = count;
            }
        }

        if (reason is null && failing is null)
        {
            return null;
        }

        return JsonSerializer.SerializeToElement(
            new WorkingSetFailureDetails { Reason = reason, FailingCount = failing },
            ContractJson.Options);
    }

    private sealed class InstanceLease
    {
        public string? Token { get; set; }

        public bool Revoked { get; set; }
    }
}

internal static class WorkingSetRegistryShape
{
    public static bool IsSessionToken(string? token)
    {
        return token is not null
            && token.Length == 64
            && token.All(static character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
    }
}
