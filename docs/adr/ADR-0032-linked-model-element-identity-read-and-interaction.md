# ADR-0032: Linked-model element identity, read, and interaction

- Status: Accepted. Accepted by the Product Owner on 2026-12-08 with the merge of PR #148. Whole-element linked select and read were live-validated on Revit 2026.5. Read policy 3, read policy 6, the Assistant with linked selections, linked faces and edges, nested links, and link unload, reload and replacement remain deferred. See [CAP_0022_LINKED_SELECTION_VALIDATION.md](../CAP_0022_LINKED_SELECTION_VALIDATION.md).
- Date: 2026-12-07
- Extends: [ADR-0006](ADR-0006-document-and-element-reference-identity.md) (references), [ADR-0031](ADR-0031-transient-revit-ui-interaction.md) (transient interaction), [ADR-0028](ADR-0028-bounded-generated-csharp-read-executor.md) (generated read)
- Related: [ADR-0021](ADR-0021-controlled-pattern-application-against-linked-architecture.md) (linked rooms), [ADR-0030](ADR-0030-trusted-revit-execution-context-for-generated-write.md) (frozen write context, unchanged)
- Contracts: [CAP-0010](../capabilities/CAP-0010-revit-get-selection.md), [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md), [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md). Bridge: [BRIDGE-0028](../bridge/BRIDGE-0028-linked-model-read-and-interact-protocol.md) (protocol 32)
- Evidence: [LINKED_MODEL_REVIT_API_PROBES.md](../LINKED_MODEL_REVIT_API_PROBES.md)

## Context

MEP coordination work starts from architecture and structure that live in a loaded Revit link. An agent must be able to analyse a linked wall, room or structural element and then make that element visible to the person as the Revit selection. Before this ADR:

- An `element_ref` is the host `Element.UniqueId` (ADR-0006). A linked element's `UniqueId` is only unique inside its source file. Two instances of one link produce identical linked `UniqueId` values, so a bare linked `UniqueId` is ambiguous and, passed as a host ref, is either "not found" or, worse, collides with a host element.
- `CSharpQueryElementRef.Reference` returned `Element.UniqueId` without checking the owning document, so generated C# that touched a linked element obtained a string that looked like a host ref.
- `revit_get_selection` read `Selection.GetElementIds()`. Linked children are not in that set (probe evidence), so a linked or mixed selection was reported as empty or partial.
- ADR-0031 refused linked elements (`linked_element`).

Revit 2026.5 facts that shape the design (details and unverified assumptions in the probe record):

- A selected linked element appears only in `Selection.GetReferences()` (`ElementId` = link instance, `LinkedElementId` = linked element, `ElementReferenceType.REFERENCE_TYPE_NONE` for a whole element). In a mixed selection `GetElementIds()` holds host ids only.
- A face or edge of a linked element is a reference of type SURFACE or LINEAR.
- `Selection.SetReferences` with a link reference whose element is not in the named instance's document terminates Revit natively. Two crashes occurred during probing. The product therefore proves ownership before any `Reference` exists, and never passes an unproved target to `SetReferences`.

## Decision

### 1. A separate opaque linked reference

A linked element is addressed by a **linked element ref**, never by a bare `UniqueId` and never in `element_ref` / `element_refs`.

```
le1.<handle>.<linkedElementUniqueId>
```

- `le1.` is the format marker. `<handle>` is 12 lower-case hex characters. The remainder is the element's `UniqueId` in its source document (bounded, character-set checked).
- The handle names one **link instance of one host document in one source state**. It is issued by a registry keyed on `(host document_id, RevitLinkInstance.UniqueId, source fingerprint)`. The same key always gets the same handle within the process. Two instances of the same link get different handles even when the linked `UniqueId` is identical. The handle table lives for the Add-in process, like `document_id`.
- The **source fingerprint** is `CreationGUID | VersionGUID | NumberOfSaves | link type UniqueId` of the loaded link document. No file path is read, stored or returned. A replaced file, or the same file saved again and reloaded, changes the fingerprint, so a reference issued before the change no longer resolves (`link_source_changed`). It is not silently re-bound.
- The reference is opaque to agents. A caller that rebuilds one from parts, or passes a bare `UniqueId` or an `element_ref`, is refused (`linked_ref_malformed`, `linked_ref_in_element_refs`).

