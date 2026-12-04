# ADR-0030: Trusted Revit execution context for generated C# write

- Status: Accepted. Implements Product Owner decision B2. Approved by the Product Owner before implementation and merged in PR #143 (2026-12-03).
- Date: 2026-12-03
- Product Owner: Dave. Option B2 (native Revit context inputs for generated write) approved before implementation. Accepted with the merge of PR #143.
- Extends: [ADR-0029](ADR-0029-controlled-generated-csharp-write-executor.md) and the PR #144 policy revision ([BRIDGE-0025](../bridge/BRIDGE-0025-csharp-policy-v3-protocol.md): read policy 3, write policy 4, protocol 29). Neither record is rewritten.
- Contract: [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md), section "Trusted execution context"
- Bridge: [BRIDGE-0026](../bridge/BRIDGE-0026-generated-csharp-write-context-protocol.md) (protocol 30)
- Live checklist: [CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md).

## Context

ADR-0029 gives the generated write method only `Document doc` and `Func<Element, string> elementRef`. A request such as "unpin the selected elements" or "tag the selected lighting fixtures in this view" then needs extra reads, element ids copied into source, or `doc.ActiveView`. None of those is tied to what the person saw when they asked, and `doc.ActiveView` is read again at apply, when the focused view may have changed.

Raw `UIApplication` or `UIDocument` access stays prohibited. The generated method must not perform UI interaction, and the approved operation must not be redirected by later UI changes.

## Decision

### Inputs

The generated write method receives two more native Revit inputs:

```csharp
object Execute(
    Document doc,
    Func<Element, string> elementRef,
    IReadOnlyList<Element> selectedElements,
    View activeView,
    Action charge)   // compiler-injected cooperative loop charge, not user-visible by name
```

Native `Element` and `View` objects are used directly. There is no wrapper type and no general context framework. CAP-0020 read keeps `(Document doc, Func<Element, string> elementRef, Action charge)`.

The selection is contextual input. It is not a mutation authorization boundary. The generated source keeps its existing host-document capabilities.

### Snapshot semantics

1. The trusted Addin captures the context inside the Revit execution dispatcher, after the document gate and immediately before the preview TransactionGroup.
2. Membership comes from `UIDocument.Selection.GetElementIds()`, the CAP-0010 surface. Each id is resolved in the host document to its ADR-0006 `element_ref` (`Element.UniqueId`).
3. Order is the CAP-0010 order: unique refs sorted ordinally. The full selection is kept. There is no 100-element transport limit and no truncation.
4. The active view is `UIDocument.ActiveView`, stored by `element_ref`. A missing, invalid, or template view fails closed.
5. The intent stores an immutable identity snapshot: document id, active view ref, sorted selected refs, and a SHA-256 digest of those identities. The view name is kept for the human review only and is not part of identity. Live Revit objects are never stored.
6. The digest is bound into the generated-write intent fingerprint (fingerprint schema 2). Approval snapshots carry that fingerprint, so a different selection or active view is a different approval.
7. Preview and apply both execute against objects resolved from the snapshot by `Document.GetElement(element_ref)`. Apply never reads the live selection or live active view.
8. An unresolved or invalid identity at apply fails closed with `CSHARP_WRITE_CONTEXT_STALE`, before the approval is consumed and again before the apply transaction opens. Existing document freshness (`DocumentChangeProbe` generation) still runs first and is unchanged.
9. An empty selection is valid. There is no implicit document-wide fallback.

### Linked and subelement selection

Linked-element and subelement selection semantics remain out of scope. `GetElementIds()` can hide linked selections or report the host link instance. The Addin therefore also reads `Selection.GetReferences()` and fails closed with `CSHARP_WRITE_CONTEXT_UNAVAILABLE` (preview status `context_unavailable`, `repair_allowed = false`) when any reference has a valid `LinkedElementId` or an `ElementReferenceType` other than `REFERENCE_TYPE_NONE`. A linked child selection is never reinterpreted as the host link instance. A `RevitLinkInstance` selected as a whole host element stays a normal host element, as in CAP-0010.

### Active view consistency

