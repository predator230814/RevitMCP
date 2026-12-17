using BimIt.Revit.Contracts;

namespace BimIt.Revit.Bridge;

public interface IRevitBridgeClient : IAsyncDisposable
{
    Task<BridgeHandshakeResult> HandshakeAsync(BridgeHandshakeRequest request, CancellationToken cancellationToken);

    Task<GetContextResult> GetContextAsync(GetContextRequest request, TimeSpan timeout, CancellationToken cancellationToken);

    Task<QueryElementsResult> QueryElementsAsync(QueryElementsRequest request, TimeSpan timeout, CancellationToken cancellationToken);

    Task<GetElementsResult> GetElementsAsync(GetElementsRequest request, TimeSpan timeout, CancellationToken cancellationToken);

    Task<DescribeParametersResult> DescribeParametersAsync(
        DescribeParametersRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<GetParameterValuesResult> GetParameterValuesAsync(
        GetParameterValuesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<GetMepTopologyResult> GetMepTopologyAsync(
        GetMepTopologyRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<PreviewParameterUpdatesResult> PreviewParameterUpdatesAsync(
        PreviewParameterUpdatesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<RequestParameterUpdateReviewResult> RequestParameterUpdateReviewAsync(
        RequestParameterUpdateReviewRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<ApplyParameterUpdatesResult> ApplyParameterUpdatesAsync(
        ApplyParameterUpdatesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<GetWarningsResult> GetWarningsAsync(
        GetWarningsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<GetSelectionResult> GetSelectionAsync(
        GetSelectionRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<PreviewMepDevicePlacementsResult> PreviewMepDevicePlacementsAsync(
        PreviewMepDevicePlacementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<RequestMepDevicePlacementReviewResult> RequestMepDevicePlacementReviewAsync(
        RequestMepDevicePlacementReviewRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<ApplyMepDevicePlacementsResult> ApplyMepDevicePlacementsAsync(
        ApplyMepDevicePlacementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<GetRoomLayoutsResult> GetRoomLayoutsAsync(
        GetRoomLayoutsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<GetMepDeviceTypesResult> GetMepDeviceTypesAsync(
        GetMepDeviceTypesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<PreviewRoomPatternPlacementsResult> PreviewRoomPatternPlacementsAsync(
        PreviewRoomPatternPlacementsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<QueryFamilyTypesResult> QueryFamilyTypesAsync(
        QueryFamilyTypesRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<QueryParameterBindingsResult> QueryParameterBindingsAsync(
        QueryParameterBindingsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<LookupReadOperationsResult> LookupReadOperationsAsync(
        LookupReadOperationsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<ReadOperationResult> ReadOperationAsync(
        ReadOperationRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<RunCSharpQueryResult> RunCSharpQueryAsync(
        RunCSharpQueryRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<PreviewGeneratedCSharpWriteResult> PreviewGeneratedCSharpWriteAsync(
        PreviewGeneratedCSharpWriteRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<ApplyGeneratedCSharpWriteResult> ApplyGeneratedCSharpWriteAsync(
        ApplyGeneratedCSharpWriteRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<ReadSpatialRoomsResult> ReadSpatialRoomsAsync(
        ReadSpatialRoomsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<UiInteractResult> UiInteractAsync(
        UiInteractRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    Task<OpenWorkingSetSessionResult> OpenWorkingSetSessionAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        throw new BridgeException(
            BridgeErrorCodes.ProtocolIncompatible,
            "revit.open_working_set_session requires bridge protocol 34.");
    }

    Task<CaptureWorkingSetResult> CaptureWorkingSetAsync(
        CaptureWorkingSetRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        throw new BridgeException(
            BridgeErrorCodes.ProtocolIncompatible,
            "revit.capture_working_set requires bridge protocol 34.");
    }

    Task<DropWorkingSetResult> DropWorkingSetAsync(
        DropWorkingSetRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        throw new BridgeException(
            BridgeErrorCodes.ProtocolIncompatible,
            "revit.drop_working_set requires bridge protocol 35.");
    }

    Task<UiInteractResult> SelectWorkingSetAsync(
        SelectWorkingSetRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        throw new BridgeException(
            BridgeErrorCodes.ProtocolIncompatible,
            "revit.select_working_set requires bridge protocol 36.");
    }

    Task<bool> ReleaseWorkingSetsAsync(
        ReleaseWorkingSetsRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        throw new BridgeException(
            BridgeErrorCodes.ProtocolIncompatible,
            "revit.release_working_sets requires bridge protocol 34.");
    }
}
