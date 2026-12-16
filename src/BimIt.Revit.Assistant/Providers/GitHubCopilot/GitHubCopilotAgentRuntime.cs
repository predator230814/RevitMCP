using BimIt.Revit.Assistant.Ipc;
using BimIt.Revit.Assistant.Patterns;
using GitHub.Copilot;

namespace BimIt.Revit.Assistant.Providers.GitHubCopilot;

internal sealed class GitHubCopilotAgentRuntime : IAssistantAgentRuntime
{
    private AssistantMcpReadFacade _tools;
    private AssistantGeneratedCSharpWriteFacade _writes;
    private AssistantUiInteractionFacade _interactions;
    private AssistantWorkingSetFacade _workingSets;
    private readonly IAssistantToolSession _toolSession;
    private readonly string _instanceId;
    private readonly AssistantDocumentBinding _binding = new();
    private readonly MepDevicePlacementProposalTool _proposals;
    private readonly RoomPatternProposalTool _roomPatterns;
    private readonly MepDevicePlacementProposalStore _proposalStore;
    private readonly RoomPatternStore _patternStore;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private readonly string _directory;
    private readonly CopilotAttachmentDelivery _delivery = new();
    private readonly BimItSkillTool _skills;
    private readonly AssistantActivityBus _activity = new();
    private readonly AssistantSkillDelivery _skillDelivery = new();
    private readonly AssistantTurnCallLog _calls = new();
    private readonly AssistantDiscoveryBudget _budget = new();
    private readonly AssistantWriteOutcomeLedger? _outcomes;
    private CopilotClient? _client;
    private CopilotSession? _session;
    private IDisposable? _modelEvents;
    private int _sessionTurns;

    public GitHubCopilotAgentRuntime(
        IAssistantToolSession session,
        string instanceId,
        MepDevicePlacementProposalStore proposalStore,
        Func<string?> currentAttachmentId,
        RoomPatternStore patternStore,
        Func<AssistantDocumentArtifact?> currentAttachment,
        string? runtimeDirectory = null,
        BimIt.Revit.Skills.SkillRegistry? skills = null,
        IReadOnlyList<AssistantMcpToolDescriptor>? mcpTools = null,
        AssistantWriteOutcomeLedger? outcomes = null)
    {
        _outcomes = outcomes;
        _toolSession = session ?? throw new ArgumentNullException(nameof(session));
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("An exact instance_id is required.", nameof(instanceId));
        }