Write policy version 5 rejects `Autodesk.Revit.DB.Document.ActiveView` in generated write source with a diagnostic that points to the injected `activeView` variable. That is the only DB-level live UI-context accessor in the loaded API (`UIDocument.ActiveView` and `Selection` are already denied with `Autodesk.Revit.UI`). This keeps apply from acting on whatever view has focus at approval time. CAP-0020 read policy is unchanged and still allows `Document.ActiveView`.

Compatibility implication: generated write source that used `doc.ActiveView` under ADR-0029 now returns `policy_rejected` and must use `activeView`. The diagnostic says so, and the compiler-first repair loop handles it.

### Versions

| Item | Before (PR #144, BRIDGE-0025) | After (ADR-0030, BRIDGE-0026) |
| --- | --- | --- |
| Generated write policy | 4 | **5** |
| Write entry contract | `doc, elementRef, charge` | `doc, elementRef, selectedElements, activeView, charge` |
| Intent fingerprint schema | 1 | 2 (adds context digest) |
| Bridge protocol for CAP-0021 | 29 | **30** |
| Current advertisement | `[29, 25, …, 1]` | `[30, 29, 25, …, 1]` |
| CAP-0020 read policy / entry | 3 / unchanged | 3 / unchanged |
| Production `tools/list` | 25 | 25 |

Write policy is 5. The CompilerHost dispatches on the policy number alone, so earlier numbers are reserved and never reused: 1 (ADR-0029 write), 2 (CAP-0020 read before PR #144), 4 (write policy of protocol 29). 3 is the current read policy. A request with 1, 2, or 4 is rejected by the current CompilerHost as an unsupported contract, and the Addin rejects a CompilerHost response that carries a different policy number. This record was drafted with write policy 3 and protocol 29; PR #144 took those numbers first.

Protocol 29 promised the write policy 4 runtime contract (entry `doc, elementRef`). Current binaries no longer provide it, so `SupportsGeneratedCSharpWrite` is true for `{30}` only. 29 stays advertised because read policy 3 is identical on 29 and 30, so CAP-0020 keeps working with a protocol-29 peer. Every other capability is preserved on 30 by explicit membership, following BRIDGE-0001 and BRIDGE-0025.

The MCP request schemas are unchanged. The preview result adds `selected_count` and `active_view_ref`, and its lines add one human context line ("Contexte figé au preview : …"), which is also shown in the approval pane.

## Unchanged guarantees

- Revit-local human approval authority ([ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md)) and the CAP-0021 Approve-applies specialization.
- Preview TransactionGroup, inner commit, impact capture, and group rollback.
- Exact approved assembly execution, one apply transaction `BIM-IT Generated C# Action`, one Undo.
- Controlled-write audit, apply-attempt ownership, approval consumed once, no replay.
- Host-only mutation authority and non-host `DocumentChanged` fail-closed.
- Enablement settings and defaults, execution budgets, source ceilings, and timeouts.
- Prohibition of raw `UIApplication` / `UIDocument`, UI mutation, interactive picking, dialogs, and source-owned transactions.
- The existing impact-verification model. No bit-for-bit model equivalence is claimed.

## Not decided here

- Linked-element or subelement selection as an input.
- Context inputs for CAP-0020.
- Transient UI interaction, picking, or selection changes by generated code.
- New business-specific MCP tools or a general context framework.

## Consequences

- Agents can write "for each selected element" and "in this view" programs in one preview without prior selection reads or copied ids.
- Changing the Revit selection or active view after preview does not redirect the approved operation. The approval pane states the frozen context.
- A protocol-29 / current pair negotiates 29: CAP-0020 stays available (read policy 3) and generated write is refused before execution. A pair with protocol 26, 27, or 28 negotiates 25 and runs no generated C#.
- Residual risk: `GetReferences()` classification of whole-element selections as `REFERENCE_TYPE_NONE` is from the Revit API documentation and must be confirmed live. If some host whole-element selection reports another type, preview fails closed (`context_unavailable`); it does not act on the wrong target. Live run 2026-12-03: whole elements of 9 categories (fixtures, tags, lines, text notes, panels, lighting devices) were accepted, a linked child was refused, and a whole link instance was accepted. Faces and edges (B6) were not attempted.
- Residual risk inherited from ADR-0029 is unchanged: the policy analyzer is not an OS sandbox or a complete provenance proof.
