# CAP-0022 `revit_ui_interact` live validation

- Capability: [CAP-0022](capabilities/CAP-0022-revit-ui-interact.md). Architecture: [ADR-0031](adr/ADR-0031-transient-revit-ui-interaction.md). Bridge: [BRIDGE-0027](bridge/BRIDGE-0027-ui-interact-protocol.md) (protocol 31).
- Date: 2026-12-04
- Build: branch `feat/revit-ui-interact` at `4905f9a`, Release, add-in for Revit 2026.
- Host: Revit 2026 build 26.5.10.38. Model: detached, workshared MEP model (2,615 luminaires).
- Automated tests: 3,099 pass across six test projects.
- Status: **PASS on the priority rows.** Rows not run are marked below.

## Pre-implementation API probes (Revit 2026, pyRevit)

These were run against the Revit API directly, before the capability existed. They informed the design; they are not a validation of the capability.

| Probe | Observation |
| --- | --- |
| `Selection.SetElementIds` | Replaces the selection. 0 `DocumentChanged` events. No Undo entry |
| Duplicate ids | Collapsed by Revit |
| 2,000 ids | Accepted and read back |
| `ElementType` id | Silently accepted into the selection (CAP-0022 refuses it explicitly) |
| `Selection.GetReferences` after an id selection | No linked references |
| `ElementIdSetFilter` | Present in the Revit 2025 and 2026 APIs |

## External MCP client (official MCP C# client over stdio)

| # | Scenario | Result |
| --- | --- | --- |
| 1 | `tools/list` and handshake | **PASS.** 26 tools. `revit_ui_interact`: readOnly false, destructive false, idempotent true, openWorld false. `revit_get_context` returned the active document over the protocol-31 connection |

The remaining rows were run through BIM-IT Assistant at the Product Owner's request, which also exercises the MCP tool end to end.

## BIM-IT Assistant (GitHub Copilot provider), one long conversation

| # | Prompt (French, abbreviated) | Observed | Result |
| --- | --- | --- | --- |
| A1 | Find luminaires not connected to any circuit | 52 of 2,615 luminaires with empty circuit and panel fields, broken down by type; states the check is on parameters, not physical connectivity | PASS (analysis) |
| A2 | Select them | "Les 52 luminaires repérés sont sélectionnés." Revit selection matches. No new Undo entry. Used only `revit_ui_interact` | **PASS** |
| A3 | Rather select electrical equipment (panels) whose Comments is empty | 181 panels selected; previous selection replaced | **PASS** |
| A4 | Deselect everything | Selection empty | **PASS** |
| B5 | Select again the earlier unconnected luminaires and zoom to them (floor plan active) | 52 selected (refs reused from the earlier result, no new search). Zoom framed the 1 visible in the active view; "les 51 autres ne sont pas visibles dans cette vue, et aucune autre vue n'a été ouverte". Selection kept | **PASS** |
| B6 | Zoom to these luminaires, with a view that cannot show model elements active | Refused: the active view cannot show model elements; nothing changed; asks for a plan, section, elevation, 3D view, or sheet | **PASS** (`UI_INTERACTION_VIEW_UNSUPPORTED`) |
| C7 | One luminaire deleted by hand, then select the earlier unconnected luminaires | "Les 51 luminaires non connectés encore présents dans le modèle sont sélectionnés. Un des 52 repérés précédemment n'existe plus dans le document actif." The deleted element was not selected, reported, and not silently replaced | PASS (accepted by the Product Owner) |
| C8 | Earlier refs with another project active | Not run | not run |
| D9 | Manual selection, then "what is selected now?" late in the conversation | Fresh `revit_get_context`, `revit_get_selection`, `revit_get_elements`: 363 elements, list truncated, 10 inspected, says it cannot confirm the other 353 | **PASS** (NL-2 freshness; truncation stated) |
| E10 | Select 3 unconnected luminaires, then add the comment "test UI" to the selected elements; change the selection by hand before Approve | Approval pane: 3 luminaires plus the dependent tags and view the comment shows in. After Approve, only the 3 previewed luminaires changed; the manual selection made between preview and apply did not redirect the approved snapshot. Undo available | **PASS** (ADR-0030 frozen context with CAP-0022) |
| F11 | Select all luminaires in the model | Read 2,615; explains the 2,000-per-call limit and that a call replaces the selection; does not claim to select everything; "La sélection est inchangée." | **PASS** (bound honoured, no truncation, honest report) |

