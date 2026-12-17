using System.Text.Json;
using System.Threading.Channels;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using BimIt.Revit.Server;
using Xunit;

namespace BimIt.Revit.Server.Tests;

internal static class TestSupport
{
    public static RevitInstanceRegistration CreateRegistration(
        string instanceId,
        string pipeName,
        string revitVersion = "2026",
        string revitBuild = "26.5.0.55")
    {
        return new RevitInstanceRegistration
        {
            InstanceId = instanceId,
            ProcessId = 4242,
            ProcessStartTimeUtc = new DateTimeOffset(2026, 9, 8, 20, 42, 15, TimeSpan.Zero),
            WindowsSessionId = 7,
            RevitVersion = revitVersion,
            RevitBuild = revitBuild,
            AddinVersion = "0.1.0",
            BridgeProtocolVersion = BridgeProtocol.GetContextVersion,
            PipeName = pipeName,
            RegistrationCreatedUtc = DateTimeOffset.UtcNow
        };
    }

    public static BridgeHandshakeResult CreateHandshake(
        RevitInstanceRegistration registration,
        int selectedProtocolVersion = BridgeProtocol.GetContextVersion)
    {
        return new BridgeHandshakeResult
        {
            InstanceId = registration.InstanceId,
            ProcessId = registration.ProcessId,
            ProcessStartTimeUtc = registration.ProcessStartTimeUtc,
            WindowsSessionId = registration.WindowsSessionId,
            RevitVersion = registration.RevitVersion,
            RevitBuild = registration.RevitBuild,
            AddinVersion = registration.AddinVersion,
            SupportedProtocolVersions = selectedProtocolVersion switch
            {
                BridgeProtocol.LinkedSelectionVersion => BridgeProtocol.LinkedSelectionVersions,
                BridgeProtocol.UiInteractVersion => BridgeProtocol.UiInteractVersions,
                BridgeProtocol.GeneratedCSharpWriteContextVersion => BridgeProtocol.GeneratedCSharpWriteContextVersions,
                BridgeProtocol.CSharpPolicyV3Version => BridgeProtocol.CSharpPolicyV3Versions,
                BridgeProtocol.GeneratedCSharpWriteVersion => BridgeProtocol.GeneratedCSharpWriteVersions,
                BridgeProtocol.RunCSharpQueryPolicyV2Version => BridgeProtocol.RunCSharpQueryPolicyV2Versions,
                BridgeProtocol.RunCSharpQueryVersion => BridgeProtocol.RunCSharpQueryVersions,
                BridgeProtocol.QueryElementPredicatesVersion => BridgeProtocol.QueryElementPredicatesVersions,
                BridgeProtocol.GetSelectionVersion => BridgeProtocol.GetSelectionVersions,
                BridgeProtocol.PreviewRoomPatternPlacementsVersion => BridgeProtocol.PreviewRoomPatternPlacementsVersions,
                BridgeProtocol.ReadOperationsVersion => BridgeProtocol.ReadOperationsVersions,
                BridgeProtocol.QueryParameterBindingsVersion => BridgeProtocol.QueryParameterBindingsVersions,
                BridgeProtocol.QueryFamilyTypesVersion => BridgeProtocol.QueryFamilyTypesVersions,
                BridgeProtocol.LinkedRoomPatternPreviewVersion => BridgeProtocol.LinkedRoomPatternPreviewVersions,
                BridgeProtocol.ReadSpatialRoomsVersion => BridgeProtocol.ReadSpatialRoomsVersions,
                BridgeProtocol.GetMepDeviceTypesVersion => BridgeProtocol.GetMepDeviceTypesVersions,
                BridgeProtocol.GetRoomLayoutsVersion => BridgeProtocol.GetRoomLayoutsVersions,
                BridgeProtocol.ApplyMepDevicePlacementsVersion => BridgeProtocol.ApplyMepDevicePlacementsVersions,
                BridgeProtocol.RequestMepDevicePlacementReviewVersion => BridgeProtocol.RequestMepDevicePlacementReviewVersions,
                BridgeProtocol.PreviewMepDevicePlacementsVersion => BridgeProtocol.PreviewMepDevicePlacementsVersions,
                BridgeProtocol.RequestParameterUpdateReviewVersion => BridgeProtocol.RequestParameterUpdateReviewVersions,
                BridgeProtocol.PreviewParameterUpdatesVersion => BridgeProtocol.PreviewParameterUpdatesVersions,
                BridgeProtocol.GetMepTopologyVersion => BridgeProtocol.GetMepTopologyVersions,
                BridgeProtocol.GetParameterValuesVersion => BridgeProtocol.GetParameterValuesVersions,
                BridgeProtocol.DescribeParametersVersion => BridgeProtocol.DescribeParametersVersions,
                BridgeProtocol.GetElementsVersion => BridgeProtocol.GetElementsVersions,
                BridgeProtocol.QueryElementsVersion => BridgeProtocol.QueryElementsVersions,
                BridgeProtocol.GetContextVersion => BridgeProtocol.GetContextVersions,
                _ => BridgeProtocol.HandshakeOnlyVersions
            },
            SelectedProtocolVersion = selectedProtocolVersion
        };
    }

