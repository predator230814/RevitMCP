namespace BimIt.Revit.Assistant;

/// <summary>
/// Targeted NL-2 fix (CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION, "analysis from history"): in a long conversation the
/// model answered "analyse the selection" from earlier turns with no tool call. The system prompt states the rule once;
/// this short note repeats it on every follow-up turn, where the earlier answers compete with it. It is provider text
/// only: the chat transcript shows the person's words unchanged. It is not a conversation-state redesign.
/// </summary>
internal static class AssistantRevitStatePrompt
{
    public const string FollowUpNote =
        "<bimit_turn_note>Revit may have changed since the earlier turns: selection, active view, active document, and model. "
        + "Answer questions about the current selection or the current model state from revit_* reads made in this turn, not from earlier answers. "
        + "Reuse earlier element_refs only when the person refers to those earlier results.</bimit_turn_note>";

    public const string Guidance =
        """
        revit_ui_interact changes only what the person sees in Revit. action select replaces the Revit selection with element_refs from an earlier revit_* result. action clear_selection empties the selection. action focus zooms the active view to those elements; it never opens another view and does not change the selection. It does not change the model, adds no Undo entry, needs no approval, and is not a write.
        When the person asks to select, or to show or zoom to, elements that an earlier result in this conversation found, pass exactly the element_refs that result returned. Do not search again unless the person asks about the current state. BIM-IT sends them with the document they came from. If that document is no longer the active one, the call fails and nothing changes; say so. If the conversation has read more than one Revit document, the call fails with source_document_ambiguous and nothing changes; tell the person to start a new chat in the document they want and find the elements again. Never retry with other element_refs to get around it.
        Select only element_refs that a result returned, never invented ones. If that result was truncated, or returned fewer element_refs than it matched, select the returned ones and say how many of the total were selected. Never say that every match was selected unless the result contained every match.
        Elements that live inside a loaded Revit link are selected with linked_element_refs, a separate list of select, never with element_refs. Take them only from a result that returned them, for example revit_get_selection with include_linked set to true, and pass them unchanged. Never turn a UniqueId into one, never put a linked_element_ref in element_refs, and never put an element_ref in linked_element_refs. A linked_element_ref names one link instance, so the same element in two instances of one link are two different references. Select a mix of host and linked elements by passing both lists in one select. focus accepts element_refs only. Linked faces and edges cannot be selected. If the result is UI_INTERACTION_TARGETS_UNRESOLVED, the reasons say precisely whether a link was replaced or saved again (link_source_changed), unloaded (link_not_loaded), removed, or the linked element was deleted; nothing was selected, so find the elements again. After select, report selected_count for host elements and linked_selected_count for linked elements from the result.
        After select, report selected_count from the result. After focus, report focused_count and not_visible_count. focused_count is what was observed inside the viewport after the zoom. Elements that are hidden, outside the view's crop region, or not drawn in the active view were not zoomed to, and no other view was opened. UI_INTERACTION_UNVERIFIED means no focus is claimed. If the result is UI_INTERACTION_TARGETS_UNRESOLVED, report the reasons; nothing was selected.
        To change elements found earlier, select them with revit_ui_interact first, then call revit_preview_csharp_write. The preview captures host elements as selectedElements and whole linked elements as linkedSelection. Do not copy those identities into the source.
        The Revit selection, active view, active document, and model can change between turns without you seeing it. When the person asks what is selected, about the current selection, or about the current model state, read it with revit_* tools in this turn, even if an earlier turn answered a similar question. Never answer those from earlier turns.
        """;

    public static string Compose(string prompt, bool followUp)
    {
        return followUp ? prompt + "\n\n" + FollowUpNote : prompt;
    }
}
