# ADR-0033: Linked execution context for generated C# write

- Status: Accepted. Accepted by the Product Owner on 2026-12-08. PR #148 is merged to `main`. PR #149 merged to `main` on 2026-12-08 (`0f50ed6`). Three representative scenarios were live-validated on 2026-12-08 (Revit 2026.5 build 26.5.10.38, protocol 33, write policy 7). The rest of the checklist below stays deferred and is not claimed by this acceptance. See [CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md).
- Date: 2026-12-07
- Extends: [ADR-0030](ADR-0030-trusted-revit-execution-context-for-generated-write.md) (B2 frozen context), using the identity and ownership rules of [ADR-0032](ADR-0032-linked-model-element-identity-read-and-interaction.md) (C1, Accepted). Neither record is rewritten. This ADR is the decision that ADR-0032 "C2 preparation" deferred.
- Contract: [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md), section "Linked execution context (ADR-0033)"
- Bridge: [BRIDGE-0029](../bridge/BRIDGE-0029-generated-csharp-write-linked-context-protocol.md) (protocol 33)
- Evidence: [LINKED_MODEL_REVIT_API_PROBES.md](../LINKED_MODEL_REVIT_API_PROBES.md) (Revit 2026.5 selection facts), [CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md) finding LIMIT-1

## Context

Under write policy 5 (ADR-0030) generated write receives `selectedElements` (host elements only) and `activeView`, frozen at preview. Any selected linked child makes the preview fail with `context_unavailable`, even for a write that never reads the selection (LIMIT-1). C1 gives linked elements a safe identity and an ownership proof for read and selection, but leaves write policy 5 and the B2 context unchanged.

MEP work often starts from a selection in the architectural or structural link ("for each selected linked wall, place…", "tag the selected linked rooms in this view"). The generated method needs those linked elements as native objects. It must not receive them merged into the host list, must not receive the link instance in their place, and must not be redirected by a later change to the link, its position, or its source.

Facts from the current code and the Revit 2026.5 probes:

- A selected linked child is only in `Selection.GetReferences()`: `ElementId` is the link instance, `LinkedElementId` is the linked element, the type is `REFERENCE_TYPE_NONE` for a whole element. It is never in `GetElementIds()` (probe rows 6 and 7). A link instance selected as a whole is in `GetElementIds()` with `LinkedElementId` invalid (row 11).
- `RevitGeneratedWriteContext.TryCapture` reads membership from `GetElementIds()` and uses `GetReferences()` only to refuse linked and subelement references.
- Apply already resolves the frozen context before `TryConsumeApproved` and again immediately before `transaction.Start()` (`GeneratedCSharpWriteService`).
- C1 gives `ILinkedModelProbe` (link status, source fingerprint, element classification) and the ownership rule of ADR-0032 section 2.
- ADR-0021 already freezes a 12-value `GetTotalTransform()` snapshot as exact IEEE-754 bits in canonical intent bytes.
- Write policy 5 rejects `Delete` and `Create*` on any document expression other than `doc`, and source-owned transactions. It does **not** reject `Reference.CreateLinkReference` or `Reference.ParseFromStableRepresentation`.

## Decision

### 1. Entry contract (write policy 7)

```csharp
object Execute(
    Document doc,
    Func<Element, string> elementRef,
    IReadOnlyList<Element> selectedElements,
    View activeView,
    IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> linkedSelection,
    Action charge)   // compiler-injected cooperative loop charge, not user-visible by name
```

- `selectedElements` and `activeView` keep the ADR-0030 meaning exactly. `selectedElements` stays host-only.
- `linkedSelection` is a separate read-only list of native pairs. `LinkInstance` is the host `RevitLinkInstance`. `Element` belongs to that instance's loaded linked document. A linked element is never placed in `selectedElements`, and a link instance is never placed in `linkedSelection` in place of a linked child.
- No `UIDocument`, `Selection`, `Reference`, `Transform` or linked-ref string is injected. `elementRef` keeps the C1 host binding: for a linked element it returns `element-ref-foreign-document`.
- A source valid under policy 5 compiles under policy 7 unchanged, except a source that calls `Reference.CreateLinkReference` or `Reference.ParseFromStableRepresentation`, which policy 7 rejects. The added parameter is unused.

