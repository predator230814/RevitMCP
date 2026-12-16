# SERVER-0017: stdio capture working set

- Status: Implemented in D.1.0b.1. Tech Lead review accepted the lease and the delayed-failure correction. Live validation is prepared and was not run.
- Date: 2026-12-15
- Bridge: [BRIDGE-0030](../bridge/BRIDGE-0030-working-sets-protocol.md)

`revit_capture_working_set` stores host and linked identities in the add-in for this server process and document. It leaves the Revit model and the selection unchanged and does not return the member list. The C# body returns a small aggregate.

MCP arguments are `document_id`, `source` (1 to 8,000 characters), optional `source_set_id`, and optional `instance_id`. `session_token` is not an argument. The server asks the Addin for one lease per Revit instance and overwrites the bridge field from that lease. The token stays 64 lowercase hex characters. A lease the server has released is not opened again in that process. A lease the Addin has reclaimed as abandoned is replaced on the next capture by a new empty lease. A late `WORKING_SET_SESSION_ENDED` for an older token does not drop the lease that replaced it. Admission closes when server shutdown starts, including when shutdown is cancelled while it waits for the session lock. An open already in progress does not keep the token it receives after that, and that process opens no further lease. `WORKING_SET_SESSION_ENDED` is an internal bridge code. The tool result uses `WORKING_SET_NOT_FOUND` and the same call does not open a replacement.

Annotations are all explicit and false: `readOnlyHint`, `destructiveHint`, `idempotentHint`, `openWorldHint`. `revit_run_csharp_query` stays read-only. Production `tools/list` is 27. The output `policy_version` is 8. CAP-0020 output still accepts policy 3 or 6 only.

The capture timeout is the existing C# query timeout. Release uses the existing capability timeout. Budgets and the 2,000-reference interact bound are unchanged. Explicit drop, select-by-set, and write-from-set are not this tool.
