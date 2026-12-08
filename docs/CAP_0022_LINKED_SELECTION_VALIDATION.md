# Linked-model read and interaction validation (Block C1)

- Date: 2026-12-07
- PR: #148 (merged to `main` on 2026-12-08)
- Architecture: [ADR-0032](adr/ADR-0032-linked-model-element-identity-read-and-interaction.md) (Accepted on 2026-12-08; the deferred items in this record remain open), [BRIDGE-0028](bridge/BRIDGE-0028-linked-model-read-and-interact-protocol.md)
- Capabilities: [CAP-0010](capabilities/CAP-0010-revit-get-selection.md), [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md), [CAP-0022](capabilities/CAP-0022-revit-ui-interact.md)
- API evidence: [LINKED_MODEL_REVIT_API_PROBES.md](LINKED_MODEL_REVIT_API_PROBES.md)
- Revit: 2026.5 (26.5.10.38), a detached MEP-host model with two instances of one architecture link (identical linked `UniqueId` values).
- Method: our own MCP Server driven over stdio by `tools/validation/RevitMCP.McpCall` (a development harness, not product code and not shipped). pyRevit was used only as a development-time API probe, never at runtime.
- Status at finalization (2026-12-07): the selection validation below is complete and passed. Live execution of generated C# (read policy 3 and policy 6) was **not** validated; see "Blocker". Remaining live checks are deferred by Product Owner decision.
- Later note (2026-12-08, PR #149): CompilerHost did run from Revit under write policy 7. That does not validate read policy 3 or 6. See "Later CompilerHost evidence". PR #148 is merged. This note still does not validate those read policies.

This record is updated as the validation progresses. Rows marked PASS describe what was observed in the session; raw tool output for cases 1 to 9 is in the Block C1 agent transcript, not reproduced here. Nothing here is a claim beyond them.

## Live results: whole-element linked selection

| # | Case | Observed | Result |
| --- | --- | --- | --- |
| 1 | One whole linked wall selected by the person; `revit_get_selection` with `include_linked` | `selected_count` 0, `element_refs` empty, `linked.selection_kind` `linked`, one `le1.…` ref | PASS |
| 2 | Same wall in both link instances | two refs with the same linked `UniqueId` and different handles (`471f…`, `f93e…`) | PASS |
| 3 | Mixed host and linked selection read | `selection_kind` `mixed`, host element in `element_refs`, linked refs separate | PASS |
| 4 | `clear_selection`, then `select` with `linked_element_refs` of test 1 | cleared (`previous_linked_selected_count` 1); selected (`linked_selected_count` 1, `selected_count` 0); read-back returns the same ref; Product Owner confirmed the wall highlighted | PASS |
| 5 | Refused inputs: bare `UniqueId`; made-up handle; linked ref in `element_refs`; `focus` with linked refs; one good plus one bad linked ref | `linked_ref_malformed`; `link_not_found`; `linked_ref_in_element_refs`; `INVALID_UI_INTERACTION`; `link_not_found` with nothing changed. A read afterwards still returned the original linked wall | PASS |
| 6 | Instance B alone, then A alone, then both with a duplicate (`B, A, B`) | each highlighted only its own instance (Product Owner confirmed visually for B and A); both together with a duplicate: read-back returns both refs, once each | PASS |
| 7 | Mixed select: one host electrical element plus linked walls in one call | host and linked references stayed in separate lists with their original refs, read-back `mixed`; a legacy `revit_get_selection` (no flag) returned the host element only and no `linked` field | PASS |
| 8 | Legacy host-only `select` with the protocol-31 argument shape | host element selected and the linked selection dropped; Product Owner confirmed only the host element highlighted | PASS |
| 9 | Undo list after the whole selection series | Product Owner: no new Undo entries | PASS |

## Automated evidence at the time of writing

Commit `885a6f0` (CAP-0022 linked select) and `11c9aad` (read policy 6). Debug, `DOTNET_ROLL_FORWARD=Major`, Add-in tests with `-p:RevitVersion=2026`:

| Suite | Passed | Failed |
| --- | --- | --- |
| Contracts | 609 | 0 |
| Bridge | 283 | 0 |
| Compiler | 174 | 0 |
| Add-in | 1122 | 0 |
| Server | 731 | 0 |
| Assistant | 401 | 0 |

The Add-in builds for Revit 2025, 2026 and 2027 with 0 errors. GitHub CI at `885a6f0` was green (5/5). After the compile-entry fix, the Compiler suite is 176 (the two `ReadPolicyCompilationEntryTests` cases) and the Add-in suite is 1122, both with no failures.

## Known local test issue: CompilerHost process tests

On the Product Owner's machine, one or two `BimIt.Revit.Compiler.Tests` cases that start the packaged `BimIt.Revit.CompilerHost.exe` intermittently time out or return an unexpected metadata message. Observed: `CompilerPolicyNumberCompatibilityTests.Addin_rejects_a_compiler_host_that_answers_with_a_historical_policy` (a "compiler host timed out" message instead of a metadata mismatch), `CompilerHostSliceTests.Supported_identity_reaches_the_client` and `Success_metadata_is_verified`. A different case fails on each run, they fail the same way on the committed baseline `921685c` with this slice's changes stashed, and a clean re-run passes (170 of 170, then 174 of 174). They are process start-up timing under load (the host has 5 s budgets in those cases), not a policy defect. No test was weakened, skipped or changed for this. GitHub CI is green. If it recurs, run the Compiler suite alone before concluding anything.

## Blocker: live generated C# execution (policy 3 and policy 6) did not run

**Not validated. No successful live execution of generated C# was obtained in this block, under either read policy. The call-site defect below was identified afterwards by review. That read-entry fix has not been run in Revit, so this record does not claim live execution of read policy 3 or 6.** A later CompilerHost run under write policy 7 is recorded in "Later CompilerHost evidence" and is not that proof.

Observed on 2026-12-07 with the Release build of this branch (HEAD `411bd4c`) and Revit 2026.5 (26.5.10.38), the add-in registered at protocol 32:

- Every `revit_run_csharp_query` call, including the trivial source `return 1;`, returned `CSHARP_QUERY_COMPILER_FAILED` after 200 to 560 ms, with an empty `source_sha256` in the error details. The same happened through our MCP Server (negotiated protocol 32) and through a typed Bridge client that advertised only protocol 31.
- The error details carried `policy_version` 6 on protocol 32 connections and 3 on the connection pinned to protocol 31. That value is the policy the service was asked for. It is **not** evidence that the compiler ran that policy, and it is **not** a validation of policy 3 or 6 execution.
- **Identified defect (Tech Lead review of `6a3dd98`).** `CSharpQueryCompilationService.Compile(string, int)` passed `readPolicyVersion` as the fourth argument of an overload whose fourth argument is `timeoutMilliseconds`, and that overload always compiles policy 3. A protocol 32 call therefore gave the compiler host a 6 ms timeout and a policy 3 request; a protocol 31 call gave it 3 ms and policy 3. The empty `source_sha256` is what that client returns when the host produces no accepted response. The call now uses the five-argument overload with `timeoutMilliseconds: CompilerProtocol.TimeoutMilliseconds` (30 s) and `readPolicyVersion:` set to the requested policy. `ReadPolicyCompilationEntryTests` covers that production entry for policy 3 and policy 6. Live execution after this fix was not run.
- Outside Revit, the packaged `BimIt.Revit.CompilerHost.exe` from the `411bd4c` build compiled `return 1;` successfully (outcome `success`) under both policy 3 and policy 6, against this machine's `RevitAPI.dll` 26.5.10.0, on .NET 10 and on .NET 8.0.34. That did not exercise the Add-in call site above.
- Windows Code Integrity (audit mode) logged `Revit.exe` creating the host process image. No enforced block, Defender or ASR event was found. The comparison against the PR #147 baseline was not run; the Product Owner stopped live testing before Revit was restarted with it. The defect is in this branch's call site, which did not exist on that baseline.

Automated coverage of policy 6 is unaffected: Compiler tests compile and execute policy 6 sources against the test stub (including `linkedElementRef` and `elementRef` ownership), Addin tests cover the kernel, helper and per-protocol policy selection, Bridge tests cover protocol 32 to policy 6 and 31 to policy 3, and Server tests cover the schema.

Environment after the investigation (verified): the dev add-in manifest was restored to its original path, the baseline worktree was removed, the packaged host is the original (SHA-256 `291A5B26081C29FCD83645D1E5B5C6E8DDEC5B07E4D1A0FD60DC591DD6D5E402`, equal to the build output), and no shim, renamed host or diagnostic tool remains. No Defender, Fortinet, EDR or security setting, and no process privilege, was changed.

## Later CompilerHost evidence (2026-12-08, PR #149)

This CompilerHost run is the C2 write-policy-7 session on PR #149. It does not reopen the blocker above, and it does not validate read policy 3 or 6.

On Revit 2026.5 build 26.5.10.38, the C2 Release add-in (protocol 33, write policy 7, commit `ee5437c` on PR #149) called the packaged CompilerHost from the add-in three times. Each `revit_preview_csharp_write` returned `status` `previewed`, `policy_version` 7, `revit_api` `RevitAPI` `26.5.10.0`, and a non-empty `source_sha256`, then rolled the preview transaction back. The Product Owner approved each card, and one Undo after each apply restored the host model. The record is `docs/CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md` on PR #149.

That session did not call `revit_run_csharp_query`. It does not show that read policy 3 or read policy 6 compiled or executed in Revit. The read-entry timeout fix on this branch (`a3590b7`) was not exercised live. `linkedElementRef` and the host-bound `elementRef` stay automated-test evidence only.

## Deferred (Product Owner decision 2026-12-07)

These were not run and are not claimed:

- Read policy 6 live: `linkedElementRef` for a linked wall in both link instances and the round trip into `revit_ui_interact` `linked_element_refs`; `elementRef` returning `element-ref-foreign-document` for a linked element; protocol 31 with a policy 3 source returning `policy_version` 3.
- Room and structural-element cases, and representative MEP coordination workflows.
- The BIM-IT Assistant with linked selections.
- Link unload, reload and replacement, including confirming that an old reference is refused before `SetReferences` when the linked source changes. Automated resolver tests cover `link_not_loaded` and `link_source_changed`; no live proof exists. Any future run is a disposable detached model with explicit approval, never a repeat of the `SetReferences` wrong-document crash.

## Limitations

- Faces, edges and subelements of linked elements, and nested links, are outside C1. They are classified and refused by automated tests and the probe evidence. Live selection of a linked face was not verified (Product Owner decision 2026-12-07).
- Handles live for the Add-in process. After a Revit restart, a stored linked reference is `link_not_found`.
- Because live generated C# did not run in this block, `linkedElementRef` and the host-bound `elementRef` are verified by automated tests only. Policy 3 and policy 6 must not be described as live-validated. The later C2 CompilerHost runs were write policy 7 only.
- Mixed `SetReferences` was verified live on Revit 2026.5 only. Revit 2025 and 2027 builds compile and are covered by automated tests, not run.
- A linked-only `select` result reports `linked_unique_count` but not the number of linked references requested, so a duplicate in the linked list is visible only as a smaller count.
