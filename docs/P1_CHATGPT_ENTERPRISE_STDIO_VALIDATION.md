# ChatGPT Enterprise local STDIO — representative read validation (P1)

- Date: 2026-12-08
- Client: ChatGPT Enterprise, desktop app, configured manually
- Server: `BimIt.Revit.Server.exe` over local STDIO
- Code changes: none
- Result: the client retrieved the active Revit document, the Revit version, the active view, and the selected element
- Activity time reported by ChatGPT: 9 seconds

This is a representative read-only check. It is not a full pass over the production tool list, and it is not a write or approval pass.

## What this record leaves out

No project name, model identifier, view name, element id, or person name is recorded. BIM-IT did not detect the client. The Assistant was not the client for this check. Server, Bridge, and approval behavior were not changed.

## Limits

- One manual session.
- The report confirms those four facts. It does not list every tool the client called.
- Write, approval, and the rest of `tools/list` were not exercised.
- The 9 seconds is the activity time ChatGPT reported. It is not a BIM-IT benchmark.

## Later check

On 2026-12-10 the Product Owner ran the P2B.1 registration check on a disposable `CODEX_HOME`, then removed that variable. The P1 session above is unchanged. Record: [P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md](P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md).
