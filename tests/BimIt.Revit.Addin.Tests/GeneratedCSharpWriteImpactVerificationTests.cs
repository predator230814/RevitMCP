using BimIt.Revit.Addin.Apply;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Addin.Intents;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class GeneratedCSharpWriteImpactVerificationTests
{
    [Theory]
    [InlineData(1, 0, 1, 0, 0, true)]
    [InlineData(0, 2, 0, 2, 0, true)]
    [InlineData(1, 0, 0, 0, 0, false)]
    [InlineData(1, 0, 1, 0, 1, false)]
    [InlineData(0, 0, 0, 1, 0, false)]
    public void Host_document_changed_counts_must_match_preview_intent(
        int expectedAdded,
        int expectedDeleted,
        int observedAdded,
        int observedDeleted,
        int otherDocumentEvents,
        bool ok)
    {
        Assert.Equal(
            ok,
            GeneratedCSharpWriteImpactVerification.Matches(
                expectedAdded,
                expectedDeleted,
                observedAdded,
                observedDeleted,
                otherDocumentEvents));
    }

    [Fact]
    public void Terminal_replay_maps_uncertain_outcomes_without_a_new_mutation()
    {
        Assert.Equal("CSHARP_WRITE_ALREADY_APPLIED", GeneratedCSharpWriteApplyGuard.FromTerminal(ApplyTerminalStatus.Applied).Code);
        Assert.Equal("CSHARP_WRITE_UNVERIFIED", GeneratedCSharpWriteApplyGuard.FromTerminal(ApplyTerminalStatus.CommittedUnverified).Code);
        Assert.Equal("CSHARP_WRITE_INDETERMINATE", GeneratedCSharpWriteApplyGuard.FromTerminal(ApplyTerminalStatus.Indeterminate).Code);
        Assert.Equal("CSHARP_WRITE_AUDIT_FAILED", GeneratedCSharpWriteApplyGuard.FromTerminal(ApplyTerminalStatus.AuditFailed).Code);
    }

    [Fact]
    public void Apply_attempt_store_replays_terminal_generated_write()
    {
        var store = new ControlledApplyAttemptStore();
        var binding = new ApplyBinding("fp", "instance", "doc", ControlledWriteIntentKind.GeneratedCSharpWrite);
        Assert.Equal(ApplyEstablishStatus.Owner, store.TryEstablishExclusive("intent-a", binding, out var lease));
        store.MarkIrrevocable(lease);
        store.Complete(lease, ApplyTerminalStatus.CommittedUnverified);

        var replay = GeneratedCSharpWriteApplyGuard.TryReplay(store, "intent-a", binding);
        Assert.NotNull(replay);
        Assert.False(replay!.Applied);
        Assert.Equal("CSHARP_WRITE_UNVERIFIED", replay.Code);
        Assert.Equal(ApplyEstablishStatus.InProgress, store.TryEstablishExclusive("intent-a", binding, out _));
    }

    [Fact]
    public void Service_wires_apply_attempt_and_audit_components()
    {
        var source = File.ReadAllText(RepoFile(Path.Combine("src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs")));
        Assert.Contains("ControlledApplyAttemptStore", source, StringComparison.Ordinal);
        Assert.Contains("ControlledWriteAuditWriter", source, StringComparison.Ordinal);
        Assert.Contains("GeneratedCSharpWriteImpactVerification.Matches", source, StringComparison.Ordinal);
        Assert.Contains("TryAppendApplyStarted", source, StringComparison.Ordinal);
        Assert.DoesNotContain("script result is proof", source, StringComparison.OrdinalIgnoreCase);

        var adr = File.ReadAllText(RepoFile(Path.Combine("docs", "adr", "ADR-0029-controlled-generated-csharp-write-executor.md")));
        Assert.Contains("ADR-0008 decision 15", adr, StringComparison.Ordinal);
        Assert.Contains("DocumentChanged", adr, StringComparison.Ordinal);
    }

    private static string RepoFile(string relative)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Repository root was not found."), relative);
    }
}
