# CAP-0020 / CAP-0021 on RevitAPI 26.5.10.0 — live validation

- Date: 2026-12-03
- Branch: `fix/revit-api-26-5-10-support`, commit `fa44cec` on top of main `6de134d` (plus the test-only commit `a3e31bf`)
- Revit 2026.5, build `26.5.10.38`, `RevitAPI` assembly 26.5.10.0 (file replaced 2026-12-03 09:01)
- Model: detached local copy of a workshared project, disposable
- Deployed (SHA-256, first 16 hex): `BimIt.Revit.Addin.dll` e1531328fc47f25d, `BimIt.Revit.CompilerHost.dll` fe620a2aa6907d6b, `BimIt.Revit.Server.exe` 5b9a7b171f5dfb58
- Client: external MCP stdio client (`tools/validation/RevitMCP.Cap0021UndoGate`, and a scratch copy calling `revit_run_csharp_query`)
- Contract under test is main's: write policy 1, protocol 28 (the B2 context contract of PR #143 is not involved)

Before this change every generated C# call returned `CSHARP_QUERY_API_UNSUPPORTED` on this Revit build.

## Results

| # | Check | Result | Evidence |
| --- | --- | --- | --- |
| 1 | `tools/list` count | PASS | 25 tools |
| 2 | CAP-0020 READ, list 5 levels | PASS | `compile_outcome: success`, `policy_version: 2`, `revit_api.version: 26.5.10.0`, 5 levels returned |
| 3 | CAP-0021 WRITE preview, no-op source | PASS | `status: previewed`, `rolled_back: true`, `revit_api_version: 26.5.10.0` |
| 4 | CAP-0021 WRITE preview, real change (Material comment) | PASS | `modified_count: 4`, rolled back; trace `TransactionCommitted` then `TransactionGroupRolledBack`, `hostUnchanged=True`, `otherDocumentEvents=0` |
| 5 | Policy denial on the real API | PASS | `ParameterUtils.DownloadCompanyName` returns `policy_rejected`, rule `DownloadCompanyName` |
| 6 | Approval card, Reject | PASS | Operator rejected a pending no-op review; the next preview then showed `presentation_status: Started` (earlier one showed `Busy`) |
| 7 | Approve applies the exact preview | PASS | UI: "Modification appliquée", apply 303 ms. Trace `approve_apply committed transaction=BIM-IT Generated C# Action status=Committed verified=true`, `sha=23dfd583…` equals the preview `source_sha256` |
| 8 | Audit | PASS | `Audit/v1/write-20261203-87dd2dcb….jsonl`: `apply_started` (sequence 1) and `apply_completed` (sequence 2), same `attempt_ref` and `intent_fingerprint`, 15:23:44 UTC |
| 9 | Exactly one Undo restores the change | PASS | Operator: a single Ctrl+Z undid the comment (operator-reported, no screenshot) |
| 10 | Replay of the applied intent refused | PASS | External `revit_apply_csharp_write` on the applied intent: `CSHARP_WRITE_ALREADY_APPLIED`, no new change |
| 11 | Compiler test against the installed API | PASS (automated) | `Installed_revit_2026_5_10_api_compiles_read_and_write_and_keeps_the_denials` compiles read and write against `C:\Program Files\Autodesk\Revit 2026\RevitAPI.dll` |

## Notes

- `RevitMCP.Cap0020McpGate` was not used. It requires `capabilities.json` to be absent, and this machine has CAP-0020 enabled.
- The first write preview (a Level comment) changed nothing: Levels have no writable `ALL_MODEL_INSTANCE_COMMENTS`. It was a valid no-op preview, not a failure.
- The API review used the 26.4.10 reference, not 26.5.0.0 (that assembly was overwritten by the update). See CAP-0020 "Supported API identities".

## Re-run after review findings (HEAD fc9c215, 2026-12-03)

Read policy 3, write policy 2, Bridge protocol 29. Revit 2026.5 build `26.5.10.38`, `RevitAPI` 26.5.10.0, detached disposable copy. Deployed SHA-256 (first 16 hex): `BimIt.Revit.Addin.dll` 22520bcd195ef028, `BimIt.Revit.CompilerHost.dll` 459523f9c7d9fbb8, `BimIt.Revit.Server.exe` 8fdd688c015e4b35. The tables above were recorded on `fa44cec` (policy 2 and 1, protocol 28) and are superseded for the contract by this section.

