using System.Text.Json;
using System.Text.Json.Nodes;
using BimIt.Revit.Assistant.Patterns;
using BimIt.Revit.Assistant.Providers.GitHubCopilot;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantUiInteractionTests
{
    private const string InstanceId = "revit-instance-trusted";

    [Fact]
    public void The_published_server_tool_is_admitted_as_ui_interaction_and_never_as_a_read()
    {
        var descriptor = ServerToolMetadata.Get("revit_ui_interact");

        Assert.False(descriptor.ReadOnlyHint);
        Assert.False(descriptor.DestructiveHint);
        Assert.False(descriptor.OpenWorldHint);
        Assert.True(AssistantUiInteractionPolicy.TryCreate(descriptor, out var tool, out var reason), reason);
        Assert.Equal(new[] { "action", "element_refs", "linked_element_refs" }, tool!.Properties.Order(StringComparer.Ordinal));
        Assert.DoesNotContain("instance_id", tool.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("document_id", tool.ProviderSchema.GetRawText(), StringComparison.Ordinal);

        Assert.DoesNotContain("revit_ui_interact", AssistantReadToolPolicy.TrustedReadNames(ServerToolMetadata.Descriptors));
        var reads = new AssistantMcpReadFacade(new ScriptedSession(), InstanceId, ServerToolMetadata.Descriptors);
        Assert.False(reads.IsExposed("revit_ui_interact"));
        Assert.False(AssistantGeneratedCSharpWritePolicy.TryCreate(descriptor, out _, out _));
    }

    [Fact]
    public void Only_revit_ui_interact_qualifies_and_every_hint_must_be_explicit()
    {
        var published = ServerToolMetadata.Get("revit_ui_interact");
        var rejected = new[]
        {
            published with { ReadOnlyHint = true },
            published with { ReadOnlyHint = null },
            published with { DestructiveHint = true },
            published with { DestructiveHint = null },
            published with { OpenWorldHint = true },
            published with { OpenWorldHint = null },
            published with { Description = "" },
            published with { Name = "revit_ui_interact_v2" },
        };
        foreach (var descriptor in rejected)
        {
            Assert.False(AssistantUiInteractionPolicy.TryCreate(descriptor, out _, out _), descriptor.ToString());
        }

        foreach (var other in ServerToolMetadata.Descriptors.Where(tool => tool.Name != "revit_ui_interact"))
        {
            Assert.False(AssistantUiInteractionPolicy.TryCreate(other, out _, out _), other.Name);
        }
    }

    [Fact]
    public void The_protocol_31_two_argument_shape_is_still_admitted_and_an_unknown_third_argument_is_not()
    {
        var published = ServerToolMetadata.Get("revit_ui_interact");
        var legacy = JsonNode.Parse(published.InputSchema.GetRawText())!.AsObject();
        legacy["properties"]!.AsObject().Remove("linked_element_refs");
        Assert.True(AssistantUiInteractionPolicy.TryCreate(
            published with { InputSchema = JsonSerializer.SerializeToElement(legacy) },
            out var tool,
            out var reason), reason);
        Assert.Equal(new[] { "action", "element_refs" }, tool!.Properties.Order(StringComparer.Ordinal));

        var swapped = JsonNode.Parse(published.InputSchema.GetRawText())!.AsObject();
        var properties = swapped["properties"]!.AsObject();
        properties.Remove("linked_element_refs");
        properties["view_ref"] = new JsonObject { ["type"] = "string" };
        Assert.False(AssistantUiInteractionPolicy.TryCreate(
            published with { InputSchema = JsonSerializer.SerializeToElement(swapped) },
            out _,
            out var swappedReason));
        Assert.Equal("arguments", swappedReason);
    }

    [Fact]
    public async Task Select_by_set_injects_only_the_conversation_document_and_instance()
    {
        var session = new ScriptedSession { ActiveDocument = "first" };
        var binding = new AssistantDocumentBinding();
        var sets = new AssistantWorkingSetFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding);
        const string select = AssistantWorkingSetPolicy.SelectName;
        var arguments = new Dictionary<string, object?> { ["set_id"] = "owned" };
        var missing = await sets.InvokeAsync(select, arguments, CancellationToken.None);
        Assert.Equal("no_source_document", missing["error_code"]);
        await reads.InvokeAsync("revit_get_selection", null, CancellationToken.None);
        session.Calls.Clear();
        session.ActiveDocument = "second";
        await sets.InvokeAsync(select, arguments, CancellationToken.None);
        var call = Assert.Single(session.Calls);
        Assert.Equal("first", call.Arguments["document_id"]);
        Assert.Equal(InstanceId, call.Arguments["instance_id"]);
        Assert.Equal("owned", call.Arguments["set_id"]);
        await reads.InvokeAsync("revit_get_selection", null, CancellationToken.None);
        session.Calls.Clear();
        var ambiguous = await sets.InvokeAsync(select, arguments, CancellationToken.None);
        Assert.Equal("source_document_ambiguous", ambiguous["error_code"]);
        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task Linked_refs_are_sent_in_their_own_list_with_the_document_the_analysis_came_from()
    {
        var session = new ScriptedSession { ActiveDocument = "doc-analysed" };
        var binding = new AssistantDocumentBinding();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding);
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);
        await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        session.ActiveDocument = "doc-other";
        session.Calls.Clear();

        var result = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?>
            {
                ["action"] = "select",
                ["element_refs"] = JsonSerializer.SerializeToElement(new[] { "host-1" }),
                ["linked_element_refs"] = JsonSerializer.SerializeToElement(new[] { "le1.0123456789ab.wall-1" }),
            },
            CancellationToken.None);

        Assert.Equal(true, result["ok"]);
        var call = Assert.Single(session.Calls);
        Assert.Equal("doc-analysed", call.Arguments["document_id"]);
        Assert.Contains("linked_element_refs", call.Arguments.Keys);
        Assert.Contains("element_refs", call.Arguments.Keys);
    }

    [Fact]
    public async Task Linked_refs_are_refused_for_focus_and_clear_selection_before_any_call()
    {
        var session = new ScriptedSession { ActiveDocument = "doc-analysed" };
        var binding = new AssistantDocumentBinding();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding);
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);
        await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        session.Calls.Clear();

        foreach (var action in new[] { "focus", "clear_selection" })
        {
            var refused = await interactions.InvokeAsync(
                "revit_ui_interact",
                new Dictionary<string, object?>
                {
                    ["action"] = action,
                    ["linked_element_refs"] = JsonSerializer.SerializeToElement(new[] { "le1.0123456789ab.wall-1" }),
                },
                CancellationToken.None);

            Assert.Equal(false, refused["ok"]);
            Assert.Equal("invalid_arguments", refused["code"]);
        }

        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task A_linked_only_select_is_refused_when_the_source_document_is_ambiguous_or_unknown()
    {
        var session = new ScriptedSession { ActiveDocument = "doc-A" };
        var ambiguous = new AssistantDocumentBinding();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: ambiguous);
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, ambiguous);
        await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        session.ActiveDocument = "doc-B";
        await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        session.Calls.Clear();
        var arguments = new Dictionary<string, object?>
        {
            ["action"] = "select",
            ["linked_element_refs"] = JsonSerializer.SerializeToElement(new[] { "le1.0123456789ab.wall-1" }),
        };

        var refused = await interactions.InvokeAsync("revit_ui_interact", arguments, CancellationToken.None);
        Assert.Equal("source_document_ambiguous", refused["code"]);

        var unknown = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, new AssistantDocumentBinding());
        var none = await unknown.InvokeAsync("revit_ui_interact", arguments, CancellationToken.None);
        Assert.Equal("no_source_document", none["code"]);
        Assert.Empty(session.Calls);
    }
    [Fact]
    public async Task The_read_facade_passes_include_linked_to_the_selection_read_and_binds_the_source_document()
    {
        var session = new ScriptedSession { ActiveDocument = "doc-analysed" };
        var binding = new AssistantDocumentBinding();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding);

        var read = await reads.InvokeAsync(
            "revit_get_selection",
            new Dictionary<string, object?> { ["include_linked"] = true },
            CancellationToken.None);

        Assert.Equal(true, read["ok"]);
        var call = session.Calls.Last();
        Assert.Equal("revit_get_selection", call.Tool);
        Assert.Equal(true, call.Arguments["include_linked"]);
        Assert.Equal("doc-analysed", binding.SourceDocumentId);
    }

    [Fact]
    public void A_schema_with_an_extra_argument_is_refused()
    {
        var published = ServerToolMetadata.Get("revit_ui_interact");
        var schema = JsonNode.Parse(published.InputSchema.GetRawText())!.AsObject();
        schema["properties"]!.AsObject()["view_ref"] = new JsonObject { ["type"] = "string" };
        var widened = published with { InputSchema = JsonSerializer.SerializeToElement(schema) };
        Assert.False(AssistantUiInteractionPolicy.TryCreate(widened, out _, out var reason));
        Assert.Equal("arguments", reason);
    }

    [Fact]
    public async Task Select_sends_the_document_the_analysis_came_from_not_the_active_one()
    {
        var session = new ScriptedSession { ActiveDocument = "doc-analysed" };
        var binding = new AssistantDocumentBinding();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding);
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);

        var read = await reads.InvokeAsync(
            "revit_get_selection",
            new Dictionary<string, object?>(),
            CancellationToken.None);
        Assert.Equal(true, read["ok"]);
        Assert.Equal("doc-analysed", binding.SourceDocumentId);

        // The person switches documents. A context read alone does not rebind the analysis results.
        session.ActiveDocument = "doc-other";
        await reads.InvokeAsync("revit_get_context", new Dictionary<string, object?>(), CancellationToken.None);
        Assert.Equal("doc-analysed", binding.SourceDocumentId);

        session.Calls.Clear();
        var result = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?>
            {
                ["action"] = "select",
                ["element_refs"] = JsonSerializer.SerializeToElement(new[] { "a", "b" }),
            },
            CancellationToken.None);

        Assert.Equal(true, result["ok"]);
        var call = Assert.Single(session.Calls);
        Assert.Equal("revit_ui_interact", call.Tool);
        Assert.Equal(InstanceId, call.Arguments["instance_id"]);
        Assert.Equal("doc-analysed", call.Arguments["document_id"]);
    }

    [Theory]
    [InlineData("select")]
    [InlineData("focus")]
    public async Task Refs_from_one_document_are_never_rebound_to_a_second_document_with_identical_refs(string action)
    {
        // Two open documents, different document_ids, identical element_refs (a copy of the same project).
        var session = new ScriptedSession { ActiveDocument = "doc-A" };
        var binding = new AssistantDocumentBinding();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding);
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);
        var refs = JsonSerializer.SerializeToElement(new[] { "same-unique-id-1", "same-unique-id-2" });

        await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        Assert.Equal("doc-A", binding.SourceDocumentId);

        // Normal same-document follow-up still works.
        var sameDocument = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = action, ["element_refs"] = refs },
            CancellationToken.None);
        Assert.Equal(true, sameDocument["ok"]);
        Assert.Equal("doc-A", session.Calls.Last(call => call.Tool == "revit_ui_interact").Arguments["document_id"]);

        // The person switches to the second document and a read happens there.
        session.ActiveDocument = "doc-B";
        await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        Assert.True(binding.IsAmbiguous);

        session.Calls.Clear();
        var refused = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = action, ["element_refs"] = refs },
            CancellationToken.None);

        Assert.Equal(false, refused["ok"]);
        Assert.Equal("source_document_ambiguous", refused["code"]);
        Assert.Contains("Nothing was changed", (string)refused["message"]!, StringComparison.Ordinal);
        Assert.DoesNotContain(session.Calls, call => call.Tool == "revit_ui_interact");

        // clear_selection carries no refs, so it is not ambiguous and uses the active document read fresh.
        var cleared = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = "clear_selection" },
            CancellationToken.None);
        Assert.Equal(true, cleared["ok"]);
        Assert.Equal("doc-B", session.Calls.Last(call => call.Tool == "revit_ui_interact").Arguments["document_id"]);

        // New chat clears the guard; a fresh read in the active document works again.
        binding.Reset();
        await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        var afterReset = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = action, ["element_refs"] = refs },
            CancellationToken.None);
        Assert.Equal(true, afterReset["ok"]);
        Assert.Equal("doc-B", session.Calls.Last(call => call.Tool == "revit_ui_interact").Arguments["document_id"]);
    }

    [Fact]
    public async Task Repeated_reads_in_one_document_keep_the_binding_unambiguous()
    {
        var session = new ScriptedSession { ActiveDocument = "doc-A" };
        var binding = new AssistantDocumentBinding();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding);

        for (var index = 0; index < 3; index++)
        {
            await reads.InvokeAsync("revit_get_selection", new Dictionary<string, object?>(), CancellationToken.None);
        }

        Assert.False(binding.IsAmbiguous);
        Assert.Equal("doc-A", binding.SourceDocumentId);
    }

    [Fact]
    public async Task Select_without_an_earlier_document_bound_result_changes_nothing()
    {
        var session = new ScriptedSession();
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, new AssistantDocumentBinding());

        foreach (var action in new[] { "select", "focus" })
        {
            var result = await interactions.InvokeAsync(
                "revit_ui_interact",
                new Dictionary<string, object?> { ["action"] = action, ["element_refs"] = JsonSerializer.SerializeToElement(new[] { "a" }) },
                CancellationToken.None);
            Assert.Equal(false, result["ok"]);
            Assert.Equal("no_source_document", result["code"]);
        }

        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task Clear_selection_uses_the_active_document_read_fresh()
    {
        var session = new ScriptedSession { ActiveDocument = "doc-now" };
        var binding = new AssistantDocumentBinding();
        binding.Observe("doc-earlier");
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);

        var result = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = "clear_selection" },
            CancellationToken.None);

        Assert.Equal(true, result["ok"]);
        Assert.Equal(new[] { "revit_get_context", "revit_ui_interact" }, session.Calls.Select(call => call.Tool));
        Assert.Equal("doc-now", session.Calls[1].Arguments["document_id"]);
    }

    [Fact]
    public async Task The_model_cannot_supply_instance_or_document_and_cannot_add_arguments()
    {
        var session = new ScriptedSession();
        var binding = new AssistantDocumentBinding();
        binding.Observe("doc-1");
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);

        foreach (var (key, value) in new (string, object?)[] { ("instance_id", "other"), ("document_id", "doc-other") })
        {
            var result = await interactions.InvokeAsync(
                "revit_ui_interact",
                new Dictionary<string, object?> { ["action"] = "select", ["element_refs"] = JsonSerializer.SerializeToElement(new[] { "a" }), [key] = value },
                CancellationToken.None);
            Assert.Equal("argument_not_allowed", result["code"]);
        }

        var extra = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = "select", ["view"] = "3D" },
            CancellationToken.None);
        Assert.Equal("invalid_arguments", extra["code"]);

        var other = await interactions.InvokeAsync("revit_apply_csharp_write", new Dictionary<string, object?>(), CancellationToken.None);
        Assert.Equal("tool_not_allowed", other["code"]);
        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task A_document_mismatch_is_explained_and_unresolved_details_reach_the_model()
    {
        var binding = new AssistantDocumentBinding();
        binding.Observe("doc-1");
        var mismatch = new ScriptedSession { Error = ("DOCUMENT_CONTEXT_CHANGED", "raw", null) };
        var interactions = new AssistantUiInteractionFacade(mismatch, InstanceId, ServerToolMetadata.Descriptors, binding);
        var refused = await interactions.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = "select", ["element_refs"] = JsonSerializer.SerializeToElement(new[] { "a" }) },
            CancellationToken.None);
        Assert.Equal("DOCUMENT_CONTEXT_CHANGED", refused["code"]);
        Assert.Contains("different Revit document", (string)refused["message"]!, StringComparison.Ordinal);
        Assert.Contains("Nothing was changed", (string)refused["message"]!, StringComparison.Ordinal);

        var unresolved = new ScriptedSession
        {
            Error = ("UI_INTERACTION_TARGETS_UNRESOLVED", "1 of 1 element_refs do not resolve.", JsonSerializer.SerializeToElement(new { unresolved_count = 1, reasons = new { not_found = 1 } })),
        };
        var second = new AssistantUiInteractionFacade(unresolved, InstanceId, ServerToolMetadata.Descriptors, binding);
        var failed = await second.InvokeAsync(
            "revit_ui_interact",
            new Dictionary<string, object?> { ["action"] = "focus", ["element_refs"] = JsonSerializer.SerializeToElement(new[] { "a" }) },
            CancellationToken.None);
        Assert.Equal("UI_INTERACTION_TARGETS_UNRESOLVED", failed["code"]);
        var details = Assert.IsAssignableFrom<JsonNode>(failed["details"]);
        Assert.Equal(1, details["reasons"]!["not_found"]!.GetValue<int>());
    }

    [Fact]
    public void Binding_tracks_the_documents_read_and_goes_ambiguous_with_more_than_one()
    {
        var binding = new AssistantDocumentBinding();
        Assert.Null(binding.SourceDocumentId);
        binding.Observe("doc-1");
        binding.Observe(null);
        binding.Observe("");
        Assert.Equal("doc-1", binding.SourceDocumentId);
        Assert.False(binding.IsAmbiguous);
        binding.Observe("doc-1");
        Assert.Equal("doc-1", binding.SourceDocumentId);
        binding.Observe("doc-2");
        Assert.True(binding.IsAmbiguous);
        Assert.Null(binding.SourceDocumentId);
        binding.Reset();
        Assert.False(binding.IsAmbiguous);
        Assert.Null(binding.SourceDocumentId);
    }

    [Fact]
    public void The_provider_gets_one_ui_interaction_function_and_the_prompt_explains_it()
    {
        var session = new ScriptedSession();
        var binding = new AssistantDocumentBinding();
        var interactions = new AssistantUiInteractionFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding);
        var tools = GitHubCopilotSessionBlueprint.CreateTools(
            new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, binding: binding),
            new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors),
            new MepDevicePlacementProposalTool(session, InstanceId, new MepDevicePlacementProposalStore(), static () => null),
            new RoomPatternProposalTool(session, InstanceId, new RoomPatternStore(), static () => null),
            new BimItSkillTool(() => null),
            interactions);

        var ui = Assert.Single(tools, tool => tool is CopilotUiInteractionFunction);
        Assert.Equal("revit_ui_interact", ui.Name);
        Assert.DoesNotContain(tools, tool => tool is CopilotMcpReadFunction && tool.Name == "revit_ui_interact");
        _ = GitHubCopilotSessionBlueprint.CreateSessionConfig(Path.GetTempPath(), tools);

        var prompt = GitHubCopilotSessionBlueprint.SystemPrompt;
        Assert.Contains(AssistantRevitStatePrompt.Guidance, prompt, StringComparison.Ordinal);
        Assert.Contains("revit_ui_interact", prompt, StringComparison.Ordinal);
        Assert.Contains("never invented ones", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void Follow_up_turns_carry_the_freshness_note_and_the_first_turn_does_not()
    {
        Assert.Equal("Analyse la sélection", AssistantRevitStatePrompt.Compose("Analyse la sélection", followUp: false));
        var followUp = AssistantRevitStatePrompt.Compose("Analyse la sélection", followUp: true);
        Assert.StartsWith("Analyse la sélection", followUp, StringComparison.Ordinal);
        Assert.EndsWith(AssistantRevitStatePrompt.FollowUpNote, followUp, StringComparison.Ordinal);
        Assert.Contains("current selection", AssistantRevitStatePrompt.FollowUpNote, StringComparison.Ordinal);
        Assert.Contains("from revit_* reads made in this turn", AssistantRevitStatePrompt.FollowUpNote, StringComparison.Ordinal);
    }

    [Fact]
    public void The_runtime_wires_the_binding_and_resets_it_with_the_conversation()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "BimIt.Revit.sln")))
        {
            root = root.Parent;
        }

        var runtime = File.ReadAllText(Path.Combine(root!.FullName, "src", "BimIt.Revit.Assistant", "Providers", "GitHubCopilot", "GitHubCopilotAgentRuntime.cs"));
        Assert.Contains("new AssistantMcpReadFacade(session, instanceId, mcpTools, _activity, _calls, _budget, _binding)", runtime, StringComparison.Ordinal);
        Assert.Contains("new AssistantUiInteractionFacade(session, instanceId, mcpTools, _binding, _activity, _calls)", runtime, StringComparison.Ordinal);
        Assert.Contains("AssistantRevitStatePrompt.Compose(", runtime, StringComparison.Ordinal);
        Assert.Contains("_binding.Reset();", runtime, StringComparison.Ordinal);
        Assert.Contains("_sessionTurns = 0;", runtime, StringComparison.Ordinal);
    }

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed class ScriptedSession : IAssistantToolSession
    {
        public string ActiveDocument { get; set; } = "doc-live";

        public (string Code, string Message, JsonElement? Details)? Error { get; init; }

        public List<(string Tool, IReadOnlyDictionary<string, object?> Arguments)> Calls { get; } = [];

        public Task<AssistantMcpReadiness> InitializeAsync(CancellationToken cancellationToken)
            => Task.FromResult(new AssistantMcpReadiness(true, 0, [], null));

        public Task<AssistantToolCall> CallAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
        {
            Calls.Add((toolName, new Dictionary<string, object?>(arguments, StringComparer.Ordinal)));
            if (toolName == "revit_get_context")
            {
                return Task.FromResult(new AssistantToolCall(
                    false,
                    null,
                    null,
                    Json("{\"document\":{\"title\":\"Doc\",\"document_id\":\"" + ActiveDocument + "\"},\"active_view\":null}")));
            }

            if (toolName == "revit_ui_interact" && Error is { } error)
            {
                return Task.FromResult(new AssistantToolCall(true, error.Code, error.Message, null, error.Details));
            }

            return Task.FromResult(new AssistantToolCall(false, null, null, Json("""{"selected_count":2,"elements":[]}""")));
        }
    }
}