### 2. Link-source protection (ownership rule)

A linked element is resolved only when **all** of these hold at the moment of use:

1. the handle belongs to the active host document and names a link instance that exists (`link_not_found` otherwise, including a handle issued for another host document);
2. the link is loaded (`link_not_loaded`) and its current fingerprint equals the one the handle was issued for (`link_source_changed`);
3. the element is found in **that instance's** linked document by `UniqueId`, its `Document` is that linked document, and it is a whole element: not an `ElementType` (`linked_element_type`), not a `RevitLinkInstance` of a nested link (`linked_nested_link`), not missing or deleted (`linked_element_not_found`), and a reference can be built for it (`linked_reference_unavailable` otherwise). The `revit_get_selection` `unsupported_reasons` use the same ideas under the names in BRIDGE-0028.

Revit `Reference` objects are created only after steps 1 to 3, from the live element. Agent input is never parsed with `Reference.ParseFromStableRepresentation`. No linked element is ever substituted by the link instance.

### 3. Linked read

- **CAP-0010 (`revit_get_selection`).** New optional input `include_linked`. When true the result carries `linked`: `selection_kind` (`empty|host|linked|mixed`), `selected_count`, `linked_element_refs`, and counts by reason for unsupported members (faces, edges, nested links, unavailable references). `element_refs` keeps its host-only meaning and never contains a linked child. Without `include_linked` the result is byte-identical to protocol 31. The Server refuses `include_linked` unless protocol 32 was negotiated.
- **CAP-0020 (generated read).** Read policy 6 passes a trusted helper `linkedElementRef(RevitLinkInstance instance, Element element)`. It returns the ADR-0032 reference when the rules of section 2 hold for that pair, otherwise a fixed non-addressable marker (`linked-element-ref-unavailable`, or `element-ref-null` for a null element). It never throws, never returns a bare `UniqueId`, and never leaks a path. Generated source still cannot create selection, `Reference` objects or `UIDocument` access.
- **`elementRef` ownership fix (all read and write policies).** The `elementRef` delegate passed to generated C# is bound to the host document of the execution. An element owned by any other document (for example a linked element) returns the marker `element-ref-foreign-document`, which no host lookup resolves. This closes the case where generated C# returned a linked `UniqueId` that looked like a host `element_ref`. The change does not alter the policy number: no source that compiled before compiles differently, and host results are unchanged.

### 4. Linked interact (CAP-0022)

`revit_ui_interact` `select` gains `linked_element_refs`, a list separate from `element_refs`. A call may carry either list or both (mixed selection). The combined bound is 2000. `clear_selection` and `focus` take no linked refs (`focus` is host-only, the zoom stays in the active view).

Resolution is all-or-nothing: every host and linked target is resolved before the selection changes. A stale, ambiguous, unloaded, foreign or unsupported target refuses the whole call with per-target reasons and changes nothing. The selection is applied with `SetReferences` (host elements as whole references, linked elements as link references built after proof), then read back from `GetReferences()` and compared by reference. A mismatch restores the previous selection (ids and references) and fails with `UI_INTERACTION_UNVERIFIED`. The call never claims a restoration it could not verify (`previous_selection_restored` is false in that case). `select` replaces the whole selection, so a host-only legacy select also drops a linked selection, as `select` always replaced the previous one.

Selecting a linked element is transient interaction under ADR-0031: no transaction, no Undo entry, no model or link change. Faces, edges and subelements of linked elements are not targets in this block.

### 5. Policy numbers and compatibility

