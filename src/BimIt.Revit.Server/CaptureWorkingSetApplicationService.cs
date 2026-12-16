using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Server;

internal sealed class CaptureWorkingSetOutcome
{
    private CaptureWorkingSetOutcome()
    {
    }

    public CaptureWorkingSetResult? Result { get; private init; }

    public string? ErrorCode { get; private init; }

    public string? ErrorMessage { get; private init; }

    public IReadOnlyList<InstanceCandidate>? Candidates { get; private init; }

    public JsonElement? Details { get; private init; }

    public bool IsSuccess => Result is not null;

    public static CaptureWorkingSetOutcome Success(CaptureWorkingSetResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new CaptureWorkingSetOutcome { Result = result };
    }

    public static CaptureWorkingSetOutcome Failure(
        string errorCode,
        string errorMessage,
        IReadOnlyList<InstanceCandidate>? candidates = null,
        JsonElement? details = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        return new CaptureWorkingSetOutcome
        {
            ErrorCode = errorCode,
            ErrorMessage = errorMessage,
            Candidates = candidates,
            Details = details
        };
    }
}

internal sealed class CaptureWorkingSetApplicationService
{
    private const string ProtocolIncompatibleMessage =
        "revit_capture_working_set requires bridge protocol 34.";

    private static readonly HashSet<string> AcceptedCapabilityErrors = new(StringComparer.Ordinal)
    {
        "CSHARP_QUERY_DISABLED",
        "INVALID_CSHARP_QUERY",
        "CSHARP_QUERY_API_UNSUPPORTED",
        "CSHARP_QUERY_POLICY_REJECTED",
        "CSHARP_QUERY_COMPILE_FAILED",
        "CSHARP_QUERY_COMPILER_FAILED",
        "CSHARP_QUERY_DOCUMENT_NOT_READY",
        "CSHARP_QUERY_BUDGET_EXCEEDED",
        "CSHARP_QUERY_EXECUTION_FAILED",
        "CSHARP_QUERY_INVALID_RESULT",
        "CSHARP_QUERY_RESULT_TOO_LARGE",
        WorkingSetCodes.NotBound,
        WorkingSetCodes.CaptureRepeated,
        WorkingSetCodes.MemberRejected,
        WorkingSetCodes.Capacity,
        WorkingSetCodes.NotFound,
        WorkingSetCodes.Expired,
        WorkingSetCodes.DocumentMismatch,
        WorkingSetCodes.Stale,
        BridgeErrorCodes.ProtocolIncompatible,
        CapabilityErrorCodes.ExecutionTimeout
    };

    private readonly IRevitInstanceDiscovery _discovery;
    private readonly IBridgeClientFactory _clients;
    private readonly ServerTimeouts _timeouts;
    private readonly WorkingSetSession _session;

    public CaptureWorkingSetApplicationService(
        IRevitInstanceDiscovery discovery,
        IBridgeClientFactory clients,
        ServerTimeouts timeouts,
        WorkingSetSession session)
    {
        _discovery = discovery;
        _clients = clients;
        _timeouts = timeouts;
        _session = session;
    }

    public async Task<CaptureWorkingSetOutcome> ExecuteAsync(
        string? instanceId,
        CaptureWorkingSetRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var discovered = await _discovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);
        var resolution = InstanceTargetResolver.ResolveForRunCSharpQuery(discovered, instanceId);
        if (resolution.Target is null)
        {
            return CaptureWorkingSetOutcome.Failure(resolution.ErrorCode!, resolution.ErrorMessage!, resolution.Candidates);
        }

        var registration = resolution.Target.Registration!;
        try
        {
            await using var client = await _clients
                .ConnectAsync(registration.PipeName, _timeouts.BootstrapTimeout, cancellationToken)
                .ConfigureAwait(false);
            var handshake = await client.HandshakeAsync(
                    new BridgeHandshakeRequest
                    {
                        ExpectedInstanceId = registration.InstanceId,
                        SupportedProtocolVersions = BridgeProtocol.SupportedVersions,
                        ClientName = "RevitMCP.Server",
                        ClientVersion = "0.1.0"
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            if (!string.Equals(handshake.InstanceId, registration.InstanceId, StringComparison.Ordinal))
            {
                return CaptureWorkingSetOutcome.Failure(McpToolErrorCodes.InstanceUnavailable, ToolErrorMessages.InstanceUnavailable);
            }

            if (!BridgeProtocol.SupportsWorkingSets(handshake.SelectedProtocolVersion))
            {
                return CaptureWorkingSetOutcome.Failure(BridgeErrorCodes.ProtocolIncompatible, ProtocolIncompatibleMessage);
            }

            var token = await _session.LeaseForAsync(
                registration.InstanceId,
                async openCancellation =>
                {
                    var opened = await client
                        .OpenWorkingSetSessionAsync(_timeouts.CapabilityTimeout, openCancellation)
                        .ConfigureAwait(false);
                    return opened.SessionToken;
                },
                cancellationToken).ConfigureAwait(false);
            if (token is null)
            {
                return CaptureWorkingSetOutcome.Failure(WorkingSetCodes.NotFound, WorkingSetCodes.NotFoundMessage);
            }

            var bridgeRequest = new CaptureWorkingSetRequest
            {
                DocumentId = request.DocumentId,
                Source = request.Source,
                SourceSetId = request.SourceSetId,
                SessionToken = token
            };
            try
            {
                var result = await client
                    .CaptureWorkingSetAsync(bridgeRequest, _timeouts.RunCSharpQueryTimeout, cancellationToken)
                    .ConfigureAwait(false);
                return CaptureWorkingSetOutcome.Success(result);
            }
            catch (BridgeException exception) when (exception.ErrorCode == WorkingSetCodes.SessionEnded)
            {
                await _session.NoteEndedAsync(registration.InstanceId, token, cancellationToken).ConfigureAwait(false);
                return CaptureWorkingSetOutcome.Failure(WorkingSetCodes.NotFound, WorkingSetCodes.NotFoundMessage);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (BridgeException exception) when (AcceptedCapabilityErrors.Contains(exception.ErrorCode))
        {
            var details = exception.ErrorCode.StartsWith("WORKING_SET_", StringComparison.Ordinal)
                ? WorkingSetSession.SanitizeDetails(exception.Details)
                : RunCSharpQueryErrorDetailsSanitizer.Sanitize(exception.Details);
            return CaptureWorkingSetOutcome.Failure(exception.ErrorCode, exception.Message, details: details);
        }
        catch (Exception exception) when (exception is BridgeException or IOException or TimeoutException or OperationCanceledException)
        {
            return CaptureWorkingSetOutcome.Failure(McpToolErrorCodes.InstanceUnavailable, ToolErrorMessages.InstanceUnavailable);
        }
    }
}
