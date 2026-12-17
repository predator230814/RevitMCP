using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Server;

internal sealed class WorkingSetOutcome<T> where T : class
{
    private WorkingSetOutcome()
    {
    }

    public T? Result { get; private init; }

    public string? ErrorCode { get; private init; }

    public string? ErrorMessage { get; private init; }

    public IReadOnlyList<InstanceCandidate>? Candidates { get; private init; }

    public JsonElement? Details { get; private init; }

    public bool IsSuccess => Result is not null;

    public static WorkingSetOutcome<T> Success(T result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new WorkingSetOutcome<T> { Result = result };
    }

    public static WorkingSetOutcome<T> Failure(
        string errorCode,
        string errorMessage,
        IReadOnlyList<InstanceCandidate>? candidates = null,
        JsonElement? details = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        return new WorkingSetOutcome<T>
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
    private enum Operation { Capture, Drop, Select }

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

    public Task<WorkingSetOutcome<CaptureWorkingSetResult>> ExecuteAsync(
        string? instanceId, CaptureWorkingSetRequest request, CancellationToken cancellationToken) =>
        ExecuteAsync(instanceId, Operation.Capture, (client, token) => client.CaptureWorkingSetAsync(
            new CaptureWorkingSetRequest
            {
                DocumentId = request.DocumentId,
                Source = request.Source,
                SourceSetId = request.SourceSetId,
                SessionToken = token
            }, _timeouts.RunCSharpQueryTimeout, cancellationToken), cancellationToken);

    public Task<WorkingSetOutcome<DropWorkingSetResult>> DropAsync(
        string? instanceId, string documentId, string setId, CancellationToken cancellationToken) =>
        ExecuteAsync(instanceId, Operation.Drop, (client, token) => client.DropWorkingSetAsync(
            new DropWorkingSetRequest { DocumentId = documentId, SetId = setId, SessionToken = token },
            _timeouts.CapabilityTimeout, cancellationToken), cancellationToken);

    public Task<WorkingSetOutcome<UiInteractResult>> SelectAsync(
        string? instanceId, string documentId, string setId, CancellationToken cancellationToken) =>
        ExecuteAsync(instanceId, Operation.Select, (client, token) => client.SelectWorkingSetAsync(
            new SelectWorkingSetRequest { DocumentId = documentId, SetId = setId, SessionToken = token },
            _timeouts.CapabilityTimeout, cancellationToken), cancellationToken);

    private async Task<WorkingSetOutcome<T>> ExecuteAsync<T>(
        string? instanceId, Operation operation, Func<IRevitBridgeClient, string, Task<T>> invoke,
        CancellationToken cancellationToken) where T : class
    {
        var discovered = await _discovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);
        var resolution = operation switch
        {
            Operation.Select => InstanceTargetResolver.ResolveForSelectWorkingSet(discovered, instanceId),
            Operation.Drop => InstanceTargetResolver.ResolveForDropWorkingSet(discovered, instanceId),
            _ => InstanceTargetResolver.ResolveForRunCSharpQuery(discovered, instanceId)
        };
        if (resolution.Target is null)
        {
            return WorkingSetOutcome<T>.Failure(resolution.ErrorCode!, resolution.ErrorMessage!, resolution.Candidates);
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
                return WorkingSetOutcome<T>.Failure(McpToolErrorCodes.InstanceUnavailable, ToolErrorMessages.InstanceUnavailable);
            }

            var version = handshake.SelectedProtocolVersion;
            var supported = operation switch
            {
                Operation.Select => BridgeProtocol.SupportsWorkingSetSelect(version),
                Operation.Drop => BridgeProtocol.SupportsWorkingSetDrop(version),
                _ => BridgeProtocol.SupportsWorkingSets(version)
            };
            if (!supported)
            {
                var message = operation switch
                {
                    Operation.Select => "Select requires bridge protocol 36.",
                    Operation.Drop => "Drop requires bridge protocol 35.",
                    _ => ProtocolIncompatibleMessage
                };
                return WorkingSetOutcome<T>.Failure(BridgeErrorCodes.ProtocolIncompatible, message);
            }

            var token = operation != Operation.Capture ? await _session.ExistingLeaseAsync(registration.InstanceId, cancellationToken).ConfigureAwait(false)
                : await _session.LeaseForAsync(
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
                return WorkingSetOutcome<T>.Failure(WorkingSetCodes.NotFound, WorkingSetCodes.NotFoundMessage);
            }

            try
            {
                var result = await invoke(client, token).ConfigureAwait(false);
                return WorkingSetOutcome<T>.Success(result);
            }
            catch (BridgeException exception) when (exception.ErrorCode == WorkingSetCodes.SessionEnded)
            {
                await _session.NoteEndedAsync(registration.InstanceId, token, cancellationToken).ConfigureAwait(false);
                return WorkingSetOutcome<T>.Failure(WorkingSetCodes.NotFound, WorkingSetCodes.NotFoundMessage);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (BridgeException exception) when (operation == Operation.Select && UiInteractApplicationService.IsInteractionError(exception.ErrorCode))
        {
            // The working-set endpoint only returns aggregate evidence across this boundary.
            var details = exception.Details is { ValueKind: JsonValueKind.Object } fields
                ? JsonSerializer.SerializeToElement(fields.EnumerateObject()
                    .Where(p => (p.Name is "requested_count" or "max_element_refs" or "requested_unique_count" or "unresolved_count"
                            or "expected_selected_count" or "observed_selected_count" or "expected_linked_selected_count" or "observed_linked_selected_count"
                            && p.Value.ValueKind == JsonValueKind.Number) ||
                        (p.Name == "previous_selection_restored" && p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False))
                    .ToDictionary(p => p.Name, p => p.Value))
                : (JsonElement?)null;
            return WorkingSetOutcome<T>.Failure(exception.ErrorCode, exception.Message, details: details);
        }
        catch (BridgeException exception) when (AcceptedCapabilityErrors.Contains(exception.ErrorCode))
        {
            var details = exception.ErrorCode.StartsWith("WORKING_SET_", StringComparison.Ordinal)
                ? WorkingSetSession.SanitizeDetails(exception.Details)
                : RunCSharpQueryErrorDetailsSanitizer.Sanitize(exception.Details);
            return WorkingSetOutcome<T>.Failure(exception.ErrorCode, exception.Message, details: details);
        }
        catch (Exception exception) when (exception is BridgeException or IOException or TimeoutException or OperationCanceledException)
        {
            return WorkingSetOutcome<T>.Failure(McpToolErrorCodes.InstanceUnavailable, ToolErrorMessages.InstanceUnavailable);
        }
    }
}
