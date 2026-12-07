# Linked-model read and interaction validation (Block C1)

- Date: 2026-12-07
- PR: #148 (draft, not merged)
- Architecture: [ADR-0032](adr/ADR-0032-linked-model-element-identity-read-and-interaction.md), [BRIDGE-0028](bridge/BRIDGE-0028-linked-model-read-and-interact-protocol.md)
- Capabilities: [CAP-0010](capabilities/CAP-0010-revit-get-selection.md), [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md), [CAP-0022](capabilities/CAP-0022-revit-ui-interact.md)
- API evidence: [LINKED_MODEL_REVIT_API_PROBES.md](LINKED_MODEL_REVIT_API_PROBES.md)
- Revit: 2026.5 (26.5.10.38), a detached MEP-host model with two instances of one architecture link (identical linked `UniqueId` values).
- Method: our own MCP Server driven over stdio by `tools/validation/RevitMCP.McpCall` (a development harness, not product code and not shipped). pyRevit was used only as a development-time API probe, never at runtime. BIM-IT Assistant validation is listed under "Not yet validated".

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

The Add-in builds for Revit 2025, 2026 and 2027 with 0 errors. GitHub CI at `885a6f0` was green (5/5).

## Known local test issue: CompilerHost process tests

On the Product Owner's machine, one or two `BimIt.Revit.Compiler.Tests` cases that start the packaged `BimIt.Revit.CompilerHost.exe` intermittently time out or return an unexpected metadata message. Observed: `CompilerPolicyNumberCompatibilityTests.Addin_rejects_a_compiler_host_that_answers_with_a_historical_policy` (a "compiler host timed out" message instead of a metadata mismatch), `CompilerHostSliceTests.Supported_identity_reaches_the_client` and `Success_metadata_is_verified`. A different case fails on each run, they fail the same way on the committed baseline `921685c` with this slice's changes stashed, and a clean re-run passes (170 of 170, then 174 of 174). They are process start-up timing under load (the host has 5 s budgets in those cases), not a policy defect. No test was weakened, skipped or changed for this. GitHub CI is green. If it recurs, run the Compiler suite alone before concluding anything.

## Not yet validated (planned, one test at a time with the Product Owner)

- Read policy 6 live: `revit_run_csharp_query` on a protocol 32 connection calling `linkedElementRef` for a linked wall in both link instances, then selecting the returned refs with `revit_ui_interact`.
- Room and structural-element cases, and representative MEP coordination workflows.
- The BIM-IT Assistant: linked selection analysis then select, mixed select, the refusal reasons shown to the person.
- Link unload, reload and replacement: targeted final validation in a disposable detached model only, with explicit Product Owner approval at that time. Never a repeat of the `SetReferences` wrong-document crash.

## Limitations

- Faces, edges and subelements of linked elements, and nested links, are outside C1. They are classified and refused by automated tests and the probe evidence. Live selection of a linked face was not verified (Product Owner decision 2026-12-07).
- Handles live for the Add-in process. After a Revit restart, a stored linked reference is `link_not_found`.
- Mixed `SetReferences` was verified live on Revit 2026.5 only. Revit 2025 and 2027 builds compile and are covered by automated tests, not run.
- A linked-only `select` result reports `linked_unique_count` but not the number of linked references requested, so a duplicate in the linked list is visible only as a smaller count.