### 2. Capture at preview

Capture runs where B2 capture runs: inside the Revit execution dispatcher, after the document gate, immediately before the preview TransactionGroup. It reads `GetElementIds()` (I) and `GetReferences()` (R) once.

For each reference in R:

| Reference | Classification |
| --- | --- |
| `LinkedElementId` invalid, type `NONE` | host whole element. Membership stays from I, as in B2. |
| `LinkedElementId` invalid, other type | unsupported `subelement` |
| `LinkedElementId` valid, other type | unsupported `subelement` (linked face or edge) |
| `LinkedElementId` valid, type `NONE` | linked candidate, proved with the ADR-0032 section 2 rule below |

A linked candidate is accepted only when all of these hold, otherwise it is unsupported with the BRIDGE-0028 reason name:

1. `host.GetElement(ElementId)` is a valid `RevitLinkInstance` (`link_not_found`);
2. its linked document is loaded and its source fingerprint is non-empty (`link_not_loaded`);
3. the element exists in **that** linked document, its `Document` is that document, and it is not an `ElementType` (`element_type`) or a `RevitLinkInstance` (`nested_link`) (`element_not_found` otherwise);
4. the instance `UniqueId` and the element `UniqueId` pass `LinkedElementRefCodec.IsSafeUniqueId` (`reference_unavailable`);
5. the 12 values of `GetTotalTransform()` are finite (`transform_unavailable`, a new reason).

**Substitution guard.** If I contains a `RevitLinkInstance` id, and R holds a linked child of that instance but no host whole reference to the instance itself, the selection is inconsistent (`selection_inconsistent`, a new reason). This never happens on Revit 2026.5 (probe rows 6, 7, 11). It keeps ADR-0030's warning that `GetElementIds()` "can report the host link instance" from ever turning a linked child into the instance.

**All or nothing.** One unsupported member, host or linked, fails the whole preview with `CSHARP_WRITE_CONTEXT_UNAVAILABLE` (status `context_unavailable`, `repair_allowed = false`), with the counts by reason. Nothing is discarded, and no other member is treated as the selection. A host element that does not resolve keeps the B2 failure.

Supported selection kinds: empty, host-only, linked-only, mixed. Empty stays valid with no document-wide fallback. There is no transport limit and no truncation, as in B2.

### 3. Frozen snapshot

Identities only, never live objects:

- host `document_id`, active view ref, ordered host refs (unchanged from B2);
- one entry per linked pair: link instance `UniqueId`, link source fingerprint (ADR-0032 section 1), linked element `UniqueId`, link instance transform.

Each link instance is read once per capture. All pairs of one instance carry the same fingerprint and transform.

**Ordering and deduplication.** Host refs keep the B2 order (unique, ordinal). Linked pairs are unique by `(link instance UniqueId, linked element UniqueId)` and sorted ordinally by that pair. That groups pairs by instance and does not depend on C1's process-random handles. The same element seen through two instances of one link is two pairs. The native `linkedSelection` list has the snapshot order.

**Transform representation.** `RevitLinkInstance.GetTotalTransform()` (the transform ADR-0021 and the spatial-room reads use), in internal units, as 12 binary64 values in this order: `Origin.X, Origin.Y, Origin.Z, BasisX.X, BasisX.Y, BasisX.Z, BasisY.X, BasisY.Y, BasisY.Z, BasisZ.X, BasisZ.Y, BasisZ.Z`. Each value is canonicalized (`-0` becomes `+0`) and written as 16 lower-case hex digits of its big-endian IEEE-754 bits. No rigidity rule applies: a mirrored or rotated instance is a valid context.

**Digest schema 2.** UTF-8 SHA-256, lower-case hex, over:

```text
bimit.generated_write_context.v2
document
<document_id>
active_view
<active_view_ref>
selected
<host count>
<host ref>            (one line each, B2 order)
linked
<pair count>
<link instance UniqueId>
<source fingerprint>
<12 transform values, comma-separated, no spaces>
<linked element UniqueId>
                      (four lines per pair, snapshot order)
```

