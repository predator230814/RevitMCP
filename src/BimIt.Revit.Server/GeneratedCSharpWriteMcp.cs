using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BimIt.Revit.Server;

internal static class GeneratedCSharpWriteToolMetadata
{
    public const string PreviewName = "revit_preview_csharp_write";

    public const string ApplyName = "revit_apply_csharp_write";

    public const string PreviewTitle = "Preview a generated C# write";

    public const string ApplyTitle = "Apply an approved generated C# write";

    public const string PreviewDescription =
        "Executes one self-contained generated C# method body in the host document. The body may read the host document and loaded linked documents, then perform the requested host mutation. BIM-IT measures the actual Revit impact, stores one intent, and presents it in the BIM-IT approval pane. The Revit model is unchanged until the person approves. Call this early. Do not establish the model facts with separate reads first. If compilation fails, the tool returns status compile_failed and diagnostics. If the write policy rejects the source, it returns status policy_rejected and violations. Change the implementation to an allowed equivalent and call the preview again. Those are results, not transport errors. No Revit transaction is opened for either. A runtime failure returns its status and phase with exception_type, message, and the observed transaction state. Every failure carries repair_allowed. Send a corrected source only when it is true. When it is false, report the failure and stop. The body already receives Document doc, Func<Element, string> elementRef, IReadOnlyList<Element> selectedElements, and View activeView. BIM-IT captures selectedElements (the host elements selected in Revit, ordered and never truncated) and activeView (the active view) when this preview starts, and the approved apply uses that same captured selection and view even if the person changes them in Revit before approving. When the request says selected elements, the selection, this view, or the active view, use those variables directly. Do not call revit_get_selection or read the selection first, and do not copy element ids into the source. An empty selection is valid and does not mean the whole document: report that nothing was selected instead of falling back to a collector. Use activeView instead of doc.ActiveView, which the write policy rejects. Create and delete through doc. A selection that contains linked-model elements or subelements returns status context_unavailable; tell the person to select host elements. Return one object with optional title, summary, linked_source, warnings, and details. details is a list of objects with label and value, written for a person. Do not return source code, hashes, API names, or element ids. Do not create a Transaction, SubTransaction, or TransactionGroup. Do not save, export, synchronize, or modify a linked document. A linked document may be read. You cannot approve the review.";

    public const string ApplyDescription =
        "Applies one previously previewed generated C# write after the person approves it in Revit. Pass only intent_ref. Do not send new source. One Undo. The intent can be applied once.";
}

internal static class GeneratedCSharpWriteJsonSchemas
{
    public static JsonElement PreviewInput { get; } = Parse(
        $$"""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["document_id", "source"],
          "properties": {
            "instance_id": { "type": ["string", "null"], "minLength": 1 },
            "document_id": { "type": "string", "minLength": 1 },
            "source": { "type": "string", "minLength": 1, "maxLength": {{GeneratedCSharpWriteSourceLimit.MaxCharacters}} }
          }
        }
        """);

