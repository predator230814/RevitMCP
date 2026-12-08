# BRIDGE-0029: Generated C# write with linked execution context (protocol 33)

- Status: Proposed with ADR-0033 (Block C2, draft PR #149, stacked on PR #148). Implemented on this branch. Three representative scenarios were live-validated on 2026-12-08; the rest of the ADR-0033 checklist is deferred. See [CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md).
- Date: 2026-12-07
- Capability: [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md)
- Architecture: [ADR-0033](../adr/ADR-0033-linked-execution-context-for-generated-write.md), extending [ADR-0030](../adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md) with the identity rules of [ADR-0032](../adr/ADR-0032-linked-model-element-identity-read-and-interaction.md)
- Builds on: [BRIDGE-0028](BRIDGE-0028-linked-model-read-and-interact-protocol.md) (protocol 32)

## Why the protocol changes

[BRIDGE-0001](BRIDGE-0001-handshake-and-version-negotiation.md) requires a new version when a peer needs a guarantee an older peer does not give under the same number. Protocols 30 to 32 promise write policy 5: a five-parameter entry, linked selections refused at preview, and fingerprint schema 2. Protocol 33 promises write policy 7: the `linkedSelection` entry parameter, linked whole elements frozen and revalidated, fingerprint schema 3, and two more denials. A preview's meaning differs between the two for the same selection, so policy 7 is never offered under 30, 31 or 32.

Protocol 33 is protocol 32 plus write policy 7. No RPC is added or removed. Method names and request payloads are unchanged.

## Versions

| Item | Protocol 32 (BRIDGE-0028) | Protocol 33 (this) |
| --- | --- | --- |
| CAP-0021 write policy | 5 | **7** |
| Write entry | `doc, elementRef, selectedElements, activeView, charge` | `doc, elementRef, selectedElements, activeView, linkedSelection, charge` |
| Context digest / intent fingerprint schema | 1 / 2 | 2 / 3 |
| CAP-0020 read policy | 6 | 6 (unchanged) |
| `SupportsGeneratedCSharpWrite` | `{30, 31, 32}` | **`{33}`** |
| `SupportsLinkedSelection` | `{32}` | `{32, 33}` |
| `SupportsUiInteract` | `{31, 32}` | `{31, 32, 33}` |
| `SupportsRunCSharpQuery` and every other set containing 32 | includes 32 | includes 32, 33 |
| `ReadPolicyFor(33)` | — | 6 |
| Production `tools/list` | 26 | 26 |

Policy numbers 1, 2, 4 and 5 are reserved (`CompilerProtocol.ReservedPolicyVersions`). The CompilerHost dispatches on the number alone: 7 uses the write wrapper and write policy 7, 6 the linked read wrapper, and 3 the read wrapper. Every other number, including 5, is `invalid_request`. The Addin rejects a CompilerHost response whose policy number differs from its request. The kernel accepts a policy 7 assembly only with six parameters, the third to fifth named `selectedElements`, `activeView` and `linkedSelection`, and the fifth typed `IReadOnlyList<ValueTuple<RevitLinkInstance, Element>>`. A crossed assembly is rejected before invocation. Cache keys include the policy number, so 5 and 7 never share an artefact.

## RPC changes (additive)

`revit.preview_csharp_write` result (`PreviewGeneratedCSharpWriteResult`):

- `policy_version` is 7.
- `linked_selected_count` (integer ≥ 0): number of linked pairs frozen as `linkedSelection`. Present on every protocol-33 preview that captured a context, 0 for a host-only or empty selection. Never written on 32 or below.
- `context_unsupported_reasons` (object, reason → count ≥ 1): present only with status `context_unavailable` caused by the selection. Keys are `subelement`, `link_not_found`, `link_not_loaded`, `element_not_found`, `element_type`, `nested_link`, `reference_unavailable` (BRIDGE-0028 names), plus `transform_unavailable` and `selection_inconsistent`. A missing or template active view keeps the B2 failure without this object.
- `selected_count` and `active_view_ref` keep the B2 meaning (host only).

`revit.apply_csharp_write`: a `CSHARP_WRITE_CONTEXT_STALE` failure carries `details.reason`, one of `document_mismatch`, `active_view_not_found`, `host_element_not_found` (B2 cases), `link_not_found`, `link_not_loaded`, `link_source_changed`, `link_transform_changed`, `linked_element_not_found`, `linked_element_type`, `linked_nested_link`. The first failing context check wins, in the ADR-0033 section 4 order. A general `CSHARP_WRITE_STALE` document-generation rejection may occur before that resolution and does not carry `details.reason`. No identity, path or transform value is returned.

No linked identity is accepted from the caller. The Server never sends linked context, and `linkedSelection` is captured by the Addin only.

The MCP output schemas of `revit_preview_csharp_write` and `revit_apply_csharp_write` are open objects, so the new fields need no schema version. MCP request schemas are unchanged.

## Membership and advertisement

- Every `Supports*` predicate that includes 32 also includes 33, except `SupportsGeneratedCSharpWrite`, which is `{33}` only.
- Numeric `version >= N` checks are not used.
- 33 is advertised only when the host has the full prefix and the CAP-0020, CAP-0021 and CAP-0022 services (the composition that advertises 32 today).

| Host composition | Advertised | Generated write |
| --- | --- | --- |
| Full prefix + C# query + generated write + UI interaction | `[33, 32, 31, 30, 29, 25, …, 1]` | on 33 |
| Full prefix + C# query + generated write, no UI interaction | `[30, 29, 25, …, 1]` (unchanged) | none |
| Full prefix + C# query, no write | `[29, 25, …, 1]` | none |
| Full prefix, no C# | `[25, 24, …, 1]` | none |

The second row loses generated write. That composition is not a production host. Advertising 30 there is still truthful for READ.

## Negotiation matrix

"C2" is a binary of this protocol, "C1" a protocol-32 binary (PR #148), "main" a protocol-31 binary.

| Server | Addin | Selected | CAP-0020 | Linked read / select | CAP-0021 |
| --- | --- | --- | --- | --- | --- |
| C2 | C2 | 33 | policy 6 | yes | policy 7 with linked context |
| C2 | C1 | 32 | policy 6 | yes | refused by the Server before preview |
| C1 | C2 | 32 | policy 6 | yes | refused by the C2 Addin Bridge gate (`SupportsGeneratedCSharpWrite(32)` is false) |
| C2 | main | 31 | policy 3 | no | refused by the Server |
| main | C2 | 31 | policy 3 | no | refused by the C2 Addin Bridge gate |
| C2 | protocol 30 | 30 | policy 3 | no | refused by the Server |
| C2 | protocol 29 | 29 | policy 3 | no | refused by the Server |
| either side offers only unknown `34` | — | none / reject | — | — | — |

No pair runs generated C# write under a policy its peer did not negotiate. When 33 is not selected, the C2 Server returns `BRIDGE_PROTOCOL_INCOMPATIBLE` with "The generated C# write requires bridge protocol 33." before any preview or apply call. The C2 Bridge client refuses locally with the same rule.

## What protocol 33 preserves

Every protocol-32 capability except the write-policy-5 runtime contract, by explicit membership: CAP-0020 read policy 6 (and 3 on 29 to 31), C1 linked selection read and select, CAP-0022, reviewed RevitAPI identities, enablement, budgets, ceilings and timeouts.
