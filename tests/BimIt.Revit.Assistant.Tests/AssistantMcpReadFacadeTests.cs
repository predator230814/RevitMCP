using System.Text.Json;
using BimIt.Revit.Assistant.Ipc;
using BimIt.Revit.Contracts;
using BimIt.Revit.Assistant.Patterns;
using BimIt.Revit.Assistant.Providers.GitHubCopilot;
using Microsoft.Extensions.AI;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantMcpReadFacadeTests
{
    private const string InstanceId = "revit-instance-trusted";

    private static readonly string[] TrustedWrites =
    [
        "revit_preview_parameter_updates",
        "revit_request_parameter_update_review",
        "revit_apply_parameter_updates",
        "revit_preview_mep_device_placements",
        "revit_request_mep_device_placement_review",
        "revit_apply_mep_device_placements",
        "revit_preview_room_pattern_placements",
    ];

    [Fact]
    public void Every_current_server_read_is_discovered_from_metadata_and_no_write_is()
    {
        var descriptors = ServerToolMetadata.Descriptors;
        Assert.Equal(27, descriptors.Count);
        var facade = Facade(new ScriptedSession(), descriptors);

        Assert.Equal(AssistantAgentTests.ExpectedGenericReads, facade.Tools.Select(tool => tool.Name).ToArray());
        Assert.Contains("revit_capture_working_set", descriptors.Select(tool => tool.Name));
        Assert.False(facade.IsExposed("revit_capture_working_set"));
        Assert.Contains("revit_read_spatial_rooms", facade.Tools.Select(tool => tool.Name));
        Assert.Contains("revit_describe_parameters", facade.Tools.Select(tool => tool.Name));
        Assert.Contains("revit_get_parameter_values", facade.Tools.Select(tool => tool.Name));
        foreach (var write in TrustedWrites)
        {
            Assert.Contains(write, descriptors.Select(tool => tool.Name));
            Assert.False(facade.IsExposed(write));
        }

        // The discovered reads are exactly the Server's read-only, closed-world, non-destructive tools.
        var serverReads = descriptors
            .Where(tool => tool.ReadOnlyHint == true && tool.DestructiveHint != true && tool.OpenWorldHint == false)
            .Select(tool => tool.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Contains("revit_run_csharp_query", facade.Tools.Select(tool => tool.Name));
        Assert.DoesNotContain(facade.Tools, tool => AssistantAgentTests.ExpectedGeneratedCSharpWrites.Contains(tool.Name));
        Assert.Equal(
            serverReads.Where(name => !BimItAgentReadTools.DeniedTools.Contains(name, StringComparer.Ordinal) && !AssistantAgentTests.ExpectedGeneratedCSharpWrites.Contains(name)).ToArray(),
            facade.Tools.Select(tool => tool.Name).ToArray());
        Assert.Equal(11, facade.Rejected.Count);
        Assert.Contains(facade.Rejected, item => item.StartsWith("revit_capture_working_set:", StringComparison.Ordinal));
        Assert.Contains(facade.Rejected, item => item.StartsWith("revit_preview_csharp_write:", StringComparison.Ordinal));
        Assert.Contains(facade.Rejected, item => item.StartsWith("revit_apply_csharp_write:", StringComparison.Ordinal));
        // CAP-0022 UI interaction is not a read: it is admitted separately, never through the read facade.
        Assert.Contains("revit_ui_interact", descriptors.Select(tool => tool.Name));
        Assert.False(facade.IsExposed("revit_ui_interact"));
        Assert.DoesNotContain("revit_ui_interact", facade.Tools.Select(tool => tool.Name));
        Assert.Contains(facade.Rejected, item => item.StartsWith("revit_ui_interact:", StringComparison.Ordinal));
        Assert.Equal(ReadResultBudget.MaxCharacters, AssistantMcpReadFacade.MaxResultCharacters);
        Assert.Contains("revit_query_family_types", facade.Tools.Select(tool => tool.Name));
        Assert.Contains("revit_query_parameter_bindings", facade.Tools.Select(tool => tool.Name));
    }

    [Fact]
    public void Query_parameter_bindings_is_discovered_generically_and_only_routing_fields_are_removed()
    {
        var facade = Facade(new ScriptedSession(), ServerToolMetadata.Descriptors);
        var tool = facade.Tools.Single(item => item.Name == "revit_query_parameter_bindings");
        var server = ServerToolMetadata.Get("revit_query_parameter_bindings");
        Assert.True(server.ReadOnlyHint);
        Assert.False(server.OpenWorldHint);
        Assert.NotEqual(true, server.DestructiveHint);

        Assert.True(tool.InjectsDocument);
        Assert.True(tool.RequiresDocument);
        Assert.Equal(
            ["binding_kind", "category_tokens", "cursor", "identity_kind", "name_contains", "page_size"],
            tool.Properties.Order(StringComparer.Ordinal).ToArray());
        Assert.False(tool.ProviderSchema.TryGetProperty("required", out _));
        Assert.False(tool.ProviderSchema.GetProperty("additionalProperties").GetBoolean());
        var properties = tool.ProviderSchema.GetProperty("properties");
        Assert.False(properties.TryGetProperty("instance_id", out _));
        Assert.False(properties.TryGetProperty("document_id", out _));
        Assert.Equal(100, properties.GetProperty("page_size").GetProperty("maximum").GetInt32());
        Assert.Equal(20, properties.GetProperty("category_tokens").GetProperty("maxItems").GetInt32());
        Assert.True(properties.GetProperty("category_tokens").GetProperty("uniqueItems").GetBoolean());
        Assert.Equal(2048, properties.GetProperty("cursor").GetProperty("maxLength").GetInt32());
    }

    [Theory]
    [InlineData(null, false, false, "not_read_only")]
    [InlineData(false, false, false, "not_read_only")]
    [InlineData(true, true, false, "destructive")]
    [InlineData(true, false, null, "open_world")]
    [InlineData(true, false, true, "open_world")]
    public void Missing_or_unsafe_annotations_fail_closed(bool? readOnly, bool? destructive, bool? openWorld, string reason)
    {
        var descriptor = ServerToolMetadata.Get("revit_read_spatial_rooms") with
        {
            ReadOnlyHint = readOnly,
            DestructiveHint = destructive,
            OpenWorldHint = openWorld,
        };

        Assert.False(AssistantReadToolPolicy.TryCreate(descriptor, out var tool, out var actual));
        Assert.Null(tool);
        Assert.Equal(reason, actual);
    }

    [Fact]
    public void A_name_alone_never_qualifies_a_tool()
    {
        var read = ServerToolMetadata.Get("revit_read_spatial_rooms");
        Assert.False(AssistantReadToolPolicy.TryCreate(read with { Name = "revit_apply_parameter_updates" }, out _, out var write));
        Assert.Equal("trusted_write", write);
        Assert.False(AssistantReadToolPolicy.TryCreate(read with { Name = "other_read_rooms" }, out _, out var prefix));
        Assert.Equal("name", prefix);
        Assert.False(AssistantReadToolPolicy.TryCreate(read with { Name = "revit_future_tool", ReadOnlyHint = null }, out _, out _));
        Assert.False(AssistantReadToolPolicy.TryCreate(read with { Description = "" }, out _, out _));
        Assert.False(AssistantReadToolPolicy.TryCreate(read with { InputSchema = Json("""{"type":"object"}""") }, out _, out _));
        Assert.False(AssistantReadToolPolicy.TryCreate(
            read with { InputSchema = Json("""{"type":"object","properties":{"name_contains":{"type":"string"}}}""") },
            out _,
            out var binding));
        Assert.Equal("no_instance_binding", binding);
        Assert.True(AssistantReadToolPolicy.TryCreate(read with { Name = "revit_future_read" }, out _, out _));
    }

    [Fact]
    public void Provider_schema_drops_only_trusted_binding_and_keeps_required_semantics()
    {
        var facade = Facade(new ScriptedSession(), ServerToolMetadata.Descriptors);
        foreach (var tool in facade.Tools)
        {
            var schema = tool.ProviderSchema.GetRawText();
            Assert.DoesNotContain("instance_id", schema, StringComparison.Ordinal);
            Assert.DoesNotContain("document_id", schema, StringComparison.Ordinal);
        }

        var rooms = facade.Tools.Single(tool => tool.Name == "revit_read_spatial_rooms");
        Assert.True(rooms.InjectsDocument);
        Assert.True(rooms.RequiresDocument);
        Assert.Equal(["limit", "name_contains"], rooms.Properties.Order(StringComparer.Ordinal).ToArray());
        Assert.False(rooms.ProviderSchema.TryGetProperty("required", out _));
        Assert.False(rooms.ProviderSchema.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(100, rooms.ProviderSchema.GetProperty("properties").GetProperty("limit").GetProperty("maximum").GetInt32());

        var elements = facade.Tools.Single(tool => tool.Name == "revit_get_elements");
        Assert.True(elements.RequiresDocument);
        Assert.Equal(
            ["element_refs", "projection"],
            elements.ProviderSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()!).Order(StringComparer.Ordinal).ToArray());

        var context = facade.Tools.Single(tool => tool.Name == "revit_get_context");
        Assert.False(context.InjectsDocument);
        Assert.Empty(context.Properties);

        var server = ServerToolMetadata.Get("revit_get_elements").InputSchema;
        Assert.Contains("document_id", server.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task Read_spatial_rooms_gets_the_trusted_instance_and_fresh_active_document()
    {
        var session = new ScriptedSession();
        session.Document = "doc-electrical";
        var facade = Facade(session, ServerToolMetadata.Descriptors);

        var result = await facade.InvokeAsync("revit_read_spatial_rooms", Args("""{"name_contains":"Studio"}"""), CancellationToken.None);

        Assert.True((bool)result["ok"]!);
        Assert.Equal(["revit_get_context", "revit_read_spatial_rooms"], session.Calls.Select(call => call.Tool).ToArray());
        var call = session.Calls[1].Arguments;
        Assert.Equal(InstanceId, call["instance_id"]);
        Assert.Equal("doc-electrical", call["document_id"]);
        Assert.Equal("Studio", ((JsonElement)call["name_contains"]!).GetString());
        Assert.Equal(3, call.Count);
        Assert.Equal(["revit_read_spatial_rooms"], facade.ConsumeUsedTools());
    }

    [Fact]
    public async Task Active_document_change_between_calls_is_followed()
    {
        var session = new ScriptedSession { Document = "doc-a" };
        var facade = Facade(session, ServerToolMetadata.Descriptors);

        await facade.InvokeAsync("revit_get_warnings", null, CancellationToken.None);
        session.Document = "doc-b";
        await facade.InvokeAsync("revit_get_warnings", null, CancellationToken.None);

        var warnings = session.Calls.Where(call => call.Tool == "revit_get_warnings").ToArray();
        Assert.Equal("doc-a", warnings[0].Arguments["document_id"]);
        Assert.Equal("doc-b", warnings[1].Arguments["document_id"]);
    }

    [Fact]
    public async Task No_active_document_stops_a_read_that_requires_one()
    {
        var session = new ScriptedSession { Document = null };
        var facade = Facade(session, ServerToolMetadata.Descriptors);

        var result = await facade.InvokeAsync("revit_read_spatial_rooms", Args("""{"name_contains":"Studio"}"""), CancellationToken.None);

        Assert.False((bool)result["ok"]!);
        Assert.Equal("NO_ACTIVE_DOCUMENT", result["code"]);
        Assert.DoesNotContain(session.Calls, call => call.Tool == "revit_read_spatial_rooms");
    }

    [Theory]
    [InlineData("""{"document_id":"doc-forged","name_contains":"Studio"}""", "argument_not_allowed")]
    [InlineData("""{"instance_id":"other-revit"}""", "argument_not_allowed")]
    [InlineData("""{"script":"rm -rf"}""", "invalid_arguments")]
    public async Task Malformed_or_identity_arguments_are_rejected_before_mcp(string json, string code)
    {
        var session = new ScriptedSession { Document = "doc-electrical" };
        var facade = Facade(session, ServerToolMetadata.Descriptors);

        var result = await facade.InvokeAsync("revit_read_spatial_rooms", Args(json), CancellationToken.None);

        Assert.False((bool)result["ok"]!);
        Assert.Equal(code, result["code"]);
        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task Server_validation_errors_reach_the_model_unchanged()
    {
        var session = new ScriptedSession { Document = "doc-electrical", Fail = ("INVALID_REQUEST", "The tool request contains unexpected properties.") };
        var facade = Facade(session, ServerToolMetadata.Descriptors);

        var result = await facade.InvokeAsync("revit_read_spatial_rooms", Args("""{"limit":0}"""), CancellationToken.None);

        Assert.Equal("INVALID_REQUEST", result["code"]);
    }

    [Fact]
    public async Task A_ten_thousand_character_result_reaches_the_model_whole()
    {
        var rooms = string.Join(",", Enumerable.Range(0, 6).Select(index => "{\"name\":\"Studio " + index + "\",\"boundary\":\"" + new string('x', 1_700) + "\"}"));
        var session = new ScriptedSession { Document = "doc-electrical", Result = "{\"items\":[" + rooms + "],\"truncated\":false}" };
        var facade = Facade(session, ServerToolMetadata.Descriptors);

        var result = await facade.InvokeAsync("revit_read_spatial_rooms", Args("""{"name_contains":"Studio"}"""), CancellationToken.None);

        Assert.True((bool)result["ok"]!);
        var items = ((System.Text.Json.Nodes.JsonNode)result["result"]!)["items"]!.AsArray();
        Assert.Equal(6, items.Count);
    }

    [Fact]
    public async Task An_oversized_result_is_refused_explicitly_not_cut()
    {
        var session = new ScriptedSession
        {
            Document = "doc-electrical",
            Result = "{\"items\":[\"" + new string('x', AssistantMcpReadFacade.MaxResultCharacters) + "\"],\"truncated\":false}",
        };
        var facade = Facade(session, ServerToolMetadata.Descriptors);

        var result = await facade.InvokeAsync("revit_read_spatial_rooms", Args("""{"limit":100}"""), CancellationToken.None);

        Assert.False((bool)result["ok"]!);
        Assert.Equal("result_too_large", result["code"]);
        Assert.Contains("smaller limit", (string)result["message"]!, StringComparison.Ordinal);
        Assert.False(result.ContainsKey("result"));
    }

    [Fact]
    public async Task A_tool_removed_from_the_server_is_not_exposed_and_cannot_be_called()
    {
        var withoutRooms = ServerToolMetadata.Descriptors.Where(tool => tool.Name != "revit_read_spatial_rooms").ToArray();
        var session = new ScriptedSession { Document = "doc-electrical" };
        var facade = Facade(session, withoutRooms);

        Assert.False(facade.IsExposed("revit_read_spatial_rooms"));
        var result = await facade.InvokeAsync("revit_read_spatial_rooms", null, CancellationToken.None);
        Assert.Equal("tool_not_allowed", result["code"]);
        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task Write_tools_cannot_be_invoked_through_the_generic_facade()
    {
        var session = new ScriptedSession { Document = "doc-electrical" };
        var facade = Facade(session, ServerToolMetadata.Descriptors);
        foreach (var write in TrustedWrites)
        {
            var result = await facade.InvokeAsync(write, Args("""{"intent_ref":"intent-1"}"""), CancellationToken.None);
            Assert.Equal("tool_not_allowed", result["code"]);
        }

        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task Copilot_function_carries_the_server_schema_and_calls_the_facade()
    {
        var session = new ScriptedSession { Document = "doc-electrical" };
        var facade = Facade(session, ServerToolMetadata.Descriptors);
        var tools = GitHubCopilotSessionBlueprint.CreateTools(
            facade,
            new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors),
            new MepDevicePlacementProposalTool(session, InstanceId, new MepDevicePlacementProposalStore(), static () => null),
            new RoomPatternProposalTool(session, InstanceId, new RoomPatternStore(), static () => null),
            new BimItSkillTool(() => null));
        var rooms = tools.Single(tool => tool.Name == "revit_read_spatial_rooms");
        Assert.Contains("name_contains", rooms.JsonSchema.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(ServerToolMetadata.Get("revit_read_spatial_rooms").Description, rooms.Description);
        Assert.DoesNotContain(tools, tool => TrustedWrites.Contains(tool.Name));
        Assert.DoesNotContain(tools, tool => BimItAgentReadTools.Names.Contains(tool.Name));

        var result = await rooms.InvokeAsync(new AIFunctionArguments { ["name_contains"] = Json("\"Studio\"") });

        Assert.True(((JsonElement)result!).GetProperty("ok").GetBoolean());
        Assert.Equal("doc-electrical", session.Calls.Single(call => call.Tool == "revit_read_spatial_rooms").Arguments["document_id"]);
    }

    [Fact]
    public void Session_config_refuses_a_hand_made_read_or_a_write()
    {
        var directory = Directory.CreateTempSubdirectory("bimit-read-surface-").FullName;
        try
        {
            var session = new ScriptedSession();
            var tools = GitHubCopilotSessionBlueprint.CreateTools(
                Facade(session, ServerToolMetadata.Descriptors),
                new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors),
                new MepDevicePlacementProposalTool(session, InstanceId, new MepDevicePlacementProposalStore(), static () => null),
                new RoomPatternProposalTool(session, InstanceId, new RoomPatternStore(), static () => null),
                new BimItSkillTool(() => null)).ToList();
            var config = GitHubCopilotSessionBlueprint.CreateSessionConfig(directory, tools);

            // The model has no file tools, so a spilled temp-file reference would leave it with a partial answer.
            Assert.NotNull(config.LargeOutput);
            Assert.False(config.LargeOutput!.Enabled);

            var forged = AIFunctionFactory.Create(() => "x", "revit_apply_parameter_updates");
            Assert.Throws<ArgumentException>(() => GitHubCopilotSessionBlueprint.CreateSessionConfig(directory, [.. tools, forged]));
            var handmade = AIFunctionFactory.Create(() => "x", "revit_get_everything");
            Assert.Throws<ArgumentException>(() => GitHubCopilotSessionBlueprint.CreateSessionConfig(directory, [.. tools, handmade]));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Read_operation_tools_are_discovered_without_an_assistant_catalogue()
    {
        var facade = Facade(new ScriptedSession(), ServerToolMetadata.Descriptors);
        var lookup = facade.Tools.Single(tool => tool.Name == "revit_lookup");
        Assert.Contains("does not describe the Revit API", lookup.Description, StringComparison.Ordinal);
        Assert.False(lookup.InjectsDocument);
        Assert.False(lookup.RequiresDocument);
        Assert.Equal(
            ["contract_version", "limit", "offset", "operation", "query"],
            lookup.Properties.Order(StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("instance_id", lookup.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("document_id", lookup.ProviderSchema.GetRawText(), StringComparison.Ordinal);

        var read = facade.Tools.Single(tool => tool.Name == "revit_read");
        Assert.True(read.InjectsDocument);
        Assert.True(read.RequiresDocument);
        Assert.Equal(
            ["contract_version", "cursor", "inputs", "operation", "page_size"],
            read.Properties.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(
            ["contract_version", "inputs", "operation"],
            read.ProviderSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()!).Order(StringComparer.Ordinal).ToArray());
        Assert.False(read.ProviderSchema.GetProperty("properties").GetProperty("inputs").TryGetProperty("additionalProperties", out _));
        Assert.DoesNotContain("instance_id", read.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("document_id", read.ProviderSchema.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Shipped_model_query_skill_names_only_tools_the_assistant_now_exposes()
    {
        var skill = File.ReadAllText(Path.Combine(SkillRegistryTests.RepoRoot(), "skills", "built-in", "revit-model-query", "SKILL.md"));
        var facade = Facade(new ScriptedSession(), ServerToolMetadata.Descriptors);
        var named = System.Text.RegularExpressions.Regex.Matches(skill, "`(revit_[a-z_]+)`").Select(match => match.Groups[1].Value).Distinct().ToArray();
        Assert.Contains("revit_read_spatial_rooms", named);
        Assert.All(named, name => Assert.True(facade.IsExposed(name), name));
        Assert.DoesNotContain("bimit_", skill, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mcp_read_activity_follows_the_invocation_and_hides_arguments()
    {
        var sink = new RecordingSink();
        var bus = new AssistantActivityBus();
        bus.Bind(sink);
        var session = new ScriptedSession();
        var facade = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, bus);

        await facade.InvokeAsync("revit_get_context", null, CancellationToken.None);
        Assert.Equal(new[] { "revit_get_context", "revit_get_context" }, sink.Items.Select(item => item.Tool).ToArray());
        Assert.Equal("Reading model context", sink.Items[0].Label);
        Assert.Equal("Read model context", sink.Items[1].Label);

        sink.Items.Clear();
        var secret = "do-not-show-argument";
        await facade.InvokeAsync(
            "revit_read",
            Args($$$"""{"operation":"project.user_worksets","contract_version":"1","inputs":{"note":"{{{secret}}}"}}"""),
            CancellationToken.None);
        Assert.Equal(new[] { "revit_read", "revit_read" }, sink.Items.Select(item => item.Tool).ToArray());
        Assert.Equal(new[] { "Reading Revit data", "Read Revit data" }, sink.Items.Select(item => item.Label).ToArray());
        Assert.DoesNotContain(sink.Items, item => item.Label.Contains(secret, StringComparison.Ordinal));
        Assert.Contains(session.Calls, call => call.Tool == "revit_get_context");
        Assert.DoesNotContain(sink.Items, item => item.Tool == "revit_get_context");

        sink.Items.Clear();
        await facade.InvokeAsync("revit_apply_parameter_updates", Args("""{"intent_ref":"intent-1"}"""), CancellationToken.None);
        Assert.Empty(sink.Items);
        Assert.False(AssistantIpc.IsModelToolName("revit_apply_parameter_updates"));
        Assert.False(AssistantIpc.GrantsApprovalAuthority);

        bus.Clear();
        await facade.InvokeAsync("revit_get_warnings", null, CancellationToken.None);
        Assert.Empty(sink.Items);
        var next = new RecordingSink();
        bus.Bind(next);
        await facade.InvokeAsync("revit_lookup", null, CancellationToken.None);
        Assert.Equal("Discovering Revit capabilities", next.Items[0].Label);
        Assert.Equal("Discovered Revit capabilities", next.Items[1].Label);
        Assert.DoesNotContain(next.Items, item => item.Label.Contains("instance_id", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Failed_mcp_read_never_completes_the_activity()
    {
        var sink = new RecordingSink();
        var bus = new AssistantActivityBus();
        bus.Bind(sink);
        var session = new ScriptedSession { Fail = ("read_failed", "secret-argument") };
        var facade = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors, bus);

        var failed = await facade.InvokeAsync("revit_lookup", null, CancellationToken.None);
        Assert.Equal("read_failed", failed["code"]);
        AssertOnlyStarted(sink, "revit_lookup");

        sink.Items.Clear();
        session.Fail = null;
        session.Throw = new InvalidOperationException("secret-argument");
        await Assert.ThrowsAsync<InvalidOperationException>(() => facade.InvokeAsync("revit_get_context", null, CancellationToken.None));
        AssertOnlyStarted(sink, "revit_get_context");

        sink.Items.Clear();
        session.Throw = null;
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => facade.InvokeAsync("revit_lookup", null, cancelled.Token));
        AssertOnlyStarted(sink, "revit_lookup");

        sink.Items.Clear();
        await facade.InvokeAsync("revit_apply_parameter_updates", Args("""{"intent_ref":"secret-argument"}"""), CancellationToken.None);
        Assert.Empty(sink.Items);
        Assert.False(AssistantIpc.GrantsApprovalAuthority);
    }

    private static void AssertOnlyStarted(RecordingSink sink, string tool)
    {
        var activity = Assert.Single(sink.Items);
        Assert.Equal(AssistantActivityState.Started, activity.State);
        Assert.Equal(tool, activity.Tool);
        Assert.DoesNotContain("secret-argument", activity.Label, StringComparison.Ordinal);
    }

    private static AssistantMcpReadFacade Facade(IAssistantToolSession session, IReadOnlyList<AssistantMcpToolDescriptor> descriptors)
        => new(session, InstanceId, descriptors);

    private sealed class RecordingSink : IAssistantActivitySink
    {
        public List<AssistantActivity> Items { get; } = [];

        public void Report(AssistantActivity activity) => Items.Add(activity);
    }

    private static IReadOnlyDictionary<string, object?> Args(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => (object?)property.Value.Clone());
    }

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed class ScriptedSession : IAssistantToolSession
    {
        public string? Document { get; set; } = "doc-default";

        public (string Code, string Message)? Fail { get; set; }

        public Exception? Throw { get; set; }

        public List<(string Tool, IReadOnlyDictionary<string, object?> Arguments)> Calls { get; } = [];

        public Task<AssistantMcpReadiness> InitializeAsync(CancellationToken cancellationToken)
            => Task.FromResult(new AssistantMcpReadiness(true, 0, [], null));

        public Task<AssistantToolCall> CallAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
        {
            Calls.Add((toolName, arguments));
            cancellationToken.ThrowIfCancellationRequested();
            if (Throw is not null)
            {
                throw Throw;
            }

            if (toolName == "revit_get_context")
            {
                var document = Document is null ? "null" : "{\"title\":\"Doc\",\"document_id\":\"" + Document + "\"}";
                return Task.FromResult(new AssistantToolCall(false, null, null, Json("{\"document\":" + document + ",\"active_view\":null}")));
            }

            if (Fail is var (code, message))
            {
                return Task.FromResult(new AssistantToolCall(true, code, message, null));
            }

            return Task.FromResult(new AssistantToolCall(false, null, null, Json(Result)));
        }

        public string Result { get; set; } = "{\"items\":[],\"truncated\":false}";
    }
}
