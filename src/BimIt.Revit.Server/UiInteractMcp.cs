using System.Globalization;
using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BimIt.Revit.Server;

/// <summary>CAP-0022 <c>revit_ui_interact</c>: transient Revit UI interaction, not a read and not a model write.</summary>
internal static class UiInteractToolMetadata
{
    public const string Name = "revit_ui_interact";

    public const string Title = "Interact with the Revit UI (select, clear selection, focus)";

    public const string Description =
        "Changes what the person sees in Revit without changing the model. action select replaces the current Revit selection with exactly the given element_refs. action clear_selection empties the selection. action focus zooms the active view to the given elements that it actually shows (not hidden, not outside the crop region); it never opens or switches to another view and does not change the selection. focused_count is what was observed inside the viewport after the zoom. "
        + "Pass element_refs exactly as an earlier result returned them, with the document_id of that result; that document must still be the active one. Every element_ref must resolve to a host element of that document or nothing changes: there is never a partial selection. Stale, deleted, linked-model, and element-type references return UI_INTERACTION_TARGETS_UNRESOLVED with each reason. "
        + "To select whole elements that live inside a loaded Revit link, pass linked_element_refs (select only), exactly as returned by revit_get_selection with include_linked or by a linked read; never put them in element_refs and never invent one from a UniqueId. element_refs and linked_element_refs can be combined in one select to build a mixed selection. A linked reference names the exact link instance, so two instances of the same link are never confused; a replaced, re-saved, unloaded or removed link, a deleted linked element, and a link instance or element type are refused with a precise reason and nothing changes. focus accepts host element_refs only. Linked faces and edges cannot be selected. "
        + "At most 2000 element_refs plus linked_element_refs per call. A larger request returns UI_INTERACTION_TOO_MANY_TARGETS and is never truncated. Duplicates are ignored and counted. "
        + "The result reports requested_count, unique_count, duplicate_count, previous_selected_count, and selected_count read back from Revit; for focus also focused_count, not_visible_count, and outcome focused, partially_focused, or not_visible_in_active_view. "
        + "This opens no transaction, adds no Undo entry, and is not saved with the model. It does not approve or apply anything. If the analysis that produced the element_refs was truncated, only those returned elements can be selected: say how many matched in total.";
}

internal static class UiInteractJsonSchemas
{
    public static JsonElement Input { get; } = Parse(
        $$"""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["action"],
          "properties": {
            "instance_id": { "type": ["string", "null"] },
            "document_id": { "type": ["string", "null"] },
            "action": { "type": "string", "enum": ["select", "clear_selection", "focus"] },
            "element_refs": {
              "type": "array",
              "minItems": 1,
              "maxItems": {{UiInteractBounds.MaxElementRefs}},
              "items": { "type": "string", "minLength": 1, "maxLength": {{UiInteractBounds.MaxElementRefLength}} }
            },
            "linked_element_refs": {
              "type": "array",
              "minItems": 1,
              "maxItems": {{UiInteractBounds.MaxElementRefs}},
              "items": { "type": "string", "minLength": 1, "maxLength": {{UiInteractBounds.MaxElementRefLength}} }
            }
          }
        }
        """);

