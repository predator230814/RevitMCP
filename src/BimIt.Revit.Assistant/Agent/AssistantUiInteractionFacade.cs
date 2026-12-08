using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Assistant;

/// <summary>
/// Explicit trusted admission of CAP-0022 transient UI interaction. It is neither a read (the read policy requires
/// readOnlyHint true and refuses it) nor a write (no preview, approval, or intent exists for it). Exactly one Server
/// tool qualifies, and only with the annotations and arguments CAP-0022 publishes. Anything else fails closed.
/// </summary>
internal static class AssistantUiInteractionPolicy
{
    public const string Name = "revit_ui_interact";

    public const string ActionArgument = "action";

    public const string RefsArgument = "element_refs";

    /// <summary>ADR-0032: whole elements of loaded links, never mixed into <see cref="RefsArgument"/>. Select only.</summary>
    public const string LinkedRefsArgument = "linked_element_refs";

    public static bool TryCreate(AssistantMcpToolDescriptor descriptor, out AssistantReadTool? tool, out string reason)
    {
        tool = null;
        if (descriptor is null || descriptor.Name != Name)
        {
            reason = "name";
            return false;
        }

        if (AssistantTools.IsTrustedWriteTool(descriptor.Name))
        {
            reason = "trusted_write";
            return false;
        }

        // CAP-0022: changes Revit UI state (so not read-only), never persists a model change (so not destructive),
        // and stays local (so not open-world). Every hint must be explicit; a missing hint is not trusted.
        if (descriptor.ReadOnlyHint != false || descriptor.DestructiveHint != false || descriptor.OpenWorldHint != false)
        {
            reason = "metadata";
            return false;
        }

        if (!AssistantReadToolPolicy.TryProviderSchema(descriptor.InputSchema, out var schema, out var properties, out var hasDocument, out var requiresDocument, out reason))
        {
            return false;
        }

        // Exactly the published shapes. {action, element_refs} is the protocol-31 contract. ADR-0032 adds the separate
        // linked_element_refs list. Any other argument set fails closed.
        var legacyShape = properties.Count == 2;
        var linkedShape = properties.Count == 3 && properties.Contains(LinkedRefsArgument);
        if (!hasDocument
            || requiresDocument
            || !(legacyShape || linkedShape)
            || !properties.Contains(ActionArgument)
            || !properties.Contains(RefsArgument))
        {
            reason = "arguments";
            return false;
        }

        var description = AssistantSafeText.Clean(descriptor.Description, 2_000);
        if (string.IsNullOrWhiteSpace(description))
        {
            reason = "description";
            return false;
        }

        tool = new AssistantReadTool(descriptor.Name, description, schema, properties, hasDocument, requiresDocument);
        reason = "";
        return true;
    }
}

/// <summary>
/// The model-facing surface of <c>revit_ui_interact</c>. BIM-IT injects the exact <c>instance_id</c>. For select and
/// focus it injects the document the conversation's analysis results came from (<see cref="AssistantDocumentBinding"/>),
/// not the document that is active now, so the add-in refuses references that would otherwise be rebound to another
/// document. clear_selection carries no references and uses the active document read fresh for the call.
/// </summary>
internal sealed class AssistantUiInteractionFacade
{
    private readonly IAssistantToolSession _session;
    private readonly string _instanceId;
    private readonly AssistantDocumentBinding _binding;
    private readonly AssistantActivityBus? _activity;
    private readonly AssistantTurnCallLog? _calls;
    private readonly Dictionary<string, AssistantReadTool> _tools = new(StringComparer.Ordinal);
    private readonly object _usedLock = new();
    private readonly List<string> _used = [];

    public AssistantUiInteractionFacade(
        IAssistantToolSession session,
        string instanceId,
        IReadOnlyList<AssistantMcpToolDescriptor>? descriptors,
        AssistantDocumentBinding binding,
        AssistantActivityBus? activity = null,
        AssistantTurnCallLog? calls = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _binding = binding ?? throw new ArgumentNullException(nameof(binding));
        _activity = activity;
        _calls = calls;
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("An exact instance_id is required.", nameof(instanceId));
        }

