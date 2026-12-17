using BimIt.Revit.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace BimIt.Revit.Server;

internal static class SelectWorkingSetToolRegistration
{
    public static IMcpServerBuilder WithSelectWorkingSetTool(this IMcpServerBuilder builder)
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
            tools.SelectAsync,
            new McpServerToolCreateOptions
            {
                Name = "revit_select_working_set",
                Title = "Select a temporary working set",
                Description = "Replace the active Revit selection with every member of this client’s document-bound working set (1 to 2000 members). Opens no transaction and grants no write approval.",
                ReadOnly = false,
                Destructive = false,
                Idempotent = true,
                OpenWorld = false,
                UseStructuredContent = true,
                OutputSchema = UiInteractJsonSchemas.Output,
                SerializerOptions = McpJson.Options,
                Services = services
            });
        tool.ProtocolTool.InputSchema = DropWorkingSetSchema.Input;
        return StrictInputMcpServerTool.Wrap(tool);
    }
}
