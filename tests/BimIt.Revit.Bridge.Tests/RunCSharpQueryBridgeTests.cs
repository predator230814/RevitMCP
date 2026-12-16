using System.Diagnostics;
using Xunit;
using System.Text.Json;
using BimIt.Revit.Bridge.Implementation;
using BimIt.Revit.Contracts;
using StreamJsonRpc;

namespace BimIt.Revit.Bridge.Tests;

public sealed class RunCSharpQueryBridgeTests
{
    [Fact]
    public void Generic_bridge_error_omits_details()
    {
        var json = JsonSerializer.Serialize(new BridgeError { Code = "BRIDGE_HANDSHAKE_FAILED", Message = "no" }, ContractJson.Options);
        Assert.DoesNotContain("details", json, StringComparison.OrdinalIgnoreCase);
        var local = StreamJsonRpcExceptionMapper.ToLocalRpc(new BridgeException("BRIDGE_HANDSHAKE_FAILED", "no"));
        var error = Assert.IsType<BridgeError>(local.ErrorData);
        Assert.Null(error.Details);
        Assert.Equal("BRIDGE_HANDSHAKE_FAILED", error.Code);
    }

    [Fact]
    public void Complete_v25_host_without_csharp_advertises_25_and_with_it_advertises_26()
    {
        var metadata = TestSupport.CreateMetadata();
        var without = NamedPipeBridgeHost.WithAdvertisedProtocol(
            metadata,
            new FakeCapabilityService(),
            new FakeQueryElementsService(),
            new FakeGetElementsService(),
            new FakeDescribeParametersService(),
            new FakeGetParameterValuesService(),
            new FakeGetMepTopologyService(),
            new FakePreviewParameterUpdatesService(),
            new FakeRequestParameterUpdateReviewService(),
            new UnusedApply(),
            new UnusedWarnings(),
            new UnusedSelection(),
            new UnusedMepPreview(),
            new UnusedMepReview(),
            new UnusedMepApply(),
            new UnusedRooms(),
            new UnusedDeviceTypes(),
            new LinkedPatterns(),
            new UnusedSpatial(),
            new UnusedFamilyTypes(),
            new UnusedBindings(),
            new UnusedRead());
        Assert.Equal(BridgeProtocol.QueryElementPredicatesVersions, without.SupportedProtocolVersions);
        Assert.Equal(25, without.SupportedProtocolVersions[0]);

        var with = NamedPipeBridgeHost.WithAdvertisedProtocol(
            metadata,
            new FakeCapabilityService(),
            new FakeQueryElementsService(),
            new FakeGetElementsService(),
            new FakeDescribeParametersService(),
            new FakeGetParameterValuesService(),
            new FakeGetMepTopologyService(),
            new FakePreviewParameterUpdatesService(),
            new FakeRequestParameterUpdateReviewService(),
            new UnusedApply(),
            new UnusedWarnings(),
            new UnusedSelection(),
            new UnusedMepPreview(),
            new UnusedMepReview(),
            new UnusedMepApply(),
            new UnusedRooms(),
            new UnusedDeviceTypes(),
            new LinkedPatterns(),
            new UnusedSpatial(),
            new UnusedFamilyTypes(),
            new UnusedBindings(),
            new UnusedRead(),
            new ScriptedQuery());
        Assert.Equal(BridgeProtocol.CSharpPolicyV3Versions, with.SupportedProtocolVersions);
        Assert.Equal(29, with.SupportedProtocolVersions[0]);
        Assert.DoesNotContain(26, with.SupportedProtocolVersions);
        Assert.DoesNotContain(27, with.SupportedProtocolVersions);
        Assert.DoesNotContain(28, with.SupportedProtocolVersions);
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(25));
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(26));
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(27));
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(28));
        Assert.True(BridgeProtocol.SupportsRunCSharpQuery(29));
        Assert.True(BridgeProtocol.SupportsRunCSharpQuery(30));
        Assert.True(BridgeProtocol.SupportsRunCSharpQuery(31));
        Assert.True(BridgeProtocol.SupportsRunCSharpQuery(32)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(33)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(34)); Assert.False(BridgeProtocol.SupportsRunCSharpQuery(35));
        // A query-only host never advertises the execution-context write contract.
        Assert.DoesNotContain(30, with.SupportedProtocolVersions);
        Assert.DoesNotContain(31, with.SupportedProtocolVersions);
        Assert.DoesNotContain(32, with.SupportedProtocolVersions);
        Assert.True(BridgeProtocol.SupportsGetContext(26));
        Assert.True(BridgeProtocol.SupportsQueryElementPredicates(26));
    }

    [Fact]
    public async Task Handshake_29_returns_success_and_preserves_disabled_and_diagnostic_details()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var query = new ScriptedQuery();
        await using var context = await StartAsync(query);
        Assert.Equal(29, context.Host.Metadata.SupportedProtocolVersions[0]);
        await using var client = await ConnectAsync(context, BridgeProtocol.SupportedVersions);
        var success = await client.RunCSharpQueryAsync(Request(), TimeSpan.FromSeconds(3), CancellationToken.None);
        Assert.Equal(7, success.Result.GetInt32());
        Assert.Equal("hash", success.SourceSha256);

        query.Error = new BridgeException("CSHARP_QUERY_DISABLED", "The C# query could not be completed.");
        var disabled = await Assert.ThrowsAsync<BridgeException>(() =>
            client.RunCSharpQueryAsync(Request(), TimeSpan.FromSeconds(3), CancellationToken.None));
        Assert.Equal("CSHARP_QUERY_DISABLED", disabled.ErrorCode);
        Assert.Null(disabled.Details);

        var details = JsonSerializer.SerializeToElement(new RunCSharpQueryErrorDetails
        {
            SourceSha256 = "hash",
            PolicyVersion = 3,
            RevitApi = new RunCSharpQueryApiIdentity { Name = "RevitAPI", Version = "26.5.0.0" },
            CompileOutcome = "policy_rejected",
            Diagnostics = [new RunCSharpQueryDiagnostic { Code = "BIMQ001", Line = 1, Column = 2, Message = "forbidden" }]
        }, ContractJson.Options);
        query.Error = new BridgeException("CSHARP_QUERY_POLICY_REJECTED", "The C# query could not be completed.", details);
        var rejected = await Assert.ThrowsAsync<BridgeException>(() =>
            client.RunCSharpQueryAsync(Request(), TimeSpan.FromSeconds(3), CancellationToken.None));
        Assert.Equal("CSHARP_QUERY_POLICY_REJECTED", rejected.ErrorCode);
        Assert.Equal("forbidden", rejected.Details!.Value.GetProperty("diagnostics")[0].GetProperty("message").GetString());
        Assert.False(rejected.Details.Value.TryGetProperty("cache_key", out _));
        Assert.False(rejected.Details.Value.TryGetProperty("source", out _));
        Assert.DoesNotContain("exception", rejected.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Selected_25_rejects_the_csharp_query_locally()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var query = new ScriptedQuery();
        await using var context = await StartAsync(query, includeQuery: false);
        await using var client = await ConnectAsync(context, BridgeProtocol.QueryElementPredicatesVersions);
        var error = await Assert.ThrowsAsync<BridgeException>(() =>
            client.RunCSharpQueryAsync(Request(), TimeSpan.FromSeconds(3), CancellationToken.None));
        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, error.ErrorCode);
        Assert.Equal(0, query.Calls);
    }

    [Fact]
    public async Task Timeout_and_caller_cancellation_follow_capability_client_behavior()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var query = new ScriptedQuery
        {
            Hold = new TaskCompletionSource<RunCSharpQueryResult>(TaskCreationOptions.RunContinuationsAsynchronously)
        };
        await using var context = await StartAsync(query);
        await using var client = await ConnectAsync(context, BridgeProtocol.SupportedVersions);
        var timeout = await Assert.ThrowsAsync<BridgeException>(() =>
            client.RunCSharpQueryAsync(Request(), TimeSpan.FromMilliseconds(200), CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(CapabilityErrorCodes.ExecutionTimeout, timeout.ErrorCode);
        query.Hold.TrySetCanceled();

        var second = new ScriptedQuery
        {
            Hold = new TaskCompletionSource<RunCSharpQueryResult>(TaskCreationOptions.RunContinuationsAsynchronously)
        };
        await using var cancelledHost = await StartAsync(second);
        await using var cancelledClient = await ConnectAsync(cancelledHost, BridgeProtocol.SupportedVersions);
        using var cts = new CancellationTokenSource();
        var pending = cancelledClient.RunCSharpQueryAsync(Request(), TimeSpan.FromSeconds(10), cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(TimeSpan.FromSeconds(5)));
        second.Hold.TrySetCanceled();
    }

    [Fact]
    public void Policy_v2_negotiation_skips_protocol_26()
    {
        Assert.Equal(25, ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.SupportedVersions,
            BridgeProtocol.RunCSharpQueryVersions));
        Assert.Equal(25, ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.RunCSharpQueryVersions,
            BridgeProtocol.SupportedVersions));
        Assert.Equal(34, ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.SupportedVersions,
            BridgeProtocol.SupportedVersions));
        // A historical protocol-27 or protocol-28 peer shares only 25 with a current peer, so no generated C# runs
        // under policy 2 or write policy 1 against a Server or Addin that expects the Download* denials.
        Assert.Equal(25, ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.SupportedVersions,
            BridgeProtocol.RunCSharpQueryPolicyV2Versions));
        Assert.Equal(25, ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.GeneratedCSharpWriteVersions,
            BridgeProtocol.SupportedVersions));
        Assert.Equal(26, ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.RunCSharpQueryVersions,
            BridgeProtocol.RunCSharpQueryVersions));
        Assert.Equal(34, ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.SupportedVersions,
            [34]));
        Assert.Null(ProtocolVersionSelector.SelectHighestCommon(
            BridgeProtocol.SupportedVersions,
            [35]));
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(25));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(30));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(31));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(32));
        Assert.True(BridgeProtocol.SupportsGeneratedCSharpWrite(33));
        Assert.True(BridgeProtocol.SupportsGeneratedCSharpWrite(34));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(35));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(29));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(28));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(27));
        Assert.Contains(33, BridgeProtocol.SupportedVersions);
        Assert.Contains(34, BridgeProtocol.SupportedVersions);
        Assert.DoesNotContain(35, BridgeProtocol.SupportedVersions);
    }

    [Fact]
    public void Mixed_deployments_never_run_generated_csharp_under_a_different_policy()
    {
        IReadOnlyList<int> historical28 = BridgeProtocol.GeneratedCSharpWriteVersions; // 28, 27, 25 ... (policy 2 / write policy 1)
        IReadOnlyList<int> historical27 = BridgeProtocol.RunCSharpQueryPolicyV2Versions; // 27, 25 ... (policy 2)
        IReadOnlyList<int> historical26 = BridgeProtocol.RunCSharpQueryVersions; // 26, 25 ... (policy 1)
        IReadOnlyList<int> current = BridgeProtocol.SupportedVersions; // 34, 33, 32, 31, 30, 29, 25 ...

        foreach (var old in new[] { historical28, historical27, historical26 })
        {
            foreach (var selected in new[]
                     {
                         ProtocolVersionSelector.SelectHighestCommon(current, old),
                         ProtocolVersionSelector.SelectHighestCommon(old, current),
                     })
            {
                // Only the non-C# capabilities survive. Neither CAP-0020 nor CAP-0021 is offered.
                Assert.Equal(25, selected);
                Assert.False(BridgeProtocol.SupportsRunCSharpQuery(selected!.Value));
                Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(selected.Value));
                Assert.True(BridgeProtocol.SupportsQueryElementPredicates(selected.Value));
            }
        }

        // A protocol-29 peer (read policy 3, write policy 4, no execution context) keeps CAP-0020 on 29, which carries
        // the same read policy 3, and never gets generated write: 29 promised the write policy 4 entry contract.
        IReadOnlyList<int> policy29 = BridgeProtocol.CSharpPolicyV3Versions; // 29, 25 ...
        foreach (var selected in new[]
                 {
                     ProtocolVersionSelector.SelectHighestCommon(current, policy29),
                     ProtocolVersionSelector.SelectHighestCommon(policy29, current),
                 })
        {
            Assert.Equal(29, selected);
            Assert.True(BridgeProtocol.SupportsRunCSharpQuery(selected!.Value));
            Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(selected.Value));
        }

        // A protocol-30 peer keeps CAP-0020 on 30. Generated write promised policy 5 there, so a C2 peer refuses it.
        IReadOnlyList<int> policy30 = BridgeProtocol.GeneratedCSharpWriteContextVersions; // 30, 29, 25 ...
        foreach (var selected in new[]
                 {
                     ProtocolVersionSelector.SelectHighestCommon(current, policy30),
                     ProtocolVersionSelector.SelectHighestCommon(policy30, current),
                 })
        {
            Assert.Equal(30, selected);
            Assert.True(BridgeProtocol.SupportsRunCSharpQuery(selected!.Value));
            Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(selected.Value));
            Assert.False(BridgeProtocol.SupportsUiInteract(selected.Value));
        }

        // A protocol-32 peer keeps linked read and select. Generated write is 33 and 34.
        IReadOnlyList<int> policy32 = BridgeProtocol.LinkedSelectionVersions;
        foreach (var selected in new[]
                 {
                     ProtocolVersionSelector.SelectHighestCommon(current, policy32),
                     ProtocolVersionSelector.SelectHighestCommon(policy32, current),
                 })
        {
            Assert.Equal(32, selected);
            Assert.True(BridgeProtocol.SupportsRunCSharpQuery(selected!.Value));
            Assert.True(BridgeProtocol.SupportsLinkedSelection(selected.Value));
            Assert.True(BridgeProtocol.SupportsUiInteract(selected.Value));
            Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(selected.Value));
        }

        Assert.Equal(28, ProtocolVersionSelector.SelectHighestCommon(historical28, historical28));
        Assert.Equal(34, ProtocolVersionSelector.SelectHighestCommon(current, current));
        Assert.False(BridgeProtocol.SupportsGeneratedCSharpWrite(32));
        Assert.True(BridgeProtocol.SupportsGeneratedCSharpWrite(33));
        Assert.True(BridgeProtocol.SupportsGeneratedCSharpWrite(34));
        Assert.True(BridgeProtocol.SupportsUiInteract(32));
        Assert.True(BridgeProtocol.SupportsLinkedSelection(32));
    }

    [Fact]
    public async Task Negotiated_25_refuses_the_query_before_the_service()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var query = new ScriptedQuery();
        await using var context = await StartAsync(query);
        await using var client = await NamedPipeBridgeClient.ConnectAsync(context.Host.PipeName, TimeSpan.FromSeconds(3), CancellationToken.None);
        var handshake = await client.HandshakeAsync(new BridgeHandshakeRequest
        {
            ExpectedInstanceId = context.Metadata.InstanceId,
            SupportedProtocolVersions = BridgeProtocol.RunCSharpQueryVersions,
            ClientName = "RevitMCP.Tests"
        }, CancellationToken.None);
        Assert.Equal(25, handshake.SelectedProtocolVersion);
        var rejected = await Assert.ThrowsAsync<BridgeException>(() =>
            client.RunCSharpQueryAsync(Request(), TimeSpan.FromSeconds(3), CancellationToken.None));
        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, rejected.ErrorCode);
        Assert.Equal(0, query.Calls);
    }

    private static RunCSharpQueryRequest Request() => new() { DocumentId = "doc", Source = "return 7;" };

    private static async Task<NamedPipeBridgeClient> ConnectAsync(HostContext context, IReadOnlyList<int> versions)
    {
        var client = await NamedPipeBridgeClient.ConnectAsync(context.Host.PipeName, TimeSpan.FromSeconds(3), CancellationToken.None);
        var handshake = await client.HandshakeAsync(new BridgeHandshakeRequest
        {
            ExpectedInstanceId = context.Metadata.InstanceId,
            SupportedProtocolVersions = versions,
            ClientName = "RevitMCP.Tests"
        }, CancellationToken.None);
        Assert.Equal(
            ProtocolVersionSelector.SelectHighestCommon(versions, context.Host.Metadata.SupportedProtocolVersions),
            handshake.SelectedProtocolVersion);
        return client;
    }

    private static async Task<HostContext> StartAsync(IRevitRunCSharpQueryService query, bool includeQuery = true)
    {
        var process = Process.GetCurrentProcess();
        var metadata = TestSupport.CreateMetadata(
            processId: process.Id,
            startTime: new DateTimeOffset(process.StartTime).ToUniversalTime(),
            sessionId: process.SessionId);
        var store = new FileRegistrationStore(Path.Combine(Path.GetTempPath(), "RevitMCP.Tests", Guid.NewGuid().ToString("N")));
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
            new UnusedApply(),
            new UnusedWarnings(),
            new UnusedSelection(),
            new UnusedMepPreview(),
            new UnusedMepReview(),
            new UnusedMepApply(),
            new UnusedRooms(),
            new UnusedDeviceTypes(),
            new LinkedPatterns(),
            new UnusedSpatial(),
            new UnusedFamilyTypes(),
            new UnusedBindings(),
            new UnusedRead(),
            includeQuery ? query : null,
            cancellationToken: CancellationToken.None);
        return new HostContext(host, host.Metadata);
    }

    private sealed class HostContext(NamedPipeBridgeHost host, BridgeInstanceMetadata metadata) : IAsyncDisposable
    {
        public NamedPipeBridgeHost Host { get; } = host;
        public BridgeInstanceMetadata Metadata { get; } = metadata;
        public ValueTask DisposeAsync() => Host.DisposeAsync();
    }

    private sealed class ScriptedQuery : IRevitRunCSharpQueryService
    {
        public int Calls { get; private set; }
        public BridgeException? Error { get; set; }
        public TaskCompletionSource<RunCSharpQueryResult>? Hold { get; set; }

        public Task<RunCSharpQueryResult> RunCSharpQueryAsync(RunCSharpQueryRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Hold is not null)
            {
                return Hold.Task.WaitAsync(cancellationToken);
            }

            if (Error is not null)
            {
                throw Error;
            }

            using var document = JsonDocument.Parse("7");
            return Task.FromResult(new RunCSharpQueryResult
            {
                Result = document.RootElement.Clone(),
                SourceSha256 = "hash",
                CacheKey = "cache",
                PolicyVersion = 2,
                RevitApi = new RunCSharpQueryApiIdentity { Name = "RevitAPI", Version = "26.5.0.0" },
                CompileOutcome = "success",
                DurationMs = 1,
                ResultCharacters = 1
            });
        }
    }

    private sealed class UnusedApply : IRevitApplyParameterUpdatesService
    {
        public Task<ApplyParameterUpdatesResult> ApplyParameterUpdatesAsync(ApplyParameterUpdatesRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedWarnings : IRevitGetWarningsService
    {
        public Task<GetWarningsResult> GetWarningsAsync(GetWarningsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedSelection : IRevitGetSelectionService
    {
        public Task<GetSelectionResult> GetSelectionAsync(GetSelectionRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedMepPreview : IRevitPreviewMepDevicePlacementsService
    {
        public Task<PreviewMepDevicePlacementsResult> PreviewMepDevicePlacementsAsync(PreviewMepDevicePlacementsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedMepReview : IRevitRequestMepDevicePlacementReviewService
    {
        public Task<RequestMepDevicePlacementReviewResult> RequestMepDevicePlacementReviewAsync(RequestMepDevicePlacementReviewRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedMepApply : IRevitApplyMepDevicePlacementsService
    {
        public Task<ApplyMepDevicePlacementsResult> ApplyMepDevicePlacementsAsync(ApplyMepDevicePlacementsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedRooms : IRevitGetRoomLayoutsService
    {
        public Task<GetRoomLayoutsResult> GetRoomLayoutsAsync(GetRoomLayoutsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedDeviceTypes : IRevitGetMepDeviceTypesService
    {
        public Task<GetMepDeviceTypesResult> GetMepDeviceTypesAsync(GetMepDeviceTypesRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class LinkedPatterns : IRevitPreviewRoomPatternPlacementsService
    {
        public bool SupportsLinkedRooms => true;
        public Task<PreviewRoomPatternPlacementsResult> PreviewRoomPatternPlacementsAsync(PreviewRoomPatternPlacementsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedSpatial : IRevitReadSpatialRoomsService
    {
        public Task<ReadSpatialRoomsResult> ReadSpatialRoomsAsync(ReadSpatialRoomsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedFamilyTypes : IRevitQueryFamilyTypesService
    {
        public Task<QueryFamilyTypesResult> QueryFamilyTypesAsync(QueryFamilyTypesRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedBindings : IRevitQueryParameterBindingsService
    {
        public Task<QueryParameterBindingsResult> QueryParameterBindingsAsync(QueryParameterBindingsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedRead : IRevitReadOperationsService
    {
        public Task<LookupReadOperationsResult> LookupReadOperationsAsync(LookupReadOperationsRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ReadOperationResult> ReadOperationAsync(ReadOperationRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