| # | Check | Result | Evidence |
| --- | --- | --- | --- |
| R1 | Registration advertises protocol 29, `tools/list` is 25 | PASS | registration `bridge_protocol_version: 29`; `TOOLS_COUNT=25` |
| R2 | CAP-0020 READ | PASS | `policy_version: 3`, `revit_api.version: 26.5.10.0`, `compile_outcome: success` |
| R3 | CAP-0021 WRITE preview, no-op | PASS | `status: previewed`, `rolled_back: true`, `policy_version: 2`, `revit_api_version: 26.5.10.0` |
| R4 | WRITE, direct `DownloadCompanyName` | PASS (rejected) | `policy_rejected`, `repair_allowed: false`, "ParameterUtils.DownloadCompanyName reaches a cloud service and is outside the generated C# write policy." |
| R5 | WRITE, delegate `Func<…> f = ParameterUtils.DownloadCompanyName` | PASS (rejected) | `policy_rejected`, same message |
| R6 | WRITE, cast of `DownloadParameterOptions` to a delegate | PASS (rejected) | `policy_rejected` |
| R7 | READ, delegate `DownloadCompanyName` | PASS (rejected) | `CSHARP_QUERY_POLICY_REJECTED`, `policy_version: 3`, "outside the read-only query policy" |
| R8 | Approve, one Undo, audit, replay on this contract | NOT RUN | Run on `fa44cec`; only the policy numbers and protocol changed since. The no-op preview of R3 was not approved. |

Automated: 2,923 tests pass, including 41 symbol-based denial tests, mixed-deployment negotiation, and a compile of every `Download*` overload and delegate form against the installed `RevitAPI.dll`.

Cosmetic: the `rule` field of a write violation is truncated to 40 characters ("… reaches a cloud service and"). The `message` field is complete.

## Final mutation cycle (HEAD 3324aa7, 2026-12-03)

Revit 2026.5 build `26.5.10.38`, `RevitAPI` 26.5.10.0, detached disposable copy. Deployed SHA-256 (first 16 hex): `BimIt.Revit.Addin.dll` da35c3e2307a9975, `BimIt.Revit.CompilerHost.dll` 9ee3ce45f2f73afa, `BimIt.Revit.Server.exe` 0b523a49ff51a230. GitHub Actions run 47162782822 on this commit: success.

| # | Check | Result | Evidence |
| --- | --- | --- | --- |
| F1 | Protocol, tool count, policies | PASS | registration `bridge_protocol_version: 29`; `TOOLS_COUNT=25`; READ `policy_version: 3`, `revit_api.version: 26.5.10.0`; WRITE preview `policy_version: 4` |
| F2 | Preview and rollback | PASS | `rolled_back: true`, `transaction_status: RolledBack`, `modified_count: 4`, trace `TransactionCommitted` then `TransactionGroupRolledBack`, `hostUnchanged=True`, `otherDocumentEvents=0` |
| F3 | Approve applies the exact preview | PASS | UI "Modification appliquée", apply 328 ms. Trace `approve_apply committed transaction=BIM-IT Generated C# Action status=Committed verified=true sha=23dfd583…` equals the preview `source_sha256` |
| F4 | Audit | PASS | `Audit/v1/write-20261203-fce3a5bf….jsonl`: `apply_started` (seq 1) and `apply_completed` (seq 2), same `attempt_ref` 715b8d92… and `intent_fingerprint` c9f7d070…, `apply_status: applied`, `transaction_status: committed`, `verification_status: passed`, 17:41:37 UTC |
| F5 | One Undo restores the change | PASS | Operator-reported: a single Ctrl+Z undid the comment (no screenshot) |
| F6 | Replay refused | PASS | External `revit_apply_csharp_write` on the applied intent: `CSHARP_WRITE_ALREADY_APPLIED` |

Observations, not changed here:

- The approval card is rendered in the Assistant dockable panel. A review presented while the panel was never opened left the provider `Busy` and hid later cards. Closing it by switching `csharp_write_enabled` off and on (documented behavior) cleared it. Opening the panel before the first preview avoids it.
- The card text says "Aucun élément créé, modifié ou supprimé" while `modified_count` is 4. Only filters and view templates count as targeted impact; the four modifications are classed as indirect. Existing behavior.
- The GitHub Copilot provider showed "Unavailable" in the panel. It does not affect the external MCP client path used here.
