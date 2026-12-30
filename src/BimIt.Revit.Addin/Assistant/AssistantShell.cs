using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Addin.Assistant;

internal sealed partial class AssistantShell : IApprovalPresentationTarget, IApprovalDeliveryTarget, IControlledWriteOutcomePublisher
{
    private readonly Func<string> _instanceId;
    private readonly Func<bool> _bridgeReady;
    private readonly Func<(string? Version, string? Build)> _revitIdentity;
    private readonly AssistantProcessSupervisor _processes;
    private readonly IAssistantLink _link;
    private readonly AssistantConversation _conversation = new();
    private readonly IAssistantDocumentPicker _documents;
    private readonly IAssistantFolderPicker _folders;
    private JsonElement? _skills;
    private bool _skillsBusy;
    private string? _skillsError;
    private readonly AssistantIpcTimeouts _timeouts;
    private readonly object _gate = new();
    private Task? _startup;
    private Timer? _processWatch;
    private AssistantPaneHost? _pane;
    private string? _pipeName;
    private bool _openRequested;
    private bool _diagnostics;
    private bool _busy;
    private string? _placementProposal;
    private JsonElement? _approvalReview;
    private ApprovalUiRuntime? _approvalRuntime;
    private string? _chatRequestId;
    private readonly List<ActivityNote> _activities = [];
    private string _assistantState = "unavailable";
    private string _mcpState = "unavailable";
    private int? _toolCount;
    private IReadOnlyList<string> _toolNames = [];
    private string? _statusError;
    private string _providerState = "not_configured";
    private string _providerLabel = "Not configured";
    private string? _providerError;
    private AssistantAttachmentChip? _attachment;
    private JsonElement? _patternReview;
    private bool _patternPrepared;
    private readonly Dictionary<string, PatternTypeSearchState> _patternTypes = new(StringComparer.Ordinal);
    private CancellationTokenSource? _providerPoll;
    private Task _sequence = Task.CompletedTask;
    private readonly GeneratedCSharpWriteEnablementStore _generatedWrite;
    private readonly McpClientRegistration _mcpClients = McpClientRegistration.ForHost(typeof(AssistantShell).Assembly.Location);
    private McpClientView _mcpClientView = McpClientView.NotRead();
    private readonly ClaudeDesktopRegistration _claudeDesktop = ClaudeDesktopRegistration.ForHost(typeof(AssistantShell).Assembly.Location);
    private ClaudeDesktopView _claudeDesktopView = ClaudeDesktopView.NotRead();
    private string? _generatedWriteError;
    private readonly ControlledWriteOutcomeLog _outcomes = new();
    private readonly ControlledWriteOutcomeSender _outcomeSender;

    public AssistantShell(
        Func<string> instanceId,
        Func<bool> bridgeReady,
        Func<(string? Version, string? Build)> revitIdentity,
        IAssistantProcessFactory processes,
        IAssistantLink link,
        AssistantIpcTimeouts? timeouts = null,
        IAssistantDocumentPicker? documentPicker = null,
        IAssistantFolderPicker? folderPicker = null,
        GeneratedCSharpWriteEnablementStore? generatedWrite = null)
    {
        _instanceId = instanceId;
        _bridgeReady = bridgeReady;
        _revitIdentity = revitIdentity;
        _processes = new AssistantProcessSupervisor(processes);
        _link = link;
        _outcomeSender = new ControlledWriteOutcomeSender(_outcomes, SendOutcomesAsync);
        _timeouts = timeouts ?? AssistantIpcTimeouts.Default;
        _documents = documentPicker ?? new AssistantOpenFilePicker();
        _folders = folderPicker ?? new AssistantOpenFolderPicker();
        _generatedWrite = generatedWrite ?? new GeneratedCSharpWriteEnablementStore();
    }

    public AssistantConversation Conversation => _conversation;

    public AssistantProcessSupervisor Processes => _processes;

    public bool OpenRequested => _openRequested;

    public void AttachApproval(ApprovalUiRuntime approval)
    {
        ArgumentNullException.ThrowIfNull(approval);
        _approvalRuntime = approval;
        approval.BindOutcomePublisher(this);
    }

    public void AttachPane(AssistantPaneHost pane)
    {
        _pane = pane;
        if (_openRequested)
        {
            pane.NotifyOpened();
            PostSnapshot();
        }
    }

    public bool IsDeliverable => _pane?.ContentReady == true;

    public void Publish(string outcome, string? intentRef, string? documentId, string? summary)
    {
        if (!_outcomes.Record(outcome, intentRef, documentId, summary))
        {
            return;
        }

        if (outcome == "rejected")
        {
            lock (_gate)
            {
                _conversation.Add("assistant", "BIM-IT Assistant", "Proposition rejetée.");
            }

            PostSnapshot();
        }

        _ = _outcomeSender.Notify(snapshot: false);
    }

    public void NoteApprovalDelivered(string postedSnapshot)
    {
        if (!TryReadPostedReviewSession(postedSnapshot, out var sessionRef))
        {
            return;
        }

        _approvalRuntime?.ConfirmDelivery(sessionRef);
    }

    internal static bool TryReadPostedReviewSession(string? postedSnapshot, out string? sessionRef)
    {
        sessionRef = null;
        if (string.IsNullOrWhiteSpace(postedSnapshot))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(postedSnapshot);
            if (!document.RootElement.TryGetProperty("approval", out var approval)
                || approval.ValueKind != JsonValueKind.Object
                || !approval.TryGetProperty("type", out var type)
                || type.GetString() != "renderReview"
                || !approval.TryGetProperty("sessionRef", out var session))
            {
                return false;
            }

            sessionRef = session.GetString();
            return !string.IsNullOrEmpty(sessionRef);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public void NotifyApprovalSurfaceFailed() => _approvalRuntime?.FailDelivery();

    /// <summary>
    /// The page can now receive messages. An earlier snapshot, including a review requested
    /// before the first open, was dropped and must be sent again.
    /// </summary>
    public void NotifyContentReady() => PostSnapshot();

    public void OnRevitStartup()
    {
        _processes.OnRevitStartup();
    }

    public void Show(UIApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);
        _openRequested = true;
        try
        {
            var pane = application.GetDockablePane(new DockablePaneId(AssistantPaneIds.PaneId));
            pane.Show();
        }
        catch (Exception)
        {
            _statusError = "The Assistant pane could not be shown.";
        }

        _pane?.NotifyOpened();
        _ = OpenSessionAsync();
    }

