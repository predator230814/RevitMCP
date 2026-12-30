using System.Text.Json;
using System.Text.Json.Serialization;
using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Addin.Assistant;

internal enum AssistantPageIntent
{
    PageReady,
    OpenWorkspace,
    MoveViewport,
    RunQuickAction,
    SendCommand,
    NewConversation,
    OpenDiagnostics,
    RetryConnection,
    AttachDocument,
    RemoveDocument,
    ConfirmProjectAxesPreview,
    ReviewInRevit,
    ApplyApprovedPlacements,
    PreparePatternPreview,
    ReviewPatternInRevit,
    ApplyApprovedPattern,
    SearchPatternTypes,
    Skills,
    SelectProvider,
    SetGeneratedWriteEnabled,
    McpClients,
    ClaudeDesktop,
}

internal readonly record struct AssistantPageParse(bool Accepted, AssistantPageIntent Intent, string? Action, string? Text, string Reason)
{
    public SheetMove? Move { get; init; }

    public string? Token { get; init; }

    public AssistantSkillsIpc.FileSelector? Selector { get; init; }

    public static AssistantPageParse Accept(AssistantPageIntent intent, string? action = null, string? text = null)
        => new(true, intent, action, text, "");

    public static AssistantPageParse Reject(string reason) => new(false, default, null, null, reason);
}

internal static class AssistantPageMessages
{
    public const int MaxCommandLength = 2_000;

    public static readonly string[] QuickActions = ["context", "warnings", "activeView"];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static bool GrantsApprovalAuthority => false;