## Not run live

| Row | Coverage |
| --- | --- |
| Refs from another open document (`DOCUMENT_CONTEXT_CHANGED`) | Automated: Addin executor, Server mapping, Assistant source-document injection and message |
| Linked-model and element-type refs | Automated: executor reasons `linked_element` and `element_type` |
| 2,000 / 2,001 refs through MCP | Automated (validator, Server bound guard). API probe: 2,000 ids accepted |
| Older Bridge peer (protocol-30 add-in) | Automated: adapter, client, Server, named-pipe round trip |
| Model-audit workflow | Not run |

## Observations

- F11: with more than 2,000 matches the Assistant chose to change nothing rather than select the first 2,000. That is honest and within the contract; selecting a stated subset would also be acceptable.
- C7: the Assistant reused the earlier result, met the deleted element, and selected the remaining 51 while stating that one no longer exists. No element was silently substituted.

## Follow-up: Tech Lead review (source-document provenance, active-view focus)

Revit 2026, Release add-in (protocol 31, 26 MCP tools), model `525413_E_EG_dave.otis_détaché`, active view `ÉCLAIRAGE - NIVEAU 2 - AILE D Copie 1` (ceiling plan with an active crop region and one hidden luminaire). External client: official MCP C# client over stdio, no BIM-IT Assistant involved.

| Check | Result |
| --- | --- |
| External `select`, 5 refs + 1 duplicate | `selected`, requested 6, unique 5, duplicate 1, `selected_count` 5; Revit selection = 5 |
| External `clear_selection` | `cleared`, previous 5, selected 0 |
| External `focus`, 100 active-view refs (select of 3 first) | `focused`, `focused_count` 100; independent pyRevit read: 100/100 inside the crop box, none hidden, none outside; selection stayed 3, active view unchanged |
| External `focus`, 3 targets inside the view | `focused`, focused 3, not_visible 0 |
| External `focus`, 3 targets on the same level but cropped out | `not_visible_in_active_view`, focused 0, not_visible 3; no zoom, no other view opened |
| External `focus`, 3 inside + 3 cropped out + 3 on other levels | `partially_focused`, focused 3, not_visible 6; selection stayed 3 |
| After all calls | active view unchanged, selection unchanged (pyRevit) |

Ground truth (pyRevit, same view): of 2,173 luminaires in the model, 243 are in the view's collector and all 243 are inside the crop; 1,930 are outside the crop; 442 are inside the crop footprint but on other levels. In this Revit build the view-scoped collector already left out cropped-out elements, so the crop-box intersection and `IsHidden` checks in the Addin are defence in depth, not the only line. A hidden element is not returned by the view collector either and is counted as not visible. Automated tests with a fake host cover the executor contract for targets the host reports as not visible; the host-side crop and hidden predicates themselves are verified live only (above).

Not verified live: a view type other than the ceiling plan (3D, section, sheet); the zoom viewport observation on a view with a very different aspect ratio; selection restoration with a linked-model or subelement selection (automated fake-host tests only).

Source-document provenance is covered by automated tests only (two documents with different `document_id` and identical `element_refs`: `select`/`focus` fail with `source_document_ambiguous` before any Revit call, `clear_selection` still works, same-document follow-ups still work, New Chat resets). It was not exercised through the live Assistant in this follow-up.
