using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Assistant;

/// <summary>
/// Assistant surface for controlled generated C# write. Separate from <see cref="AssistantMcpReadFacade"/>.
/// The model may see preview only. Apply remains a Server/MCP tool and is not model-controlled.
/// BIM-IT injects the Revit session. The model cannot approve itself.
/// </summary>
internal static class AssistantGeneratedCSharpWritePolicy
{
    public const string Preview = "revit_preview_csharp_write";

    public const string Apply = "revit_apply_csharp_write";

    public static bool TryCreate(AssistantMcpToolDescriptor descriptor, out AssistantReadTool? tool, out string reason)
    {
        tool = null;
        var name = descriptor?.Name ?? "";
        if (descriptor is null || name is not (Preview or Apply))
        {
            reason = "name";
            return false;
        }

        if (descriptor.ReadOnlyHint == true || descriptor.OpenWorldHint != false)
        {
            reason = "metadata";
            return false;
        }

        // Preview rolls back; apply can create/modify/delete and must be annotated Destructive.
        if (name == Preview && descriptor.DestructiveHint == true)
        {
            reason = "metadata";
            return false;
        }

        if (name == Apply && descriptor.DestructiveHint != true)
        {
            reason = "metadata";
            return false;
        }

        if (!AssistantReadToolPolicy.TryProviderSchema(descriptor.InputSchema, out var schema, out var properties, out var hasDocument, out var requiresDocument, out reason))
        {
            return false;
        }

        if (!hasDocument || !requiresDocument || !ModelArguments(name, properties))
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

        tool = new AssistantReadTool(name, description, schema, properties, hasDocument, requiresDocument);
        reason = "";
        return true;
    }

    private static bool ModelArguments(string name, IReadOnlySet<string> properties)
    {
        return name switch
        {
            Preview => properties.Count == 1 && properties.Contains("source"),
            Apply => properties.Count == 1 && properties.Contains("intent_ref"),
            _ => false,
        };
    }
}

internal sealed class AssistantGeneratedCSharpWriteFacade
{
    private readonly IAssistantToolSession _session;
    private readonly string _instanceId;
    private readonly AssistantActivityBus? _activity;
    private readonly AssistantTurnCallLog? _calls;
    private readonly AssistantDiscoveryBudget? _budget;
    private readonly Dictionary<string, AssistantReadTool> _tools = new(StringComparer.Ordinal);
    private readonly object _usedLock = new();
    private readonly List<string> _used = [];

    public AssistantGeneratedCSharpWriteFacade(
        IAssistantToolSession session,
        string instanceId,
        IReadOnlyList<AssistantMcpToolDescriptor>? descriptors,
        AssistantActivityBus? activity = null,
        AssistantTurnCallLog? calls = null,
        AssistantDiscoveryBudget? budget = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _activity = activity;
        _calls = calls;
        _budget = budget;
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("An exact instance_id is required.", nameof(instanceId));
        }