    public static AssistantPageParse Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return AssistantPageParse.Reject("empty");
        }

        if (json.Length > 8_000)
        {
            return AssistantPageParse.Reject("too-long");
        }

        try
        {
            var message = JsonSerializer.Deserialize<Envelope>(json, Options);
            if (message is null || string.IsNullOrWhiteSpace(message.Type))
            {
                return AssistantPageParse.Reject("missing-type");
            }

            if (message.Type is "openWorkspace" or "moveViewport")
            {
                if (!Guid.TryParseExact(message.Token, "N", out _) || message.Text is not null || message.Action is not null
                    || message.Enabled is not null || message.Selector is not null
                    || (message.Type == "moveViewport" ? message.Move?.IsValid() != true : message.Move is not null))
                {
                    return AssistantPageParse.Reject("workspace");
                }

                var intent = message.Type == "openWorkspace" ? AssistantPageIntent.OpenWorkspace : AssistantPageIntent.MoveViewport;
                return AssistantPageParse.Accept(intent) with { Move = message.Move, Token = message.Token };
            }

            if (message.Move is not null || (message.Token is not null && message.Type != "skills"
                && (message.Type != "sendCommand" || !Guid.TryParseExact(message.Token, "N", out _))))
            {
                return AssistantPageParse.Reject("token");
            }

            if (message.Selector is not null && (message.Type != "skills" || message.Action != "detail"))
            {
                return AssistantPageParse.Reject("selector");
            }

            if (message.Enabled is not null && message.Type != "setGeneratedWriteEnabled")
            {
                return AssistantPageParse.Reject("generated-write");
            }

            return message.Type switch
            {
                "pageReady" => AssistantPageParse.Accept(AssistantPageIntent.PageReady),
                "runQuickAction" => ParseAction(message.Action),
                "sendCommand" => ParseCommand(message.Text) with { Token = message.Token },
                "newConversation" => AssistantPageParse.Accept(AssistantPageIntent.NewConversation),
                "openDiagnostics" => AssistantPageParse.Accept(AssistantPageIntent.OpenDiagnostics),
                "retryConnection" => AssistantPageParse.Accept(AssistantPageIntent.RetryConnection),
                "attachDocument" => AssistantPageParse.Accept(AssistantPageIntent.AttachDocument),
                "removeDocument" => AssistantPageParse.Accept(AssistantPageIntent.RemoveDocument),
                "confirmProjectAxesPreview" => message.Text is null && message.Action is null
                    ? AssistantPageParse.Accept(AssistantPageIntent.ConfirmProjectAxesPreview)
                    : AssistantPageParse.Reject("confirm"),
                "reviewInRevit" => message.Text is null && message.Action is null
                    ? AssistantPageParse.Accept(AssistantPageIntent.ReviewInRevit)
                    : AssistantPageParse.Reject("review"),
                "applyApprovedPlacements" => message.Text is null && message.Action is null
                    ? AssistantPageParse.Accept(AssistantPageIntent.ApplyApprovedPlacements)
                    : AssistantPageParse.Reject("apply"),
                "preparePatternPreview" => ParsePatternConfiguration(message),
                "reviewPatternInRevit" => message.Text is null && message.Action is null
                    ? AssistantPageParse.Accept(AssistantPageIntent.ReviewPatternInRevit)
                    : AssistantPageParse.Reject("pattern-review"),
                "applyApprovedPattern" => message.Text is null && message.Action is null
                    ? AssistantPageParse.Accept(AssistantPageIntent.ApplyApprovedPattern)
                    : AssistantPageParse.Reject("pattern-apply"),
                "searchPatternTypes" => ParseTypeSearch(message),
                "skills" => ParseSkills(message),
                "selectProvider" => ParseProvider(message.Action),
                "setGeneratedWriteEnabled" => ParseGeneratedWrite(message),
                "mcpClients" => ParseMcpClients(message),
                "claudeDesktop" => ParseClaudeDesktop(message),
                _ => AssistantPageParse.Reject("unknown"),
            };
        }
        catch (JsonException)
        {
            return AssistantPageParse.Reject("malformed");
        }
    }

    private static AssistantPageParse ParseProvider(string? action)
    {
        if (!AssistantProviderChoice.IsKnown(action))
        {
            return AssistantPageParse.Reject("provider");
        }

        return AssistantPageParse.Accept(AssistantPageIntent.SelectProvider, action);
    }

    private static AssistantPageParse ParseAction(string? action)
    {
        if (action is null || !QuickActions.Contains(action, StringComparer.Ordinal))
        {
            return AssistantPageParse.Reject("action");
        }

        return AssistantPageParse.Accept(AssistantPageIntent.RunQuickAction, action);
    }

    private static AssistantPageParse ParsePatternConfiguration(Envelope message)
    {
        if (message.Action is not null || string.IsNullOrWhiteSpace(message.Text) || message.Text.Length > MaxCommandLength)
        {
            return AssistantPageParse.Reject("pattern-preview");
        }

        return AssistantPageParse.Accept(AssistantPageIntent.PreparePatternPreview, text: message.Text);
    }

    private static AssistantPageParse ParseTypeSearch(Envelope message)
    {
        if (message.Action is null || message.Text is null)
        {
            return AssistantPageParse.Reject("pattern-types");
        }

        var request = BimIt.Revit.Assistant.Ipc.RoomPatternTypeSearch.SerializeRequest(message.Action, message.Text);
        return BimIt.Revit.Assistant.Ipc.RoomPatternTypeSearch.TryParseRequest(request, out _, out _)
            ? AssistantPageParse.Accept(AssistantPageIntent.SearchPatternTypes, message.Action, message.Text.Trim())
            : AssistantPageParse.Reject("pattern-types");
    }

    /// <summary>
    /// Settings → Skills. The page names an action and, where needed, an opaque Skill key or source id. It can never
    /// supply a path: previewLink and previewImport open a native folder picker in the add-in.
    /// </summary>
    private static AssistantPageParse ParseSkills(Envelope message)
    {
        var action = message.Action;
        if (action is null || !SkillPageActions.Contains(action, StringComparer.Ordinal))
        {
            return AssistantPageParse.Reject("skills");
        }

        var request = new AssistantSkillsIpc.Request { Action = action, Selector = message.Selector, Token = message.Token };
        switch (action)
        {
            case "confirmImport":
            case "resolve":
            case "detail":
            case "enable":
            case "disable":
                request.Key = message.Text;
                break;
            case "removeSource":
                request.SourceId = message.Text;
                break;
            case "previewLink":
            case "previewImport":
                if (message.Text is not null)
                {
                    return AssistantPageParse.Reject("skills");
                }

                // The add-in supplies the path after the folder picker. Validate the shape with a placeholder.
                request.Path = @"C:\placeholder";
                break;
            default:
                if (message.Text is not null)
                {
                    return AssistantPageParse.Reject("skills");
                }

                break;
        }

        var json = AssistantSkillsIpc.SerializeRequest(request);
        return AssistantSkillsIpc.TryParseRequest(json, out _)
            ? AssistantPageParse.Accept(AssistantPageIntent.Skills, action, message.Text) with { Selector = message.Selector, Token = message.Token }
            : AssistantPageParse.Reject("skills");
    }

    /// <summary>
    /// Settings → General. Exactly one boolean. No path, key, or other field.
    /// </summary>
    private static readonly string[] McpClientActions = ["refresh", "register", "update"];

    /// <summary>
    /// Settings → Connections → MCP Clients. An action only. No path, command, or enabled flag.
    /// </summary>
    private static AssistantPageParse ParseMcpClients(Envelope message)
    {
        if (message.Text is not null || message.Enabled is not null)
        {
            return AssistantPageParse.Reject("mcp-clients");
        }

        if (message.Action is null || !McpClientActions.Contains(message.Action, StringComparer.Ordinal))
        {
            return AssistantPageParse.Reject("mcp-clients");
        }

        return AssistantPageParse.Accept(AssistantPageIntent.McpClients, message.Action);
    }

    /// <summary>
    /// Claude Desktop card. An action only. No path, command, or enabled flag.
    /// </summary>
    private static AssistantPageParse ParseClaudeDesktop(Envelope message)
    {
        if (message.Text is not null || message.Enabled is not null)
        {
            return AssistantPageParse.Reject("claude-desktop");
        }

        if (message.Action is null || !McpClientActions.Contains(message.Action, StringComparer.Ordinal))
        {
            return AssistantPageParse.Reject("claude-desktop");
        }

        return AssistantPageParse.Accept(AssistantPageIntent.ClaudeDesktop, message.Action);
    }

    private static AssistantPageParse ParseGeneratedWrite(Envelope message)
    {
        if (message.Action is not null || message.Text is not null || message.Enabled is null)
        {
            return AssistantPageParse.Reject("generated-write");
        }

        return AssistantPageParse.Accept(
            AssistantPageIntent.SetGeneratedWriteEnabled,
            text: message.Enabled.Value ? "true" : "false");
    }

    public static readonly string[] SkillPageActions =
        ["list", "reload", "detail", "enable", "disable", "openCustomFolder", "previewLink", "removeSource", "previewImport",
            "confirmLink", "confirmImport", "cancelPreview", "resolve"];

    private static AssistantPageParse ParseCommand(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxCommandLength)
        {
            return AssistantPageParse.Reject("text");
        }

        return AssistantPageParse.Accept(AssistantPageIntent.SendCommand, text: text);
    }

    private sealed class Envelope
    {
        public SheetMove? Move { get; set; }

        public string? Type { get; set; }

        public string? Action { get; set; }

        public string? Text { get; set; }

        public bool? Enabled { get; set; }

        public string? Token { get; set; }

        public AssistantSkillsIpc.FileSelector? Selector { get; set; }
    }
}
