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
    private bool _admissionClosed;

    public WorkingSetSession(IRevitInstanceDiscovery discovery, IBridgeClientFactory clients, ServerTimeouts timeouts)
    {
        _discovery = discovery;
        _clients = clients;
        _timeouts = timeouts;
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

    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                _admissionClosed = true;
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
                        await using var client = await _clients
                            .ConnectAsync(candidate.Registration.PipeName, _timeouts.BootstrapTimeout, cancellationToken)
                            .ConfigureAwait(false);
                        var handshake = await client.HandshakeAsync(
                            new BridgeHandshakeRequest
                            {
                                ExpectedInstanceId = candidate.Registration.InstanceId,
                                SupportedProtocolVersions = BridgeProtocol.SupportedVersions,
                                ClientName = "RevitMCP.Server",
                                ClientVersion = "0.1.0"
                            },
                            cancellationToken).ConfigureAwait(false);
                        if (!BridgeProtocol.SupportsWorkingSets(handshake.SelectedProtocolVersion))
                        {
                            continue;
                        }

                        await client.ReleaseWorkingSetsAsync(
                            new ReleaseWorkingSetsRequest { SessionToken = token },
                            _timeouts.CapabilityTimeout,
                            cancellationToken).ConfigureAwait(false);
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
