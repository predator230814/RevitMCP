using System.Diagnostics;
using System.Text.Json;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Assistant;

/// <summary>
/// Dedicated admission for working-set capture, explicit drop and transient selection.
/// </summary>
internal static class AssistantWorkingSetPolicy
{
    public const string Name = "revit_capture_working_set";

    public const string DropName = "revit_drop_working_set";

    public const string SelectName = "revit_select_working_set";

    public const string SourceArgument = "source";

    public const string SourceSetArgument = "source_set_id";

    public static bool TryCreate(AssistantMcpToolDescriptor descriptor, out AssistantReadTool? tool, out string reason)
    {
        tool = null;
        if (descriptor is null || descriptor.Name is not (Name or DropName or SelectName))
        {
            reason = "name";
            return false;
        }

        var drop = descriptor.Name == DropName;
        var targetsSet = descriptor.Name is DropName or SelectName;
        if (descriptor.ReadOnlyHint != false
            || descriptor.DestructiveHint != drop
            || descriptor.IdempotentHint != targetsSet
            || descriptor.OpenWorldHint != false)
        {
            reason = "metadata";
            return false;
        }

        if (!AssistantReadToolPolicy.TryProviderSchema(descriptor.InputSchema, out var schema, out var properties, out var hasDocument, out _, out reason))
        {
            return false;
        }

        var sourceOnly = properties.Count == 1 && properties.Contains(SourceArgument);
        var withSourceSet = properties.Count == 2
            && properties.Contains(SourceArgument)
            && properties.Contains(SourceSetArgument);
        if (!hasDocument || (targetsSet ? !JsonElement.DeepEquals(descriptor.InputSchema, DropWorkingSetSchema.Input) : !(sourceOnly || withSourceSet)))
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

        tool = new AssistantReadTool(descriptor.Name, description, schema, properties, hasDocument, false);
        reason = "";
        return true;
    }
}

/// <summary>
/// Model-facing capture. BIM-IT injects <c>instance_id</c> and the conversation document, the same single-document
/// rule select uses. The model cannot pass <c>session_token</c>.
/// </summary>
internal sealed class AssistantWorkingSetFacade
{
    private readonly IAssistantToolSession _session;
    private readonly string _instanceId;
    private readonly AssistantDocumentBinding _binding;
    private readonly AssistantActivityBus? _activity;
    private readonly AssistantTurnCallLog? _calls;
    private readonly Dictionary<string, AssistantReadTool> _tools = new(StringComparer.Ordinal);
    private readonly object _usedLock = new();
    private readonly List<string> _used = [];

    public AssistantWorkingSetFacade(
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
            if (AssistantWorkingSetPolicy.TryCreate(descriptor, out var tool, out _))
            {
                _tools[tool!.Name] = tool;
            }
        }
    }

    public IReadOnlyList<AssistantReadTool> Tools => _tools.Values.OrderBy(tool => tool.Name, StringComparer.Ordinal).ToArray();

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
        if (!_tools.TryGetValue(name, out var tool))
        {
            return Fail("tool_not_allowed", "That tool is not available to BIM-IT Assistant.");
        }

        lock (_usedLock)
        {
            _used.Add(name);
        }

        var started = Stopwatch.GetTimestamp();
        try
        {
            var call = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                [AssistantReadToolPolicy.InstanceArgument] = _instanceId,
            };
            foreach (var (key, value) in arguments ?? new Dictionary<string, object?>())
            {
                if (key is AssistantReadToolPolicy.InstanceArgument or AssistantReadToolPolicy.DocumentArgument or "session_token")
                {
                    return Fail("argument_not_allowed", "BIM-IT supplies instance_id and document_id. The session token is not a model argument.");
                }

                if (!tool.Properties.Contains(key))
                {
                    return Fail("invalid_arguments", "The argument '" + AssistantSafeText.Clean(key, 64) + "' is not part of " + name + ".");
                }

                call[key] = value;
            }

            var required = name is AssistantWorkingSetPolicy.DropName or AssistantWorkingSetPolicy.SelectName ? "set_id" : AssistantWorkingSetPolicy.SourceArgument;
            if (!call.ContainsKey(required))
            {
                return Fail("invalid_arguments", required + " is required.");
            }

            if (_binding.IsAmbiguous)
            {
                return Fail(
                    "source_document_ambiguous",
                    "This conversation has read more than one Revit document, so BIM-IT cannot tell which document this working set belongs to. Nothing was stored.");
            }

            if (_binding.SourceDocumentId is null)
            {
                return Fail(
                    "no_source_document",
                    "No earlier Revit result in this conversation says which document to use, so nothing was stored.");
            }

            call[AssistantReadToolPolicy.DocumentArgument] = _binding.SourceDocumentId;
            _activity?.Report(AssistantActivityLabels.McpRead(name, tool.Description, AssistantActivityState.Started));
            var result = await _session.CallAsync(name, call, cancellationToken).ConfigureAwait(false);
            if (result.IsError)
            {
                return Fail(result.ErrorCode ?? "tool_failed", result.ErrorMessage ?? "The working set was not stored.");
            }

            return new Dictionary<string, object?>
            {
                ["is_error"] = false,
                ["structured"] = result.Structured,
            };
        }
        finally
        {
            _calls?.Record(name, arguments, Stopwatch.GetElapsedTime(started));
        }
    }

    private static Dictionary<string, object?> Fail(string code, string message)
    {
        return new Dictionary<string, object?>
        {
            ["is_error"] = true,
            ["error_code"] = code,
            ["error_message"] = message,
        };
    }
}
