# Linked execution context for generated write — representative live validation (Block C2)

- Date: 2026-12-08
- PR: #149 (merged to `main` on 2026-12-08, `0f50ed6`)
- Implementation under test: `ee5437c`, replayed onto `main` as `116499d` (same production sources)
- Architecture: [ADR-0033](adr/ADR-0033-linked-execution-context-for-generated-write.md) **Accepted** by the Product Owner on 2026-12-08. The deferred rows below are not closed.
- Bridge: protocol 33, [BRIDGE-0029](bridge/BRIDGE-0029-generated-csharp-write-linked-context-protocol.md)
- Capability: [CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md), write policy 7
- Revit: 2026.5, build `26.5.10.38`, loaded `RevitAPI` `26.5.10.0`, French UI
- Model: detached host `525413_E_EG_dave.otis_détaché`, `document_id` `511dba11-4575-4403-9fcc-2925ad47e5c8`, active view `{3D - DAVE.OTIS}`
- Add-in instance: `7d7524f6-b593-40bb-ae0b-9631e2ade384`, registered `bridge_protocol_version` 33
- Method: Release Server over stdio through `tools/validation/RevitMCP.McpCall` (a development harness, not product code). The Product Owner approved each card in the BIM-IT pane. pyRevit was used only to read values back after apply and Undo. No Assistant turn was run.

This record covers the three scenarios the Product Owner asked for. It does not close the twelve-row ADR-0033 checklist. Rows marked PASS are what was observed. Nothing else is claimed.

## CompilerHost

Each preview below was compiled by the packaged CompilerHost from the add-in. All three returned `status` `previewed`, `policy_version` 7, `revit_api_name` `RevitAPI`, `revit_api_version` `26.5.10.0`, a non-empty `source_sha256`, `transaction_status` `RolledBack`, and `rolled_back` true. The preview transaction did not remain in the model. Apply then used that approved artefact.

| Scenario | `source_sha256` | Tool elapsed |
| --- | --- | --- |
| Host comment | `32d8fd8729b6a9da0dc2e23a7f15f225266a3b88a39778e14546bacd6a9215b9` | 4394 ms |
| Two link instances | `c4c0d5e9645707e891406e8593b7bc6c297f93af1da7df7ad45feaed711aac53` | 2972 ms |
| Frozen selection | `efb274716c3dd4f8deea9cd7b230453530396402a98796b0a7d583b36f49cc9f` | 3099 ms |

The elapsed time is the MCP call, not the compiler process alone. These runs do not validate read policy 3 or read policy 6. No `revit_run_csharp_query` call was made.

## Live results

| # | Scenario | Observed | Undo | Result |
| --- | --- | --- | --- | --- |
| 1 | Write on one host element | Host `FamilyInstance` GÉNÉRATRICE (`Tableaux/Baies`, id 4456347). Preview set Commentaires to `BIM-IT C2`. `selected_count` 1, `linked_selected_count` 0. Context line: « Contexte figé au preview : 1 élément sélectionné, vue active « {3D - DAVE.OTIS} ». » Card: 1 view, 1 element, 1 Tableaux/Baies, 5 multicategory tags. Approve applied in 110 ms, 0 created, 0 deleted. Commentaires read back as `BIM-IT C2`. | One Revit Undo. Commentaires read back empty. | PASS |
| 2 | Mixed selection, same linked element in two instances | Host GÉNÉRATRICE plus two `le1` refs sharing linked UniqueId `c144fb57-16fc-4d38-a111-d17d6f3648e2-00c1a0da` and handles `0bbf1b0da771` and `df88bc598b77`. `selection_kind` `mixed`, `unsupported_count` 0. Preview created 2 host generic models (`created` 2, `instances` 2, `linked` 2, `host` 1). `linked_selected_count` 2. Context line included « 2 éléments liés sélectionnés dans 2 instances de lien ». Card: create 2 generic models, linked model unchanged. Approve: 2 created, 0 deleted, 90 ms. Read-back: DirectShapes 5628302 at about (128.84, 23.23, 58.79) ft and 5628303 at about (491.18, 61.15, 58.79) ft, both Commentaires `BIM-IT C2`. | One Revit Undo. Both marks were gone. | PASS |
| 3 | Selection changed after preview | Preview captured only the GÉNÉRATRICE and would set Commentaires to `BIM-IT C2 gel`. `linked_selected_count` 0. Before Approve, the selection was changed to host element BOITIER DU BANC DE CHARGE (id 5409740, ref `15777291-6650-43fe-bb76-95faec415439-00528bcc`), still with no linked element. Approve left `BIM-IT C2 gel` on the GÉNÉRATRICE. The boîtier's Commentaires stayed empty. | One Revit Undo. The GÉNÉRATRICE comment was empty again. The boîtier stayed empty. | PASS |

The apply cards named Undo as available. The Product Owner performed one Undo after each apply. The confirmed result is the read-back above, not a separate capture of the Undo menu label.

## Deferred

These ADR-0033 checklist rows were not run and are not claimed:

1. Empty selection, no fallback.
3. Linked-only selection (scenario 2 was mixed, not linked-only).
6. Linked face, nested-link element, or host face (`context_unavailable`).
7. Active view changed after preview. Scenario 3 changed the selection only. The view stayed `{3D - DAVE.OTIS}`.
8. Link instance moved after preview.
9. Link unloaded after preview.
10. A source that sets a parameter on a linked element.
11. `Reference.CreateLinkReference` rejected live as `policy_rejected`.
12. An Assistant natural turn on a linked selection.

Also not run: Revit 2025 and 2027, read policies 3 and 6, link replacement, and a general `CSHARP_WRITE_STALE` preceding `CSHARP_WRITE_CONTEXT_STALE`.

The Product Owner accepted ADR-0033 on 2026-12-08 after PR #148 merged and PR #149 was retargeted to `main`. Acceptance does not close the deferred rows above. PR #149 merged to `main` on 2026-12-08. Read policies 3 and 6 stay not live-validated.
