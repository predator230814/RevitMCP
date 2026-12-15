using System.Text.Json;
using BimIt.Revit.Contracts;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace BimIt.Revit.Assistant;

internal sealed class McpAssistantToolSession :
    IAssistantToolSession,
    IMepDevicePlacementPreviewClient,
    IMepDevicePlacementReviewClient,
    IMepDevicePlacementApplyClient,
    IRoomPatternPreviewClient,
    IAsyncDisposable
{
    private readonly string _serverExecutable;
    private IReadOnlySet<string> _trustedReads = new HashSet<string>(StringComparer.Ordinal);
    private IReadOnlySet<string> _generatedWriteTools = new HashSet<string>(StringComparer.Ordinal);
    private IReadOnlySet<string> _uiInteractionTools = new HashSet<string>(StringComparer.Ordinal);
    private IReadOnlySet<string> _workingSetTools = new HashSet<string>(StringComparer.Ordinal);
    private readonly AssistantMcpCallGate _gate = new();

    public McpAssistantToolSession(string serverExecutable)
    {
        if (string.IsNullOrWhiteSpace(serverExecutable))
        {
            throw new ArgumentException("The MCP server executable is required.", nameof(serverExecutable));
        }

        _serverExecutable = serverExecutable;
    }

    public async Task<AssistantMcpReadiness> InitializeAsync(CancellationToken cancellationToken)
    {
        McpClient? created = null;
        try
        {
            created = await OpenClientAsync(cancellationToken).ConfigureAwait(false);
            var readiness = await ReadSurfaceAsync(created, cancellationToken).ConfigureAwait(false);
            if (!_gate.TryPublish(created))
            {
                await created.DisposeAsync().ConfigureAwait(false);
                return NotReady();
            }

            return readiness;
        }
        catch (Exception exception)
        {
            if (created is not null)
            {
                await created.DisposeAsync().ConfigureAwait(false);
            }

            return new AssistantMcpReadiness(false, 0, [], exception.Message);
        }
    }

    public async Task<AssistantToolCall> CallAsync(
        string toolName,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        var admission = _gate.TryAdmit(out var pinned);
        if (admission != AssistantMcpAdmission.Admitted || pinned is not McpClient client)
        {
            return Unavailable(admission);
        }

        try
        {
            if (AssistantTools.IsTrustedWriteTool(toolName)
                || (!AssistantTools.AllowedReadTools.Contains(toolName, StringComparer.Ordinal)
                    && !_trustedReads.Contains(toolName)
                    && !_generatedWriteTools.Contains(toolName)
                    && !_uiInteractionTools.Contains(toolName)
                    && !_workingSetTools.Contains(toolName)))
            {
                return new AssistantToolCall(true, "tool_not_allowed", "This Assistant workflow cannot call that tool.", null);
            }

            return await InvokeAsync(client, toolName, arguments, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Complete();
        }
    }

    /// <summary>
    /// New Chat. Stops new calls, waits for in-flight calls, disposes this process's MCP server, and starts another.
    /// The session object stays the same. The old token is not handed to another client.
    /// </summary>
    public async Task<AssistantMcpReadiness> RotateForNewChatAsync(CancellationToken cancellationToken)
    {
        AssistantMcpReadiness? ready = null;
        var published = await _gate.RotateAsync(
            async token =>
            {
                var created = await OpenClientAsync(token).ConfigureAwait(false);
                try
                {
                    ready = await ReadSurfaceAsync(created, token).ConfigureAwait(false);
                    return created;
                }
                catch
                {
                    await created.DisposeAsync().ConfigureAwait(false);
                    throw;
                }
            },
            DisposeClientAsync,
            cancellationToken).ConfigureAwait(false);
        return published && ready is not null ? ready : NotReady();
    }

    public Task<AssistantToolCall> PreviewAsync(
        PreviewMepDevicePlacementsRequest request,
        string instanceId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        var arguments = new Dictionary<string, object?>
        {
            ["instance_id"] = instanceId,
            ["document_id"] = request.DocumentId,
            ["template_element_ref"] = request.TemplateElementRef,
            ["length_unit_id"] = request.LengthUnitId,
            ["placements"] = request.Placements.Select(item => new Dictionary<string, object?>
            {
                ["offset_x"] = item.OffsetX,
                ["offset_y"] = item.OffsetY,
                ["vertical_offset"] = item.VerticalOffset,
            }).ToArray(),
        };
        return AdmitAndInvoke(IMepDevicePlacementPreviewClient.ToolName, arguments, cancellationToken);
    }

    public Task<AssistantToolCall> PreviewAsync(
        string instanceId,
        PreviewRoomPatternPlacementsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentNullException.ThrowIfNull(request);
        var arguments = new Dictionary<string, object?>
        {
            ["instance_id"] = instanceId,
            ["document_id"] = request.DocumentId,
            ["placements"] = request.Placements?.Select(item => new Dictionary<string, object?>
            {
                ["room_ref"] = item.RoomRef,
                ["family_type_ref"] = item.FamilyTypeRef,
                ["role"] = item.Role,
                ["placement_kind"] = item.PlacementKind,
                ["x_m"] = item.XMetres,
                ["y_m"] = item.YMetres,
                ["mounting_height_m"] = item.MountingHeightMetres,
                ["quarter_turns"] = item.QuarterTurns,
            }).ToArray(),
        };
        return AdmitAndInvoke(IRoomPatternPreviewClient.ToolName, arguments, cancellationToken);
    }

    public Task<AssistantToolCall> ReviewAsync(string instanceId, string intentRef, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(intentRef);
        return AdmitAndInvoke(
            IMepDevicePlacementReviewClient.ToolName,
            new Dictionary<string, object?>
            {
                ["instance_id"] = instanceId,
                ["intent_ref"] = intentRef,
            },
            cancellationToken);
    }

    public Task<AssistantToolCall> ApplyAsync(string instanceId, string intentRef, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(intentRef);
        return AdmitAndInvoke(
            IMepDevicePlacementApplyClient.ToolName,
            new Dictionary<string, object?>
            {
                ["instance_id"] = instanceId,
                ["intent_ref"] = intentRef,
            },
            cancellationToken);
    }

    private async Task<AssistantToolCall> AdmitAndInvoke(
        string toolName,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        var admission = _gate.TryAdmit(out var pinned);
        if (admission != AssistantMcpAdmission.Admitted || pinned is not McpClient client)
        {
            return Unavailable(admission);
        }

        try
        {
            return await InvokeAsync(client, toolName, arguments, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Complete();
        }
    }

    private async Task<McpClient> OpenClientAsync(CancellationToken cancellationToken)
    {
        return await McpClient.CreateAsync(
            new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = "BimIt.Revit.Assistant",
                Command = _serverExecutable,
                Arguments = [],
                ShutdownTimeout = TimeSpan.FromSeconds(5),
            }),
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<AssistantMcpReadiness> ReadSurfaceAsync(McpClient client, CancellationToken cancellationToken)
    {
        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var names = tools.Select(tool => tool.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var descriptors = tools
            .Select(tool => tool.ProtocolTool)
            .Select(tool => new AssistantMcpToolDescriptor(
                tool.Name,
                tool.Description,
                tool.InputSchema.Clone(),
                tool.Annotations?.ReadOnlyHint,
                tool.Annotations?.DestructiveHint,
                tool.Annotations?.OpenWorldHint,
                tool.Annotations?.IdempotentHint))
            .OrderBy(tool => tool.Name, StringComparer.Ordinal)
            .ToArray();
        _trustedReads = AssistantReadToolPolicy.TrustedReadNames(descriptors);
        _generatedWriteTools = descriptors
            .Where(tool => AssistantGeneratedCSharpWritePolicy.TryCreate(tool, out _, out _))
            .Select(tool => tool.Name)
            .ToHashSet(StringComparer.Ordinal);
        _uiInteractionTools = descriptors
            .Where(tool => AssistantUiInteractionPolicy.TryCreate(tool, out _, out _))
            .Select(tool => tool.Name)
            .ToHashSet(StringComparer.Ordinal);
        _workingSetTools = descriptors
            .Where(tool => AssistantWorkingSetPolicy.TryCreate(tool, out _, out _))
            .Select(tool => tool.Name)
            .ToHashSet(StringComparer.Ordinal);
        return new AssistantMcpReadiness(true, names.Length, names, null, descriptors);
    }

    private static async ValueTask DisposeClientAsync(object? client)
    {
        if (client is McpClient mcp)
        {
            await mcp.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static AssistantMcpReadiness NotReady()
    {
        return new AssistantMcpReadiness(false, 0, [], "The Assistant MCP client is not ready.");
    }

    private static AssistantToolCall Unavailable(AssistantMcpAdmission admission)
    {
        return admission == AssistantMcpAdmission.NotInitialized
            ? new AssistantToolCall(true, "mcp_unavailable", "The MCP client is not initialized.", null)
            : new AssistantToolCall(true, "mcp_unavailable", "The Assistant MCP client is not ready.", null);
    }

    private async Task<AssistantToolCall> InvokeAsync(
        McpClient client,
        string toolName,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        var result = await client.CallToolAsync(
            toolName,
            arguments.ToDictionary(pair => pair.Key, pair => pair.Value),
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (result.IsError != true)
        {
            return new AssistantToolCall(false, null, null, result.StructuredContent);
        }

        var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
        TryReadError(text, out var code, out var message, out var details);
        return new AssistantToolCall(true, code, message ?? text, null, details);
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeClientAsync(_gate.Detach()).ConfigureAwait(false);
    }

    private static void TryReadError(string? json, out string? code, out string? message, out JsonElement? details)
    {
        code = null;
        message = null;
        details = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("code", out var codeProperty))
            {
                code = codeProperty.GetString();
            }

            if (document.RootElement.TryGetProperty("message", out var messageProperty))
            {
                message = messageProperty.GetString();
            }

            if (document.RootElement.TryGetProperty("details", out var detailsProperty))
            {
                details = detailsProperty.Clone();
            }
        }
        catch (JsonException)
        {
            message = json;
        }
    }
}