        _instanceId = instanceId;
        foreach (var descriptor in descriptors ?? [])
        {
            if (AssistantGeneratedCSharpWritePolicy.TryCreate(descriptor, out var tool, out _)
                && tool!.Name == AssistantGeneratedCSharpWritePolicy.Preview)
            {
                // Model-visible surface is preview only. Apply stays on the Server for non-Assistant clients
                // and for Revit-local Approve→apply; it is never offered to the model here.
                _tools[tool.Name] = tool;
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

        if (_budget is not null && !_budget.TryAdmitWrite(name, out var budgetCode, out var budgetMessage))
        {
            return Fail(budgetCode, budgetMessage);
        }

        Record(name);
        var started = Stopwatch.GetTimestamp();
        try
        {
        var result = await InvokeRecordedAsync(name, tool, arguments, cancellationToken).ConfigureAwait(false);
        if (name == AssistantGeneratedCSharpWritePolicy.Preview)
        {
            var outcome = ClassifyPreview(result, out var failure);
            _budget?.RecordPreviewOutcome(outcome, failure);
            if (outcome != PreviewOutcome.Succeeded)
            {
                var repair = outcome == PreviewOutcome.Repairable && (_budget?.CanRepair ?? true);
                return WithNext(result, repair ? NextRepair : NextStop);
            }

            return ProjectPreviewForAssistant(result);
        }

        return result;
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
            return Fail(CapabilityErrorCodes.NoActiveDocument, "No active Revit document is open, so " + name + " was not called.");
        }

        call[AssistantReadToolPolicy.DocumentArgument] = documentId;
        _activity?.Report(AssistantActivityLabels.McpRead(name, tool.Description, AssistantActivityState.Started));
        var result = await _session.CallAsync(name, call, cancellationToken).ConfigureAwait(false);
        if (result.IsError)
        {
            return Fail(result);
        }

        _activity?.Report(AssistantActivityLabels.McpRead(name, tool.Description, AssistantActivityState.Completed));
        if (result.Structured is not { ValueKind: JsonValueKind.Object or JsonValueKind.Array } structured)
        {
            return Fail("malformed", "The " + name + " result could not be read.");
        }

        var raw = structured.GetRawText();
        if (raw.Length > AssistantMcpReadFacade.MaxResultCharacters)
        {
            return Fail("result_too_large", "The " + name + " result is too large to return in full.");
        }

        return new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["result"] = JsonNode.Parse(raw),
        };
    }

    public const string NextRepair = "repair_and_preview_again";

    public const string NextStop = "report_and_stop";

    /// <summary>
    /// Fail-closed. A failure is repairable only when the add-in marked it repair_allowed and,
    /// for a runtime failure, the result also shows a confirmed rollback, no commit, and no
    /// observed effect. A transport error or an unreadable result stops the turn, except the
    /// facade's own argument checks, which run before Revit is called.
    /// </summary>
    internal static PreviewOutcome ClassifyPreview(IReadOnlyDictionary<string, object?> result, out string failure)
    {
        failure = "";
        if (!result.TryGetValue("ok", out var ok) || ok is not true)
        {
            var code = result.TryGetValue("code", out var codeValue) ? codeValue as string ?? "" : "";
            var message = result.TryGetValue("message", out var messageValue) ? messageValue as string ?? "" : "";
            failure = (code + " " + message).Trim();
            return code is "argument_not_allowed" or "invalid_arguments" or "CSHARP_WRITE_SOURCE_TOO_LARGE"
                ? PreviewOutcome.Repairable
                : PreviewOutcome.Terminal;
        }

        if (!result.TryGetValue("result", out var body) || body is not JsonObject node)
        {
            failure = "The preview result could not be read.";
            return PreviewOutcome.Terminal;
        }

        var status = Text(node["status"]);
        if (status == "previewed")
        {
            return PreviewOutcome.Succeeded;
        }

        failure = FailureText(node);
        if (!Flag(node, "repair_allowed"))
        {
            return PreviewOutcome.Terminal;
        }

        return status switch
        {
            "compile_failed" or "policy_rejected" => PreviewOutcome.Repairable,
            "execution_failed" or "loop_budget_exceeded"
                when Text(node["phase"]) == "execute"
                    && Flag(node, "rollback_attempted")
                    && Flag(node, "rollback_succeeded")
                    && IsFalse(node, "inner_transaction_committed")
                    && IsFalse(node, "external_effect_observed") => PreviewOutcome.Repairable,
            _ => PreviewOutcome.Terminal,
        };
    }

    private static bool Flag(JsonObject node, string name)
    {
        return node[name] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
    }

    private static bool IsFalse(JsonObject node, string name)
    {
        return node[name] is JsonValue value && value.TryGetValue<bool>(out var flag) && !flag;
    }

    private static IReadOnlyDictionary<string, object?> WithNext(IReadOnlyDictionary<string, object?> result, string next)
    {
        var copy = new Dictionary<string, object?>(result, StringComparer.Ordinal)
        {
            ["next"] = next,
        };
        return copy;
    }

