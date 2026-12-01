# CAP-0021 generated C# write — representative validation

- Status: PASS (spike end-to-end productization evidence; production live gate on renamed surfaces tracked with the PR)
- Date: 2026-12-01
- Capability: [CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md)
- Architecture: [ADR-0029](adr/ADR-0029-controlled-generated-csharp-write-executor.md)
- Bridge: [BRIDGE-0024](bridge/BRIDGE-0024-generated-csharp-write-protocol.md)
- Historical spike notes: `spikes/csharp-write-spike/APPROVE_APPLY_UX_REPORT.md`, `spikes/csharp-write-spike/NOTES.md`

This record uses the final successful linked-wall / fire-rating Assistant run as a **representative** validation of the generic write mechanism. It is not a business specification of CAP-0021. No wall, fire-rating, filter, or template production tool was added.

## Observed final-run facts

Source: local `%LOCALAPPDATA%\RevitMCP\csharp-write-spike-*.log` and Approve→apply UX report captured before spike artifact cleanup.

| Fact | Observed |
| --- | --- |
| Revit build | 2026.5 / build 26.5.0.55 (same identity class as CAP-0020 gates) |
| RevitAPI identity | `RevitAPI` 26.5.0.0 |
| Protocol (spike binaries) | 27-era spike host; production target is protocol **28** |
| Production tools/list | **25** (after productization) |
| Generated-write policy | production `GeneratedCSharpWritePolicyVersion = 1` (spike used experimental 1001) |
| Host model | Active project document with architectural link |
| Linked model | Present; used for wall fire-rating read |
| Natural request | Find linked walls with Protection contre l'incendie = 2h; create host view filter; show red solid fill in plan and cut on compatible view templates; preview before apply |
| Elements found | Linked walls matching exact parameter value `2h` (run-specific; preview details listed matched count) |
| Preview | `status=Ready`; inner commit then TransactionGroup rollback |
| Direct impact (preview capture) | `added=1` (filter), `modified=992` DocumentChanged / `updaterModified=931`; applied surface reported **1 filter** and **45** view templates |
| Exclusions | Templates not graphics-admissible / link display not hosting host filters (reported in details, not primary summary) |
| Inner commit | `TransactionCommitted` then `TransactionGroupRolledBack` |
| Rollback | PASS (`status=Ready`, host left without persistent preview mutation) |
| Approval | Revit-local Approve |
| Apply | `approve_apply committed transaction=BIM-IT Generated C# Action` with `apply_ms=7496` on final run (`sha=245bfa77…`) |
| Linked model | Unchanged |
| Undo | PASS — one Revit Undo restores prior state |
| Timings | Final apply ~7.5 s wall-clock; Analyse BIM-IT corrected to wall-clock compile+preview (not entry-only) |

## Checks

| Check | Result |
| --- | --- |
| Natural Assistant request | PASS |
| Generated C# write (no métier tool) | PASS |
| Human-readable preview card | PASS |
| Rollback after preview | PASS |
| Approve → exact auto-apply | PASS |
| Final state verified | PASS |
| Linked model unchanged | PASS |
| One Undo | PASS |
| Undo restores prior state | PASS |

## Limitations

- Spike logs still name `revit_preview_csharp_write_spike`; production renames to `revit_preview_csharp_write` / `revit_apply_csharp_write`.
- Autonomous unapproved write mode is not validated and not authorized.
- Stronger OS/process sandboxing is not claimed.
- Transient linked-element selection / dashboard interactions remain out of scope.
- Broader Revit-version write policy support beyond the validated `RevitAPI` 26.5.0.0 class remains open.
