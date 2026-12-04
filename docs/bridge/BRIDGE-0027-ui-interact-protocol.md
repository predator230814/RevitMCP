# BRIDGE-0027: Transient Revit UI interaction (protocol 31)

- Status: Accepted with ADR-0031 and CAP-0022 (PR #145, 2026-12-04).
- Date: 2026-12-04
- Capability: [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md)
- Architecture: [ADR-0031](../adr/ADR-0031-transient-revit-ui-interaction.md)
- Builds on: [BRIDGE-0026](BRIDGE-0026-generated-csharp-write-context-protocol.md) (protocol 30)

## Why the protocol changes

[BRIDGE-0001](BRIDGE-0001-handshake-and-version-negotiation.md) requires a new version when a peer needs a guarantee an older peer does not give under the same number. A protocol-30 Addin has no `revit.ui_interact` endpoint. Protocol 31 is protocol 30 plus that RPC. Nothing else changes.

## Versions

| Item | Protocol 30 (BRIDGE-0026) | Protocol 31 (this) |
| --- | --- | --- |
| `revit.ui_interact` | absent | present |
| CAP-0020 read policy | 3 | 3 |
| CAP-0021 write policy | 5 | 5 |
| Generated-write intent fingerprint schema | 2 | 2 |
| `SupportsGeneratedCSharpWrite` | `{30}` | `{30, 31}` |
| `SupportsRunCSharpQuery` | `{29, 30}` | `{29, 30, 31}` |
| `SupportsUiInteract` | — | `{31}` |
| Production `tools/list` | 25 | 26 |

Every other `Supports*` predicate that includes 30 also includes 31. Membership is explicit; no `>=` checks.

## RPC

| Method | Request | Result |
| --- | --- | --- |
| `revit.ui_interact` | `UiInteractRequest { document_id?, action?, element_refs? }` | `UiInteractResult` (CAP-0022) |

Capability errors cross the Bridge as `BridgeError { code, message, details? }` with the CAP-0022 codes. An unexpected exception becomes `EXECUTION_FAILED` with a fixed message.

Gating:

- The Addin adapter refuses `revit.ui_interact` with `BRIDGE_PROTOCOL_INCOMPATIBLE` unless 31 was negotiated, and when the endpoint has no UI-interaction service.
- `NamedPipeBridgeClient.UiInteractAsync` refuses locally unless 31 was negotiated.
- The Server checks `SupportsUiInteract(selected)` after the handshake and returns `BRIDGE_PROTOCOL_INCOMPATIBLE` ("revit_ui_interact requires bridge protocol 31. The connected Revit add-in is older. Nothing was changed.") before any capability call.

## Advertisement

| Host composition | Advertised |
| --- | --- |
| Full prefix + C# query + generated write + UI interaction | `[31, 30, 29, 25, 24, …, 1]` |
| Full prefix + C# query + generated write | `[30, 29, 25, 24, …, 1]` |
| Full prefix + C# query | `[29, 25, 24, …, 1]` |
| Full prefix | `[25, 24, …, 1]` |

A UI-interaction service alone never lifts a host to 31: 31 promises every protocol-30 guarantee. The Server offers `[31, 30, 29, 25, …, 1]`.

## Negotiation matrix

| Server | Addin | Selected | CAP-0020 | CAP-0021 | CAP-0022 |
| --- | --- | --- | --- | --- | --- |
| current `[31, 30, …]` | current `[31, 30, …]` | 31 | available | available (policy 5) | available |
| current | protocol-30 `[30, 29, …]` | 30 | available | available (policy 5) | `BRIDGE_PROTOCOL_INCOMPATIBLE`, no Revit call |
| protocol-30 `[30, 29, …]` | current | 30 | available | available (policy 5) | tool absent on that Server |
| current | protocol-29 | 29 | available | unavailable | incompatible |
| either side offers only unknown `32` | — | none / reject | — | — | — |

## Instance targeting

With no `instance_id`, the Server prefers a ready instance whose advertisement supports 31. If only older add-ins are running, it addresses one of them so the caller gets `BRIDGE_PROTOCOL_INCOMPATIBLE` instead of "no Revit instance". An explicit `instance_id` reaches the handshake as for other capabilities.

## What protocol 31 preserves

Every protocol-30 guarantee by explicit membership: read policy 3, write policy 5, fingerprint schema 2, the frozen ADR-0030 context, MCP request schemas of existing tools, budgets, ceilings, and timeouts. `revit.ui_interact` uses the general capability timeout.