    private static string FailureText(JsonNode node)
    {
        var status = Text(node["status"]) ?? "preview_failed";
        var diagnostic = node["diagnostics"] is JsonArray diagnostics ? diagnostics.FirstOrDefault() : null;
        var violation = node["violations"] is JsonArray violations ? violations.FirstOrDefault() : null;
        var item = diagnostic ?? violation;
        if (item is null)
        {
            var phase = Text(node["phase"]) ?? "";
            var type = Text(node["exception_type"]);
            var text = Text(node["message"]) ?? "";
            return status + " " + phase + " " + (type is null ? "" : type + ": ") + text;
        }

        var id = Text(item["id"]) ?? Text(item["rule"]) ?? status;
        var line = Text(item["line"]) ?? "0";
        var column = Text(item["column"]) ?? "0";
        var message = Text(item["message"]) ?? "";
        return status + " " + id + " " + line + ":" + column + " " + message;
    }

    private static string? Text(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : node?.ToString();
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

    internal static IReadOnlyDictionary<string, object?> ProjectPreviewForAssistant(IReadOnlyDictionary<string, object?> result)
    {
        if (!result.TryGetValue("result", out var body) || body is not JsonObject node)
        {
            return result;
        }

        var lines = (node["lines"] as JsonArray)?.Select(item => Text(item) ?? "")
            .Where(line => line.Length > 0).ToArray() ?? [];
        var presentation = Text(node["presentation_status"]);
        var (status, approvalRequired, presentationName) = presentation switch
        {
            "Requested" => ("preview_requested", true, "requested"),
            "Busy" => ("preview_not_presented", false, "busy"),
            "Unavailable" => ("preview_not_presented", false, "unavailable"),
            "Terminal" => ("preview_not_presented", false, "terminal"),
            _ => ("preview_ready", true, "delivered"),
        };
        var projected = new JsonObject
        {
            ["status"] = status,
            ["approval_required"] = approvalRequired,
            ["presentation"] = presentationName,
            ["summary"] = string.Join("\n", presentation is null or "Started" or "AlreadyActive" or "Delivered" or "Requested"
                ? ConversationLines(node, lines) : lines),
        };
        var intent = Text(node["intent_ref"]);
        if (!string.IsNullOrWhiteSpace(intent))
        {
            projected["intent_ref"] = intent;
        }

        return new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["result"] = projected,
        };
    }

