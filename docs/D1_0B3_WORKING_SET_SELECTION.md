# Select by Working Set

Protocol 36 adds `revit.select_working_set` and preserves protocol 35. The MCP tool `revit_select_working_set` takes required strings `document_id` and `set_id`, with optional `instance_id`. Extra properties are rejected. Its annotations are readOnly=false, destructive=false, idempotent=true and openWorld=false.

The server forwards its existing lease for the target instance. In the EXEC-0001 callback the Addin reads a copy of the owned set under the registry lock and checks the exact stored document. Drop or release before lookup prevents admission. Once admitted the interaction may finish with that snapshot. Selection leaves membership and expiry untouched. CAP-0022 checks the active document, resolves every member, replaces the entire selection, verifies exact host and linked identities and attempts verified restoration on mismatch. Empty or oversized sets fail before selection changes. Assistant supplies the instance and single conversation-bound document. Only the set ID is model-facing.

## Deterministic Revit 2026.5 procedure

Use a saved disposable host with one host element and two distinct instances of the same loaded link. Start after Dave authorizes Revit. Keep all project identifiers local.

1. Verify handshake 36, the 29-tool list and the four select annotations. Record native IsModified and the exact original selection, including linked references. Start from a saved clean document.
2. Using one client, capture a mixed set containing the chosen host and the same linked wall from each of the two instances. Require one host and two linked members. Record the three expected identities locally before selection.
3. Select the set. Require outcome selected, selected_count 1, linked_selected_count 2 and document_changed false. Independently read the selection with linked references enabled and compare the complete identity sets including each instance. Repeat select and verify the same three identities. Check native IsModified.
4. Capture an empty set and select it. Require INVALID_UI_INTERACTION and the same three identities. Drop the mixed set, then select its old ID. Require WORKING_SET_NOT_FOUND and the same selection. Inspect both errors for absence of member identities.
5. In one Assistant conversation establish the document with a selection read, capture one host element, then invoke select by set. Verify the actual tool call, its read-back count and the selected element independently. Restore the initial selection, verify it and record the final native IsModified. Drop remaining test sets.

## Revit 2026.5 live record

Dave validated build `9ea7c6b` on the saved disposable host. The bridge handshake selected 36. The MCP server advertised 29 tools and all four select annotations matched the contract above.

| Check | Observed result |
| --- | --- |
| Native baseline | pyRevit recorded `(False, 0, 0)` for `(Document.IsModified, selected ID count, selected reference count)`. |
| First and repeated select | One client selected the same three-member set twice. Each call returned `selected`, one host, two linked and `document_changed=false`. After each call, pyRevit independently matched the conduit and both (link instance, wall) identity pairs to the targets recorded before capture. Each native tuple was `(True, True, 1, 2, False)` for host match, linked match, host count, linked count and modification state. |
| Empty and dropped sets | The empty set returned `INVALID_UI_INTERACTION`. Selecting the dropped mixed set returned `WORKING_SET_NOT_FOUND`. The full MCP selection matched after each refusal. The subsequent native tuple was again `(True, True, 1, 2, False)`. |
| Combined limit | A set of 2,001 existing host elements returned `UI_INTERACTION_TOO_MANY_TARGETS`. The MCP selection still matched the complete mixed selection and `is_modified` was false. |
| Assistant and restoration | In a new conversation the panel read the selection, captured one conduit, called `revit_select_working_set` and dropped the set. It reported `selected`, one host, zero linked and `document_changed=false`. On the original document pyRevit verified the exact conduit and restored the original empty selection. The final tuple was `(True, False, 0, 0, False)` for conduit match, modification state before restoration, restored ID and reference counts, and final modification state. |
| Error response inspection | A separate empty-set and dropped-ID probe checked both error payloads for the fixture identities and linked handles. Neither payload contained them. MCP confirmed the restored empty selection after each call and a clean document at the end. |
