using System.Text.Json;
using GitHub.Copilot;
using Microsoft.Extensions.AI;

namespace BimIt.Revit.Assistant.Providers.GitHubCopilot;

/// <summary>
/// CAP-0022 transient Revit UI interaction (select, clear_selection, focus) exposed to the model.
/// It is not a read and not a write: it opens no transaction and needs no approval.
/// Calls still go through the Assistant, which injects the Revit session and the source document.
/// </summary>
internal sealed class CopilotUiInteractionFunction : AIFunction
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
    private readonly AssistantUiInteractionFacade _facade;

    public CopilotUiInteractionFunction(AssistantReadTool tool, AssistantUiInteractionFacade facade)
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
        var supplied = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in arguments)
        {
            if (value is JsonElement or null or string or bool or int or long or double or decimal)
            {
                supplied[key] = value;
            }
        }

        var result = await _facade.InvokeAsync(_tool.Name, supplied, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.SerializeToElement(result);
    }
}
