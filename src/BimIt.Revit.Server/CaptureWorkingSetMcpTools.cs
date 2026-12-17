using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Server;

[McpServerToolType]
internal sealed class CaptureWorkingSetMcpTools
{
    private readonly CaptureWorkingSetApplicationService _application;

    public CaptureWorkingSetMcpTools(CaptureWorkingSetApplicationService application)
    {
        _application = application;
    }

    [McpServerTool(
        Name = CaptureWorkingSetToolMetadata.Name,
        Title = CaptureWorkingSetToolMetadata.Title,
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(CaptureWorkingSetResult))]
    [Description(CaptureWorkingSetToolMetadata.Description)]
    public async Task<CallToolResult> CaptureAsync(
        McpServer server,
        [Description("Opaque active-document guard from revit_get_context. Required.")] string? document_id,
        [Description("One bounded C# method body. It may stage a working set and must return a small aggregate. Required.")] string? source,
        [Description("Optional working set to resolve before the body runs. Successful reuse renews its idle lifetime.")] string? source_set_id = null,
        [Description("Opaque RevitMCP instance identifier. Omit to auto-select the single eligible instance.")] string? instance_id = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(document_id) || string.IsNullOrEmpty(source))
        {
            return McpCallResultFactory.Error(McpToolErrorCodes.InvalidRequest, ToolErrorMessages.InvalidRequest);
        }

        var outcome = await _application.ExecuteAsync(
            instance_id,
            new CaptureWorkingSetRequest
            {
                DocumentId = document_id,
                Source = source,
                SourceSetId = string.IsNullOrWhiteSpace(source_set_id) ? null : source_set_id
            },
            cancellationToken).ConfigureAwait(false);
        return outcome.IsSuccess
            ? McpCallResultFactory.Success(outcome.Result!, server.NegotiatedProtocolVersion)
            : McpCallResultFactory.Error(outcome.ErrorCode!, outcome.ErrorMessage!, outcome.Candidates, outcome.Details);
    }

    public async Task<CallToolResult> DropAsync(McpServer server, string? document_id, string? set_id,
        string? instance_id = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(document_id) || string.IsNullOrWhiteSpace(set_id))
        {
            return McpCallResultFactory.Error(McpToolErrorCodes.InvalidRequest, ToolErrorMessages.InvalidRequest);
        }

        var outcome = await _application.DropAsync(instance_id, document_id, set_id, cancellationToken).ConfigureAwait(false);
        return outcome.IsSuccess
            ? McpCallResultFactory.Success(outcome.Result!, server.NegotiatedProtocolVersion)
            : McpCallResultFactory.Error(outcome.ErrorCode!, outcome.ErrorMessage!, outcome.Candidates, outcome.Details);
    }

    public async Task<CallToolResult> SelectAsync(McpServer server, string? document_id, string? set_id,
        string? instance_id = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(document_id) || string.IsNullOrWhiteSpace(set_id))
        {
            return McpCallResultFactory.Error(McpToolErrorCodes.InvalidRequest, ToolErrorMessages.InvalidRequest);
        }

        var outcome = await _application.SelectAsync(instance_id, document_id, set_id, cancellationToken).ConfigureAwait(false);
        return outcome.IsSuccess
            ? McpCallResultFactory.Success(outcome.Result!, server.NegotiatedProtocolVersion)
            : McpCallResultFactory.Error(outcome.ErrorCode!, outcome.ErrorMessage!, outcome.Candidates, outcome.Details);
    }
}