No field can contain a line break: UniqueIds are character-set checked, and the fingerprint is GUIDs, an integer and a UniqueId joined by `|`.

**Intent fingerprint schema 3.** The formula is unchanged (`document_id`, source SHA-256, policy version, change generation, context digest). The number changes because the digest now covers the linked context and the policy is 7. Approval snapshots carry the fingerprint, so a different linked selection, instance, source or transform is a different approval.

### 4. Resolution and freshness

Preview and apply both execute against objects resolved from the snapshot, never from the capture objects. Apply never reads the live selection or the live active view.

The linked part resolves, per pair and in this order, failing closed on the first mismatch:

1. instance by `UniqueId` is a valid `RevitLinkInstance` (`link_not_found`);
2. loaded (`link_not_loaded`);
3. current fingerprint equals the frozen one (`link_source_changed`);
4. current transform equals the frozen one bit for bit after canonicalization (`link_transform_changed`, a new reason);
5. element by `UniqueId` in that instance's linked document, owned by it, whole, not a type or nested link (`linked_element_not_found`, `linked_element_type`, `linked_nested_link`).

Reasons 1 to 3 and 5 reuse the C1 resolver vocabulary. The check reuses `ILinkedModelProbe` directly with the frozen raw identities. It does not go through handles.

Order at apply, unchanged except for the linked step:

1. intent, instance, document and policy binding (policy 7);
2. document freshness (`DocumentChangeProbe` generation), as today;
3. host context resolution (B2), then linked resolution. Failure returns `CSHARP_WRITE_CONTEXT_STALE` **before** apply ownership, audit preflight and approval consumption. The approval stays unconsumed;
4. apply ownership, audit preflight, approval consumption;
5. document freshness, then host and linked resolution again, immediately before `transaction.Start()` (where `ApplyNow` runs them today). Failure is a terminal stale apply: no transaction, nothing mutated, audited as today.

Preview resolves the captured snapshot once, immediately after capture, with the same rules. A preview resolution failure is `context_unavailable`.

Moving or reloading a link is usually also a host change caught at step 2. The linked checks do not rely on that.

### 5. Linked documents stay read-only

- Mutation stays in the host document. BIM-IT opens transactions on the host only, and non-host `DocumentChanged` still fails closed. A source that tries to change a linked element fails at runtime inside the preview, which rolls back.
- No linked geometry reference is created by BIM-IT for the source. **Write policy 7 also rejects `Reference.CreateLinkReference` and `Reference.ParseFromStableRepresentation` in generated write source.** Policy 5 allows both. These two denials do not exhaustively prevent every way to obtain a linked geometry reference. With `linkedSelection`, a source could pair one instance with another instance's element, and C1 recorded that a wrong-instance link reference terminates Revit natively in `SetReferences`. Non-UI consumers of such a reference are unverified. See open decision 2.
- Nested links, linked subelements (faces, edges), linked element types and linked geometry references as write targets are out of scope.

### 6. Policies, protocol, compatibility

| Item | Before (protocol 32, C1) | After (protocol 33, this ADR) |
| --- | --- | --- |
| Generated write policy | 5 | **7** |
| Write entry | `doc, elementRef, selectedElements, activeView, charge` | adds `linkedSelection` before `charge` |
| Context digest schema | 1 | 2 |
| Intent fingerprint schema | 2 | 3 |
| Linked selection at preview | refused (`context_unavailable`) | whole elements in `linkedSelection` |
| `CreateLinkReference`, `ParseFromStableRepresentation` in write source | allowed | rejected |
| CAP-0020 read policy | 3 on 29 to 31, 6 on 32 | unchanged, 6 on 33 |
| `SupportsGeneratedCSharpWrite` | `{30, 31, 32}` | **`{33}`** |
| Production `tools/list` | 26 | 26 |

