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
