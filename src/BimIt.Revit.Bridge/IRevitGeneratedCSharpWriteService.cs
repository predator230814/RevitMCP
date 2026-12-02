using BimIt.Revit.Contracts;

namespace BimIt.Revit.Bridge;

public interface IRevitGeneratedCSharpWriteService
{
    Task<PreviewGeneratedCSharpWriteResult> PreviewAsync(
        PreviewGeneratedCSharpWriteRequest request,
        CancellationToken cancellationToken);

    Task<ApplyGeneratedCSharpWriteResult> ApplyAsync(
        ApplyGeneratedCSharpWriteRequest request,
        CancellationToken cancellationToken);
}
