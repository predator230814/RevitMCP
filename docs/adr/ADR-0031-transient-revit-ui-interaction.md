# ADR-0031: Transient Revit UI interaction

- Status: Accepted. Accepted by the Product Owner and Tech Lead on 2026-12-04 with the implementation PR #145.
- Date: 2026-12-04
- Applies: [ADR-0009](ADR-0009-agent-human-interaction-and-trusted-approval-boundary.md) section 5 (persistent mutation decides write versus transient interaction)
- Identity: [ADR-0006](ADR-0006-document-and-element-reference-identity.md)
- Related: [ADR-0027](ADR-0027-layered-revit-capability-admission.md), [ADR-0029](ADR-0029-controlled-generated-csharp-write-executor.md), [ADR-0030](ADR-0030-trusted-revit-execution-context-for-generated-write.md)
- Contract: [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md). Bridge: [BRIDGE-0027](../bridge/BRIDGE-0027-ui-interact-protocol.md) (protocol 31)

## Context

Analyses return `element_refs`, but the person cannot see those elements in Revit unless they find them by hand. ADR-0030 gave generated write a frozen `selectedElements` input, so "find these, then change them" needs a way to make them the selection first. The product request is one generic transient capability: select, clear selection, and focus, usable by external MCP clients, the BIM-IT Assistant, and future dashboards.

ADR-0009 already names "transient human interaction" for actions that do not persistently mutate the document, view, or model, and requires evidence before classifying any action as transient. Live probes on Revit 2026 (pyRevit, active detached model):

- `Selection.SetElementIds` replaces the selection, raises no `DocumentChanged` event, adds no Undo entry, collapses duplicate ids, and accepts 2,000 ids.
- It also silently accepts an `ElementType` id.
- `Selection.GetReferences` returns no linked references for an id-based selection.
- `ElementIdSetFilter` exists in the Revit 2025 and 2026 APIs.
- `UIDocument.ShowElements` may search other views and open one when an element is not visible in the active view.

## Decision

### 1. Classification

Select, clear selection, and focus within the active view are **transient human interaction**: they change UI state (selection, zoom) and persist nothing in the model. They are neither read (`readOnlyHint` would be false advertising) nor write (no transaction, intent, or approval). Audience: model-facing and app-usable. Temporary hide/isolate stays unclassified.

### 2. One generic capability, trusted execution

A single MCP tool, `revit_ui_interact`, with `action` = `select | clear_selection | focus`, executed by trusted Addin code through EXEC-0001. Generated C# keeps no access to `UIApplication` or `UIDocument` (ADR-0029/ADR-0030 unchanged). No `PostCommand`, no `PickObject`, no business-specific selection tools.

### 3. Identity and all-or-nothing resolution

Targets are ADR-0006 `element_ref` values with the `document_id` they came from. The Addin refuses a `document_id` that is not the active document (`DOCUMENT_CONTEXT_CHANGED`) and resolves every target before changing anything. Stale or foreign refs (`not_found`), loaded-link elements (`linked_element`), and element types (`element_type`) are refused with reasons; nothing is partially selected. The selection is read back; a mismatch restores the previous selection and fails (`UI_INTERACTION_UNVERIFIED`).

### 4. Focus stays in the active view

`UIDocument.ShowElements` may search other views for an element and open one, and a post-call check can detect that but not prevent it. Focus therefore does not use it. The Addin zooms the **active `UIView`** only (`UIDocument.GetOpenUIViews()` entry for the active view, `ZoomAndCenterRectangle`), so no other view is searched or opened.

What counts as shown is decided on the element, not on collector membership: `FilteredElementCollector(doc, activeView.Id)` with `ElementIdSetFilter` is only the first filter (it also returns elements outside the crop region). A target must also not be hidden in the view (`Element.IsHidden`, category hidden), have view geometry (`get_BoundingBox(view)`), and, when the view has an active crop, intersect the crop box. Targets that fail are counted in `not_visible_count`.

The zoom rectangle is the union of the shown targets' boxes in the view's own coordinates, padded. After the zoom the Addin reads `UIView.GetZoomCorners()` and counts as `focused_count` only the targets whose box centre is inside that viewport. The result reports what was observed, not what the collector implied. If shown targets exist but none is observed in the viewport, the call fails with `UI_INTERACTION_UNVERIFIED` and claims no focus. If the active view changes, the call fails. Focus does not change the selection; if Revit changes it while zooming, it is restored and read back (see section 3a). Focus requires a graphical, non-template view.

### 3a. Restoration is verified

The previous selection is captured as element ids **and** as `Selection.GetReferences()`. A selection that holds linked-model or subelement references is restored with `SetReferences`, not ids, since ids alone would lose it. After every restoration the selection is read back and compared (same ids, and for a Reference-based selection the same stable references). `previous_selection_restored` is true only when that read-back matches. A restoration that cannot be verified is reported as false and, during focus, turns the call into `UI_INTERACTION_UNVERIFIED`. `previous_selected_count` counts host elements.

