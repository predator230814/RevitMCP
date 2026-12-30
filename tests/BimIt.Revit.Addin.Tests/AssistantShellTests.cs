using System.Text.Json;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.Assistant;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Addin.Lifecycle;
using BimIt.Revit.Assistant.Ipc;
using BimIt.Revit.Compiler;
using Jint;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class AssistantShellTests
{
    [Fact]
    public async Task Workspace_tickets_are_single_use_and_reset_invalidates_old_cards()
    {
        var factory = new RecordingProcessFactory();
        var draft = new SheetLayout(Guid.NewGuid(), 1, 841, 594,
            [new("Plan", 48, 48, 424, 280), new("Section", 48, 370, 424, 150), new("Detail", 526, 48, 260, 280)]);
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            ChatResult = ReadyStatus() with { Kind = AssistantIpcKind.ChatResult, Sheet = draft },
        };
        var shell = CreateShell("instance", factory, link);
        await shell.OpenSessionAsync();
        string? Submission() => JsonSerializer.Deserialize<JsonElement>(shell.SerializeSnapshot()).GetProperty("submission").GetString();
        string Command() => JsonSerializer.Serialize(new
        {
            type = "sendCommand",
            text = "/sheet",
            token = Submission(),
        });

        var start = Command();
        shell.ReceivePageMessage(start);
        shell.ReceivePageMessage(start);
        await WaitFor(() => shell.CanPresentWorkspace && Submission() is not null);
        // Replay after completion too, when the busy flag no longer guards the send.
        shell.ReceivePageMessage(start);
        Assert.Single(link.Chats);
        var stale = Command();
        shell.ReceivePageMessage("""{"type":"newConversation"}""");
        shell.ReceivePageMessage(stale);
        await WaitFor(() => link.Resets == 1);
        Assert.Single(link.Chats);
        Assert.False(shell.CanPresentWorkspace);
        Assert.Equal(1, factory.Starts);
        await shell.ShutdownAsync();
    }

    [Fact]
    public void Batch_preview_scopes_selection_and_intersections_to_one_sheet()
    {
        var engine = new Engine();
        engine.Execute("const window = {};");
        engine.Execute(File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "sheet-layout.js")));
        engine.Execute("""
            const rows = ["A","B","B"].map((name,i) => ({key:"R"+(i+2), sheet:{name}}));
            const views = rows.map(r => ({name:r.key, x:10, y:10, width:20, height:20}));
            const draft = {views, batch:{rows}};
            const first = sheetPreview(draft);
            const second = sheetPreview(draft, "R4");
            """);
        Assert.Equal("R2", engine.Evaluate("first.active.key").AsString());
        Assert.Equal("R4", engine.Evaluate("second.active.key").AsString());
        Assert.Equal(0, engine.Evaluate("overlappingViews(first.views).size").AsNumber());
        Assert.Equal("R3,R4", engine.Evaluate("[...overlappingViews(second.views)].join(',')").AsString());
    }

    [Fact]
    public void Workspace_overlap_requires_positive_area_and_reports_both_views()
    {
        var engine = new Engine();
        engine.Execute("const window = {};");
        engine.Execute(File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "sheet-layout.js")));
        engine.Execute("""
            const plan = { name: "Plan", x: 0, y: 0, width: 100, height: 60 };
            const detail = { ...plan, name: "Detail", x: 100 };
            const section = { ...plan, name: "Section", y: 60 };
            const views = [plan, detail, section];
            """);
        Assert.True(engine.Evaluate("overlappingViews(views).size === 0").AsBoolean());
        engine.Execute("detail.x = 99;");
        Assert.Equal("Plan,Detail", engine.Evaluate("[...overlappingViews(views)].join(',')").AsString());
    }

    [Fact]
    public void Workspace_messages_allow_only_bounded_typed_edits()
    {
        var token = Guid.NewGuid().ToString("N");
        var move = new SheetMove(Guid.NewGuid(), 1, "Plan", 30, 50);
        string Page(SheetMove value) => JsonSerializer.Serialize(new { type = "moveViewport", token, move = value }, AssistantIpc.Options);
        Assert.Equal(move, AssistantPageMessages.Parse(Page(move)).Move);
        Assert.False(AssistantPageMessages.Parse(Page(move with { X = -1 })).Accepted);
        Assert.False(AssistantPageMessages.Parse(Page(move with { Name = "<script>" })).Accepted);
        Assert.False(AssistantPageMessages.Parse(Page(move with { Revision = 0 })).Accepted);
        Assert.False(AssistantPageMessages.Parse(Page(move).Replace("moveViewport", "openWorkspace")).Accepted);
        Assert.False(AssistantPageMessages.Parse(Page(move).Replace("moveViewport", "approve")).Accepted);
        Assert.False(AssistantIpc.Parse(Page(move)).Accepted);
        Assert.False(AssistantIpc.Parse("""{"type":"moveViewport"}""").Accepted);
    }

    [Fact]
    public void Ribbon_registration_does_not_start_the_assistant()
    {
        Assert.False(AssistantRibbon.StartsAssistantWhenRegistered);
        Assert.Equal("BIM-IT", AssistantRibbon.TabName);
        Assert.Equal("BIM-IT\nAssistant", AssistantRibbon.ButtonText);
        Assert.NotEqual(ApprovalPaneIds.PaneId, AssistantPaneIds.PaneId);
        Assert.Equal(new Guid("C3A91E74-5D28-4B6F-A0E1-9F4C2B7D18A5"), ApprovalPaneIds.PaneId);
        Assert.Equal("BIM-IT Revit Approval", ApprovalPaneIds.Title);
        Assert.Equal(new Guid("7B6E1D42-9A38-4C15-8F60-2D4A9E0C5B17"), AssistantPaneIds.PaneId);

        var ribbon = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "AssistantRibbonRegistration.cs"));
        Assert.Contains("AssistantRibbon.StartsAssistantWhenRegistered", ribbon, StringComparison.Ordinal);
        Assert.Contains("button.LargeImage", ribbon, StringComparison.Ordinal);
        Assert.Contains("class ShowBimItAssistantCommand : IExternalCommand", ribbon, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ribbon", "assistant-32.png")));
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ribbon", "assistant-16.png")));
        Assert.DoesNotContain("Process.Start", ribbon, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsureStarted", ribbon, StringComparison.Ordinal);
    }

    [Fact]
    public void Show_command_declares_a_manual_transaction_attribute()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "AssistantRibbonRegistration.cs"));
        var command = Slice(source, "[Transaction(TransactionMode.Manual)]", "internal static class AssistantCommandBridge");

        Assert.Contains("public sealed class ShowBimItAssistantCommand : IExternalCommand", command, StringComparison.Ordinal);
        Assert.DoesNotContain("TransactionMode.ReadOnly", command, StringComparison.Ordinal);
        Assert.DoesNotContain("new Transaction", command, StringComparison.Ordinal);
    }

    [Fact]
    public void Revit_startup_does_not_start_the_assistant_process_or_webview()
    {
        var factory = new RecordingProcessFactory();
        var shell = CreateShell("instance-a", factory, new ScriptedLink());
        shell.OnRevitStartup();

        Assert.Equal(0, shell.Processes.StartCount);
        Assert.Equal(AssistantProcessPhase.NotStarted, shell.Processes.Phase);
        Assert.False(shell.OpenRequested);
        Assert.False(AssistantWebViewLifecycle.ShouldCreate(openRequested: false, paneLoaded: true, alreadyCreated: false));
    }

    [Fact]
    public void WebView_is_created_only_after_an_explicit_open()
    {
        Assert.False(AssistantWebViewLifecycle.ShouldCreate(false, true, false));
        Assert.False(AssistantWebViewLifecycle.ShouldCreate(true, false, false));
        Assert.False(AssistantWebViewLifecycle.ShouldCreate(true, true, true));
        Assert.True(AssistantWebViewLifecycle.ShouldCreate(true, true, false));

        var host = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "AssistantPaneHost.cs"));
        var constructor = Slice(host, "public AssistantPaneHost", "public bool WebViewCreated");
        Assert.DoesNotContain("new WebView2", constructor, StringComparison.Ordinal);
        Assert.Contains("AssistantWebViewLifecycle.ShouldCreate", host, StringComparison.Ordinal);
        Assert.Contains("AssistantWebViewSecurity.DevToolsEnabled", host, StringComparison.Ordinal);
        Assert.Contains("AssistantWindowPolicy.BlockNewWindow", host, StringComparison.Ordinal);
        Assert.Contains("args.Cancel = true", host, StringComparison.Ordinal);
        Assert.Contains("args.Handled = true", host, StringComparison.Ordinal);
    }

    [Fact]
    public void Assistant_origin_is_local_and_distinct_from_approval()
    {
        Assert.Equal("https://revitmcp-approval.local/", ApprovalContent.LocalOrigin);
        Assert.NotEqual(ApprovalContent.LocalHostName, AssistantContent.LocalHostName);
        Assert.True(AssistantOrigin.IsLocal("https://bimit-revit-assistant.local/index.html"));
        Assert.False(AssistantOrigin.IsLocal("https://revitmcp-approval.local/index.html"));
        Assert.False(AssistantOrigin.IsLocal("http://bimit-revit-assistant.local/"));
        Assert.False(AssistantOrigin.IsLocal("https://user@bimit-revit-assistant.local/"));
        Assert.False(AssistantOrigin.IsLocal("https://bimit-revit-assistant.local:444/"));
        Assert.False(AssistantOrigin.IsLocal("https://example.com/"));
        Assert.True(AssistantNavigationPolicy.IsAllowed("about:blank"));
        Assert.True(AssistantNavigationPolicy.IsAllowed(AssistantContent.IndexUri));
        Assert.False(AssistantNavigationPolicy.IsAllowed("https://example.com/"));
        Assert.True(AssistantWindowPolicy.BlockNewWindow);
        Assert.False(AssistantWebViewSecurity.HostObjectsAllowed);
        Assert.True(AssistantWebViewSecurity.WebMessagesEnabled);
        Assert.False(AssistantWebViewSecurity.ScriptDialogsEnabled);
        Assert.False(AssistantWebViewSecurity.DevToolsEnabled);
    }

    [Theory]
    [InlineData("""{"type":"approveIntent"}""")]
    [InlineData("""{"type":"callTool","name":"revit_apply_parameter_updates"}""")]
    [InlineData("""{"type":"executeRevitApi"}""")]
    [InlineData("""{"type":"invokeMethod"}""")]
    [InlineData("""{"type":"runCSharp"}""")]
    [InlineData("""{"type":"runPython"}""")]
    [InlineData("""{"type":"setParameter"}""")]
    [InlineData("""{"type":"executeShell"}""")]
    [InlineData("""{"type":"openFile"}""")]
    [InlineData("""{"type":"attachDocument","path":"C:\\\\secret\\\\a.pdf"}""")]
    [InlineData("""{"type":"removeDocument","path":"C:\\\\secret"}""")]
    [InlineData("""{"type":"httpRequest"}""")]
    [InlineData("""{"type":"pageReady","extra":true}""")]
    [InlineData("""{"type":"runQuickAction","action":"inspectSelection"}""")]
    [InlineData("""{"type":"sendCommand"}""")]
    [InlineData("""{"type":"sendCommand","text":1}""")]
    [InlineData("")]
    [InlineData("{")]
    public void Page_messages_reject_unknown_or_approval_commands(string json)
    {
        var parsed = AssistantPageMessages.Parse(json);
        Assert.False(parsed.Accepted);
        Assert.False(AssistantPageMessages.GrantsApprovalAuthority);
    }

    [Fact]
    public void Page_messages_accept_only_the_closed_intents()
    {
        Assert.Equal(AssistantPageIntent.PageReady, AssistantPageMessages.Parse("""{"type":"pageReady"}""").Intent);
        Assert.Equal("context", AssistantPageMessages.Parse("""{"type":"runQuickAction","action":"context"}""").Action);
        Assert.Equal("warnings", AssistantPageMessages.Parse("""{"type":"runQuickAction","action":"warnings"}""").Action);
        Assert.Equal("activeView", AssistantPageMessages.Parse("""{"type":"runQuickAction","action":"activeView"}""").Action);
        Assert.Equal("/context", AssistantPageMessages.Parse("""{"type":"sendCommand","text":"/context"}""").Text);
        Assert.Equal(AssistantPageIntent.NewConversation, AssistantPageMessages.Parse("""{"type":"newConversation"}""").Intent);
        Assert.Equal(AssistantPageIntent.OpenDiagnostics, AssistantPageMessages.Parse("""{"type":"openDiagnostics"}""").Intent);
        Assert.Equal(AssistantPageIntent.RetryConnection, AssistantPageMessages.Parse("""{"type":"retryConnection"}""").Intent);
        Assert.Equal(AssistantPageIntent.AttachDocument, AssistantPageMessages.Parse("""{"type":"attachDocument"}""").Intent);
        Assert.Equal(AssistantPageIntent.RemoveDocument, AssistantPageMessages.Parse("""{"type":"removeDocument"}""").Intent);
        Assert.Equal(AssistantPageIntent.ConfirmProjectAxesPreview, AssistantPageMessages.Parse("""{"type":"confirmProjectAxesPreview"}""").Intent);
        Assert.Equal(AssistantPageIntent.ReviewInRevit, AssistantPageMessages.Parse("""{"type":"reviewInRevit"}""").Intent);
        Assert.Equal(AssistantPageIntent.ApplyApprovedPlacements, AssistantPageMessages.Parse("""{"type":"applyApprovedPlacements"}""").Intent);
        Assert.False(AssistantPageMessages.Parse("""{"type":"reviewInRevit","text":"approve"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"applyApprovedPlacements","text":"apply"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"confirmProjectAxesPreview","text":"ready"}""").Accepted);
        Assert.False(AssistantPageMessages.GrantsApprovalAuthority);
        Assert.False(AssistantPageMessages.Parse("""{"type":"attachDocument","path":"C:\\\\secret\\\\plan.pdf"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"removeDocument","path":"C:\\\\secret"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse(new string('a', 8_001)).Accepted);
    }

    [Fact]
    public void Type_search_is_a_bounded_local_page_intent()
    {
        var parsed = AssistantPageMessages.Parse("""{"type":"searchPatternTypes","action":"receptacle","text":" Tt_INS "}""");
        Assert.True(parsed.Accepted);
        Assert.Equal(AssistantPageIntent.SearchPatternTypes, parsed.Intent);
        Assert.Equal("receptacle", parsed.Action);
        Assert.Equal("Tt_INS", parsed.Text);
        Assert.False(AssistantPageMessages.Parse("""{"type":"searchPatternTypes","action":"pump","text":"Tt"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"searchPatternTypes","action":"receptacle","text":"  "}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"searchPatternTypes","action":"receptacle"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse($$"""{"type":"searchPatternTypes","action":"receptacle","text":"{{new string('a', 81)}}"}""").Accepted);

        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        Assert.Contains("post({ type: \"searchPatternTypes\", action: role, text: query })", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Type_search_ipc_carries_only_option_keys_and_labels()
    {
        var request = RoomPatternTypeSearch.SerializeRequest("receptacle", "Tt");
        var search = AssistantIpc.Parse(AssistantIpc.Serialize(new AssistantIpcMessage(
            AssistantIpcKind.SearchPatternTypes, null, null, null, false, null, null, null, null, null, null, null, null, null, false, Text: request)));
        Assert.True(search.Accepted);
        Assert.Equal(AssistantIpcKind.SearchPatternTypes, search.Message!.Kind);

        var result = RoomPatternTypeSearch.SerializeResult(new RoomPatternTypeSearch.Result
        {
            Generation = "0123456789abcdef0123456789abcdef",
            Role = "receptacle",
            Query = "Tt",
            Options =
            [
                new RoomPatternReview.TypeOption { Key = "t81", FamilyName = "Tt_INS_Prise", TypeName = "15A", CategoryName = "Electrical Fixtures", PlacementClassification = "one_level_based" },
            ],
        });
        Assert.NotNull(result);
        var reply = AssistantIpc.Parse(AssistantIpc.Serialize(new AssistantIpcMessage(
            AssistantIpcKind.PatternTypesResult, null, null, null, false, null, null, null, null, null, null, null, "Type search", "1 loaded type matches \"Tt\".", false, Text: result)));
        Assert.True(reply.Accepted);

        var leaked = result!.Replace("t81", "type-face-unique", StringComparison.Ordinal);
        Assert.False(RoomPatternTypeSearch.TryParseResult(leaked, out _));
        Assert.False(RoomPatternTypeSearch.TryParseResult(result.Replace("\"options\"", "\"familyTypeRef\":\"x\",\"options\"", StringComparison.Ordinal), out _));
        var errorWithResult = AssistantIpc.Parse(AssistantIpc.Serialize(new AssistantIpcMessage(
            AssistantIpcKind.PatternTypesResult, null, null, null, false, null, null, null, null, null, null, null, "Type search", "failed", true, Text: result)));
        Assert.False(errorWithResult.Accepted);
        Assert.False(RoomPatternTypeSearch.TryParseRequest("{\"role\":\"receptacle\",\"query\":\"Tt\",\"extra\":1}", out _, out _));
    }

    [Fact]
    public async Task Confirm_project_axes_preview_is_a_local_page_action()
    {
        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        Assert.Contains("post({ type: \"confirmProjectAxesPreview\" })", page, StringComparison.Ordinal);
        Assert.Contains("Confirm project axes &amp; preview", page, StringComparison.Ordinal);
        Assert.Contains("state === \"ready\" || state === \"needs_calibration\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("placementActions", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Confirm project axes", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"confirm-row\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"confirmProjectAxesPreview\"", html, StringComparison.Ordinal);

        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            PreviewResult = new AssistantIpcMessage(
                AssistantIpcKind.PreviewResult,
                null,
                null,
                null,
                false,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                "Placement preview",
                "Placements: 2\nPreview ready: yes\nTemplate: Duplex Receptacle, GFCI, Electrical Fixtures, L2",
                false),
        };
        var shell = CreateShell("instance-preview", new RecordingProcessFactory(), link);
        shell.ReceivePageMessage("""{"type":"confirmProjectAxesPreview"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("Preview ready: yes", StringComparison.Ordinal));
        var snapshot = shell.SerializeSnapshot();
        Assert.Equal(1, link.Previews);
        Assert.Contains("Confirm project axes \\u0026 preview", snapshot, StringComparison.Ordinal);
        Assert.Contains("Duplex Receptacle", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("intent_ref", snapshot, StringComparison.Ordinal);
        Assert.False(AssistantIpc.GrantsApprovalAuthority);
    }

    [Fact]
    public async Task Review_and_apply_are_local_page_actions()
    {
        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        Assert.Contains("post({ type: \"reviewInRevit\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"applyApprovedPlacements\" })", page, StringComparison.Ordinal);
        Assert.Contains("Review in Revit", page, StringComparison.Ordinal);
        Assert.Contains("Apply approved placements", page, StringComparison.Ordinal);
        Assert.Contains("id=\"review-pattern\"", page, StringComparison.Ordinal);
        Assert.Contains("id=\"apply-pattern\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Apply approved placements", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"reviewInRevit\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"applyApprovedPlacements\"", html, StringComparison.Ordinal);

        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            PreviewResult = new AssistantIpcMessage(
                AssistantIpcKind.PreviewResult,
                null,
                null,
                null,
                false,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                "Revit review",
                "Revit review opened.",
                false),
        };
        var shell = CreateShell("instance-review", new RecordingProcessFactory(), link);
        shell.ReceivePageMessage("""{"type":"reviewInRevit"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("Revit review opened.", StringComparison.Ordinal));
        Assert.Equal(1, link.Reviews);
        Assert.Equal(0, link.Applies);
        Assert.Contains("Review in Revit", shell.SerializeSnapshot(), StringComparison.Ordinal);
        Assert.False(AssistantIpc.GrantsApprovalAuthority);
    }

    [Fact]
    public async Task Attachment_chip_uses_safe_metadata_and_new_chat_clears_it()
    {
        var secret = Path.Combine("C:\\bimit-secret-intake", "Plumbing-Riser.pdf");
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            DocumentResult = new AssistantIpcMessage(
                AssistantIpcKind.DocumentResult,
                null,
                null,
                null,
                false,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                false,
                Attached: true,
                DisplayName: "Plumbing-Riser.pdf",
                DocumentKind: "pdf",
                SourceSizeBytes: 4096,
                PageCount: 12,
                VisualCount: 4,
                Truncated: true),
        };
        var shell = CreateShell("instance-doc", new RecordingProcessFactory(), link, picker: new FixedPicker(secret));
        shell.ReceivePageMessage("""{"type":"attachDocument"}""");
        await WaitFor(() => link.Attachments.Count == 1 && shell.SerializeSnapshot().Contains("Plumbing-Riser.pdf", StringComparison.Ordinal));
        var attached = shell.SerializeSnapshot();
        using var attachedJson = JsonDocument.Parse(attached);
        var chip = attachedJson.RootElement.GetProperty("attachment");
        Assert.Equal(secret, link.Attachments[0]);
        Assert.Equal("Plumbing-Riser.pdf", chip.GetProperty("displayName").GetString());
        Assert.Equal("PDF · 4 of 12 pages", chip.GetProperty("summary").GetString());
        Assert.DoesNotContain("bimit-secret-intake", attached, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("C:\\\\", attached, StringComparison.Ordinal);

        shell.ReceivePageMessage("""{"type":"newConversation"}""");
        Assert.DoesNotContain("Plumbing-Riser.pdf", shell.SerializeSnapshot(), StringComparison.Ordinal);

        link.DocumentResult = new AssistantIpcMessage(
            AssistantIpcKind.DocumentResult,
            null,
            null,
            null,
            false,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            false,
            Attached: true,
            DisplayName: "equipment.xlsx",
            DocumentKind: "spreadsheet",
            SourceSizeBytes: 80,
            Truncated: false);
        shell.ReceivePageMessage("""{"type":"attachDocument"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("equipment.xlsx", StringComparison.Ordinal));
        using var excelJson = JsonDocument.Parse(shell.SerializeSnapshot());
        Assert.Equal("Excel · text extracted", excelJson.RootElement.GetProperty("attachment").GetProperty("summary").GetString());
        link.DocumentResult = new AssistantIpcMessage(
            AssistantIpcKind.DocumentResult,
            null,
            null,
            null,
            false,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            false,
            Attached: false);
        shell.ReceivePageMessage("""{"type":"removeDocument"}""");
        await WaitFor(() => link.Removes == 1 && !shell.SerializeSnapshot().Contains("equipment.xlsx", StringComparison.Ordinal));

        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        Assert.Contains("post({ type: \"attachDocument\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"removeDocument\" })", page, StringComparison.Ordinal);
        Assert.Contains("<input id=\"skills-search\" type=\"search\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<input", html.Replace("<input id=\"skills-search\" type=\"search\"", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("type=\"file\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(AssistantOpenFilePicker.Filter, File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "AssistantDocumentPicker.cs")), StringComparison.Ordinal);
        Assert.DoesNotContain("*.doc;", AssistantOpenFilePicker.Filter, StringComparison.Ordinal);
        Assert.DoesNotContain("*.xls;", AssistantOpenFilePicker.Filter, StringComparison.Ordinal);
        Assert.DoesNotContain(".dwg", AssistantOpenFilePicker.Filter, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(".pptx", AssistantOpenFilePicker.Filter, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Startup_failure_and_retry_do_not_fault_the_addin_lifecycle()
    {
        var events = new List<string>();
        var coordinator = new AddinLifecycleCoordinator(
            new RecordingDispatcherFactory(events),
            new RecordingBridgeFactory(events),
            new FixedMetadataSource(),
            startupTimeout: TimeSpan.FromSeconds(2),
            shutdownTimeout: TimeSpan.FromSeconds(2));
        coordinator.Prepare(new RecordingBootstrapSubscription());
        coordinator.TryBootstrap(new LifecycleRevitRuntime("2026", "26.5.0.55"));
        Assert.Equal(AddinLifecycleState.Ready, coordinator.State);

        var factory = new RecordingProcessFactory { Fail = true };
        var shell = CreateShell(coordinator.InstanceId, factory, new ScriptedLink());
        shell.OnRevitStartup();
        Assert.False(shell.Processes.EnsureStarted("BimIt.Revit.Assistant.exe", "--instance-id \"" + coordinator.InstanceId + "\""));
        Assert.Equal(AssistantProcessPhase.Failed, shell.Processes.Phase);
        Assert.Equal(AddinLifecycleState.Ready, coordinator.State);
        Assert.Null(coordinator.FailureReason);

        factory.Fail = false;
        Assert.True(shell.Processes.EnsureStarted("BimIt.Revit.Assistant.exe", "--instance-id \"" + coordinator.InstanceId + "\""));
        Assert.Equal(1, shell.Processes.StartCount);
        Assert.True(shell.Processes.EnsureStarted("BimIt.Revit.Assistant.exe", "again"));
        Assert.Equal(1, shell.Processes.StartCount);
        shell.Processes.Shutdown();
        Assert.Equal(AssistantProcessPhase.Stopped, shell.Processes.Phase);
        Assert.Equal(AddinLifecycleState.Ready, coordinator.State);
    }

    [Fact]
    public async Task Commands_bind_one_process_to_the_exact_instance_and_reset_is_session_only()
    {
        var instanceId = "instance-" + Guid.NewGuid().ToString("N");
        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            Result = new AssistantIpcMessage(
                AssistantIpcKind.WorkflowResult,
                null,
                null,
                null,
                false,
                "req",
                null,
                null,
                null,
                null,
                null,
                null,
                "Model context",
                "Revit 2026.",
                false),
            ChatResult = new AssistantIpcMessage(
                AssistantIpcKind.ChatResult,
                null,
                null,
                null,
                false,
                "chat",
                null,
                null,
                null,
                null,
                null,
                null,
                "BIM-IT Assistant",
                "There are 7 warnings.",
                false,
                "GitHub Copilot",
                "ready",
                "auto",
                null,
                "GitHub Copilot · auto",
                UsedTools: ["bimit_get_warnings"]),
        };
        var shell = CreateShell(instanceId, factory, link);
        shell.OnRevitStartup();
        Assert.Equal(0, factory.Starts);

        shell.ReceivePageMessage("""{"type":"sendCommand","text":"/context"}""");
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"/warnings"}""");
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"/active-view"}""");
        await WaitFor(() => link.Workflows.Count == 3);

        Assert.Equal(1, factory.Starts);
        Assert.Contains("--instance-id \"" + instanceId + "\"", factory.Arguments[0], StringComparison.Ordinal);
        Assert.Equal(instanceId, link.SeenInstance);
        Assert.Equal(
            [AssistantWorkflowName.Context, AssistantWorkflowName.Warnings, AssistantWorkflowName.ActiveView],
            link.Workflows);
        Assert.Contains(shell.Conversation.Entries, entry => entry.Body == "Revit 2026.");

        var conversationId = shell.Conversation.ConversationId;
        shell.ReceivePageMessage("""{"type":"newConversation"}""");
        Assert.Empty(shell.Conversation.Entries);
        Assert.NotEqual(conversationId, shell.Conversation.ConversationId);
        await WaitFor(() => link.Resets == 1);

        shell.ReceivePageMessage("""{"type":"sendCommand","text":"show me the ducts"}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Body.Contains("There are 7 warnings.", StringComparison.Ordinal)));
        Assert.Contains(shell.Conversation.Entries, entry => entry.Used == "Used: Analyze warnings");
        Assert.Equal(["show me the ducts"], link.Chats);
        link.ChatResult = link.ChatResult! with { UsedTools = ["bimit_inspect_selection"] };
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Qu'est-ce que j'ai sélectionné ?"}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Used == "Used: Inspect selection"));
        Assert.Equal(["show me the ducts", "Qu'est-ce que j'ai sélectionné ?"], link.Chats);
        link.ChatResult = link.ChatResult! with { UsedTools = ["bimit_explore_selected_mep"] };
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Explore ce qui est connecté à cet élément."}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Used == "Used: Explore selected MEP"));
        link.ChatResult = link.ChatResult! with { UsedTools = ["bimit_propose_mep_device_placements"] };
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Propose three devices from this sheet."}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Used == "Used: Propose MEP placements"));
        link.ChatResult = link.ChatResult! with { UsedTools = ["revit_get_mep_topology"], Body = "Internal topology name." };
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"nom interne"}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Body.Contains("Internal topology name.", StringComparison.Ordinal)));
        Assert.Contains(
            shell.Conversation.Entries,
            entry => entry.Body.Contains("Internal topology name.", StringComparison.Ordinal) && entry.Used == "Used: revit_get_mep_topology");
        link.ChatResult = link.ChatResult! with { UsedTools = ["revit_apply_parameter_updates"], Body = "Write name." };
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"write name"}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Body.Contains("Write name.", StringComparison.Ordinal)));
        Assert.Contains(
            shell.Conversation.Entries,
            entry => entry.Body.Contains("Write name.", StringComparison.Ordinal) && entry.Used is null);
        Assert.Equal(3, link.Workflows.Count);
        Assert.Equal(1, factory.Starts);

        var conversation = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "AssistantConversation.cs"));
        Assert.DoesNotContain("File.", conversation, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.", conversation, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Concurrent_startup_uses_one_process_and_one_pipe()
    {
        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            HoldConnect = true,
            Result = new AssistantIpcMessage(
                AssistantIpcKind.WorkflowResult,
                null,
                null,
                null,
                false,
                "req",
                null,
                null,
                null,
                null,
                null,
                null,
                "Model context",
                "Revit 2026.",
                false),
        };
        var shell = CreateShell("instance-race", factory, link, FastTimeouts(connect: TimeSpan.FromSeconds(30)));

        var first = shell.OpenSessionAsync();
        var second = shell.OpenSessionAsync();
        shell.ReceivePageMessage("""{"type":"runQuickAction","action":"context"}""");
        await WaitFor(() => link.Connects == 1);
        await Task.Delay(40);
        Assert.Equal(1, link.Connects);
        Assert.Equal(1, factory.Starts);
        Assert.Single(link.PipeNames);

        link.ReleaseConnect();
        await Task.WhenAll(first, second);
        await WaitFor(() => link.Workflows.Count == 1);
        Assert.Equal(AssistantProcessPhase.Ready, shell.Processes.Phase);
        Assert.Equal(0, factory.Handles[0].Kills);
        await shell.ShutdownAsync();
    }

    [Fact]
    public async Task Double_open_does_not_kill_a_ready_process()
    {
        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink { Status = ReadyStatus() };
        var shell = CreateShell("instance-ready", factory, link, FastTimeouts());

        await shell.OpenSessionAsync();
        await shell.OpenSessionAsync();

        Assert.Equal(1, factory.Starts);
        Assert.Equal(1, link.Connects);
        Assert.Equal(0, factory.Handles[0].Kills);
        Assert.Equal(AssistantProcessPhase.Ready, shell.Processes.Phase);
        await shell.ShutdownAsync();
    }

    [Fact]
    public async Task Unexpected_exit_becomes_unavailable_and_retry_starts_a_new_session()
    {
        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink
        {
            Status = ReadyStatus() with
            {
                ProviderState = "ready",
                ProviderModel = "gpt-6-luna",
                ProviderLabel = "GitHub Copilot · gpt-6-luna",
            },
        };
        var shell = CreateShell("instance-retry", factory, link, FastTimeouts());
        await shell.OpenSessionAsync();
        Assert.Contains("gpt-6-luna", shell.SerializeSnapshot(), StringComparison.Ordinal);

        factory.Handles[0].HasExited = true;
        shell.ObserveAssistantProcess();
        Assert.Equal(AssistantProcessPhase.Failed, shell.Processes.Phase);
        var exited = shell.SerializeSnapshot();
        Assert.Contains("\"revitBridge\":\"ready\"", exited, StringComparison.Ordinal);
        Assert.Contains("\"assistant\":\"unavailable\"", exited, StringComparison.Ordinal);
        Assert.Contains("\"mcp\":\"unavailable\"", exited, StringComparison.Ordinal);
        Assert.Contains("\"aiProvider\":\"GitHub Copilot \\u00B7 unavailable\"", exited, StringComparison.Ordinal);
        Assert.Contains("\"aiProviderState\":\"unavailable\"", exited, StringComparison.Ordinal);
        Assert.DoesNotContain("gpt-6-luna", exited, StringComparison.Ordinal);

        shell.ReceivePageMessage("""{"type":"retryConnection"}""");
        await WaitFor(() => factory.Starts == 2);
        Assert.Equal(2, link.Connects);
        Assert.Equal(2, link.PipeNames.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(AssistantProcessPhase.Ready, shell.Processes.Phase);
        Assert.NotEqual(link.PipeNames[0], link.PipeNames[1]);
        await shell.ShutdownAsync();
    }

    [Fact]
    public async Task Workflow_timeout_does_not_send_the_tool_again()
    {
        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink { Status = ReadyStatus(), HoldRun = true };
        var shell = CreateShell("instance-timeout", factory, link, FastTimeouts());
        await shell.OpenSessionAsync();

        shell.ReceivePageMessage("""{"type":"sendCommand","text":"/context"}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Body.Contains("timed out", StringComparison.Ordinal)));

        Assert.Single(link.Workflows);
        Assert.Contains(shell.Conversation.Entries, entry => entry.Body.Contains("was not sent again", StringComparison.Ordinal));
        Assert.Equal(AssistantProcessPhase.Failed, shell.Processes.Phase);
        await shell.ShutdownAsync();
    }

    [Fact]
    public async Task Shutdown_completes_when_the_pipe_does_not_close()
    {
        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink { Status = ReadyStatus(), HoldShutdown = true };
        var shell = CreateShell("instance-shutdown", factory, link, FastTimeouts());
        await shell.OpenSessionAsync();

        await shell.ShutdownAsync();
        Assert.Equal(AssistantProcessPhase.Stopped, shell.Processes.Phase);
        Assert.True(factory.Handles[0].Killed);
    }

    [Fact]
    public async Task Hung_ipc_is_killed_before_revit_shutdown_returns()
    {
        var order = new List<string>();
        var events = new List<string>();
        var coordinator = new AddinLifecycleCoordinator(
            new RecordingDispatcherFactory(events),
            new RecordingBridgeFactory(events),
            new FixedMetadataSource(),
            startupTimeout: TimeSpan.FromSeconds(2),
            shutdownTimeout: TimeSpan.FromSeconds(2));
        coordinator.Prepare(new RecordingBootstrapSubscription());
        coordinator.TryBootstrap(new LifecycleRevitRuntime("2026", "26.5.0.55"));

        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink { Status = ReadyStatus(), HoldShutdown = true, ShutdownOrder = order };
        var shell = CreateShell(coordinator.InstanceId, factory, link, FastTimeouts());
        await shell.OpenSessionAsync();
        factory.Handles[0].OnKill = () => order.Add("process-kill");

        var approval = new ApprovalUiRuntime();
        approval.RegisterSurface(new RecordingApprovalSurface(() => order.Add("approval-shutdown")));

        var started = DateTime.UtcNow;
        AddinHostShutdown.Complete(coordinator, shell, approval);
        var elapsed = DateTime.UtcNow - started;

        Assert.True(elapsed < TimeSpan.FromSeconds(2));
        Assert.Equal(AddinLifecycleState.Stopped, coordinator.State);
        Assert.Equal(AssistantProcessPhase.Stopped, shell.Processes.Phase);
        Assert.True(factory.Handles[0].Killed);
        Assert.True(approval.IsStopped);
        Assert.Equal(new[] { "ipc-shutdown", "process-kill", "approval-shutdown" }, order);

        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "RevitMcpApplication.cs"));
        var shutdown = Slice(source, "public Result OnShutdown", "private void OnBootstrapSender");
        Assert.Contains("AddinHostShutdown.Complete(_lifecycle, _assistant, _approvalUi)", shutdown, StringComparison.Ordinal);
        Assert.Contains("return Result.Succeeded", shutdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Result.Failed", shutdown, StringComparison.Ordinal);
        Assert.DoesNotContain(".Wait(", shutdown, StringComparison.Ordinal);
        var hostShutdown = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "AddinHostShutdown.cs"));
        Assert.Contains("assistant?.ShutdownForHost()", hostShutdown, StringComparison.Ordinal);
        Assert.Contains("approvalUi?.Shutdown()", hostShutdown, StringComparison.Ordinal);
        Assert.DoesNotContain(".Wait(", hostShutdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assistant_shutdown_failure_still_kills_the_process_and_stops_approval()
    {
        var events = new List<string>();
        var coordinator = new AddinLifecycleCoordinator(
            new RecordingDispatcherFactory(events),
            new RecordingBridgeFactory(events),
            new FixedMetadataSource(),
            startupTimeout: TimeSpan.FromSeconds(2),
            shutdownTimeout: TimeSpan.FromSeconds(2));
        coordinator.Prepare(new RecordingBootstrapSubscription());
        coordinator.TryBootstrap(new LifecycleRevitRuntime("2026", "26.5.0.55"));

        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink { Status = ReadyStatus(), FailShutdown = true };
        var shell = CreateShell(coordinator.InstanceId, factory, link, FastTimeouts());
        await shell.OpenSessionAsync();
        var approval = new ApprovalUiRuntime();
        AddinHostShutdown.Complete(coordinator, shell, approval);

        Assert.Equal(AddinLifecycleState.Stopped, coordinator.State);
        Assert.True(factory.Handles[0].Killed);
        Assert.Equal(AssistantProcessPhase.Stopped, shell.Processes.Phase);
        Assert.True(approval.IsStopped);
    }

    [Fact]
    public async Task Provider_unavailable_leaves_mcp_ready_and_quick_actions_work()
    {
        var link = new ScriptedLink
        {
            Status = ReadyStatus() with
            {
                ProviderName = "GitHub Copilot",
                ProviderState = "unavailable",
                ProviderLabel = "GitHub Copilot · unavailable",
                ProviderError = "GitHub Copilot sign-in is required.",
            },
            Result = new AssistantIpcMessage(
                AssistantIpcKind.WorkflowResult,
                null,
                null,
                null,
                false,
                "req",
                null,
                null,
                null,
                null,
                null,
                null,
                "Warnings",
                "Matched 0.",
                false),
            ChatResult = new AssistantIpcMessage(
                AssistantIpcKind.ChatResult,
                null,
                null,
                null,
                false,
                "chat",
                null,
                null,
                null,
                null,
                null,
                null,
                "BIM-IT Assistant",
                "GitHub Copilot sign-in is required. Quick actions still work.",
                false,
                "GitHub Copilot",
                "unavailable",
                null,
                "GitHub Copilot sign-in is required.",
                "GitHub Copilot · unavailable"),
        };
        var shell = CreateShell("instance-provider", new RecordingProcessFactory(), link, FastTimeouts());
        await shell.OpenSessionAsync();

        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Analyse les warnings de ce modèle."}""");
        await WaitFor(() => shell.Conversation.Entries.Any(entry => entry.Body.Contains("sign-in is required", StringComparison.Ordinal)));
        Assert.Equal(AssistantProcessPhase.Ready, shell.Processes.Phase);
        Assert.Empty(link.Workflows);

        shell.ReceivePageMessage("""{"type":"runQuickAction","action":"warnings"}""");
        await WaitFor(() => link.Workflows.Count == 1);
        Assert.Equal(AssistantWorkflowName.Warnings, link.Workflows[0]);
        Assert.Equal(AssistantProcessPhase.Ready, shell.Processes.Phase);
        await shell.ShutdownAsync();
    }

    [Fact]
    public void Provider_choice_offers_copilot_and_rejects_any_other_provider()
    {
        var parsed = AssistantPageMessages.Parse("""{"type":"selectProvider","action":"github-copilot"}""");
        Assert.True(parsed.Accepted);
        Assert.Equal(AssistantPageIntent.SelectProvider, parsed.Intent);
        Assert.Equal("github-copilot", parsed.Action);
        Assert.False(AssistantPageMessages.Parse("""{"type":"selectProvider","action":"other"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"selectProvider"}""").Accepted);

        var factory = new RecordingProcessFactory();
        var shell = CreateShell("instance-provider-choice", factory, new ScriptedLink());
        var snapshot = shell.SerializeSnapshot();
        Assert.Contains("\"id\":\"github-copilot\"", snapshot, StringComparison.Ordinal);
        Assert.Contains("\"label\":\"GitHub Copilot\"", snapshot, StringComparison.Ordinal);
        Assert.Contains("\"active\":true", snapshot, StringComparison.Ordinal);

        shell.ReceivePageMessage("""{"type":"selectProvider","action":"github-copilot"}""");
        shell.ReceivePageMessage("""{"type":"selectProvider","action":"other"}""");
        Assert.Contains("\"id\":\"github-copilot\"", shell.SerializeSnapshot(), StringComparison.Ordinal);
        Assert.Equal(0, factory.Starts);
    }

    [Fact]
    public void Welcome_actions_remain_and_the_composer_has_no_duplicate_row()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var css = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.css"));
        var mainEnd = html.IndexOf("</main>", StringComparison.Ordinal);
        var welcome = html.IndexOf("class=\"welcome\"", StringComparison.Ordinal);
        Assert.True(mainEnd >= 0 && welcome >= 0 && welcome < mainEnd);
        Assert.DoesNotContain("class=\"quick-row\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"confirm-row\"", html, StringComparison.Ordinal);
        Assert.Contains("data-action=\"context\"", html, StringComparison.Ordinal);
        Assert.Contains("data-action=\"warnings\"", html, StringComparison.Ordinal);
        Assert.Contains("data-action=\"activeView\"", html, StringComparison.Ordinal);
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        Assert.Contains("message.used", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Waiting for the Assistant.", script, StringComparison.Ordinal);
        Assert.Contains("activityCard", script, StringComparison.Ordinal);
        Assert.Contains("prefers-reduced-motion", css, StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", html, StringComparison.Ordinal);
        Assert.Contains("logo.png", html, StringComparison.Ordinal);
        Assert.Contains("id=\"provider\"", html, StringComparison.Ordinal);
        Assert.Contains("class=\"attach-icon\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("📎", html, StringComparison.Ordinal);
        Assert.Contains("selectProvider", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Composer_provider_menu_posts_only_the_allowed_provider()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var css = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.css"));

        Assert.Contains("default-src 'none'; style-src 'self'; script-src 'self'; img-src 'self' data:", html, StringComparison.Ordinal);
        Assert.Contains("<select id=\"skills-status\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<select", html.Replace("<select id=\"skills-status\"", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, html.Split("data-provider=", StringSplitOptions.None).Length - 1);
        Assert.Contains("data-provider=\"github-copilot\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"provider\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"menu\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"provider-menu\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-expanded=\"false\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"provider-menu\"", html, StringComparison.Ordinal);
        Assert.Contains("role=\"menu\"", html, StringComparison.Ordinal);
        Assert.Contains("role=\"menuitemradio\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-checked=\"true\"", html, StringComparison.Ordinal);
        Assert.Contains("Copilot · Auto", html, StringComparison.Ordinal);
        Assert.Contains("data-copy=\"composer.provider.manage\">Manage AI providers", html, StringComparison.Ordinal);
        Assert.Contains("class=\"provider-popover\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"attach\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Send\"", html, StringComparison.Ordinal);

        Assert.Contains("selectableProviderId = \"github-copilot\"", script, StringComparison.Ordinal);
        Assert.Contains("if (id !== selectableProviderId)", script, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"selectProvider\", action: id })", script, StringComparison.Ordinal);
        Assert.Contains("copilot.active === true", script, StringComparison.Ordinal);
        Assert.Contains("showSettingsPage(\"connections\")", script, StringComparison.Ordinal);
        Assert.Contains("showConnectionsSection(\"providers\")", script, StringComparison.Ordinal);
        Assert.Contains("function openAiProviders()", script, StringComparison.Ordinal);
        Assert.Contains("Escape", script, StringComparison.Ordinal);
        Assert.Contains("ArrowDown", script, StringComparison.Ordinal);
        Assert.Contains("closeProviderMenu(false)", script, StringComparison.Ordinal);
        Assert.DoesNotContain("gpt-4", script, StringComparison.Ordinal);
        Assert.DoesNotContain("gpt-5", script, StringComparison.Ordinal);
        Assert.DoesNotContain("claude-3", script, StringComparison.Ordinal);
        Assert.DoesNotContain("type: \"connect", script, StringComparison.Ordinal);

        Assert.Contains(".provider-popover", css, StringComparison.Ordinal);
        Assert.Contains("bottom: calc(100% + 6px)", css, StringComparison.Ordinal);
        Assert.Contains("overflow-x: hidden", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Composer_enter_submits_through_the_form_and_does_not_duplicate_send()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));

        Assert.Contains("id=\"command\"", html, StringComparison.Ordinal);
        Assert.Contains("title=\"Enter to send. Shift+Enter for a new line.\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"attach\"", html, StringComparison.Ordinal);
        Assert.Contains("type=\"button\"", html, StringComparison.Ordinal);
        Assert.Contains("type=\"submit\"", html, StringComparison.Ordinal);
        Assert.Contains("app.js?rev=" + AssistantContent.AssetRevision, html, StringComparison.Ordinal);

        var sendPosts = script.Split("post({ type: \"sendCommand\", text })", StringSplitOptions.None).Length - 1;
        Assert.Equal(1, sendPosts);
        Assert.Contains("const text = command.value.trim();", script, StringComparison.Ordinal);
        Assert.Contains("command.addEventListener(\"compositionstart\"", script, StringComparison.Ordinal);
        Assert.Contains("command.addEventListener(\"compositionend\"", script, StringComparison.Ordinal);
        Assert.Contains("command.addEventListener(\"keydown\"", script, StringComparison.Ordinal);

        var keyStart = script.IndexOf("command.addEventListener(\"keydown\"", StringComparison.Ordinal);
        var submitStart = script.IndexOf("document.getElementById(\"composer\").addEventListener(\"submit\"", StringComparison.Ordinal);
        Assert.True(keyStart >= 0 && submitStart > keyStart);
        var keyHandler = script[keyStart..submitStart];
        Assert.Contains("event.key !== \"Enter\"", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.shiftKey", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.altKey", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.ctrlKey", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.metaKey", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.isComposing", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.keyCode === 229", keyHandler, StringComparison.Ordinal);
        Assert.Contains("commandComposing", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.repeat", keyHandler, StringComparison.Ordinal);
        Assert.Contains("event.preventDefault()", keyHandler, StringComparison.Ordinal);
        Assert.Contains("form.requestSubmit()", keyHandler, StringComparison.Ordinal);
        Assert.DoesNotContain("sendCommand", keyHandler, StringComparison.Ordinal);
        Assert.DoesNotContain("addEventListener(\"keydown\", (event) => {\n  if (event.key !== \"Enter\"", script[submitStart..], StringComparison.Ordinal);

        var providerMenu = script[script.IndexOf("providerMenu.addEventListener(\"keydown\"", StringComparison.Ordinal)..script.IndexOf("providerOption.addEventListener", StringComparison.Ordinal)];
        Assert.Contains("event.key === \"Enter\"", providerMenu, StringComparison.Ordinal);
        Assert.DoesNotContain("requestSubmit", providerMenu, StringComparison.Ordinal);
        Assert.Contains("document.getElementById(\"attach\").addEventListener(\"click\", () => post({ type: \"attachDocument\" }))", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Chat_activity_resets_and_placement_actions_stay_contextual()
    {
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            IncludeForeignActivity = true,
            ChatResult = ChatReply("There are 7 warnings.", ["revit_get_context"]),
        };
        link.Activities.Add(ActivityFrame("preparing", "started", "Preparing", null));
        link.Activities.Add(ActivityFrame("mcp_read", "started", "Reading model context", "revit_get_context"));
        link.Activities.Add(ActivityFrame("mcp_read", "completed", "Read model context", "revit_get_context"));
        link.Activities.Add(ActivityFrame("mcp_read", "started", "Reading Revit data", "revit_read"));
        var during = new List<string>();
        var shell = CreateShell("instance-activity", new RecordingProcessFactory(), link, FastTimeouts());
        link.BeforeReturn = () => during.Add(shell.SerializeSnapshot());

        shell.ReceivePageMessage("""{"type":"sendCommand","text":"What is open?"}""");
        await WaitFor(() =>
        {
            var snapshot = shell.SerializeSnapshot();
            return snapshot.Contains("There are 7 warnings.", StringComparison.Ordinal) && snapshot.Contains("\"busy\":false", StringComparison.Ordinal);
        });

        link.BeforeReturn = null;
        var working = Assert.Single(during);
        using (var workingJson = JsonDocument.Parse(working))
        {
            var activities = workingJson.RootElement.GetProperty("status").GetProperty("activities").EnumerateArray().ToArray();
            Assert.Equal(new[] { "Read model context", "Reading Revit data" }, activities.Select(item => item.GetProperty("label").GetString()).ToArray());
            Assert.Equal(new[] { "completed", "started" }, activities.Select(item => item.GetProperty("state").GetString()).ToArray());
            Assert.All(activities, item => Assert.False(item.TryGetProperty("tool", out _)));
        }

        Assert.Contains("\"busy\":true", working, StringComparison.Ordinal);
        Assert.DoesNotContain("Reading secret args", working, StringComparison.Ordinal);
        var finished = shell.SerializeSnapshot();
        Assert.Contains("\"busy\":false", finished, StringComparison.Ordinal);
        Assert.Contains("Used: revit_get_context", finished, StringComparison.Ordinal);
        using var history = JsonDocument.Parse(finished);
        var firstTrace = history.RootElement.GetProperty("messages")[1].GetProperty("activities");
        Assert.Equal(4, firstTrace.GetArrayLength());
        Assert.Equal("Reading Revit data", firstTrace[3].GetProperty("label").GetString());
        Assert.DoesNotContain("placementProposal", finished, StringComparison.Ordinal);

        link.ChatResult = ChatReply("The provider failed.", [], isError: true);
        link.Activities.Clear();
        for (var i = 0; i <= AssistantIpc.MaxActivityEvents; i++)
        {
            link.Activities.Add(ActivityFrame("mcp_read", "completed", "Read model context", "revit_get_context"));
        }
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Try again."}""");
        await WaitFor(() =>
        {
            var snapshot = shell.SerializeSnapshot();
            return snapshot.Contains("The provider failed.", StringComparison.Ordinal) && snapshot.Contains("\"busy\":false", StringComparison.Ordinal);
        });
        var failed = shell.SerializeSnapshot();
        Assert.Contains("\"busy\":false", failed, StringComparison.Ordinal);
        using var failedJson = JsonDocument.Parse(failed);
        var turns = failedJson.RootElement.GetProperty("messages");
        Assert.Equal(4, turns[1].GetProperty("activities").GetArrayLength());
        Assert.Equal(AssistantIpc.MaxActivityEvents, turns[3].GetProperty("activities").GetArrayLength());
        Assert.True(turns[3].GetProperty("activityLimitReached").GetBoolean());
        Assert.False(turns[1].GetProperty("activityLimitReached").GetBoolean());
        Assert.False(failedJson.RootElement.GetProperty("status").GetProperty("diagnostics").GetBoolean());
        shell.ReceivePageMessage("""{"type":"openDiagnostics"}""");
        using var diagnostic = JsonDocument.Parse(shell.SerializeSnapshot());
        Assert.True(diagnostic.RootElement.GetProperty("status").GetProperty("diagnostics").GetBoolean());
        Assert.Equal(turns.GetRawText(), diagnostic.RootElement.GetProperty("messages").GetRawText());
        shell.ReceivePageMessage("""{"type":"openDiagnostics"}""");

        link.ChatResult = ChatReply("Stored a proposal in state needs_calibration.", ["bimit_propose_mep_device_placements"]);
        link.Activities.Clear();
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Propose devices."}""");
        await WaitFor(() =>
        {
            var snapshot = shell.SerializeSnapshot();
            return snapshot.Contains("needs_calibration.", StringComparison.Ordinal) && snapshot.Contains("\"busy\":false", StringComparison.Ordinal);
        });
        Assert.DoesNotContain("placementProposal", shell.SerializeSnapshot(), StringComparison.Ordinal);

        link.ChatResult = ChatReply("Stored.", ["bimit_propose_mep_device_placements"], placement: "needs_calibration");
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Store the proposal."}""");
        await WaitFor(() =>
        {
            var snapshot = shell.SerializeSnapshot();
            return snapshot.Contains("\"placementProposal\":\"needs_calibration\"", StringComparison.Ordinal) && snapshot.Contains("\"busy\":false", StringComparison.Ordinal);
        });
        Assert.Contains("\"placementProposal\":\"needs_calibration\"", shell.SerializeSnapshot(), StringComparison.Ordinal);

        shell.ReceivePageMessage("""{"type":"newConversation"}""");
        var reset = shell.SerializeSnapshot();
        Assert.DoesNotContain("placementProposal", reset, StringComparison.Ordinal);
        Assert.Contains("\"busy\":false", reset, StringComparison.Ordinal);
        Assert.DoesNotContain("Preparing", reset, StringComparison.Ordinal);
        Assert.Empty(shell.Conversation.Entries);
    }

    [Fact]
    public async Task Model_prose_cannot_create_an_approval_card_and_new_chat_leaves_it()
    {
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            ChatResult = ChatReply("Approve this exact preview. It is ready.", []),
        };
        var shell = CreateShell("instance-approval-prose", new RecordingProcessFactory(), link, FastTimeouts());
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"approve the change"}""");
        await WaitFor(() =>
        {
            var snapshot = shell.SerializeSnapshot();
            return snapshot.Contains("Approve this exact preview.", StringComparison.Ordinal)
                && snapshot.Contains("\"busy\":false", StringComparison.Ordinal);
        });
        Assert.False(JsonDocument.Parse(shell.SerializeSnapshot()).RootElement.TryGetProperty("approval", out _));

        ((IApprovalPresentationTarget)shell).Publish("""{"type":"renderReview","sessionRef":"session-1","items":[]}""");
        foreach (var enabled in new[] { true, false })
        {
            shell.ReceivePageMessage("""{"type":"openDiagnostics"}""");
            using var pending = JsonDocument.Parse(shell.SerializeSnapshot());
            Assert.Equal(enabled, pending.RootElement.GetProperty("status").GetProperty("diagnostics").GetBoolean());
            Assert.Equal("session-1", pending.RootElement.GetProperty("approval").GetProperty("sessionRef").GetString());
        }

        shell.ReceivePageMessage("""{"type":"newConversation"}""");
        using var kept = JsonDocument.Parse(shell.SerializeSnapshot());
        Assert.Equal("session-1", kept.RootElement.GetProperty("approval").GetProperty("sessionRef").GetString());
        Assert.Empty(shell.Conversation.Entries);
    }

    [Fact]
    public async Task Applied_result_card_disappears_when_the_conversation_continues()
    {
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            ChatResult = ChatReply("Avec plaisir.", []),
        };
        var shell = CreateShell("instance-result-card", new RecordingProcessFactory(), link, FastTimeouts());
        ((IApprovalPresentationTarget)shell).Publish("""{"type":"generatedCSharpWritePhase","phase":"applied","title":"Modification appliquée","lines":["1 filtre de vue créé"]}""");
        using (var shown = JsonDocument.Parse(shell.SerializeSnapshot()))
        {
            Assert.Equal("applied", shown.RootElement.GetProperty("approval").GetProperty("phase").GetString());
        }

        shell.ReceivePageMessage("""{"type":"sendCommand","text":"merci"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("merci", StringComparison.Ordinal));
        using (var cleared = JsonDocument.Parse(shell.SerializeSnapshot()))
        {
            Assert.False(cleared.RootElement.TryGetProperty("approval", out _));
        }

        ((IApprovalPresentationTarget)shell).Publish("""{"type":"generatedCSharpWritePhase","phase":"applying","title":"Application en cours","lines":["Application au modèle Revit"]}""");
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"attends"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("attends", StringComparison.Ordinal));
        using (var applying = JsonDocument.Parse(shell.SerializeSnapshot()))
        {
            Assert.Equal("applying", applying.RootElement.GetProperty("approval").GetProperty("phase").GetString());
        }

        ((IApprovalPresentationTarget)shell).Publish("""{"type":"renderReview","sessionRef":"session-keep","items":[]}""");
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"encore"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("encore", StringComparison.Ordinal));
        using var kept = JsonDocument.Parse(shell.SerializeSnapshot());
        Assert.Equal("session-keep", kept.RootElement.GetProperty("approval").GetProperty("sessionRef").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirmed_rejection_adds_one_fixed_confirmation_and_new_chat_clears_it(bool diagnostics)
    {
        var shell = CreateShell("instance-rejection", new RecordingProcessFactory(),
            new ScriptedLink { Status = ReadyStatus() }, FastTimeouts());
        if (diagnostics)
        {
            shell.ReceivePageMessage("""{"type":"openDiagnostics"}""");
        }

        shell.Publish("awaiting_approval", "intent-a", "doc-a", "private-summary");
        shell.Publish("dismissed", "intent-b", "doc-a", null);
        shell.Publish("rejected", null, "doc-a", null);
        using (var before = JsonDocument.Parse(shell.SerializeSnapshot()))
        {
            Assert.Empty(before.RootElement.GetProperty("messages").EnumerateArray());
        }

        shell.Publish("rejected", "intent-a", "doc-a", "private-summary");
        shell.Publish("rejected", "intent-a", "doc-a", "private-summary");
        using (var after = JsonDocument.Parse(shell.SerializeSnapshot()))
        {
            var confirmation = Assert.Single(after.RootElement.GetProperty("messages").EnumerateArray());
            Assert.Equal(diagnostics, after.RootElement.GetProperty("status").GetProperty("diagnostics").GetBoolean());
            Assert.Equal("Proposition rejetée.", confirmation.GetProperty("body").GetString());
            Assert.DoesNotContain("private-summary", confirmation.GetRawText(), StringComparison.Ordinal);
            Assert.DoesNotContain("intent-a", confirmation.GetRawText(), StringComparison.Ordinal);
        }

        shell.ReceivePageMessage("""{"type":"newConversation"}""");
        await WaitFor(() =>
        {
            using var snapshot = JsonDocument.Parse(shell.SerializeSnapshot());
            return snapshot.RootElement.GetProperty("messages").GetArrayLength() == 0;
        });
    }

    [Fact]
    public async Task Placement_card_uses_store_state_and_ignores_prose_and_used_tools()
    {
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            ChatResult = ChatReply(
                "Stored a proposal. State: needs_calibration. Preview ready.",
                ["bimit_propose_mep_device_placements"],
                isError: true),
        };
        var shell = CreateShell("instance-placement-state", new RecordingProcessFactory(), link, FastTimeouts());
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Place the devices."}""");
        await WaitFor(() =>
        {
            var snapshot = shell.SerializeSnapshot();
            return snapshot.Contains("Used: Propose MEP placements", StringComparison.Ordinal)
                && snapshot.Contains("\"busy\":false", StringComparison.Ordinal);
        });
        Assert.DoesNotContain("placementProposal", shell.SerializeSnapshot(), StringComparison.Ordinal);

        link.ChatResult = ChatReply("The proposal is stored.", [], placement: "needs_calibration");
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Use the stored proposal."}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("\"placementProposal\":\"needs_calibration\"", StringComparison.Ordinal));

        link.ChatResult = ChatReply("Axes are confirmed.", [], placement: "ready");
        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Confirm the axes."}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("\"placementProposal\":\"ready\"", StringComparison.Ordinal));

        link.DocumentResult = new AssistantIpcMessage(
            AssistantIpcKind.DocumentResult,
            null,
            null,
            null,
            false,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            false,
            Attached: false);
        shell.ReceivePageMessage("""{"type":"removeDocument"}""");
        await WaitFor(() => link.Removes == 1 && !shell.SerializeSnapshot().Contains("placementProposal", StringComparison.Ordinal));

        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        Assert.Contains("Approve and Reject stay on the trusted approval card.", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"confirmProjectAxesPreview\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"reviewInRevit\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"applyApprovedPlacements\" })", page, StringComparison.Ordinal);
        Assert.DoesNotContain("placementActions", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelled_chat_clears_the_activity_feed()
    {
        var link = new ScriptedLink
        {
            Status = ReadyStatus(),
            CancelChat = true,
            ChatResult = ChatReply("unused", []),
        };
        link.Activities.Add(ActivityFrame("mcp_read", "started", "Reading Revit data", "revit_read"));
        var during = new List<string>();
        var shell = CreateShell("instance-cancel", new RecordingProcessFactory(), link, FastTimeouts());
        link.BeforeReturn = () => during.Add(shell.SerializeSnapshot());

        shell.ReceivePageMessage("""{"type":"sendCommand","text":"Stop this."}""");
        await WaitFor(() =>
        {
            var snapshot = shell.SerializeSnapshot();
            return snapshot.Contains("The AI provider did not answer in time.", StringComparison.Ordinal) && snapshot.Contains("\"busy\":false", StringComparison.Ordinal);
        });

        Assert.Contains("Reading Revit data", Assert.Single(during), StringComparison.Ordinal);
        var finished = shell.SerializeSnapshot();
        Assert.Contains("\"busy\":false", finished, StringComparison.Ordinal);
        Assert.DoesNotContain("Reading Revit data", finished, StringComparison.Ordinal);
    }

    private static AssistantIpcMessage ChatReply(string body, IReadOnlyList<string> used, bool isError = false, string? placement = null)
    {
        return new AssistantIpcMessage(
            AssistantIpcKind.ChatResult,
            null,
            null,
            null,
            false,
            "chat",
            null,
            null,
            null,
            null,
            null,
            null,
            "BIM-IT Assistant",
            body,
            isError,
            "GitHub Copilot",
            "ready",
            "auto",
            null,
            "GitHub Copilot · auto",
            UsedTools: used,
            PlacementProposal: placement);
    }

    private static AssistantIpcMessage ActivityFrame(string kind, string state, string label, string? tool)
    {
        return new AssistantIpcMessage(
            AssistantIpcKind.ChatActivity,
            null,
            null,
            null,
            false,
            "pending",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            false,
            ActivityKind: kind,
            ActivityState: state,
            ActivityLabel: label,
            ActivityTool: tool);
    }

    [Fact]
    public void Retry_control_posts_the_bounded_retry_intent()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        Assert.Contains("id=\"retry\"", html, StringComparison.Ordinal);
        Assert.Contains("retryConnection", script, StringComparison.Ordinal);
    }

    private static AssistantIpcTimeouts FastTimeouts(TimeSpan? connect = null)
    {
        return new AssistantIpcTimeouts(
            connect ?? TimeSpan.FromSeconds(2),
            TimeSpan.FromMilliseconds(80),
            TimeSpan.FromMilliseconds(40),
            TimeSpan.FromSeconds(30),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Skills_page_messages_carry_actions_and_opaque_keys_but_never_paths()
    {
        var list = AssistantPageMessages.Parse("""{"type":"skills","action":"reload"}""");
        Assert.True(list.Accepted);
        Assert.Equal(AssistantPageIntent.Skills, list.Intent);

        var detail = AssistantPageMessages.Parse("""{"type":"skills","action":"detail","text":"custom/my-skill"}""");
        Assert.True(detail.Accepted);
        Assert.Equal("custom/my-skill", detail.Text);
        Assert.True(AssistantPageMessages.Parse("""{"type":"skills","action":"disable","text":"built-in/revit-model-query"}""").Accepted);
        Assert.True(AssistantPageMessages.Parse("""{"type":"skills","action":"removeSource","text":"external-0123456789ab"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"import"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"addSource"}""").Accepted);
        Assert.True(AssistantPageMessages.Parse("""{"type":"skills","action":"previewImport"}""").Accepted);
        Assert.True(AssistantPageMessages.Parse("""{"type":"skills","action":"previewLink"}""").Accepted);
        Assert.True(AssistantPageMessages.Parse("""{"type":"skills","action":"openCustomFolder"}""").Accepted);

        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"previewLink","text":"C:\\Users\\x"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"previewImport","text":"\\\\server\\share"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"removeSource","text":"C:\\Users"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"detail"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"execute"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"reload","path":"C:\\x"}""").Accepted);
    }

    [Fact]
    public async Task Detail_only_relays_a_versioned_ordinal_and_never_a_page_path()
    {
        const string hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        var selector = $$"""{"sha256":"{{hash}}","index":127}""";
        var link = new ScriptedLink { Status = ReadyStatus(), SkillsResult = SkillsView("OK") };
        var shell = CreateShell("instance-selector", new RecordingProcessFactory(), link);
        await shell.OpenSessionAsync();
        shell.ReceivePageMessage($$"""{"type":"skills","action":"detail","text":"custom/guide","selector":{{selector}}}""");
        await WaitFor(() => link.SkillRequests.Count == 1);
        var request = Assert.Single(link.SkillRequests);
        Assert.Equal("custom/guide", request.Key);
        Assert.Equal(new AssistantSkillsIpc.FileSelector(hash, 127), request.Selector);
        Assert.Null(request.Path);
        Assert.False(AssistantPageMessages.Parse($$"""{"type":"skills","action":"disable","text":"custom/guide","selector":{{selector}}}""").Accepted);
        Assert.False(AssistantPageMessages.Parse($$"""{"type":"sendCommand","text":"hello","selector":{{selector}}}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"detail","text":"custom/guide","selector":"../file.md"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"detail","text":"custom/../file.md"}""").Accepted);
    }

    [Fact]
    public async Task Add_skills_folder_uses_the_native_picker_and_keeps_the_path_out_of_the_page()
    {
        const string secret = @"C:\Users\someone\OneDrive - Firm\BIM-IT Skills";
        var link = new ScriptedLink { Status = ReadyStatus(), SkillsResult = SkillsView("Preview available.") };
        var folders = new FixedFolderPicker(secret);
        var shell = CreateShell("instance-skills", new RecordingProcessFactory(), link, folders: folders);
        await shell.OpenSessionAsync();

        shell.ReceivePageMessage("""{"type":"skills","action":"previewLink"}""");
        await WaitFor(() => link.SkillRequests.Count == 1 && shell.SerializeSnapshot().Contains("Preview available", StringComparison.Ordinal));

        Assert.Equal("previewLink", link.SkillRequests[0].Action);
        Assert.Equal(secret, link.SkillRequests[0].Path);
        Assert.Equal(1, folders.Calls);
        var snapshot = shell.SerializeSnapshot();
        Assert.DoesNotContain("someone", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("OneDrive", snapshot, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(snapshot);
        var skills = json.RootElement.GetProperty("skills").GetProperty("view");
        Assert.Equal("built_in", skills.GetProperty("skills")[0].GetProperty("source").GetString());
    }

    [Fact]
    public async Task Cancelled_folder_picker_sends_nothing_and_toggles_relay_keys()
    {
        var link = new ScriptedLink { Status = ReadyStatus(), SkillsResult = SkillsView("Disabled revit-model-query.") };
        var shell = CreateShell("instance-skills-2", new RecordingProcessFactory(), link, folders: new FixedFolderPicker(null));
        await shell.OpenSessionAsync();

        shell.ReceivePageMessage("""{"type":"skills","action":"previewImport"}""");
        shell.ReceivePageMessage("""{"type":"skills","action":"disable","text":"built-in/revit-model-query"}""");
        shell.ReceivePageMessage("""{"type":"skills","action":"openCustomFolder"}""");
        await WaitFor(() => link.SkillRequests.Count == 2);

        Assert.Equal("disable", link.SkillRequests[0].Action);
        Assert.Equal("built-in/revit-model-query", link.SkillRequests[0].Key);
        Assert.Null(link.SkillRequests[0].Path);
        Assert.Equal("openCustomFolder", link.SkillRequests[1].Action);
        Assert.Null(link.SkillRequests[1].Path);
    }

    [Fact]
    public async Task Invalid_skill_diagnostic_reaches_the_page_bounded()
    {
        var view = new AssistantSkillsIpc.View
        {
            Skills =
            [
                new AssistantSkillsIpc.SkillView
                {
                    Key = "custom/broken", Name = "broken", Description = "", Source = "custom", SourceId = "custom",
                    SourceLabel = "Custom", Enabled = true, Status = "invalid", Diagnostic = "The front matter has no description.", Files = [],
                },
            ],
            Sources = [new() { Id = "custom", Kind = "custom", Label = "Custom", Status = "ready", SkillCount = 1 }],
        };
        var link = new ScriptedLink { Status = ReadyStatus(), SkillsResult = SkillsMessage(AssistantSkillsIpc.SerializeView(view)!) };
        var shell = CreateShell("instance-skills-3", new RecordingProcessFactory(), link);
        await shell.OpenSessionAsync();

        shell.ReceivePageMessage("""{"type":"skills","action":"list"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("no description", StringComparison.Ordinal));

        var tooLong = view;
        tooLong.Skills![0].Diagnostic = new string('x', AssistantSkillsIpc.MaxDiagnosticCharacters + 1);
        Assert.Null(AssistantSkillsIpc.SerializeView(tooLong));
    }

    [Fact]
    public async Task Skills_publish_only_a_complete_validated_catalog_across_frames()
    {
        var link = new ScriptedLink { Status = ReadyStatus() };
        var shell = CreateShell("paged-skills", new RecordingProcessFactory(), link);
        await shell.OpenSessionAsync();
        var token = new string('b', 64);
        var first = JsonSerializer.Deserialize<AssistantSkillsIpc.View>(SkillsView("Complete").Text!, AssistantSkillsIpc.Options)!;
        first.Sources = [new() { Id = "built-in", Kind = "built_in", Label = "Built-in", Status = "ready", SkillCount = 2 }];
        first.Next = token;
        link.SkillsResult = SkillsMessage(AssistantSkillsIpc.SerializeView(first)!);
        var last = new AssistantSkillsIpc.View { Sources = [], Skills = [new()
        {
            Key = "built-in/second", Name = "second", Description = "Test", Source = "built_in", SourceId = "built-in",
            SourceLabel = "Built-in", Enabled = true, Status = "ready", Sha256 = token,
            Files = ["SKILL.md", .. Enumerable.Range(1, 127).Select(i => $"ref-{i:D3}.txt")],
        }] };
        link.NextSkills = SkillsMessage(AssistantSkillsIpc.SerializeView(last)!);
        shell.ReceivePageMessage("""{"type":"skills","action":"reload"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("built-in/second", StringComparison.Ordinal));
        Assert.Equal(token, link.SkillRequests[1].Token);
        Assert.Contains("ref-127.txt", shell.SerializeSnapshot(), StringComparison.Ordinal);
        Assert.DoesNotContain("\"next\":", shell.SerializeSnapshot(), StringComparison.Ordinal);
        link.NextSkills = link.SkillsResult;
        shell.ReceivePageMessage("""{"type":"skills","action":"reload"}""");
        await WaitFor(() => shell.SerializeSnapshot().Contains("complete Skills list", StringComparison.Ordinal));
        Assert.DoesNotContain("built-in/second", shell.SerializeSnapshot(), StringComparison.Ordinal);
    }

    [Fact]
    public void Only_scoped_settings_actions_can_carry_management_tokens()
    {
        var token = new string('a', 64);
        Assert.True(AssistantPageMessages.Parse($$"""{"type":"skills","action":"resolve","text":"custom/guide","token":"{{token}}"}""").Accepted);
        Assert.True(AssistantPageMessages.Parse($$"""{"type":"skills","action":"confirmLink","token":"{{token}}"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse($$"""{"type":"skills","action":"next","token":"{{token}}"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse($$"""{"type":"skills","action":"reload","token":"{{token}}"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse($$"""{"type":"pageReady","token":"{{token}}"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"confirmLink","token":"../x"}""").Accepted);
    }

    [Fact]
    public void Skills_settings_page_renders_list_badges_and_actions()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));

        Assert.Contains("id=\"settings-open\"", html, StringComparison.Ordinal);
        Assert.Contains(">Skills</button>", html, StringComparison.Ordinal);
        foreach (var id in new[] { "skills-add", "skills-preview", "skills-list", "skills-reload", "skills-import", "skills-add-source", "skills-open-custom", "skills-search", "skills-status", "skill-detail", "skills-sources" })
        {
            Assert.Contains("id=\"" + id + "\"", html, StringComparison.Ordinal);
        }

        Assert.Contains("built_in: \"BUILT-IN\", custom: \"CUSTOM\", external: \"EXTERNAL\"", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"skills\", action: \"reload\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"skills\", action: \"previewImport\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"skills\", action: \"previewLink\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"skills\", action: \"openCustomFolder\" })", page, StringComparison.Ordinal);
        Assert.Contains("action: \"removeSource\", text: button.dataset.removeSource", page, StringComparison.Ordinal);
        Assert.Contains("button.dataset.enabled === \"true\" ? \"disable\" : \"enable\"", page, StringComparison.Ordinal);
        Assert.Contains("action: \"detail\", text: selectedSkill", page, StringComparison.Ordinal);
        Assert.Contains("skill-diagnostic", page, StringComparison.Ordinal);
        Assert.Contains("Built-in Skills are read-only", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"skills\", action: \"reload\" })", page, StringComparison.Ordinal);
        Assert.Contains("id=\"settings-tab-skills\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"settings-skills\"", html, StringComparison.Ordinal);
        Assert.Contains("escapeHtml(detail.content)", page, StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML = detail.content", page, StringComparison.Ordinal);
        Assert.DoesNotContain("contenteditable", html + page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<textarea id=\"skill", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Skill_read_is_labelled_in_used_tools()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "AssistantShell.cs"));
        Assert.Contains("\"bimit_read_skill\" => \"Read skill\"", source, StringComparison.Ordinal);
        Assert.True(AssistantIpc.IsModelToolName("bimit_read_skill"));

        // Generic MCP reads appear under their own MCP names. Trusted writes never qualify.
        Assert.Contains("name.StartsWith(\"revit_\", StringComparison.Ordinal) => name", source, StringComparison.Ordinal);
        Assert.True(AssistantIpc.IsModelToolName("revit_read_spatial_rooms"));
        Assert.True(AssistantIpc.IsModelToolName("revit_get_context"));
        Assert.False(AssistantIpc.IsModelToolName("revit_apply_parameter_updates"));
        Assert.False(AssistantIpc.IsModelToolName("revit_request_mep_device_placement_review"));
        Assert.False(AssistantIpc.IsModelToolName("revit_preview_room_pattern_placements"));
        Assert.False(AssistantIpc.IsModelToolName("revit_Bad-Name"));
    }

    private static AssistantIpcMessage SkillsView(string message)
    {
        var view = new AssistantSkillsIpc.View
        {
            Skills =
            [
                new AssistantSkillsIpc.SkillView
                {
                    Key = "built-in/revit-model-query", Name = "revit-model-query", Description = "Use when inspecting the model.",
                    Source = "built_in", SourceId = "built-in", SourceLabel = "Built-in", Enabled = true, Status = "ready",
                    Sha256 = new string('a', 64), Files = ["SKILL.md"],
                },
            ],
            Sources = [new() { Id = "built-in", Kind = "built_in", Label = "Built-in", Status = "ready", SkillCount = 1 }],
            Message = message,
        };
        return SkillsMessage(AssistantSkillsIpc.SerializeView(view)!);
    }

    private static AssistantIpcMessage SkillsMessage(string json)
    {
        return new AssistantIpcMessage(
            AssistantIpcKind.SkillsResult, null, null, null, false, null, null, null, null, null, null, null, null, null, false, Text: json);
    }

    private sealed class FixedFolderPicker(string? path) : IAssistantFolderPicker
    {
        public int Calls { get; private set; }

        public string? TryPickFolder(string title)
        {
            Calls++;
            return path;
        }
    }

    [Fact]
    public void Connections_settings_separate_providers_from_mcp_clients()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));

        Assert.Contains("id=\"settings-tab-connections\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"settings-connections\"", html, StringComparison.Ordinal);
        Assert.Contains(">AI Providers</button>", html, StringComparison.Ordinal);
        Assert.Contains(">MCP Clients</button>", html, StringComparison.Ordinal);
        Assert.Contains("id=\"copilot-status\"", html, StringComparison.Ordinal);
        Assert.Contains("Coming soon", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Not available", html, StringComparison.Ordinal);
        Assert.Contains("data-copy=\"connections.openai.title\"", html, StringComparison.Ordinal);
        Assert.Contains("data-copy=\"connections.anthropic.title\"", html, StringComparison.Ordinal);
        Assert.Contains("data-copy=\"connections.chatgpt.step1\"", html, StringComparison.Ordinal);
        Assert.Contains("<details class=\"setup-fold\">", html, StringComparison.Ordinal);
        Assert.Contains("src/<wbr>BimIt.Revit.Server/<wbr>bin/<wbr>Release/<wbr>net10.0/<wbr>BimIt.Revit.Server.exe", html, StringComparison.Ordinal);
        Assert.Contains("id=\"settings-skills\" hidden", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Connect<", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ChatGPT is connected", html, StringComparison.Ordinal);

        Assert.Contains("showSettingsPage(\"connections\")", page, StringComparison.Ordinal);
        Assert.Contains("showConnectionsSection(\"clients\")", page, StringComparison.Ordinal);
        Assert.Contains("providerStateLabel(copilotState)", page, StringComparison.Ordinal);
        Assert.Contains("assistantCopy.assistantSession + providerStateLabel(status.mcp)", page, StringComparison.Ordinal);
        Assert.DoesNotContain("type: \"connect", page, StringComparison.Ordinal);
        Assert.DoesNotContain("type: \"registerClient", page, StringComparison.Ordinal);
        var chrome = page[page.IndexOf("function syncSettingsChrome()", StringComparison.Ordinal)..page.IndexOf("function showSettingsPage(", StringComparison.Ordinal)];
        Assert.Contains("settings-open", chrome, StringComparison.Ordinal);
        Assert.Contains("review-pending", chrome, StringComparison.Ordinal);
        Assert.DoesNotContain("post(", chrome, StringComparison.Ordinal);
        Assert.Contains("not_configured: \"Not configured\"", page, StringComparison.Ordinal);
        Assert.Contains("unavailable: \"Unavailable\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_general_page_uses_a_gear_and_a_trusted_boolean_toggle()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var header = html[html.IndexOf("<header", StringComparison.Ordinal)..html.IndexOf("</header>", StringComparison.Ordinal)];

        Assert.Contains("id=\"settings-open\"", header, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Settings\"", header, StringComparison.Ordinal);
        Assert.Contains("title=\"Settings\"", header, StringComparison.Ordinal);
        Assert.Contains("class=\"icon-button\"", header, StringComparison.Ordinal);
        Assert.DoesNotContain(">Settings<", header, StringComparison.Ordinal);
        Assert.Contains("id=\"settings-general\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"settings-tab-general\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"page\">General</button>", html, StringComparison.Ordinal);
        Assert.Contains("id=\"settings-skills\" hidden", html, StringComparison.Ordinal);
        Assert.Contains("Generated model changes", html, StringComparison.Ordinal);
        Assert.Contains("You will still review and approve each change in Revit before it is applied.", html, StringComparison.Ordinal);
        Assert.Contains("How can I help you today?", html, StringComparison.Ordinal);
        Assert.Contains("class=\"composer-bar\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"New chat\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ask about this model, or run a read workflow.", html, StringComparison.Ordinal);

        Assert.Contains("showSettingsPage(\"general\")", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"pageReady\" })", page, StringComparison.Ordinal);
        Assert.Contains("post({ type: \"skills\", action: \"reload\" })", page, StringComparison.Ordinal);
        Assert.Contains("generatedWriteEnabled === true", page, StringComparison.Ordinal);
        Assert.Contains("state.error", page, StringComparison.Ordinal);
        var toggle = page[page.IndexOf("function toggleGeneratedWrite()", StringComparison.Ordinal)..page.IndexOf("function closeSettings()", StringComparison.Ordinal)];
        Assert.Contains("post({ type: \"setGeneratedWriteEnabled\", enabled: generatedWriteEnabled !== true })", toggle, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-checked", toggle, StringComparison.Ordinal);
        Assert.DoesNotContain("path", toggle, StringComparison.Ordinal);
        Assert.DoesNotContain("revit_enable_write", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Generated_write_messages_carry_exactly_one_boolean()
    {
        var off = AssistantPageMessages.Parse("""{"type":"setGeneratedWriteEnabled","enabled":false}""");
        Assert.True(off.Accepted);
        Assert.Equal(AssistantPageIntent.SetGeneratedWriteEnabled, off.Intent);
        Assert.Equal("false", off.Text);

        var on = AssistantPageMessages.Parse("""{"type":"setGeneratedWriteEnabled","enabled":true}""");
        Assert.True(on.Accepted);
        Assert.Equal("true", on.Text);

        Assert.False(AssistantPageMessages.Parse("""{"type":"setGeneratedWriteEnabled"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"setGeneratedWriteEnabled","enabled":true,"action":"on"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"setGeneratedWriteEnabled","enabled":true,"text":"x"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"setGeneratedWriteEnabled","enabled":true,"path":"C:\\\\x"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"setGeneratedWriteEnabled","enabled":"true"}""").Accepted);
        Assert.False(AssistantPageMessages.Parse("""{"type":"skills","action":"reload","enabled":true}""").Accepted);
    }

    [Fact]
    public void Generated_write_setting_round_trips_without_the_provider()
    {
        var root = Path.Combine(Path.GetTempPath(), "revitmcp-assistant-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var store = new GeneratedCSharpWriteEnablementStore(root);
        var factory = new RecordingProcessFactory();
        var link = new ScriptedLink();
        var shell = CreateShell("settings-local", factory, link, generatedWrite: store);

        using (var before = JsonDocument.Parse(shell.SerializeSnapshot()))
        {
            Assert.Equal("unavailable", before.RootElement.GetProperty("status").GetProperty("assistant").GetString());
            Assert.Equal("not_configured", before.RootElement.GetProperty("status").GetProperty("aiProviderState").GetString());
            var settings = before.RootElement.GetProperty("settings");
            Assert.True(settings.GetProperty("generatedWriteEnabled").GetBoolean());
            Assert.True(settings.GetProperty("generatedWriteAvailable").GetBoolean());
            Assert.False(settings.TryGetProperty("error", out _));
        }

        shell.ReceivePageMessage("""{"type":"setGeneratedWriteEnabled","enabled":false}""");
        Assert.False(store.IsEnabled());
        using (var off = JsonDocument.Parse(shell.SerializeSnapshot()))
        {
            Assert.False(off.RootElement.GetProperty("settings").GetProperty("generatedWriteEnabled").GetBoolean());
            Assert.False(off.RootElement.GetProperty("settings").TryGetProperty("error", out _));
        }

        shell.ReceivePageMessage("""{"type":"setGeneratedWriteEnabled","enabled":true}""");
        Assert.True(store.IsEnabled());
        Assert.Equal(0, factory.Starts);
        Assert.Empty(link.SkillRequests);
    }

    [Fact]
    public void Failed_generated_write_save_keeps_the_real_snapshot_value()
    {
        var root = Path.Combine(Path.GetTempPath(), "revitmcp-assistant-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, GeneratedCSharpWriteEnablementStore.FileName);
        File.WriteAllText(path, """{"schema_version":1,"csharp_query_enabled":true,"csharp_write_enabled":false}""");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            var store = new GeneratedCSharpWriteEnablementStore(root);
            var shell = CreateShell("settings-fail", new RecordingProcessFactory(), new ScriptedLink(), generatedWrite: store);
            shell.ReceivePageMessage("""{"type":"setGeneratedWriteEnabled","enabled":true}""");
            using var snapshot = JsonDocument.Parse(shell.SerializeSnapshot());
            var settings = snapshot.RootElement.GetProperty("settings");
            Assert.False(settings.GetProperty("generatedWriteEnabled").GetBoolean());
            Assert.Equal(GeneratedCSharpWriteEnablementStore.SaveFailedMessage, settings.GetProperty("error").GetString());
            Assert.Contains("\"csharp_write_enabled\":false", File.ReadAllText(path), StringComparison.Ordinal);
            Assert.Contains("\"csharp_query_enabled\":true", File.ReadAllText(path), StringComparison.Ordinal);
            Assert.Empty(Directory.GetFiles(root, "*.tmp"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    private static AssistantShell CreateShell(
        string instanceId,
        RecordingProcessFactory factory,
        ScriptedLink link,
        AssistantIpcTimeouts? timeouts = null,
        IAssistantDocumentPicker? picker = null,
        IAssistantFolderPicker? folders = null,
        GeneratedCSharpWriteEnablementStore? generatedWrite = null)
    {
        return new AssistantShell(
            () => instanceId,
            () => true,
            () => ("2026", "26.5.0.55"),
            factory,
            link,
            timeouts,
            picker,
            folders ?? new FixedFolderPicker(null),
            generatedWrite ?? new GeneratedCSharpWriteEnablementStore(Path.Combine(Path.GetTempPath(), "revitmcp-assistant-" + Guid.NewGuid().ToString("N"))));
    }

    private sealed class FixedPicker(string? path) : IAssistantDocumentPicker
    {
        public string? TryPickSupportedDocument() => path;
    }

    private static AssistantIpcMessage ReadyStatus()
    {
        return new AssistantIpcMessage(
            AssistantIpcKind.Status,
            null,
            null,
            null,
            true,
            null,
            null,
            "ready",
            "ready",
            10,
            ["revit_get_context"],
            null,
            null,
            null,
            false);
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (condition())
                {
                    return;
                }
            }
            catch (InvalidOperationException)
            {
                // The transcript list can grow on the assistant thread while a poll enumerates it.
            }

            await Task.Delay(15);
        }

        Assert.True(condition());
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root was not found.");
    }

    private static string Slice(string text, string start, string end)
    {
        var from = text.IndexOf(start, StringComparison.Ordinal);
        var to = text.IndexOf(end, from, StringComparison.Ordinal);
        return text[from..to];
    }

    private sealed class RecordingProcessFactory : IAssistantProcessFactory
    {
        public bool Fail { get; set; }

        public int Starts { get; private set; }

        public List<string> Arguments { get; } = [];

        public List<Handle> Handles { get; } = [];

        public IAssistantProcessHandle Start(string fileName, string arguments)
        {
            if (Fail)
            {
                throw new InvalidOperationException("assistant failed to start");
            }

            Starts++;
            Arguments.Add(arguments);
            var handle = new Handle();
            Handles.Add(handle);
            return handle;
        }

        internal sealed class Handle : IAssistantProcessHandle
        {
            public bool HasExited { get; set; }

            public int Kills { get; private set; }

            public bool Killed => Kills > 0;

            public Action? OnKill { get; set; }

            public void Kill()
            {
                Kills++;
                HasExited = true;
                OnKill?.Invoke();
            }

            public void Dispose()
            {
            }
        }
    }

    private sealed class ScriptedLink : IAssistantLink
    {
        public AssistantIpcMessage? Status { get; set; }

        public AssistantIpcMessage? Result { get; set; }

        public AssistantIpcMessage? ChatResult { get; set; }

        public string? SeenInstance { get; private set; }

        public List<AssistantWorkflowName> Workflows { get; } = [];

        public List<string> Chats { get; } = [];

        public int Resets { get; private set; }

        public List<string> PipeNames { get; } = [];

        public int Connects { get; private set; }

        public bool HoldConnect { get; set; }

        public bool HoldRun { get; set; }

        public bool HoldShutdown { get; set; }

        public bool FailShutdown { get; set; }

        public List<string>? ShutdownOrder { get; set; }

        private readonly TaskCompletionSource _connect = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void ReleaseConnect() => _connect.TrySetResult();

        public async Task<AssistantIpcMessage?> ConnectAsync(
            string pipeName,
            string instanceId,
            string? revitVersion,
            string? revitBuild,
            bool bridgeReady,
            CancellationToken cancellationToken)
        {
            Connects++;
            PipeNames.Add(pipeName);
            SeenInstance = instanceId;
            if (HoldConnect)
            {
                await _connect.Task.WaitAsync(cancellationToken);
            }

            return Status;
        }

        public async Task<AssistantIpcMessage?> RunAsync(string requestId, AssistantWorkflowName workflow, CancellationToken cancellationToken)
        {
            Workflows.Add(workflow);
            if (HoldRun)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return Result;
        }

        public List<AssistantIpcMessage> Activities { get; } = [];

        public bool IncludeForeignActivity { get; set; }

        public bool CancelChat { get; set; }

        public Action? BeforeReturn { get; set; }

        public Task<AssistantIpcMessage?> ChatAsync(
            string requestId,
            string text,
            CancellationToken cancellationToken,
            Action<AssistantIpcMessage>? onActivity)
        {
            Chats.Add(text);
            if (IncludeForeignActivity)
            {
                onActivity?.Invoke(Activity("other-request", "mcp_read", "started", "Reading secret args", "revit_read"));
            }

            foreach (var activity in Activities)
            {
                onActivity?.Invoke(activity with { RequestId = requestId });
            }

            BeforeReturn?.Invoke();
            if (CancelChat)
            {
                throw new OperationCanceledException();
            }

            return Task.FromResult(ChatResult);
        }

        private static AssistantIpcMessage Activity(string requestId, string kind, string state, string label, string? tool)
        {
            return new AssistantIpcMessage(
                AssistantIpcKind.ChatActivity,
                null,
                null,
                null,
                false,
                requestId,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                false,
                ActivityKind: kind,
                ActivityState: state,
                ActivityLabel: label,
                ActivityTool: tool);
        }

        public List<string> Attachments { get; } = [];

        public int Removes { get; private set; }

        public int Previews { get; private set; }

        public int Reviews { get; private set; }

        public int Applies { get; private set; }

        public AssistantIpcMessage? PreviewResult { get; set; }

        public AssistantIpcMessage? DocumentResult { get; set; }

        public Task<AssistantIpcMessage?> ResetConversationAsync(CancellationToken cancellationToken)
        {
            Resets++;
            return Task.FromResult(Status);
        }

        public Task<AssistantIpcMessage?> AttachDocumentAsync(string path, CancellationToken cancellationToken)
        {
            Attachments.Add(path);
            return Task.FromResult(DocumentResult);
        }

        public Task<AssistantIpcMessage?> RemoveDocumentAsync(CancellationToken cancellationToken)
        {
            Removes++;
            return Task.FromResult(DocumentResult);
        }

        public Task<AssistantIpcMessage?> ConfirmProjectAxesPreviewAsync(CancellationToken cancellationToken)
        {
            Previews++;
            return Task.FromResult(PreviewResult);
        }

        public Task<AssistantIpcMessage?> ReviewInRevitAsync(CancellationToken cancellationToken)
        {
            Reviews++;
            return Task.FromResult(PreviewResult);
        }

        public Task<AssistantIpcMessage?> ApplyApprovedPlacementsAsync(CancellationToken cancellationToken)
        {
            Applies++;
            return Task.FromResult(PreviewResult);
        }

        public Task<AssistantIpcMessage?> PreparePatternPreviewAsync(string configuration, CancellationToken cancellationToken)
        {
            return Task.FromResult(PreviewResult);
        }

        public List<(string Role, string Query)> TypeSearches { get; } = [];

        public AssistantIpcMessage? TypeSearchResult { get; set; }

        public Task<AssistantIpcMessage?> SearchPatternTypesAsync(string role, string query, CancellationToken cancellationToken)
        {
            TypeSearches.Add((role, query));
            return Task.FromResult(TypeSearchResult);
        }

        public Task<AssistantIpcMessage?> ReviewPatternInRevitAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(PreviewResult);
        }

        public Task<AssistantIpcMessage?> ApplyApprovedPatternAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(PreviewResult);
        }

        public Task<AssistantIpcMessage?> QueryStatusAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(Status);
        }

        public List<AssistantSkillsIpc.Request> SkillRequests { get; } = [];

        public AssistantIpcMessage? SkillsResult { get; set; }

        public AssistantIpcMessage? NextSkills { get; set; }

        public Task<AssistantIpcMessage?> SkillsAsync(AssistantSkillsIpc.Request request, CancellationToken cancellationToken)
        {
            SkillRequests.Add(request);
            return Task.FromResult(request.Action == "next" ? NextSkills : SkillsResult);
        }

        public Task ShutdownAsync()
        {
            ShutdownOrder?.Add("ipc-shutdown");
            if (FailShutdown)
            {
                return Task.FromException(new IOException("pipe occupied"));
            }

            return HoldShutdown ? Task.Delay(Timeout.Infinite) : Task.CompletedTask;
        }
    }

    private sealed class RecordingApprovalSurface : IApprovalPaneSurface
    {
        private readonly Action _onDispose;

        public RecordingApprovalSurface(Action onDispose)
        {
            _onDispose = onDispose;
        }

        public void BeginAfterShow()
        {
        }

        public void Post(string json)
        {
        }

        public void DisposeSurface() => _onDispose();
    }

    [Fact]
    public async Task Assistant_off_toggle_closes_a_pending_generated_write_review()
    {
        var root = Path.Combine(Path.GetTempPath(), "revitmcp-assistant-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, GeneratedCSharpWriteEnablementStore.FileName),
            """{"schema_version":1,"csharp_write_enabled":true}""");
        var store = new GeneratedCSharpWriteEnablementStore(root);
        var intents = new EphemeralWriteIntentStore();
        var provider = new RevitLocalApprovalProviderStateMachine(intents);
        var controller = new RevitLocalApprovalInteractionController(intents, provider);
        var ui = new ApprovalUiRuntime();
        ui.Attach(new RevitLocalApprovalPresentationAdapter(controller, ui, new DirectApprovalGate()), controller);
        var primary = new ReviewTarget();
        ui.RegisterPrimary(primary);
        var created = intents.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", PendingWriteIntent());
        Assert.Equal(IntentStoreCreateStatus.Created, created.Status);
        var presented = await ui.PresentReviewAsync(created.IntentRef, ControlledWriteIntentKind.GeneratedCSharpWrite, CancellationToken.None);
        Assert.Equal(ApprovalReviewStatus.Started, presented.Status);

        var shell = CreateShell("settings-pending", new RecordingProcessFactory(), new ScriptedLink(), generatedWrite: store);
        shell.AttachApproval(ui);
        shell.ReceivePageMessage("""{"type":"setGeneratedWriteEnabled","enabled":true}""");
        Assert.NotNull(ui.Current);

        shell.ReceivePageMessage("""{"type":"setGeneratedWriteEnabled","enabled":false}""");
        Assert.False(store.IsEnabled());
        Assert.Null(ui.Current);
        Assert.Equal("{\"type\":\"clearReview\"}", primary.LastJson);
        var approve = "{\"type\":\"approveCurrent\",\"sessionRef\":\"" + presented.SessionRef + "\"}";
        Assert.Equal(ApprovalUiDispatchKind.Rejected, ui.Dispatch(new object(), approve, "doc-a").Kind);
    }

    private static GeneratedCSharpWriteIntent PendingWriteIntent()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.ParameterFilter, Name = "Filtre" }],
            [new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit" }],
            [],
            """{"title":"Filtre","details":[{"label":"Murs correspondants","value":"18"},{"label":"Aspect","value":"rouge"}],"linked_source":"Architecture"}""",
            otherDocumentsUnchanged: true);
        return new GeneratedCSharpWriteIntent
        {
            Source = "return 1;",
            SourceSha256 = new string('a', 64),
            AssemblyBytes = [1, 2, 3, 4],
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            Api = new RevitApiIdentity("RevitAPI", "26.5.0.0", "none", 1),
            ChangeGeneration = 0,
            Context = GeneratedWriteContextFixtures.Snapshot(),
            ExpectedAdded = 1,
            ExpectedDeleted = 0,
            ScriptResult = "{}",
            Lines = preview.ToLines(),
            Preview = preview,
        };
    }

    private sealed class DirectApprovalGate : IApprovalRevitGate
    {
        public Task<ApprovalPresentationResult> InvokeAsync(
            CancellationToken cancellationToken,
            Func<string?, Func<bool>, Func<bool>, ApprovalPresentationResult> present)
        {
            return Task.FromResult(present("doc-a", () => true, () => false));
        }

        public Task<ApprovalUiDispatchResult> DispatchAsync(
            CancellationToken cancellationToken,
            Func<object?, string?, ApprovalUiDispatchResult> dispatch)
        {
            return Task.FromResult(dispatch(new object(), "doc-a"));
        }
    }

    private sealed class ReviewTarget : IApprovalPresentationTarget
    {
        public string? LastJson { get; private set; }

        public void Publish(string json) => LastJson = json;

        public void Clear() => LastJson = "{\"type\":\"clearReview\"}";
    }
}