    /// <summary>
    /// Shows the Assistant pane for a trusted review. It does not start the Assistant process or an AI provider.
    /// </summary>
    public bool ShowForApproval(UIApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);
        var alreadyOpen = _openRequested;
        _openRequested = true;
        try
        {
            var pane = application.GetDockablePane(new DockablePaneId(AssistantPaneIds.PaneId));
            pane.Show();
        }
        catch (Exception)
        {
            _openRequested = alreadyOpen;
            return false;
        }

        _pane?.NotifyOpened();
        PostSnapshot();
        return true;
    }

    void IApprovalPresentationTarget.Publish(string json) => PublishApproval(json);

    void IApprovalPresentationTarget.Clear() => ClearApproval();

    private void PublishApproval(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var type = document.RootElement.TryGetProperty("type", out var typeNode)
                ? typeNode.GetString()
                : null;
            if (type is "clearReview" or "unavailable")
            {
                _approvalReview = null;
            }
            else if (type is "renderReview" or "generatedCSharpWritePhase")
            {
                // Keep preview and generated-write terminal phases only. actionResult must not revive Approve.
                _approvalReview = document.RootElement.Clone();
            }
            else
            {
                return;
            }
        }
        catch (JsonException)
        {
            _approvalReview = null;
        }

        PostSnapshot();
    }

    private void ClearApproval()
    {
        _approvalReview = null;
        PostSnapshot();
    }

    private void DismissTerminalGeneratedWriteCard()
    {
        if (_approvalReview is not { } approval
            || !approval.TryGetProperty("type", out var type)
            || type.GetString() != "generatedCSharpWritePhase")
        {
            return;
        }

        var phase = approval.TryGetProperty("phase", out var phaseNode) ? phaseNode.GetString() : null;
        if (phase == "applying")
        {
            return;
        }

        _approvalReview = null;
    }

    internal Task OpenSessionAsync() => EnsureAssistantAsync();

    public void ReceivePageMessage(string json)
    {
        if (ApprovalMessageParser.Parse(json).Accepted)
        {
            if (_pane?.WorkspaceOpen != true)
            {
                _approvalRuntime?.ReceivePageMessage(json);
            }
            return;
        }

        var parsed = AssistantPageMessages.Parse(json);
        if (!parsed.Accepted)
        {
            return;
        }

        switch (parsed.Intent)
        {
            case AssistantPageIntent.PageReady:
                PublishMcpClients(_mcpClients.Inspect);
                PublishClaudeDesktop(_claudeDesktop.Inspect);
                break;
            case AssistantPageIntent.RunQuickAction:
                DismissTerminalGeneratedWriteCard();
                Sequence(() => RunWorkflowAsync(parsed.Action!, DisplayCommand(parsed.Action!)));
                break;
            case AssistantPageIntent.OpenWorkspace:
            case AssistantPageIntent.MoveViewport:
                HandleWorkspace(parsed);
                break;
            case AssistantPageIntent.SendCommand:
                if ((parsed.Token is not null || _sheet is not null || parsed.Text!.Trim() is "/sheet" or "/plan")
                    && !AcceptSubmission(parsed))
                {
                    return;
                }

                DismissTerminalGeneratedWriteCard();
                Sequence(() => HandleCommandAsync(parsed.Text!));
                break;
            case AssistantPageIntent.NewConversation:
                ClearWorkspace();
                DismissTerminalGeneratedWriteCard();
                lock (_gate)
                {
                    ClearChatActivity();
                    _conversation.Reset();
                }
                // Chat reset does not approve, reject, or dismiss the Addin-owned review.
                _attachment = null;
                _patternReview = null;
                _patternTypes.Clear();
                _patternPrepared = false;
                _placementProposal = null;
                PostSnapshot();
                Sequence(ResetProviderAsync);
                break;
            case AssistantPageIntent.AttachDocument:
                AttachFromPicker();
                break;
            case AssistantPageIntent.RemoveDocument:
                Sequence(RemoveDocumentAsync);
                break;
            case AssistantPageIntent.ConfirmProjectAxesPreview:
                Sequence(ConfirmProjectAxesPreviewAsync);
                break;
            case AssistantPageIntent.ReviewInRevit:
                Sequence(() => LocalPlacementActionAsync(
                    "Review in Revit",
                    "The Revit review could not be opened.",
                    token => _link.ReviewInRevitAsync(token)));
                break;
            case AssistantPageIntent.ApplyApprovedPlacements:
                Sequence(() => LocalPlacementActionAsync(
                    "Apply approved placements",
                    "The placement apply could not be completed.",
                    token => _link.ApplyApprovedPlacementsAsync(token)));
                break;
            case AssistantPageIntent.PreparePatternPreview:
                Sequence(() => PreparePatternPreviewAsync(parsed.Text!));
                break;
            case AssistantPageIntent.SearchPatternTypes:
                Sequence(() => SearchPatternTypesAsync(parsed.Action!, parsed.Text!));
                break;
            case AssistantPageIntent.ReviewPatternInRevit:
                Sequence(() => PatternActionAsync(
                    "Review pattern in Revit",
                    "The Revit review could not be opened.",
                    token => _link.ReviewPatternInRevitAsync(token),
                    prepared: false));
                break;
            case AssistantPageIntent.ApplyApprovedPattern:
                Sequence(() => PatternActionAsync(
                    "Apply approved pattern",
                    "The pattern apply could not be completed.",
                    token => _link.ApplyApprovedPatternAsync(token),
                    prepared: false));
                break;
            case AssistantPageIntent.Skills:
                RequestSkills(parsed.Action!, parsed.Text, parsed.Selector, parsed.Token);
                break;
            case AssistantPageIntent.SetGeneratedWriteEnabled:
                ApplyGeneratedWritePreference(parsed.Text == "true");
                break;
            case AssistantPageIntent.SelectProvider:
                PostSnapshot();
                break;
            case AssistantPageIntent.OpenDiagnostics:
                _diagnostics = !_diagnostics;
                PostSnapshot();
                break;
            case AssistantPageIntent.RetryConnection:
                _ = RestartAsync();
                break;
            case AssistantPageIntent.McpClients:
                PublishMcpClients(parsed.Action switch
                {
                    "register" => _mcpClients.Register,
                    "update" => () => _mcpClients.Update(_mcpClientView),
                    _ => _mcpClients.Inspect,
                });
                break;
            case AssistantPageIntent.ClaudeDesktop:
                PublishClaudeDesktop(parsed.Action switch
                {
                    "register" => _claudeDesktop.Register,
                    "update" => () => _claudeDesktop.Update(_claudeDesktopView),
                    _ => _claudeDesktop.Inspect,
                });
                break;
        }
    }

    private void PublishMcpClients(Func<McpClientView> read)
    {
        try
        {
            _mcpClientView = read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _mcpClientView = new McpClientView
            {
                Registration = "failed",
                Detail = "file_locked",
                Connection = "unknown",
            };
        }

        PostSnapshot();
    }

    private void PublishClaudeDesktop(Func<ClaudeDesktopView> read)
    {
        try
        {
            _claudeDesktopView = read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _claudeDesktopView = new ClaudeDesktopView
            {
                Registration = "failed",
                Detail = "file_locked",
                Connection = "unknown",
            };
        }

        PostSnapshot();
    }

    public Task ShutdownAsync()
    {
        ShutdownForHost();
        return Task.CompletedTask;
    }

    internal void ShutdownForHost()
    {
        StopProviderPoll();
        StopProcessWatch();
        try
        {
            _link.ShutdownAsync().Wait(_timeouts.Shutdown);
        }
        catch (Exception)
        {
            // A hung or failed pipe must not skip the process-kill fallback.
        }

        _processes.Shutdown();
        try
        {
            _pane?.DisposeSurface();
        }
        catch (Exception)
        {
            // Pane disposal cannot block the process-kill fallback or Revit shutdown.
        }
    }

    internal void ObserveAssistantProcess()
    {
        if (!_processes.ObserveExit())
        {
            return;
        }

        lock (_gate)
        {
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _providerState = "unavailable";
            _providerLabel = "GitHub Copilot · unavailable";
            _statusError = _processes.Failure;
        }

        PostSnapshot();
    }

    private Task EnsureAssistantAsync()
    {
        lock (_gate)
        {
            if (IsSessionReady())
            {
                PostSnapshot();
                return Task.CompletedTask;
            }

            if (_startup is { IsCompleted: false })
            {
                return _startup;
            }

            _startup = StartAssistantCoreAsync();
            return _startup;
        }
    }

    private bool IsSessionReady()
    {
        return _processes.Phase == AssistantProcessPhase.Ready && _mcpState == "ready" && _processes.IsAlive;
    }

    private async Task StartAssistantCoreAsync()
    {
        ClearWorkspace();
        var executable = AssistantDeployment.FindAssistant(typeof(AssistantShell).Assembly.Location);
        if (executable is null)
        {
            _assistantState = "unavailable";
            _statusError = "BimIt.Revit.Assistant executable was not found.";
            _processes.MarkFailed(_statusError);
            PostSnapshot();
            return;
        }

        _pipeName = AssistantPipeNames.Create(Environment.ProcessId, Guid.NewGuid().ToString("N"));
        var server = AssistantDeployment.FindServer(executable);
        var identity = _revitIdentity();
        var arguments = $"--pipe \"{_pipeName}\" --instance-id \"{_instanceId()}\""
            + (server is null ? "" : $" --server \"{server}\"")
            + (identity.Version is null ? "" : $" --revit-version \"{identity.Version}\"")
            + (identity.Build is null ? "" : $" --revit-build \"{identity.Build}\"");
        _assistantState = "starting";
        _mcpState = "starting";
        PostSnapshot();
        if (!_processes.EnsureStarted(executable, arguments))
        {
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _statusError = _processes.Failure;
            PostSnapshot();
            return;
        }

        try
        {
            using var connect = new CancellationTokenSource(_timeouts.Connect);
            var status = await _link.ConnectAsync(
                _pipeName,
                _instanceId(),
                identity.Version,
                identity.Build,
                _bridgeReady(),
                connect.Token).ConfigureAwait(false);
            ApplyStatus(status);
            if (_mcpState == "ready")
            {
                StartProcessWatch();
                await _outcomeSender.Notify(snapshot: true).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            _processes.MarkFailed(exception.Message);
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _statusError = exception is OperationCanceledException
                ? "The Assistant connection timed out."
                : exception.Message;
            PostSnapshot();
        }
    }

    private Task RestartAsync()
    {
        Task previous;
        lock (_gate)
        {
            previous = _startup ?? Task.CompletedTask;
            _startup = RestartCoreAsync(previous);
            return _startup;
        }
    }

    private async Task RestartCoreAsync(Task previous)
    {
        try
        {
            await previous.ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The failed session is replaced by this retry.
        }

        StopProviderPoll();
        StopProcessWatch();
        try
        {
            await _link.ShutdownAsync().WaitAsync(_timeouts.Shutdown).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Process shutdown below is the fallback when the pipe does not close in time.
        }

        _processes.Shutdown();
        lock (_gate)
        {
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _providerState = "not_configured";
            _providerLabel = "Not configured";
            _providerError = null;
            _statusError = null;
        }

        await StartAssistantCoreAsync().ConfigureAwait(false);
    }

    private void StartProcessWatch()
    {
        StopProcessWatch();
        _processWatch = new Timer(_ => ObserveAssistantProcess(), null, _timeouts.ProcessWatch, _timeouts.ProcessWatch);
    }

    private void StopProcessWatch()
    {
        _processWatch?.Dispose();
        _processWatch = null;
    }

    private async Task HandleCommandAsync(string text)
    {
        _conversation.Add("user", "You", text);
        var workflow = text.Trim() switch
        {
            "/context" => "context",
            "/warnings" => "warnings",
            "/active-view" => "activeView",
            _ => null,
        };
        if (workflow is not null)
        {
            await RunWorkflowAsync(workflow, text).ConfigureAwait(false);
            return;
        }

        await RunChatAsync(text).ConfigureAwait(false);
    }

    private async Task RunChatAsync(string text)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        var requestId = Guid.NewGuid().ToString("N");
        lock (_gate)
        {
            _chatRequestId = requestId;
            _activities.Clear();
        }

        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                await EnsureAssistantAsync().ConfigureAwait(false);
            }

            if (_mcpState != "ready")
            {
                _conversation.Add("error", "Assistant", _statusError ?? "The Assistant is not ready.");
                return;
            }

            await _outcomeSender.Notify(snapshot: false).ConfigureAwait(false);
            using var chatTimeout = new CancellationTokenSource(_timeouts.Chat);
            var result = await _link.ChatAsync(requestId, text, chatTimeout.Token, activity => NoteActivity(requestId, activity)).ConfigureAwait(false);
            if (result is null || result.Kind != AssistantIpcKind.ChatResult)
            {
                _conversation.Add("error", "Assistant", "The Assistant did not return an answer.");
                _processes.MarkFailed("missing chat result");
                _assistantState = "unavailable";
                _mcpState = "unavailable";
                return;
            }

            ApplyProvider(result);
            if (_chatRequestId != requestId)
            {
                return;
            }

            _sheet = result.Sheet;
            if (_sheet is not null)
            {
                _patternReview = null;
                _patternTypes.Clear();
                _patternPrepared = false;
            }

            ApplyPlacement(result.PlacementProposal);

            if (result.PatternReview is not null && RoomPatternReview.TryParse(result.PatternReview, out var review))
            {
                _patternReview = review;
                _patternTypes.Clear();
                _patternPrepared = false;
            }

            lock (_gate)
            {
                if (_chatRequestId == requestId)
                {
                    _conversation.Add(
                        result.IsError ? "error" : "assistant",
                        result.Title ?? "BIM-IT Assistant",
                        result.Body ?? "",
                        UsedLabel(result.UsedTools),
                        _activities.ToArray());
                }
            }
        }
        catch (Exception exception)
        {
            var timedOut = exception is OperationCanceledException;
            var message = timedOut
                ? "The AI provider did not answer in time. The Assistant connection was closed and was not sent again."
                : exception.Message;
            _processes.MarkFailed(message);
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _providerState = "unavailable";
            _providerLabel = "GitHub Copilot · unavailable";
            _statusError = message;
            _conversation.Add("error", "Assistant", message);
        }
        finally
        {
            _busy = false;
            ClearChatActivity();
            PostSnapshot();
        }
    }

    private void NoteActivity(string requestId, AssistantIpcMessage activity)
    {
        if (activity.Kind != AssistantIpcKind.ChatActivity
            || !string.Equals(activity.RequestId, requestId, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(activity.ActivityLabel)
            || string.IsNullOrWhiteSpace(activity.ActivityKind)
            || !AssistantIpc.IsSafeActivity(activity.ActivityKind, activity.ActivityState, activity.ActivityLabel, activity.ActivityTool, activity.SkillRead))
        {
            return;
        }

        lock (_gate)
        {
            if (!string.Equals(_chatRequestId, requestId, StringComparison.Ordinal) || _activities.Count >= AssistantIpc.MaxActivityEvents)
            {
                return;
            }

            _activities.Add(new ActivityNote(_activities.Count, activity.ActivityTool ?? activity.ActivityKind,
                activity.ActivityKind, activity.ActivityLabel, activity.ActivityState!, activity.SkillRead));
        }

        PostSnapshot();
    }

    private void ClearChatActivity()
    {
        lock (_gate)
        {
            _activities.Clear();
            _chatRequestId = null;
        }
    }

    private static object ActivityView(ActivityNote note) => new
    {
        sequence = note.Sequence,
        kind = note.Kind,
        label = note.Label,
        state = note.State,
        skill = note.SkillRead is { } read ? new
        {
            name = read.Name,
            file = read.File,
            source = read.Source,
            sha256 = read.Sha256,
            truncated = read.Truncated,
        } : null,
    };

    private IReadOnlyList<ActivityNote> DisplayActivities()
    {
        List<ActivityNote> copy;
        lock (_gate)
        {
            copy = _activities.ToList();
        }

        var rows = new List<ActivityNote>();
        foreach (var item in copy)
        {
            if (item.State == "completed")
            {
                var index = rows.FindLastIndex(row => row.State == "started" && row.Key == item.Key);
                if (index >= 0)
                {
                    rows[index] = item;
                }
                else
                {
                    rows.Add(item);
                }
            }
            else
            {
                rows.Add(item);
            }
        }

        ActivityNote? current = null;
        for (var index = rows.Count - 1; index >= 0; index--)
        {
            if (rows[index].State == "started")
            {
                current = rows[index];
                break;
            }
        }

        var display = rows.Where(row => row.State == "completed").TakeLast(4).ToList();
        if (current is not null)
        {
            display.Add(current);
        }

        return display;
    }

    private void AttachFromPicker()
    {
        string? selected;
        try
        {
            selected = _documents.TryPickSupportedDocument();
        }
        catch (Exception)
        {
            _conversation.Add("error", "Assistant", "The document could not be chosen.");
            PostSnapshot();
            return;
        }

        if (string.IsNullOrWhiteSpace(selected))
        {
            return;
        }

        Sequence(() => AttachDocumentAsync(selected));
    }

    private async Task AttachDocumentAsync(string path)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                await EnsureAssistantAsync().ConfigureAwait(false);
            }

            if (_mcpState != "ready")
            {
                _conversation.Add("error", "Assistant", _statusError ?? "The Assistant is not ready.");
                return;
            }

            using var timeout = new CancellationTokenSource(_timeouts.Chat);
            var result = await _link.AttachDocumentAsync(path, timeout.Token).ConfigureAwait(false);
            ApplyDocumentResult(result);
        }
        catch (Exception exception)
        {
            var message = exception is OperationCanceledException
                ? "The document could not be attached."
                : "The document could not be attached.";
            _conversation.Add("error", "Assistant", message);
        }
        finally
        {
            _busy = false;
            PostSnapshot();
        }
    }

    private Task LocalPlacementActionAsync(
        string userLine,
        string failure,
        Func<CancellationToken, Task<AssistantIpcMessage?>> call)
    {
        return RunLocalPlacementActionAsync(userLine, failure, call);
    }

    private async Task RunLocalPlacementActionAsync(
        string userLine,
        string failure,
        Func<CancellationToken, Task<AssistantIpcMessage?>> call)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _conversation.Add("user", "You", userLine);
        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                await EnsureAssistantAsync().ConfigureAwait(false);
            }

            if (_mcpState != "ready")
            {
                _conversation.Add("error", "Assistant", _statusError ?? "The Assistant is not ready.");
                return;
            }

            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var result = await call(timeout.Token).ConfigureAwait(false);
            if (result?.Kind != AssistantIpcKind.PreviewResult)
            {
                _conversation.Add("error", "Assistant", failure);
                return;
            }

            _conversation.Add(result.IsError ? "error" : "assistant", result.Title ?? "BIM-IT Assistant", result.Body ?? "");
        }
        catch (Exception)
        {
            _conversation.Add("error", "Assistant", failure);
        }
        finally
        {
            _busy = false;
            PostSnapshot();
        }
    }

    private async Task PreparePatternPreviewAsync(string configuration)
    {
        await PatternActionAsync(
            "Prepare Revit pattern preview",
            "The pattern preview could not be created.",
            token => _link.PreparePatternPreviewAsync(configuration, token),
            prepared: true).ConfigureAwait(false);
    }

    private async Task SearchPatternTypesAsync(string role, string query)
    {
        if (_busy || _patternReview is not JsonElement review)
        {
            return;
        }

        var generation = review.TryGetProperty("generation", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        _busy = true;
        _patternTypes[role] = new PatternTypeSearchState(null, "Searching loaded types…", false);
        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                _patternTypes[role] = new PatternTypeSearchState(null, _statusError ?? "The Assistant is not ready.", true);
                return;
            }

            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var result = await _link.SearchPatternTypesAsync(role, query, timeout.Token).ConfigureAwait(false);
            if (result?.Kind != AssistantIpcKind.PatternTypesResult)
            {
                _patternTypes[role] = new PatternTypeSearchState(null, "The loaded types could not be searched.", true);
                return;
            }

            if (result.IsError || !RoomPatternTypeSearch.TryParseResult(result.Text, out var found))
            {
                _patternTypes[role] = new PatternTypeSearchState(null, result.Body ?? "The loaded types could not be searched.", true);
                return;
            }

            var sameGeneration = found.TryGetProperty("generation", out var foundGeneration) && foundGeneration.GetString() == generation;
            var sameRole = found.TryGetProperty("role", out var foundRole) && foundRole.GetString() == role;
            _patternTypes[role] = sameGeneration && sameRole
                ? new PatternTypeSearchState(found, result.Body ?? "", false)
                : new PatternTypeSearchState(null, "The pattern changed. Search again.", true);
        }
        catch (Exception)
        {
            _patternTypes[role] = new PatternTypeSearchState(null, "The loaded types could not be searched.", true);
        }
        finally
        {
            _busy = false;
            PostSnapshot();
        }
    }

    private async Task PatternActionAsync(
        string title,
        string failure,
        Func<CancellationToken, Task<AssistantIpcMessage?>> call,
        bool prepared)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _conversation.Add("user", "You", title);
        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                await EnsureAssistantAsync().ConfigureAwait(false);
            }

            if (_mcpState != "ready")
            {
                _conversation.Add("error", "Assistant", _statusError ?? "The Assistant is not ready.");
                return;
            }

            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var result = await call(timeout.Token).ConfigureAwait(false);
            if (result?.Kind != AssistantIpcKind.PreviewResult)
            {
                _conversation.Add("error", "Assistant", failure);
                if (prepared)
                {
                    _patternPrepared = false;
                }

                return;
            }

            if (prepared)
            {
                _patternPrepared = !result.IsError;
            }
            else if (result.IsError && string.Equals(result.Title, "Pattern apply", StringComparison.Ordinal))
            {
                _patternPrepared = false;
            }

            _conversation.Add(result.IsError ? "error" : "assistant", result.Title ?? title, result.Body ?? "");
        }
        catch (Exception)
        {
            _conversation.Add("error", "Assistant", failure);
            if (prepared)
            {
                _patternPrepared = false;
            }
        }
        finally
        {
            _busy = false;
            PostSnapshot();
        }
    }

    private async Task ConfirmProjectAxesPreviewAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _conversation.Add("user", "You", "Confirm project axes & preview");
        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                await EnsureAssistantAsync().ConfigureAwait(false);
            }

            if (_mcpState != "ready")
            {
                _conversation.Add("error", "Assistant", _statusError ?? "The Assistant is not ready.");
                return;
            }

            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var result = await _link.ConfirmProjectAxesPreviewAsync(timeout.Token).ConfigureAwait(false);
            if (result?.Kind != AssistantIpcKind.PreviewResult)
            {
                _conversation.Add("error", "Assistant", "The Assistant did not return a preview.");
                return;
            }

            _conversation.Add(result.IsError ? "error" : "assistant", result.Title ?? "Placement preview", result.Body ?? "");
        }
        catch (Exception)
        {
            _conversation.Add("error", "Assistant", "The placement preview could not be created.");
        }
        finally
        {
            _busy = false;
            PostSnapshot();
        }
    }

    private async Task RemoveDocumentAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                if (_sheet?.Batch is not null) ClearWorkspace();
                _attachment = null;
                _patternReview = null;
                _patternTypes.Clear();
                _patternPrepared = false;
                return;
            }

            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var result = await _link.RemoveDocumentAsync(timeout.Token).ConfigureAwait(false);
            if (result?.Kind == AssistantIpcKind.DocumentResult && result.Attached != true)
            {
                if (_sheet?.Batch is not null) ClearWorkspace();
                _attachment = null;
                _patternReview = null;
                _patternTypes.Clear();
                _patternPrepared = false;
                ApplyPlacement(result.PlacementProposal);
            }
            else
            {
                _conversation.Add("error", "Assistant", SafeDocumentMessage(result?.DocumentMessage) ?? "The document could not be removed.");
            }
        }
        catch (Exception)
        {
            _conversation.Add("error", "Assistant", "The document could not be removed.");
        }
        finally
        {
            _busy = false;
            PostSnapshot();
        }
    }

    private void ApplyDocumentResult(AssistantIpcMessage? result)
    {
        if (result?.Kind != AssistantIpcKind.DocumentResult)
        {
            _conversation.Add("error", "Assistant", "The document could not be attached.");
            return;
        }

        ApplyPlacement(result.PlacementProposal);

        if (result.Attached == true && !string.IsNullOrWhiteSpace(result.DisplayName) && result.DocumentKind is not null)
        {
            if (_sheet?.Batch is not null) ClearWorkspace();
            _attachment = new AssistantAttachmentChip(
                result.DisplayName,
                AssistantAttachmentSummary.Describe(result.DocumentKind, result.PageCount, result.VisualCount, result.Truncated == true));
            _patternReview = null;
            _patternTypes.Clear();
            _patternPrepared = false;
            return;
        }

        _conversation.Add("error", "Assistant", SafeDocumentMessage(result.DocumentMessage) ?? "The document could not be attached.");
    }

    private static string? SafeDocumentMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message) || message.Contains(":\\", StringComparison.Ordinal) || message.Contains("\\\\", StringComparison.Ordinal))
        {
            return null;
        }

        return message;
    }

    private async Task ResetProviderAsync()
    {
        _conversation.Reset();
        ClearWorkspace();
        _placementProposal = null;
        _attachment = null;
        _patternReview = null;
        _patternTypes.Clear();
        _patternPrepared = false;
        PostSnapshot();
        if (_mcpState != "ready")
        {
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var status = await _link.ResetConversationAsync(timeout.Token).ConfigureAwait(false);
            if (status?.Kind == AssistantIpcKind.Status)
            {
                ApplyProvider(status);
                PostSnapshot();
            }
        }
        catch (Exception exception)
        {
            var message = exception is OperationCanceledException
                ? "The conversation reset timed out."
                : exception.Message;
            _processes.MarkFailed(message);
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _statusError = message;
            _conversation.Add("error", "Assistant", message);
            PostSnapshot();
        }
    }

    private async Task RunWorkflowAsync(string action, string userTitle)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        if (!_conversation.Entries.Any(entry => entry.Body == userTitle))
        {
            _conversation.Add("user", "You", DisplayCommand(action));
        }

        PostSnapshot();
        try
        {
            if (_mcpState != "ready")
            {
                await EnsureAssistantAsync().ConfigureAwait(false);
            }

            if (_mcpState != "ready")
            {
                _conversation.Add("error", "Assistant", _statusError ?? "The Assistant is not ready.");
                return;
            }

            var workflow = action switch
            {
                "context" => AssistantWorkflowName.Context,
                "warnings" => AssistantWorkflowName.Warnings,
                "activeView" => AssistantWorkflowName.ActiveView,
                _ => (AssistantWorkflowName?)null,
            };
            if (workflow is null)
            {
                return;
            }

            using var workflowTimeout = new CancellationTokenSource(_timeouts.Workflow);
            var result = await _link.RunAsync(Guid.NewGuid().ToString("N"), workflow.Value, workflowTimeout.Token).ConfigureAwait(false);
            if (result is null || result.Kind != AssistantIpcKind.WorkflowResult)
            {
                _conversation.Add("error", "Assistant", "The Assistant did not return a result.");
                _processes.MarkFailed("missing result");
                _assistantState = "unavailable";
                _mcpState = "unavailable";
                return;
            }

            _conversation.Add(result.IsError ? "error" : "assistant", result.Title ?? "Assistant", result.Body ?? "");
        }
        catch (Exception exception)
        {
            var timedOut = exception is OperationCanceledException;
            var message = timedOut ? "The Assistant workflow timed out. It was not sent again." : exception.Message;
            _processes.MarkFailed(message);
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _statusError = message;
            _conversation.Add("error", "Assistant", message);
        }
        finally
        {
            _busy = false;
            PostSnapshot();
        }
    }

    private void ApplyStatus(AssistantIpcMessage? status)
    {
        if (status is null || status.Kind != AssistantIpcKind.Status)
        {
            _assistantState = "unavailable";
            _mcpState = "unavailable";
            _statusError = "The Assistant did not report status.";
            _processes.MarkFailed(_statusError);
        }
        else
        {
            _assistantState = status.AssistantState ?? "unavailable";
            _mcpState = status.McpState ?? "unavailable";
            _toolCount = status.ToolCount;
            _toolNames = status.ToolNames ?? [];
            _statusError = status.Error;
            ApplyProvider(status);
            if (_mcpState == "ready")
            {
                _processes.MarkReady();
                StartProviderPoll();
            }
            else
            {
                _processes.MarkFailed(status.Error ?? "MCP unavailable");
            }
        }

        PostSnapshot();
    }

    private void PostSnapshot()
    {
        var json = SerializeSnapshot();
        if (_pane?.Post(json) == true)
        {
            NoteApprovalDelivered(json);
        }
    }

    private async Task<bool> SendOutcomesAsync(string payload, CancellationToken cancellationToken)
    {
        var ack = await _link.PublishWriteOutcomesAsync(_instanceId(), payload, cancellationToken).ConfigureAwait(false);
        return ack?.Kind == AssistantIpcKind.WriteOutcomeAck;
    }

    internal string SerializeSnapshot()
    {
        var messages = _conversation.Entries.Select(entry =>
        {
            var message = new Dictionary<string, object?>
            {
                ["role"] = entry.Role,
                ["title"] = entry.Title,
                ["body"] = entry.Body,
            };
            if (!string.IsNullOrWhiteSpace(entry.Used))
            {
                message["used"] = entry.Used;
            }

            if (entry.Activities is { } events)
            {
                message["activities"] = events.Select(ActivityView).ToArray();
                message["activityLimitReached"] = events.Length >= AssistantIpc.MaxActivityEvents;
            }

            return message;
        }).ToArray();
        var status = new Dictionary<string, object?>
        {
            ["revitBridge"] = _bridgeReady() ? "ready" : "unavailable",
            ["assistant"] = _assistantState,
            ["mcp"] = _mcpState,
            ["aiProvider"] = _providerLabel,
            ["aiProviderState"] = _providerState,
            ["providers"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["id"] = AssistantProviderChoice.CopilotId,
                    ["label"] = AssistantProviderChoice.CopilotLabel,
                    ["state"] = _providerState,
                    ["active"] = true,
                },
            },
            ["providerError"] = _providerError,
            ["toolCount"] = _toolCount,
            ["toolNames"] = _toolNames,
            ["error"] = _statusError,
            ["busy"] = _busy,
            ["diagnostics"] = _diagnostics,
        };
        if (_busy)
        {
            var activities = DisplayActivities().Select(ActivityView).ToArray();
            if (activities.Length > 0)
            {
                status["activities"] = activities;
            }
        }

        var snapshot = new Dictionary<string, object?>
        {
            ["type"] = "snapshot",
            ["status"] = status,
            ["messages"] = messages,
            ["empty"] = messages.Length == 0,
            ["conversationId"] = _conversation.ConversationId,
        };
        if (_placementProposal is not null)
        {
            snapshot["placementProposal"] = _placementProposal;
        }

        if (_approvalReview is { } approval)
        {
            snapshot["approval"] = approval;
        }
        if (_attachment is not null)
        {
            snapshot["attachment"] = new Dictionary<string, string>
            {
                ["displayName"] = _attachment.DisplayName,
                ["summary"] = _attachment.Summary,
            };
        }

        if (_patternReview is JsonElement review)
        {
            snapshot["patternReview"] = review;
            snapshot["patternPrepared"] = _patternPrepared;
            if (_patternTypes.Count > 0)
            {
                snapshot["patternTypes"] = _patternTypes.ToDictionary(
                    pair => pair.Key,
                    pair => (object)new Dictionary<string, object?>
                    {
                        ["message"] = pair.Value.Message,
                        ["isError"] = pair.Value.IsError,
                        ["result"] = pair.Value.Result,
                    },
                    StringComparer.Ordinal);
            }
        }

        if (_skills is not null || _skillsBusy || _skillsError is not null)
        {
            snapshot["skills"] = new Dictionary<string, object?>
            {
                ["view"] = _skills,
                ["busy"] = _skillsBusy,
                ["error"] = _skillsError,
            };
        }

        AddWorkspaceSnapshot(snapshot);
        snapshot["mcpClients"] = _mcpClientView.ToSnapshot();
        snapshot["claudeDesktop"] = _claudeDesktopView.ToSnapshot();
        snapshot["settings"] = SettingsSnapshot();

        return JsonSerializer.Serialize(snapshot);
    }

    private Dictionary<string, object?> SettingsSnapshot()
    {
        var state = _generatedWrite.GetState();
        var error = state.Error ?? _generatedWriteError;
        var settings = new Dictionary<string, object?>
        {
            ["generatedWriteEnabled"] = state.Enabled,
            ["generatedWriteAvailable"] = state.Available,
        };
        if (error is not null)
        {
            settings["error"] = error;
        }

        return settings;
    }

    private void ApplyGeneratedWritePreference(bool enabled)
    {
        var state = _generatedWrite.SetEnabled(enabled);
        _generatedWriteError = state.Error;
        if (!state.Enabled)
        {
            _approvalRuntime?.DismissPendingGeneratedWrite();
        }

        PostSnapshot();
    }

    private void ApplyPlacement(string? state)
    {
        _placementProposal = state is "ready" or "needs_calibration" ? state : null;
    }

    private static string? UsedLabel(IReadOnlyList<string>? names)
    {
        if (names is null || names.Count == 0)
        {
            return null;
        }

        var labels = new List<string>();
        foreach (var name in names)
        {
            var label = name switch
            {
                "bimit_get_model_context" => "Model context",
                "bimit_get_warnings" => "Analyze warnings",
                "bimit_get_active_view_elements" => "Active view",
                "bimit_inspect_selection" => "Inspect selection",
                "bimit_explore_selected_mep" => "Explore selected MEP",
                "bimit_propose_mep_device_placements" => "Propose MEP placements",
                "bimit_propose_room_pattern" => "Propose room pattern",
                "bimit_read_skill" => "Read skill",
                _ when AssistantIpc.IsModelToolName(name) && name.StartsWith("revit_", StringComparison.Ordinal) => name,
                _ => null,
            };
            if (label is not null && !labels.Contains(label, StringComparer.Ordinal))
            {
                labels.Add(label);
            }
        }

        return labels.Count == 0 ? null : "Used: " + string.Join(", ", labels);
    }

    private void ApplyProvider(AssistantIpcMessage status)
    {
        if (status.ProviderState is null)
        {
            return;
        }

        _providerState = status.ProviderState;
        if (!string.IsNullOrWhiteSpace(status.ProviderLabel))
        {
            _providerLabel = status.ProviderLabel;
        }

        _providerError = status.ProviderError;
    }

    private void StartProviderPoll()
    {
        if (_providerState != "starting" || _providerPoll is not null)
        {
            return;
        }

        var poll = new CancellationTokenSource();
        _providerPoll = poll;
        _ = PollProviderAsync(poll.Token);
    }

    private void StopProviderPoll()
    {
        _providerPoll?.Cancel();
        _providerPoll?.Dispose();
        _providerPoll = null;
    }

    private async Task PollProviderAsync(CancellationToken cancellationToken)
    {
        try
        {
            for (var attempt = 0; attempt < 60 && !cancellationToken.IsCancellationRequested; attempt++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
                if (_providerState != "starting")
                {
                    return;
                }

                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeout.CancelAfter(_timeouts.Connect);
                    var status = await _link.QueryStatusAsync(timeout.Token).ConfigureAwait(false);
                    if (status?.Kind == AssistantIpcKind.Status)
                    {
                        ApplyProvider(status);
                        PostSnapshot();
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                }

                if (_providerState != "starting")
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
        }
    }

    private void Sequence(Func<Task> action)
    {
        lock (_gate)
        {
            var previous = _sequence;
            _sequence = InvokeAfter(previous, action);
        }
    }

    private static async Task InvokeAfter(Task previous, Func<Task> action)
    {
        try
        {
            await previous.ConfigureAwait(false);
        }
        catch (Exception)
        {
        }

        await action().ConfigureAwait(false);
    }

    /// <summary>
    /// Settings → Skills relay. Skill parsing and validation stay in the Assistant process. The add-in only opens the
    /// native folder picker and forwards the chosen path over the trusted pipe. The path never reaches the WebView.
    /// </summary>
    private void RequestSkills(string action, string? text, AssistantSkillsIpc.FileSelector? selector, string? token)
    {
        var request = new AssistantSkillsIpc.Request { Action = action, Selector = selector, Token = token };
        switch (action)
        {
            case "confirmImport":
            case "resolve":
            case "detail":
            case "enable":
            case "disable":
                request.Key = text;
                break;
            case "removeSource":
                request.SourceId = text;
                break;
            case "previewLink":
            case "previewImport":
                string? folder;
                try
                {
                    folder = _folders.TryPickFolder(action == "previewImport"
                        ? "Choose a Skill or library to preview for import"
                        : "Choose a Skill or library to preview for linking");
                }
                catch (Exception)
                {
                    _skillsError = "The folder could not be chosen.";
                    PostSnapshot();
                    return;
                }

                if (string.IsNullOrWhiteSpace(folder))
                {
                    return;
                }

                request.Path = folder;
                break;
        }

        Sequence(() => SkillsAsync(request));
    }

    private async Task SkillsAsync(AssistantSkillsIpc.Request request)
    {
        _skillsBusy = true;
        _skillsError = null;
        PostSnapshot();
        try
        {
            if (_assistantState != "ready")
            {
                await EnsureAssistantAsync().ConfigureAwait(false);
            }

            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var result = await _link.SkillsAsync(request, timeout.Token).ConfigureAwait(false);
            if (result?.Kind == AssistantIpcKind.SkillsResult && AssistantSkillsIpc.TryParseView(result.Text, out var view))
            {
                _skills = await CompleteSkillsAsync(view, timeout.Token).ConfigureAwait(false);
            }
            else
            {
                _skills = null;
                _skillsError = _assistantState == "ready" ? "Skills could not be loaded." : _statusError ?? "The Assistant is not running.";
            }
        }
        catch (Exception)
        {
            _skills = null;
            _skillsError = "Could not load the complete Skills list. Reload and try again.";
        }
        finally
        {
            _skillsBusy = false;
            PostSnapshot();
        }
    }

    // Publish one complete catalog or fail the refresh. A continuation never comes from the page.
    private async Task<JsonElement> CompleteSkillsAsync(JsonElement first, CancellationToken cancellationToken)
    {
        var options = AssistantSkillsIpc.Options;
        var catalog = first.Deserialize<AssistantSkillsIpc.View>(options)!;
        var sources = catalog.Sources!;
        var rows = catalog.Skills!;
        var total = sources.Sum(source => source.SkillCount);
        while (catalog.Next is not null)
        {
            var request = new AssistantSkillsIpc.Request { Action = "next", Token = catalog.Next };
            var result = await _link.SkillsAsync(request, cancellationToken).ConfigureAwait(false);
            if (result?.Kind != AssistantIpcKind.SkillsResult || result.IsError
                || !AssistantSkillsIpc.TryParseView(result.Text, out var view))
            {
                throw new InvalidDataException();
            }

            var page = view.Deserialize<AssistantSkillsIpc.View>(options)!;
            if (page.IsError || page.Skills!.Count == 0 || page.Sources!.Count != 0
                || rows.Count + page.Skills.Count > total)
            {
                throw new InvalidDataException();
            }

            rows.AddRange(page.Skills);
            catalog.Next = page.Next;
        }

        if (rows.Count != total || rows.Select(item => item.Key).Distinct().Count() != total
            || sources.Select(source => source.Id).Distinct().Count() != sources.Count
            || sources.Any(source => rows.Count(row => row.SourceId == source.Id) != source.SkillCount))
        {
            throw new InvalidDataException();
        }

        return JsonSerializer.SerializeToElement(catalog, options);
    }

    private sealed record AssistantAttachmentChip(string DisplayName, string Summary);


    private static string DisplayCommand(string action)
    {
        return action switch
        {
            "context" => "Model context",
            "warnings" => "Analyze warnings",
            "activeView" => "Active view elements",
            _ => action,
        };
    }
}