    public static DiscoveredInstance Ready(
        string instanceId,
        string pipeName,
        int protocolVersion = BridgeProtocol.GetContextVersion,
        string revitVersion = "2026",
        string revitBuild = "26.5.0.55")
    {
        var registration = CreateRegistration(instanceId, pipeName, revitVersion, revitBuild);
        return new DiscoveredInstance
        {
            State = DiscoveryState.Ready,
            Registration = registration,
            Handshake = CreateHandshake(registration, protocolVersion)
        };
    }

    public static DiscoveredInstance WithState(
        DiscoveryState state,
        string instanceId,
        string pipeName,
        int? protocolVersion = null)
    {
        var registration = CreateRegistration(instanceId, pipeName);
        return new DiscoveredInstance
        {
            State = state,
            Registration = registration,
            Handshake = protocolVersion is int version ? CreateHandshake(registration, version) : null
        };
    }

    public static GetContextResult ZeroDocument(string instanceId)
    {
        return new GetContextResult
        {
            Instance = new GetContextInstance
            {
                InstanceId = instanceId,
                RevitVersion = "2026",
                RevitBuild = "26.5.0.55"
            },
            Document = null,
            ActiveView = null,
            Selection = new GetContextSelection { Count = 0 }
        };
    }

    public static QueryElementsRequest CreateQueryRequest(
        QueryScope scope = QueryScope.Document,
        string? documentId = null,
        int limit = 50,
        QueryElementFilters? filters = null)
    {
        return new QueryElementsRequest
        {
            DocumentId = documentId,
            Scope = scope,
            Filters = filters ?? new QueryElementFilters { CategoryNames = ["Mechanical Equipment"] },
            Limit = limit
        };
    }

    public static QueryElementsResult CreateQueryResult(
        string instanceId,
        string documentId,
        int matchedCount,
        bool truncated,
        params string[] elementRefs)
    {
        return new QueryElementsResult
        {
            Context = new QueryElementsContext
            {
                InstanceId = instanceId,
                DocumentId = documentId
            },
            MatchedCount = matchedCount,
            Truncated = truncated,
            ElementRefs = elementRefs
        };
    }

