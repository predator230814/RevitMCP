namespace BimIt.Revit.Assistant;

/// <summary>
/// Provider text for the next person-started turn. It is not a chat message and not a new turn.
/// </summary>
internal static class AssistantWriteOutcomePrompt
{
    public const string Guidance =
        """
        A <bimit_write_outcome> block on a later turn is the Revit add-in's record for that intent, document, and this Revit session. Trust it over an earlier guess in this conversation. It is not approval and not a tool. Do not call apply. There is no apply tool in this session.
        presentation_requested means the review was asked for and is not confirmed visible. awaiting_approval means the card is waiting for the person in the BIM-IT pane. presentation_busy means that preview was not shown because another review was current at that moment. presentation_unavailable means that preview could not be shown. Neither means a card is open now. Only the latest awaiting_approval notice means a card is still waiting. rejected, dismissed, expired, and stale mean it was not applied. applying means the add-in is applying the approved preview. applied_verified means the transaction committed and the created and deleted counts matched the preview; it does not prove modified elements or parameter values, and it is not the current model after Undo or a later edit. committed_unverified means the transaction committed and that count check did not pass. failed means it was not applied. indeterminate means the add-in cannot say whether it committed. Do not start a turn only to announce these. Use them when the person writes next. When they ask what the model contains now, read it with revit_* tools in that turn.
        """;

    public static string Compose(string prompt, string? note)
    {
        return string.IsNullOrEmpty(note) ? prompt : prompt + "\n\n" + note;
    }

    public static string Format(IReadOnlyList<AssistantWriteOutcomeLedger.Entry> notices)
    {
        var lines = new List<string>
        {
            "<bimit_write_outcome>",
            "Authoritative Revit add-in outcomes for this session. Not approval. Not the current model after Undo or later edits.",
        };
        foreach (var notice in notices)
        {
            var summary = string.IsNullOrWhiteSpace(notice.Summary) ? "" : " " + notice.Summary.Trim();
            lines.Add("- " + notice.Outcome + " intent " + notice.IntentRef + " document " + notice.DocumentId + "." + summary);
        }

        lines.Add("</bimit_write_outcome>");
        var text = string.Join("\n", lines);
        return text.Length <= 4_000 ? text : text[..4_000];
    }
}
