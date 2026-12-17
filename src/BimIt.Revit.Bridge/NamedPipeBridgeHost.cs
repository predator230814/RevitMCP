using System.IO.Pipes;
using BimIt.Revit.Bridge.Implementation;
using BimIt.Revit.Contracts;
using StreamJsonRpc;

namespace BimIt.Revit.Bridge;

public sealed class NamedPipeBridgeHost : IAsyncDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly IRevitBridgeService _handshake;
    private readonly IRevitCapabilityService? _capability;
    private readonly IRevitQueryElementsService? _query;
    private readonly IRevitGetElementsService? _getElements;
    private readonly IRevitDescribeParametersService? _describeParameters;
    private readonly IRevitGetParameterValuesService? _getParameterValues;
    private readonly IRevitGetMepTopologyService? _getMepTopology;
    private readonly IRevitPreviewParameterUpdatesService? _previewParameterUpdates;
    private readonly IRevitRequestParameterUpdateReviewService? _requestParameterUpdateReview;
    private readonly IRevitApplyParameterUpdatesService? _applyParameterUpdates;
    private readonly IRevitGetWarningsService? _getWarnings;
    private readonly IRevitGetSelectionService? _getSelection;
    private readonly IRevitPreviewMepDevicePlacementsService? _previewMepDevicePlacements;
    private readonly IRevitRequestMepDevicePlacementReviewService? _requestMepDevicePlacementReview;
    private readonly IRevitApplyMepDevicePlacementsService? _applyMepDevicePlacements;
    private readonly IRevitGetRoomLayoutsService? _getRoomLayouts;
    private readonly IRevitGetMepDeviceTypesService? _getMepDeviceTypes;
    private readonly IRevitPreviewRoomPatternPlacementsService? _previewRoomPatternPlacements;
    private readonly IRevitReadSpatialRoomsService? _readSpatialRooms;
    private readonly IRevitQueryFamilyTypesService? _queryFamilyTypes;
    private readonly IRevitQueryParameterBindingsService? _queryParameterBindings;
    private readonly IRevitReadOperationsService? _readOperations;
    private readonly IRevitRunCSharpQueryService? _runCSharpQuery;
    private readonly IRevitGeneratedCSharpWriteService? _generatedCSharpWrite;
    private readonly IRevitUiInteractService? _uiInteract;
    private readonly IRevitCaptureWorkingSetService? _captureWorkingSet;
    private readonly TaskCompletionSource _listenerReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task _acceptLoop;
    private IRegistrationLease? _lease;
    private int _disposed;

    private NamedPipeBridgeHost(
        BridgeInstanceMetadata metadata,
        string pipeName,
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
        IRevitPreviewMepDevicePlacementsService? previewMepDevicePlacements = null,
        IRevitRequestMepDevicePlacementReviewService? requestMepDevicePlacementReview = null,
        IRevitApplyMepDevicePlacementsService? applyMepDevicePlacements = null,
        IRevitGetRoomLayoutsService? getRoomLayouts = null,
        IRevitGetMepDeviceTypesService? getMepDeviceTypes = null,
        IRevitPreviewRoomPatternPlacementsService? previewRoomPatternPlacements = null,
        IRevitReadSpatialRoomsService? readSpatialRooms = null,
        IRevitQueryFamilyTypesService? queryFamilyTypes = null,
        IRevitQueryParameterBindingsService? queryParameterBindings = null,
        IRevitReadOperationsService? readOperations = null,
        IRevitRunCSharpQueryService? runCSharpQuery = null,
        IRevitGeneratedCSharpWriteService? generatedCSharpWrite = null,
        IRevitUiInteractService? uiInteract = null,
        IRevitCaptureWorkingSetService? captureWorkingSet = null)
    {
        Metadata = metadata;
        PipeName = pipeName;
        _handshake = new BridgeHandshakeService(metadata);
        _capability = capability;
        _query = query;
        _getElements = getElements;
        _describeParameters = describeParameters;
        _getParameterValues = getParameterValues;
        _getMepTopology = getMepTopology;
        _previewParameterUpdates = previewParameterUpdates;
        _requestParameterUpdateReview = requestParameterUpdateReview;
        _applyParameterUpdates = applyParameterUpdates;
        _getWarnings = getWarnings;
        _getSelection = getSelection;
        _previewMepDevicePlacements = previewMepDevicePlacements;
        _requestMepDevicePlacementReview = requestMepDevicePlacementReview;
        _applyMepDevicePlacements = applyMepDevicePlacements;
        _getRoomLayouts = getRoomLayouts;
        _getMepDeviceTypes = getMepDeviceTypes;
        _previewRoomPatternPlacements = previewRoomPatternPlacements;
        _readSpatialRooms = readSpatialRooms;
        _queryFamilyTypes = queryFamilyTypes;
        _queryParameterBindings = queryParameterBindings;
        _readOperations = readOperations;
        _runCSharpQuery = runCSharpQuery;
        _generatedCSharpWrite = generatedCSharpWrite;
        _uiInteract = uiInteract;
        _captureWorkingSet = captureWorkingSet;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_lifetime.Token));
    }

    public BridgeInstanceMetadata Metadata { get; }

    public string PipeName { get; }

    public RevitInstanceRegistration? Registration => _lease?.Registration;

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability: null, query: null, getElements: null, describeParameters: null, getParameterValues: null, getMepTopology: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query: null, getElements: null, describeParameters: null, getParameterValues: null, getMepTopology: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements: null, describeParameters: null, getParameterValues: null, getMepTopology: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters: null, getParameterValues: null, getMepTopology: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        IRevitDescribeParametersService? describeParameters,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues: null, getMepTopology: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        IRevitDescribeParametersService? describeParameters,
        IRevitGetParameterValuesService? getParameterValues,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology: null, previewParameterUpdates: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        IRevitDescribeParametersService? describeParameters,
        IRevitGetParameterValuesService? getParameterValues,
        IRevitGetMepTopologyService? getMepTopology,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates: null, requestParameterUpdateReview: null, applyParameterUpdates: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        IRevitDescribeParametersService? describeParameters,
        IRevitGetParameterValuesService? getParameterValues,
        IRevitGetMepTopologyService? getMepTopology,
        IRevitPreviewParameterUpdatesService? previewParameterUpdates,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview: null, applyParameterUpdates: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        IRevitDescribeParametersService? describeParameters,
        IRevitGetParameterValuesService? getParameterValues,
        IRevitGetMepTopologyService? getMepTopology,
        IRevitPreviewParameterUpdatesService? previewParameterUpdates,
        IRevitRequestParameterUpdateReviewService? requestParameterUpdateReview,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates: null, getWarnings: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
        IRevitCapabilityService? capability,
        IRevitQueryElementsService? query,
        IRevitGetElementsService? getElements,
        IRevitDescribeParametersService? describeParameters,
        IRevitGetParameterValuesService? getParameterValues,
        IRevitGetMepTopologyService? getMepTopology,
        IRevitPreviewParameterUpdatesService? previewParameterUpdates,
        IRevitRequestParameterUpdateReviewService? requestParameterUpdateReview,
        IRevitApplyParameterUpdatesService? applyParameterUpdates,
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates, getWarnings: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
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
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates, getWarnings, getSelection: null, cancellationToken);
    }

    public static Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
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
        CancellationToken cancellationToken)
    {
        return StartAsync(metadata, store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates, getWarnings, getSelection, previewMepDevicePlacements: null, requestMepDevicePlacementReview: null, applyMepDevicePlacements: null, cancellationToken: cancellationToken);
    }

    public static async Task<NamedPipeBridgeHost> StartAsync(
        BridgeInstanceMetadata metadata,
        IRegistrationStore store,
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
        IRevitGetRoomLayoutsService? getRoomLayouts = null,
        IRevitGetMepDeviceTypesService? getMepDeviceTypes = null,
        IRevitPreviewRoomPatternPlacementsService? previewRoomPatternPlacements = null,
        IRevitReadSpatialRoomsService? readSpatialRooms = null,
        IRevitQueryFamilyTypesService? queryFamilyTypes = null,
        IRevitQueryParameterBindingsService? queryParameterBindings = null,
        IRevitReadOperationsService? readOperations = null,
        IRevitRunCSharpQueryService? runCSharpQuery = null,
        IRevitGeneratedCSharpWriteService? generatedCSharpWrite = null,
        IRevitUiInteractService? uiInteract = null,
        IRevitCaptureWorkingSetService? captureWorkingSet = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(store);

        var advertised = WithAdvertisedProtocol(metadata, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates, getWarnings, getSelection, previewMepDevicePlacements, requestMepDevicePlacementReview, applyMepDevicePlacements, getRoomLayouts, getMepDeviceTypes, previewRoomPatternPlacements, readSpatialRooms, queryFamilyTypes, queryParameterBindings, readOperations, runCSharpQuery, generatedCSharpWrite, uiInteract, captureWorkingSet);
        var pipeName = BridgePipeNames.Create(advertised.WindowsSessionId, advertised.InstanceId);
        var host = new NamedPipeBridgeHost(advertised, pipeName, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates, getWarnings, getSelection, previewMepDevicePlacements, requestMepDevicePlacementReview, applyMepDevicePlacements, getRoomLayouts, getMepDeviceTypes, previewRoomPatternPlacements, readSpatialRooms, queryFamilyTypes, queryParameterBindings, readOperations, runCSharpQuery, generatedCSharpWrite, uiInteract, captureWorkingSet);
        try
        {
            await host._listenerReady.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            var advertisedVersion = advertised.SupportedProtocolVersions.Max();

            var registration = new RevitInstanceRegistration
            {
                InstanceId = advertised.InstanceId,
                ProcessId = advertised.ProcessId,
                ProcessStartTimeUtc = advertised.ProcessStartTimeUtc,
                WindowsSessionId = advertised.WindowsSessionId,
                RevitVersion = advertised.RevitVersion,
                RevitBuild = advertised.RevitBuild,
                AddinVersion = advertised.AddinVersion,
                BridgeProtocolVersion = advertisedVersion,
                PipeName = pipeName,
                RegistrationCreatedUtc = DateTimeOffset.UtcNow
            };

            host._lease = await store.PublishAsync(registration, cancellationToken).ConfigureAwait(false);
            return host;
        }
        catch
        {
            try
            {
                await host.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
            }

            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Exception? cleanupError = null;

        try
        {
            if (_lease is not null)
            {
                await _lease.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            cleanupError = exception;
        }
        finally
        {
            _lease = null;
        }

        try
        {
            await _lifetime.CancelAsync().ConfigureAwait(false);
            try
            {
                await _acceptLoop.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }
        catch (Exception exception)
        {
            cleanupError ??= exception;
        }
        finally
        {
            _lifetime.Dispose();
        }

        if (cleanupError is not null)
        {
            throw cleanupError;
        }
    }

    internal static BridgeInstanceMetadata WithAdvertisedProtocol(
        BridgeInstanceMetadata metadata,
        IRevitCapabilityService? capability = null,
        IRevitQueryElementsService? query = null,
        IRevitGetElementsService? getElements = null,
        IRevitDescribeParametersService? describeParameters = null,
        IRevitGetParameterValuesService? getParameterValues = null,
        IRevitGetMepTopologyService? getMepTopology = null,
        IRevitPreviewParameterUpdatesService? previewParameterUpdates = null,
        IRevitRequestParameterUpdateReviewService? requestParameterUpdateReview = null,
        IRevitApplyParameterUpdatesService? applyParameterUpdates = null,
        IRevitGetWarningsService? getWarnings = null,
        IRevitGetSelectionService? getSelection = null,
        IRevitPreviewMepDevicePlacementsService? previewMepDevicePlacements = null,
        IRevitRequestMepDevicePlacementReviewService? requestMepDevicePlacementReview = null,
        IRevitApplyMepDevicePlacementsService? applyMepDevicePlacements = null,
        IRevitGetRoomLayoutsService? getRoomLayouts = null,
        IRevitGetMepDeviceTypesService? getMepDeviceTypes = null,
        IRevitPreviewRoomPatternPlacementsService? previewRoomPatternPlacements = null,
        IRevitReadSpatialRoomsService? readSpatialRooms = null,
        IRevitQueryFamilyTypesService? queryFamilyTypes = null,
        IRevitQueryParameterBindingsService? queryParameterBindings = null,
        IRevitReadOperationsService? readOperations = null,
        IRevitRunCSharpQueryService? runCSharpQuery = null,
        IRevitGeneratedCSharpWriteService? generatedCSharpWrite = null,
        IRevitUiInteractService? uiInteract = null,
        IRevitCaptureWorkingSetService? captureWorkingSet = null)
    {
        IReadOnlyList<int> versions;
        var fullPrefix = capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null
            && getMepDeviceTypes is not null
            && previewRoomPatternPlacements is not null
            && readSpatialRooms is not null
            && previewRoomPatternPlacements.SupportsLinkedRooms
            && queryFamilyTypes is not null
            && queryParameterBindings is not null
            && readOperations is not null;
        if (fullPrefix && runCSharpQuery is not null && generatedCSharpWrite is not null && uiInteract is not null && captureWorkingSet is not null)
        {
            versions = captureWorkingSet is IRevitDropWorkingSetService
                ? (uiInteract is IRevitSelectWorkingSetService ? BridgeProtocol.SupportedVersions : BridgeProtocol.WorkingSetDropVersions)
                : BridgeProtocol.WorkingSetsVersions;
        }
        else if (fullPrefix && runCSharpQuery is not null && generatedCSharpWrite is not null && uiInteract is not null)
        {
            versions = BridgeProtocol.LinkedExecutionContextVersions;
        }
        else if (fullPrefix && runCSharpQuery is not null && generatedCSharpWrite is not null)
        {
            // 31 promises every protocol-30 guarantee plus revit.ui_interact. Never advertise it without that service.
            versions = BridgeProtocol.GeneratedCSharpWriteContextVersions;
        }
        else if (fullPrefix && runCSharpQuery is not null)
        {
            // Read policy 3 only: never advertise the execution-context write contract without the write service.
            versions = BridgeProtocol.CSharpPolicyV3Versions;
        }
        else if (fullPrefix)
        {
            versions = BridgeProtocol.QueryElementPredicatesVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null
            && getMepDeviceTypes is not null
            && previewRoomPatternPlacements is not null
            && readSpatialRooms is not null
            && previewRoomPatternPlacements.SupportsLinkedRooms
            && queryFamilyTypes is not null
            && queryParameterBindings is not null)
        {
            versions = BridgeProtocol.QueryParameterBindingsVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null
            && getMepDeviceTypes is not null
            && previewRoomPatternPlacements is not null
            && readSpatialRooms is not null
            && previewRoomPatternPlacements.SupportsLinkedRooms
            && queryFamilyTypes is not null)
        {
            versions = BridgeProtocol.QueryFamilyTypesVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null
            && getMepDeviceTypes is not null
            && previewRoomPatternPlacements is not null
            && readSpatialRooms is not null
            && previewRoomPatternPlacements.SupportsLinkedRooms)
        {
            versions = BridgeProtocol.LinkedRoomPatternPreviewVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null
            && getMepDeviceTypes is not null
            && previewRoomPatternPlacements is not null
            && readSpatialRooms is not null)
        {
            versions = BridgeProtocol.ReadSpatialRoomsVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null
            && getMepDeviceTypes is not null
            && previewRoomPatternPlacements is not null)
        {
            versions = BridgeProtocol.PreviewRoomPatternPlacementsVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null
            && getMepDeviceTypes is not null)
        {
            versions = BridgeProtocol.GetMepDeviceTypesVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null
            && getRoomLayouts is not null)
        {
            versions = BridgeProtocol.GetRoomLayoutsVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null
            && applyMepDevicePlacements is not null)
        {
            versions = BridgeProtocol.ApplyMepDevicePlacementsVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null
            && requestMepDevicePlacementReview is not null)
        {
            versions = BridgeProtocol.RequestMepDevicePlacementReviewVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null
            && previewMepDevicePlacements is not null)
        {
            versions = BridgeProtocol.PreviewMepDevicePlacementsVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null
            && getSelection is not null)
        {
            versions = BridgeProtocol.GetSelectionVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null
            && getWarnings is not null)
        {
            versions = BridgeProtocol.ContextDocumentIdentityVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null
            && applyParameterUpdates is not null)
        {
            versions = BridgeProtocol.ApplyParameterUpdatesVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null
            && requestParameterUpdateReview is not null)
        {
            versions = BridgeProtocol.RequestParameterUpdateReviewVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null
            && previewParameterUpdates is not null)
        {
            versions = BridgeProtocol.PreviewParameterUpdatesVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null
            && getMepTopology is not null)
        {
            versions = BridgeProtocol.GetMepTopologyVersions;
        }
        else if (capability is not null
            && query is not null
            && getElements is not null
            && describeParameters is not null
            && getParameterValues is not null)
        {
            versions = BridgeProtocol.GetParameterValuesVersions;
        }
        else if (capability is not null && query is not null && getElements is not null && describeParameters is not null)
        {
            versions = BridgeProtocol.DescribeParametersVersions;
        }
        else if (capability is not null && query is not null && getElements is not null)
        {
            versions = BridgeProtocol.GetElementsVersions;
        }
        else if (capability is not null && query is not null)
        {
            versions = BridgeProtocol.QueryElementsVersions;
        }
        else if (capability is not null)
        {
            versions = BridgeProtocol.GetContextVersions;
        }
        else
        {
            versions = BridgeProtocol.HandshakeOnlyVersions;
        }

        return new BridgeInstanceMetadata
        {
            InstanceId = metadata.InstanceId,
            ProcessId = metadata.ProcessId,
            ProcessStartTimeUtc = metadata.ProcessStartTimeUtc,
            WindowsSessionId = metadata.WindowsSessionId,
            RevitVersion = metadata.RevitVersion,
            RevitBuild = metadata.RevitBuild,
            AddinVersion = metadata.AddinVersion,
            SupportedProtocolVersions = versions
        };
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        NamedPipeServerStream? listening = null;
        try
        {
            listening = JsonRpcFactory.CreateServer(PipeName);
            _listenerReady.TrySetResult();

            while (!cancellationToken.IsCancellationRequested)
            {
                await listening.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                var connected = listening;
                listening = JsonRpcFactory.CreateServer(PipeName);
                _ = Task.Run(() => HandleClientAsync(connected, cancellationToken), CancellationToken.None);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _listenerReady.TrySetCanceled(cancellationToken);
        }
        catch (IOException exception)
        {
            _listenerReady.TrySetException(exception);
        }
        finally
        {
            if (listening is not null)
            {
                await listening.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream server, CancellationToken cancellationToken)
    {
        JsonRpc? rpc = null;
        try
        {
            rpc = JsonRpcFactory.Create(server, new StreamJsonRpcBridgeAdapter(_handshake, _capability, _query, _getElements, _describeParameters, _getParameterValues, _getMepTopology, _previewParameterUpdates, _requestParameterUpdateReview, _applyParameterUpdates, _getWarnings, _getSelection, _previewMepDevicePlacements, _requestMepDevicePlacementReview, _applyMepDevicePlacements, _getRoomLayouts, _getMepDeviceTypes, _previewRoomPatternPlacements, _readSpatialRooms, _queryFamilyTypes, _queryParameterBindings, _readOperations, _runCSharpQuery, _generatedCSharpWrite, _uiInteract, _captureWorkingSet));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            await rpc.Completion.WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ConnectionLostException)
        {
        }
        finally
        {
            rpc?.Dispose();

            await server.DisposeAsync().ConfigureAwait(false);
        }
    }
}