### 5. Practical bound

2000 `element_refs` per call, counted before de-duplication, never truncated (`UI_INTERACTION_TOO_MANY_TARGETS` with counts). It follows the read result budget: 120,000 characters / about 48 characters per ref allows about 2,500 refs in one analysis result.

### 6. Outcomes are observed

Results report requested, unique, duplicate, previous-selected and selected counts read back from Revit, the focus counts, and `document_changed` from the `DocumentChanged` generation. A call that returns is not by itself success.

### 7. Protocol

Bridge protocol 31 = protocol 30 + `revit.ui_interact`. Advertised only by a host that has every protocol-30 service plus the UI-interaction service. Older peers get `BRIDGE_PROTOCOL_INCOMPATIBLE` before any Revit call. Read policy 3, write policy 5 and the protocol-30 guarantees are unchanged. Production `tools/list` becomes 26.

### 8. MCP annotations

`readOnlyHint: false`, `destructiveHint: false`, `idempotentHint: true`, `openWorldHint: false`. The description states the UI effect and the absence of persistent mutation.

### 9. BIM-IT Assistant admission

A dedicated policy admits exactly `revit_ui_interact`, and only with `readOnlyHint == false`, `destructiveHint == false`, `openWorldHint == false` (all explicit), the published `{action, element_refs}` model arguments, and a description. The read policy still requires `readOnlyHint: true` and refuses it; the generated-write facade does not see it; trusted-write tools stay refused. The model cannot pass `instance_id` or `document_id`.

**Source document binding, fail closed.** The read facade records every `document_id` it injected into a successful document-bound read. A Revit `UniqueId` is not guaranteed unique across independent documents or copies of one project, and a result does not say which earlier result a reference belongs to, so the Assistant cannot attribute references once two documents have been read.

- Exactly one document observed: `select` and `focus` send that document, not the document active now. If the person switched documents, the Addin refuses the mismatch and the Assistant says so; refs are never rebound.
- More than one document observed in the conversation: `select` and `focus` fail with `source_document_ambiguous` before any Revit call, and nothing changes. The person starts a new chat in the document they want and finds the elements again.
- No document-bound read yet: `no_source_document`.
- `clear_selection` carries no references, so it is never ambiguous and uses the active document read fresh.

This is a deliberately conservative V1 conversation-level guard. It is not a result registry: it does not map individual references to documents. New Chat resets it.

**Freshness (targeted NL-2 fix).** The CAP-0021 context validation found a long conversation answering "analyse the selection" from earlier turns with no tool call. The system prompt now states that the selection, active view, active document and model can change between turns and must be read in the turn, and every follow-up turn carries a short provider-only note repeating it. Earlier refs are reused only when the person refers to earlier results. This is not a conversation-state redesign.

## Consequences

- Agents can show results and set up `selectedElements` for CAP-0021 without generated UI access.
- A selection changed between CAP-0021 preview and apply does not redirect the approved snapshot (ADR-0030 freezes it).
- Linked-model elements cannot be selected or focused; that needs `Reference`-based selection and a later decision.
- After reads in two documents in one conversation, select and focus are unavailable until a new chat (`source_document_ambiguous`). This costs convenience, not safety: references are never sent with a document they may not belong to. A per-result reference registry would remove the restriction and is deferred until it is justified.
- Zoom is UI state. Revit may remember a view's last zoom when the model is next saved, as it does for manual zooming; it is not a document change and adds no Undo entry.
- One more MCP tool (26) and one more protocol number (31).

## Known limitations and outstanding findings

- Focus was live-validated on a ceiling plan only. Not run live: 3D, section, elevation, sheet; a view whose aspect ratio differs strongly from the zoom rectangle; selection restoration with a linked-model or subelement selection (automated fake-host tests only).
- In Revit 2026 the view-scoped collector already leaves out cropped-out and hidden elements. The Addin's crop-box and `IsHidden` checks are defence in depth; the host-side predicates are verified live only through that behaviour.
- The source-document guard is conversation-level and conservative: after reads in two documents, select and focus are unavailable until a new chat. It was covered by automated tests, not exercised through the live Assistant after the Tech Lead review. A per-result reference registry is deferred until it is justified.
- Linked children, element types, temporary hide/isolate, and focus that opens another view remain out of scope.
- The Tech Lead's review findings (source-document provenance; cropped-out and hidden focus targets; unverified restoration) are resolved in this PR. Anything not listed above is not a known open finding.

## Not decided here

Temporary hide/isolate, focus that opens another view, linked-child selection, element-type selection, app-only audience surfaces.
