using BimIt.Revit.Contracts;

namespace BimIt.Revit.Bridge;

public interface IRevitRunCSharpQueryService
{
    Task<RunCSharpQueryResult> RunCSharpQueryAsync(
        RunCSharpQueryRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Run under the CAP-0020 read policy the connection negotiated (<see cref="BridgeProtocol.ReadPolicyFor"/>).
    /// The trusted Bridge adapter chooses the number, never the caller. A service that does not implement it runs
    /// policy 3, the policy of every protocol 29 to 31 connection.
    /// </summary>
    Task<RunCSharpQueryResult> RunCSharpQueryAsync(
        RunCSharpQueryRequest request,
        int readPolicyVersion,
        CancellationToken cancellationToken)
    {
        return RunCSharpQueryAsync(request, cancellationToken);
    }
}
