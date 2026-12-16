using BimIt.Revit.Addin.Lifecycle;
using BimIt.Revit.Addin.Query;
using BimIt.Revit.Addin.ReadOperations;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.Tests;

internal sealed class RecordingBootstrapScheduler : IBootstrapScheduler
{
    private Action<object>? _callback;

    public int SubscribeCount { get; private set; }

    public RecordingBootstrapSubscription? Subscription { get; private set; }

    public IBootstrapSubscription Subscribe(Action<object> onBootstrap)
    {
        SubscribeCount++;
        _callback = onBootstrap;
        Subscription = new RecordingBootstrapSubscription();
        return Subscription;
    }

    public void Raise(object sender)
    {
        _callback?.Invoke(sender);
    }
}

internal sealed class RecordingBootstrapSubscription : IBootstrapSubscription
{
    public int DisposeCount { get; private set; }

    public void Dispose() => DisposeCount++;
}

internal sealed class ThrowingBootstrapSubscription : IBootstrapSubscription
{
    public void Dispose() => throw new InvalidOperationException("unsubscribe failed");
}

internal sealed class RecordingDispatcher : ILifecycleDispatcher
{
    private readonly List<string> _events;

    public RecordingDispatcher(List<string> events)
    {
        _events = events;
    }

    public void Stop() => _events.Add("dispatcher.stop");

    public void Dispose() => _events.Add("dispatcher.dispose");

    public IRevitCapabilityService? CreateCapability(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("capability.create");
        return new RecordingCapabilityService();
    }

    public IRevitQueryElementsService? CreateQuery(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("query.create");
        return new RecordingQueryElementsService();
    }

    public IRevitGetElementsService? CreateGetElements(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("getelements.create");
        return new RecordingGetElementsService();
    }

    public IRevitDescribeParametersService? CreateDescribeParameters(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("describe.create");
        return new RecordingDescribeParametersService();
    }

    public IRevitGetParameterValuesService? CreateGetParameterValues(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("getparametervalues.create");
        return new RecordingGetParameterValuesService();
    }

    public IRevitGetMepTopologyService? CreateGetMepTopology(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("getmep.create");
        return new RecordingGetMepTopologyService();
    }

    public IRevitPreviewParameterUpdatesService? CreatePreviewParameterUpdates(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("preview.create");
        return new RecordingPreviewParameterUpdatesService();
    }

    public IRevitRequestParameterUpdateReviewService? CreateRequestParameterUpdateReview(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("review.create");
        return new RecordingRequestParameterUpdateReviewService();
    }

    public IRevitApplyParameterUpdatesService? CreateApplyParameterUpdates(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("apply.create");
        return new RecordingApplyParameterUpdatesService();
    }

    public IRevitGetWarningsService? CreateGetWarnings(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("warnings.create");
        return new RecordingGetWarningsService();
    }

    public IRevitGetSelectionService? CreateGetSelection(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("selection.create");
        return new RecordingGetSelectionService();
    }

    public IRevitPreviewMepDevicePlacementsService? CreatePreviewMepDevicePlacements(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("meppreview.create");
        return null;
    }

    public IRevitRequestMepDevicePlacementReviewService? CreateRequestMepDevicePlacementReview(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("mepreview.create");
        return null;
    }

    public IRevitApplyMepDevicePlacementsService? CreateApplyMepDevicePlacements(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("mepapply.create");
        return null;
    }

    public IRevitGetRoomLayoutsService? CreateGetRoomLayouts(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("roomlayouts.create");
        return new RecordingGetRoomLayoutsService();
    }

    public IRevitGetMepDeviceTypesService? CreateGetMepDeviceTypes(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("meptypes.create");
        return null;
    }

    public IRevitPreviewRoomPatternPlacementsService? CreatePreviewRoomPatternPlacements(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("patternpreview.create");
        return null;
    }

    public IRevitReadSpatialRoomsService? CreateReadSpatialRooms(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("spatialrooms.create");
        return new RecordingReadSpatialRoomsService();
    }

    public IRevitQueryFamilyTypesService? CreateQueryFamilyTypes(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("familytypes.create");
        return new RecordingQueryFamilyTypesService();
    }

