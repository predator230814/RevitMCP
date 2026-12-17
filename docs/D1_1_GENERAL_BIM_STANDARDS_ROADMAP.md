# D.1.1 — General BIM standards roadmap

D.1.1a closes D.1.0 and proposes the slices below for Tech Lead review. The [accepted functional test](CURRENT_STATE.md#d10-closeout-and-first-natural-language-functional-test) shows why parameter identity matters. Two parameters can describe fire rating, and the task context determines what evidence a reviewer needs to choose between them.

## Where knowledge belongs

| Scope | What to keep and where |
| --- | --- |
| Generic BIM knowledge | The public roadmap can describe concepts, methods and synthetic examples, such as distinguishing a level elevation from its coordinate datum. |
| Company standards | The firm owns its naming rules, parameter meanings and exceptions. Future guidance belongs in a private EXTERNAL Skill source loaded through Settings → Skills → Add skills folder. |
| Project-specific observations | Keep model evidence, identifiers and project exceptions in private project records. Record the model state, date, method and review decision there. A project decision applies within its stated scope. |

Reuse the electrical plan's targeted parameter reads, workset inventory and human-readable provenance. Mark a directly evidenced fact `observed`. A proposed interpretation becomes `candidate` when submitted for BIM review. Only an authorized BIM or domain lead can mark it `approved`, recording who approved what and for which scope. A common name or frequently observed value cannot establish approval. [Electrical capture plan](ELECTRICAL_STANDARDS_SKILL_V0_1.md) · [Skill governance](SKILLS.md#knowledge-governance-observed-candidate-approved)

Use existing reads first, then compose them in the workflow. For a required read-only fact still missing, evaluate a bounded CAP-0020 query under its existing policy. Record the gap if the query is unsuitable. A compiled capability requires a separate ADR-0027 item 4 justification. Skills supply guidance only. Standard Packs remain future work. [ADR-0022](adr/ADR-0022-agent-skills-and-knowledge-architecture.md) · [ADR-0027](adr/ADR-0027-layered-revit-capability-admission.md) · [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md)

## Proposed implementation slices

Each row defines a separate reviewable deliverable. Use synthetic cases for public examples and keep any firm or project review evidence private.

| Slice | Depends on | Deliverable and acceptance criteria |
| --- | --- | --- |
| D.1.1b — Project organization | D.1.1a review | Describe how to identify the host, linked disciplines and responsibility for each model. In a host/link example, a reviewer can trace each observation to its owning model and distinguish it from a proposed company rule. |
| D.1.1c — Parameter identity and semantics | b | Compare two fire-rating parameters. Record available identity (built-in ID, shared GUID or document-local definition), category, instance/type source, data type and units where applicable. Explain how a reviewer can choose a parameter for a stated use, or leave precedence unresolved when evidence is insufficient. |
| D.1.1d — Levels and coordinates | b | Document a host/link level comparison with units, elevation datum and link placement. A reviewer can tell whether the elevations share a coordinate frame and identify the missing fact when alignment cannot be assessed. |
| D.1.1e — Native Revit worksets | b | Use `project.user_worksets` v1 through `revit_lookup` and `revit_read`. Show a workshared host inventory and the empty result for a non-workshared host. Record any inferred workset purpose as a candidate. D.1.0 Working Sets hold temporary element identities for an MCP session and document. [ADR-0038](adr/ADR-0038-temporary-working-sets.md) |
| D.1.1f — Naming conventions | b | Describe a naming rule with scope, owner and exceptions. A reviewer can classify a synthetic match, deviation and approved exception, and can flag a recurring prefix for review when no approved rule exists. |
| D.1.1g — Views, templates and filters | c, f | Trace one view to its assigned template and applicable filters, including the parameter identity each example filter uses. Identify a missing assignment or ambiguous rule and show which evidence supports that finding. |
| D.1.1h — Sheet organization | f, g | Relate a sheet's number, title and grouping to its placed views. Given a synthetic sheet set and an approved example rule, a reviewer can identify a misplaced view or numbering discrepancy and cite the applicable rule. |
| D.1.1i — BIM quality control | c–h | Combine the preceding guidance into a read-only review. For each finding, record the applicable rule and scope, observed evidence, and disposition. Demonstrate a confirmed deviation, an approved exception and an inconclusive case with its missing evidence. |

D.1.1a delivers documentation only. Any Skill authoring requires a later slice. The roadmap requires no production code, MCP tool, Bridge protocol change or repeat of live validation.
