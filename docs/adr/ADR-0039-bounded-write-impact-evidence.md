# ADR-0039: Bounded property evidence for generated write previews

- Status: Proposed
- Date: 2026-12-21
- Scope: [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md), extending the preview presentation in [ADR-0029](ADR-0029-controlled-generated-csharp-write-executor.md).

## Context

A modified ID can indicate several things. For example, changing a lamp parameter in a disposable plan changed a tag's depth while its text and in-plane head position matched. Changing a displayed type parameter changed the tag text. A view scale change also notified an element without a category. Category and workset filters would lose legitimate changes. An updater trigger or script description cannot tell the reviewer which property differs.

## Decision

Retain the full host accounting and its gates. After the inner commit, once the event, updater and census IDs have been combined, copy scalar properties of a bounded prefix of modified IDs. After the session returns Ready, re-resolve each candidate in the same host. Require matching UniqueId and runtime class. Compare the restored values (before) to committed preview values (after). The rollback is a conditional baseline. The existing identity census alone cannot prove restoration of every value. Never retain API objects in evidence.

| Evidence | Meaning |
|---|---|
| Measured | At least one paired value differed. Additional unreadable fields still require an incomplete comparison notice. |
| Checked fields match | Only the successfully compared fields matched within tolerance. No conclusion about the entire element. |
| Unknown | Unsupported, absent, failed, unpaired or over budget, with no measured difference. Keep these notifications visible. |

Presentation assigns relevance separately. Keep direct and dependent property differences without attributing intent. For an independent tag, project its model head onto the owner's orthonormal right, up and view direction axes relative to a common model origin. Require the same owner and basis on both sides. Compare right/up separately from depth. Depth alone is technical in that frame, including in a section or rotated view. [Autodesk documents the depth behavior](https://help.autodesk.com/view/RVT/2026/ENU/?guid=4f49d3f3-e5c5-108a-49dd-2a36697bd08e). A basis change gives unknown head coverage. Preserve other readable differences.

### Supported measurements

- Family instances use built-in instance Comments and Mark strings, point location and rotation. Family symbols use Type Mark and name. Compare type references by host ID, with bounded labels for review.
- Views use name, scale, template, detail level, crop activation and visibility, and display style. Tags use text, projected head, leader presence, orphan state, orientation and rotation. Include pinned state on supported objects.
- Text comparison is ordinal and distinguishes null and empty. Integers, flags and references are exact. Coordinates use an absolute tolerance of 1e-8 internal feet per axis and angles use 1e-8 radians. A parameter with unavailable or unexpected storage is a gap.
- This slice cannot establish rendered appearance, geometry equality, changes to arbitrary parameters, leader paths, references, visibility overrides or the cause of a notification. The same symbol name can denote distinct type references.

### Bounds and alternatives

Two runs of nine isolated cases on a small standalone model measured median committed capture, restored capture and comparison times of 2.00, 1.61 and 0.23 ms. Maxima were 4.90, 3.23 and 3.21 ms. The lab included ID census work and five controls. These figures describe the experiment only.

Use at most 32 modified IDs in probe order, 16 fields per ID, 160 UTF-16 code units per string and 32,768 code units of retained identity and value text per side. This caps scalar slots at 512 per side and text payload at 64 KiB per side, excluding object overhead. A 25 ms cooperative budget per side allows headroom for the measured costs and stops additional work between reads. A single native call, allocation or cold JIT can exceed that time. These limits apply exclusively to enrichment. Record remaining notifications as unknown. No geometry extraction, full parameter scan, additional full-document scan or changes to execution budgets.

### Authority and disclosure

Both local WebViews group measurements by category and field. Show a shared pair only when the displayed values match across the group. Summarize repeated tag text differences without a count on the main card. The bounded comparison cannot establish the total affected. Keep each pair and the measured count in details. Built-in fields establish occurrence or type scope. A recognized script parameter description can provide a separately labelled proposal. Free-text claims never determine the scope of host evidence. Retain warnings, creation and deletion counts, additional measured effects and a specific notice when no effect is confirmed. Keep raw groups, coordinates, depth, uncertainties and detailed limits in the disclosure.

Successful local results reuse presentation data from the approved preview without a session reference or decision controls. Only creation and deletion counts are compared at apply, along with the existing foreign-document check. Display preview values as historical measurements. Preserve the original result lines in details and keep the existing lines channel free of measured values. Failure and indeterminate outcomes retain their existing presentation.

Preserve rollback checks, non-host vetoes, [frozen context](ADR-0030-trusted-revit-execution-context-for-generated-write.md), [linked context](ADR-0033-linked-execution-context-for-generated-write.md), generation and API freshness, intent fingerprint, exact-artifact one-use approval and apply verification. Apply still checks host addition and deletion counts and foreign-document events. Preview measurements cannot verify the applied state. No new MCP or Bridge contract.

Measured text uses a dedicated local formatter, independent of the generated proposal filter. Preserve CR, LF and tabs in isolated, wrapping text nodes. Withhold malformed UTF-16, other controls, Unicode format characters and oversized strings. An absent field contributes to incomplete or unknown evidence. A missing reference label is unavailable. Neither case is an empty measured string. For projected tag motion, show the signed direction and distance in millimetres on the card and keep both coordinate pairs in details. No local value or derived displacement enters the summary lines.

## Validation

See the [live acceptance procedure](../CAP_0021_IMPACT_ACCEPTANCE.md). Automated tests cover both local renderers and comparison boundaries. The earlier disposable experiment did not exercise the production approval path.
