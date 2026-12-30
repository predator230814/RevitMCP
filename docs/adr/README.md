# Architecture Decision Records

This directory contains Architecture Decision Records (ADRs) for significant RevitMCP decisions.

ADRs:

- [ADR-0001](ADR-0001-out-of-process-mcp-and-revit-capability-host.md) — out-of-process MCP server and Revit capability host
- [ADR-0002](ADR-0002-named-pipes-json-rpc-local-bridge.md) — Named Pipes and JSON-RPC local bridge
- [ADR-0003](ADR-0003-revit-instance-registration-discovery-and-addressing.md) — Revit instance registration, discovery, and addressing
- [ADR-0004](ADR-0004-solution-structure-and-multi-version-build.md) — solution structure and multi-version build
- [ADR-0005](ADR-0005-agent-context-and-token-efficiency.md) — agent context and token efficiency
- [ADR-0006](ADR-0006-document-and-element-reference-identity.md) — document and element reference identity
- [ADR-0007](ADR-0007-federated-mcp-boundaries-and-orchestration.md) — federated MCP boundaries and optional orchestration
- [ADR-0008](ADR-0008-controlled-write-safety-model.md) — controlled write safety model
- [ADR-0009](ADR-0009-agent-human-interaction-and-trusted-approval-boundary.md) — agent and human interaction, and the trusted approval boundary
- [ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md) — Revit-local trusted approval authority and provider contract
- [ADR-0011](ADR-0011-v1-controlled-write-audit.md) — v1 controlled-write audit
- [ADR-0012](ADR-0012-bim-it-product-family-and-specialized-mcp-services.md) — BIM-IT product family and specialized MCP service identity
- [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md) — BIM-IT Assistant local architecture and trusted-boundary separation
- [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md) — provider-neutral Assistant agent runtime and initial GitHub Copilot adapter
- [ADR-0015](ADR-0015-assistant-document-intake.md) — Assistant document intake as conversation context
- [ADR-0016](ADR-0016-assistant-structured-proposals-and-controlled-write-orchestration.md) — Assistant structured proposals and controlled-write orchestration. Accepted. Slice 1 stores an untrusted proposal; preview, review, and apply orchestration remain unimplemented.
- [ADR-0017](ADR-0017-pattern-intelligence-and-spatial-grounding.md) — Pattern intelligence and spatial grounding. Accepted. Replaces the unmerged PR #90 calibration draft. This slice is read-only.
- [ADR-0018](ADR-0018-pattern-family-resolution-and-controlled-application.md) — Pattern family resolution and controlled application. Accepted. Resolves loaded family types, previews pattern placements, and applies them through the existing approval.
- [ADR-0019](ADR-0019-linked-spatial-context-and-semantic-adaptation.md) — Linked spatial context and semantic pattern adaptation. Accepted. Reads host and linked rooms, keeps inner boundary loops, and adapts a stated pattern in review. No new write.
- [ADR-0020](ADR-0020-pattern-specification-v2.md) — Pattern specification v2. Accepted. Separates role, placement, anchor, count, and arrangement; removes `paired_symmetric`; adds per-room adaptation status. Ends at Pattern Review. No new write.
- [ADR-0021](ADR-0021-controlled-pattern-application-against-linked-architecture.md) — Controlled pattern application against linked architecture. Proposed. Places a resolved linked-room pattern in the MEP host through the existing approval and apply path. Linked wall devices host on a converted link face. Bridge protocol 21.

