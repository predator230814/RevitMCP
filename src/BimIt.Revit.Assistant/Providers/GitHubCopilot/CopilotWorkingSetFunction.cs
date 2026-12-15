using System.Text.Json;
using GitHub.Copilot;
using Microsoft.Extensions.AI;

namespace BimIt.Revit.Assistant.Providers.GitHubCopilot;

/// <summary>
/// <c>revit_capture_working_set</c> exposed to the model. It does not change the Revit model or the selection.
/// </summary>
internal sealed class CopilotWorkingSetFunction : AIFunction
{
    private static readonly IReadOnlyDictionary<string, object?> CopilotProperties = CopilotTool.DefineTool(
        (CancellationToken _) => Task.FromResult(0),
        new CopilotToolOptions
        {
            SkipPermission = true,
            Defer = CopilotToolDefer.Never,
        },
        new AIFunctionFactoryOptions { Name = "bimit_template" }).AdditionalProperties;

    private readonly AssistantReadTool _tool;
    private readonly AssistantWorkingSetFacade _facade;

    public CopilotWorkingSetFunction(AssistantReadTool tool, AssistantWorkingSetFacade facade)
    {
        _tool = tool ?? throw new ArgumentNullException(nameof(tool));
        _facade = facade ?? throw new ArgumentNullException(nameof(facade));
    }

    public override string Name => _tool.Name;

    public override string Description => _tool.Description;

    public override JsonElement JsonSchema => _tool.ProviderSchema;

    public override IReadOnlyDictionary<string, object?> AdditionalProperties => CopilotProperties;

    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in arguments)
        {
            values[key] = value;
        }

        return await _facade.InvokeAsync(_tool.Name, values, cancellationToken).ConfigureAwait(false);
    }
}
