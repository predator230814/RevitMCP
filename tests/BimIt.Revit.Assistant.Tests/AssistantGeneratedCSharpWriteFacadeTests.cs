using System.Text.Json;
using BimIt.Revit.Assistant.Patterns;
using BimIt.Revit.Assistant.Providers.GitHubCopilot;
using Microsoft.Extensions.AI;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantGeneratedCSharpWriteFacadeTests
{
    private const string InstanceId = "revit-instance-trusted";

    private static readonly string[] ProductionWrites =
    [
        "revit_preview_parameter_updates",
        "revit_request_parameter_update_review",
        "revit_apply_parameter_updates",
        "revit_preview_mep_device_placements",
        "revit_request_mep_device_placement_review",
        "revit_apply_mep_device_placements",
        "revit_preview_room_pattern_placements",
    ];

    private static readonly string[] Hidden =
    [
        "shell",
        "runPython",
        "runCSharp",
        "executeRevitApi",
    ];

    [Fact]
    public void The_provider_sees_only_the_two_spike_tools_and_the_csharp_read_stays_a_read()
    {
        var session = new ScriptedSession();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var writes = new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var tools = GitHubCopilotSessionBlueprint.CreateTools(
            reads,
            writes,
            new MepDevicePlacementProposalTool(session, InstanceId, new MepDevicePlacementProposalStore(), static () => null),
            new RoomPatternProposalTool(session, InstanceId, new RoomPatternStore(), static () => null),
            new BimItSkillTool(() => null));

        Assert.Equal(AssistantAgentTests.ExpectedGeneratedCSharpWrites, writes.Tools.Select(tool => tool.Name).ToArray());
        Assert.Equal(AssistantAgentTests.ExpectedGeneratedCSharpWrites, tools.Where(tool => tool is CopilotGeneratedCSharpWriteFunction).Select(tool => tool.Name).ToArray());
        Assert.Contains(reads.Tools, tool => tool.Name == "revit_run_csharp_query");
        Assert.DoesNotContain(writes.Tools, tool => tool.Name == "revit_run_csharp_query");
        Assert.Contains(tools, tool => tool is CopilotMcpReadFunction && tool.Name == "revit_run_csharp_query");

        foreach (var name in ProductionWrites.Concat(Hidden))
        {
            Assert.False(writes.IsExposed(name));
            Assert.False(reads.IsExposed(name));
            Assert.DoesNotContain(tools, tool => tool.Name == name);
        }

        var preview = writes.Tools.Single(tool => tool.Name == "revit_preview_csharp_write");
        var apply = writes.Tools.Single(tool => tool.Name == "revit_apply_csharp_write");
        Assert.Equal(["source"], preview.Properties.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(["intent_ref"], apply.Properties.Order(StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("instance_id", preview.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("document_id", preview.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("instance_id", apply.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("document_id", apply.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("source", apply.ProviderSchema.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_model_cannot_substitute_instance_id_or_document_id()
    {
        var session = new ScriptedSession();
        var writes = new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var substituted = new Dictionary<string, object?>
        {
            ["source"] = "return 0;",
            ["instance_id"] = "other-instance",
            ["document_id"] = "other-document",
        };

        var preview = await writes.InvokeAsync("revit_preview_csharp_write", substituted, CancellationToken.None);
        var apply = await writes.InvokeAsync(
            "revit_apply_csharp_write",
            new Dictionary<string, object?> { ["intent_ref"] = "intent-1", ["document_id"] = "other-document", ["source"] = "return 1;" },
            CancellationToken.None);

        Assert.Equal(false, preview["ok"]);
        Assert.Equal("argument_not_allowed", preview["code"]);
        Assert.Equal(false, apply["ok"]);
        Assert.Equal("argument_not_allowed", apply["code"]);
        Assert.Empty(session.Calls);

        var accepted = await writes.InvokeAsync(
            "revit_preview_csharp_write",
            new Dictionary<string, object?> { ["source"] = "return 0;" },
            CancellationToken.None);
        Assert.Equal(true, accepted["ok"]);
        var previewCall = session.Calls.Single(call => call.Tool == "revit_preview_csharp_write");
        Assert.Equal(InstanceId, previewCall.Arguments["instance_id"]);
        Assert.Equal("doc-live", previewCall.Arguments["document_id"]);
        Assert.Equal("return 0;", previewCall.Arguments["source"]);

        session.Calls.Clear();
        var applied = await writes.InvokeAsync(
            "revit_apply_csharp_write",
            new Dictionary<string, object?> { ["intent_ref"] = "intent-1" },
            CancellationToken.None);
        Assert.Equal(true, applied["ok"]);
        var applyCall = session.Calls.Single(call => call.Tool == "revit_apply_csharp_write");
        Assert.Equal(InstanceId, applyCall.Arguments["instance_id"]);
        Assert.Equal("doc-live", applyCall.Arguments["document_id"]);
        Assert.Equal("intent-1", applyCall.Arguments["intent_ref"]);
        Assert.False(applyCall.Arguments.ContainsKey("source"));
    }

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed class ScriptedSession : IAssistantToolSession
    {
        public List<(string Tool, IReadOnlyDictionary<string, object?> Arguments)> Calls { get; } = [];

        public Task<AssistantMcpReadiness> InitializeAsync(CancellationToken cancellationToken)
            => Task.FromResult(new AssistantMcpReadiness(true, 0, [], null));

        public Task<AssistantToolCall> CallAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
        {
            Calls.Add((toolName, new Dictionary<string, object?>(arguments, StringComparer.Ordinal)));
            if (toolName == "revit_get_context")
            {
                return Task.FromResult(new AssistantToolCall(false, null, null, Json("{\"document\":{\"title\":\"Doc\",\"document_id\":\"doc-live\"},\"active_view\":null}")));
            }

            return Task.FromResult(new AssistantToolCall(false, null, null, Json("{\"ok\":true}")));
        }
    }
}