    // Only shorten the model-facing copy. Host totals, never a script label,
    // determine whether to warn about destructive activity.
    private static IEnumerable<string> ConversationLines(JsonObject preview, string[] lines)
    {
        const string raw = "Impact observé · notifications Revit, effets non confirmés";
        var start = Array.IndexOf(lines, raw);
        if (start > 0 && lines[0] == "Modification proposée" &&
            preview["added_count"] is JsonValue added && added.TryGetValue<int>(out var creations) && creations >= 0 &&
            preview["modified_count"] is JsonValue modified && modified.TryGetValue<int>(out var changes) && changes >= 0 &&
            preview["deleted_count"] is JsonValue deleted && deleted.TryGetValue<int>(out var deletions) && deletions >= 0)
        {
            var summary = new List<string> { lines[0] };
            if (deletions > 0)
            {
                summary.Add("Risque de suppression confirmé par l’aperçu Revit. Des éléments associés peuvent aussi être concernés. " +
                    "La portée exacte des suppressions reste à vérifier.");
            }

            if (creations > 0)
            {
                summary.Add("Créations observées dans l’aperçu Revit.");
            }

            var measured = false;
            var uncertain = false;
            var proposal = false;
            foreach (var line in lines[1..start])
            {
                proposal |= line == "Détails proposés par le script · non vérifiés";
                if (proposal || line.StartsWith("Avertissement du script · ", StringComparison.Ordinal))
                {
                    if (!line.StartsWith("Type conservé: ", StringComparison.Ordinal) &&
                        !line.StartsWith("Type (nom conservé): ", StringComparison.Ordinal))
                    {
                        summary.Add(line);
                    }
                }
                else if (line.StartsWith("Mesuré · ", StringComparison.Ordinal))
                {
                    measured = true;
                    var sample = line.LastIndexOf(" (×", StringComparison.Ordinal);
                    summary.Add(sample < 0 ? line : line[..sample]);
                }
                else if (line.StartsWith("Impact indéterminé", StringComparison.Ordinal) ||
                    line.StartsWith("Comparaison incomplète", StringComparison.Ordinal) ||
                    line.StartsWith("Liste tronquée", StringComparison.Ordinal))
                {
                    uncertain = true;
                }
            }

            if (uncertain)
            {
                summary.Add("Aperçu partiel. Certains effets restent indéterminés.");
            }

            if (!measured && changes > 0)
            {
                summary.Add("Notifications Revit sans modification de propriété confirmée.");
            }
            else if (creations == 0 && changes == 0 && deletions == 0)
            {
                summary.Add("Aucun changement observé dans l’aperçu Revit.");
            }

            return summary;
        }

        // Older hosts without structured totals: keep structural effects in full.
        if (start < 1 || start + 1 >= lines.Length ||
            !lines[0].Equals("Modification proposée", StringComparison.Ordinal) ||
            !lines[1].StartsWith("Mesuré · ", StringComparison.Ordinal) ||
            !lines[start + 1].StartsWith("Notifications Revit · créations 0, modifications ", StringComparison.Ordinal) ||
            !lines[start + 1].EndsWith(", suppressions 0", StringComparison.Ordinal))
        {
            return lines;
        }

        var end = Array.IndexOf(lines, "0 élément supprimé", start + 1);
        if (end < 0 || lines.Any(line => line.StartsWith("Liste tronquée", StringComparison.Ordinal)))
        {
            return lines;
        }

        return lines.Where((line, index) =>
            (index != start && index != start + 1 && index != end) &&
            !(index > start + 1 && index < end &&
              (line.EndsWith(" modifié", StringComparison.Ordinal) || line.EndsWith(" modifiés", StringComparison.Ordinal) ||
               line.EndsWith(" modifiée", StringComparison.Ordinal) || line.EndsWith(" modifiées", StringComparison.Ordinal))) &&
            !line.StartsWith("Impact indéterminé · signal Revit", StringComparison.Ordinal) &&
            !line.StartsWith("Comparaison incomplète", StringComparison.Ordinal) &&
            !line.StartsWith("Comparaison limitée aux champs contrôlés.", StringComparison.Ordinal) &&
            !line.StartsWith("Notifications sans différence sur les champs comparés", StringComparison.Ordinal) &&
            !line.StartsWith("Variation de profondeur des étiquettes", StringComparison.Ordinal) &&
            !line.StartsWith("Étiquettes · tracé des repères", StringComparison.Ordinal) &&
            !line.StartsWith("Type conservé: ", StringComparison.Ordinal) &&
            !line.StartsWith("Type (nom conservé): ", StringComparison.Ordinal))
            .Select(line => line.StartsWith("Mesuré · ", StringComparison.Ordinal) &&
                line.Contains(" · Texte de l’étiquette (×", StringComparison.Ordinal)
                    ? "Le texte de plusieurs étiquettes change dans l’aperçu."
                    : line);
    }

    private static IReadOnlyDictionary<string, object?> Fail(AssistantToolCall call)
    {
        var code = string.IsNullOrWhiteSpace(call.ErrorCode) ? "mcp_error" : call.ErrorCode;
        var message = string.IsNullOrWhiteSpace(call.ErrorMessage) ? "The MCP tool returned an error." : call.ErrorMessage;
        var failed = new Dictionary<string, object?>(Fail(code, message), StringComparer.Ordinal);
        if (call.Details is { ValueKind: JsonValueKind.Object } details)
        {
            if (details.TryGetProperty("actual_characters", out var actual) && actual.TryGetInt32(out var actualCharacters))
            {
                failed["actual_characters"] = actualCharacters;
            }

            if (details.TryGetProperty("max_characters", out var max) && max.TryGetInt32(out var maxCharacters))
            {
                failed["max_characters"] = maxCharacters;
            }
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
