# BRIDGE-0026: Generated C# write with trusted execution context (protocol 30)

- Status: Implemented in PR #143. Protocol 30 is the current transport for CAP-0021. Live validation run 2026-12-03, priority rows PASS: [CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md](../CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md).
- Date: 2026-12-03 (renumbered from the draft BRIDGE-0025 / protocol 29 after PR #144 took those numbers)
- Capability: [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md)
- Architecture: [ADR-0030](../adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md), extending [ADR-0029](../adr/ADR-0029-controlled-generated-csharp-write-executor.md)
- Builds on: [BRIDGE-0025](BRIDGE-0025-csharp-policy-v3-protocol.md) (protocol 29: read policy 3, write policy 4, reviewed RevitAPI 26.5.0.0 and 26.5.10.0)

## Why the protocol changes

[BRIDGE-0001](BRIDGE-0001-handshake-and-version-negotiation.md) requires a new protocol version when a peer needs a guarantee that an older peer does not provide under the same number.

Protocol 29 guarantees write policy 4: entry `doc, elementRef`, `doc.ActiveView` allowed in write source. Protocol 30 guarantees write policy 5: entry `doc, elementRef, selectedElements, activeView`, the context captured at preview and bound to approval, and `doc.ActiveView` rejected in write source. A source written for one does not compile under the other. The new contract is therefore never advertised under 29.

Read policy 3 is the same on 29 and 30. CAP-0020 stays available on both.

## Versions

| Item | Protocol 29 (BRIDGE-0025) | Protocol 30 (this) |
| --- | --- | --- |
| CAP-0020 read policy | 3 | 3 (unchanged) |
| CAP-0021 write policy | 4 | **5** |
| Write entry | `doc, elementRef, charge` | `doc, elementRef, selectedElements, activeView, charge` |
| Generated-write intent fingerprint schema | 1 | 2 (adds the context digest) |
| `SupportsGeneratedCSharpWrite` | `{29}` | `{30}` |
| `SupportsRunCSharpQuery` | `{29}` | `{29, 30}` |
| Reviewed RevitAPI | 26.5.0.0, 26.5.10.0 | unchanged |
| Production `tools/list` | 25 | 25 |

Policy numbers 1, 2, and 4 are reserved and never reused (`CompilerProtocol.ReservedPolicyVersions`). The CompilerHost dispatches on the number alone: 5 compiles with the write wrapper and write policy; every other number takes the read path, which accepts only 3. A historical request (1, 2, or 4) returns `invalid_request`, and the Addin rejects any CompilerHost response whose policy number differs from its request. The Addin kernel checks the exact entry shape (read: 3 parameters; write: 5 parameters named `selectedElements` and `activeView`) and rejects a crossed assembly before invocation.

## RPC

Method names and request payloads are unchanged:

| Method | Role |
| --- | --- |
| `revit.preview_csharp_write` | Capture context, compile, policy, preview execute, rollback, intent |
| `revit.apply_csharp_write` | Apply the exact approved intent against the frozen context |

`PreviewGeneratedCSharpWriteResult` adds two optional fields, written only when present: `selected_count` and `active_view_ref` (ADR-0006 `element_ref`). `policy_version` reports 5. New error codes: `CSHARP_WRITE_CONTEXT_UNAVAILABLE` (preview status `context_unavailable`, not repairable) and `CSHARP_WRITE_CONTEXT_STALE` (apply).

## Membership and advertisement

- Every `Supports*` predicate that includes 29 also includes 30.
- `SupportsGeneratedCSharpWrite` is true only for `{30}`. `SupportsRunCSharpQuery` is `{29, 30}`.
- Numeric `version >= N` checks are not used.

| Host composition | Advertised |
| --- | --- |
| Full prefix + C# query + generated write | `[30, 29, 25, 24, …, 1]` |
| Full prefix + C# query, no write service | `[29, 25, 24, …, 1]` |
| Full prefix, no C# | `[25, 24, …, 1]` |

Protocols 26, 27, and 28 stay unadvertised. The Server offers `[30, 29, 25, …, 1]`.

## Negotiation matrix

| Server | Addin | Selected | CAP-0020 | CAP-0021 |
| --- | --- | --- | --- | --- |
| current `[30, 29, 25, …]` | current `[30, 29, 25, …]` | 30 | available (policy 3) | available with context (policy 5) |
| current | protocol-29 `[29, 25, …]` | 29 | available (policy 3) | unavailable before execution |
| protocol-29 `[29, 25, …]` | current | 29 | available (policy 3) | refused by the current Addin's Bridge gate (`SupportsGeneratedCSharpWrite(29)` is false) |
| current | historical 28, 27, or 26 | 25 | unavailable | unavailable |
| historical 28, 27, or 26 | current | 25 | unavailable | unavailable |
| either side offers only unknown `31` | — | none / reject | — | — |

No pair runs generated C# under a different policy. When 30 is not selected, the current Server returns `BRIDGE_PROTOCOL_INCOMPATIBLE` with "The generated C# write requires bridge protocol 30." before any preview or apply call.

## What protocol 30 preserves

Every protocol-29 capability except the write-policy-4 runtime contract, by explicit membership, including CAP-0020 read policy 3, the `ParameterUtils.Download*` denials, and the reviewed RevitAPI identities. MCP request schemas, enablement, budgets, ceilings, and timeouts are unchanged.
