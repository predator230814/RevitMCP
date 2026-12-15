# BRIDGE-0030: Working-set capture protocol

- Status: Implemented in D.1.0b.1. Pending Tech Lead review. Live Revit was not run.
- Date: 2026-12-15
- Decision: [ADR-0038](../adr/ADR-0038-temporary-working-sets.md)

Protocol 34 is protocol 33 plus two RPCs: `revit.capture_working_set` and `revit.release_working_sets`. Both are refused below 34 with `BRIDGE_PROTOCOL_INCOMPATIBLE` before compile and before any registry mutation. Support is an explicit version list. Unknown protocol 35 is rejected.

Every capability that protocol 33 offered stays on 34, including `revit.run_csharp_query` at read policy 6 and `revit.preview_csharp_write` / `revit.apply_csharp_write` at write policy 7. Read policy 8 is only the capture RPC. `CompilerProtocol.IsReadPolicy` stays 3 or 6.

A full host advertises `[34, 33, 32, 31, 30, 29, 25, ..., 1]` only when the working-set service is composed with the complete protocol-33 prefix. A complete protocol-33 host without that service keeps advertising `[33, 32, 31, 30, 29, 25, ..., 1]`.

The capture request carries `session_token`. The MCP Server sets it from the token it minted for its own process. It is not an MCP argument. The first eight hex characters are the working-set epoch. Protocol 34 handshakes report that epoch as `working_set_epoch`, read from in-process metadata at handshake time. The epoch is not a field of the instance registration record. A protocol-33 handshake omits it. Release drops every set for that token. When explicit tombstones would exceed 16, the add-in advances the epoch instead of forgetting a released token. The MCP tool is `revit_capture_working_set` ([SERVER-0017](../server/SERVER-0017-stdio-capture-working-set-tool.md)).
