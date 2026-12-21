# CAP-0021: Controlled generated-C# write

- Status: Accepted on 2026-12-01. Productizes the generic C# write mechanisms validated on `spike/generic-csharp-assistant`. No business-specific wall, fire-rating, filter, or template tools are part of this capability.
- Operation class: Controlled write
- Date: 2026-12-01
- Architecture: [ADR-0029](../adr/ADR-0029-controlled-generated-csharp-write-executor.md). Complements [ADR-0028](../adr/ADR-0028-bounded-generated-csharp-read-executor.md) / [CAP-0020](CAP-0020-bounded-generated-csharp-read.md) (read long tail). Admission order remains [ADR-0027](../adr/ADR-0027-layered-revit-capability-admission.md).
- Bridge: `revit.preview_csharp_write` and `revit.apply_csharp_write` on protocol 30 ([BRIDGE-0026](../bridge/BRIDGE-0026-generated-csharp-write-context-protocol.md), trusted execution context). Protocol 29 ([BRIDGE-0025](../bridge/BRIDGE-0025-csharp-policy-v3-protocol.md), write policy 4) is no longer valid for generated write. Accepted on protocol 28 ([BRIDGE-0024](../bridge/BRIDGE-0024-generated-csharp-write-protocol.md)), now historical and not advertised.
- Extension: [ADR-0030](../adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md) (Accepted, 2026-12-03, PR #143) adds `selectedElements` and `activeView`.
- Extension, Accepted on 2026-12-08: [ADR-0033](../adr/ADR-0033-linked-execution-context-for-generated-write.md) (Block C2, PR #149, merged to main on 2026-12-08) adds `linkedSelection`, write policy 7 and Bridge protocol 33 ([BRIDGE-0029](../bridge/BRIDGE-0029-generated-csharp-write-linked-context-protocol.md)). Three representative scenarios were live-validated on 2026-12-08; the rest of that checklist is deferred. See "Linked execution context (ADR-0033)". Write policy 5 is reserved.
- MCP: `revit_preview_csharp_write` and `revit_apply_csharp_write`. Production `tools/list` is 26 (25 when this capability was accepted; CAP-0022 added `revit_ui_interact`). BIM-IT Assistant exposes preview only; apply is not model-controlled.
- Evidence: [CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md](../CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md). The 2026-12-08 representative C2 scenarios are in [CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md). Historical spike notes remain under `spikes/csharp-write-spike/`.

## Purpose

Execute one host-document mutating C# method body when no existing controlled-write primitive or Skill composition covers the request. The body is the long-tail write path. It is not a substitute for those primitives, and it is not an unrestricted Revit scripting surface.

## Trusted surface

The model supplies source text for preview only. The Addin is the execution and transaction authority. The Server cannot compile, cannot supply IL, cannot approve, and cannot skip the compiler policy. Roslyn runs only in the CompilerHost child process, as for CAP-0020.

Local enablement is `%LOCALAPPDATA%\RevitMCP\capabilities.json` property `csharp_write_enabled` (schema version 1), shared with CAP-0020's `csharp_query_enabled`.

On 2026-12-02 Dave decided this capability is **enabled by default**. That is not autonomous write. Revit-local approval ([ADR-0010](../adr/ADR-0010-revit-local-trusted-approval-authority.md)) remains mandatory. The 2026-12-01 acceptance shipped the same capability default-off; this note records the later product decision and does not rewrite that acceptance.

| Configuration | `csharp_write_enabled` |
| --- | --- |
| File absent | enabled |
| Valid schema 1, key absent | enabled |
| `"csharp_write_enabled": true` | enabled |
| `"csharp_write_enabled": false` | disabled |
| Malformed JSON, wrong schema, invalid property type, or unknown property | fail-closed disabled. The file is not overwritten. |

An explicit false always wins. CAP-0020's `csharp_query_enabled` is unchanged and still defaults off. The trusted Addin reads the file on every preview and apply. BIM-IT Assistant Settings → General can set only this boolean. The model cannot change it. No MCP tool turns the preference on or off. Turning it off closes a pending generated-write review without a decision. `ApplyApprovedLocally` still fail-closes when the current value is disabled.

## MCP tools

### `revit_preview_csharp_write`

Arguments:

| Name | Required | Rule |
| --- | --- | --- |
| `document_id` | yes | Exact active project document. ADR-0006 opaque id. |
| `source` | yes | C# method body. No class, no project, no using directives. |
| `instance_id` | no | Same routing rule as other Revit tools. |

Host-visible names inside `source`: `doc`, `elementRef`, `selectedElements`, `activeView`, and cooperative `charge`. No `UIDocument`. Fixed host usings match the write compiler contract. `selectedElements` and `activeView` were added on 2026-12-03 by [ADR-0030](../adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md); see "Trusted execution context" below. The protocol-28 contract had only `doc`, `elementRef`, and `charge`.

BIM-IT Assistant may expose this tool when the session allows controlled writes.

### `revit_apply_csharp_write`

Applies an already-approved intent by `intent_ref` only. External MCP clients cannot fabricate approval. In BIM-IT Assistant interactive flow, Approve in Revit applies the exact approved artefact immediately; the model does not call apply. If auto-apply already consumed the approval, a later apply call fails closed (approval consumed / no replay).

## Trusted execution context

Added 2026-12-03 by [ADR-0030](../adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md) (Product Owner decision B2). Bridge protocol 30 ([BRIDGE-0026](../bridge/BRIDGE-0026-generated-csharp-write-context-protocol.md)). Live validation run 2026-12-03, priority rows PASS: [CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md).

Generated write entry contract (write policy 5):

```csharp
object Execute(Document doc, Func<Element, string> elementRef,
               IReadOnlyList<Element> selectedElements, View activeView, Action charge)
```

| Input | Source | Semantics |
| --- | --- | --- |
| `selectedElements` | `UIDocument.Selection.GetElementIds()` in the host, captured by the Addin immediately before preview | Native host `Element` objects, unique, ordered by ADR-0006 `element_ref` (ordinal, as CAP-0010). Read-only list. Full selection, no 100-element limit, no truncation. Empty is valid and is not a document-wide fallback. |
| `activeView` | `UIDocument.ActiveView`, captured at the same time | Native `View`. Missing, invalid, or template view fails closed. |

Rules:

- The intent stores identities only: document id, active view ref, sorted selected refs, and a SHA-256 digest. The digest is part of the intent fingerprint (schema 2), so approval binds the context.
- Preview and apply execute against fresh objects resolved from those identities with `Document.GetElement(element_ref)`. Apply never reads the live selection or the live active view. Changing either after preview does not redirect the approved operation.
- Existing document freshness checks run first and are unchanged. An identity that no longer resolves fails closed with `CSHARP_WRITE_CONTEXT_STALE` before approval is consumed and again before the apply transaction opens.
- A selection with a linked-model element or a subelement/face/edge reference (from `Selection.GetReferences()`) fails closed at preview with status `context_unavailable` (`CSHARP_WRITE_CONTEXT_UNAVAILABLE`, `repair_allowed = false`). A linked child selection is never reinterpreted as the link instance.
- Write source must use `activeView`. `Document.ActiveView` is rejected by write policy 5 with a diagnostic naming `activeView`. CAP-0020 read still allows it.
- The selection is context, not an authorization boundary. The source keeps its existing host-document capabilities.
- The preview result adds `selected_count` and `active_view_ref`. Its lines and the approval pane state the frozen context ("Contexte figé au preview : …").

Example:

```csharp
int count = 0;
foreach (var element in selectedElements)
{
    if (element.Pinned)
    {
        element.Pinned = false;
        count++;
    }
}
return new { unpinned = count };
```

## Linked execution context (ADR-0033)

Accepted on 2026-12-08 by [ADR-0033](../adr/ADR-0033-linked-execution-context-for-generated-write.md) (Block C2). Bridge protocol 33 ([BRIDGE-0029](../bridge/BRIDGE-0029-generated-csharp-write-linked-context-protocol.md)). Implemented on PR #149. Three representative scenarios were live-validated; the rest of the ADR-0033 checklist stays deferred. These rules are the write contract. A source valid under policy 5 compiles under policy 7, except one that calls `Reference.CreateLinkReference` or `Reference.ParseFromStableRepresentation`. Those two denials do not exhaustively prevent every linked geometry reference. A general `CSHARP_WRITE_STALE` document-generation rejection may occur before linked-context resolution.

Generated write entry contract (write policy 7):

```csharp
object Execute(Document doc, Func<Element, string> elementRef,
               IReadOnlyList<Element> selectedElements, View activeView,
               IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> linkedSelection,
               Action charge)
```

| Input | Source | Semantics |
| --- | --- | --- |
| `selectedElements` | unchanged | Host elements only, B2 order. Never contains a linked element. |
| `activeView` | unchanged | B2 rules. |
| `linkedSelection` | `Selection.GetReferences()` whole linked references, captured with the host selection | One native pair per selected whole linked element: the host `RevitLinkInstance` and the element of its loaded linked document. Unique by (instance `UniqueId`, element `UniqueId`), sorted ordinally by that pair. Two instances of one link give two pairs. Read-only. Empty is valid. |

Rules:

- Selections that are empty, host-only, linked-only or mixed are all valid when every member is a whole element. One unsupported member fails the preview with `context_unavailable` (`repair_allowed = false`) and `context_unsupported_reasons`: host or linked subelement, nested-link element, linked element type, missing or unloaded link, non-finite transform, or a link instance reported in place of its linked child. Nothing is dropped, and a linked child is never replaced by its link instance.
- Each pair is proved with the [ADR-0032](../adr/ADR-0032-linked-model-element-identity-read-and-interaction.md) ownership rule before it is frozen.
- The intent freezes, per pair, the link instance `UniqueId`, the link source fingerprint, the linked element `UniqueId`, and the 12 values of `GetTotalTransform()` as canonical IEEE-754 bits. Context digest schema 2 and intent fingerprint schema 3 cover them, so approval binds the linked context.
- Apply resolves host and linked identities from the snapshot only, before the approval is consumed and again before the apply transaction opens. Document-generation freshness is checked first: a general `CSHARP_WRITE_STALE` may occur before linked-context resolution. A missing or unloaded link, a changed source, a moved instance (exact transform comparison) or a missing linked element fails with `CSHARP_WRITE_CONTEXT_STALE` and `details.reason`, and nothing is applied. Apply never reads the live selection or active view.
- Linked documents stay read-only. A source that changes a linked element fails in preview, which rolls back. Write policy 7 keeps every policy 5 rule and also rejects `Reference.CreateLinkReference` and `Reference.ParseFromStableRepresentation`. Those two denials do not exhaustively prevent every linked geometry reference. A policy 5 source that calls either method does not compile under policy 7.
- The preview result reports `linked_selected_count`. The context line adds the linked count and the number of link instances, and is unchanged when there are none. No link name, path, UniqueId or transform is shown or audited.
- Write policy 7 runs on protocol 33 only. On protocols 30 to 32, generated write is refused before execution, and READ and INTERACT keep working. Read policies 3 and 6 are unchanged. `tools/list` stays 26.

Example:

```csharp
int count = 0;
foreach (var (link, element) in linkedSelection)
{
    if (element.Location is LocationPoint point)
    {
        var p = link.GetTotalTransform().OfPoint(point.Point);
        TextNote.Create(doc, activeView.Id, p, element.Name, doc.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType));
        count++;
    }
}
return new { noted = count };
```

Acceptance criteria, bounded validation, and open decisions are in ADR-0033.

## Policy

`GeneratedCSharpWritePolicyVersion = 7` ([ADR-0033](../adr/ADR-0033-linked-execution-context-for-generated-write.md), protocol 33): write policy 5 plus `linkedSelection` and the two `Reference` denials. Policy 5 ([ADR-0030](../adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md), protocols 30 to 32) was write policy 4 (PR #144: policy 1 below plus the `ParameterUtils.Download*` denials) plus the trusted execution context entry contract and the `Document.ActiveView` denial. Numbers 1, 2, 4 and 5 are reserved because the CompilerHost dispatches on the number alone; 3 and 6 are the read policies. Accepted on 2026-12-01 as `GeneratedCSharpWritePolicyVersion = 1`.

Generally allowed: host-document transactional mutations compatible with preview/rollback (create/modify/delete Revit objects, parameters, views/templates, filters, graphic overrides, and similar host-model work).

Always denied (non-exhaustive): source-owned `Transaction` / `SubTransaction` / `TransactionGroup`; filesystem; network; process/shell; reflection; dynamic invocation; arbitrary assembly loading; Revit UI; save/save-as; sync with central; open/close documents; import/export; print; link load/unload/reload; family edit/load; external-resource effects; other identified non-rollbackable effects.

Linked-document mutation is not authorized. Known unsafe paths are rejected by policy; BIM-IT opens transactions only on the host; non-host `DocumentChanged` fails closed; Revit linked documents are not writable through the host transaction. Residual risk remains because the analyzer is not a complete provenance proof.

This is not an OS sandbox. Residual risk remains for unexpected Revit side effects that pass the deny list and the rollback gates.

## Execution limits

These limits are not one budget. Execution safety bounds, Assistant repair budgets, and the supported API identity are separate.

Execution safety bounds are fixed in the product. The model and MCP arguments cannot set them.

- CAP-0020 read source stays `8_000` characters. Its loop budget stays `10_000`. Its server call timeout stays 40 seconds.
- CAP-0021 generated-write source is `32_000` characters. Loop budget is `5_000_000` cooperative charges for preview and apply, the same value on both. One `revit_preview_csharp_write` or `revit_apply_csharp_write` call uses a 120 second server timeout.
- The compiler request wire bound is 256 KiB. It is still a hard bound. Raising it does not let CAP-0020 send more than 8_000 characters of source.

Assistant repair budgets apply to one BIM-IT Assistant turn. They are not execution safety bounds.

- 360 seconds is the whole Assistant turn.
- At most six preview attempts.
- At most eight exact `revit_api.symbols` reads during repair after the write workflow is engaged.

Generated-write policy was **4** from PR #144 until ADR-0030 (policy **5**, protocols 30 to 32) and is **7** on protocol 33 (PR #144, Bridge protocol 29, [BRIDGE-0025](../bridge/BRIDGE-0025-csharp-policy-v3-protocol.md)): policy 1 plus the `ParameterUtils.Download*` denials. Protocol 28 and policies 1, 4 and 5 are historical.

Supported API identity is `RevitAPI` 26.5.0.0 or 26.5.10.0 (since 2026-12-03, see [CAP-0020](CAP-0020-bounded-generated-csharp-read.md) "Supported API identities"). An intent is bound to the exact identity it was compiled and previewed on, and apply refuses it if the loaded API no longer matches. That is the compiler identity, not a size or time budget.

A generated-write source longer than 32_000 characters returns `CSHARP_WRITE_SOURCE_TOO_LARGE` with `actual_characters` and `max_characters`. It is not reported as unexpected properties. The Assistant may condense and preview again. Those counts stay off the end-user explanation unless that repair fails.

Structured diagnostics cover compile failure, policy rejection, runtime failure, loop budget exceeded, and transaction failure. Model-facing diagnostics are bounded and sanitized. A successful BIM-IT Assistant preview is projected to `preview_ready` with `approval_required` and a human summary. External MCP clients still receive the full preview contract, including `rolled_back` and `transaction_status`. The approval pane says that no change has been applied yet.

## Preview and apply

Preview pattern:

```text
TransactionGroup
  -> inner Transaction
  -> generated source
  -> inner Commit
  -> DocumentChanged / impact capture
  -> retain raw impact and bounded committed property copies
  -> TransactionGroup.RollBack() and existing rollback checks
  -> on Ready, compare restored values and project the human preview
```

`Document.IsModified` is telemetry only. Rollback gates use Revit transaction outcomes and observed impact, including fail-closed non-host `DocumentChanged` via reliable document identity.

Apply revalidates intent and freshness, owns one apply-attempt record and controlled-write audit events, consumes approval once, re-executes the exact approved assembly/source in one transaction `BIM-IT Generated C# Action`, verifies host `DocumentChanged` impact against the preview intent (script result is not proof), returns one result, and forbids replay after a terminal outcome including uncertain responses. When the apply observes a created, deleted, or modified element, the result says Undo is available through the Revit Undo menu. When the created, deleted, and modified totals are all zero, the result says Revit may not offer Undo: an empty committed transaction does not become an Undo item.

## Approval

The [bounded evidence model](../adr/ADR-0039-bounded-write-impact-evidence.md) separates measured property differences, matching checked fields and unknown coverage. Both approval surfaces show host-measured before/after values locally. The existing preview lines carry property summaries. Raw impact remains accessible. Unchecked properties and failed comparisons cannot establish absence of change. See [live acceptance](../CAP_0021_IMPACT_ACCEPTANCE.md).

Authority remains Revit-local Addin-owned ([ADR-0010](../adr/ADR-0010-revit-local-trusted-approval-authority.md)). For this capability only, Approve means apply the exact approved intent immediately inside that authority. Other controlled writes keep their existing Approve-then-separate-apply behavior unless a later ADR says otherwise.

`presentation_status` is `Started` or `AlreadyActive` only after the review is delivered. Delivery is a posted snapshot for that review session. A page that can receive messages is not, by itself, delivery. A post that finishes later uses the `session_ref` in that posted snapshot, not the review current when the post completes. `Requested` means the pane was asked to open and the page has not confirmed the card. An expired intent, an active-document change, or a document close clears an obsolete card and publishes `expired` or `stale` before the next preview. `Busy` means a different review still holds the single session; the new intent is not shown and the existing card is not replaced. `Unavailable` means this preview does not hold the session. A review that stays `Requested` while the Assistant surface still cannot show it is dismissed with no decision before the next preview, so it does not block. See [LIFECYCLE-0005](../lifecycle/LIFECYCLE-0005-approval-presentation-and-outcome-delivery.md).

The Assistant learns the later outcome from the Addin (`awaiting_approval`, `presentation_requested`, `presentation_busy`, `presentation_unavailable`, `rejected`, `dismissed`, `expired`, `stale`, `applying`, `applied_verified`, `committed_unverified`, `failed`, `indeterminate`) on the next person-started turn. That notice is not approval and does not expose apply. `presentation_busy` and `presentation_unavailable` mean that preview was not shown at that moment. They do not mean a card is open now. Only the latest `awaiting_approval` notice means a card is still waiting. `applied_verified` means the apply transaction committed and the created and deleted counts matched the preview. It does not prove modified elements or parameter values, and it is not the current model after Undo.

Preview `added_count`, `modified_count`, and `deleted_count`, and the intent's `ExpectedAdded` and `ExpectedDeleted`, use the full `DocumentChangeProbe` totals. Descriptive lines stay on the bounded 5000-id sample. When that sample is short, the visible primary summary says how many of the total are shown. Apply verification still compares those totals for created and deleted elements only.

A committed but unverified apply is titled as committed and unconfirmed. An indeterminate transaction result is not described as "nothing was applied". The failure sentence is shown once.

Autonomous unapproved write mode is not authorized by this capability.

## Compiler-first repair

```text
generate -> preview compile -> compiler diagnostic -> targeted repair -> retry
```

`revit_api.symbols` is used only when a precise signature is missing during generated-write repair. CAP-0020 remains available for read-only questions, exceptional orientation, and independent post-apply verification. Pure read-only Assistant turns are not limited by the generated-write discovery budget. That budget engages only after the first preview. It is not required before a self-contained generated write.

Assistant production turn timeout is 360 seconds for the whole turn. One generated-write preview or apply call is capped at 120 seconds. CAP-0020 remains 40 seconds.

## Non-goals

- Business-specific MCP tools for the linked-wall / fire-rating benchmark
- Changing CAP-0020 read semantics or loop budget
- Unrestricted generated write
- Model- or Server-owned approval
