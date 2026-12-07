using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using BimIt.Revit.Contracts;
using BimIt.Revit.Server;
using Xunit;

namespace BimIt.Revit.Server.Tests;

public sealed class GetSelectionMcpBoundaryTests
{
    [Fact]
    public void Input_and_output_schemas_are_closed()
    {
        var tool = CreateProtocolTool();
        var input = tool.InputSchema;
        Assert.False(input.GetProperty("additionalProperties").GetBoolean());
        Assert.False(input.TryGetProperty("required", out _));
        Assert.Equal(
            new[] { "instance_id", "document_id", "limit", "include_linked" },
            input.GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray());
        TestSupport.AssertOptionalNullableInstanceId(input.GetProperty("properties").GetProperty("instance_id"));
        TestSupport.AssertOptionalNullableInstanceId(input.GetProperty("properties").GetProperty("document_id"));
        var limit = input.GetProperty("properties").GetProperty("limit");
        Assert.Equal("integer", limit.GetProperty("type").GetString());
        Assert.Equal(25, limit.GetProperty("default").GetInt32());
        Assert.Equal(1, limit.GetProperty("minimum").GetInt32());
        Assert.Equal(100, limit.GetProperty("maximum").GetInt32());
        Assert.Equal(new[] { "boolean", "null" }, input.GetProperty("properties").GetProperty("include_linked").GetProperty("type").EnumerateArray().Select(value => value.GetString()).ToArray());

        var output = tool.OutputSchema!.Value;
        Assert.False(output.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(
            new[] { "context", "selected_count", "truncated", "element_refs" },
            output.GetProperty("required").EnumerateArray().Select(value => value.GetString()).ToArray());
        var context = output.GetProperty("properties").GetProperty("context");
        Assert.False(context.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(
            new[] { "instance_id", "document_id" },
            context.GetProperty("required").EnumerateArray().Select(value => value.GetString()).ToArray());
        var refs = output.GetProperty("properties").GetProperty("element_refs");
        Assert.Equal(100, refs.GetProperty("maxItems").GetInt32());
        Assert.Equal("string", refs.GetProperty("items").GetProperty("type").GetString());
        Assert.False(refs.GetProperty("items").TryGetProperty("format", out _));
        Assert.False(refs.GetProperty("items").TryGetProperty("minLength", out _));

        // The linked block is optional so a legacy host-only result stays valid and byte-identical.
        Assert.DoesNotContain("linked", output.GetProperty("required").EnumerateArray().Select(value => value.GetString()), StringComparer.Ordinal);
        var linked = output.GetProperty("properties").GetProperty("linked");
        Assert.False(linked.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(
            new[] { "empty", "host", "linked", "mixed" },
            linked.GetProperty("properties").GetProperty("selection_kind").GetProperty("enum").EnumerateArray().Select(value => value.GetString()).ToArray());
        Assert.Equal(100, linked.GetProperty("properties").GetProperty("linked_element_refs").GetProperty("maxItems").GetInt32());
    }

    [Theory]
    [InlineData("unexpected", "true")]
    [InlineData("instanceId", "\"only\"")]
    [InlineData("documentId", "\"doc\"")]
    [InlineData("maxElements", "10")]
    [InlineData("instance_id", "1")]
    [InlineData("document_id", "1")]
    [InlineData("limit", "1.5")]
    [InlineData("limit", "0")]
    [InlineData("limit", "101")]
    public async Task Malformed_input_is_invalid_request_before_discovery(string name, string json)
    {
        var (tool, discovery, factory) = CreateInvocableTool(ready: true);
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            [name] = TestSupport.JsonValue(json)
        };

        var result = await McpToolInvoke.InvokeAsync(tool, arguments);

        AssertInvalidRequest(result);
        Assert.DoesNotContain("INVALID_SELECTION", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text, StringComparison.Ordinal);
        Assert.Equal(0, discovery.CallCount);
        Assert.Empty(factory.RequestedPipes);
    }

    [Theory]
    [InlineData("""{ "instance_id": null, "document_id": null }""")]
    [InlineData("""{ "document_id": "" }""")]
    [InlineData("""{ "document_id": " " }""")]
    [InlineData("{}")]
    [InlineData("""{ "limit": 1 }""")]
    [InlineData("""{ "limit": 100 }""")]
    public async Task Accepted_input_reaches_the_capability_unchanged(string json)
    {
        var (tool, discovery, factory) = CreateInvocableTool(ready: true);
        using var document = JsonDocument.Parse(json);
        var arguments = document.RootElement.EnumerateObject().ToDictionary(
            property => property.Name,
            property => property.Value.Clone(),
            StringComparer.Ordinal);

        var result = await McpToolInvoke.InvokeAsync(tool, arguments);

        Assert.False(result.IsError);
        Assert.Empty(result.Content);
        Assert.True(result.StructuredContent.HasValue);
        Assert.Equal(1, discovery.CallCount);
        var request = factory.Clients[0].LastGetSelectionRequest!;
        if (document.RootElement.TryGetProperty("document_id", out var documentId) && documentId.ValueKind == JsonValueKind.String)
        {
            Assert.Equal(documentId.GetString(), request.DocumentId);
        }
        else
        {
            Assert.Null(request.DocumentId);
        }

        if (document.RootElement.TryGetProperty("limit", out var limit))
        {
            Assert.Equal(limit.GetInt32(), request.Limit);
        }
        else
        {
            Assert.Null(request.Limit);
        }

        var structured = result.StructuredContent!.Value;
        Assert.Equal(["z-ref", "a-ref"], structured.GetProperty("element_refs").EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.Equal(4, structured.GetProperty("selected_count").GetInt32());
        Assert.True(structured.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task Include_linked_reaches_the_capability_and_the_linked_block_is_returned_on_protocol_32()
    {
        var (tool, _, factory) = CreateInvocableTool(ready: true, selectedVersion: 32, linked: new LinkedSelectionInfo
        {
            SelectionKind = LinkedSelectionKinds.Mixed,
            SelectedCount = 2,
            Truncated = false,
            LinkedElementRefs = ["le1.0123456789ab.abc"],
            UnsupportedCount = 1,
            UnsupportedReasons = new Dictionary<string, int> { [LinkedSelectionUnsupportedReasons.Subelement] = 1 },
        });
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["include_linked"] = TestSupport.JsonValue("true") };

        var result = await McpToolInvoke.InvokeAsync(tool, arguments);

        Assert.False(result.IsError);
        Assert.True(factory.Clients[0].LastGetSelectionRequest!.IncludeLinked);
        var structured = result.StructuredContent!.Value;
        Assert.Equal(["z-ref", "a-ref"], structured.GetProperty("element_refs").EnumerateArray().Select(item => item.GetString()!).ToArray());
        var linked = structured.GetProperty("linked");
        Assert.Equal("mixed", linked.GetProperty("selection_kind").GetString());
        Assert.Equal(["le1.0123456789ab.abc"], linked.GetProperty("linked_element_refs").EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.Equal(1, linked.GetProperty("unsupported_reasons").GetProperty("subelement").GetInt32());
    }

    [Fact]
    public async Task A_legacy_call_never_asks_for_linked_data_and_the_result_has_no_linked_block()
    {
        var (tool, _, factory) = CreateInvocableTool(ready: true, selectedVersion: 32);

        var result = await McpToolInvoke.InvokeAsync(tool, new Dictionary<string, JsonElement>(StringComparer.Ordinal));

        Assert.False(result.IsError);
        Assert.Null(factory.Clients[0].LastGetSelectionRequest!.IncludeLinked);
        Assert.False(result.StructuredContent!.Value.TryGetProperty("linked", out _));
    }

    [Theory]
    [InlineData(13)]
    [InlineData(30)]
    [InlineData(31)]
    public async Task Include_linked_is_refused_before_the_capability_when_the_addin_negotiated_less_than_32(int selectedVersion)
    {
        var (tool, _, factory) = CreateInvocableTool(ready: true, selectedVersion: selectedVersion);
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["include_linked"] = TestSupport.JsonValue("true") };

        var result = await McpToolInvoke.InvokeAsync(tool, arguments);

        Assert.True(result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Contains("32", text, StringComparison.Ordinal);
        Assert.Null(factory.Clients[0].LastGetSelectionRequest);
    }

    [Theory]
    [InlineData("\"yes\"")]
    [InlineData("1")]
    public async Task A_non_boolean_include_linked_is_invalid_request_before_discovery(string json)
    {
        var (tool, discovery, _) = CreateInvocableTool(ready: true, selectedVersion: 32);
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["include_linked"] = TestSupport.JsonValue(json) };

        var result = await McpToolInvoke.InvokeAsync(tool, arguments);

        AssertInvalidRequest(result);
        Assert.Equal(0, discovery.CallCount);
    }
    private static Tool CreateProtocolTool()
    {
        return CreateInvocableTool(ready: false).Tool.ProtocolTool;
    }

    private static (McpServerTool Tool, FakeDiscovery Discovery, RecordingBridgeClientFactory Factory) CreateInvocableTool(bool ready, int selectedVersion = 13, LinkedSelectionInfo? linked = null)
    {
        var discovery = new FakeDiscovery();
        RecordingBridgeClientFactory factory;
        if (ready)
        {
            discovery.Instances.Add(TestSupport.Ready("only", "pipe-only", protocolVersion: 13));
            factory = new RecordingBridgeClientFactory
            {
                Connect = (pipe, _, _) =>
                {
                    var registration = TestSupport.CreateRegistration("only", pipe);
                    return Task.FromResult(new RecordingBridgeClient
                    {
                        Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(registration, selectedProtocolVersion: selectedVersion)),
                        GetSelection = (_, _, _) => Task.FromResult(new GetSelectionResult
                        {
                            Context = new GetSelectionContext
                            {
                                InstanceId = "only",
                                DocumentId = "document-a"
                            },
                            SelectedCount = 4,
                            Truncated = true,
                            ElementRefs = ["z-ref", "a-ref"],
                            Linked = linked
                        })
                    });
                }
            };
        }
        else
        {
            factory = new RecordingBridgeClientFactory
            {
                Connect = (_, _, _) => throw new InvalidOperationException("Bridge invocation should not occur.")
            };
        }

        var application = new GetSelectionApplicationService(discovery, factory, new ServerTimeouts());
        return (GetSelectionToolRegistration.Create(new GetSelectionMcpTools(application)), discovery, factory);
    }

    private static void AssertInvalidRequest(CallToolResult result)
    {
        Assert.True(result.IsError);
        Assert.False(result.StructuredContent.HasValue);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        using var document = JsonDocument.Parse(text.Text);
        Assert.Equal(McpToolErrorCodes.InvalidRequest, document.RootElement.GetProperty("code").GetString());
        Assert.Equal(ToolErrorMessages.InvalidRequest, document.RootElement.GetProperty("message").GetString());
        Assert.DoesNotContain("System.", text.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("revit.get_selection", text.Text, StringComparison.Ordinal);
    }
}
