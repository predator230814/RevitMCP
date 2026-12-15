using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace BimIt.Revit.Server;

internal static class CaptureWorkingSetToolRegistration
{
    public static IMcpServerBuilder WithCaptureWorkingSetTool(this IMcpServerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<McpServerTool>(Create);
        return builder;
    }

    public static McpServerTool Create(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return Create(services.GetRequiredService<CaptureWorkingSetMcpTools>(), services);
    }

    public static McpServerTool Create(CaptureWorkingSetMcpTools tools, IServiceProvider? services = null)
    {
        ArgumentNullException.ThrowIfNull(tools);
        var tool = McpServerTool.Create(
            tools.CaptureAsync,
            new McpServerToolCreateOptions
            {
                Name = CaptureWorkingSetToolMetadata.Name,
                Title = CaptureWorkingSetToolMetadata.Title,
                Description = CaptureWorkingSetToolMetadata.Description,
                ReadOnly = false,
                Destructive = false,
                Idempotent = false,
                OpenWorld = false,
                UseStructuredContent = true,
                OutputSchema = CaptureWorkingSetJsonSchemas.Output,
                SerializerOptions = McpJson.Options,
                Services = services
            });
        tool.ProtocolTool.InputSchema = CaptureWorkingSetJsonSchemas.Input;
        return StrictInputMcpServerTool.Wrap(tool);
    }
}