- Write policy 7 runs only on protocol 33. Protocols 30, 31 and 32 stay advertised and keep every READ and INTERACT capability they carry (CAP-0020 policy 3 or 6, CAP-0022, C1 linked read and select). Generated write is refused on them before any execution, so no pair runs a write contract its peer did not negotiate. This follows the ADR-0030 precedent for protocol 29.
- Policy numbers: 1, 2, 4 and **5** reserved. 3 and 6 are read, 7 is write, next free is 8. The CompilerHost dispatches 7 to the write wrapper and rejects 5 as `invalid_request`. The Addin rejects a CompilerHost response with another number. The kernel requires the six-parameter shape named `selectedElements`, `activeView`, `linkedSelection` for policy 7 and rejects every crossed shape.
- MCP request schemas are unchanged. The preview result adds `linked_selected_count` and, for `context_unavailable`, `context_unsupported_reasons`. `policy_version` reports 7. An apply stale failure carries `reason`. Details are in BRIDGE-0029.
- The human context line keeps its B2 text when there are no linked pairs. Otherwise it adds the linked count and the number of link instances ("Contexte figé au preview : 2 éléments sélectionnés, 3 éléments liés sélectionnés dans 2 instances de lien, vue active « … »"). Link names, paths, UniqueIds and transforms are not shown and do not enter audit text.

## Unchanged guarantees

Every ADR-0030 "Unchanged guarantees" item: Revit-local approval and Approve-applies, preview TransactionGroup and rollback, one apply transaction `BIM-IT Generated C# Action` and one Undo, apply-attempt ownership, approval consumed once, no replay, controlled-write audit (only `intent_fingerprint_schema_version` becomes 3), host-only mutation authority, non-host `DocumentChanged` fail-closed, enablement and defaults, budgets, source ceilings, timeouts, and the prohibition of raw `UIApplication` / `UIDocument`, UI mutation, picking, dialogs and source-owned transactions. Plus the `Document.ActiveView` denial and every policy 5 deny rule.

## Acceptance criteria

1. A policy 7 preview receives exactly the frozen host list and the frozen linked pairs for empty, host-only, linked-only and mixed whole-element selections. Two instances of one link produce distinct pairs. No linked element appears in `selectedElements`. No link instance appears in `linkedSelection`.
2. Any unsupported member (host or linked subelement, nested link, linked type, unloaded or missing link, unavailable transform, substitution guard) fails the preview with `context_unavailable`, `repair_allowed = false` and counts by reason, before any transaction.
3. The digest and the intent fingerprint change when any frozen field changes: host document, active view, a host ref, a link instance, a source fingerprint, any one of the 12 transform values, or a linked element. They do not change when only order or duplicates in Revit's selection change.
4. Apply refuses with `CSHARP_WRITE_CONTEXT_STALE` and a reason, mutates nothing, and leaves the approval unconsumed when any frozen linked identity, fingerprint or transform no longer matches before consumption. The same mismatch after consumption ends the apply as stale with no transaction started. A general `CSHARP_WRITE_STALE` document-generation rejection may occur before linked-context resolution, and that check keeps its existing precedence.
5. Apply never reads the live selection or active view. Changing either after preview does not change what apply receives.
6. A source that mutates a linked element fails in preview and leaves no change. Write policy 7 rejects `Reference.CreateLinkReference` and `Reference.ParseFromStableRepresentation`. Every policy 5 rule still applies.
7. Policy 7 runs only on protocol 33. On 30, 31 and 32 generated write is refused before preview or apply, and READ and INTERACT behave as before. Read policies 3 and 6 are byte-identical in behavior. A policy 5 compile request is rejected.
8. `tools/list` is 26. MCP request schemas are unchanged. Host-only results are unchanged apart from `policy_version` 7 and `linked_selected_count` 0.
9. Approval, audit, rollback, transaction, budget and compiler restrictions pass their existing tests unchanged.

## Validation requirements (bounded)

Automated, before review:

- capture rules with a fake probe: every row of section 2, every reason, ordering, deduplication, the substitution guard;
- digest vectors: fixed inputs give a fixed digest. Each field mutation changes it. `-0` and `+0` give the same value;
- resolution: every stale reason, in order. Pre-consumption failure leaves the approval unconsumed. Post-consumption failure starts no transaction. Both write the existing audit outcome;
- compiler and kernel: policy 7 wrapper, policies 1, 2, 4 and 5 rejected, the two new denials, crossed entry shapes rejected, policy 3 and 6 golden tests unchanged;
- protocol: `Supports*` membership for 29 to 33, the BRIDGE-0029 negotiation matrix, Server and client refusal of write below 33;
- Server: `tools/list` 26, request schemas unchanged.