        _instanceId = instanceId;
        foreach (var descriptor in descriptors ?? [])
        {
            if (AssistantUiInteractionPolicy.TryCreate(descriptor, out var tool, out _))
            {
                _tools[tool!.Name] = tool;
            }
        }
    }

    public IReadOnlyList<AssistantReadTool> Tools => _tools.Values.OrderBy(tool => tool.Name, StringComparer.Ordinal).ToArray();

    public bool IsExposed(string? name) => name is not null && _tools.ContainsKey(name);

    public IReadOnlyList<string> ConsumeUsedTools()
    {
        lock (_usedLock)
        {
            var copy = _used.ToArray();
            _used.Clear();
            return copy;
        }
    }

    public async Task<IReadOnlyDictionary<string, object?>> InvokeAsync(
        string name,
        IReadOnlyDictionary<string, object?>? arguments,
        CancellationToken cancellationToken)
    {
        if (AssistantTools.IsTrustedWriteTool(name) || !_tools.TryGetValue(name, out var tool))
        {
            return Fail("tool_not_allowed", "That tool is not available to BIM-IT Assistant.");
        }

        Record(name);
        var started = Stopwatch.GetTimestamp();
        try
        {
            return await InvokeRecordedAsync(name, tool, arguments, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _calls?.Record(name, arguments, Stopwatch.GetElapsedTime(started));
        }
    }

    private async Task<IReadOnlyDictionary<string, object?>> InvokeRecordedAsync(
        string name,
        AssistantReadTool tool,
        IReadOnlyDictionary<string, object?>? arguments,
        CancellationToken cancellationToken)
    {
        var call = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [AssistantReadToolPolicy.InstanceArgument] = _instanceId,
        };
        foreach (var (key, value) in arguments ?? new Dictionary<string, object?>())
        {
            if (key is AssistantReadToolPolicy.InstanceArgument or AssistantReadToolPolicy.DocumentArgument)
            {
                return Fail(
                    "argument_not_allowed",
                    "BIM-IT supplies instance_id and document_id for the current Revit session. Call the tool again without them.");
            }

            if (!tool.Properties.Contains(key))
            {
                return Fail("invalid_arguments", "The argument '" + AssistantSafeText.Clean(key, 64) + "' is not part of " + name + ".");
            }

            call[key] = value;
        }

        var action = ActionOf(call);
        if (call.ContainsKey(AssistantUiInteractionPolicy.LinkedRefsArgument) && action != UiInteractActions.Select)
        {
            return Fail(
                "invalid_arguments",
                "linked_element_refs is accepted by select only. focus takes element_refs of host elements. Nothing was changed.");
        }

        if (action is UiInteractActions.Select or UiInteractActions.Focus)
        {
            if (_binding.IsAmbiguous)
            {
                // Reads in two documents happened in this conversation. A Revit UniqueId is not guaranteed unique
                // across documents or copies of one project, so the refs cannot be attributed to one document.
                return Fail(
                    "source_document_ambiguous",
                    "This conversation has read more than one Revit document, so BIM-IT cannot tell which document these element_refs came from. Nothing was changed. Start a new chat in the document you want, find the elements again, then select or zoom.");
            }

            var source = _binding.SourceDocumentId;
            if (source is null)
            {
                return Fail(
                    "no_source_document",
                    "No earlier Revit result in this conversation says which document these element_refs came from, so nothing was changed. Find the elements with a revit_* read first, then use the element_refs it returned.");
            }

            call[AssistantReadToolPolicy.DocumentArgument] = source;
        }
        else if (action == UiInteractActions.ClearSelection)
        {
            var context = await _session.CallAsync(
                AssistantTools.GetContext,
                new Dictionary<string, object?> { [AssistantReadToolPolicy.InstanceArgument] = _instanceId },
                cancellationToken).ConfigureAwait(false);
            if (context.IsError)
            {
                return Fail(context);
            }

            if (!AssistantWorkflows.TryReadContext(context.Structured, out var documentPresent, out _, out var documentId))
            {
                return Fail("malformed", "The current Revit context could not be read.");
            }

            if (!documentPresent || documentId is null)
            {
                return Fail(CapabilityErrorCodes.NoActiveDocument, "No active Revit document is open, so the selection was not changed.");
            }

            call[AssistantReadToolPolicy.DocumentArgument] = documentId;
        }

        _activity?.Report(AssistantActivityLabels.McpRead(name, tool.Description, AssistantActivityState.Started));
        var result = await _session.CallAsync(name, call, cancellationToken).ConfigureAwait(false);
        if (result.IsError)
        {
            return Fail(result);
        }

        _activity?.Report(AssistantActivityLabels.McpRead(name, tool.Description, AssistantActivityState.Completed));
        if (result.Structured is not { ValueKind: JsonValueKind.Object } structured)
        {
            return Fail("malformed", "The " + name + " result could not be read.");
        }

        return new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["result"] = JsonNode.Parse(structured.GetRawText()),
        };
    }

    private static string? ActionOf(IReadOnlyDictionary<string, object?> call)
    {
        if (!call.TryGetValue(AssistantUiInteractionPolicy.ActionArgument, out var value))
        {
            return null;
        }

        return value switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            _ => null,
        };
    }

    private void Record(string name)
    {
        lock (_usedLock)
        {
            if (!_used.Contains(name, StringComparer.Ordinal))
            {
                _used.Add(name);
            }
        }
    }

    private static IReadOnlyDictionary<string, object?> Fail(AssistantToolCall call)
    {
        var code = string.IsNullOrWhiteSpace(call.ErrorCode) ? "mcp_error" : call.ErrorCode;
        var message = code == CapabilityErrorCodes.DocumentContextChanged
            ? "Those elements were found in a different Revit document than the one active now. Nothing was changed. Ask the person to return to that document, or find the elements again in the active document."
            : string.IsNullOrWhiteSpace(call.ErrorMessage) ? "The MCP tool returned an error." : call.ErrorMessage;
        var failed = new Dictionary<string, object?>(Fail(code, message), StringComparer.Ordinal);
        if (call.Details is { ValueKind: JsonValueKind.Object } details)
        {
            failed["details"] = JsonNode.Parse(details.GetRawText());
        }

        return failed;
    }

    private static IReadOnlyDictionary<string, object?> Fail(string code, string message)
    {
        return new Dictionary<string, object?>
        {
            ["ok"] = false,
            ["code"] = code,
            ["message"] = AssistantSafeText.Clean(message, 1_000),
        };
    }
}
