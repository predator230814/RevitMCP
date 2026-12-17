using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using BimIt.Revit.Server;
using Xunit;

namespace BimIt.Revit.Server.Tests;

public sealed class WorkingSetSessionRoutingTests
{
    [Fact]
    public async Task Select_forwards_owned_lease_and_preserves_verified_restoration()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(Instance("instance-a", "pipe-a"));
        var token = new string('a', 64);
        var client = new RecordingBridgeClient
        {
            Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(TestSupport.CreateRegistration("instance-a", "pipe-a"), 36)),
            OpenWorkingSetSession = _ => Task.FromResult(new OpenWorkingSetSessionResult { SessionToken = token }),
            CaptureWorkingSet = (_, _, _) => Task.FromResult(Captured()),
            SelectWorkingSet = request =>
            {
                Assert.Equal(("doc", "set", token), (request.DocumentId, request.SetId, request.SessionToken));
                throw new BridgeException(CapabilityErrorCodes.UiInteractionUnverified, "Selection mismatch.",
                    JsonSerializer.SerializeToElement(new { previous_selection_restored = true, targets = new[] { "private-ref" } }));
            }
        };
        var factory = new RecordingBridgeClientFactory { Connect = (_, _, _) => Task.FromResult(client) };
        var timeouts = new ServerTimeouts();
        var service = new CaptureWorkingSetApplicationService(discovery, factory, timeouts, new WorkingSetSession(discovery, factory, timeouts));
        Assert.True((await service.ExecuteAsync("instance-a", Request(), CancellationToken.None)).IsSuccess);
        var result = await service.SelectAsync("instance-a", "doc", "set", CancellationToken.None);
        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, result.ErrorCode);
        Assert.True(result.Details!.Value.GetProperty("previous_selection_restored").GetBoolean());
        Assert.DoesNotContain("private-ref", result.Details.Value.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(1, client.OpenWorkingSetSessionCalls);
    }

    [Fact]
    public async Task Drop_routes_with_the_existing_lease_and_the_supplied_document()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(Instance("instance-a", "pipe-a"));
        var token = new string('a', 64);
        var client = new RecordingBridgeClient
        {
            Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(TestSupport.CreateRegistration("instance-a", "pipe-a"), 35)),
            OpenWorkingSetSession = _ => Task.FromResult(new OpenWorkingSetSessionResult { SessionToken = token }),
            CaptureWorkingSet = (_, _, _) => Task.FromResult(Captured())
        };
        var factory = new RecordingBridgeClientFactory { Connect = (_, _, _) => Task.FromResult(client) };
        var timeouts = new ServerTimeouts();
        var session = new WorkingSetSession(discovery, factory, timeouts);
        var service = new CaptureWorkingSetApplicationService(discovery, factory, timeouts, session);
        Assert.True((await service.ExecuteAsync("instance-a", Request(), CancellationToken.None)).IsSuccess);

        var dropped = await service.DropAsync("instance-a", "stored-document", "owned-set", CancellationToken.None);
        Assert.True(dropped.Result!.Dropped);
        var sent = Assert.Single(client.DroppedSets);
        Assert.Equal(("stored-document", "owned-set", token), (sent.DocumentId, sent.SetId, sent.SessionToken));
        Assert.Equal(1, client.OpenWorkingSetSessionCalls);
    }

    [Theory]
    [InlineData(34, BridgeErrorCodes.ProtocolIncompatible)]
    [InlineData(35, WorkingSetCodes.NotFound)]
    public async Task Drop_without_a_cached_lease_does_not_open_one(int version, string expected)
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(Instance("instance-a", "pipe-a"));
        var client = new RecordingBridgeClient
        {
            Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(TestSupport.CreateRegistration("instance-a", "pipe-a"), version))
        };
        var factory = new RecordingBridgeClientFactory { Connect = (_, _, _) => Task.FromResult(client) };
        var timeouts = new ServerTimeouts();
        var service = new CaptureWorkingSetApplicationService(discovery, factory, timeouts, new WorkingSetSession(discovery, factory, timeouts));
        var result = await service.DropAsync("instance-a", "doc-a", "set-id", CancellationToken.None);
        Assert.Equal(expected, result.ErrorCode);
        Assert.Equal(0, client.OpenWorkingSetSessionCalls);
    }

    [Theory]
    [InlineData(35, BridgeErrorCodes.ProtocolIncompatible)]
    [InlineData(36, WorkingSetCodes.NotFound)]
    [InlineData(37, BridgeErrorCodes.ProtocolIncompatible)]
    public async Task Select_without_a_cached_lease_does_not_open_one(int version, string expected)
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(Instance("instance-a", "pipe-a"));
        var client = new RecordingBridgeClient
        {
            Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(TestSupport.CreateRegistration("instance-a", "pipe-a"), version))
        };
        var factory = new RecordingBridgeClientFactory { Connect = (_, _, _) => Task.FromResult(client) };
        var timeouts = new ServerTimeouts();
        var service = new CaptureWorkingSetApplicationService(discovery, factory, timeouts, new WorkingSetSession(discovery, factory, timeouts));
        var result = await service.SelectAsync("instance-a", "doc-a", "set-id", CancellationToken.None);
        Assert.Equal(expected, result.ErrorCode);
        Assert.Equal(0, client.OpenWorkingSetSessionCalls);
    }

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

    [Fact]
    public async Task A_late_failure_for_an_old_lease_does_not_drop_its_replacement()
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
            CaptureWorkingSet = (request, _, _) => request.SessionToken == new string('a', 64)
                ? throw new BridgeException(WorkingSetCodes.SessionEnded, WorkingSetCodes.NotFoundMessage)
                : Task.FromResult(Captured())
        };
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (_, _, _) => Task.FromResult(client)
        };
        var session = new WorkingSetSession(discovery, factory, new ServerTimeouts());
        var service = new CaptureWorkingSetApplicationService(discovery, factory, new ServerTimeouts(), session);

        var ended = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        var replacement = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        await session.NoteEndedAsync("instance-a", new string('a', 64), CancellationToken.None);
        var afterLateFailure = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);

        Assert.Equal(WorkingSetCodes.NotFound, ended.ErrorCode);
        Assert.True(replacement.IsSuccess);
        Assert.True(afterLateFailure.IsSuccess);
        Assert.Equal(2, client.OpenWorkingSetSessionCalls);
        Assert.Equal(new[] { new string('a', 64), new string('c', 64), new string('c', 64) }, client.CapturedSessionTokens);
    }

    [Fact]
    public async Task Shutdown_admits_no_new_lease()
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

        await session.StopAsync(CancellationToken.None);
        var blocked = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);

        Assert.Equal(WorkingSetCodes.NotFound, blocked.ErrorCode);
        Assert.Equal(0, clients["pipe-a"].OpenWorkingSetSessionCalls);

        var held = new WorkingSetSession(discovery, factory, new ServerTimeouts());
        var heldService = new CaptureWorkingSetApplicationService(discovery, factory, new ServerTimeouts(), held);
        Assert.True((await heldService.ExecuteAsync("instance-a", Request(), CancellationToken.None)).IsSuccess);
        await held.StopAsync(CancellationToken.None);
        var sameInstance = await heldService.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        var otherInstance = await heldService.ExecuteAsync("instance-b", Request(), CancellationToken.None);

        Assert.Equal(WorkingSetCodes.NotFound, sameInstance.ErrorCode);
        Assert.Equal(WorkingSetCodes.NotFound, otherInstance.ErrorCode);
        Assert.Equal(1, clients["pipe-a"].OpenWorkingSetSessionCalls);
        Assert.Equal(0, clients["pipe-b"].OpenWorkingSetSessionCalls);
    }

    [Fact]
    public async Task Cancelled_shutdown_during_an_admitted_open_does_not_keep_the_lease()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(Instance("instance-a", "pipe-a"));
        var openEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishOpen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new RecordingBridgeClient
        {
            Handshake = (_, _) => Task.FromResult(Handshake("instance-a")),
            OpenWorkingSetSession = async _ =>
            {
                openEntered.TrySetResult();
                await finishOpen.Task.ConfigureAwait(false);
                return new OpenWorkingSetSessionResult { SessionToken = new string('a', 64) };
            },
            CaptureWorkingSet = (_, _, _) => Task.FromResult(Captured())
        };
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (_, _, _) => Task.FromResult(client)
        };
        var session = new WorkingSetSession(discovery, factory, new ServerTimeouts());
        var service = new CaptureWorkingSetApplicationService(discovery, factory, new ServerTimeouts(), session);

        var capture = service.ExecuteAsync("instance-a", Request(), CancellationToken.None);
        await openEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        using var shutdown = new CancellationTokenSource();
        var stopping = session.StopAsync(shutdown.Token);
        Assert.Equal(1, session.ShutdownWaitEntries);
        shutdown.Cancel();
        finishOpen.TrySetResult();

        var result = await capture.WaitAsync(TimeSpan.FromSeconds(5));
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        var again = await service.ExecuteAsync("instance-a", Request(), CancellationToken.None);

        Assert.Equal(WorkingSetCodes.NotFound, result.ErrorCode);
        Assert.Equal(WorkingSetCodes.NotFound, again.ErrorCode);
        Assert.Equal(1, client.OpenWorkingSetSessionCalls);
        Assert.Empty(client.CapturedSessionTokens);
        Assert.Equal(new string('a', 64), client.ReleasedSessionTokens.Single());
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
