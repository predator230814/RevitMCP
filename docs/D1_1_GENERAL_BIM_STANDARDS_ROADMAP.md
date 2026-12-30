# D.1.1 — General BIM standards roadmap

D.1.1a records the [D.1.0 closeout](CURRENT_STATE.md#d10-closeout-and-first-natural-language-functional-test). The linked-wall selection succeeded, but the later discovery of a second fire-rating parameter left its business meaning unresolved. That is a useful starting point for D.1.1. Capture knowledge when a workflow needs a decision, review it, then reuse it in the next task.

## D.1.1 — Common BIM knowledge

Company knowledge Skills hold firm-owned rules, nomenclature and scoped exceptions in the existing private EXTERNAL Skill source. Reusable workflow Skills describe how to inspect inputs, consult the applicable knowledge, prepare a proposal and verify the outcome. For example, the steps for numbering sheets can be shared across disciplines while the numbering convention comes from the firm's knowledge Skill. Both use the existing Skill mechanism. Standard Packs remain future work. [Skill architecture](adr/ADR-0022-agent-skills-and-knowledge-architecture.md)

Public documentation may describe generic BIM concepts and synthetic examples. Company standards, nomenclature documents and model evidence stay outside the public repository. Record project-specific facts privately with their model state, date and method as `observed`. Record an interpreted rule as `candidate`. Only an authorized BIM or discipline lead can mark it `approved` and identify the reviewer and scope. Project exceptions retain their project scope. [Knowledge governance](SKILLS.md#knowledge-governance-observed-candidate-approved)

| Proposed slice | Dependency | Acceptance criterion |
| --- | --- | --- |
| D.1.1b — Resolve one question from a workflow | D.1.1a and existing private evidence | Starting with the fire-rating ambiguity, trace each available definition to its model, identity, instance/type source and intended use. A BIM lead can approve a scoped interpretation or record the open question. Selection alone establishes no precedence. |
| D.1.1c — Reuse the reviewed knowledge in electrical planning | A concrete electrical task and the relevant entries from D.1.1b | Prepare one read-only plan for an electrical view or sheet. Identify the host and links, consult the applicable rules, and flag missing facts. A reviewer can trace each proposed choice to an approved rule or an explicit assumption. |

Extend the common library as these tasks encounter questions about project organization, levels and coordinate frames, naming, views, templates, filters or sheet organization. For native Revit worksets, consult the host inventory in `project.user_worksets` v1. D.1.0 Working Sets serve a separate purpose as temporary element collections. Apply BIM quality control within each task by comparing the proposed result with its scoped rules and recording deviations, exceptions and gaps. [Working Sets architecture](adr/ADR-0038-temporary-working-sets.md)

## From knowledge capture to an electrical pilot

| Stage | Starting point | First usable outcome |
| --- | --- | --- |
| D.1.2 — Discipline knowledge libraries | Start the electrical pilot with the common entries it needs and the existing electrical v0.1 capture and human-review method. | A discipline lead can trace and review the families, parameter meanings and conventions needed for one electrical deliverable. Extend the same method to plumbing, heating/cooling, fire protection and ventilation as tasks arise, then to structural and integrated automation. [Electrical capture plan](ELECTRICAL_STANDARDS_SKILL_V0_1.md) |
| D.1.3 — Intelligent project setup | One electrical deliverable with sufficient reviewed common and electrical knowledge. Other libraries can develop independently. | Prepare a setup proposal for one level and view. Account for levels and coordinates, views, templates, phases, view ranges and crop configuration. After any approved changes, verify the resulting view against the proposal. |
| D.1.4 — Intelligent sheet planning and creation | A usable view from D.1.3, an applicable numbering rule and a private reference sheet. | Plan one sheet, check the proposed number for conflicts, and propose viewport placement from the reference sheet. After approved creation and placement, verify the sheet number, placed view and position. This completes one electrical path from knowledge capture to a checked sheet. |

For every stage, start with existing primitives and compose them in the workflow. Evaluate CAP-0020 only for a required read-only fact that composition cannot supply and that fits its bounded policy. Record unsupported steps as gaps. A compiled capability requires separate ADR-0027 item 4 justification. Any model change requires the existing controlled-write path with preview, trusted Revit-local approval, apply and verification. Neither kind of Skill grants write authority. [Capability admission](adr/ADR-0027-layered-revit-capability-admission.md) · [Bounded reads](capabilities/CAP-0020-bounded-generated-csharp-read.md) · [Controlled writes](adr/ADR-0008-controlled-write-safety-model.md)

D.1.1a is documentation only. Skill authoring and pilot execution belong to later slices.

## Batch production

The product goal is a reviewed batch of coordinated views and sheets. The [15.2 pilot](workspace/PRODUCTION_PLANNER.md) starts with a read-only inventory, row-level matches and a revisioned draft. The stages below are future work. Each starts with a small scratch-project acceptance case. Use approved private knowledge Skills for naming, sheet organization, template choices, level conventions and exceptions. Record unverified choices as assumptions.

| Stage | Outcome to verify |
| --- | --- |
| Batch view planning and creation | Resolve view families, levels, disciplines, parent and dependent views. Separate reuse from creation. Check conflicts across the batch and the current model. Return each resulting view identity to its source row. |
| Scope boxes and view ranges | Resolve or propose scope boxes, extents, orientation and crop constraints. Check top, cut, bottom and depth planes, offsets, units and level references. Flag unsupported combinations before review. |
| Templates and graphics | Compare intended assignments with actual template IDs, controlled properties, filters, phase and scale. Identify incompatible views and conflicts between template control and per-view overrides. |
| Sheets and title blocks | Check number availability again, resolve title block types, map sheet and title block instance parameters by identity, validate writable values and measure usable paper bounds. |
| Viewport placement | Check existing placements and reusable views. Measure viewport and label outlines, apply reserved areas, rotation and alignment, then report overlaps and any remaining estimates. |
| Controlled application | Freeze the reviewed revision and document binding. Preview dependencies, proposed changes and failure handling. Require trusted Revit-local approval, stale checks and audited application. Re-read each result by identity, reconcile each source row and report failures before any retry. |

All mutation stages require the controlled application boundary from their first write. Planning a later stage never grants permission to execute an earlier one.
