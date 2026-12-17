using BimIt.Revit.Contracts;

namespace BimIt.Revit.Bridge;

public interface IRevitCaptureWorkingSetService
{
    Task<OpenWorkingSetSessionResult> OpenWorkingSetSessionAsync(
        OpenWorkingSetSessionRequest request,
        CancellationToken cancellationToken);

    Task<CaptureWorkingSetResult> CaptureWorkingSetAsync(
        CaptureWorkingSetRequest request,
        CancellationToken cancellationToken);

    Task<bool> ReleaseWorkingSetsAsync(
        ReleaseWorkingSetsRequest request,
        CancellationToken cancellationToken);
}

public interface IRevitDropWorkingSetService
{
    Task<DropWorkingSetResult> DropWorkingSetAsync(DropWorkingSetRequest request, CancellationToken cancellationToken);
}

public interface IRevitSelectWorkingSetService
{
    Task<UiInteractResult> SelectWorkingSetAsync(SelectWorkingSetRequest request, CancellationToken cancellationToken);
}
