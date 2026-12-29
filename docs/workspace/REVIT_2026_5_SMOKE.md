# Workspace 15.1 · Revit 2026.5 smoke test

2026-12-29 · PR #169 · `4b695efb4981230c2e57b542bd6a70210aaddb7a`

## Build and live session · PASS

- The Product Owner launched Revit 2026.5 (executable 26.5.10.38). The development manifest was backed up and temporarily pointed at the test build.
- Release builds of the Add-in, Assistant and Server completed with zero warnings or errors. Both IPC binaries matched byte for byte. The eight bundled Assistant UI files matched source.
- Runtime inspection confirmed the Add-in, both IPC assemblies, Assistant, Skills and the Assistant's child Server at `4b695ef`. One Assistant process was running under Revit. The Copilot runtime was active.

## Functional result · PASS

The Product Owner performed the [short scenario](README.md) and confirmed all steps. The supplied live screenshot corroborates the final state. The observations below use the actual edited draft.

| Check | Live observation |
| --- | --- |
| Opening and window behavior | The Assistant card opened Workspace. The operator confirmed resizing, modeless Revit navigation and the window check including the second monitor where available. |
| Graphical edits | Dragging produced overlap feedback. Setting Detail to X 540, Y 60 mm cleared the overlap. The screenshot shows Detail selected, both fields and “No overlaps”. |
| Local command | `Move Plan 20 mm right` returned X 65, Y 50 mm. This temporary deterministic parser moved the current draft. The pre-command coordinates were not captured independently. |
| Actual provider | Asked for both positions and the revision without supplying values, Copilot reported Plan (65, 50) mm, Detail (540, 60) mm and r6. Detail had been edited outside chat. Its coordinates and the revision match the visible properties, header and card. |
| Continuity | The operator confirmed the conversation and draft survived closing and reopening Workspace. |
| Revit | The operator confirmed normal interaction and no model changes. |

The original development manifest was restored and verified byte for byte after the test. The live screenshot stays outside the repository.
