using System.Diagnostics;
using System.Text.Json;
using BimIt.Revit.Bridge.Implementation;
using BimIt.Revit.Contracts;
using StreamJsonRpc;
using Xunit;

namespace BimIt.Revit.Bridge.Tests;

public sealed class UiInteractBridgeTests
{
    [Fact]
    public void Protocol_33_keeps_ui_interact_and_linked_selection_and_limits_generated_write()
    {
        Assert.Equal(31, BridgeProtocol.UiInteractVersion);
        Assert.Equal(32, BridgeProtocol.LinkedSelectionVersion);
        Assert.Equal(36, BridgeProtocol.CurrentVersion);
        Assert.Equal(new[] { 31 }.Concat(BridgeProtocol.GeneratedCSharpWriteContextVersions), BridgeProtocol.UiInteractVersions);
        Assert.Equal(new[] { 32 }.Concat(BridgeProtocol.UiInteractVersions), BridgeProtocol.LinkedSelectionVersions);
        Assert.Equal(new[] { 33 }.Concat(BridgeProtocol.LinkedSelectionVersions), BridgeProtocol.LinkedExecutionContextVersions);
        Assert.Equal(new[] { 36, 35 }.Concat(BridgeProtocol.WorkingSetsVersions), BridgeProtocol.SupportedVersions);
        Assert.Equal(new[] { 34 }.Concat(BridgeProtocol.LinkedExecutionContextVersions), BridgeProtocol.WorkingSetsVersions);
        for (var version = 0; version <= 40; version++)
        {
            Assert.Equal(version is 31 or 32 or 33 or 34 or 35 or 36, BridgeProtocol.SupportsUiInteract(version));
            Assert.Equal(version is 32 or 33 or 34 or 35 or 36, BridgeProtocol.SupportsLinkedSelection(version));
            Assert.Equal(version is 33 or 34 or 35 or 36, BridgeProtocol.SupportsGeneratedCSharpWrite(version));
            Assert.Equal(version is 34 or 35 or 36, BridgeProtocol.SupportsWorkingSets(version));
        }

        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(31));
        Assert.True(BridgeProtocol.SupportsGeneratedCSharpWrite(33));
        Assert.True(BridgeProtocol.SupportsRunCSharpQuery(31));
        Assert.True(BridgeProtocol.SupportsGetContext(31));
        Assert.True(BridgeProtocol.SupportsGetSelection(31));
        Assert.True(BridgeProtocol.SupportsReadOperations(31));
        Assert.True(BridgeProtocol.SupportsGetContext(32)); Assert.True(BridgeProtocol.SupportsGetContext(33)); Assert.True(BridgeProtocol.SupportsGetContext(34)); Assert.False(BridgeProtocol.SupportsGetContext(37));
    }

    [Fact]
    public void A_full_host_advertises_31_only_with_the_ui_interact_service()
    {
        var metadata = TestSupport.CreateMetadata();
        var services = new Unused();
        var without = Advertise(metadata, services, uiInteract: null);
        Assert.Equal(BridgeProtocol.GeneratedCSharpWriteContextVersions, without.SupportedProtocolVersions);
        Assert.DoesNotContain(31, without.SupportedProtocolVersions);

        var with = Advertise(metadata, services, new CountingUiInteract());
        Assert.Equal(BridgeProtocol.LinkedExecutionContextVersions, with.SupportedProtocolVersions);
        Assert.Equal(33, with.SupportedProtocolVersions[0]);
        Assert.DoesNotContain(34, with.SupportedProtocolVersions);
        Assert.Contains(31, with.SupportedProtocolVersions);

        // ui_interact alone never lifts a host without the protocol-30 services to 31.
        var noWrite = Advertise(metadata, services, new CountingUiInteract(), includeWrite: false);
        Assert.Equal(BridgeProtocol.CSharpPolicyV3Versions, noWrite.SupportedProtocolVersions);
        Assert.DoesNotContain(31, noWrite.SupportedProtocolVersions);

        var workingSets = Advertise(metadata, services, new CountingUiInteract(), captureWorkingSet: new RecordingCapture());
        Assert.Equal(BridgeProtocol.WorkingSetsVersions, workingSets.SupportedProtocolVersions);
        Assert.Equal(34, workingSets.SupportedProtocolVersions[0]);
    }

    [Fact]
    public async Task Protocol_33_refuses_capture_before_the_service_and_34_reaches_it()
    {
        var capture = new RecordingCapture();
        var request = new CaptureWorkingSetRequest
        {
            DocumentId = "doc",
            Source = "return 1;",
            SessionToken = new string('a', 64),
        };

        var adapter33 = new StreamJsonRpcBridgeAdapter(
            new SelectedVersionHandshake(33),
            new FakeCapabilityService(),
            captureWorkingSet: capture);
        await adapter33.HandshakeAsync(Handshake(33), CancellationToken.None);
        var refused = await Assert.ThrowsAsync<LocalRpcException>(() => adapter33.CaptureWorkingSetAsync(request, CancellationToken.None));
        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, Assert.IsType<BridgeError>(refused.ErrorData).Code);
        Assert.Equal(0, capture.Calls);

        var adapter34 = new StreamJsonRpcBridgeAdapter(
            new SelectedVersionHandshake(34),
            new FakeCapabilityService(),
            captureWorkingSet: capture);
        await adapter34.HandshakeAsync(Handshake(34), CancellationToken.None);
        var result = await adapter34.CaptureWorkingSetAsync(request, CancellationToken.None);
        Assert.Equal(8, result.PolicyVersion);
        Assert.Equal(1, capture.Calls);
    }

    [Theory]
    [InlineData(34)]
    [InlineData(35)]
    [InlineData(36)]
    [InlineData(37)]
    public async Task Drop_requires_negotiated_protocol_35(int selected)
    {
        var service = new RecordingDrop();
        var host = Advertise(TestSupport.CreateMetadata(), new Unused(), new CountingUiInteract(), captureWorkingSet: service);
        Assert.Equal(35, host.SupportedProtocolVersions[0]);
        var adapter = new StreamJsonRpcBridgeAdapter(new SelectedVersionHandshake(selected), new FakeCapabilityService(), captureWorkingSet: service);
        await adapter.HandshakeAsync(Handshake(selected), CancellationToken.None);
        var request = new DropWorkingSetRequest { DocumentId = "a", SetId = "set", SessionToken = "lease" };
        if (selected is 35 or 36)
        {
            Assert.True((await adapter.DropWorkingSetAsync(request, CancellationToken.None)).Dropped);
        }
        else
        {
            var error = await Assert.ThrowsAsync<LocalRpcException>(() => adapter.DropWorkingSetAsync(request, CancellationToken.None));
            Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, Assert.IsType<BridgeError>(error.ErrorData).Code);
        }
    }

    [Theory]
    [InlineData(30)]
    [InlineData(29)]
    [InlineData(25)]
    [InlineData(37)]
    public async Task The_adapter_refuses_ui_interact_on_any_protocol_but_31_32_and_33(int selected)
    {
        var ui = new CountingUiInteract();
        var adapter = new StreamJsonRpcBridgeAdapter(new SelectedVersionHandshake(selected), new FakeCapabilityService(), uiInteract: ui);
        await adapter.HandshakeAsync(Handshake(selected), CancellationToken.None);

        var error = await Assert.ThrowsAsync<LocalRpcException>(() => adapter.UiInteractAsync(Select(), CancellationToken.None));

        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, Assert.IsType<BridgeError>(error.ErrorData).Code);
        Assert.Equal(0, ui.Calls);
    }

    [Theory]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(34)]
    public async Task The_adapter_runs_ui_interact_on_31_through_34_and_preserves_capability_errors_with_details(int selected)
    {
        var ui = new CountingUiInteract();
        var adapter = new StreamJsonRpcBridgeAdapter(new SelectedVersionHandshake(selected), new FakeCapabilityService(), uiInteract: ui);
        await adapter.HandshakeAsync(Handshake(selected), CancellationToken.None);

        var result = await adapter.UiInteractAsync(Select(), CancellationToken.None);
        Assert.Equal(UiInteractOutcomes.Selected, result.Outcome);
        Assert.Equal(1, ui.Calls);

        ui.Error = new BridgeException(
            CapabilityErrorCodes.UiInteractionTargetsUnresolved,
            "1 of 1 element_refs do not resolve.",
            System.Text.Json.JsonSerializer.SerializeToElement(new { unresolved_count = 1 }));
        var error = await Assert.ThrowsAsync<LocalRpcException>(() => adapter.UiInteractAsync(Select(), CancellationToken.None));
        var data = Assert.IsType<BridgeError>(error.ErrorData);
        Assert.Equal(CapabilityErrorCodes.UiInteractionTargetsUnresolved, data.Code);
        Assert.Equal(1, data.Details!.Value.GetProperty("unresolved_count").GetInt32());

        ui.Error = null;
        ui.Unexpected = new InvalidOperationException("internal path C:\\secret");
        var generic = await Assert.ThrowsAsync<LocalRpcException>(() => adapter.UiInteractAsync(Select(), CancellationToken.None));
        var genericData = Assert.IsType<BridgeError>(generic.ErrorData);
        Assert.Equal(CapabilityErrorCodes.ExecutionFailed, genericData.Code);
        Assert.DoesNotContain("secret", genericData.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_31_endpoint_without_the_service_refuses_the_call()
    {
        var adapter = new StreamJsonRpcBridgeAdapter(new SelectedVersionHandshake(31), new FakeCapabilityService());
        await adapter.HandshakeAsync(Handshake(31), CancellationToken.None);

        var error = await Assert.ThrowsAsync<LocalRpcException>(() => adapter.UiInteractAsync(Select(), CancellationToken.None));
        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, Assert.IsType<BridgeError>(error.ErrorData).Code);
    }

    [Fact]
    public async Task Over_the_pipe_31_round_trips_and_an_older_client_is_refused_locally()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var ui = new CountingUiInteract();
        await using var host = await StartAsync(ui);

        await using (var current = await ConnectAsync(host, BridgeProtocol.SupportedVersions, expected: 33))
        {
            var result = await current.UiInteractAsync(Select(), TimeSpan.FromSeconds(3), CancellationToken.None);
            Assert.Equal(UiInteractOutcomes.Selected, result.Outcome);
            Assert.Equal(2, result.RequestedCount);
            Assert.Equal(1, ui.Calls);
            Assert.Equal(new[] { "a", "a" }, ui.LastRequest!.ElementRefs);
        }

        await using var older = await ConnectAsync(host, BridgeProtocol.GeneratedCSharpWriteContextVersions, expected: 30);
        var error = await Assert.ThrowsAsync<BridgeException>(() =>
            older.UiInteractAsync(Select(), TimeSpan.FromSeconds(3), CancellationToken.None));
        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, error.ErrorCode);
        Assert.Equal(1, ui.Calls);
    }

    [Fact]
    public async Task Linked_element_refs_need_protocol_32_in_the_adapter_and_the_client()
    {
        var ui = new CountingUiInteract();
        var linked = new UiInteractRequest
        {
            Action = "select",
            DocumentId = "doc",
            LinkedElementRefs = ["le1.0123456789ab.abc"],
        };

        var on31 = new StreamJsonRpcBridgeAdapter(new SelectedVersionHandshake(31), new FakeCapabilityService(), uiInteract: ui);
        await on31.HandshakeAsync(Handshake(31), CancellationToken.None);
        var refused = await Assert.ThrowsAsync<LocalRpcException>(() => on31.UiInteractAsync(linked, CancellationToken.None));
        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, Assert.IsType<BridgeError>(refused.ErrorData).Code);
        Assert.Equal(0, ui.Calls);

        var on32 = new StreamJsonRpcBridgeAdapter(new SelectedVersionHandshake(32), new FakeCapabilityService(), uiInteract: ui);
        await on32.HandshakeAsync(Handshake(32), CancellationToken.None);
        var result = await on32.UiInteractAsync(linked, CancellationToken.None);
        Assert.Equal(UiInteractOutcomes.Selected, result.Outcome);
        Assert.Equal(1, ui.Calls);
    }

    [Fact]
    public async Task A_protocol_31_client_refuses_linked_refs_and_include_linked_locally_while_32_round_trips_them()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var ui = new CountingUiInteract();
        await using var host = await StartAsync(ui);
        var linked = new UiInteractRequest { Action = "select", DocumentId = "doc", LinkedElementRefs = ["le1.0123456789ab.abc"] };

        await using (var on31 = await ConnectAsync(host, BridgeProtocol.UiInteractVersions, expected: 31))
        {
            var error = await Assert.ThrowsAsync<BridgeException>(() =>
                on31.UiInteractAsync(linked, TimeSpan.FromSeconds(3), CancellationToken.None));
            Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, error.ErrorCode);
            Assert.Contains("32", error.Message, StringComparison.Ordinal);

            var selection = await Assert.ThrowsAsync<BridgeException>(() =>
                on31.GetSelectionAsync(new GetSelectionRequest { IncludeLinked = true }, TimeSpan.FromSeconds(3), CancellationToken.None));
            Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, selection.ErrorCode);
            Assert.Equal(0, ui.Calls);
        }

        await using var on32 = await ConnectAsync(host, BridgeProtocol.SupportedVersions, expected: 33);
        var result = await on32.UiInteractAsync(linked, TimeSpan.FromSeconds(3), CancellationToken.None);
        Assert.Equal(UiInteractOutcomes.Selected, result.Outcome);
        Assert.Equal(new[] { "le1.0123456789ab.abc" }, ui.LastRequest!.LinkedElementRefs);
    }

    [Fact]
    public async Task The_trusted_adapter_picks_read_policy_6_on_a_32_connection_and_3_on_older_ones()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var services = new Unused();
        await using var host = await StartAsync(new CountingUiInteract(), services);
        var request = new RunCSharpQueryRequest { DocumentId = "doc", Source = "return 1;" };

        await using (var on32 = await ConnectAsync(host, BridgeProtocol.SupportedVersions, expected: 33))
        {
            var result = await on32.RunCSharpQueryAsync(request, TimeSpan.FromSeconds(3), CancellationToken.None);
            Assert.Equal(6, result.PolicyVersion);
        }

        await using (var on31 = await ConnectAsync(host, BridgeProtocol.UiInteractVersions, expected: 31))
        {
            var result = await on31.RunCSharpQueryAsync(request, TimeSpan.FromSeconds(3), CancellationToken.None);
            Assert.Equal(3, result.PolicyVersion);
        }

        await using (var on30 = await ConnectAsync(host, BridgeProtocol.GeneratedCSharpWriteContextVersions, expected: 30))
        {
            var result = await on30.RunCSharpQueryAsync(request, TimeSpan.FromSeconds(3), CancellationToken.None);
            Assert.Equal(3, result.PolicyVersion);
        }

        Assert.Equal(new[] { 6, 3, 3 }, services.ReadPolicies);
    }

    private static UiInteractRequest Select() => new() { Action = "select", DocumentId = "doc", ElementRefs = ["a", "a"] };

    private static BridgeHandshakeRequest Handshake(int version) => new()
    {
        ExpectedInstanceId = "any",
        SupportedProtocolVersions = [version],
        ClientName = "RevitMCP.Tests",
    };

    private static BridgeInstanceMetadata Advertise(
        BridgeInstanceMetadata metadata,
        Unused services,
        IRevitUiInteractService? uiInteract,
        bool includeWrite = true,
        IRevitCaptureWorkingSetService? captureWorkingSet = null)
    {
        return NamedPipeBridgeHost.WithAdvertisedProtocol(
            metadata,
            new FakeCapabilityService(),
            new FakeQueryElementsService(),
            new FakeGetElementsService(),
            new FakeDescribeParametersService(),
            new FakeGetParameterValuesService(),
            new FakeGetMepTopologyService(),
            new FakePreviewParameterUpdatesService(),
            new FakeRequestParameterUpdateReviewService(),
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            includeWrite ? services : null,
            uiInteract,
            captureWorkingSet);
    }

    private static async Task<HostContext> StartAsync(IRevitUiInteractService ui, Unused? supplied = null)
    {
        var process = Process.GetCurrentProcess();
        var metadata = TestSupport.CreateMetadata(
            processId: process.Id,
            startTime: new DateTimeOffset(process.StartTime).ToUniversalTime(),
            sessionId: process.SessionId);
        var store = new FileRegistrationStore(Path.Combine(Path.GetTempPath(), "RevitMCP.Tests", Guid.NewGuid().ToString("N")));
        var services = supplied ?? new Unused();
        var host = await NamedPipeBridgeHost.StartAsync(
            metadata,
            store,
            new FakeCapabilityService(),
            new FakeQueryElementsService(),
            new FakeGetElementsService(),
            new FakeDescribeParametersService(),
            new FakeGetParameterValuesService(),
            new FakeGetMepTopologyService(),
            new FakePreviewParameterUpdatesService(),
            new FakeRequestParameterUpdateReviewService(),
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            services,
            runCSharpQuery: services,
            generatedCSharpWrite: services,
            uiInteract: ui,
            cancellationToken: CancellationToken.None);
        Assert.Equal(33, host.Metadata.SupportedProtocolVersions[0]);
        return new HostContext(host);
    }

    private static async Task<NamedPipeBridgeClient> ConnectAsync(HostContext context, IReadOnlyList<int> versions, int expected)
    {
        var client = await NamedPipeBridgeClient.ConnectAsync(context.Host.PipeName, TimeSpan.FromSeconds(3), CancellationToken.None);
        var handshake = await client.HandshakeAsync(new BridgeHandshakeRequest
        {
            ExpectedInstanceId = context.Host.Metadata.InstanceId,
            SupportedProtocolVersions = versions,
            ClientName = "RevitMCP.Tests",
        }, CancellationToken.None);
        Assert.Equal(expected, handshake.SelectedProtocolVersion);
        return client;
    }

    private sealed class HostContext(NamedPipeBridgeHost host) : IAsyncDisposable
    {
        public NamedPipeBridgeHost Host { get; } = host;

        public ValueTask DisposeAsync() => Host.DisposeAsync();
    }

    private sealed class SelectingUiInteract : CountingUiInteract, IRevitSelectWorkingSetService
    {
        public Task<UiInteractResult> SelectWorkingSetAsync(SelectWorkingSetRequest request, CancellationToken cancellationToken)
            => InteractAsync(new UiInteractRequest { Action = UiInteractActions.Select, DocumentId = request.DocumentId }, cancellationToken);
    }

    [Theory]
    [InlineData(35)]
    [InlineData(36)]
    [InlineData(37)]
    public async Task Select_requires_protocol_36(int selected)
    {
        var ui = new SelectingUiInteract();
        var host = Advertise(TestSupport.CreateMetadata(), new Unused(), ui, captureWorkingSet: new RecordingDrop());
        Assert.Equal(36, host.SupportedProtocolVersions[0]);
        var adapter = new StreamJsonRpcBridgeAdapter(new SelectedVersionHandshake(selected), new FakeCapabilityService(), uiInteract: ui);
        await adapter.HandshakeAsync(Handshake(selected), CancellationToken.None);
        var request = new SelectWorkingSetRequest { DocumentId = "doc", SetId = "set", SessionToken = "lease" };
        if (selected == 36)
        {
            await adapter.SelectWorkingSetAsync(request, CancellationToken.None);
            Assert.Equal(1, ui.Calls);
        }
        else
        {
            var error = await Assert.ThrowsAsync<LocalRpcException>(() => adapter.SelectWorkingSetAsync(request, CancellationToken.None));
            Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, Assert.IsType<BridgeError>(error.ErrorData).Code);
            Assert.Equal(0, ui.Calls);
        }
    }

    private class CountingUiInteract : IRevitUiInteractService
    {
        public int Calls { get; private set; }

        public UiInteractRequest? LastRequest { get; private set; }

        public BridgeException? Error { get; set; }

        public Exception? Unexpected { get; set; }

        public Task<UiInteractResult> InteractAsync(UiInteractRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request;
            if (Error is not null)
            {
                throw Error;
            }

            if (Unexpected is not null)
            {
                throw Unexpected;
            }

            return Task.FromResult(new UiInteractResult
            {
                Context = new UiInteractContext { InstanceId = "instance", DocumentId = request.DocumentId ?? "doc" },
                Action = request.Action ?? "",
                Outcome = UiInteractOutcomes.Selected,
                RequestedCount = request.ElementRefs?.Count ?? 0,
                UniqueCount = request.ElementRefs?.Distinct(StringComparer.Ordinal).Count() ?? 0,
                DuplicateCount = (request.ElementRefs?.Count ?? 0) - (request.ElementRefs?.Distinct(StringComparer.Ordinal).Count() ?? 0),
                PreviousSelectedCount = 0,
                SelectedCount = request.ElementRefs?.Distinct(StringComparer.Ordinal).Count() ?? 0,
                DocumentChanged = false,
            });
        }
    }

    private sealed class RecordingDrop : RecordingCapture, IRevitDropWorkingSetService
    {
        public Task<DropWorkingSetResult> DropWorkingSetAsync(DropWorkingSetRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new DropWorkingSetResult { Dropped = true });
    }

    private class RecordingCapture : IRevitCaptureWorkingSetService
    {
        public int Calls { get; private set; }

        public Task<OpenWorkingSetSessionResult> OpenWorkingSetSessionAsync(
            OpenWorkingSetSessionRequest request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new OpenWorkingSetSessionResult { SessionToken = new string('a', 64) });

        public Task<CaptureWorkingSetResult> CaptureWorkingSetAsync(CaptureWorkingSetRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new CaptureWorkingSetResult
            {
                Result = JsonSerializer.SerializeToElement(1),
                SourceSha256 = "abc",
                CacheKey = "key",
                PolicyVersion = 8,
                RevitApi = new RunCSharpQueryApiIdentity { Name = "RevitAPI", Version = "26.5.0.0" },
                CompileOutcome = "success",
                DurationMs = 1,
                ResultCharacters = 1,
            });
        }

        public Task<bool> ReleaseWorkingSetsAsync(ReleaseWorkingSetsRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class SelectedVersionHandshake(int selected) : IRevitBridgeService
    {
        public Task<BridgeHandshakeResult> HandshakeAsync(BridgeHandshakeRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new BridgeHandshakeResult
            {
                InstanceId = "selected-version",
                ProcessId = 1,
                ProcessStartTimeUtc = DateTimeOffset.UnixEpoch,
                WindowsSessionId = 1,
                RevitVersion = "2026",
                RevitBuild = "26.5.0.0",
                AddinVersion = "0.1.0",
                SupportedProtocolVersions = [selected],
                SelectedProtocolVersion = selected,
            });
        }
    }

    /// <summary>Every other service the full-host advertisement requires. None is called here.</summary>
    private sealed class Unused :
        IRevitApplyParameterUpdatesService,
        IRevitGetWarningsService,
        IRevitGetSelectionService,
        IRevitPreviewMepDevicePlacementsService,
        IRevitRequestMepDevicePlacementReviewService,
        IRevitApplyMepDevicePlacementsService,
        IRevitGetRoomLayoutsService,
        IRevitGetMepDeviceTypesService,
        IRevitPreviewRoomPatternPlacementsService,
        IRevitReadSpatialRoomsService,
        IRevitQueryFamilyTypesService,
        IRevitQueryParameterBindingsService,
        IRevitReadOperationsService,
        IRevitRunCSharpQueryService,
        IRevitGeneratedCSharpWriteService
    {
        bool IRevitPreviewRoomPatternPlacementsService.SupportsLinkedRooms => true;

        public Task<ApplyParameterUpdatesResult> ApplyParameterUpdatesAsync(ApplyParameterUpdatesRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<GetWarningsResult> GetWarningsAsync(GetWarningsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<GetSelectionResult> GetSelectionAsync(GetSelectionRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<PreviewMepDevicePlacementsResult> PreviewMepDevicePlacementsAsync(PreviewMepDevicePlacementsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<RequestMepDevicePlacementReviewResult> RequestMepDevicePlacementReviewAsync(RequestMepDevicePlacementReviewRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ApplyMepDevicePlacementsResult> ApplyMepDevicePlacementsAsync(ApplyMepDevicePlacementsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<GetRoomLayoutsResult> GetRoomLayoutsAsync(GetRoomLayoutsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<GetMepDeviceTypesResult> GetMepDeviceTypesAsync(GetMepDeviceTypesRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<PreviewRoomPatternPlacementsResult> PreviewRoomPatternPlacementsAsync(PreviewRoomPatternPlacementsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ReadSpatialRoomsResult> ReadSpatialRoomsAsync(ReadSpatialRoomsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<QueryFamilyTypesResult> QueryFamilyTypesAsync(QueryFamilyTypesRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<QueryParameterBindingsResult> QueryParameterBindingsAsync(QueryParameterBindingsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<LookupReadOperationsResult> LookupReadOperationsAsync(LookupReadOperationsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ReadOperationResult> ReadOperationAsync(ReadOperationRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public List<int> ReadPolicies { get; } = [];

        public Task<RunCSharpQueryResult> RunCSharpQueryAsync(RunCSharpQueryRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<RunCSharpQueryResult> IRevitRunCSharpQueryService.RunCSharpQueryAsync(RunCSharpQueryRequest request, int readPolicyVersion, CancellationToken cancellationToken)
        {
            ReadPolicies.Add(readPolicyVersion);
            using var document = System.Text.Json.JsonDocument.Parse("1");
            return Task.FromResult(new RunCSharpQueryResult
            {
                Result = document.RootElement.Clone(),
                SourceSha256 = "hash",
                CacheKey = "cache",
                PolicyVersion = readPolicyVersion,
                RevitApi = new RunCSharpQueryApiIdentity { Name = "RevitAPI", Version = "26.5.10.0" },
                CompileOutcome = "success",
                DurationMs = 1,
                ResultCharacters = 1,
            });
        }

        public Task<PreviewGeneratedCSharpWriteResult> PreviewAsync(PreviewGeneratedCSharpWriteRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ApplyGeneratedCSharpWriteResult> ApplyAsync(ApplyGeneratedCSharpWriteRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
