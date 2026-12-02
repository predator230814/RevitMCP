# CAP-0021 generated C# write — representative validation

- Representative spike end-to-end evidence: **PASS**
- Production protocol-28 / renamed-surface live gate: **PASS** for tools/list 25, `revit_preview_csharp_write`, rollback, Approve, exact apply, host-impact verification, an unchanged linked model, and one Revit Undo. The Undo evidence is the production gate below, not only the historical spike.
- Date: 2026-12-01
- Capability: [CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md)
- Architecture: [ADR-0029](adr/ADR-0029-controlled-generated-csharp-write-executor.md)
- Bridge: [BRIDGE-0024](bridge/BRIDGE-0024-generated-csharp-write-protocol.md)
- Historical spike notes: `spikes/csharp-write-spike/APPROVE_APPLY_UX_REPORT.md`, `spikes/csharp-write-spike/NOTES.md`

This record uses the final successful linked-wall / fire-rating Assistant run as **representative spike evidence** of the generic write mechanism. It is not a business specification of CAP-0021. No wall, fire-rating, filter, or template production tool was added. The production live gate is recorded separately below and does not rewrite these spike facts.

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

These checks belong to the historical spike run above. They are not the production gate.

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

## Production protocol-28 live gate

Executed 2026-12-01 on the rebuilt Release add-in with `csharp_write_enabled: true`. The same natural request was used. The first preview was rejected before Revit because the generated source was 8208 characters and the shared source ceiling was then 8000. That ceiling is historical for this gate. Read source stays 8_000. Generated-write source is now 32_000, with `CSHARP_WRITE_SOURCE_TOO_LARGE` when it is exceeded. The apply below is the first production apply. One Undo of that apply was not part of it. The production Undo gate that follows was run on the Release binaries after the source split.

| Check | Result |
| --- | --- |
| tools/list | PASS — 25 tools, including `revit_preview_csharp_write` and `revit_apply_csharp_write` |
| Tool used | PASS — `revit_preview_csharp_write`, no spike suffix. Turn log: four preview calls, then phase `closed` |
| Protocol | PASS — the write service rejects a handshake below 28, and preview plus apply reached Revit |
| Human preview | PASS — 1 view filter to create, 45 view templates to modify, approval required |
| Rollback | PASS — `status=Ready`, `TransactionGroupRolledBack`, `hostUnchanged=True`, `otherDocumentEvents=0` |
| Approve → exact auto-apply | PASS |
| Transaction | PASS — `BIM-IT Generated C# Action`, `Committed`, `verified=true`, `apply_ms=7148`, sha `d75ce0d1…` |
| Linked model | PASS — apply card reported the linked model unchanged |
| One Undo | PASS — production Undo gate below, not this first apply |

## Production Undo gate

Executed 2026-12-01 on the current Release add-in (Revit 2026.5, build `26.5.0.55`, registration `bridge_protocol_version` 28, add-in `1.0.0.0`). `csharp_write_enabled` was true for the gate and was restored to false afterward. The same generated source was replayed through `revit_preview_csharp_write`. No new discovery turn. Host document `525413_E_EG_DAVE.OTIS`, with loaded links left unmodified.

| Check | Result |
| --- | --- |
| tools/list | PASS — 25 tools, including `revit_preview_csharp_write` |
| Protocol | PASS — registration protocol 28; preview and apply reached Revit |
| Preview | PASS — `rolled_back=true`, `transaction_status=RolledBack`, `hostUnchanged=True`, `otherDocumentEvents=0`; 6554 linked walls inspected, 18 matched; 1 filter and 45 templates proposed |
| Approve → exact auto-apply | PASS — preview sha `56ba50bd…` is the applied sha |
| Transaction | PASS — `BIM-IT Generated C# Action`, `Committed`, `verified=true`, `apply_ms=8010` |
| Applied state | PASS — host filter present, filter count 95, 45 admissible templates carried it |
| Linked model | PASS — 11 loaded links, none modified |
| One Undo | PASS — one Revit Undo restored the pre-apply fingerprint `71e44875c5723baf913e8e837ec3e6d18d5734bb0aea77cb088d89653fea11c9`, filter count 94, fire filter absent, host not modified, links still unmodified |

## Limitations

- Spike logs still name `revit_preview_csharp_write_spike`; production renames to `revit_preview_csharp_write` / `revit_apply_csharp_write`.
- Autonomous unapproved write mode is not validated and not authorized.
- Stronger OS/process sandboxing is not claimed.
- Transient linked-element selection / dashboard interactions remain out of scope.
- Broader Revit-version write policy support beyond the validated `RevitAPI` 26.5.0.0 class remains open.