    public static JsonElement JsonValue(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static GetElementsRequest CreateGetElementsRequest(
        string documentId = "doc-1",
        IReadOnlyList<string>? elementRefs = null,
        GetElementsProjection? projection = null)
    {
        return new GetElementsRequest
        {
            DocumentId = documentId,
            ElementRefs = elementRefs ?? ["ref-1"],
            Projection = projection ?? new GetElementsProjection
            {
                Fields = [GetElementField.Name]
            }
        };
    }

    public static GetElementsResult CreateGetElementsResult(
        string instanceId,
        string documentId,
        params GetElementResult[] elements)
    {
        return new GetElementsResult
        {
            Context = new GetElementsContext
            {
                InstanceId = instanceId,
                DocumentId = documentId
            },
            Elements = elements
        };
    }

    public static GetElementResult CreateOkElement(
        string elementRef,
        ProjectedString? name = null,
        IReadOnlyList<GetElementParameter>? parameters = null,
        bool? parametersTruncated = null)
    {
        return new GetElementResult
        {
            ElementRef = elementRef,
            Status = GetElementResultStatus.Ok,
            Name = name ?? ProjectedString.Omitted,
            Parameters = parameters,
            ParametersTruncated = parametersTruncated
        };
    }

    public static GetElementResult CreateNotFoundElement(string elementRef)
    {
        return new GetElementResult
        {
            ElementRef = elementRef,
            Status = GetElementResultStatus.NotFound
        };
    }

    public static DescribeParametersRequest CreateDescribeParametersRequest(
        string documentId = "doc-1",
        IReadOnlyList<string>? elementRefs = null,
        DescribeParameterSource source = DescribeParameterSource.Both,
        string? nameContains = null,
        int limit = 50)
    {
        return new DescribeParametersRequest
        {
            DocumentId = documentId,
            ElementRefs = elementRefs ?? ["ref-1"],
            Source = source,
            NameContains = nameContains,
            Limit = limit
        };
    }

    public static DescribeParametersResult CreateDescribeParametersResult(
        string instanceId,
        string documentId,
        IReadOnlyList<DescribeParameterElementResult> elements,
        int matchedCount,
        bool truncated,
        params DescribeParameterDescriptor[] parameters)
    {
        return new DescribeParametersResult
        {
            Context = new DescribeParametersContext
            {
                InstanceId = instanceId,
                DocumentId = documentId
            },
            Elements = elements,
            MatchedCount = matchedCount,
            Truncated = truncated,
            Parameters = parameters
        };
    }

    public static DescribeParameterElementResult CreateDescribeOkElement(string elementRef)
    {
        return new DescribeParameterElementResult
        {
            ElementRef = elementRef,
            Status = GetElementResultStatus.Ok
        };
    }

    public static DescribeParameterElementResult CreateDescribeNotFoundElement(string elementRef)
    {
        return new DescribeParameterElementResult
        {
            ElementRef = elementRef,
            Status = GetElementResultStatus.NotFound
        };
    }

    public static DescribeParameterDescriptor CreateBuiltInDescriptor(
        string parameterRef = "pref-1",
        string name = "Flow",
        GetElementParameterSource source = GetElementParameterSource.Instance,
        string parameterTypeId = "autodesk.revit.parameter:rbsPipeFlowParam",
        string forgeTypeId = "autodesk.spec.aec.piping:flow",
        DescribeParameterDataTypeKind dataTypeKind = DescribeParameterDataTypeKind.MeasurableSpec,
        int presentOnCount = 1,
        int readOnlyOnCount = 0)
    {
        return new DescribeParameterDescriptor
        {
            ParameterRef = parameterRef,
            Name = name,
            Source = source,
            Identity = new DescribeParameterIdentity
            {
                Kind = DescribeParameterIdentityKind.BuiltIn,
                ParameterTypeId = parameterTypeId
            },
            DataType = new DescribeParameterDataType
            {
                Kind = dataTypeKind,
                ForgeTypeId = forgeTypeId
            },
            PresentOnCount = presentOnCount,
            ReadOnlyOnCount = readOnlyOnCount
        };
    }

    public static GetParameterValuesRequest CreateGetParameterValuesRequest(
        string documentId = "doc-1",
        IReadOnlyList<GetParameterValueRead>? reads = null)
    {
        return new GetParameterValuesRequest
        {
            DocumentId = documentId,
            Reads = reads ??
            [
                new GetParameterValueRead
                {
                    ElementRef = "ref-1",
                    ParameterRef = "pref-1"
                }
            ]
        };
    }

    public static GetParameterValuesResult CreateGetParameterValuesResult(
        string instanceId,
        string documentId,
        params GetParameterValueItem[] items)
    {
        return new GetParameterValuesResult
        {
            Context = new DescribeParametersContext
            {
                InstanceId = instanceId,
                DocumentId = documentId
            },
            Items = items
        };
    }

    public static GetParameterValueItem CreateParameterValueFailure(
        string elementRef,
        string parameterRef,
        GetParameterValueStatus status)
    {
        return new GetParameterValueItem
        {
            ElementRef = elementRef,
            ParameterRef = parameterRef,
            Status = status
        };
    }

    public static GetParameterValueItem CreateParameterValueOk(
        string elementRef,
        string parameterRef,
        DescribeParameterDataType? dataType = null,
        bool hasValue = false,
        GetParameterValue? value = null)
    {
        return new GetParameterValueItem
        {
            ElementRef = elementRef,
            ParameterRef = parameterRef,
            Status = GetParameterValueStatus.Ok,
            DataType = dataType ?? new DescribeParameterDataType
            {
                Kind = DescribeParameterDataTypeKind.Unknown
            },
            HasValue = hasValue,
            Value = value
        };
    }

    public static GetMepTopologyRequest CreateGetMepTopologyRequest(
        string documentId = "doc-1",
        IReadOnlyList<string>? seedElementRefs = null,
        MepTopologyDomain? domain = null,
        int? maxDepth = null,
        int? maxElements = null,
        int? maxEdges = null)
    {
        return new GetMepTopologyRequest
        {
            DocumentId = documentId,
            SeedElementRefs = seedElementRefs ?? ["ref-1"],
            Domain = domain,
            MaxDepth = maxDepth,
            MaxElements = maxElements,
            MaxEdges = maxEdges
        };
    }

    public static GetMepTopologyResult CreateGetMepTopologyResult(
        string instanceId,
        string documentId,
        IReadOnlyList<GetMepTopologySeed>? seeds = null,
        IReadOnlyList<GetMepTopologyNode>? nodes = null,
        IReadOnlyList<GetMepTopologyEdge>? edges = null,
        bool truncated = false,
        IReadOnlyList<MepTopologyTruncationReason>? truncationReasons = null)
    {
        return new GetMepTopologyResult
        {
            Context = new GetMepTopologyContext
            {
                InstanceId = instanceId,
                DocumentId = documentId
            },
            Seeds = seeds ??
            [
                new GetMepTopologySeed
                {
                    ElementRef = "ref-1",
                    Status = MepTopologySeedStatus.Ok
                }
            ],
            Nodes = nodes ??
            [
                new GetMepTopologyNode
                {
                    ElementRef = "ref-1",
                    Depth = 0
                }
            ],
            Edges = edges ?? [],
            Truncated = truncated,
            TruncationReasons = truncationReasons ?? []
        };
    }

    public static PreviewParameterUpdatesRequest CreatePreviewParameterUpdatesRequest(
        string documentId = "doc-1",
        IReadOnlyList<PreviewParameterUpdate>? updates = null)
    {
        return new PreviewParameterUpdatesRequest
        {
            DocumentId = documentId,
            Updates = updates ??
            [
                new PreviewParameterUpdate
                {
                    ElementRef = "ref-1",
                    ParameterRef = "pref-1",
                    Value = new PreviewParameterStringValue { Value = "proposed" }
                }
            ]
        };
    }

    public static PreviewParameterUpdateItem CreatePreviewFailureItem(
        string elementRef,
        string parameterRef,
        PreviewParameterUpdateStatus status)
    {
        return new PreviewParameterUpdateItem
        {
            ElementRef = elementRef,
            ParameterRef = parameterRef,
            Status = status
        };
    }

    public static PreviewParameterUpdateItem CreatePreviewEligibleItem(
        string elementRef,
        string parameterRef,
        PreviewParameterUpdateStatus status,
        PreviewParameterValue proposed,
        bool hasValue = false,
        PreviewParameterValue? before = null,
        DescribeParameterDataType? dataType = null)
    {
        return new PreviewParameterUpdateItem
        {
            ElementRef = elementRef,
            ParameterRef = parameterRef,
            Status = status,
            ElementName = "Element",
            ElementNameTruncated = false,
            CategoryName = "Category",
            CategoryNameTruncated = false,
            ParameterName = "Parameter",
            ParameterNameTruncated = false,
            DataType = dataType ?? new DescribeParameterDataType
            {
                Kind = DescribeParameterDataTypeKind.Unknown
            },
            Before = new PreviewParameterBefore
            {
                HasValue = hasValue,
                Value = before
            },
            Proposed = proposed
        };
    }

    public static PreviewParameterUpdatesResult CreatePreviewParameterUpdatesResult(
        string instanceId,
        string documentId,
        bool ready,
        IReadOnlyList<PreviewParameterUpdateItem> items,
        string? intentRef = null,
        string? intentFingerprint = null,
        DateTimeOffset? expiresAt = null)
    {
        return new PreviewParameterUpdatesResult
        {
            Context = new DescribeParametersContext
            {
                InstanceId = instanceId,
                DocumentId = documentId
            },
            Ready = ready,
            Items = items,
            IntentRef = intentRef,
            IntentFingerprint = intentFingerprint,
            ExpiresAt = expiresAt
        };
    }

    public static void AssertOptionalNullableInstanceId(JsonElement property)
    {
        Assert.Equal(
            new[] { "string", "null" },
            property.GetProperty("type").EnumerateArray().Select(value => value.GetString()).ToArray());
        Assert.False(property.TryGetProperty("format", out var format) && format.GetString() is "uuid" or "guid");
        Assert.False(property.TryGetProperty("minLength", out _));
    }

    public static void AssertRequiredOpaqueString(JsonElement property)
    {
        Assert.Equal("string", property.GetProperty("type").GetString());
        Assert.False(property.TryGetProperty("format", out var format) && format.GetString() is "uuid" or "guid");
        Assert.False(property.TryGetProperty("minLength", out _));
    }
}

internal static class McpToolInvoke
{
    public static async Task<CallToolResult> InvokeAsync(
        McpServerTool tool,
        IDictionary<string, JsonElement>? arguments)
    {
        ArgumentNullException.ThrowIfNull(tool);
        await using var transport = new UnusedTransport();
        await using var server = McpServer.Create(
            transport,
            new McpServerOptions
            {
                ServerInfo = new Implementation
                {
                    Name = "RevitMCP.Server.Tests",
                    Version = "0.1.0"
                }
            });

        var request = new RequestContext<CallToolRequestParams>(
            server,
            new JsonRpcRequest
            {
                Method = "tools/call",
                Id = new RequestId("strict-input")
            },
            new CallToolRequestParams
            {
                Name = tool.ProtocolTool.Name,
                Arguments = arguments
            });

        return await tool.InvokeAsync(request, CancellationToken.None);
    }
}

internal sealed class UnusedTransport : ITransport
{
    private readonly Channel<JsonRpcMessage> _messages = Channel.CreateUnbounded<JsonRpcMessage>();

