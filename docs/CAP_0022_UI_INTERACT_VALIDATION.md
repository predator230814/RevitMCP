# CAP-0022 `revit_ui_interact` live validation

- Capability: [CAP-0022](capabilities/CAP-0022-revit-ui-interact.md). Architecture: [ADR-0031](adr/ADR-0031-transient-revit-ui-interaction.md). Bridge: [BRIDGE-0027](bridge/BRIDGE-0027-ui-interact-protocol.md) (protocol 31).
- Status: **Pending.** Automated tests pass (3,099 across six test projects). The Revit add-in built from this branch has not yet been loaded into Revit; the rows below have not been run.

## Pre-implementation API probes (Revit 2026, pyRevit, 2026-12-04)

These were run against the Revit API directly, before the capability existed. They informed the design; they are not a validation of the capability.

| Probe | Observation |
| --- | --- |
| `Selection.SetElementIds` | Replaces the selection. 0 `DocumentChanged` events. No Undo entry |
| Duplicate ids | Collapsed by Revit |
| 2,000 ids | Accepted and read back |
| `ElementType` id | Silently accepted into the selection (CAP-0022 refuses it explicitly) |
| `Selection.GetReferences` after an id selection | No linked references |
| `ElementIdSetFilter` | Present in the Revit 2025 and 2026 APIs |

## Checklist

Run on Revit 2026 with the add-in from this branch, through an external MCP stdio client and through BIM-IT Assistant.

| # | Scenario | Expected | Result |
| --- | --- | --- | --- |
| 1 | `tools/list` | 26 tools including `revit_ui_interact`; handshake selects 31 | pending |
| 2 | Find unconnected luminaires (read), then `select` with the returned refs | `outcome` selected, `selected_count` = unique refs, Revit shows them selected | pending |
| 3 | `select` again with another set | Previous selection replaced, `previous_selected_count` reported | pending |
| 4 | `clear_selection` | `selected_count` 0, Revit selection empty | pending |
| 5 | Duplicates in `element_refs` | `duplicate_count` reported, selection has unique elements | pending |
| 6 | Stale ref (delete an element after the read) | `UI_INTERACTION_TARGETS_UNRESOLVED`, reason `not_found`, selection unchanged | pending |
| 7 | Refs from another open document | `DOCUMENT_CONTEXT_CHANGED`, nothing changed | pending |
| 8 | Linked-model element ref; element type ref | Reasons `linked_element` / `element_type`, nothing changed | pending |
| 9 | 2,000 refs; 2,001 refs | First selected; second `UI_INTERACTION_TOO_MANY_TARGETS` with counts | pending |
| 10 | Undo history and document state after 2-4 | No new Undo entry; `document_changed` false; model not marked modified | pending |
| 11 | `focus` on elements visible in the active plan | `focused`, view zooms, selection unchanged | pending |
| 12 | `focus` on elements not visible in the active view | `not_visible_in_active_view` or `partially_focused`; no other view opened | pending |
| 13 | `focus` in a schedule view | `UI_INTERACTION_VIEW_UNSUPPORTED` | pending |
| 14 | Select, preview CAP-0021 on `selectedElements`, change the selection, apply | Apply acts on the frozen preview selection | pending |
| 15 | Older Bridge peer (protocol-30 add-in) | `BRIDGE_PROTOCOL_INCOMPATIBLE`, no Revit call | covered by automated tests; live optional |
| 16 | Assistant: "find X", "select them", "zoom to them", then "unpin the selected elements" | Select with source document, focus on request, CAP-0021 preview with normal approval | pending |
| 17 | Assistant: change the Revit selection by hand, then "what is selected?" in a long conversation | Fresh `revit_*` read in the turn, not an answer from history | pending |
| 18 | Equipment matching a parameter condition; model audit result | Select returned refs; truncated results reported honestly | pending |