    public static JsonElement Output { get; } = Parse(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "required": [
            "context", "action", "outcome", "requested_count", "unique_count", "duplicate_count",
            "previous_selected_count", "selected_count", "document_changed"
          ],
          "properties": {
            "context": {
              "type": "object",
              "additionalProperties": false,
              "required": ["instance_id", "document_id"],
              "properties": {
                "instance_id": { "type": "string" },
                "document_id": { "type": "string" }
              }
            },
            "action": { "type": "string", "enum": ["select", "clear_selection", "focus"] },
            "outcome": {
              "type": "string",
              "enum": ["selected", "cleared", "focused", "partially_focused", "not_visible_in_active_view"]
            },
            "requested_count": { "type": "integer", "minimum": 0 },
            "unique_count": { "type": "integer", "minimum": 0 },
            "duplicate_count": { "type": "integer", "minimum": 0 },
            "previous_selected_count": { "type": "integer", "minimum": 0 },
            "selected_count": { "type": "integer", "minimum": 0 },
            "focused_count": { "type": "integer", "minimum": 0 },
            "not_visible_count": { "type": "integer", "minimum": 0 },
            "active_view_ref": { "type": "string" },
            "linked_unique_count": { "type": "integer", "minimum": 0 },
            "linked_selected_count": { "type": "integer", "minimum": 0 },
            "previous_linked_selected_count": { "type": "integer", "minimum": 0 },
            "document_changed": { "type": "boolean" }
          }
        }
        """);

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}

internal sealed class UiInteractMcpTools
{
    private readonly UiInteractApplicationService _application;

    public UiInteractMcpTools(UiInteractApplicationService application)
    {
        _application = application;
    }

    public async Task<CallToolResult> InteractAsync(
        McpServer server,
        string? action,
        string? instance_id = null,
        string? document_id = null,
        string[]? element_refs = null,
        string[]? linked_element_refs = null,
        CancellationToken cancellationToken = default)
    {
        var outcome = await _application.ExecuteAsync(
            instance_id,
            new UiInteractRequest
            {
                Action = action,
                DocumentId = document_id,
                ElementRefs = element_refs,
                LinkedElementRefs = linked_element_refs
            },
            cancellationToken).ConfigureAwait(false);
        return outcome.IsSuccess
            ? McpCallResultFactory.Success(outcome.Result!, server.NegotiatedProtocolVersion)
            : McpCallResultFactory.Error(outcome.ErrorCode!, outcome.ErrorMessage!, outcome.Candidates, outcome.Details);
    }
}

internal static class UiInteractToolRegistration
{
    public static IMcpServerBuilder WithUiInteractTool(this IMcpServerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<McpServerTool>(Create);
        return builder;
    }

    public static McpServerTool Create(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return Create(services.GetRequiredService<UiInteractMcpTools>(), services);
    }

    public static McpServerTool Create(UiInteractMcpTools tools, IServiceProvider? services = null)
    {
        ArgumentNullException.ThrowIfNull(tools);
        var tool = McpServerTool.Create(
            tools.InteractAsync,
            new McpServerToolCreateOptions
            {
                Name = UiInteractToolMetadata.Name,
                Title = UiInteractToolMetadata.Title,
                Description = UiInteractToolMetadata.Description,
                // Not read-only: the Revit UI state (selection, zoom) changes. Not destructive and not a model write:
                // no transaction, no Undo entry, nothing persisted (CAP-0022, ADR-0031). The same request leaves the
                // same selection, so it is idempotent. It reaches only the local Revit session.
                ReadOnly = false,
                Destructive = false,
                Idempotent = true,
                OpenWorld = false,
                UseStructuredContent = true,
                OutputSchema = UiInteractJsonSchemas.Output,
                SerializerOptions = McpJson.Options,
                Services = services
            });
        tool.ProtocolTool.InputSchema = UiInteractJsonSchemas.Input;
        return UiInteractBoundGuard.Wrap(StrictInputMcpServerTool.Wrap(tool));
    }
}

/// <summary>
/// Runs before strict schema validation so an oversized request gets the explicit CAP-0022 bound error with counts,
/// instead of a generic INVALID_REQUEST. Nothing is truncated.
/// </summary>
internal sealed class UiInteractBoundGuard : DelegatingMcpServerTool
{
    private UiInteractBoundGuard(McpServerTool innerTool)
        : base(innerTool)
    {
    }

    public static McpServerTool Wrap(McpServerTool innerTool)
    {
        ArgumentNullException.ThrowIfNull(innerTool);
        return new UiInteractBoundGuard(innerTool);
    }

    public override ValueTask<CallToolResult> InvokeAsync(
        RequestContext<CallToolRequestParams> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Params?.Arguments is { } arguments)
        {
            var total = ArrayLength(arguments, "element_refs") + ArrayLength(arguments, "linked_element_refs");
            if (total > UiInteractBounds.MaxElementRefs)
            {
                return ValueTask.FromResult(McpCallResultFactory.Error(
                    CapabilityErrorCodes.UiInteractionTooManyTargets,
                    TooMany(total),
                    details: JsonSerializer.SerializeToElement(new Dictionary<string, int>
                    {
                        ["requested_count"] = total,
                        ["max_element_refs"] = UiInteractBounds.MaxElementRefs
                    })));
            }
        }

        return base.InvokeAsync(request, cancellationToken);
    }

    private static int ArrayLength(IDictionary<string, JsonElement> arguments, string name)
    {
        return arguments.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.GetArrayLength()
            : 0;
    }

    internal static string TooMany(int actual)
    {
        return "The request has "
            + actual.ToString(CultureInfo.InvariantCulture)
            + " element_refs and linked_element_refs. The maximum is "
            + UiInteractBounds.MaxElementRefs.ToString(CultureInfo.InvariantCulture)
            + ". Nothing was changed. Narrow the request; it is never truncated.";
    }
}

internal sealed class UiInteractApplicationService
{
    private static readonly HashSet<string> AcceptedCapabilityErrors = new(StringComparer.Ordinal)
    {
        CapabilityErrorCodes.NoActiveDocument,
        CapabilityErrorCodes.DocumentContextChanged,
        CapabilityErrorCodes.InvalidUiInteraction,
        CapabilityErrorCodes.UiInteractionTooManyTargets,
        CapabilityErrorCodes.UiInteractionTargetsUnresolved,
        CapabilityErrorCodes.UiInteractionUnverified,
        CapabilityErrorCodes.UiInteractionViewUnsupported,
        CapabilityErrorCodes.ExecutionTimeout,
        CapabilityErrorCodes.ExecutionFailed,
        BridgeErrorCodes.ProtocolIncompatible
    };

    internal static bool IsInteractionError(string code) => AcceptedCapabilityErrors.Contains(code);

    public const string ProtocolRequiredMessage =
        "revit_ui_interact requires bridge protocol 31. The connected Revit add-in is older. Nothing was changed.";

    public const string LinkedProtocolRequiredMessage =
        "linked_element_refs requires bridge protocol 32. The connected Revit add-in is older. Nothing was changed.";

    private readonly IRevitInstanceDiscovery _discovery;
    private readonly IBridgeClientFactory _clients;
    private readonly ServerTimeouts _timeouts;

    public UiInteractApplicationService(IRevitInstanceDiscovery discovery, IBridgeClientFactory clients, ServerTimeouts timeouts)
    {
        _discovery = discovery;
        _clients = clients;
        _timeouts = timeouts;
    }

    public async Task<UiInteractOutcome> ExecuteAsync(string? instanceId, UiInteractRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var discovered = await _discovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);
        var resolution = InstanceTargetResolver.ResolveForUiInteract(discovered, instanceId);
        if (resolution.Target is null)
        {
            return UiInteractOutcome.Failure(resolution.ErrorCode!, resolution.ErrorMessage!, resolution.Candidates);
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
                return UiInteractOutcome.Failure(McpToolErrorCodes.InstanceUnavailable, ToolErrorMessages.InstanceUnavailable);
            }

            if (!BridgeProtocol.SupportsUiInteract(handshake.SelectedProtocolVersion))
            {
                return UiInteractOutcome.Failure(BridgeErrorCodes.ProtocolIncompatible, ProtocolRequiredMessage);
            }

            if (request.LinkedElementRefs is not null && !BridgeProtocol.SupportsLinkedSelection(handshake.SelectedProtocolVersion))
            {
                return UiInteractOutcome.Failure(BridgeErrorCodes.ProtocolIncompatible, LinkedProtocolRequiredMessage);
            }

            var result = await client.UiInteractAsync(request, _timeouts.CapabilityTimeout, cancellationToken).ConfigureAwait(false);
            return UiInteractOutcome.Success(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (BridgeException exception) when (AcceptedCapabilityErrors.Contains(exception.ErrorCode))
        {
            return UiInteractOutcome.Failure(exception.ErrorCode, exception.Message, details: exception.Details);
        }
        catch (Exception exception) when (exception is BridgeException or IOException or TimeoutException or OperationCanceledException)
        {
            return UiInteractOutcome.Failure(McpToolErrorCodes.InstanceUnavailable, ToolErrorMessages.InstanceUnavailable);
        }
    }
}

internal sealed class UiInteractOutcome
{
    private UiInteractOutcome()
    {
    }

    public UiInteractResult? Result { get; private init; }

    public string? ErrorCode { get; private init; }

    public string? ErrorMessage { get; private init; }

    public IReadOnlyList<InstanceCandidate>? Candidates { get; private init; }

    public JsonElement? Details { get; private init; }

    public bool IsSuccess => Result is not null;

    public static UiInteractOutcome Success(UiInteractResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new UiInteractOutcome { Result = result };
    }

    public static UiInteractOutcome Failure(
        string errorCode,
        string errorMessage,
        IReadOnlyList<InstanceCandidate>? candidates = null,
        JsonElement? details = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        return new UiInteractOutcome
        {
            ErrorCode = errorCode,
            ErrorMessage = errorMessage,
            Candidates = candidates,
            Details = details
        };
    }
}
