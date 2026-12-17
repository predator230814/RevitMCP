# CAP-0022: `revit_ui_interact`

- Status: Accepted. Accepted by the Product Owner and Tech Lead on 2026-12-04 with the implementation PR #145.
- Operation class: Transient human interaction ([ADR-0009](../adr/ADR-0009-agent-human-interaction-and-trusted-approval-boundary.md)). Not a read, not a write.
- Date: 2026-12-04
- Live validation: 2026-12-04 on Revit 2026 (26.5.10.38), priority rows PASS: [CAP_0022_UI_INTERACT_VALIDATION.md](../CAP_0022_UI_INTERACT_VALIDATION.md)
- Architecture: [ADR-0031](../adr/ADR-0031-transient-revit-ui-interaction.md)
- Bridge: [BRIDGE-0027](../bridge/BRIDGE-0027-ui-interact-protocol.md) (protocol 31), [BRIDGE-0028](../bridge/BRIDGE-0028-linked-model-read-and-interact-protocol.md) (protocol 32, linked elements)
- Linked elements: [ADR-0032](../adr/ADR-0032-linked-model-element-identity-read-and-interaction.md) (Accepted on 2026-12-08, PR #148). Faces, nested links, and link unload, reload and replacement stay deferred.
- Identity: [ADR-0006](../adr/ADR-0006-document-and-element-reference-identity.md) `document_id` and `element_ref`
- Related: [CAP-0010](CAP-0010-revit-get-selection.md) (selection read), [CAP-0021](CAP-0021-controlled-generated-csharp-write.md) with [ADR-0030](../adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md) (`selectedElements` frozen at preview)

## Purpose

Let an agent show a person the elements an analysis found, inside Revit, without changing the model:

```text
find elements (any revit_* read)       -> element_refs + document_id
revit_ui_interact action=select        -> those elements become the Revit selection
revit_ui_interact action=focus         -> the active view zooms to them (on request)
revit_preview_csharp_write             -> CAP-0021 acts on selectedElements, normal approval
```

One generic, vendor-neutral tool. No business-specific selection tools.

## Operations

| `action` | Effect | `element_refs` | `document_id` |
| --- | --- | --- | --- |
| `select` | Replaces the Revit selection with exactly the referenced elements | required, 1..2000 | required: the document the refs came from |
| `clear_selection` | Empties the Revit selection | must be absent | optional active-document guard |
| `focus` | Zooms the **active view** to the referenced elements that it shows. Does not change the selection. Never opens or switches views | required, 1..2000 | required |

`instance_id` follows the usual addressing rules.

Not in scope: temporary hide/isolate, `PickObject`, `PostCommand`, linked faces and edges, element-type selection, view switching, raw `UIApplication`/`UIDocument` access from generated C#.

## Linked elements (protocol 32, ADR-0032)

`select` also accepts `linked_element_refs`: whole elements of a loaded Revit link, as returned by `revit_get_selection` with `include_linked`, or by `linkedElementRef` in generated C# read policy 6. They are a separate list. A host `element_ref` is never accepted there, and a linked reference is never accepted in `element_refs` (`linked_ref_in_element_refs`). A bare linked `UniqueId` is malformed.

- A call carries either list or both (a mixed selection). `select` needs at least one target in total, and 2000 is the combined bound (counted before duplicate removal, never truncated).
- `clear_selection` rejects both lists. `focus` rejects `linked_element_refs`: focus stays host-only and active-view-only.
- Every host and linked target is resolved before the selection changes (all-or-nothing). A linked reference resolves only for the active host document, an existing link instance, a loaded link whose source is unchanged since the reference was issued, and a whole element that is in that instance's linked document. Reasons: `linked_ref_malformed`, `linked_ref_in_element_refs`, `link_not_found`, `link_not_loaded`, `link_source_changed`, `linked_element_not_found`, `linked_element_type`, `linked_nested_link`, `linked_reference_unavailable`. `details.targets[]` entries name the field (`element_ref` or `linked_element_ref`) and the reason. The link instance is never substituted for an unresolved element.
- Execution: `Selection.SetReferences` with host elements as whole references and linked elements as link references created only after the ownership proof above. Revit 2026.5 terminates the process when a link reference names an element that is not in the instance's document, so no unproved reference is ever built (see the probe record).
- Verification: the selection is read back with `Selection.GetReferences()` and compared by reference (host ids and linked refs). A mismatch restores the previous selection (ids and references) and fails with `UI_INTERACTION_UNVERIFIED`. `previous_selection_restored` is true only when the restoration was itself read back and matches. An unverifiable restoration is never claimed.
- Result: `linked_unique_count`, `linked_selected_count` and `previous_linked_selected_count` are added. `selected_count` and `previous_selected_count` keep counting host elements. `select` replaces the whole selection: a host-only select also drops a linked selection, and `clear_selection` reports the linked selection it cleared.
- Selecting a linked element is transient interaction like any other: no transaction, no Undo entry, and no change to the link or the host model.

## Request

```json
{
  "instance_id": "optional",
  "document_id": "string|null",
  "action": "select | clear_selection | focus",
  "element_refs": ["opaque ADR-0006 element_ref", "..."]
}
```

The MCP input schema is closed (`additionalProperties: false`). `element_refs` has `minItems` 1, `maxItems` 2000, and each item `minLength` 1, `maxLength` 256.

## Validation and resolution (all-or-nothing)

Before anything changes, in this order:

1. Shape: known action; `clear_selection` without refs; `select`/`focus` with `document_id` and at least one ref; each ref non-empty and at most 256 characters. Failure: `INVALID_UI_INTERACTION`.
2. Bound: more than 2000 refs (counted before duplicate removal) → `UI_INTERACTION_TOO_MANY_TARGETS` with `details.requested_count` and `details.max_element_refs`. The request is never truncated. The Server returns this before strict schema validation so the caller gets the counts.
3. Document: `document_id` must equal the active document's ADR-0006 id. Otherwise `DOCUMENT_CONTEXT_CHANGED`. A reference is never rebound to another document.
4. Duplicates collapse (ordinal) and are counted.
5. Every unique ref must resolve to a selectable host element of the active document. Each unresolved ref gets a reason:
   - `not_found`: stale, deleted, never existed, or from another document;
   - `linked_element`: an element of a loaded Revit link named as a host `element_ref` (use `linked_element_refs`, protocol 32);
   - `element_type`: an `ElementType` (Revit accepts one into the selection, so the capability refuses it explicitly).

   Any unresolved ref → `UI_INTERACTION_TARGETS_UNRESOLVED` with `details.requested_unique_count`, `unresolved_count`, `reasons` (reason → count), `targets` (first 50 `{element_ref, reason}`), `targets_truncated`. Nothing changes: there is never a partial selection.

## Execution

Inside one EXEC-0001 Revit execution (the dispatcher), on the active `UIDocument`:

- `select`: `Selection.SetElementIds(resolved ids)`, then the selection is **read back**. If the read-back set differs from the requested set, the previous selection is restored and the call fails with `UI_INTERACTION_UNVERIFIED` (`details.expected_selected_count`, `observed_selected_count`, `previous_selection_restored`). Success is never claimed because an API call returned.
- `clear_selection`: `SetElementIds([])`, read back, must be empty.
- `focus`: the active view must be a graphical, non-template view (floor/ceiling/structural/area plan, elevation, section, detail, 3D, drafting, legend, sheet); otherwise `UI_INTERACTION_VIEW_UNSUPPORTED`. A target counts as shown only if it passes `FilteredElementCollector(document, activeView.Id)` with `ElementIdSetFilter` **and** is not hidden in the view (element or category), has view geometry, and intersects the crop box when the view's crop is active (the collector alone includes elements outside the crop region). The zoom is `ZoomAndCenterRectangle` on the **active `UIView`** over the shown targets, so Revit never searches other views or opens one (`UIDocument.ShowElements` is not used). The result is read back with `GetZoomCorners()`: `focused_count` is the number of targets whose box centre is inside the viewport after the zoom. If shown targets exist but none is observed in the viewport, the call fails with `UI_INTERACTION_UNVERIFIED` and claims no focus. If the active view changed, the call fails with `UI_INTERACTION_UNVERIFIED`.
- Restoration is verified. The previous selection is captured as ids and as references; a selection with linked-model or subelement references is restored with `SetReferences`. After a restoration the selection is read back; `previous_selection_restored` is true only when it matches. During focus, a selection Revit changed that cannot be verified as restored fails the call with `UI_INTERACTION_UNVERIFIED` and `details.previous_selection_restored: false`.

No transaction, sub-transaction or transaction group is opened. No controlled-write intent is created. No approval is requested.

## Result

```json
{
  "context": { "instance_id": "...", "document_id": "..." },
  "action": "select",
  "outcome": "selected",
  "requested_count": 3,
  "unique_count": 2,
  "duplicate_count": 1,
  "previous_selected_count": 5,
  "selected_count": 2,
  "document_changed": false
}
```

| Field | Meaning |
| --- | --- |
| `outcome` | `selected`, `cleared`, `focused` (all shown), `partially_focused`, `not_visible_in_active_view` |
| `requested_count` / `unique_count` / `duplicate_count` | As received, after de-duplication, and the difference |
| `previous_selected_count` | Selection size before the call (CAP-0010 resolution) |
| `selected_count` | Selection size read back after the call |
| `focused_count`, `not_visible_count`, `active_view_ref` | `focus` only (omitted otherwise). `focused_count` is observed inside the viewport after the zoom; `not_visible_count` is the unique targets not observed there (hidden, cropped out, not drawn, or outside the viewport) |
| `document_changed` | True if any `DocumentChanged` event was observed during the call. Expected false: selection and zoom raise none. Reported, not assumed |

## Errors

| Code | When |
| --- | --- |
| `INVALID_UI_INTERACTION` | Shape |
| `UI_INTERACTION_TOO_MANY_TARGETS` | More than 2000 refs |
| `DOCUMENT_CONTEXT_CHANGED` | `document_id` is not the active document |
| `UI_INTERACTION_TARGETS_UNRESOLVED` | Any ref does not resolve (with reasons) |
| `UI_INTERACTION_UNVERIFIED` | Read-back mismatch; the active view changed during focus; shown targets not observed in the viewport; a changed selection that could not be verified as restored |
| `UI_INTERACTION_VIEW_UNSUPPORTED` | `focus` in a schedule, browser, template, or no active view |
| `NO_ACTIVE_DOCUMENT` | No active document |
| `BRIDGE_PROTOCOL_INCOMPATIBLE` | The Revit add-in does not negotiate protocol 31, or `linked_element_refs` is sent without protocol 32 |
| `EXECUTION_TIMEOUT`, `EXECUTION_FAILED`, `INSTANCE_UNAVAILABLE` | As for other capabilities |

## Bound

2000 element_refs per call. Rationale: `ReadResultBudget.MaxCharacters` is 120,000; an ADR-0006 `element_ref` is about 45 characters (about 48 in JSON), so one bounded analysis result carries at most about 2,500 refs. 2000 refs is about 96,000 characters of request, inside one result budget with room for the rest of the call. Live probe on Revit 2026: `SetElementIds` with 2000 ids completes and reads back exactly. Larger sets: narrow the analysis or select in Revit directly.

## MCP annotations

`readOnlyHint: false` (the Revit UI state changes), `destructiveHint: false` (nothing persisted, no Undo entry), `idempotentHint: true` (the same request leaves the same selection), `openWorldHint: false` (local Revit session only). The description states that the call opens no transaction, adds no Undo entry, is not saved, approves nothing, and must not be described as selecting every match when the analysis was truncated.

## Interaction with CAP-0021

ADR-0030 freezes `selectedElements` at preview. `revit_ui_interact` may change the live selection at any time, including between preview and apply; apply still uses the frozen identities, never the live selection. The intended workflow is: select, then preview. A selection made after a preview does not redirect that preview.

## BIM-IT Assistant

The Assistant admits this tool through a dedicated policy (ADR-0031), not the read policy (which requires `readOnlyHint: true`) and not the write facade. The model sees `action`, `element_refs`, and, on protocol 32 servers, `linked_element_refs` (select only; the facade refuses it for `focus` and `clear_selection` before any call, and the admission accepts exactly the two- or three-argument shape and nothing else). BIM-IT injects `instance_id`, and for `select`/`focus` the `document_id` the conversation's document-bound reads came from, not the document active now, but only while exactly one document has been read. After reads in two documents (UniqueIds are not guaranteed unique across documents or copies of a project) `select` and `focus` fail with `source_document_ambiguous` before any Revit call; the person starts a new chat in the document they want. `clear_selection` carries no references and uses the active document read fresh. A model-supplied `instance_id` or `document_id` is refused.

## Acceptance criteria

- Replace and clear selection with read-back counts; duplicates counted; stale, foreign-document, linked and type refs refused with reasons and no change.
- Requests above 2000 refused whole with counts.
- No transaction, no Undo entry, no intent; `document_changed` false in live runs.
- Focus zooms only within the active view; elements it does not show are counted, not searched for.
- Older Bridge peers get `BRIDGE_PROTOCOL_INCOMPATIBLE` before any Revit call.
- External MCP client and BIM-IT Assistant both work; select-then-preview gives CAP-0021 the selected elements with normal approval.

## Known limitations and outstanding findings

- Focus was live-validated on a ceiling plan only. Not run live: 3D, section, elevation, sheet; a view whose aspect ratio differs strongly from the zoom rectangle; selection restoration with a linked-model or subelement selection (automated fake-host tests only).
- Linked select (ADR-0032) was live-validated on Revit 2026.5 for one whole linked wall, two instances of one link (identical `UniqueId`, different handles, each alone and both), a mixed host and linked select with exact read-back, duplicates, and five refused inputs that left the selection unchanged (see [CAP_0022_LINKED_SELECTION_VALIDATION.md](../CAP_0022_LINKED_SELECTION_VALIDATION.md)). Not validated: faces, edges and subelements (out of scope, classified and refused by automated tests), nested links, and link unload, reload or replacement (targeted final validation in a disposable model only).
- In Revit 2026 the view-scoped collector already leaves out cropped-out and hidden elements. The Addin's crop-box and `IsHidden` checks are defence in depth; the host-side predicates are verified live only through that behaviour.
- The source-document guard is conversation-level and conservative: after reads in two documents, select and focus are unavailable until a new chat. It was covered by automated tests, not exercised through the live Assistant after the Tech Lead review. A per-result reference registry is deferred until it is justified.
- Linked children, element types, temporary hide/isolate, and focus that opens another view remain out of scope.
- The Tech Lead's review findings (source-document provenance; cropped-out and hidden focus targets; unverified restoration) are resolved in this PR. Anything not listed above is not a known open finding.

## Deferred

Linked faces and edges, nested links, temporary hide/isolate, focus that opens another view, selection of element types.

## D.1.0b.3 selection by working set

Protocol 36 admits an existing lease and its document-bound set inside the dispatched interaction. The registry supplies a detached membership snapshot without renewal. CAP-0022 selects 1–2,000 combined host and linked members using its existing exact read-back and restoration rules. The result reports counts and omits member identities, including on resolution errors. See the [MCP contract and live procedure](../D1_0B3_WORKING_SET_SELECTION.md).
