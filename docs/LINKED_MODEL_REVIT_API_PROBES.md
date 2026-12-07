# Linked model selection: Revit API probes (Block C1)

- Date: 2026-12-06
- Revit: 2026, build 26.5.10.38 (French UI), detached workshared host with 12 loaded top-level links, two instances of one architectural link
- Purpose: evidence for ADR-0032 (linked-element identity, linked READ and INTERACT)
- Instrument: the pyRevit MCP, as a **development-time probing and independent validation tool only**. RevitMCP has no runtime dependency on pyRevit. Final capability validation uses the BIM-IT MCP Server and the BIM-IT Assistant.
- Not a merge verdict. Unload, reload and replacement probes are not recorded here yet (see "Not yet probed").

## Fixture

| Fact | Value |
| --- | --- |
| Loaded top-level link instances | 12 |
| Instances of the same link type | 2 (architecture, 6,222 walls, 478 rooms) |
| Transforms of those two instances | instance 1 at the origin, instance 2 translated by about (347.8, 8.8, 0) ft, both without rotation |
| Link documents that contain nested link instances | all 12 (3 to 12 each) |

## Observed behavior

| # | Probe | Observed | Consequence |
| --- | --- | --- | --- |
| 1 | `RevitLinkInstance.GetLinkDocument()` called twice | A new .NET wrapper each call (`is` false). `Document.Equals` is true and `GetHashCode` is identical. | A linked document cannot be tracked by object identity. |
| 2 | Two instances of the same link type | `Document.Equals` true, same hash, same `CreationGUID`, same `VersionGUID`, same `NumberOfSaves`. The same wall has the **same UniqueId** through both instances. | A linked element is identified by the link **instance** plus the element. A bare linked UniqueId is ambiguous. |
| 3 | `Document.CreationGUID` across files | Not unique. Two different link files share one value, and so do two other files. | `CreationGUID` and the UniqueId episode prefix are not source identity. |
| 4 | `Document.GetDocumentVersion(linkDocument)` | `VersionGUID` and `NumberOfSaves` available for every loaded link. | Source fingerprint without a file path. A replaced or newly saved file changes it. |
| 5 | `new Reference(linkedElement).CreateLinkReference(instance)` | Reference with `ElementId` = link instance, `LinkedElementId` = linked element, type `REFERENCE_TYPE_NONE`. `CreateReferenceInLink()` round-trips to the linked element. Both succeed without validating that the element belongs to that instance's document. | Whole linked elements are selectable by `SetReferences`. Ownership must be checked by product code. |
| 6 | Selection of one linked wall: `GetElementIds()` / `GetReferences()` | `GetElementIds()` is **empty**. `GetReferences()` has the one linked reference. | `GetElementIds()` does not contain linked children. Linked selection must be read through `GetReferences()`. |
| 7 | Mixed host element and linked wall | `GetElementIds()` holds only the host element. `GetReferences()` holds both. | The legacy host-only count and refs stay correct for a mixed selection. |
| 8 | The same wall through two instances | Two distinct references (different `ElementId`). | Instances stay distinct. |
| 9 | The same reference twice | One reference after read-back. | Duplicates collapse, as for host ids. |
| 10 | Linked face and linked edge | `REFERENCE_TYPE_SURFACE` and `REFERENCE_TYPE_LINEAR`, same `ElementId` and `LinkedElementId` as the whole element. A whole wall and its face coexist as two references. Neither appears in `GetElementIds()`. | A subelement must be classified by `ElementReferenceType`, counted as unsupported, and never merged into the whole element. |
| 11 | Link instance selected by `SetElementIds` | In `GetElementIds()`; reference has `LinkedElementId` -1. | A selected link instance is a host element. |
| 12 | Linked room, linked structural wall (second link) | Selected and read back as whole linked references. | Rooms and other disciplines work like walls. |
| 13 | A linked **element type** reference | Accepted by `SetReferences` and read back. | Types must be refused by product code, as for host refs. |
| 14 | Scale: 100, 500, 1,000, 2,000 valid linked references | All set and read back exactly. 2,000 in 0.28 s. | The Revit side imposes no practical limit below 2,000. |
| 15 | `ConvertToStableRepresentation(hostDocument)` | `<instance UniqueId>:0:RVTLINK/<link type UniqueId>:<numeric linked ElementId>`, with `:<n>:SURFACE` or `:LINEAR` for subelements. | Usable only as a read-back signature, never as a transport value. |
| 16 | Restoring the original (empty) selection | Read back empty by ids and references. | Reference-based restoration is observable. |

## Fault: `SetReferences` with a reference that does not belong to its link instance

A link reference built for an element of one linked document against an instance of a **different** linked document (`CreateLinkReference` succeeds) crashes Revit natively inside `Selection.SetReferences`. Reproduced twice (the first run was a combined probe that also included stale references and a 1,500-reference selection; the second run isolated this case with progress markers written before each call).

- Progress markers of the isolating run: `CreateLinkReference` returned; `SetReferences` began; nothing after it.
- Revit journal ends with `DBG_WARN: No element!` in `SymbolHelper.cpp`, no clean shutdown. A Windows error-reporting dump of the Revit process was written.
- Not attributed: stale and missing-element references, which were not run in isolation (stopped by decision).

**Rule for product code.** Create a `Reference` only from a live resolved element, and only after proving that element belongs to that link instance's currently loaded document. Never build a reference from agent text with `ParseFromStableRepresentation`. Resolve every target before the first `SetReferences` call.

## Not yet probed

- Link unload, reload and replacement (`GetLinkDocument()` after each, `Document` equality and `VersionGUID` before and after, behavior of an old handle). These change the state of the host document and need explicit Product Owner approval in a disposable detached model.
- Behavior of `GetReferences()` for a selection made by clicking a linked element in the Revit UI (expected to match probe 6).
- Selecting an element that is itself a nested link instance inside a link.