        _instanceId = instanceId;
        _proposalStore = proposalStore ?? throw new ArgumentNullException(nameof(proposalStore));
        _patternStore = patternStore ?? throw new ArgumentNullException(nameof(patternStore));
        ArgumentNullException.ThrowIfNull(currentAttachmentId);
        ArgumentNullException.ThrowIfNull(currentAttachment);
        _tools = new AssistantMcpReadFacade(session, instanceId, mcpTools, _activity, _calls, _budget, _binding);
        _writes = new AssistantGeneratedCSharpWriteFacade(session, instanceId, mcpTools, _activity, _calls, _budget);
        _interactions = new AssistantUiInteractionFacade(session, instanceId, mcpTools, _binding, _activity, _calls);
        _workingSets = new AssistantWorkingSetFacade(session, instanceId, mcpTools, _binding, _activity, _calls);
        _proposals = new MepDevicePlacementProposalTool(session, instanceId, proposalStore, currentAttachmentId);
        _roomPatterns = new RoomPatternProposalTool(session, instanceId, patternStore, currentAttachment);
        _skills = new BimItSkillTool(() => skills, _activity, _calls, _budget);
        _directory = string.IsNullOrWhiteSpace(runtimeDirectory) ? CopilotRuntimeDirectory.Create() : runtimeDirectory;
        Directory.CreateDirectory(_directory);
        Status = AssistantProviderStatus.NotConfigured;
    }

    /// <summary>Re-read tools/list after New Chat rotated the MCP server process. The session object is unchanged.</summary>
    internal void ReplaceMcpTools(IReadOnlyList<AssistantMcpToolDescriptor>? mcpTools)
    {
        _tools = new AssistantMcpReadFacade(_toolSession, _instanceId, mcpTools, _activity, _calls, _budget, _binding);
        _writes = new AssistantGeneratedCSharpWriteFacade(_toolSession, _instanceId, mcpTools, _activity, _calls, _budget);
        _interactions = new AssistantUiInteractionFacade(_toolSession, _instanceId, mcpTools, _binding, _activity, _calls);
        _workingSets = new AssistantWorkingSetFacade(_toolSession, _instanceId, mcpTools, _binding, _activity, _calls);
    }

    public AssistantProviderStatus Status { get; private set; }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (Status.State == AssistantProviderState.Ready)
        {
            return;
        }

        Status = new AssistantProviderStatus(GitHubCopilotSessionBlueprint.ProviderName, AssistantProviderState.Starting, null, null);
        await Task.Yield();
        using var budget = Budget(AssistantProviderTimeouts.Default.Initialization, cancellationToken);
        var acquired = false;
        try
        {
            await _gate.WaitAsync(budget.Token).ConfigureAwait(false);
            acquired = true;
            if (_stop.IsCancellationRequested || Status.State == AssistantProviderState.Ready)
            {
                return;
            }

            Status = new AssistantProviderStatus(GitHubCopilotSessionBlueprint.ProviderName, AssistantProviderState.Starting, null, null);
            await StartSessionAsync(budget.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException)
        {
            if (Status.State != AssistantProviderState.Ready)
            {
                await StopQuietlyAsync().ConfigureAwait(false);
                Status = Unavailable(AssistantProviderTimeouts.InitializationTimedOut);
            }
        }
        catch (Exception exception)
        {
            await StopQuietlyAsync().ConfigureAwait(false);
            Status = Unavailable(AssistantSafeText.Clean(exception.Message, 400));
        }
        finally
        {
            if (acquired)
            {
                _gate.Release();
            }
        }
    }

    public async Task<AssistantAgentTurn> SendAsync(AssistantAgentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var userText = request.Text ?? "";
        if (string.IsNullOrWhiteSpace(userText))
        {
            return Observed("BIM-IT Assistant", "Enter a question about this Revit session.", true);
        }

        await InitializeAsync(cancellationToken).ConfigureAwait(false);
        if (Status.State != AssistantProviderState.Ready || _session is null)
        {
            var detail = Status.SafeError ?? GitHubCopilotSessionBlueprint.SignInRequired;
            var signIn = string.Equals(detail, GitHubCopilotSessionBlueprint.SignInRequired, StringComparison.Ordinal);
            return Observed("BIM-IT Assistant", detail, !signIn);
        }

        using var budget = Budget(AssistantProviderTimeouts.Default.Turn, cancellationToken);
        var acquired = false;
        var traceTurn = false;
        try
        {
            await _gate.WaitAsync(budget.Token).ConfigureAwait(false);
            acquired = true;
            _tools.ConsumeUsedTools();
            _writes.ConsumeUsedTools();
            _interactions.ConsumeUsedTools();
            _workingSets.ConsumeUsedTools();
            _proposals.ConsumeUsedTools();
            _roomPatterns.ConsumeUsedTools();
            _skills.ConsumeUsedTools();
            _skills.ConsumeActivities();
            if (_session is null)
            {
                return Observed("BIM-IT Assistant", Status.SafeError ?? "The AI provider is unavailable.", true, ConsumeTurnTools());
            }

            _activity.Bind(request.Activity);
            try
            {
                _activity.Report(AssistantActivityLabels.Preparing());
                _calls.BeginTurn();
                _budget.BeginTurn();
                traceTurn = true;
                var attachment = _delivery.ShouldDeliver(request.Attachment) ? request.Attachment : null;
                var skillSummaries = _skillDelivery.Take(request.Skills);
                string? outcomeNote = null;
                var outcomeIds = Array.Empty<AssistantWriteOutcomeLedger.SeenNotice>();
                if (_outcomes is not null)
                {
                    outcomeNote = _outcomes.Peek(out outcomeIds);
                }
                var message = await _session.SendAndWaitAsync(
                    CopilotTurnComposer.Compose(
                        AssistantWriteOutcomePrompt.Compose(
                            AssistantRevitStatePrompt.Compose(AssistantSkillPrompt.Compose(userText.Trim(), skillSummaries), _sessionTurns > 0),
                            outcomeNote),
                        attachment),
                    AssistantProviderTimeouts.Default.Turn,
                    budget.Token).ConfigureAwait(false);
                _sessionTurns++;
                if (attachment is not null)
                {
                    _delivery.MarkDelivered(attachment.ArtifactId);
                }

                if (skillSummaries is not null)
                {
                    _skillDelivery.MarkDelivered(skillSummaries);
                }

                var data = message?.Data;
                RememberModel(data?.Model);
                var content = AssistantSafeText.Clean(data?.Content, 16_000);
                if (string.IsNullOrWhiteSpace(content))
                {
                    content = "The assistant did not return an answer.";
                }

                _activity.Report(AssistantActivityLabels.PreparingResponse());
                if (_client is not null)
                {
                    try
                    {
                        var completion = await PatternTargetOrchestrator.CompleteAsync(
                            _patternStore,
                            new GitHubCopilotPatternTargetReasoner(_client, _directory, Status.Model),
                            budget.Token).ConfigureAwait(false);
                        if (completion is not null)
                        {
                            content = PatternTargetCompletionText.Compose(completion);
                        }
                    }
                    catch (OperationCanceledException) when (_stop.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                    }
                }

                _outcomes?.MarkSeen(outcomeIds);
                return Observed("BIM-IT Assistant", content, false, ConsumeTurnTools(), _patternStore.PeekReviewJson(), _skills.ConsumeActivities());
            }
            finally
            {
                _activity.Clear();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !_stop.IsCancellationRequested)
        {
            if (IsTurnTimeout(exception) && _session is not null)
            {
                var recovery = await AssistantTurnTimeoutRecovery.ApplyAsync(
                    () => _session.AbortAsync(CancellationToken.None),
                    RecreateSessionAfterTimeoutAsync).ConfigureAwait(false);
                if (recovery == AssistantTurnTimeoutRecoveryKind.ProviderUnavailable)
                {
                    Status = Unavailable(AssistantProviderTimeouts.TurnTimedOut);
                }
                else if (recovery == AssistantTurnTimeoutRecoveryKind.SessionRecreated)
                {
                    _outcomes?.MarkCurrentUnseen();
                    Status = ReadyStatus();
                }

                return Observed("BIM-IT Assistant", AssistantProviderTimeouts.TurnTimedOut, true, ConsumeTurnTools());
            }

            if (_session is not null)
            {
                try
                {
                    await _session.AbortAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception)
                {
                }
            }

            var safe = request.Attachment?.VisualPages.Count > 0 && IsVisionRejection(exception.Message)
                ? "The AI provider could not read the attached pages."
                : AssistantSafeText.Clean(exception.Message, 400);
            Status = Unavailable(string.IsNullOrWhiteSpace(safe) ? "The AI provider is unavailable." : safe);
            return Observed("BIM-IT Assistant", Status.SafeError!, true, ConsumeTurnTools());
        }
        finally
        {
            if (traceTurn)
            {
                WriteTurnTrace();
            }

            if (acquired)
            {
                _gate.Release();
            }
        }

        AssistantAgentTurn Observed(
            string title,
            string body,
            bool isError,
            IReadOnlyList<string>? tools = null,
            string? pattern = null,
            IReadOnlyList<AssistantActivity>? activities = null)
            => new(title, body, isError, tools, pattern, activities, _proposalStore.PresentationState);

        IReadOnlyList<string> ConsumeTurnTools()
        {
            var names = new List<string>();
            foreach (var name in _tools.ConsumeUsedTools())
            {
                AddUsed(names, name);
            }

            foreach (var name in _writes.ConsumeUsedTools())
            {
                AddUsed(names, name);
            }

            foreach (var name in _interactions.ConsumeUsedTools())
            {
                AddUsed(names, name);
            }

            foreach (var name in _workingSets.ConsumeUsedTools())
            {
                AddUsed(names, name);
            }

            foreach (var name in _proposals.ConsumeUsedTools())
            {
                AddUsed(names, name);
            }

            foreach (var name in _roomPatterns.ConsumeUsedTools())
            {
                AddUsed(names, name);
            }

            foreach (var name in _skills.ConsumeUsedTools())
            {
                AddUsed(names, name);
            }

            return names;
        }
    }

    public async Task ResetConversationAsync(CancellationToken cancellationToken)
    {
        using var budget = Budget(AssistantProviderTimeouts.Default.Reset, cancellationToken);
        var acquired = false;
        try
        {
            await _gate.WaitAsync(budget.Token).ConfigureAwait(false);
            acquired = true;
            _proposalStore.Clear();
            _patternStore.Clear();
            await DisposeSessionAsync().ConfigureAwait(false);
            if (_client is null || Status.State == AssistantProviderState.Unavailable)
            {
                return;
            }

            _session = await CreateSessionAsync(budget.Token).ConfigureAwait(false);
            Status = ReadyStatus();
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException)
        {
            Status = Unavailable(AssistantProviderTimeouts.ResetTimedOut);
        }
        catch (Exception exception)
        {
            Status = Unavailable(AssistantSafeText.Clean(exception.Message, 400));
        }
        finally
        {
            if (acquired)
            {
                _gate.Release();
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _proposalStore.Clear();
        _patternStore.Clear();
        _stop.Cancel();
        if (!await _gate.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false))
        {
            CopilotRuntimeDirectory.TryDelete(_directory);
            return;
        }

        try
        {
            await StopQuietlyAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
            _stop.Dispose();
            CopilotRuntimeDirectory.TryDelete(_directory);
        }
    }

    private async Task StartSessionAsync(CancellationToken cancellationToken)
    {
        await StopQuietlyAsync().ConfigureAwait(false);
        _client = new CopilotClient(GitHubCopilotSessionBlueprint.CreateClientOptions(_directory));
        await _client.StartAsync(cancellationToken).ConfigureAwait(false);
        var auth = await _client.GetAuthStatusAsync(cancellationToken).ConfigureAwait(false);
        if (!auth.IsAuthenticated)
        {
            await StopQuietlyAsync().ConfigureAwait(false);
            Status = Unavailable(GitHubCopilotSessionBlueprint.SignInRequired);
            return;
        }

        try
        {
            _ = await _client.ListModelsAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Model discovery is diagnostic. Selection stays on auto.
        }

        _session = await CreateSessionAsync(cancellationToken).ConfigureAwait(false);
        Status = ReadyStatus();
    }

    private async Task<CopilotSession> CreateSessionAsync(CancellationToken cancellationToken)
    {
        var session = await _client!.CreateSessionAsync(
            GitHubCopilotSessionBlueprint.CreateSessionConfig(_directory, GitHubCopilotSessionBlueprint.CreateTools(_tools, _writes, _proposals, _roomPatterns, _skills, _interactions, _workingSets)),
            cancellationToken).ConfigureAwait(false);
        _modelEvents?.Dispose();
        _modelEvents = session.On<SessionModelChangeEvent>(change => RememberModel(change.Data.NewModel));
        return session;
    }

    private bool IsTurnTimeout(Exception exception)
    {
        return exception is TimeoutException || (exception is OperationCanceledException && !_stop.IsCancellationRequested);
    }

    private async Task RecreateSessionAfterTimeoutAsync()
    {
        await DisposeSessionAsync().ConfigureAwait(false);
        if (_client is null)
        {
            throw new InvalidOperationException("The AI provider client is gone.");
        }

        _session = await CreateSessionAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private void WriteTurnTrace()
    {
        try
        {
            var report = _calls.Finish();
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RevitMCP");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "generated-csharp-write-turn.log"),
                DateTimeOffset.Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture)
                + Environment.NewLine
                + AssistantTurnCallLog.Format(report)
                + Environment.NewLine
                + _budget.Format()
                + Environment.NewLine
                + Environment.NewLine);
        }
        catch (Exception)
        {
        }
    }

    private static bool IsVisionRejection(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        return message.Contains("vision", StringComparison.OrdinalIgnoreCase)
            || message.Contains("image input", StringComparison.OrdinalIgnoreCase)
            || message.Contains("does not support image", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddUsed(List<string> names, string name)
    {
        if (names.Count >= AssistantIpc.MaxUsedToolCount || !AssistantIpc.IsModelToolName(name))
        {
            return;
        }

        names.Add(name);
    }

    private void RememberModel(string? model)
    {
        if (!AssistantProviderStatus.IsConcreteModel(model) || Status.State != AssistantProviderState.Ready)
        {
            return;
        }

        Status = Status with { Model = model };
    }

    private CancellationTokenSource Budget(TimeSpan budget, CancellationToken cancellationToken)
    {
        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
        linked.CancelAfter(budget);
        return linked;
    }

    private AssistantProviderStatus ReadyStatus()
    {
        return new AssistantProviderStatus(GitHubCopilotSessionBlueprint.ProviderName, AssistantProviderState.Ready, GitHubCopilotSessionBlueprint.AutoModel, null);
    }

    private static AssistantProviderStatus Unavailable(string? error)
    {
        var safe = string.IsNullOrWhiteSpace(error) ? "The AI provider is unavailable." : error;
        return new AssistantProviderStatus(GitHubCopilotSessionBlueprint.ProviderName, AssistantProviderState.Unavailable, null, safe);
    }

    private async Task StopQuietlyAsync()
    {
        _modelEvents?.Dispose();
        _modelEvents = null;
        await DisposeSessionAsync().ConfigureAwait(false);
        if (_client is null)
        {
            return;
        }

        var client = _client;
        _client = null;
        try
        {
            await client.ForceStopAsync().WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }
        catch (Exception)
        {
        }

        try
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }

    private async Task DisposeSessionAsync()
    {
        if (_session is null)
        {
            return;
        }

        var session = _session;
        _session = null;
        _delivery.Reset();
        _binding.Reset();
        _sessionTurns = 0;
        _skillDelivery.Reset();
        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }
}