    public IRevitQueryParameterBindingsService? CreateQueryParameterBindings(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("parameterbindings.create");
        return new RecordingQueryParameterBindingsService();
    }

    public Func<BridgeInstanceMetadata, IRevitReadOperationsService?>? ReadOperationsFactory { get; set; }

    public IRevitReadOperationsService? CreateReadOperations(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("readoperations.create");
        return ReadOperationsFactory is null
            ? ReadOperationComposition.TryCreate(
                ReadOperationComposition.ProductionOperations(),
                metadata.InstanceId,
                new DeclarativeQueryCursorCodec(),
                new DocumentQueryRevisionService(),
                new LifecycleReadOperationQueue())
            : ReadOperationsFactory(metadata);
    }

    public IRevitRunCSharpQueryService? CreateRunCSharpQuery(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("csharpquery.create");
        return null;
    }

    public IRevitGeneratedCSharpWriteService? CreateGeneratedCSharpWrite(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("generatedcsharpwrite.create");
        return null;
    }

    public IRevitCaptureWorkingSetService? CreateCaptureWorkingSet(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("workingset.create");
        return null;
    }

    public IRevitUiInteractService? CreateUiInteract(BridgeInstanceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _events.Add("uiinteract.create");
        return null;
    }
}

internal sealed class RecordingCapabilityService : IRevitCapabilityService
{
    public Task<GetContextResult> GetContextAsync(GetContextRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording capability does not execute Revit work.");
    }
}

internal sealed class RecordingQueryElementsService : IRevitQueryElementsService
{
    public Task<QueryElementsResult> QueryElementsAsync(QueryElementsRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording query does not execute Revit work.");
    }
}

internal sealed class RecordingGetElementsService : IRevitGetElementsService
{
    public Task<GetElementsResult> GetElementsAsync(GetElementsRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording get-elements does not execute Revit work.");
    }
}

internal sealed class RecordingDescribeParametersService : IRevitDescribeParametersService
{
    public Task<DescribeParametersResult> DescribeParametersAsync(
        DescribeParametersRequest request,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording describe-parameters does not execute Revit work.");
    }
}

internal sealed class RecordingGetParameterValuesService : IRevitGetParameterValuesService
{
    public Task<GetParameterValuesResult> GetParameterValuesAsync(
        GetParameterValuesRequest request,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording get-parameter-values does not execute Revit work.");
    }
}

internal sealed class RecordingPreviewParameterUpdatesService : IRevitPreviewParameterUpdatesService
{
    public Task<PreviewParameterUpdatesResult> PreviewParameterUpdatesAsync(
        PreviewParameterUpdatesRequest request,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording preview does not execute Revit work.");
    }
}

internal sealed class RecordingRequestParameterUpdateReviewService : IRevitRequestParameterUpdateReviewService
{
    public Task<RequestParameterUpdateReviewResult> RequestParameterUpdateReviewAsync(
        RequestParameterUpdateReviewRequest request,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording request-review does not execute Revit work.");
    }
}

internal sealed class RecordingGetSelectionService : IRevitGetSelectionService
{
    public Task<GetSelectionResult> GetSelectionAsync(GetSelectionRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording selection does not execute Revit work.");
    }
}

internal sealed class RecordingGetRoomLayoutsService : IRevitGetRoomLayoutsService
{
    public Task<GetRoomLayoutsResult> GetRoomLayoutsAsync(GetRoomLayoutsRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording room layouts does not execute Revit work.");
    }
}

internal sealed class RecordingReadSpatialRoomsService : IRevitReadSpatialRoomsService
{
    public Task<ReadSpatialRoomsResult> ReadSpatialRoomsAsync(ReadSpatialRoomsRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording spatial rooms does not execute Revit work.");
    }
}

internal sealed class RecordingQueryFamilyTypesService : IRevitQueryFamilyTypesService
{
    public Task<QueryFamilyTypesResult> QueryFamilyTypesAsync(QueryFamilyTypesRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording family types does not execute Revit work.");
    }
}

internal sealed class RecordingQueryParameterBindingsService : IRevitQueryParameterBindingsService
{
    public Task<QueryParameterBindingsResult> QueryParameterBindingsAsync(QueryParameterBindingsRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording parameter bindings does not execute Revit work.");
    }
}

