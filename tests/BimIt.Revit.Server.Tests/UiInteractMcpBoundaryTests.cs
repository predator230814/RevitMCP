using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using BimIt.Revit.Server;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Xunit;

namespace BimIt.Revit.Server.Tests;

public sealed class UiInteractMcpBoundaryTests
{
    [Fact]
    public void Annotations_say_ui_effect_not_read_and_not_persistent_mutation()
    {
        var tool = Create(new FakeDiscovery(), new RecordingBridgeClientFactory()).ProtocolTool;

        Assert.Equal("revit_ui_interact", tool.Name);
        Assert.False(tool.Annotations!.ReadOnlyHint);
        Assert.False(tool.Annotations.DestructiveHint);
        Assert.True(tool.Annotations.IdempotentHint);
        Assert.False(tool.Annotations.OpenWorldHint);
        Assert.False(string.IsNullOrWhiteSpace(tool.Title));
        Assert.Contains("no transaction", tool.Description, StringComparison.Ordinal);
        Assert.Contains("never truncated", tool.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Input_schema_is_closed_and_publishes_the_bound()
    {
        var schema = Create(new FakeDiscovery(), new RecordingBridgeClientFactory()).ProtocolTool.InputSchema;

        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(new[] { "action" }, schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
        var properties = schema.GetProperty("properties");
        Assert.Equal(
            new[] { "action", "document_id", "element_refs", "instance_id", "linked_element_refs" },
            properties.EnumerateObject().Select(item => item.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            new[] { "select", "clear_selection", "focus" },
            properties.GetProperty("action").GetProperty("enum").EnumerateArray().Select(item => item.GetString()));
        var refs = properties.GetProperty("element_refs");
        Assert.Equal(UiInteractBounds.MaxElementRefs, refs.GetProperty("maxItems").GetInt32());
        Assert.Equal(1, refs.GetProperty("minItems").GetInt32());
        Assert.Equal(UiInteractBounds.MaxElementRefLength, refs.GetProperty("items").GetProperty("maxLength").GetInt32());
        var linked = properties.GetProperty("linked_element_refs");
        Assert.Equal(UiInteractBounds.MaxElementRefs, linked.GetProperty("maxItems").GetInt32());
        Assert.Equal(1, linked.GetProperty("minItems").GetInt32());
        Assert.Equal(UiInteractBounds.MaxElementRefLength, linked.GetProperty("items").GetProperty("maxLength").GetInt32());
        Assert.Equal(new[] { "action" }, schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task An_oversized_request_gets_the_bound_error_with_counts_before_any_bridge_call()
    {
        var discovery = new FakeDiscovery();
        var factory = new RecordingBridgeClientFactory();
        var tool = Create(discovery, factory);
        var refs = Enumerable.Range(0, UiInteractBounds.MaxElementRefs + 1).Select(index => "r" + index).ToArray();

        var result = await McpToolInvoke.InvokeAsync(tool, new Dictionary<string, JsonElement>
        {
            ["action"] = Json("select"),
            ["document_id"] = Json("doc"),
            ["element_refs"] = JsonSerializer.SerializeToElement(refs),
        });

        Assert.True(result.IsError);
        using var body = JsonDocument.Parse(result.Content.OfType<TextContentBlock>().Single().Text!);
        Assert.Equal(CapabilityErrorCodes.UiInteractionTooManyTargets, body.RootElement.GetProperty("code").GetString());
        Assert.Equal(refs.Length, body.RootElement.GetProperty("details").GetProperty("requested_count").GetInt32());
        Assert.Equal(UiInteractBounds.MaxElementRefs, body.RootElement.GetProperty("details").GetProperty("max_element_refs").GetInt32());
        Assert.Equal(0, discovery.CallCount);
        Assert.Empty(factory.RequestedPipes);
    }

    [Fact]
    public async Task Unknown_arguments_are_rejected_by_the_strict_schema()
    {
        var tool = Create(new FakeDiscovery(), new RecordingBridgeClientFactory());
        var result = await McpToolInvoke.InvokeAsync(tool, new Dictionary<string, JsonElement>
        {
            ["action"] = Json("select"),
            ["document_id"] = Json("doc"),
            ["element_refs"] = JsonSerializer.SerializeToElement(new[] { "a" }),
            ["view"] = Json("3D"),
        });

        Assert.True(result.IsError);
    }

    [Fact]
    public async Task Protocol_31_host_receives_the_request_unchanged_and_the_result_is_returned()
    {
        UiInteractRequest? seen = null;
        var (discovery, factory) = Host(31, (request, _, _) =>
        {
            seen = request;
            return Task.FromResult(Result(request));
        });

        var outcome = await new UiInteractApplicationService(discovery, factory, new ServerTimeouts())
            .ExecuteAsync(null, new UiInteractRequest { Action = "select", DocumentId = "doc", ElementRefs = ["a", "a", "b"] }, CancellationToken.None);

        Assert.True(outcome.IsSuccess);
        Assert.Equal(new[] { "a", "a", "b" }, seen!.ElementRefs);
        Assert.Equal("doc", seen.DocumentId);
        Assert.Equal(3, outcome.Result!.RequestedCount);
        Assert.Equal(new ServerTimeouts().CapabilityTimeout, factory.Clients.Single().LastUiInteractTimeout);
    }

    [Fact]
    public async Task Protocol_32_host_receives_linked_refs_in_their_own_list_and_the_linked_result_fields_are_returned()
    {
        UiInteractRequest? seen = null;
        var (discovery, factory) = Host(32, (request, _, _) =>
        {
            seen = request;
            return Task.FromResult(new UiInteractResult
            {
                Context = new UiInteractContext { InstanceId = "host", DocumentId = "doc" },
                Action = "select",
                Outcome = UiInteractOutcomes.Selected,
                RequestedCount = 1,
                UniqueCount = 1,
                DuplicateCount = 0,
                PreviousSelectedCount = 0,
                SelectedCount = 1,
                DocumentChanged = false,
                LinkedUniqueCount = 2,
                LinkedSelectedCount = 2,
                PreviousLinkedSelectedCount = 0,
            });
        });

        var outcome = await new UiInteractApplicationService(discovery, factory, new ServerTimeouts()).ExecuteAsync(
            null,
            new UiInteractRequest { Action = "select", DocumentId = "doc", ElementRefs = ["h"], LinkedElementRefs = ["le1.0123456789ab.x", "le1.0123456789ab.y"] },
            CancellationToken.None);

        Assert.True(outcome.IsSuccess);
        Assert.Equal(new[] { "h" }, seen!.ElementRefs);
        Assert.Equal(new[] { "le1.0123456789ab.x", "le1.0123456789ab.y" }, seen.LinkedElementRefs);
        Assert.Equal(2, outcome.Result!.LinkedSelectedCount);
    }

    [Fact]
    public async Task A_linked_request_on_a_protocol_31_add_in_is_refused_before_the_call_but_a_host_request_still_runs()
    {
        var (discovery, factory) = Host(31, (request, _, _) => Task.FromResult(Result(request)));
        var service = new UiInteractApplicationService(discovery, factory, new ServerTimeouts());

        var refused = await service.ExecuteAsync(
            null,
            new UiInteractRequest { Action = "select", DocumentId = "doc", LinkedElementRefs = ["le1.0123456789ab.x"] },
            CancellationToken.None);
        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, refused.ErrorCode);
        Assert.Equal(UiInteractApplicationService.LinkedProtocolRequiredMessage, refused.ErrorMessage);
        Assert.Equal(0, factory.Clients.Single().UiInteractCalls);

        var legacy = await service.ExecuteAsync(
            null,
            new UiInteractRequest { Action = "select", DocumentId = "doc", ElementRefs = ["a"] },
            CancellationToken.None);
        Assert.True(legacy.IsSuccess);
    }

    [Fact]
    public async Task The_bound_counts_element_refs_and_linked_element_refs_together_before_any_bridge_call()
    {
        var discovery = new FakeDiscovery();
        var factory = new RecordingBridgeClientFactory();
        var tool = Create(discovery, factory);
        var half = UiInteractBounds.MaxElementRefs / 2;

        var result = await McpToolInvoke.InvokeAsync(tool, new Dictionary<string, JsonElement>
        {
            ["action"] = Json("select"),
            ["document_id"] = Json("doc"),
            ["element_refs"] = JsonSerializer.SerializeToElement(Enumerable.Range(0, half).Select(index => "r" + index).ToArray()),
            ["linked_element_refs"] = JsonSerializer.SerializeToElement(Enumerable.Range(0, half + 1).Select(index => "le1.0123456789ab.l" + index).ToArray()),
        });

        Assert.True(result.IsError);
        using var body = JsonDocument.Parse(result.Content.OfType<TextContentBlock>().Single().Text!);
        Assert.Equal(CapabilityErrorCodes.UiInteractionTooManyTargets, body.RootElement.GetProperty("code").GetString());
        Assert.Equal(half * 2 + 1, body.RootElement.GetProperty("details").GetProperty("requested_count").GetInt32());
        Assert.Equal(0, discovery.CallCount);
        Assert.Empty(factory.RequestedPipes);
    }
    [Theory]
    [InlineData(30)]
    [InlineData(29)]
    [InlineData(25)]
    public async Task An_older_add_in_is_incompatible_and_nothing_is_called(int selected)
    {
        var (discovery, factory) = Host(selected, (_, _, _) => throw new InvalidOperationException("must not be called"));

        var outcome = await new UiInteractApplicationService(discovery, factory, new ServerTimeouts())
            .ExecuteAsync(null, new UiInteractRequest { Action = "clear_selection" }, CancellationToken.None);

        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, outcome.ErrorCode);
        Assert.Equal(UiInteractApplicationService.ProtocolRequiredMessage, outcome.ErrorMessage);
        Assert.Equal(0, factory.Clients.Single().UiInteractCalls);
    }

    [Fact]
    public async Task With_several_hosts_an_unspecified_target_prefers_the_protocol_31_one()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(TestSupport.Ready("old", "pipe-old", protocolVersion: 30));
        discovery.Instances.Add(TestSupport.Ready("new", "pipe-new", protocolVersion: 31));
        var resolution = InstanceTargetResolver.ResolveForUiInteract(await discovery.DiscoverAsync(CancellationToken.None), null);
        Assert.Equal("new", resolution.Target!.Registration!.InstanceId);
    }

    [Theory]
    [InlineData(CapabilityErrorCodes.UiInteractionTargetsUnresolved)]
    [InlineData(CapabilityErrorCodes.DocumentContextChanged)]
    [InlineData(CapabilityErrorCodes.UiInteractionUnverified)]
    [InlineData(CapabilityErrorCodes.UiInteractionViewUnsupported)]
    [InlineData(CapabilityErrorCodes.InvalidUiInteraction)]
    [InlineData(CapabilityErrorCodes.NoActiveDocument)]
    public async Task Capability_errors_keep_their_code_message_and_details(string code)
    {
        var details = JsonSerializer.SerializeToElement(new { unresolved_count = 2 });
        var (discovery, factory) = Host(31, (_, _, _) => throw new BridgeException(code, "specific message", details));

        var outcome = await new UiInteractApplicationService(discovery, factory, new ServerTimeouts())
            .ExecuteAsync("host", new UiInteractRequest { Action = "focus", DocumentId = "doc", ElementRefs = ["a"] }, CancellationToken.None);

        Assert.Equal(code, outcome.ErrorCode);
        Assert.Equal("specific message", outcome.ErrorMessage);
        Assert.Equal(2, outcome.Details!.Value.GetProperty("unresolved_count").GetInt32());
    }

    [Fact]
    public async Task A_transport_failure_is_instance_unavailable()
    {
        var (discovery, factory) = Host(31, (_, _, _) => throw new IOException("pipe broke"));
        var outcome = await new UiInteractApplicationService(discovery, factory, new ServerTimeouts())
            .ExecuteAsync("host", new UiInteractRequest { Action = "clear_selection" }, CancellationToken.None);
        Assert.Equal(McpToolErrorCodes.InstanceUnavailable, outcome.ErrorCode);
    }

    [Fact]
    public void The_server_registers_the_tool_after_the_generated_write_tools()
    {
        var root = RepoRoot();
        var host = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Server", "ServerHost.cs"));
        var apply = host.IndexOf(".WithApplyGeneratedCSharpWriteTool()", StringComparison.Ordinal);
        var ui = host.IndexOf(".WithUiInteractTool()", StringComparison.Ordinal);
        Assert.True(apply >= 0 && ui > apply);

        // CAP-0022 opens no transaction and has no intent or approval path on the Server side either.
        var source = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Server", "UiInteractMcp.cs"));
        Assert.DoesNotContain("IntentRef", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Approval", source, StringComparison.Ordinal);
    }

    private static (FakeDiscovery Discovery, RecordingBridgeClientFactory Factory) Host(
        int protocol,
        Func<UiInteractRequest, TimeSpan, CancellationToken, Task<UiInteractResult>> interact)
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(TestSupport.Ready("host", "pipe", protocolVersion: protocol));
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (pipe, _, _) =>
            {
                var registration = TestSupport.CreateRegistration("host", pipe);
                return Task.FromResult(new RecordingBridgeClient
                {
                    Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(registration, protocol)),
                    UiInteract = interact,
                });
            }
        };
        return (discovery, factory);
    }

    private static UiInteractResult Result(UiInteractRequest request)
    {
        var refs = request.ElementRefs ?? [];
        var unique = refs.Distinct(StringComparer.Ordinal).Count();
        return new UiInteractResult
        {
            Context = new UiInteractContext { InstanceId = "host", DocumentId = request.DocumentId ?? "doc" },
            Action = request.Action!,
            Outcome = UiInteractOutcomes.Selected,
            RequestedCount = refs.Count,
            UniqueCount = unique,
            DuplicateCount = refs.Count - unique,
            PreviousSelectedCount = 0,
            SelectedCount = unique,
            DocumentChanged = false,
        };
    }

    private static McpServerTool Create(FakeDiscovery discovery, RecordingBridgeClientFactory factory)
    {
        var services = new ServiceCollection();
        services.AddSingleton(new UiInteractApplicationService(discovery, factory, new ServerTimeouts()));
        services.AddSingleton<UiInteractMcpTools>();
        return UiInteractToolRegistration.Create(services.BuildServiceProvider());
    }

    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(text));
        return document.RootElement.Clone();
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }
}
