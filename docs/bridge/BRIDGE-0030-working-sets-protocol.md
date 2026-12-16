# BRIDGE-0030: Working-set capture protocol

- Status: Implemented in D.1.0b.1. Pending Tech Lead review. Live Revit was not run.
- Date: 2026-12-15
- Decision: [ADR-0038](../adr/ADR-0038-temporary-working-sets.md)

Protocol 34 is protocol 33 plus three RPCs: `revit.open_working_set_session`, `revit.capture_working_set`, and `revit.release_working_sets`. All three are refused below 34 with `BRIDGE_PROTOCOL_INCOMPATIBLE` before compile and before any registry mutation. Support is an explicit version list. Unknown protocol 35 is rejected. Protocol 34 is not released. The open RPC is an internal bridge adjustment. Its result is not an MCP result.

Every capability that protocol 33 offered stays on 34, including `revit.run_csharp_query` at read policy 6 and `revit.preview_csharp_write` / `revit.apply_csharp_write` at write policy 7. Read policy 8 is only the capture RPC. `CompilerProtocol.IsReadPolicy` stays 3 or 6.

A full host advertises `[34, 33, 32, 31, 30, 29, 25, ..., 1]` only when the working-set service is composed with the complete protocol-33 prefix. A complete protocol-33 host without that service keeps advertising `[33, 32, 31, 30, 29, 25, ..., 1]`.

The capture request carries `session_token`. The MCP Server sets it from the lease the Addin issued for that Revit instance through `revit.open_working_set_session`. It is not an MCP argument. The handshake does not carry `working_set_epoch`. One server process holds a separate lease for each Revit instance. Release drops every set for that token and that server does not open the same lease again. A lease left idle for 30 minutes, with no live set, no reserved suspension, and no in-flight capture, is reclaimed. The old token is not reissued. A later open on a server that did not release the lease receives a new empty lease. Cancelled document close reserves the capacity of each still-valid suspended set and restores those sets. The MCP tool is `revit_capture_working_set` ([SERVER-0017](../server/SERVER-0017-stdio-capture-working-set-tool.md)).