    public ChannelReader<JsonRpcMessage> MessageReader => _messages.Reader;

    public string? SessionId => null;

    public Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken)
    {
        _ = message;
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        _messages.Writer.TryComplete();
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakeDiscovery : IRevitInstanceDiscovery
{
    public List<DiscoveredInstance> Instances { get; } = [];

    public int CallCount { get; private set; }

    public Task<IReadOnlyList<DiscoveredInstance>> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CallCount++;
        return Task.FromResult<IReadOnlyList<DiscoveredInstance>>(Instances.ToArray());
    }
}

internal sealed class RecordingBridgeClient : IRevitBridgeClient
{
    public bool Disposed { get; private set; }

    public BridgeHandshakeRequest? HandshakeRequest { get; private set; }

    public int GetContextCalls { get; private set; }

    public Func<BridgeHandshakeRequest, CancellationToken, Task<BridgeHandshakeResult>>? Handshake { get; set; }

    public Func<GetContextRequest, TimeSpan, CancellationToken, Task<GetContextResult>>? GetContext { get; set; }

    public int QueryElementsCalls { get; private set; }

    public QueryElementsRequest? LastQueryRequest { get; private set; }

    public Func<QueryElementsRequest, TimeSpan, CancellationToken, Task<QueryElementsResult>>? QueryElements { get; set; }

