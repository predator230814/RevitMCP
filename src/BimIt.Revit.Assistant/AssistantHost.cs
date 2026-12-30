using BimIt.Revit.Assistant.Ipc;
using BimIt.Revit.Assistant.Patterns;
using BimIt.Revit.Assistant.Providers.GitHubCopilot;

namespace BimIt.Revit.Assistant;

internal static class AssistantExecutableLocator
{
    public static string? ResolveServer(string? explicitPath, string startDirectory)
    {
        if (File.Exists(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var fromEnvironment = Environment.GetEnvironmentVariable("BIMIT_REVIT_SERVER");
        if (File.Exists(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        return FindWalkingUp(
            startDirectory,
            "BimIt.Revit.Server.exe",
            Path.Combine("src", "BimIt.Revit.Server", "bin", "Release", "net10.0", "BimIt.Revit.Server.exe"),
            Path.Combine("src", "BimIt.Revit.Server", "bin", "Debug", "net10.0", "BimIt.Revit.Server.exe"));
    }

    public static string? FindWalkingUp(string startDirectory, params string[] relativeTails)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            foreach (var tail in relativeTails)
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

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        ChildProcessLifetime.BindToThisProcess();
        var options = AssistantHostOptions.Parse(args);
        if (options is null)
        {
            Console.Error.WriteLine("Usage: BimIt.Revit.Assistant --pipe <name> --instance-id <id> --server <path>");
            return 2;
        }

        try
        {
            return await AssistantHost.RunAsync(options).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}

internal sealed record AssistantHostOptions(string PipeName, string InstanceId, string? ServerPath, string? RevitVersion, string? RevitBuild)
{
    public static AssistantHostOptions? Parse(string[] args)
    {
        string? pipe = null;
        string? instanceId = null;
        string? server = null;
        string? version = null;
        string? build = null;
        for (var index = 0; index < args.Length; index++)
        {
            var value = index + 1 < args.Length ? args[index + 1] : null;
            switch (args[index])
            {
                case "--pipe":
                    pipe = value;
                    index++;
                    break;
                case "--instance-id":
                    instanceId = value;
                    index++;
                    break;
                case "--server":
                    server = value;
                    index++;
                    break;
                case "--revit-version":
                    version = value;
                    index++;
                    break;
                case "--revit-build":
                    build = value;
                    index++;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(pipe) || string.IsNullOrWhiteSpace(instanceId))
        {
            return null;
        }

        return new AssistantHostOptions(pipe, instanceId, server, version, build);
    }
}

internal static class AssistantHost
{
    public static Task<int> RunAsync(AssistantHostOptions options, CancellationToken cancellationToken = default)
    {
        return RunAsync(options, session: null, runtime: null, cancellationToken);
    }

    internal static async Task<int> RunAsync(
        AssistantHostOptions options,
        IAssistantToolSession? session,
        IAssistantAgentRuntime? runtime,
        CancellationToken cancellationToken = default,
        AssistantProviderTimeouts? providerTimeouts = null,
        MepDevicePlacementProposalStore? proposals = null,
        IMepDevicePlacementPreviewClient? previewClient = null,
        IMepDevicePlacementReviewClient? reviewClient = null,
        IMepDevicePlacementApplyClient? applyClient = null,
        RoomPatternStore? roomPatterns = null,
        IRoomPatternPreviewClient? patternPreviewClient = null,
        AssistantSkills? skills = null)
    {
        McpAssistantToolSession? ownedSession = null;
        if (session is null)
        {
            var serverPath = AssistantExecutableLocator.ResolveServer(options.ServerPath, AppContext.BaseDirectory);
            if (serverPath is not null)
            {
                ownedSession = new McpAssistantToolSession(serverPath);
                session = ownedSession;
            }
        }

        await using var server = AssistantPipeStreams.CreateServer(options.PipeName);
        using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        connectTimeout.CancelAfter(TimeSpan.FromSeconds(30));
        await server.WaitForConnectionAsync(connectTimeout.Token).ConfigureAwait(false);

        var helloJson = await AssistantPipeFrames.ReadAsync(server, cancellationToken).ConfigureAwait(false);
        var hello = AssistantIpc.Parse(helloJson);
        if (!hello.Accepted || hello.Message?.Kind != AssistantIpcKind.Hello || !string.Equals(hello.Message.InstanceId, options.InstanceId, StringComparison.Ordinal))
        {
            if (ownedSession is not null)
            {
                await ownedSession.DisposeAsync().ConfigureAwait(false);
            }

            return 3;
        }

        var readiness = session is null
            ? new AssistantMcpReadiness(false, 0, [], "BimIt.Revit.Server executable was not found.")
            : await session.InitializeAsync(cancellationToken).ConfigureAwait(false);
        var timeouts = providerTimeouts ?? AssistantProviderTimeouts.Default;
        var documents = new AssistantDocumentStore();
        var proposalRegistry = new AssistantProposalRegistry();
        var sheet = new SheetLayoutStore(proposalRegistry);
        proposals ??= new MepDevicePlacementProposalStore(proposalRegistry);
        roomPatterns ??= new RoomPatternStore(proposalRegistry);
        previewClient ??= session as IMepDevicePlacementPreviewClient;
        reviewClient ??= session as IMepDevicePlacementReviewClient;
        applyClient ??= session as IMepDevicePlacementApplyClient;
        patternPreviewClient ??= session as IRoomPatternPreviewClient;
        skills ??= AssistantSkills.CreateDefault();
        var outcomes = new AssistantWriteOutcomeLedger(options.InstanceId);
        if (runtime is null)
        {
            runtime = readiness.Ready && session is not null
                ? new GitHubCopilotAgentRuntime(session, options.InstanceId, proposals, () => CurrentAttachmentId(documents), roomPatterns, () => documents.Current, skills: skills.Registry, mcpTools: readiness.Tools, outcomes: outcomes)
                : new UnavailableAssistantAgentRuntime(readiness.Error);
        }

        var providerStart = StartProviderAsync(runtime, timeouts, cancellationToken);
        var pipeWrite = new SemaphoreSlim(1, 1);
        try
        {
            await WriteAsync(server, Status(readiness, runtime.Status), cancellationToken).ConfigureAwait(false);

            while (!cancellationToken.IsCancellationRequested)
            {
                var json = await AssistantPipeFrames.ReadAsync(server, cancellationToken).ConfigureAwait(false);
                if (json is null)
                {
                    break;
                }

                var parsed = AssistantIpc.Parse(json);
                if (!parsed.Accepted || parsed.Message is null)
                {
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.WriteOutcome)
                {
                    if (!outcomes.Accept(parsed.Message.InstanceId, parsed.Message.Text))
                    {
                        continue;
                    }

                    await WriteAsync(server, new AssistantIpcMessage(
                        AssistantIpcKind.WriteOutcomeAck,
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
                        false), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.Shutdown)
                {
                    break;
                }

                if (parsed.Message.Kind == AssistantIpcKind.QueryStatus)
                {
                    await WriteAsync(server, Status(readiness, runtime.Status), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.Skills)
                {
                    // Skill management does not need MCP or the provider. Paths arrive only from the add-in's folder picker.
                    await WriteAsync(server, skills.Handle(parsed.Message.Text), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.AttachDocument)
                {
                    AssistantIpcMessage documentResult;
                    var previousArtifactId = CurrentAttachmentId(documents);
                    try
                    {
                        var read = documents.Attach(parsed.Message.DocumentPath);
                        if (read.Artifact is not null)
                        {
                            if (sheet.Current?.Batch is not null) sheet.Clear();
                            proposals.NoteAttachmentIdentityChanged(previousArtifactId, CurrentAttachmentId(documents));
                            roomPatterns.NoteAttachmentIdentityChanged(previousArtifactId, CurrentAttachmentId(documents));
                        }

                        documentResult = DocumentResult(read, proposals.PresentationState);
                    }
                    catch (Exception)
                    {
                        documentResult = DocumentFailure(AssistantDocumentErrors.ReadFailed, AssistantDocumentErrors.ReadFailedMessage, proposals.PresentationState);
                    }

                    await WriteAsync(server, documentResult, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.ConfirmProjectAxesPreview)
                {
                    var outcome = await ConfirmProjectAxesAsync(
                        session,
                        previewClient,
                        proposals,
                        options.InstanceId,
                        readiness.Ready,
                        cancellationToken).ConfigureAwait(false);
                    await WriteAsync(server, PreviewResult(outcome), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.ReviewInRevit)
                {
                    var outcome = await ReviewInRevitAsync(reviewClient, applyClient, proposals, options.InstanceId, readiness.Ready, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(server, PreviewResult(outcome), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.ApplyApprovedPlacements)
                {
                    var outcome = await ApplyApprovedPlacementsAsync(reviewClient, applyClient, proposals, options.InstanceId, readiness.Ready, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(server, PreviewResult(outcome), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.PreparePatternPreview)
                {
                    var outcome = await PreparePatternAsync(patternPreviewClient, reviewClient, applyClient, roomPatterns, parsed.Message.Text, options.InstanceId, readiness.Ready, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(server, PreviewResult(outcome), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.SearchPatternTypes)
                {
                    var outcome = await SearchPatternTypesAsync(session, roomPatterns, parsed.Message.Text, options.InstanceId, readiness.Ready, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(server, PatternTypesResult(outcome), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.ReviewPatternInRevit)
                {
                    var outcome = await ReviewPatternAsync(patternPreviewClient, reviewClient, applyClient, roomPatterns, options.InstanceId, readiness.Ready, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(server, PreviewResult(outcome), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.ApplyApprovedPattern)
                {
                    var outcome = await ApplyPatternAsync(patternPreviewClient, reviewClient, applyClient, roomPatterns, options.InstanceId, readiness.Ready, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(server, PreviewResult(outcome), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.RemoveDocument)
                {
                    if (sheet.Current?.Batch is not null) sheet.Clear();
                    var previousArtifactId = CurrentAttachmentId(documents);
                    documents.Clear();
                    proposals.NoteAttachmentIdentityChanged(previousArtifactId, null);
                    roomPatterns.NoteAttachmentIdentityChanged(previousArtifactId, null);
                    await WriteAsync(server, DocumentCleared(proposals.PresentationState), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.ResetConversation)
                {
                    outcomes.OnNewChat();
                    documents.Clear();
                    proposals.Clear();
                    roomPatterns.Clear();
                    sheet.Clear();
                    var resetFinished = false;
                    try
                    {
                        resetFinished = await RunBudgetAsync(
                            async token =>
                            {
                                if (ownedSession is not null)
                                {
                                    readiness = await ownedSession.RotateForNewChatAsync(token).ConfigureAwait(false);
                                    if (runtime is GitHubCopilotAgentRuntime copilot)
                                    {
                                        copilot.ReplaceMcpTools(readiness.Tools);
                                    }
                                }

                                await runtime.ResetConversationAsync(token).ConfigureAwait(false);
                            },
                            timeouts.Reset,
                            cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                        // The runtime records provider failure. MCP readiness stays as it was.
                    }

                    var provider = ProviderForReport(runtime.Status, resetFinished, AssistantProviderTimeouts.ResetTimedOut);
                    await WriteAsync(server, Status(readiness, provider), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.MoveViewport)
                {
                    var accepted = sheet.Move(parsed.Message.Move!);
                    var result = parsed.Message with
                    {
                        Kind = AssistantIpcKind.SheetResult,
                        Move = null,
                        Sheet = sheet.Current,
                        IsError = !accepted,
                    };
                    await WriteLockedAsync(pipeWrite, server, result, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind == AssistantIpcKind.Chat)
                {
                    var request = parsed.Message;
                    var local = request.Text!.Trim() == "/plan"
                        ? await sheet.PlanAsync(documents.Current, session, options.InstanceId, cancellationToken).ConfigureAwait(false)
                        : sheet.LocalTurn(request.Text);
                    var chat = local is not null
                        ? ChatResult(request.RequestId, runtime.Status, local)
                        : await ChatAsync(server, pipeWrite, runtime, request with { Text = sheet.WithContext(request.Text!) },
                            documents.Current, skills.RefreshSummaries(), timeouts, cancellationToken).ConfigureAwait(false);
                    await WriteLockedAsync(pipeWrite, server, chat with { Sheet = sheet.Current }, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (parsed.Message.Kind != AssistantIpcKind.RunWorkflow || session is null || !readiness.Ready)
                {
                    if (parsed.Message.RequestId is not null)
                    {
                        await WriteAsync(
                            server,
                            Result(parsed.Message.RequestId, new AssistantWorkflowResult(
                                "Assistant",
                                readiness.Error ?? "The Assistant MCP client is not ready.",
                                true,
                                "mcp_unavailable")),
                            cancellationToken).ConfigureAwait(false);
                    }

                    continue;
                }

                var workflow = await AssistantWorkflows.RunAsync(
                    session,
                    options.InstanceId,
                    parsed.Message.Workflow!.Value,
                    cancellationToken).ConfigureAwait(false);
                await WriteAsync(server, Result(parsed.Message.RequestId!, workflow), cancellationToken).ConfigureAwait(false);
            }

            return 0;
        }
        finally
        {
            documents.Clear();
            proposals.Clear();
            roomPatterns.Clear();
            sheet.Clear();
            try
            {
                await runtime.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(4)).ConfigureAwait(false);
            }
            catch (Exception)
            {
            }

            try
            {
                await providerStart.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
            catch (Exception)
            {
            }

            if (ownedSession is not null)
            {
                try
                {
                    await ownedSession.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
                }
                catch (Exception)
                {
                }
            }
        }
    }

    private static string? CurrentAttachmentId(AssistantDocumentStore documents)
    {
        return documents.Current is { IsDisposed: false } artifact ? artifact.ArtifactId : null;
    }

    private static async Task StartProviderAsync(
        IAssistantAgentRuntime runtime,
        AssistantProviderTimeouts timeouts,
        CancellationToken cancellationToken)
    {
        try
        {
            await RunBudgetAsync(runtime.InitializeAsync, timeouts.Initialization, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Provider startup must not end the Assistant process.
        }
    }

    private static async Task<AssistantIpcMessage> ChatAsync(
        Stream server,
        SemaphoreSlim pipeWrite,
        IAssistantAgentRuntime runtime,
        AssistantIpcMessage message,
        AssistantDocumentArtifact? attachment,
        IReadOnlyList<BimIt.Revit.Skills.SkillSummary> skills,
        AssistantProviderTimeouts timeouts,
        CancellationToken cancellationToken)
    {
        if (runtime.Status.State != AssistantProviderState.Ready)
        {
            var ready = false;
            try
            {
                ready = await RunBudgetAsync(runtime.InitializeAsync, timeouts.Initialization, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                return ChatResult(message.RequestId, ProviderForReport(runtime.Status, false, AssistantSafeText.Clean(exception.Message, 500)), null);
            }

            if (!ready || runtime.Status.State != AssistantProviderState.Ready)
            {
                return ChatResult(
                    message.RequestId,
                    ProviderForReport(runtime.Status, ready, AssistantProviderTimeouts.InitializationTimedOut),
                    null);
            }
        }

        AssistantAgentTurn turn;
        var turnFinished = true;
        var activity = new PipeActivitySink(server, message.RequestId ?? "", pipeWrite, cancellationToken);
        try
        {
            var pending = RunBudgetAsync(
                token => runtime.SendAsync(new AssistantAgentRequest(message.Text ?? "", attachment, skills, activity), token),
                timeouts.Turn,
                cancellationToken);
            var (finished, value) = await pending.ConfigureAwait(false);
            turnFinished = finished;
            turn = finished && value is not null
                ? value
                : new AssistantAgentTurn("BIM-IT Assistant", AssistantProviderTimeouts.TurnTimedOut, true, []);
        }
        catch (Exception exception)
        {
            turn = new AssistantAgentTurn("BIM-IT Assistant", AssistantSafeText.Clean(exception.Message, 500), true, []);
        }

        return ChatResult(message.RequestId, ProviderForReport(runtime.Status, turnFinished, AssistantProviderTimeouts.TurnTimedOut), turn);
    }

    private static async Task<bool> RunBudgetAsync(Func<CancellationToken, Task> action, TimeSpan budget, CancellationToken cancellationToken)
    {
        var (finished, _) = await RunBudgetAsync(
            async token =>
            {
                await action(token).ConfigureAwait(false);
                return true;
            },
            budget,
            cancellationToken).ConfigureAwait(false);
        return finished;
    }

    private static async Task<(bool Finished, T? Value)> RunBudgetAsync<T>(
        Func<CancellationToken, Task<T>> action,
        TimeSpan budget,
        CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(budget);
        using var grace = new CancellationTokenSource();
        var pending = action(linked.Token);
        var delay = DelayQuiet(budget + AssistantProviderTimeouts.Default.CompletionGrace, grace.Token);
        var winner = await Task.WhenAny(pending, delay).ConfigureAwait(false);
        if (winner == pending)
        {
            grace.Cancel();
            return (true, await pending.ConfigureAwait(false));
        }

        _ = pending.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
        return (false, default);
    }

    private static async Task DelayQuiet(TimeSpan time, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(time, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static AssistantProviderStatus ProviderForReport(AssistantProviderStatus status, bool finished, string timeoutMessage)
    {
        if (finished && status.State != AssistantProviderState.Starting)
        {
            return status;
        }

        var name = string.IsNullOrWhiteSpace(status.Name) ? GitHubCopilotSessionBlueprint.ProviderName : status.Name;
        var error = finished && !string.IsNullOrWhiteSpace(status.SafeError) ? status.SafeError : timeoutMessage;
        if (string.IsNullOrWhiteSpace(error))
        {
            error = timeoutMessage;
        }

        return new AssistantProviderStatus(name, AssistantProviderState.Unavailable, null, AssistantSafeText.Clean(error, 500));
    }

    private static AssistantIpcMessage ChatResult(string? requestId, AssistantProviderStatus status, AssistantAgentTurn? turn)
    {
        var signIn = string.Equals(status.SafeError, GitHubCopilotSessionBlueprint.SignInRequired, StringComparison.Ordinal);
        var body = AssistantSafeText.Clean(turn?.Body ?? status.SafeError, AssistantIpc.MaxTextLength);
        if (string.IsNullOrWhiteSpace(body))
        {
            body = signIn ? GitHubCopilotSessionBlueprint.SignInRequired : "The AI provider is unavailable.";
        }

        var isError = turn is null ? !signIn : turn.IsError && !signIn;
        return new AssistantIpcMessage(
            AssistantIpcKind.ChatResult,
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
            string.IsNullOrWhiteSpace(turn?.Title) ? "BIM-IT Assistant" : turn.Title,
            body,
            isError,
            string.IsNullOrWhiteSpace(status.Name) ? null : status.Name,
            status.StateToken,
            AssistantProviderStatus.IsModelToken(status.Model) ? status.Model : null,
            string.IsNullOrWhiteSpace(status.SafeError) ? null : AssistantSafeText.Clean(status.SafeError, 500),
            status.Label,
            null,
            UsedToolNames(turn?.UsedTools),
            PatternReview: turn?.PatternReview,
            PlacementProposal: PlacementPresentation(turn?.PlacementProposal));
    }

    private static IReadOnlyList<string> UsedToolNames(IReadOnlyList<string>? names)
    {
        if (names is null || names.Count == 0)
        {
            return [];
        }

        var accepted = new List<string>(Math.Min(names.Count, AssistantIpc.MaxUsedToolCount));
        foreach (var name in names)
        {
            if (accepted.Count == AssistantIpc.MaxUsedToolCount)
            {
                break;
            }

            if (AssistantIpc.IsModelToolName(name))
            {
                accepted.Add(name);
            }
        }

        return accepted;
    }

    private static string? PlacementPresentation(string? state)
        => state is "ready" or "needs_calibration" ? state : null;

    private static AssistantIpcMessage DocumentResult(AssistantDocumentReadResult result, string? placement)
    {
        var artifact = result.Artifact;
        if (artifact is { IsDisposed: false })
        {
            return new AssistantIpcMessage(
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
                DisplayName: artifact.DisplayName,
                DocumentKind: AssistantDocumentKinds.Wire(artifact.Kind),
                SourceSizeBytes: artifact.SourceSizeBytes,
                PageCount: artifact.PageCount,
                VisualCount: artifact.VisualPages.Count > 0 ? artifact.VisualPages.Count : null,
                Truncated: artifact.TextTruncated || artifact.VisualTruncated,
                PlacementProposal: placement);
        }

        return DocumentFailure(
            result.Code ?? AssistantDocumentErrors.ReadFailed,
            result.Message ?? AssistantDocumentErrors.ReadFailedMessage,
            placement);
    }

    private static AssistantIpcMessage DocumentFailure(string code, string message, string? placement = null)
    {
        return new AssistantIpcMessage(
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
            Attached: false,
            DocumentCode: code,
            DocumentMessage: message,
            PlacementProposal: placement);
    }

    private static AssistantIpcMessage DocumentCleared(string? placement)
    {
        return new AssistantIpcMessage(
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
            Attached: false,
            PlacementProposal: placement);
    }

    private static AssistantIpcMessage Status(AssistantMcpReadiness readiness, AssistantProviderStatus provider)
    {
        return new AssistantIpcMessage(
            AssistantIpcKind.Status,
            null,
            null,
            null,
            false,
            null,
            null,
            "ready",
            readiness.Ready ? "ready" : "unavailable",
            readiness.ToolCount,
            readiness.ToolNames,
            readiness.Error,
            null,
            null,
            false,
            string.IsNullOrWhiteSpace(provider.Name) ? null : provider.Name,
            provider.StateToken,
            AssistantProviderStatus.IsModelToken(provider.Model) ? provider.Model : null,
            string.IsNullOrWhiteSpace(provider.SafeError) ? null : AssistantSafeText.Clean(provider.SafeError, 500),
            provider.Label);
    }

    private static async Task<MepDevicePlacementPreviewOutcome> ConfirmProjectAxesAsync(
        IAssistantToolSession? session,
        IMepDevicePlacementPreviewClient? previewClient,
        MepDevicePlacementProposalStore proposals,
        string instanceId,
        bool mcpReady,
        CancellationToken cancellationToken)
    {
        if (session is null || previewClient is null || !mcpReady)
        {
            return new MepDevicePlacementPreviewOutcome(true, MepDevicePlacementPreviewOrchestrator.Title, "The Assistant MCP client is not ready.");
        }

        try
        {
            var orchestrator = new MepDevicePlacementPreviewOrchestrator(session, previewClient, proposals, instanceId);
            return await orchestrator.ConfirmAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new MepDevicePlacementPreviewOutcome(true, MepDevicePlacementPreviewOrchestrator.Title, "The placement preview could not be created.");
        }
    }

    private static async Task<MepDevicePlacementPreviewOutcome> ReviewInRevitAsync(
        IMepDevicePlacementReviewClient? reviewClient,
        IMepDevicePlacementApplyClient? applyClient,
        MepDevicePlacementProposalStore proposals,
        string instanceId,
        bool mcpReady,
        CancellationToken cancellationToken)
    {
        if (reviewClient is null || applyClient is null || !mcpReady)
        {
            return new MepDevicePlacementPreviewOutcome(true, MepDevicePlacementReviewApplyOrchestrator.ReviewTitle, "The Assistant MCP client is not ready.");
        }

        try
        {
            var orchestrator = new MepDevicePlacementReviewApplyOrchestrator(reviewClient, applyClient, proposals, instanceId);
            return await orchestrator.ReviewAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new MepDevicePlacementPreviewOutcome(true, MepDevicePlacementReviewApplyOrchestrator.ReviewTitle, "The Revit review could not be opened.");
        }
    }

    private static async Task<MepDevicePlacementPreviewOutcome> ApplyApprovedPlacementsAsync(
        IMepDevicePlacementReviewClient? reviewClient,
        IMepDevicePlacementApplyClient? applyClient,
        MepDevicePlacementProposalStore proposals,
        string instanceId,
        bool mcpReady,
        CancellationToken cancellationToken)
    {
        if (reviewClient is null || applyClient is null || !mcpReady)
        {
            return new MepDevicePlacementPreviewOutcome(true, MepDevicePlacementReviewApplyOrchestrator.ApplyTitle, "The Assistant MCP client is not ready.");
        }

        try
        {
            var orchestrator = new MepDevicePlacementReviewApplyOrchestrator(reviewClient, applyClient, proposals, instanceId);
            return await orchestrator.ApplyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new MepDevicePlacementPreviewOutcome(true, MepDevicePlacementReviewApplyOrchestrator.ApplyTitle, "The placement apply could not be completed.");
        }
    }

    private static async Task<MepDevicePlacementPreviewOutcome> PreparePatternAsync(
        IRoomPatternPreviewClient? previewClient,
        IMepDevicePlacementReviewClient? reviewClient,
        IMepDevicePlacementApplyClient? applyClient,
        RoomPatternStore patterns,
        string? configuration,
        string instanceId,
        bool ready,
        CancellationToken cancellationToken)
    {
        if (!ready || previewClient is null || reviewClient is null || applyClient is null)
        {
            return new MepDevicePlacementPreviewOutcome(true, RoomPatternPlacementOrchestrator.PreviewTitle, "The Assistant MCP client is not ready.");
        }

        try
        {
            var orchestrator = new RoomPatternPlacementOrchestrator(previewClient, reviewClient, applyClient, patterns, instanceId);
            return await orchestrator.PrepareAsync(configuration, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new MepDevicePlacementPreviewOutcome(true, RoomPatternPlacementOrchestrator.PreviewTitle, "The pattern preview could not be created.");
        }
    }

    private static async Task<MepDevicePlacementPreviewOutcome> ReviewPatternAsync(
        IRoomPatternPreviewClient? previewClient,
        IMepDevicePlacementReviewClient? reviewClient,
        IMepDevicePlacementApplyClient? applyClient,
        RoomPatternStore patterns,
        string instanceId,
        bool ready,
        CancellationToken cancellationToken)
    {
        if (!ready || previewClient is null || reviewClient is null || applyClient is null)
        {
            return new MepDevicePlacementPreviewOutcome(true, RoomPatternPlacementOrchestrator.ReviewTitle, "The Assistant MCP client is not ready.");
        }

        try
        {
            var orchestrator = new RoomPatternPlacementOrchestrator(previewClient, reviewClient, applyClient, patterns, instanceId);
            return await orchestrator.ReviewAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new MepDevicePlacementPreviewOutcome(true, RoomPatternPlacementOrchestrator.ReviewTitle, "The Revit review could not be opened.");
        }
    }

    private static async Task<MepDevicePlacementPreviewOutcome> ApplyPatternAsync(
        IRoomPatternPreviewClient? previewClient,
        IMepDevicePlacementReviewClient? reviewClient,
        IMepDevicePlacementApplyClient? applyClient,
        RoomPatternStore patterns,
        string instanceId,
        bool ready,
        CancellationToken cancellationToken)
    {
        if (!ready || previewClient is null || reviewClient is null || applyClient is null)
        {
            return new MepDevicePlacementPreviewOutcome(true, RoomPatternPlacementOrchestrator.ApplyTitle, "The Assistant MCP client is not ready.");
        }

        try
        {
            var orchestrator = new RoomPatternPlacementOrchestrator(previewClient, reviewClient, applyClient, patterns, instanceId);
            return await orchestrator.ApplyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new MepDevicePlacementPreviewOutcome(true, RoomPatternPlacementOrchestrator.ApplyTitle, "The pattern apply could not be completed.");
        }
    }

    private static async Task<RoomPatternTypeSearchOutcome> SearchPatternTypesAsync(
        IAssistantToolSession? session,
        RoomPatternStore patterns,
        string? request,
        string instanceId,
        bool ready,
        CancellationToken cancellationToken)
    {
        if (!ready || session is null)
        {
            return new RoomPatternTypeSearchOutcome(RoomPatternTypeSearchService.Title, "The Assistant MCP client is not ready.", true, null);
        }

        try
        {
            return await new RoomPatternTypeSearchService(session, patterns, instanceId).SearchAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return new RoomPatternTypeSearchOutcome(RoomPatternTypeSearchService.Title, "The loaded types could not be read from Revit.", true, null);
        }
    }

    private static AssistantIpcMessage PatternTypesResult(RoomPatternTypeSearchOutcome outcome)
    {
        return new AssistantIpcMessage(
            AssistantIpcKind.PatternTypesResult,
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
            outcome.Title,
            outcome.Body,
            outcome.IsError,
            Text: outcome.IsError ? null : outcome.ResultJson);
    }

    private static AssistantIpcMessage PreviewResult(MepDevicePlacementPreviewOutcome outcome)
    {
        return new AssistantIpcMessage(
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
            outcome.Title,
            outcome.Body,
            outcome.IsError);
    }

    private static AssistantIpcMessage Result(string requestId, AssistantWorkflowResult workflow)
    {
        return new AssistantIpcMessage(
            AssistantIpcKind.WorkflowResult,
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
            workflow.Title,
            workflow.Body,
            workflow.IsError);
    }

    private static Task WriteAsync(Stream stream, AssistantIpcMessage message, CancellationToken cancellationToken)
    {
        return AssistantPipeFrames.WriteAsync(stream, AssistantIpc.Serialize(message), cancellationToken);
    }

    private static async Task WriteLockedAsync(SemaphoreSlim gate, Stream stream, AssistantIpcMessage message, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await WriteAsync(stream, message, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Writes one activity frame for the chat request in progress. Unsafe labels are dropped. The frame is not a chat result.
    /// </summary>
    private sealed class PipeActivitySink(Stream stream, string requestId, SemaphoreSlim gate, CancellationToken cancellationToken) : IAssistantActivitySink
    {
        public void Report(AssistantActivity activity)
        {
            if (activity is null
                || string.IsNullOrWhiteSpace(requestId)
                || !AssistantIpc.IsSafeActivity(activity.Kind, activity.State, activity.Label, activity.Tool, activity.SkillRead))
            {
                return;
            }

            var message = new AssistantIpcMessage(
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
                ActivityKind: activity.Kind,
                ActivityState: activity.State,
                ActivityLabel: activity.Label,
                ActivityTool: activity.Tool,
                SkillRead: activity.SkillRead);
            gate.Wait(cancellationToken);
            try
            {
                AssistantPipeFrames.WriteAsync(stream, AssistantIpc.Serialize(message), cancellationToken).GetAwaiter().GetResult();
            }
            finally
            {
                gate.Release();
            }
        }
    }
}