    public static JsonElement ApplyInput { get; } = Parse(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["document_id", "intent_ref"],
          "properties": {
            "instance_id": { "type": ["string", "null"], "minLength": 1 },
            "document_id": { "type": "string", "minLength": 1 },
            "intent_ref": { "type": "string", "minLength": 1 }
          }
        }
        """);

    public static JsonElement Output { get; } = Parse(
        """
        { "type": "object", "additionalProperties": true }
        """);

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}

internal sealed class GeneratedCSharpWriteMcpTools
{
    private readonly GeneratedCSharpWriteApplicationService _application;

    public GeneratedCSharpWriteMcpTools(GeneratedCSharpWriteApplicationService application)
    {
        _application = application;
    }

    public async Task<CallToolResult> PreviewAsync(
        McpServer server,
        string? document_id,
        string? source,
        string? instance_id = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(document_id) || string.IsNullOrEmpty(source))
        {
            return McpCallResultFactory.Error(McpToolErrorCodes.InvalidRequest, ToolErrorMessages.InvalidRequest);
        }

        var outcome = await _application.PreviewAsync(
            instance_id,
            new PreviewGeneratedCSharpWriteRequest { DocumentId = document_id, Source = source },
            cancellationToken).ConfigureAwait(false);
        return outcome.IsSuccess
            ? McpCallResultFactory.Success(GeneratedCSharpWriteModelResult.ForModel(outcome.Preview!), server.NegotiatedProtocolVersion)
            : McpCallResultFactory.Error(outcome.ErrorCode!, outcome.ErrorMessage!, details: outcome.Details);
    }

    public async Task<CallToolResult> ApplyAsync(
        McpServer server,
        string? document_id,
        string? intent_ref,
        string? instance_id = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(document_id) || string.IsNullOrEmpty(intent_ref))
        {
            return McpCallResultFactory.Error(McpToolErrorCodes.InvalidRequest, ToolErrorMessages.InvalidRequest);
        }

        var outcome = await _application.ApplyAsync(
            instance_id,
            new ApplyGeneratedCSharpWriteRequest { DocumentId = document_id, IntentRef = intent_ref },
            cancellationToken).ConfigureAwait(false);
        return outcome.IsSuccess
            ? McpCallResultFactory.Success(outcome.Apply!, server.NegotiatedProtocolVersion)
            : McpCallResultFactory.Error(outcome.ErrorCode!, outcome.ErrorMessage!, details: outcome.Details);
    }
}

internal static class GeneratedCSharpWriteToolRegistration
{
    public static IMcpServerBuilder WithPreviewGeneratedCSharpWriteTool(this IMcpServerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<McpServerTool>(CreatePreview);
        return builder;
    }

    public static IMcpServerBuilder WithApplyGeneratedCSharpWriteTool(this IMcpServerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<McpServerTool>(CreateApply);
        return builder;
    }

    public static McpServerTool CreatePreview(IServiceProvider services)
    {
        var tools = services.GetRequiredService<GeneratedCSharpWriteMcpTools>();
        var tool = McpServerTool.Create(
            tools.PreviewAsync,
            Options(
                GeneratedCSharpWriteToolMetadata.PreviewName,
                GeneratedCSharpWriteToolMetadata.PreviewTitle,
                GeneratedCSharpWriteToolMetadata.PreviewDescription,
                destructive: false,
                services));
        tool.ProtocolTool.InputSchema = GeneratedCSharpWriteJsonSchemas.PreviewInput;
        return GeneratedCSharpWriteSourceGuard.Wrap(StrictInputMcpServerTool.Wrap(tool));
    }

    public static McpServerTool CreateApply(IServiceProvider services)
    {
        var tools = services.GetRequiredService<GeneratedCSharpWriteMcpTools>();
        var tool = McpServerTool.Create(
            tools.ApplyAsync,
            Options(
                GeneratedCSharpWriteToolMetadata.ApplyName,
                GeneratedCSharpWriteToolMetadata.ApplyTitle,
                GeneratedCSharpWriteToolMetadata.ApplyDescription,
                destructive: true,
                services));
        tool.ProtocolTool.InputSchema = GeneratedCSharpWriteJsonSchemas.ApplyInput;
        return StrictInputMcpServerTool.Wrap(tool);
    }

    private static McpServerToolCreateOptions Options(
        string name,
        string title,
        string description,
        bool destructive,
        IServiceProvider services)
    {
        return new McpServerToolCreateOptions
        {
            Name = name,
            Title = title,
            Description = description,
            ReadOnly = false,
            OpenWorld = false,
            Destructive = destructive,
            UseStructuredContent = true,
            OutputSchema = GeneratedCSharpWriteJsonSchemas.Output,
            SerializerOptions = McpJson.Options,
            Services = services
        };
    }
}

internal sealed class GeneratedCSharpWriteApplicationService
{
    private static readonly HashSet<string> Accepted = new(StringComparer.Ordinal)
    {
        "CSHARP_WRITE_SOURCE_TOO_LARGE",
        "CSHARP_WRITE_DISABLED",
        "CSHARP_WRITE_INVALID",
        "CSHARP_WRITE_ROLLBACK_FAILED",
        "CSHARP_WRITE_LINKED_DOCUMENT_MODIFIED",
        "CSHARP_WRITE_STALE",
        "CSHARP_WRITE_CONTEXT_STALE",
        "CSHARP_WRITE_NOT_APPROVED",
        "CSHARP_WRITE_INTENT",
        "CSHARP_WRITE_EXECUTION_FAILED",
        "CSHARP_WRITE_ALREADY_APPLIED",
        "CSHARP_WRITE_IN_PROGRESS",
        "CSHARP_WRITE_UNVERIFIED",
        "CSHARP_WRITE_AUDIT_FAILED",
        "CSHARP_WRITE_INDETERMINATE",
        "CSHARP_QUERY_DISABLED",
        "INVALID_CSHARP_QUERY",
        "CSHARP_QUERY_API_UNSUPPORTED",
        "CSHARP_QUERY_POLICY_REJECTED",
        "CSHARP_QUERY_COMPILE_FAILED",
        "CSHARP_QUERY_COMPILER_FAILED",
        "CSHARP_QUERY_DOCUMENT_NOT_READY",
        "CSHARP_QUERY_BUDGET_EXCEEDED",
        "CSHARP_QUERY_EXECUTION_FAILED",
        "CSHARP_QUERY_INVALID_RESULT",
        "CSHARP_QUERY_RESULT_TOO_LARGE",
        BridgeErrorCodes.ProtocolIncompatible,
        CapabilityErrorCodes.ExecutionTimeout
    };

    private readonly IRevitInstanceDiscovery _discovery;
    private readonly IBridgeClientFactory _clients;
    private readonly ServerTimeouts _timeouts;

    public GeneratedCSharpWriteApplicationService(IRevitInstanceDiscovery discovery, IBridgeClientFactory clients, ServerTimeouts timeouts)
    {
        _discovery = discovery;
        _clients = clients;
        _timeouts = timeouts;
    }

    public Task<GeneratedCSharpWriteOutcome> PreviewAsync(string? instanceId, PreviewGeneratedCSharpWriteRequest request, CancellationToken cancellationToken)
    {
        if (GeneratedCSharpWriteSourceLimit.TryReject(request.Source, out var rejected))
        {
            return Task.FromResult(rejected);
        }

        return ExecuteAsync(instanceId, cancellationToken, (client, token) => client.PreviewGeneratedCSharpWriteAsync(request, _timeouts.GeneratedCSharpWriteTimeout, token));
    }

    public Task<GeneratedCSharpWriteOutcome> ApplyAsync(string? instanceId, ApplyGeneratedCSharpWriteRequest request, CancellationToken cancellationToken)
    {
        return ExecuteAsync(instanceId, cancellationToken, (client, token) => client.ApplyGeneratedCSharpWriteAsync(request, _timeouts.GeneratedCSharpWriteTimeout, token));
    }

    private async Task<GeneratedCSharpWriteOutcome> ExecuteAsync<T>(
        string? instanceId,
        CancellationToken cancellationToken,
        Func<IRevitBridgeClient, CancellationToken, Task<T>> call)
    {
        var discovered = await _discovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);
        var resolution = InstanceTargetResolver.ResolveForRunCSharpQuery(discovered, instanceId);
        if (resolution.Target is null)
        {
            return GeneratedCSharpWriteOutcome.Failure(resolution.ErrorCode!, resolution.ErrorMessage!);
        }

        var registration = resolution.Target.Registration!;
        try
        {
            await using var client = await _clients.ConnectAsync(registration.PipeName, _timeouts.BootstrapTimeout, cancellationToken).ConfigureAwait(false);
            var handshake = await client.HandshakeAsync(
                new BridgeHandshakeRequest
                {
                    ExpectedInstanceId = registration.InstanceId,
                    SupportedProtocolVersions = BridgeProtocol.SupportedVersions,
                    ClientName = "RevitMCP.Server",
                    ClientVersion = "0.1.0"
                },
                cancellationToken).ConfigureAwait(false);
            if (!string.Equals(handshake.InstanceId, registration.InstanceId, StringComparison.Ordinal)
                || !BridgeProtocol.SupportsGeneratedCSharpWrite(handshake.SelectedProtocolVersion))
            {
                return GeneratedCSharpWriteOutcome.Failure(BridgeErrorCodes.ProtocolIncompatible, "The generated C# write requires bridge protocol 33.");
            }

            var result = await call(client, cancellationToken).ConfigureAwait(false);
            return GeneratedCSharpWriteOutcome.Success(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (BridgeException exception) when (Accepted.Contains(exception.ErrorCode))
        {
            return GeneratedCSharpWriteOutcome.Failure(exception.ErrorCode, exception.Message, exception.Details);
        }
        catch (Exception exception) when (exception is BridgeException or IOException or TimeoutException or OperationCanceledException)
        {
            return GeneratedCSharpWriteOutcome.Failure(McpToolErrorCodes.InstanceUnavailable, ToolErrorMessages.InstanceUnavailable);
        }
    }
}

internal sealed class GeneratedCSharpWriteOutcome
{
    private GeneratedCSharpWriteOutcome(bool success, object? value, string? errorCode, string? errorMessage, JsonElement? details)
    {
        IsSuccess = success;
        Value = value;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        Details = details;
    }

    public bool IsSuccess { get; }

    public object? Value { get; }

    public PreviewGeneratedCSharpWriteResult? Preview => Value as PreviewGeneratedCSharpWriteResult;

    public ApplyGeneratedCSharpWriteResult? Apply => Value as ApplyGeneratedCSharpWriteResult;

    public string? ErrorCode { get; }

    public string? ErrorMessage { get; }

    public JsonElement? Details { get; }

    public static GeneratedCSharpWriteOutcome Success<T>(T value) => new(true, value, null, null, null);

    public static GeneratedCSharpWriteOutcome Failure(string code, string message, JsonElement? details = null)
        => new(false, null, code, message, details);
}

internal static class GeneratedCSharpWriteSourceLimit
{
    public const string Code = "CSHARP_WRITE_SOURCE_TOO_LARGE";

    public const int MaxCharacters = GeneratedCSharpWriteSourceBounds.MaxCharacters;

    public static bool TryReject(string? source, out GeneratedCSharpWriteOutcome rejected)
    {
        if (source is null || source.Length <= MaxCharacters)
        {
            rejected = null!;
            return false;
        }

        rejected = GeneratedCSharpWriteOutcome.Failure(Code, Message(source.Length), Details(source.Length));
        return true;
    }

    public static string Message(int actual)
    {
        return "The generated C# write source has "
            + actual.ToString(CultureInfo.InvariantCulture)
            + " characters. The maximum is "
            + MaxCharacters.ToString(CultureInfo.InvariantCulture)
            + ". Condense the implementation and call the preview again.";
    }

    public static JsonElement Details(int actual)
    {
        return JsonSerializer.SerializeToElement(new Dictionary<string, int>
        {
            ["actual_characters"] = actual,
            ["max_characters"] = MaxCharacters
        });
    }
}

internal sealed class GeneratedCSharpWriteSourceGuard : DelegatingMcpServerTool
{
    private GeneratedCSharpWriteSourceGuard(McpServerTool innerTool)
        : base(innerTool)
    {
    }

    public static McpServerTool Wrap(McpServerTool innerTool)
    {
        ArgumentNullException.ThrowIfNull(innerTool);
        return new GeneratedCSharpWriteSourceGuard(innerTool);
    }

    public override ValueTask<CallToolResult> InvokeAsync(
        RequestContext<CallToolRequestParams> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Params?.Arguments is { } arguments
            && arguments.TryGetValue("source", out var source)
            && source.ValueKind == JsonValueKind.String)
        {
            var text = source.GetString() ?? "";
            if (text.Length > GeneratedCSharpWriteSourceLimit.MaxCharacters)
            {
                return ValueTask.FromResult(McpCallResultFactory.Error(
                    GeneratedCSharpWriteSourceLimit.Code,
                    GeneratedCSharpWriteSourceLimit.Message(text.Length),
                    details: GeneratedCSharpWriteSourceLimit.Details(text.Length)));
            }
        }

        return base.InvokeAsync(request, cancellationToken);
    }
}