    public Task<BridgeHandshakeResult> HandshakeAsync(BridgeHandshakeRequest request, CancellationToken cancellationToken)
    {
        HandshakeRequest = request;
        return Handshake is null
            ? throw new InvalidOperationException("Handshake handler was not configured.")
            : Handshake(request, cancellationToken);
    }

    public Task<GetContextResult> GetContextAsync(
        GetContextRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetContextCalls++;
        return GetContext is null
            ? throw new InvalidOperationException("GetContext handler was not configured.")
            : GetContext(request, timeout, cancellationToken);
    }

    public Task<QueryElementsResult> QueryElementsAsync(
        QueryElementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        QueryElementsCalls++;
        LastQueryRequest = request;
        return QueryElements is null
            ? throw new NotSupportedException("This recording client does not implement revit.query_elements.")
            : QueryElements(request, timeout, cancellationToken);
    }

    public int GetElementsCalls { get; private set; }

    public GetElementsRequest? LastGetElementsRequest { get; private set; }

    public Func<GetElementsRequest, TimeSpan, CancellationToken, Task<GetElementsResult>>? GetElements { get; set; }

    public Task<GetElementsResult> GetElementsAsync(
        GetElementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetElementsCalls++;
        LastGetElementsRequest = request;
        return GetElements is null
            ? throw new NotSupportedException("This recording client does not implement revit.get_elements.")
            : GetElements(request, timeout, cancellationToken);
    }

    public int DescribeParametersCalls { get; private set; }

    public DescribeParametersRequest? LastDescribeParametersRequest { get; private set; }

    public Func<DescribeParametersRequest, TimeSpan, CancellationToken, Task<DescribeParametersResult>>? DescribeParameters { get; set; }

    public Task<DescribeParametersResult> DescribeParametersAsync(
        DescribeParametersRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        DescribeParametersCalls++;
        LastDescribeParametersRequest = request;
        return DescribeParameters is null
            ? throw new NotSupportedException("This recording client does not implement revit.describe_parameters.")
            : DescribeParameters(request, timeout, cancellationToken);
    }

    public int GetParameterValuesCalls { get; private set; }

    public GetParameterValuesRequest? LastGetParameterValuesRequest { get; private set; }

    public Func<GetParameterValuesRequest, TimeSpan, CancellationToken, Task<GetParameterValuesResult>>? GetParameterValues { get; set; }

    public Task<GetParameterValuesResult> GetParameterValuesAsync(
        GetParameterValuesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetParameterValuesCalls++;
        LastGetParameterValuesRequest = request;
        return GetParameterValues is null
            ? throw new NotSupportedException("This recording client does not implement revit.get_parameter_values.")
            : GetParameterValues(request, timeout, cancellationToken);
    }

    public int GetMepTopologyCalls { get; private set; }

    public GetMepTopologyRequest? LastGetMepTopologyRequest { get; private set; }

    public TimeSpan? LastGetMepTopologyTimeout { get; private set; }

    public Func<GetMepTopologyRequest, TimeSpan, CancellationToken, Task<GetMepTopologyResult>>? GetMepTopology { get; set; }

    public Task<GetMepTopologyResult> GetMepTopologyAsync(
        GetMepTopologyRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetMepTopologyCalls++;
        LastGetMepTopologyRequest = request;
        LastGetMepTopologyTimeout = timeout;
        return GetMepTopology is null
            ? throw new NotSupportedException("This recording client does not implement revit.get_mep_topology.")
            : GetMepTopology(request, timeout, cancellationToken);
    }

    public int PreviewParameterUpdatesCalls { get; private set; }

    public PreviewParameterUpdatesRequest? LastPreviewParameterUpdatesRequest { get; private set; }

    public TimeSpan? LastPreviewParameterUpdatesTimeout { get; private set; }

    public Func<PreviewParameterUpdatesRequest, TimeSpan, CancellationToken, Task<PreviewParameterUpdatesResult>>? PreviewParameterUpdates { get; set; }

    public Task<PreviewParameterUpdatesResult> PreviewParameterUpdatesAsync(
        PreviewParameterUpdatesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        PreviewParameterUpdatesCalls++;
        LastPreviewParameterUpdatesRequest = request;
        LastPreviewParameterUpdatesTimeout = timeout;
        return PreviewParameterUpdates is null
            ? throw new NotSupportedException("This recording client does not implement revit.preview_parameter_updates.")
            : PreviewParameterUpdates(request, timeout, cancellationToken);
    }

    public int RequestParameterUpdateReviewCalls { get; private set; }

    public RequestParameterUpdateReviewRequest? LastRequestParameterUpdateReviewRequest { get; private set; }

    public TimeSpan? LastRequestParameterUpdateReviewTimeout { get; private set; }

    public Func<RequestParameterUpdateReviewRequest, TimeSpan, CancellationToken, Task<RequestParameterUpdateReviewResult>>? RequestParameterUpdateReview { get; set; }

