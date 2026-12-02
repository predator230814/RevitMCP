using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using BimIt.Revit.Server;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Xunit;

namespace BimIt.Revit.Server.Tests;

public sealed class GeneratedCSharpWriteMcpBoundaryTests
{
    [Fact]
    public void Preview_and_apply_do_not_share_destructive_annotations()
    {
        var preview = CreatePreview().ProtocolTool;
        var apply = CreateApply().ProtocolTool;

        Assert.Equal(GeneratedCSharpWriteToolMetadata.PreviewName, preview.Name);
        Assert.False(preview.Annotations!.ReadOnlyHint);
        Assert.False(preview.Annotations.DestructiveHint);
        Assert.False(preview.Annotations.OpenWorldHint);

        Assert.Equal(GeneratedCSharpWriteToolMetadata.ApplyName, apply.Name);
        Assert.False(apply.Annotations!.ReadOnlyHint);
        Assert.True(apply.Annotations.DestructiveHint);
        Assert.False(apply.Annotations.OpenWorldHint);
    }

    [Fact]
    public async Task Protocol_27_host_is_incompatible_with_generated_write_and_names_protocol_28()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(TestSupport.Ready("host-27", "pipe-27", protocolVersion: 27));
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (pipe, _, _) =>
            {
                var registration = TestSupport.CreateRegistration("host-27", pipe);
                return Task.FromResult(new RecordingBridgeClient
                {
                    Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(registration, 27)),
                });
            }
        };
        var application = new GeneratedCSharpWriteApplicationService(discovery, factory, new ServerTimeouts());
        var outcome = await application.PreviewAsync(
            "host-27",
            new PreviewGeneratedCSharpWriteRequest { DocumentId = "doc", Source = "return new { title = \"x\" };" },
            CancellationToken.None);

        Assert.Equal(BridgeErrorCodes.ProtocolIncompatible, outcome.ErrorCode);
        Assert.Equal("The generated C# write requires bridge protocol 28.", outcome.ErrorMessage);
        Assert.DoesNotContain("protocol 27", outcome.ErrorMessage!, StringComparison.Ordinal);
    }

    [Fact]
    public void Preview_schema_uses_the_write_source_ceiling_and_cap_0020_keeps_8000()
    {
        var preview = CreatePreview().ProtocolTool.InputSchema;
        var writeMax = preview.GetProperty("properties").GetProperty("source").GetProperty("maxLength").GetInt32();
        Assert.Equal(GeneratedCSharpWriteSourceLimit.MaxCharacters, writeMax);
        Assert.Equal(32_000, writeMax);

        var read = RunCSharpQueryJsonSchemas.Input;
        var readMax = read.GetProperty("properties").GetProperty("source").GetProperty("maxLength").GetInt32();
        Assert.Equal(8_000, readMax);

        var protocol = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Compiler", "CompilerProtocol.cs"));
        var bounds = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Contracts", "GeneratedCSharpWriteSourceBounds.cs"));
        var server = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Server", "GeneratedCSharpWriteMcp.cs"));
        Assert.Contains("MaxReadSourceCharacters = 8_000", protocol, StringComparison.Ordinal);
        Assert.Contains("MaxGeneratedWriteSourceCharacters = GeneratedCSharpWriteSourceBounds.MaxCharacters", protocol, StringComparison.Ordinal);
        Assert.Contains("MaxCharacters = GeneratedCSharpWriteSourceBounds.MaxCharacters", server, StringComparison.Ordinal);
        Assert.Contains("MaxCharacters = 32_000", bounds, StringComparison.Ordinal);
        Assert.DoesNotContain("MaxCharacters = 32_000", server, StringComparison.Ordinal);
        Assert.Contains("MaxRequestBytes = 256 * 1024", protocol, StringComparison.Ordinal);
        Assert.Contains("MaxSourceCharacters = MaxReadSourceCharacters", protocol, StringComparison.Ordinal);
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

    [Fact]
    public async Task A_source_above_32000_characters_is_a_structured_too_large_error()
    {
        var source = new string('a', GeneratedCSharpWriteSourceLimit.MaxCharacters + 1);
        var tool = CreatePreview();
        var result = await McpToolInvoke.InvokeAsync(tool, new Dictionary<string, JsonElement>
        {
            ["document_id"] = Json("doc"),
            ["source"] = Json(source)
        });

        Assert.True(result.IsError);
        using var body = JsonDocument.Parse(result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Single().Text!);
        Assert.Equal("CSHARP_WRITE_SOURCE_TOO_LARGE", body.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("unexpected properties", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
        var details = body.RootElement.GetProperty("details");
        Assert.Equal(source.Length, details.GetProperty("actual_characters").GetInt32());
        Assert.Equal(GeneratedCSharpWriteSourceLimit.MaxCharacters, details.GetProperty("max_characters").GetInt32());

        var application = new GeneratedCSharpWriteApplicationService(new FakeDiscovery(), new RecordingBridgeClientFactory(), new ServerTimeouts());
        var direct = await application.PreviewAsync(null, new PreviewGeneratedCSharpWriteRequest { DocumentId = "doc", Source = source }, CancellationToken.None);
        Assert.Equal("CSHARP_WRITE_SOURCE_TOO_LARGE", direct.ErrorCode);
        Assert.Equal(source.Length, direct.Details!.Value.GetProperty("actual_characters").GetInt32());
    }

    [Fact]
    public async Task Generated_write_calls_use_120_seconds_and_cap_0020_stays_at_40()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(TestSupport.Ready("host-28", "pipe-28", protocolVersion: 28));
        var clients = new List<RecordingBridgeClient>();
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (pipe, _, _) =>
            {
                var registration = TestSupport.CreateRegistration("host-28", pipe);
                var created = new RecordingBridgeClient
                {
                    Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(registration, 28)),
                    PreviewGeneratedCSharpWrite = (_, _, _) => Task.FromException<PreviewGeneratedCSharpWriteResult>(new BridgeException("CSHARP_WRITE_DISABLED", "off")),
                    ApplyGeneratedCSharpWrite = (_, _, _) => Task.FromException<ApplyGeneratedCSharpWriteResult>(new BridgeException("CSHARP_WRITE_DISABLED", "off"))
                };
                clients.Add(created);
                return Task.FromResult(created);
            }
        };
        var application = new GeneratedCSharpWriteApplicationService(discovery, factory, new ServerTimeouts());
        var preview = await application.PreviewAsync("host-28", new PreviewGeneratedCSharpWriteRequest { DocumentId = "doc", Source = "return 1;" }, CancellationToken.None);
        var apply = await application.ApplyAsync("host-28", new ApplyGeneratedCSharpWriteRequest { DocumentId = "doc", IntentRef = "intent-1" }, CancellationToken.None);

        Assert.Equal("CSHARP_WRITE_DISABLED", preview.ErrorCode);
        Assert.Equal("CSHARP_WRITE_DISABLED", apply.ErrorCode);
        Assert.Equal(TimeSpan.FromSeconds(120), clients[0].LastPreviewGeneratedCSharpWriteTimeout);
        Assert.Equal(TimeSpan.FromSeconds(120), clients[1].LastApplyGeneratedCSharpWriteTimeout);
        Assert.Equal(TimeSpan.FromSeconds(40), new ServerTimeouts().RunCSharpQueryTimeout);
        Assert.NotEqual(new ServerTimeouts().RunCSharpQueryTimeout, new ServerTimeouts().GeneratedCSharpWriteTimeout);
    }

    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(text));
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Protocol_27_still_supports_cap_0020_query()
    {
        var discovery = new FakeDiscovery();
        discovery.Instances.Add(TestSupport.Ready("host-27", "pipe-27", protocolVersion: 27));
        var factory = new RecordingBridgeClientFactory
        {
            Connect = (pipe, _, _) =>
            {
                var registration = TestSupport.CreateRegistration("host-27", pipe);
                return Task.FromResult(new RecordingBridgeClient
                {
                    Handshake = (_, _) => Task.FromResult(TestSupport.CreateHandshake(registration, 27)),
                    RunCSharpQuery = (_, _, _) => Task.FromResult(new RunCSharpQueryResult
                    {
                        Result = JsonDocument.Parse("1").RootElement.Clone(),
                        SourceSha256 = new string('a', 64),
                        CacheKey = new string('b', 64),
                        PolicyVersion = 2,
                        RevitApi = new RunCSharpQueryApiIdentity { Name = "RevitAPI", Version = "26.5.0.0" },
                        CompileOutcome = "success",
                        DurationMs = 1,
                        ResultCharacters = 1
                    })
                });
            }
        };
        var outcome = await new RunCSharpQueryApplicationService(discovery, factory, new ServerTimeouts())
            .ExecuteAsync("host-27", new RunCSharpQueryRequest { DocumentId = "doc", Source = "return 1;" }, CancellationToken.None);

        Assert.True(outcome.IsSuccess);
        Assert.Null(outcome.ErrorCode);
    }

    private static McpServerTool CreatePreview()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new GeneratedCSharpWriteApplicationService(new FakeDiscovery(), new RecordingBridgeClientFactory(), new ServerTimeouts()));
        services.AddSingleton<GeneratedCSharpWriteMcpTools>();
        return GeneratedCSharpWriteToolRegistration.CreatePreview(services.BuildServiceProvider());
    }

    private static McpServerTool CreateApply()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new GeneratedCSharpWriteApplicationService(new FakeDiscovery(), new RecordingBridgeClientFactory(), new ServerTimeouts()));
        services.AddSingleton<GeneratedCSharpWriteMcpTools>();
        return GeneratedCSharpWriteToolRegistration.CreateApply(services.BuildServiceProvider());
    }
}
