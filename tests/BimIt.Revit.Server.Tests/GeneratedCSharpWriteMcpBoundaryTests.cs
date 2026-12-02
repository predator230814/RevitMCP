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