Live, on Revit 2026.5 (`RevitAPI` 26.5.10.0), Release build, in a disposable model with two instances of one link and one host element type in scope. The checklist is at most 12 rows. On 2026-12-08 the Product Owner ran three representative scenarios, recorded in [CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md): row 2 (host Comments and one Undo), rows 4 and 5 together (mixed selection, the same linked element through two instances, two host elements created, one Undo), and the selection half of row 7 (apply kept the captured host element after the selection changed). The other rows stay deferred. That pass alone did not accept this ADR. The Product Owner accepted it on 2026-12-08 with those rows still deferred.

1. empty selection: no fallback;
2. host-only: B2 regression (Comments on selected host elements, one Undo);
3. linked-only: a host mutation derived from linked elements (for example one text note in `activeView` per linked element at its transformed location), Approve, one Undo;
4. mixed: host and linked counts both correct, nothing merged;
5. the same linked element through two instances: two pairs;
6. linked face, nested-link element, host face: `context_unavailable` with reasons, nothing changed;
7. selection and active view changed after preview: apply uses the frozen context;
8. link instance moved after preview: `CSHARP_WRITE_STALE` when the host document generation changed, otherwise `CSHARP_WRITE_CONTEXT_STALE` with `link_transform_changed`; nothing applied;
9. link unloaded after preview: `CSHARP_WRITE_STALE` when the host document generation changed, otherwise `CSHARP_WRITE_CONTEXT_STALE` with `link_not_loaded`; nothing applied, and the approval card is not consumed;
10. source that sets a parameter on a linked element: preview runtime failure, rollback, linked document unchanged;
11. source using `CreateLinkReference`: `policy_rejected`;
12. Assistant natural turn on a linked selection: one preview, no prior selection read.

Not required for acceptance: Revit 2025 and 2027, link replacement by another file (covered by the fingerprint tests), worksharing.

## Decisions closed at acceptance

The Product Owner accepted these choices on 2026-12-08. They are no longer open.

1. **Write on protocols 30 to 32.** This ADR refuses it (ADR-0030 precedent). The alternative keeps policy 5 for 30 to 32 alongside policy 7, as C1 kept read policy 3 beside 6. The cost of that alternative is two write wrappers, two entry shapes, two fingerprint schemas and per-version Assistant guidance. The cost of refusing is that a `main` (31) or C1 (32) Server paired with a C2 Addin has no generated write.
2. **The two new denials.** They deny `Reference.CreateLinkReference` and `Reference.ParseFromStableRepresentation`. They do not exhaustively prevent every way to build a linked geometry reference. They remove something policy 5 allows today: linked-face hosting or dimensions to linked elements through generated write. No validated workflow depends on it. The alternative keeps them allowed and records the native-crash risk as residual.
3. **`linkedElementRef` in the write entry.** Not included, following the proposal. Including it would let a script result name the linked elements it used with C1 references.
4. **LIMIT-1 residual.** An unsupported linked member (face, nested link, type) still blocks every generated write, including one that never reads the selection. Preferring refusal to silent discard is deliberate. Relaxing it needs a separate rule, for example a compile-time proof that the source does not read the context.
5. **Exact transform equality.** Chosen to match ADR-0021 canonical bytes. If Revit ever re-reads an unmoved instance with different bits, apply fails closed as stale. No tolerance is defined.

## Consequences

- "For each selected linked element" writes work in one preview without prior reads or copied ids, and stay bound to the link, instance position and source the person approved.
- LIMIT-1 is removed for whole linked elements.
- A C2 Addin offers generated write only to a protocol-33 Server.
- ADR-0033 depends on ADR-0032, accepted with PR #148. The fingerprint and ownership rule implemented here are the ones C1 merged.
- Residual risk inherited from ADR-0029 is unchanged: the policy analyzer is not an OS sandbox or a complete provenance proof.

## Non-goals

Linked-document mutation, nested links, linked subelements and linked geometry references as targets, link load, unload or reload by agents, context inputs for CAP-0020, a new MCP tool, approval redesign, and a persisted linked identity across Revit sessions.
