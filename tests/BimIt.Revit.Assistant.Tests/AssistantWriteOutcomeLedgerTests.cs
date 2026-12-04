using BimIt.Revit.Assistant;
using BimIt.Revit.Assistant.Ipc;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantWriteOutcomeLedgerTests
{
    [Fact]
    public void A_later_lower_rank_notice_does_not_replace_a_terminal_outcome()
    {
        var ledger = new AssistantWriteOutcomeLedger("instance-a");
        Assert.True(ledger.Accept("instance-a", Payload(false, Notice(1, "awaiting_approval", "intent-1"))));
        Assert.True(ledger.Accept("instance-a", Payload(false, Notice(2, "applied_verified", "intent-1"))));
        Assert.True(ledger.Accept("instance-a", Payload(false, Notice(3, "awaiting_approval", "intent-1"))));
        Assert.True(ledger.Accept("instance-a", Payload(false, Notice(2, "applied_verified", "intent-1"))));

        var note = ledger.Peek(out var ids);
        Assert.NotNull(note);
        Assert.Contains("applied_verified", note, StringComparison.Ordinal);
        Assert.DoesNotContain("awaiting_approval", note, StringComparison.Ordinal);
        ledger.MarkSeen(ids);
        Assert.Null(ledger.Peek(out _));
    }

    [Fact]
    public void New_chat_drops_terminal_outcomes_and_keeps_a_pending_review()
    {
        var ledger = new AssistantWriteOutcomeLedger("instance-a");
        ledger.Accept("instance-a", Payload(false,
            Notice(1, "applied_verified", "intent-old"),
            Notice(2, "awaiting_approval", "intent-open")));
        ledger.Peek(out var seen);
        ledger.MarkSeen(seen);
        ledger.OnNewChat();

        var note = ledger.Peek(out _);
        Assert.NotNull(note);
        Assert.Contains("intent-open", note, StringComparison.Ordinal);
        Assert.DoesNotContain("intent-old", note, StringComparison.Ordinal);
    }

    [Fact]
    public void A_recreated_provider_session_shows_the_current_outcome_again()
    {
        var ledger = new AssistantWriteOutcomeLedger("instance-a");
        ledger.Accept("instance-a", Payload(false, Notice(1, "committed_unverified", "intent-1")));
        ledger.Peek(out var seen);
        ledger.MarkSeen(seen);
        Assert.Null(ledger.Peek(out _));
        ledger.MarkCurrentUnseen();
        Assert.Contains("committed_unverified", ledger.Peek(out _), StringComparison.Ordinal);
    }

    [Fact]
    public void A_foreign_instance_and_a_malformed_payload_are_ignored()
    {
        var ledger = new AssistantWriteOutcomeLedger("instance-a");
        Assert.False(ledger.Accept("instance-b", Payload(false, Notice(1, "failed", "intent-1"))));
        Assert.False(ledger.Accept("instance-a", "{\"notices\":[]}"));
        Assert.Null(ledger.Peek(out _));
    }

    [Fact]
    public void The_wire_round_trips_and_rejects_an_unknown_outcome()
    {
        var json = ControlledWriteOutcomeWire.Serialize(
            [new ControlledWriteOutcomeWire.ControlledWriteOutcomeNotice(4, "presentation_requested", "intent-9", "doc-9", "En attente")],
            snapshot: true);
        var parsed = AssistantIpc.Parse("{\"type\":\"writeOutcome\",\"instanceId\":\"instance-a\",\"text\":" + System.Text.Json.JsonSerializer.Serialize(json) + "}");
        Assert.True(parsed.Accepted);
        Assert.Equal(AssistantIpcKind.WriteOutcome, parsed.Message!.Kind);
        Assert.True(ControlledWriteOutcomeWire.TryParse(parsed.Message.Text, out var snapshot, out var notices));
        Assert.True(snapshot);
        Assert.Equal("presentation_requested", notices[0].Outcome);
        Assert.False(AssistantIpc.Parse("{\"type\":\"writeOutcome\",\"instanceId\":\"instance-a\",\"text\":\"{\\\"notices\\\":[{\\\"sequence\\\":1,\\\"outcome\\\":\\\"approve\\\",\\\"intentRef\\\":\\\"a\\\",\\\"documentId\\\":\\\"b\\\"}]}\"}").Accepted);
        Assert.Equal(AssistantIpcKind.WriteOutcomeAck, AssistantIpc.Parse("{\"type\":\"writeOutcomeAck\"}").Message!.Kind);
    }

    private static string Payload(bool snapshot, params ControlledWriteOutcomeWire.ControlledWriteOutcomeNotice[] notices)
    {
        return ControlledWriteOutcomeWire.Serialize(notices, snapshot);
    }

    private static ControlledWriteOutcomeWire.ControlledWriteOutcomeNotice Notice(int sequence, string outcome, string intent)
    {
        return new ControlledWriteOutcomeWire.ControlledWriteOutcomeNotice(sequence, outcome, intent, "doc-a", null);
    }
}