- Bridge protocol **32** (BRIDGE-0028). `SupportsLinkedSelection = {32}`. Every capability set that included 31 includes 32. Protocol 31 stays supported.
- Read policy **6** is a new, globally unique number. It keeps every policy 3 rule and changes only the entry point: `Execute(Document doc, Func<Element,string> elementRef, Func<RevitLinkInstance,Element,string> linkedElementRef, Action __bimit_charge)`. The CompilerHost dispatches on the number alone: 3 compiles the three-parameter entry, 6 the four-parameter entry, 5 the write entry. Numbers 1, 2 and 4 stay reserved. Next free number is 7.
- The policy a connection uses follows the negotiated version, decided by the trusted Bridge adapter, never by the caller: protocol 29 to 31 connections run policy 3, protocol 32 connections run policy 6. An older Server therefore keeps `policy_version: 3`, the same entry shape and the same published output schema.
- Write policy **5** and the frozen B2 context (`selectedElements`, `activeView`) are unchanged. The generated-write entry does not receive `linkedElementRef`.
- Production `tools/list` stays 26. No tool is added. Assistant admission of `revit_ui_interact` accepts the second argument shape and nothing else, and the Assistant guidance explains the linked list.

## C2 preparation (not implemented here)

Generated write that acts on a linked selection is a separate step. That step is [ADR-0033](ADR-0033-linked-execution-context-for-generated-write.md), accepted on 2026-12-08. This section records the constraint C1 set. To keep the B2 invariants (frozen at preview, revalidated at apply, never recaptured), C2 should:

- add a **separate** native input `linkedSelection` carrying `RevitLinkInstance` and `Element` pairs. Host `selectedElements` stays host-only and untouched. A linked selection is never merged into it and never silently dropped: while C2 is absent the existing LIMIT-1 guard keeps refusing a preview when the selection holds linked content;
- freeze, per pair, an identity snapshot: host `document_id`, link instance `UniqueId`, link source fingerprint (section 1), linked element `UniqueId`, and the link instance transform. The intent fingerprint covers all of it, so a changed link, moved instance or replaced source changes the fingerprint;
- revalidate at apply with the section 2 rule and the saved transform. A mismatch refuses the apply and mutates nothing. Apply never recaptures the live selection;
- keep the linked document read-only. Mutation stays in the host document. A write that needs a linked geometry reference is a separate decision (non-goal here);
- take a new write policy number (next free is 7 after this ADR) and a new protocol version.

## Consequences

Positive:

- Linked analysis and selection work for external MCP clients and the BIM-IT Assistant on one identity model, with two instances of one link kept apart.
- The Revit crash path is closed by construction (ownership proof before any `Reference`), covered by automated tests, and documented.
- Legacy clients keep their payloads, schemas and policy numbers.

Negative or open:

- Handles are process-lifetime. After a Revit restart, a stored linked ref is `link_not_found`. The agent re-reads. A persisted handle scheme is not designed.
- A link reloaded unchanged keeps its fingerprint, so old refs keep working. A link saved elsewhere and reloaded does not (`link_source_changed`). Unload, reload and replace are validated only in a disposable model (see the validation record).
- Linked faces, edges, nested links and linked types are classified and refused, not selectable. Live selection of a linked face was not verified: the Product Owner accepted it out of C1 scope.
- `SetReferences` for a mixed selection is verified by a live test on Revit 2026.5 only. Revit 2025 and 2027 builds compile but are not run.

### Validation status (2026-12-07)

Whole-element linked select and read were validated live. Read policy 6 live execution, the Assistant with linked selections, and link unload, reload and replacement were not validated and are deferred. A generated-C# execution blocker is recorded in [CAP_0022_LINKED_SELECTION_VALIDATION.md](../CAP_0022_LINKED_SELECTION_VALIDATION.md): the production compile entry passed the policy number as the compiler timeout. That call is fixed. Live execution after the fix was not run. The Product Owner accepted this ADR on 2026-12-08. The deferred items in this paragraph are unchanged. Read policies 3 and 6 are not live-validated.

## Non-goals

Linked mutation, nested links, linked faces and edges as targets, agents loading, unloading or modifying links, a geometry or clash engine, approval redesign, additional providers, and the generated-write context extension (C2).