internal sealed class RecordingGetWarningsService : IRevitGetWarningsService
{
    public Task<GetWarningsResult> GetWarningsAsync(GetWarningsRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording warnings does not execute Revit work.");
    }
}

internal sealed class RecordingApplyParameterUpdatesService : IRevitApplyParameterUpdatesService
{
    public Task<ApplyParameterUpdatesResult> ApplyParameterUpdatesAsync(
        ApplyParameterUpdatesRequest request,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording apply does not execute Revit work.");
    }
}

internal sealed class RecordingGetMepTopologyService : IRevitGetMepTopologyService
{
    public Task<GetMepTopologyResult> GetMepTopologyAsync(
        GetMepTopologyRequest request,
        CancellationToken cancellationToken)
    {
        _ = request;
        _ = cancellationToken;
        throw new NotSupportedException("Lifecycle recording get-mep-topology does not execute Revit work.");
    }
}

internal sealed class RecordingDispatcherFactory : ILifecycleDispatcherFactory
{
    private readonly List<string> _events;
    private readonly ManualResetEventSlim? _entered;
    private readonly ManualResetEventSlim? _release;

    public RecordingDispatcherFactory(
        List<string> events,
        ManualResetEventSlim? entered = null,
        ManualResetEventSlim? release = null)
    {
        _events = events;
        _entered = entered;
        _release = release;
    }

    public int CreateCount { get; private set; }

    public Action<RecordingDispatcher>? Configure { get; set; }

    public ILifecycleDispatcher Create()
    {
        CreateCount++;
        _events.Add("dispatcher.create");
        _entered?.Set();
        _release?.Wait();
        var dispatcher = new RecordingDispatcher(_events);
        Configure?.Invoke(dispatcher);
        return dispatcher;
    }
}

internal sealed class RecordingBridge : ILifecycleBridge
{
    private readonly List<string> _events;
    private readonly ManualResetEventSlim? _disposeEntered;
    private readonly ManualResetEventSlim? _disposeRelease;

    public RecordingBridge(
        List<string> events,
        bool hasRegistration,
        ManualResetEventSlim? disposeEntered = null,
        ManualResetEventSlim? disposeRelease = null)
    {
        _events = events;
        HasRegistration = hasRegistration;
        _disposeEntered = disposeEntered;
        _disposeRelease = disposeRelease;
    }

    public bool HasRegistration { get; private set; }

    public ValueTask DisposeAsync()
    {
        _disposeEntered?.Set();
        _disposeRelease?.Wait();
        _events.Add("registration.withdraw");
        _events.Add("bridge.dispose");
        HasRegistration = false;
        return ValueTask.CompletedTask;
    }
}

internal sealed class RecordingBridgeFactory : ILifecycleBridgeFactory
{
    private readonly List<string> _events;
    private readonly Exception? _startError;
    private readonly ManualResetEventSlim? _disposeEntered;
    private readonly ManualResetEventSlim? _disposeRelease;

    public RecordingBridgeFactory(
        List<string> events,
        Exception? startError = null,
        ManualResetEventSlim? disposeEntered = null,
        ManualResetEventSlim? disposeRelease = null)
    {
        _events = events;
        _startError = startError;
        _disposeEntered = disposeEntered;
        _disposeRelease = disposeRelease;
        Published = false;
    }

    public bool Published { get; private set; }

    public RecordingBridge? LastBridge { get; private set; }

    public IRevitCapabilityService? LastCapability { get; private set; }

    public IRevitQueryElementsService? LastQuery { get; private set; }

    public IRevitGetElementsService? LastGetElements { get; private set; }

    public IRevitDescribeParametersService? LastDescribeParameters { get; private set; }

    public IRevitGetParameterValuesService? LastGetParameterValues { get; private set; }

    public IRevitGetMepTopologyService? LastGetMepTopology { get; private set; }

    public IRevitPreviewParameterUpdatesService? LastPreviewParameterUpdates { get; private set; }

    public IRevitRequestParameterUpdateReviewService? LastRequestParameterUpdateReview { get; private set; }

    public IRevitApplyParameterUpdatesService? LastApplyParameterUpdates { get; private set; }

    public IRevitGetWarningsService? LastGetWarnings { get; private set; }

