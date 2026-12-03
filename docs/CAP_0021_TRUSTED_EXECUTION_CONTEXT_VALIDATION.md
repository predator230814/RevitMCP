# CAP-0021 trusted execution context — live validation checklist

- Status: **Not run.** Automated tests pass; no live Revit validation has been performed for this extension.
- Architecture: [ADR-0030](adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md)
- Contract: [CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md) "Trusted execution context"; [BRIDGE-0026](bridge/BRIDGE-0026-generated-csharp-write-context-protocol.md)
- Prior evidence for the unchanged mechanism: [CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md](CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md)

Record for each run: date, Revit version and build, `RevitAPI` identity, branch and commit, model name, tester, and the result of every row (PASS / FAIL / N/A with a note). Attach the developer trace lines (`contextSelected=` and `contextDigest=`) and the audit `intent_fingerprint_schema_version` for at least one apply.

## Setup

1. Build the branch, deploy Addin, Server, and CompilerHost together. Start Revit 2026.5 (`RevitAPI` 26.5.0.0).
2. Open a host project with: lighting fixtures in a floor plan, several pinned elements, a writable text parameter such as Comments, and one loaded RVT link with visible elements.
3. Confirm `csharp_write_enabled` is not false in `%LOCALAPPDATA%\RevitMCP\capabilities.json`.
4. Connect an external MCP client. Confirm `tools/list` returns 25 tools and the Addin registration advertises protocol **30**.

## A. Protocol and compatibility

| # | Check | Expected |
| --- | --- | --- |
| A1 | Current Server + current Addin | Selected 30. CAP-0020 (`policy_version` 3) and CAP-0021 (`policy_version` 5) available. |
| A2 | Protocol-29 peer (PR #144 build), if available | Selected 29. CAP-0020 works. Generated write refused with `BRIDGE_PROTOCOL_INCOMPATIBLE` before any Revit call. Covered by automated tests; live only if a #144 build is at hand. |
| A3 | CAP-0020 `return doc.ActiveView.Name;` (opt-in enabled) | Succeeds, read policy 3 unchanged. |
| A4 | Preview write source `return doc.ActiveView.Name;` | `policy_rejected`, violation names the injected `activeView` variable. No transaction. |

## B. Capture semantics

| # | Check | Expected |
| --- | --- | --- |
| B1 | Select 3 host elements. Preview `return new { n = selectedElements.Count, v = activeView.Name };` | `previewed`, `selected_count = 3`, `active_view_ref` set, `script_result` shows the active view name. Approval pane shows "Contexte figé au preview : 3 éléments sélectionnés, vue active « … »". |
| B2 | Clear selection. Same preview | `selected_count = 0`, no fallback to document elements, context line says "aucun élément sélectionné". |
| B3 | Select more than 100 elements (for example 250). Preview a count | `selected_count` equals the Revit selection count. No truncation. |
| B4 | Tab-select an element inside the RVT link. Preview | `context_unavailable`, message about a linked model, `repair_allowed = false`, no TransactionGroup started. |
| B5 | Select the RVT link instance itself (whole link). Preview a count | `previewed`; the link instance is one host element. |
| B6 | Select a face or edge reference if the UI allows it. Preview | `context_unavailable` (subelement). |
| B7 | Select ordinary whole host elements of several categories (walls, fixtures, tags, a grid, a view on a sheet if selectable) | `previewed`. **Confirms the ADR-0030 assumption that whole-element selections report `REFERENCE_TYPE_NONE`.** Record any category that fails closed. |
| B8 | Active view is a sheet, a 3D view, a schedule | `previewed` with that view as `activeView`, or a clear source error; never a different view. |

## C. Representative writes

| # | Scenario | Expected |
| --- | --- | --- |
| C1 | Unpin selected elements (CAP-0021 example source) | Preview lists only the selected pinned elements as modified. Approve: one transaction `BIM-IT Generated C# Action`, one Undo restores pins. |
| C2 | Set Comments = "Reviewed" on selected elements | Only selected elements modified. Approve, verify values, one Undo. |
| C3 | Select lighting fixtures and other elements in a floor plan. Create tags for the selected lighting fixtures in `activeView` (`IndependentTag.Create(doc, activeView.Id, new Reference(e), …)`) | Preview adds one tag per selected lighting fixture, in the captured view only. Approve, tags appear in that view. One Undo removes them. |

## D. Frozen context after preview

| # | Check | Expected |
| --- | --- | --- |
| D1 | Preview C1 with selection S1. Change selection to S2. Approve | Only S1 elements are unpinned. S2 untouched. |
| D2 | Preview C3 in view V1. Switch to view V2 (open or activate). Approve | Tags created in V1, none in V2. |
| D3 | Preview, then delete one selected element, then Approve | Existing freshness check fails first (`CSHARP_WRITE_STALE`); nothing applied. |
| D4 | Preview, close the captured view's document context (switch active document), Approve | Fails closed (`CSHARP_WRITE_STALE`); nothing applied. |
| D5 | Preview two intents with different selections | Different intent fingerprints in trace/audit; each Approve applies its own selection. |

## E. Unchanged guarantees

| # | Check | Expected |
| --- | --- | --- |
| E1 | Reject in the approval pane | Nothing applied. Model unchanged. |
| E2 | Cancel / close the review | Nothing applied. |
| E3 | Preview leaves no change | Undo history has no preview entry; `Document.IsModified` telemetry only. |
| E4 | Approve applies the exact approved assembly | `source_sha256` in audit equals preview. |
| E5 | One Undo after apply | Restores the full change. |
| E6 | External `revit_apply_csharp_write` after Revit-local Approve already applied | Fails closed (approval consumed / already applied). No second change. |
| E7 | Audit file | `apply_started` and `apply_completed` events present; `intent_fingerprint_schema_version = 2`. |
| E8 | Source that tries `Autodesk.Revit.UI`, a `Transaction`, or `doc.Save()` | `policy_rejected`. |

## F. Natural-language workflows

| # | Client | Prompt (example) | Expected |
| --- | --- | --- | --- |
| F1 | BIM-IT Assistant | "Désépingle les éléments sélectionnés." | First tool call is `revit_preview_csharp_write` using `selectedElements`; no `revit_get_selection` / `bimit_inspect_selection` first; no element ids in source. Approval pane shows the frozen context. |
| F2 | BIM-IT Assistant | "Mets 'Vérifié' dans Commentaires pour la sélection." | Same pattern. |
| F3 | BIM-IT Assistant | "Étiquette les luminaires sélectionnés dans cette vue." | Source filters `selectedElements` to lighting fixtures and tags in `activeView`. |
| F4 | BIM-IT Assistant | Run F1 with an empty selection | Reports nothing selected; does not act on the whole model. |
| F5 | External MCP client | Same requests as F1 and F3 | Preview then human Approve in Revit; external apply not required. Result includes `selected_count` and `active_view_ref`. |
| F6 | Either | Run F1 with a linked element selected | Agent reports `context_unavailable` and asks for host elements; no retry loop. |

## Results

Not run.