    public Task<RequestParameterUpdateReviewResult> RequestParameterUpdateReviewAsync(
        RequestParameterUpdateReviewRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        RequestParameterUpdateReviewCalls++;
        LastRequestParameterUpdateReviewRequest = request;
        LastRequestParameterUpdateReviewTimeout = timeout;
        return RequestParameterUpdateReview is null
            ? throw new NotSupportedException("This recording client does not implement revit.request_parameter_update_review.")
            : RequestParameterUpdateReview(request, timeout, cancellationToken);
    }

    public int ApplyParameterUpdatesCalls { get; private set; }

    public ApplyParameterUpdatesRequest? LastApplyParameterUpdatesRequest { get; private set; }

    public TimeSpan? LastApplyParameterUpdatesTimeout { get; private set; }

    public Func<ApplyParameterUpdatesRequest, TimeSpan, CancellationToken, Task<ApplyParameterUpdatesResult>>? ApplyParameterUpdates { get; set; }

    public int GetWarningsCalls { get; private set; }

    public GetWarningsRequest? LastGetWarningsRequest { get; private set; }

    public TimeSpan LastGetWarningsTimeout { get; private set; }

    public Func<GetWarningsRequest, TimeSpan, CancellationToken, Task<GetWarningsResult>>? GetWarnings { get; set; }

    public int GetSelectionCalls { get; private set; }

    public GetSelectionRequest? LastGetSelectionRequest { get; private set; }

    public TimeSpan LastGetSelectionTimeout { get; private set; }

    public Func<GetSelectionRequest, TimeSpan, CancellationToken, Task<GetSelectionResult>>? GetSelection { get; set; }

    public Task<GetSelectionResult> GetSelectionAsync(
        GetSelectionRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetSelectionCalls++;
        LastGetSelectionRequest = request;
        LastGetSelectionTimeout = timeout;
        return GetSelection is null
            ? throw new NotSupportedException("This recording client does not implement revit.get_selection.")
            : GetSelection(request, timeout, cancellationToken);
    }

    public int GetRoomLayoutsCalls { get; private set; }

    public GetRoomLayoutsRequest? LastGetRoomLayoutsRequest { get; private set; }

    public Func<GetRoomLayoutsRequest, TimeSpan, CancellationToken, Task<GetRoomLayoutsResult>>? GetRoomLayouts { get; set; }

    public Task<GetRoomLayoutsResult> GetRoomLayoutsAsync(
        GetRoomLayoutsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetRoomLayoutsCalls++;
        LastGetRoomLayoutsRequest = request;
        return GetRoomLayouts is null
            ? throw new NotSupportedException("This recording client does not implement revit.get_room_layouts.")
            : GetRoomLayouts(request, timeout, cancellationToken);
    }

    public int QueryFamilyTypesCalls { get; private set; }

    public QueryFamilyTypesRequest? LastQueryFamilyTypesRequest { get; private set; }

    public Func<QueryFamilyTypesRequest, TimeSpan, CancellationToken, Task<QueryFamilyTypesResult>>? QueryFamilyTypes { get; set; }

    public Task<QueryFamilyTypesResult> QueryFamilyTypesAsync(
        QueryFamilyTypesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        QueryFamilyTypesCalls++;
        LastQueryFamilyTypesRequest = request;
        return QueryFamilyTypes is null
            ? throw new NotSupportedException("This recording client does not implement revit.query_family_types.")
            : QueryFamilyTypes(request, timeout, cancellationToken);
    }

    public int QueryParameterBindingsCalls { get; private set; }

    public QueryParameterBindingsRequest? LastQueryParameterBindingsRequest { get; private set; }

    public TimeSpan? LastQueryParameterBindingsTimeout { get; private set; }

    public Func<QueryParameterBindingsRequest, TimeSpan, CancellationToken, Task<QueryParameterBindingsResult>>? QueryParameterBindings { get; set; }

    public Task<QueryParameterBindingsResult> QueryParameterBindingsAsync(
        QueryParameterBindingsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        QueryParameterBindingsCalls++;
        LastQueryParameterBindingsRequest = request;
        LastQueryParameterBindingsTimeout = timeout;
        return QueryParameterBindings is null
            ? throw new NotSupportedException("This recording client does not implement revit.query_parameter_bindings.")
            : QueryParameterBindings(request, timeout, cancellationToken);
    }

    public int LookupReadOperationsCalls { get; private set; }

    public LookupReadOperationsRequest? LastLookupReadOperationsRequest { get; private set; }

    public TimeSpan? LastLookupReadOperationsTimeout { get; private set; }

    public Func<LookupReadOperationsRequest, TimeSpan, CancellationToken, Task<LookupReadOperationsResult>>? LookupReadOperations { get; set; }

    public Task<LookupReadOperationsResult> LookupReadOperationsAsync(
        LookupReadOperationsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        LookupReadOperationsCalls++;
        LastLookupReadOperationsRequest = request;
        LastLookupReadOperationsTimeout = timeout;
        return LookupReadOperations is null
            ? throw new NotSupportedException("This recording client does not implement revit.lookup_read_operations.")
            : LookupReadOperations(request, timeout, cancellationToken);
    }

