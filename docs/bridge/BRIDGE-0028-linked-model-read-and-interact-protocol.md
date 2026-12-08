# BRIDGE-0028: Linked-model read and interaction (protocol 32)

- Status: Accepted with ADR-0032 on 2026-12-08 (PR #148 merged). Read policies 3 and 6 were not live-validated. See [CAP_0022_LINKED_SELECTION_VALIDATION.md](../CAP_0022_LINKED_SELECTION_VALIDATION.md).
- Date: 2026-12-07
- Capabilities: [CAP-0010](../capabilities/CAP-0010-revit-get-selection.md), [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md), [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md)
- Architecture: [ADR-0032](../adr/ADR-0032-linked-model-element-identity-read-and-interaction.md)
- Builds on: [BRIDGE-0027](BRIDGE-0027-ui-interact-protocol.md) (protocol 31)

## Why the protocol changes

[BRIDGE-0001](BRIDGE-0001-handshake-and-version-negotiation.md) requires a new version when a peer needs a guarantee an older peer does not give under the same number. A protocol-31 Addin does not understand `include_linked` on `revit.get_selection`, `linked_element_refs` on `revit.ui_interact`, or read policy 6. Sending those fields to it would be silently ignored or rejected. Protocol 32 is protocol 31 plus those three additions. No RPC is added or removed.

## Versions

| Item | Protocol 31 (BRIDGE-0027) | Protocol 32 (this) |
| --- | --- | --- |
| `revit.get_selection` `include_linked`, result `linked` | absent | present |
| `revit.ui_interact` `linked_element_refs`, linked result counts | absent | present |
| CAP-0020 read policy | 3 | 6 (3 stays for connections negotiated at 29 to 31) |
| CAP-0021 write policy | 5 | 5 |
| Generated-write intent fingerprint schema | 2 | 2 |
| `SupportsLinkedSelection` | none | `{32}` |
| `SupportsUiInteract` | `{31}` | `{31, 32}` |
| `SupportsRunCSharpQuery`, `SupportsGeneratedCSharpWrite`, every older set containing 31 | includes 31 | includes 31, 32 |
| Production `tools/list` | 26 | 26 |

A Server never sends a linked field on a connection that did not negotiate 32: the Bridge client refuses locally with a protocol error. A Server at 32 talking to an Addin at 31 negotiates 31, and the MCP tools refuse the linked inputs with a protocol message.

## Contract changes (all additive)

`revit.get_selection` request: `include_linked` (bool, omitted when not set). Result: `linked` (omitted when `include_linked` was not set) with `selection_kind` (`empty|host|linked|mixed`), `selected_count`, `truncated`, `linked_element_refs` (ADR-0032 references, ordered), `unsupported_count`, `unsupported_reasons` (counts by `subelement`, `link_not_found`, `link_not_loaded`, `element_not_found`, `element_type`, `nested_link`, `reference_unavailable`). `element_refs` and `selected_count` keep host-only meaning.

`revit.ui_interact` request: `linked_element_refs` (omitted when empty). Result: `linked_unique_count`, `linked_selected_count`, `previous_linked_selected_count` (omitted for requests that carry no linked content on older shapes, present on protocol 32). Error code `UI_INTERACTION_TARGETS_UNRESOLVED` gains target reasons: `linked_ref_malformed` (also used for a bare `UniqueId` or an `element_ref` placed in `linked_element_refs`), `linked_ref_in_element_refs`, `link_not_found`, `link_not_loaded`, `link_source_changed`, `linked_element_not_found`, `linked_element_type`, `linked_nested_link`, `linked_reference_unavailable`. Each `details.targets[]` entry names the field (`element_ref` or `linked_element_ref`) and the reason. Nothing is changed when any target is unresolved.

## Read policy 6

Same deny list, bounds and compile rules as policy 3. Only the entry point differs:

```csharp
public static object Execute(
    Document doc,
    Func<Element, string> elementRef,
    Func<RevitLinkInstance, Element, string> linkedElementRef,
    Action __bimit_charge)
```

Selection of the policy is made by the trusted Bridge adapter from the negotiated version. The CompilerHost dispatches on the policy number alone. The Addin rejects a CompilerHost response whose policy number differs from the request, and the kernel rejects an assembly whose entry shape does not match the policy (three parameters for policy 3, four named parameters for policy 6, five for write policy 5). Numbers 1, 2 and 4 stay reserved. Cache keys include the policy number, so policy 3 and 6 never share a compiled artefact.

`policy_version` in a successful `revit_run_csharp_query` result is 3 or 6 as negotiated. Error details accept 3 and 6.

## Compatibility

- Older Servers, Assistants and tests: protocol 29 to 31 payloads and schemas are byte-identical, and they keep read policy 3.
- Older Addins: refuse nothing silently. The client side blocks linked fields locally.
- Write policy 5 and the frozen B2 context do not change.
