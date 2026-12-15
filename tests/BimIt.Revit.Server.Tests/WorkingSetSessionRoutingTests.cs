using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using BimIt.Revit.Server;
using Xunit;

namespace BimIt.Revit.Server.Tests;

public sealed class WorkingSetSessionRoutingTests
{
    [Fact]
    public async Task Each_Revit_instance_gets_its_own_lease_and_release_does_not_reopen_it()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(Instance("instance-a", "pipe-a"));
        discovery.Instances.Add(Instance("instance-b", "pipe-b"));
        var clients = new Dictionary<string, RecordingBridgeClient>(StringComparer.Ordinal);
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (pipe, _, _) => Task.FromResult(Client(clients, pipe))
        };
        var session = new WorkingSetSession(discovery, factory, new ServerTimeouts());
        var service = new CaptureWorkingSetApplicationService(discovery, factory, new ServerTimeouts(), session);

        var first = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        var second = await service.ExecuteAsync("instance-b", Request(), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(new string('a', 64), clients["pipe-a"].CapturedSessionTokens.Single());
        Assert.Equal(new string('b', 64), clients["pipe-b"].CapturedSessionTokens.Single());
        Assert.Equal(1, clients["pipe-a"].OpenWorkingSetSessionCalls);
        Assert.Equal(1, clients["pipe-b"].OpenWorkingSetSessionCalls);

        await session.ReleaseAsync(CancellationToken.None);

        Assert.Equal(new string('a', 64), clients["pipe-a"].ReleasedSessionTokens.Single());
        Assert.Equal(new string('b', 64), clients["pipe-b"].ReleasedSessionTokens.Single());
        var afterRelease = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        Assert.Equal(WorkingSetCodes.NotFound, afterRelease.ErrorCode);
        Assert.Equal(1, clients["pipe-a"].OpenWorkingSetSessionCalls);
        Assert.Empty(clients["pipe-a"].CapturedSessionTokens.Skip(1));
    }

    [Fact]
    public async Task An_ended_lease_is_replaced_on_the_next_capture_without_rebinding_the_old_token()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(Instance("instance-a", "pipe-a"));
        var opens = 0;
        var client = new RecordingBridgeClient
        {
            Handshake = (_, _) => Task.FromResult(Handshake("instance-a")),
            OpenWorkingSetSession = _ =>
            {
                opens++;
                return Task.FromResult(new OpenWorkingSetSessionResult
                {
                    SessionToken = opens == 1 ? new string('a', 64) : new string('c', 64)
                });
            },
            CaptureWorkingSet = (request, _, _) =>
            {
                if (request.SessionToken == new string('a', 64))
                {
                    throw new BridgeException(WorkingSetCodes.SessionEnded, WorkingSetCodes.NotFoundMessage);
                }

                return Task.FromResult(Captured());
            }
        };
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (_, _, _) => Task.FromResult(client)
        };
        var session = new WorkingSetSession(discovery, factory, new ServerTimeouts());
        var service = new CaptureWorkingSetApplicationService(discovery, factory, new ServerTimeouts(), session);

        var ended = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        var recovered = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);

        Assert.Equal(WorkingSetCodes.NotFound, ended.ErrorCode);
        Assert.True(recovered.IsSuccess);
        Assert.Equal(new[] { new string('a', 64), new string('c', 64) }, client.CapturedSessionTokens);
        Assert.Equal(2, client.OpenWorkingSetSessionCalls);

        await session.ReleaseAsync(CancellationToken.None);
        var revoked = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        Assert.Equal(WorkingSetCodes.NotFound, revoked.ErrorCode);
        Assert.Equal(2, client.OpenWorkingSetSessionCalls);
        Assert.Equal(new string('c', 64), client.ReleasedSessionTokens.Single());
    }

    private static RecordingBridgeClient Client(Dictionary<string, RecordingBridgeClient> clients, string pipe)
    {
        if (clients.TryGetValue(pipe, out var existing))
        {
            return existing;
        }

        var instanceId = pipe == "pipe-a" ? "instance-a" : "instance-b";
        var token = pipe == "pipe-a" ? new string('a', 64) : new string('b', 64);
        var client = new RecordingBridgeClient
        {
            Handshake = (_, _) => Task.FromResult(Handshake(instanceId)),
            OpenWorkingSetSession = _ => Task.FromResult(new OpenWorkingSetSessionResult { SessionToken = token }),
            CaptureWorkingSet = (_, _, _) => Task.FromResult(Captured())
        };
        clients.Add(pipe, client);
        return client;
    }

    private static DiscoveredInstance Instance(string instanceId, string pipe)
    {
        var registration = TestSupport.CreateRegistration(instanceId, pipe);
        return new DiscoveredInstance
        {
            State = DiscoveryState.Ready,
            Registration = new RevitInstanceRegistration
            {
                InstanceId = registration.InstanceId,
                ProcessId = registration.ProcessId,
                ProcessStartTimeUtc = registration.ProcessStartTimeUtc,
                WindowsSessionId = registration.WindowsSessionId,
                RevitVersion = registration.RevitVersion,
                RevitBuild = registration.RevitBuild,
                AddinVersion = registration.AddinVersion,
                BridgeProtocolVersion = BridgeProtocol.WorkingSetsVersion,
                PipeName = registration.PipeName,
                RegistrationCreatedUtc = registration.RegistrationCreatedUtc
            },
            Handshake = Handshake(instanceId)
        };
    }

    private static BridgeHandshakeResult Handshake(string instanceId)
    {
        var handshake = TestSupport.CreateHandshake(TestSupport.CreateRegistration(instanceId, "unused"), BridgeProtocol.WorkingSetsVersion);
        return handshake;
    }

    private static CaptureWorkingSetRequest Request() => new()
    {
        DocumentId = "doc-a",
        Source = "return 1;"
    };

    private static CaptureWorkingSetResult Captured() => new()
    {
        Result = JsonSerializer.SerializeToElement(1),
        SourceSha256 = "abc",
        CacheKey = "key",
        PolicyVersion = 8,
        RevitApi = new RunCSharpQueryApiIdentity { Name = "RevitAPI", Version = "26.5.0.0" },
        CompileOutcome = "success",
        DurationMs = 1,
        ResultCharacters = 1
    };
}