internal static class AssistantDeployment
{
    public static string? FindAssistant(string? addinAssemblyPath)
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("BIMIT_REVIT_ASSISTANT");
        if (File.Exists(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        var start = string.IsNullOrEmpty(addinAssemblyPath)
            ? AppContext.BaseDirectory
            : Path.GetDirectoryName(addinAssemblyPath) ?? AppContext.BaseDirectory;
        return Find(start, "BimIt.Revit.Assistant.exe",
            Path.Combine("src", "BimIt.Revit.Assistant", "bin", "Release", "net10.0", "BimIt.Revit.Assistant.exe"),
            Path.Combine("src", "BimIt.Revit.Assistant", "bin", "Debug", "net10.0", "BimIt.Revit.Assistant.exe"));
    }

    public static string? FindServer(string assistantExecutable)
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("BIMIT_REVIT_SERVER");
        if (File.Exists(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        var start = Path.GetDirectoryName(assistantExecutable) ?? AppContext.BaseDirectory;
        return Find(start, "BimIt.Revit.Server.exe",
            Path.Combine("src", "BimIt.Revit.Server", "bin", "Release", "net10.0", "BimIt.Revit.Server.exe"),
            Path.Combine("src", "BimIt.Revit.Server", "bin", "Debug", "net10.0", "BimIt.Revit.Server.exe"));
    }

    private static string? Find(string startDirectory, params string[] tails)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            foreach (var tail in tails)
            {
                var candidate = Path.Combine(directory.FullName, tail);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            directory = directory.Parent;
        }

        return null;
    }
}

internal sealed class ProcessAssistantFactory : IAssistantProcessFactory
{
    public IAssistantProcessHandle Start(string fileName, string arguments)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };
        if (!process.Start())
        {
            throw new InvalidOperationException("The Assistant process did not start.");
        }

        return new ProcessHandle(process);
    }

    private sealed class ProcessHandle(Process process) : IAssistantProcessHandle
    {
        public bool HasExited => process.HasExited;

        public void Kill() => process.Kill(entireProcessTree: true);

        public void Dispose() => process.Dispose();
    }
}

internal sealed record PatternTypeSearchState(System.Text.Json.JsonElement? Result, string Message, bool IsError);