    public int ReadOperationCalls { get; private set; }

    public ReadOperationRequest? LastReadOperationRequest { get; private set; }

    public TimeSpan? LastReadOperationTimeout { get; private set; }

    public Func<ReadOperationRequest, TimeSpan, CancellationToken, Task<ReadOperationResult>>? ReadOperation { get; set; }

    public Task<ReadOperationResult> ReadOperationAsync(
        ReadOperationRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ReadOperationCalls++;
        LastReadOperationRequest = request;
        LastReadOperationTimeout = timeout;
        return ReadOperation is null
            ? throw new NotSupportedException("This recording client does not implement revit.read_operation.")
            : ReadOperation(request, timeout, cancellationToken);
    }

    public int RunCSharpQueryCalls { get; private set; }

    public RunCSharpQueryRequest? LastRunCSharpQueryRequest { get; private set; }

    public TimeSpan? LastRunCSharpQueryTimeout { get; private set; }

    public Func<RunCSharpQueryRequest, TimeSpan, CancellationToken, Task<RunCSharpQueryResult>>? RunCSharpQuery { get; set; }

    public Task<RunCSharpQueryResult> RunCSharpQueryAsync(
        RunCSharpQueryRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        RunCSharpQueryCalls++;
        LastRunCSharpQueryRequest = request;
        LastRunCSharpQueryTimeout = timeout;
        return RunCSharpQuery is null
            ? throw new NotSupportedException("This recording client does not implement revit.run_csharp_query.")
            : RunCSharpQuery(request, timeout, cancellationToken);
    }

    public int PreviewGeneratedCSharpWriteCalls { get; private set; }

    public TimeSpan? LastPreviewGeneratedCSharpWriteTimeout { get; private set; }

    public Func<PreviewGeneratedCSharpWriteRequest, TimeSpan, CancellationToken, Task<PreviewGeneratedCSharpWriteResult>>? PreviewGeneratedCSharpWrite { get; set; }

    public Task<PreviewGeneratedCSharpWriteResult> PreviewGeneratedCSharpWriteAsync(
        PreviewGeneratedCSharpWriteRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        PreviewGeneratedCSharpWriteCalls++;
        LastPreviewGeneratedCSharpWriteTimeout = timeout;
        return PreviewGeneratedCSharpWrite is null
            ? throw new NotSupportedException("This recording client does not implement revit.preview_csharp_write.")
            : PreviewGeneratedCSharpWrite(request, timeout, cancellationToken);
    }

    public int ApplyGeneratedCSharpWriteCalls { get; private set; }

    public TimeSpan? LastApplyGeneratedCSharpWriteTimeout { get; private set; }

    public Func<ApplyGeneratedCSharpWriteRequest, TimeSpan, CancellationToken, Task<ApplyGeneratedCSharpWriteResult>>? ApplyGeneratedCSharpWrite { get; set; }

    public Task<ApplyGeneratedCSharpWriteResult> ApplyGeneratedCSharpWriteAsync(
        ApplyGeneratedCSharpWriteRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ApplyGeneratedCSharpWriteCalls++;
        LastApplyGeneratedCSharpWriteTimeout = timeout;
        return ApplyGeneratedCSharpWrite is null
            ? throw new NotSupportedException("This recording client does not implement revit.apply_csharp_write.")
            : ApplyGeneratedCSharpWrite(request, timeout, cancellationToken);
    }

    public int UiInteractCalls { get; private set; }

    public UiInteractRequest? LastUiInteractRequest { get; private set; }

    public TimeSpan? LastUiInteractTimeout { get; private set; }

    public Func<UiInteractRequest, TimeSpan, CancellationToken, Task<UiInteractResult>>? UiInteract { get; set; }

    public Task<UiInteractResult> UiInteractAsync(
        UiInteractRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        UiInteractCalls++;
        LastUiInteractRequest = request;
        LastUiInteractTimeout = timeout;
        return UiInteract is null
            ? throw new NotSupportedException("This recording client does not implement revit.ui_interact.")
            : UiInteract(request, timeout, cancellationToken);
    }

    public int GetMepDeviceTypesCalls { get; private set; }

    public Task<GetMepDeviceTypesResult> GetMepDeviceTypesAsync(
        GetMepDeviceTypesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetMepDeviceTypesCalls++;
        _ = request;
        _ = timeout;
        _ = cancellationToken;
        throw new NotSupportedException("This recording client does not implement revit.get_mep_device_types.");
    }

    public int PreviewRoomPatternPlacementsCalls { get; private set; }

    public Func<PreviewRoomPatternPlacementsRequest, Task<PreviewRoomPatternPlacementsResult>>? PreviewRoomPatternPlacements { get; set; }

    public Task<PreviewRoomPatternPlacementsResult> PreviewRoomPatternPlacementsAsync(
        PreviewRoomPatternPlacementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        _ = timeout;
        _ = cancellationToken;
        PreviewRoomPatternPlacementsCalls++;
        if (PreviewRoomPatternPlacements is not null)
        {
            return PreviewRoomPatternPlacements(request);
        }

        throw new NotSupportedException("This recording client does not implement revit.preview_room_pattern_placements.");
    }

