using BimIt.Revit.Contracts;

namespace BimIt.Revit.Bridge;

public interface IRevitCaptureWorkingSetService
{
    Task<CaptureWorkingSetResult> CaptureWorkingSetAsync(
        CaptureWorkingSetRequest request,
        CancellationToken cancellationToken);

    Task<bool> ReleaseWorkingSetsAsync(
        ReleaseWorkingSetsRequest request,
        CancellationToken cancellationToken);
}
