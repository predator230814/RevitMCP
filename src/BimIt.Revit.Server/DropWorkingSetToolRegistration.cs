using BimIt.Revit.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace BimIt.Revit.Server;

internal static class DropWorkingSetToolRegistration
{
    public static IMcpServerBuilder WithDropWorkingSetTool(this IMcpServerBuilder builder)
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
            tools.DropAsync,
            new McpServerToolCreateOptions
            {
                Name = "revit_drop_working_set",
                Title = "Drop a temporary working set",
                Description = "Remove one temporary working set owned by this client for the specified document.",
                ReadOnly = false,
                Destructive = true,
                Idempotent = true,
                OpenWorld = false,
                UseStructuredContent = true,
                OutputSchema = DropWorkingSetSchema.Output,
                SerializerOptions = McpJson.Options,
                Services = services
            });
        tool.ProtocolTool.InputSchema = DropWorkingSetSchema.Input;
        return StrictInputMcpServerTool.Wrap(tool);
    }
}