    public Task<ReadSpatialRoomsResult> ReadSpatialRoomsAsync(
        ReadSpatialRoomsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = timeout;
        _ = cancellationToken;
        throw new NotSupportedException("This recording client does not implement revit.read_spatial_rooms.");
    }

    public Task<GetWarningsResult> GetWarningsAsync(
        GetWarningsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        GetWarningsCalls++;
        LastGetWarningsRequest = request;
        LastGetWarningsTimeout = timeout;
        return GetWarnings is null
            ? throw new NotSupportedException("This recording client does not implement revit.get_warnings.")
            : GetWarnings(request, timeout, cancellationToken);
    }

    public Task<ApplyParameterUpdatesResult> ApplyParameterUpdatesAsync(
        ApplyParameterUpdatesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ApplyParameterUpdatesCalls++;
        LastApplyParameterUpdatesRequest = request;
        LastApplyParameterUpdatesTimeout = timeout;
        return ApplyParameterUpdates is null
            ? throw new NotSupportedException("This recording client does not implement revit.apply_parameter_updates.")
            : ApplyParameterUpdates(request, timeout, cancellationToken);
    }

    public Task<PreviewMepDevicePlacementsResult> PreviewMepDevicePlacementsAsync(
        PreviewMepDevicePlacementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = timeout;
        _ = cancellationToken;
        throw new NotSupportedException("This recording client does not implement revit.preview_mep_device_placements.");
    }

    public Task<RequestMepDevicePlacementReviewResult> RequestMepDevicePlacementReviewAsync(
        RequestMepDevicePlacementReviewRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = timeout;
        _ = cancellationToken;
        throw new NotSupportedException("This recording client does not implement revit.request_mep_device_placement_review.");
    }

    public Task<ApplyMepDevicePlacementsResult> ApplyMepDevicePlacementsAsync(
        ApplyMepDevicePlacementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = timeout;
        _ = cancellationToken;
        throw new NotSupportedException("This recording client does not implement revit.apply_mep_device_placements.");
    }

    public int OpenWorkingSetSessionCalls { get; private set; }

    public Func<CancellationToken, Task<OpenWorkingSetSessionResult>>? OpenWorkingSetSession { get; set; }

    public Task<OpenWorkingSetSessionResult> OpenWorkingSetSessionAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        OpenWorkingSetSessionCalls++;
        return OpenWorkingSetSession is null
            ? throw new NotSupportedException("This recording client does not implement revit.open_working_set_session.")
            : OpenWorkingSetSession(cancellationToken);
    }

    public Func<SelectWorkingSetRequest, UiInteractResult>? SelectWorkingSet { get; init; }

    public Task<UiInteractResult> SelectWorkingSetAsync(SelectWorkingSetRequest request, TimeSpan timeout, CancellationToken cancellationToken)
        => Task.FromResult(SelectWorkingSet!(request));

    public List<DropWorkingSetRequest> DroppedSets { get; } = [];

    public Task<DropWorkingSetResult> DropWorkingSetAsync(DropWorkingSetRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        DroppedSets.Add(request);
        return Task.FromResult(new DropWorkingSetResult { Dropped = true });
    }

    public List<string?> CapturedSessionTokens { get; } = [];

    public Func<CaptureWorkingSetRequest, TimeSpan, CancellationToken, Task<CaptureWorkingSetResult>>? CaptureWorkingSet { get; set; }

    public Task<CaptureWorkingSetResult> CaptureWorkingSetAsync(
        CaptureWorkingSetRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        CapturedSessionTokens.Add(request.SessionToken);
        return CaptureWorkingSet is null
            ? throw new NotSupportedException("This recording client does not implement revit.capture_working_set.")
            : CaptureWorkingSet(request, timeout, cancellationToken);
    }

    public List<string?> ReleasedSessionTokens { get; } = [];

    public Func<ReleaseWorkingSetsRequest, TimeSpan, CancellationToken, Task<bool>>? ReleaseWorkingSets { get; set; }

    public Task<bool> ReleaseWorkingSetsAsync(
        ReleaseWorkingSetsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ReleasedSessionTokens.Add(request.SessionToken);
        return ReleaseWorkingSets is null
            ? Task.FromResult(true)
            : ReleaseWorkingSets(request, timeout, cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}

internal sealed class RecordingBridgeClientFactory : IBridgeClientFactory
{
    public List<string> RequestedPipes { get; } = [];

    public List<RecordingBridgeClient> Clients { get; } = [];

    public Func<string, TimeSpan, CancellationToken, Task<RecordingBridgeClient>>? Connect { get; set; }

    public async Task<IRevitBridgeClient> ConnectAsync(
        string pipeName,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        RequestedPipes.Add(pipeName);
        if (Connect is null)
        {
            throw new InvalidOperationException("Connect handler was not configured.");
        }

        var client = await Connect(pipeName, timeout, cancellationToken).ConfigureAwait(false);
        Clients.Add(client);
        return client;
    }
}