    public IRevitGetSelectionService? LastGetSelection { get; private set; }

    public IRevitGetRoomLayoutsService? LastGetRoomLayouts { get; private set; }

    public IRevitQueryFamilyTypesService? LastQueryFamilyTypes { get; private set; }

    public IRevitQueryParameterBindingsService? LastQueryParameterBindings { get; private set; }

    public IRevitReadOperationsService? LastReadOperations { get; private set; }

    public IRevitUiInteractService? LastUiInteract { get; private set; }

    public ILifecycleBridge Start(
        BridgeInstanceMetadata metadata,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        IRevitDescribeParametersService? describeParameters,
        IRevitGetParameterValuesService? getParameterValues,
        IRevitGetMepTopologyService? getMepTopology,
        IRevitPreviewParameterUpdatesService? previewParameterUpdates,
        IRevitRequestParameterUpdateReviewService? requestParameterUpdateReview,
        IRevitApplyParameterUpdatesService? applyParameterUpdates,
        IRevitGetWarningsService? getWarnings,
        IRevitGetSelectionService? getSelection,
        IRevitPreviewMepDevicePlacementsService? previewMepDevicePlacements,
        IRevitRequestMepDevicePlacementReviewService? requestMepDevicePlacementReview,
        IRevitApplyMepDevicePlacementsService? applyMepDevicePlacements,
        IRevitGetRoomLayoutsService? getRoomLayouts,
        IRevitGetMepDeviceTypesService? getMepDeviceTypes,
        IRevitPreviewRoomPatternPlacementsService? previewRoomPatternPlacements,
        IRevitReadSpatialRoomsService? readSpatialRooms,
        IRevitQueryFamilyTypesService? queryFamilyTypes,
        IRevitQueryParameterBindingsService? queryParameterBindings,
        IRevitReadOperationsService? readOperations,
        IRevitRunCSharpQueryService? runCSharpQuery,
        IRevitGeneratedCSharpWriteService? generatedCSharpWrite,
        IRevitUiInteractService? uiInteract,
        IRevitCaptureWorkingSetService? captureWorkingSet,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastCapability = capability;
        LastQuery = query;
        LastGetElements = getElements;
        LastDescribeParameters = describeParameters;
        LastGetParameterValues = getParameterValues;
        LastGetMepTopology = getMepTopology;
        LastPreviewParameterUpdates = previewParameterUpdates;
        LastRequestParameterUpdateReview = requestParameterUpdateReview;
        LastApplyParameterUpdates = applyParameterUpdates;
        LastGetWarnings = getWarnings;
        LastGetSelection = getSelection;
        LastGetRoomLayouts = getRoomLayouts;
        LastQueryFamilyTypes = queryFamilyTypes;
        LastQueryParameterBindings = queryParameterBindings;
        LastReadOperations = readOperations;
        LastUiInteract = uiInteract;
        _events.Add("bridge.start");
        if (_startError is not null)
        {
            throw _startError;
        }

        Published = true;
        _events.Add("registration.publish");
        LastBridge = new RecordingBridge(_events, hasRegistration: true, _disposeEntered, _disposeRelease);
        return LastBridge;
    }
}

internal sealed class FixedMetadataSource : IRuntimeMetadataSource
{
    public BridgeInstanceMetadata Capture(string instanceId, LifecycleRevitRuntime revit)
    {
        return new BridgeInstanceMetadata
        {
            InstanceId = instanceId,
            ProcessId = 11,
            ProcessStartTimeUtc = new DateTimeOffset(2026, 9, 9, 12, 0, 0, TimeSpan.Zero),
            WindowsSessionId = 2,
            RevitVersion = revit.VersionNumber,
            RevitBuild = revit.VersionBuild,
            AddinVersion = "1.0.0",
            SupportedProtocolVersions = BridgeProtocol.SupportedVersions
        };
    }
}

internal sealed class LifecycleReadOperationQueue : IReadOperationWorkQueue
{
    public int Calls { get; private set; }

    public Task<ReadOperationResult> EnqueueAsync(
        Func<IReadOperationDocument, ReadOperationResult> execute,
        CancellationToken cancellationToken)
    {
        _ = execute;
        Calls++;
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Lifecycle composition must not enqueue during startup.");
    }
}