- [ADR-0022](ADR-0022-agent-skills-and-knowledge-architecture.md) — Agent Skills and knowledge architecture. Accepted. Separates Tools, Skills, Standard Packs, the LLM, and the Revit Execution Kernel. Adds a provider-neutral Skill registry outside the add-in and `bimit_read_skill`, and gives the Assistant model the generic MCP read surface (partially supersedes ADR-0014 for model-facing reads). No new Revit capability.
- [ADR-0023](ADR-0023-declarative-revit-read-query-architecture.md) — Declarative Revit read-query architecture. Accepted. No model-supplied code runs in the production Revit capability layer except the CAP-0020 boundary in ADR-0028. A trusted compiled read-query kernel in the add-in, with a closed request vocabulary, serves small source-specific MCP tools with stable schemas and opaque-cursor pagination. Implemented and natural-agent validated: `revit_query_family_types` (CAP-0014, all `FamilySymbol` types in the active project document) and `revit_query_parameter_bindings` (CAP-0015). The declarative kernel remains the trusted deterministic read path. Existing reads are unchanged.
- [ADR-0024](ADR-0024-registry-driven-compiled-revit-read-operations.md) — Registry-driven compiled Revit read operations. Accepted and implemented for the first slice. Extends ADR-0023: new bounded factual reads become trusted compiled operations in a closed Addin registry, discovered with `revit_lookup` and executed with `revit_read`, instead of one MCP tool per source. No model-supplied code, no generic write. The first production operation is `project.user_worksets` contract version 1. The natural-agent gate is PASS: [CAP_0016_READ_OPERATIONS_NATURAL_AGENT_VALIDATION.md](../CAP_0016_READ_OPERATIONS_NATURAL_AGENT_VALIDATION.md). The 2026-11-25 note qualifies §6: a new long-tail fact is not a new compiled operation by default. Evaluate CAP-0020 when a required read-only fact is not expressible by existing primitives or composition and fits ADR-0028. `project.user_worksets` v1 stays.
- [ADR-0025](ADR-0025-bounded-revit-api-property-access.md) — Bounded Revit API property access. **Accepted** on 2026-11-19 and implemented. Records the Class A evidence from PR #123 and registers `revit_api.metadata` v1 and `revit_api.element_properties` v1 behind the existing `revit_lookup` and `revit_read` tools. Rows carry the existing ADR-0006 `element_ref`. Metadata search covers type names and public instance property names. No new MCP tool, Bridge RPC, or protocol version. Live Revit validation has not been run. It does not authorize arbitrary methods, generic writes, or generated C# for property access. ADR-0028 is the later read executor. The contract is [CAP-0017](../capabilities/CAP-0017-bounded-revit-api-property-access.md).
- [ADR-0026](ADR-0026-assistant-proposal-registry.md) — Assistant-local proposal registry. **Accepted** on 2026-11-24. One volatile Assistant-process registry coordinates which MEP device placement or room-pattern proposal is current. Domain payloads stay in their existing stores. The registry is not approval, not an intent store, and not an MCP or Bridge surface. Parameter-update proposals are deferred. At acceptance, production `tools/list` was 22 and Bridge protocol was 25. This ADR adds no tool. CAP-0020 later brought the current `tools/list` to 23 and Bridge protocol to 26.
- [ADR-0027](ADR-0027-layered-revit-capability-admission.md) — Layered Revit capability admission. **Accepted** on 2026-11-24. Admit Revit behavior as an existing generic primitive, then a Skill over those primitives, then evaluation of bounded C# when a required read-only fact is not expressible by those means and is compatible with ADR-0028, then a compiled specialized capability only for an explicit item 4 reason. That evaluation is not automatic. Do not rebuild the Revit API method by method. [CAP-0019](../capabilities/CAP-0019-revit-api-symbol-discovery.md) adds descriptive `revit_api.symbols` v1 behind `revit_lookup` and `revit_read`. ADR-0028 is the later read-executor authorization. At acceptance, `tools/list` was 22 and Bridge protocol was 25. CAP-0020 is now live-complete. See the 2026-11-25 note.
- [ADR-0028](ADR-0028-bounded-generated-csharp-read-executor.md) — Bounded generated-C# Revit read executor. **Accepted** on 2026-11-24. The only exception to ADR-0023 §1: model-supplied C# is prohibited except when supplied to [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md) and processed by this ADR's compiler and execution policy. Dedicated MCP tool `revit_run_csharp_query`. Roslyn stays in a trusted local CompilerHost outside Revit. The Addin owns execution. Implemented and live-complete. `tools/list` is 23. Bridge protocol 26 is the 2026-11-25 policy version 1 transport. Current policy version 2 binaries use protocol 27 and do not advertise 26. The 2026-11-25 note records the protocol 26 fact and does not change the decision. The 2026-11-26 security note makes policy version 2 the current deny list for `RevitAPI` 26.5.0.0. That version is implemented, covered by automated tests, and live-validated by the 2026-11-26 Snowdon dogfood, which negotiated protocol 26. The 2026-11-25 gates remain PASS under policy version 1. Evidence: PR #133.
- [ADR-0029](ADR-0029-controlled-generated-csharp-write-executor.md) — Controlled generated-C# Revit write executor. **Accepted** on 2026-12-01. Long-tail WRITE complement to ADR-0028. CAP-0021 tools `revit_preview_csharp_write` / `revit_apply_csharp_write`. Bridge protocol 28. Source cannot own transactions. Preview commits inside a TransactionGroup then rolls back. Revit-local Approve may apply the exact approved artefact for this capability only (ADR-0010 specialization note). Production `tools/list` is 25. CAP-0020 remains read-only. Unrestricted generated write is not accepted.
- [ADR-0030](ADR-0030-trusted-revit-execution-context-for-generated-write.md) — Trusted Revit execution context for generated C# write. **Accepted** on 2026-12-03 (Product Owner decision B2, merged in PR #143). Extends ADR-0029: generated write also receives native `IReadOnlyList<Element> selectedElements` and `View activeView`, captured by the Addin before preview, frozen as identities, bound to the intent fingerprint, and resolved fresh for apply without recapture. Write policy 5 rejects `doc.ActiveView`. Bridge protocol 30 (BRIDGE-0026); 29 stays for CAP-0020 only. CAP-0020 unchanged. Production `tools/list` stays 25.
- [ADR-0032](ADR-0032-linked-model-element-identity-read-and-interaction.md) — Linked-model element identity, read, and interaction. **Accepted** on 2026-12-08 (PR #148 merged). Read policy 6 live execution, the Assistant, linked faces, nested links, and link unload, reload and replacement stay deferred. Opaque `le1.<handle>.<UniqueId>` linked references, one handle per (host document, link instance, source fingerprint); ownership proof before any Revit `Reference`; `revit_get_selection` `include_linked`; `revit_ui_interact` `linked_element_refs` with all-or-nothing resolution and reference read-back; CAP-0020 read policy 6 with `linkedElementRef`; `elementRef` bound to the host document. Bridge protocol 32 (BRIDGE-0028). Production `tools/list` stays 26. Write policy 5 and the B2 context are unchanged in ADR-0032; the C2 extension is ADR-0033.
- [ADR-0033](ADR-0033-linked-execution-context-for-generated-write.md) — Linked execution context for generated C# write. **Accepted** on 2026-12-08 (Block C2, PR #149 merged to main on 2026-12-08). Three representative scenarios were live-validated on 2026-12-08; the rest of the checklist is deferred. Extends ADR-0030 with a separate native `linkedSelection` of `(RevitLinkInstance, Element)` pairs for whole linked elements, proved with the ADR-0032 ownership rule. Per pair the link instance, source fingerprint, linked element and exact `GetTotalTransform()` are frozen into context digest schema 2 and intent fingerprint schema 3, and revalidated before approval consumption and before the apply transaction. Unsupported members fail the whole preview. Write policy 7 (5 reserved) also rejects `Reference.CreateLinkReference` and `ParseFromStableRepresentation`; those two denials are not an exhaustive linked-reference guard. Bridge protocol 33 (BRIDGE-0029). Generated write runs on 33 only, and READ and INTERACT stay on 29 to 32. Production `tools/list` stays 26. The choices in the ADR are closed. Deferred validation rows remain.
- [ADR-0034](ADR-0034-local-mcp-client-registration.md) — Local STDIO registration for ChatGPT Desktop and Codex. **Accepted** on 2026-12-10. The Addin may register `bim-it_revit` in the user Codex `config.toml` after an explicit action. An invalid `CODEX_HOME` fails closed. The editor is Tomlyn 2.11.2 and preserves unrelated bytes, including quoted plugin keys and nested tables outside `bim-it_revit`. Registered is a verified user-file entry, not a live connection. Plan: [P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md](../P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md).
- [ADR-0035](ADR-0035-claude-desktop-mcp-registration.md) — Local STDIO registration for Claude Desktop. **Accepted** on 2026-12-11. One explicit edit of the resolved `claude_desktop_config.json` registers `bim-it_revit` for Chat and local Code sessions in Claude Desktop. The active file is the Claude-Data package directory when that directory exists. A stale pre-migration file is not used, and an uncertain location produces no write. The card tells the person to quit Claude Desktop. BIM-IT does not close it. Registered is not a connection. The 2026-12-11 live check passed for Chat and a local Code read after the `acf548b` schema fix. Record: [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md](../P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md). Plan: [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md](../P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md).
- [ADR-0036](ADR-0036-chatgpt-enterprise-provider-architecture.md) — ChatGPT Enterprise provider for BIM-IT Assistant. **Proposed** on 2026-12-11, and blocked pending Enterprise plan-usage eligibility and BIM-IT qualification. The Tech Lead approved the architecture at `759396f`. Dave authorized the documentation merge. Sign in with ChatGPT and the direct Responses API remain the preferred path. Codex App Server, API-key billing, and shared credentials are not pursued. No live authentication or inference experiment is authorized. Provider implementation is not started. The P3 UX composer menu is presentation only. Plan: [P3_CHATGPT_ENTERPRISE_PROVIDER.md](../P3_CHATGPT_ENTERPRISE_PROVIDER.md).
- [ADR-0037](ADR-0037-anthropic-subscription-feasibility.md) — Anthropic subscription feasibility for BIM-IT Assistant. **Proposed** on 2026-12-11, and deferred. No reviewed path uses an employee's Claude subscription inside the Assistant without separate API billing and still keeps exclusive BIM-IT tool admission. Claude Desktop registration stays the external client in ADR-0035. No Anthropic provider, OAuth client, or live authentication is authorized. Proceed to Block D.
- [ADR-0038](ADR-0038-temporary-working-sets.md) — Temporary working sets. **Accepted** on 2026-12-15. Dave accepted the revised configuration. Addin-owned snapshots of ADR-0006 and ADR-0032 identities, captured inside Revit so a large search result does not pass through the C# result copier or the model. The Addin issues one session lease per MCP server and Revit instance. A released lease is not reopened and its old sets are not rebound. An abandoned lease is reclaimed after 30 minutes so it cannot hold one of the 16 session slots permanently. An already purged set returns `WORKING_SET_NOT_FOUND`. Assistant New Chat rotates that process's token only. Idle expiry is 30 minutes, renewed only after a successful reuse. Read policy 8 and Bridge protocol 34 are implemented in D.1.0b.1. Tech Lead review accepted the lease. Live validation is prepared and was not run. `revit_run_csharp_query` stays read-only. Selection, approval, and the frozen write context stay unchanged. Roadmap: [D1_0B_WORKING_SETS_ROADMAP.md](../D1_0B_WORKING_SETS_ROADMAP.md).
- [ADR-0031](ADR-0031-transient-revit-ui-interaction.md) — Transient Revit UI interaction. **Accepted** on 2026-12-04 (PR #145). Applies ADR-0009 section 5: select, clear selection, and focus within the active view are transient human interaction (no transaction, no Undo entry, no intent, no approval). One generic tool `revit_ui_interact` (CAP-0022), trusted Addin execution, ADR-0006 refs with their source `document_id`, all-or-nothing resolution, read-back outcomes, 2000-ref bound never truncated. Bridge protocol 31 (BRIDGE-0027). Dedicated BIM-IT Assistant admission with source-document binding; the read policy still refuses it. Production `tools/list` 26.

- [ADR-0039](ADR-0039-bounded-write-impact-evidence.md) — Bounded property evidence in generated write approvals. **Proposed** on 2026-12-21.

- [ADR-0040](ADR-0040-assistant-workspace.md) — One Workspace for the existing Assistant. **Proposed** on 2026-12-29.

RevitMCP was renamed to BIM-IT Revit MCP. ADR-0001 through ADR-0011 keep the name used when they were accepted. See ADR-0012.

## When to create an ADR

Create an ADR when a decision materially affects architecture, interoperability, security, deployment, protocol behavior, Revit integration, or long-term maintainability.

Examples:

- selecting an MCP SDK or implementation language;
- choosing the process topology between Revit and the MCP host;
- choosing a local IPC or network transport;
- defining write-operation authorization and safety boundaries;
- deciding how RevitMCP interoperates with Autodesk's official Revit MCP;
- adopting an MCP extension, MCP App, or WebMCP integration pattern.

Do not create ADRs for routine implementation details that can be changed locally without architectural impact.

## Naming

Use sequential names:

`ADR-0001-short-decision-name.md`

## Status values

- Proposed
- Accepted
- Superseded
- Rejected

## Template

```markdown
# ADR-XXXX: Decision title

- Status: Proposed
- Date: YYYY-MM-DD

## Context

What problem or decision requires resolution?

## Decision drivers

What requirements and constraints matter most?

## Options considered

### Option A

Description, advantages, and disadvantages.

### Option B

Description, advantages, and disadvantages.

## Decision

What was decided?

## Consequences

What becomes easier, harder, constrained, or possible because of this decision?

## References

Authoritative sources, specifications, issues, or related ADRs.
```

## Policy

ADRs record decisions; they are not immutable truth. If a decision changes, create a new ADR that supersedes the old one rather than silently rewriting history.
