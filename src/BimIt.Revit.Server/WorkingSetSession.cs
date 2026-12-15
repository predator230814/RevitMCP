using System.Text.Json;
using Microsoft.Extensions.Hosting;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Server;

/// <summary>
/// The MCP Server process token. It is never an MCP argument, a tool result, or a log field.
/// </summary>
internal sealed class WorkingSetSession : IHostedService
{
    private readonly IRevitInstanceDiscovery _discovery;
    private readonly IBridgeClientFactory _clients;
    private readonly ServerTimeouts _timeouts;

    public WorkingSetSession(IRevitInstanceDiscovery discovery, IBridgeClientFactory clients, ServerTimeouts timeouts)
    {
        _discovery = discovery;
        _clients = clients;
        _timeouts = timeouts;
    }

    private readonly object _mint = new();
    private string? _token;

    public string GetOrMint(long epoch)
    {
        lock (_mint)
        {
            return _token ??= WorkingSetTokens.Mint(epoch);
        }
    }

    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            var discovered = await _discovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);
            foreach (var candidate in discovered)
            {
                if (candidate.Registration is null || string.IsNullOrWhiteSpace(candidate.Registration.PipeName))
                {
                    continue;
                }

                if (candidate.Registration.BridgeProtocolVersion != BridgeProtocol.WorkingSetsVersion)
                {
                    continue;
                }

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
                        new ReleaseWorkingSetsRequest { SessionToken = GetOrMint(handshake.WorkingSetEpoch) },
                        _timeouts.CapabilityTimeout,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Best effort. A missed release leaves sets until idle expiry, document close, or Revit shutdown.
                }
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
}
