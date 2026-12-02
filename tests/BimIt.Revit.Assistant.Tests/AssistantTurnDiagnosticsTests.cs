using System.Text.Json;
using BimIt.Revit.Assistant.Providers.GitHubCopilot;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantTurnDiagnosticsTests
{
    [Fact]
    public async Task Turn_timeout_keeps_ready_and_accepts_another_message_when_abort_succeeds()
    {
        var session = new SessionDouble();
        var status = AssistantProviderState.Ready;
        var recovery = await AssistantTurnTimeoutRecovery.ApplyAsync(session.AbortAsync, session.RecreateAsync);

        Assert.Equal(AssistantTurnTimeoutRecoveryKind.SessionKept, recovery);
        Assert.Equal(1, session.Aborts);
        Assert.Equal(0, session.Recreates);
        Assert.Equal(AssistantProviderState.Ready, status);

        await session.SendAsync();
        Assert.Equal(1, session.Sends);
        Assert.Equal(AssistantProviderState.Ready, status);
    }

    [Fact]
    public async Task Turn_timeout_recreates_only_the_provider_session_when_abort_fails()
    {
        var session = new SessionDouble { AbortFails = true };
        var clearedConversation = false;
        var recovery = await AssistantTurnTimeoutRecovery.ApplyAsync(session.AbortAsync, session.RecreateAsync);

        Assert.Equal(AssistantTurnTimeoutRecoveryKind.SessionRecreated, recovery);
        Assert.Equal(1, session.Aborts);
        Assert.Equal(1, session.Recreates);
        Assert.False(clearedConversation);
    }

    [Fact]
    public async Task Turn_timeout_is_unavailable_only_when_abort_and_recreate_both_fail()
    {
        var session = new SessionDouble { AbortFails = true, RecreateFails = true };
        var recovery = await AssistantTurnTimeoutRecovery.ApplyAsync(session.AbortAsync, session.RecreateAsync);

        Assert.Equal(AssistantTurnTimeoutRecoveryKind.ProviderUnavailable, recovery);
    }

    [Fact]
    public void Runtime_leaves_ready_after_a_successful_turn_abort()
    {
        var runtime = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Assistant", "Providers", "GitHubCopilot", "GitHubCopilotAgentRuntime.cs"));
        var recovery = runtime.IndexOf("AssistantTurnTimeoutRecovery.ApplyAsync", StringComparison.Ordinal);
        var unavailable = runtime.IndexOf("Status = Unavailable(AssistantProviderTimeouts.TurnTimedOut)", recovery, StringComparison.Ordinal);
        Assert.True(recovery > 0);
        Assert.True(unavailable > recovery);
        Assert.Contains("AssistantTurnTimeoutRecoveryKind.ProviderUnavailable", runtime, StringComparison.Ordinal);
        Assert.Contains("AssistantTurnTimeoutRecoveryKind.SessionRecreated", runtime, StringComparison.Ordinal);
        Assert.Contains("RecreateSessionAfterTimeoutAsync", runtime, StringComparison.Ordinal);
        Assert.DoesNotContain("ClearConversation", runtime, StringComparison.Ordinal);
    }

    [Fact]
    public void Repeated_identical_calls_are_reported_and_not_collapsed()
    {
        var log = new AssistantTurnCallLog();
        log.BeginTurn();
        var query = new Dictionary<string, object?> { ["source"] = "return 1;", ["instance_id"] = "one" };
        var sameQuery = new Dictionary<string, object?> { ["document_id"] = "doc", ["source"] = "return 1;" };
        log.Record(AssistantTurnCallLog.CSharpQueryTool, query, TimeSpan.FromMilliseconds(20));
        log.Record(AssistantTurnCallLog.CSharpQueryTool, sameQuery, TimeSpan.FromMilliseconds(20));
        log.Record("revit_lookup", new Dictionary<string, object?> { ["operation"] = "revit_api.symbols", ["query"] = "Wall" }, TimeSpan.FromMilliseconds(5));
        log.Record("revit_read", new Dictionary<string, object?> { ["operation"] = "other" }, TimeSpan.FromMilliseconds(5));
        log.Record(AssistantTurnCallLog.PreviewTool, new Dictionary<string, object?> { ["source"] = "return 1;" }, TimeSpan.FromMilliseconds(30));

        var report = log.Finish();

        Assert.Equal(5, report.TotalCalls);
        Assert.Equal(2, report.CSharpQueryCalls);
        Assert.Equal(0, report.ParameterBindingCalls);
        Assert.Equal(1, report.ApiSymbolCalls);
        Assert.Single(report.RepeatedFingerprints);
        Assert.False(report.Calls[0].Repeated);
        Assert.True(report.Calls[1].Repeated);
        Assert.NotNull(report.TimeToFirstPreview);
        Assert.Contains("csharp=2", AssistantTurnCallLog.Format(report), StringComparison.Ordinal);
        Assert.Contains("bindings=0", AssistantTurnCallLog.Format(report), StringComparison.Ordinal);
        Assert.Contains("symbols=1", AssistantTurnCallLog.Format(report), StringComparison.Ordinal);
        Assert.Contains(AssistantTurnCallLog.PreviewTool, AssistantTurnCallLog.Format(report), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Facade_records_a_repeated_lookup_without_skipping_it()
    {
        var log = new AssistantTurnCallLog();
        log.BeginTurn();
        var session = new CountingSession();
        var facade = new AssistantMcpReadFacade(session, "revit-instance-trusted", ServerToolMetadata.Descriptors, calls: log);
        var arguments = new Dictionary<string, object?>
        {
            ["operation"] = "revit_api.symbols",
            ["query"] = "Wall",
        };

        await facade.InvokeAsync("revit_lookup", arguments, CancellationToken.None);
        await facade.InvokeAsync("revit_lookup", arguments, CancellationToken.None);

        Assert.Equal(2, session.Calls);
        var report = log.Finish();
        Assert.Equal(2, report.TotalCalls);
        Assert.Equal(2, report.ApiSymbolCalls);
        Assert.Single(report.RepeatedFingerprints);
        Assert.True(report.Calls[1].Repeated);
    }

    [Fact]
    public void Fast_path_prompt_and_skill_name_the_authoritative_preview()
    {
        const string sentence = "The authoritative generated-write preview measures the actual Revit impact. Do not duplicate that verification with extra reads before preview.";
        Assert.Contains(sentence, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("instance_id", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("before guessing", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        var skill = File.ReadAllText(Path.Combine(RepoRoot(), "skills", "built-in", "revit-model-query", "SKILL.md"));
        Assert.Contains(sentence, skill, StringComparison.Ordinal);
        Assert.Contains("prefer one self-contained generated C# program", skill, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Do not look up `revit_api.symbols` before the first generated-write preview.", skill, StringComparison.Ordinal);
        Assert.Contains("For a requested generated write, prefer one self-contained generated C# program", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("fire", skill, StringComparison.OrdinalIgnoreCase);
        const string binding = "do not use absence from host parameter bindings as proof that the parameter is unusable.";
        const string builtin = "A built-in parameter has a stable Revit BuiltInParameter identity. Absence from host project parameter bindings is irrelevant,";
        const string inspect = "Inspect the current link display";
        const string previewGate = "Do not refuse a requested generated write merely because a host binding lookup did not contain a linked parameter.";
        Assert.Contains(binding, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(builtin, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(inspect, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(previewGate, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(binding, skill, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Absence from host project parameter bindings is irrelevant.", skill, StringComparison.Ordinal);
        Assert.Contains("By Host View is a positive case.", skill, StringComparison.Ordinal);
        const string nullOverride = "A null is not a mode.";
        const string defaultByHost = "With no explicit override, the effective mode is By Host View.";
        const string graphicsGate = "AreGraphicsOverridesAllowed returns true";
        Assert.Contains(nullOverride, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains("Then read View.GetLinkOverrides with the link type id", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(defaultByHost, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(graphicsGate, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains("Do not hardcode a ViewType deny list", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(nullOverride, skill, StringComparison.Ordinal);
        Assert.Contains("Then read `View.GetLinkOverrides` with the link type id", skill, StringComparison.Ordinal);
        Assert.Contains(defaultByHost, skill, StringComparison.Ordinal);
        Assert.Contains("`AreGraphicsOverridesAllowed` returns true", skill, StringComparison.Ordinal);
        Assert.Contains("Do not hardcode a `ViewType` deny list", skill, StringComparison.Ordinal);
        const string solidFill = "default to solid fill in plan and cut";
        Assert.Contains(solidFill, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(solidFill, skill, StringComparison.Ordinal);
        Assert.Contains("IsSolidFill", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains("IsSolidFill", skill, StringComparison.Ordinal);
        Assert.Contains(previewGate, skill, StringComparison.Ordinal);
        Assert.Contains("A missing binding is evidence only about bindings.", skill, StringComparison.Ordinal);
        const string compileSafe = "A compile failure during generated-write preview is a safe discovery outcome because no Revit transaction is entered when compilation fails.";
        const string earlyPreview = "Prefer one early preview attempt over many speculative symbol lookups.";
        Assert.Contains(compileSafe, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(earlyPreview, GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains(compileSafe, skill, StringComparison.Ordinal);
        Assert.Contains(earlyPreview, skill, StringComparison.Ordinal);
        Assert.Contains("When preview returns compile_failed", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains("When the preview returns compile_failed", skill, StringComparison.Ordinal);
        Assert.Contains("policy_rejected", skill, StringComparison.Ordinal);
        Assert.Contains("A policy rejection means change the implementation", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Contains("A policy rejection means change the implementation", skill, StringComparison.Ordinal);
        Assert.Contains("at most five repair previews", skill, StringComparison.Ordinal);
        var tools = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Server", "GeneratedCSharpWriteMcp.cs"));
        Assert.Contains("Pass only intent_ref", tools, StringComparison.Ordinal);
        Assert.Contains("The Revit model is unchanged until the person approves.", tools, StringComparison.Ordinal);
        Assert.DoesNotContain("Nothing is persisted", tools, StringComparison.Ordinal);
        Assert.DoesNotContain("rolls every preview", tools, StringComparison.Ordinal);
        Assert.Contains("measures the actual Revit impact", tools, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }

    private sealed class SessionDouble
    {
        public bool AbortFails { get; init; }

        public bool RecreateFails { get; init; }

        public int Aborts { get; private set; }

        public int Recreates { get; private set; }

        public int Sends { get; private set; }

        public Task AbortAsync()
        {
            Aborts++;
            if (AbortFails)
            {
                throw new InvalidOperationException("disposed");
            }

            return Task.CompletedTask;
        }

        public Task RecreateAsync()
        {
            Recreates++;
            if (RecreateFails)
            {
                throw new InvalidOperationException("client gone");
            }

            return Task.CompletedTask;
        }

        public Task SendAsync()
        {
            Sends++;
            return Task.CompletedTask;
        }
    }

    private sealed class CountingSession : IAssistantToolSession
    {
        public int Calls { get; private set; }

        public Task<AssistantMcpReadiness> InitializeAsync(CancellationToken cancellationToken)
            => Task.FromResult(new AssistantMcpReadiness(true, 0, [], null));

        public Task<AssistantToolCall> CallAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new AssistantToolCall(false, null, null, JsonDocument.Parse("{\"items\":[]}").RootElement));
        }
    }
}
