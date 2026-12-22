# BIM-IT Revit MCP Architecture

RevitMCP was renamed to BIM-IT Revit MCP. Historical sections below keep the name they used when they were written. Current assemblies use the `BimIt.Revit` namespaces. See [ADR-0012](adr/ADR-0012-bim-it-product-family-and-specialized-mcp-services.md).

## Status

This document describes the current architectural direction. It is intentionally minimal while foundational decisions are still being researched and recorded.

## Architectural intent

RevitMCP should separate concerns so the Revit capability layer can evolve independently from MCP transports, AI clients, deployment models, and user interfaces.

Target conceptual layers:

1. **Protocol / transport layer**
   - MCP protocol concerns
   - transport-specific hosting
   - client-facing schemas

2. **Application / capability layer**
   - coherent Revit capabilities exposed to agents
   - validation and capability/request coordination
   - structured results and error handling

3. **Revit integration layer**
   - translation between application requests and Revit-specific operations
   - Revit API adapters and services

4. **Revit execution layer**
   - execution in the valid Revit API context
   - transaction boundaries
   - thread and lifecycle constraints

5. **Cross-cutting concerns**
   - authentication and authorization
   - observability and diagnostics
   - security
   - configuration

## Architectural invariants

- Core Revit functionality must not depend on a specific LLM vendor.
- Client-specific integrations must not leak into core Revit logic.
- Read, write, and destructive operations must be distinguishable at the contract level.
- Tool contracts should be deterministic and structured.
- Revit API execution-context constraints must be respected explicitly.
- Autodesk's official Revit MCP and relevant third-party implementations are reference points and interoperability opportunities, not architectural authorities for RevitMCP.
- Capability overlap with an existing MCP is acceptable when RevitMCP has a clear reason such as broader Revit-version support, stronger agent usability, controlled write operations, deployment flexibility, workflow specialization, security, or reliability.
- The core should not assume that either local-only or cloud-only deployment is universally available; deployment topology must remain separable from Revit capability logic.
- WebMCP, MCP Apps, remote MCP scenarios, and other emerging integration surfaces should remain possible without forcing the core architecture to depend on them.
- RevitMCP remains a specialized Revit capability service. Autodesk cloud capability such as APS, ACC, and Forma is logically separated from the Revit-local MCP boundary when implemented. ADR-0007 does not decide whether those cloud capabilities use one MCP service or several.
- Multi-service workflow orchestration, if introduced, is external and optional. Ordinary MCP clients must be able to use RevitMCP without an orchestrator.
- The agent-facing tool surface for a workflow should remain small and coherent as the capability catalogue grows. The scoping mechanism is deferred; a hard tool-count limit is not an invariant.
- Revit behavior is admitted in this order: an existing generic MCP primitive, then a Skill over those primitives, then evaluation of [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md) when a required read-only long-tail fact is not expressible by those means and is compatible with [ADR-0028](adr/ADR-0028-bounded-generated-csharp-read-executor.md), then a compiled specialized capability only for an explicit [ADR-0027](adr/ADR-0027-layered-revit-capability-admission.md) item 4 reason. That evaluation is not automatic. CAP-0020 is live-complete under policy version 1 and default-off. Policy version 2 is the current deny list for loaded `RevitAPI` 26.5.0.0. It is implemented, covered by automated tests, and live-validated by the 2026-11-26 Snowdon dogfood. That gate does not replace the 2026-11-25 policy version 1 records. `project.user_worksets` v1 remains a supported compiled read. It does not require the next inventory to become one. Do not rebuild the Revit API method by method as MCP tools or compiled read operations.

## Accepted interaction and approval boundary

[ADR-0009](adr/ADR-0009-agent-human-interaction-and-trusted-approval-boundary.md) is **Accepted**. It separates model-facing MCP capabilities, human-facing MCP App interactions, persistent Revit writes, the trusted approval-provider boundary, and optional external orchestration.

It does not change ADR-0007 or ADR-0008. Persistent writes remain on the ADR-0008 path. An MCP App is not a second Revit MCP service and is not a trusted approval provider. Current stdio operation remains valid.

ADR-0009 acceptance did not itself authorize MCP Apps, app-only tools, Streamable HTTP, MRTR, an SDK upgrade, orchestration implementation, or temporary hide/isolate classification. Those remain unauthorized. The v1 approval provider and CAP-0008 were authorized later by their own accepted specifications.

## Accepted v1 approval authority

[ADR-0010](adr/ADR-0010-revit-local-trusted-approval-authority.md) is **Accepted**. The v1 trusted approval authority is Revit-local and in-process inside `RevitMCP.Addin`. `DockablePane -> WPF -> local WebView2` is the accepted v1 approval presentation. That presentation is not the approval authority.

The production approval presentation exists: a DockablePane, a WPF host, and a bundled local WebView2 page. WebView2 creation is lazy. The UI is presentation and input only. The native Addin remains the approval authority. UI messages carry only bounded current-session actions and cannot consume an approval.

[CAP-0008](capabilities/CAP-0008-revit-apply-parameter-updates.md) `revit_apply_parameter_updates` is **Accepted** and implemented on Bridge protocol 10. Official MCP-client live functional validation on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt. That debt is not authorization for another write path.

[CAP-0011](capabilities/CAP-0011-revit-preview-mep-device-placements.md) and [CAP-0012](capabilities/CAP-0012-revit-apply-mep-device-placements.md) add one second typed write: MEP device placement. Internally it dispatches level-based, straight-wall-hosted, and proven level-work-plane strategies. Face-based and unknown work planes stay unsupported. It uses the accepted ADR-0008 sequence, the same intent store, the same approval pane, the same apply-attempt store, and the accepted ADR-0011 audit schema. The focused level-based gate passed on Revit 2026.5 at head `7123b11`: apply returned `applied` with the requested absolute position and orientation, replay returned the same refs, and one Undo removed both copies. The record is [BIM_IT_MEP_DEVICE_PLACEMENT_WRITE_VALIDATION.md](BIM_IT_MEP_DEVICE_PLACEMENT_WRITE_VALIDATION.md). That record is not a merge verdict for wall-hosted or level-work-plane creation. The Assistant model still cannot call these tools.

[ADR-0016](adr/ADR-0016-assistant-structured-proposals-and-controlled-write-orchestration.md) is **Accepted**. Slice 1 is implemented. The Assistant owns one session-local MEP placement proposal through `bimit_propose_mep_device_placements`. Every accepted proposal stays `needs_calibration` until the local project-axis confirmation. The slice adds no Server, Bridge, or Addin capability. Server `tools/list` stays 14. The focused live record is [BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md](BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md). That record is not a merge verdict. `no_active_document` was not observed because Revit hides the DockablePane when no project is open. Slice 2A adds one local Assistant action, Confirm project axes & preview. It revalidates the hidden template binding, promotes that proposal to `ready`, and calls only `revit_preview_mep_device_placements` through a narrow internal client. Slice 2B adds two more local actions, Review in Revit and Apply approved placements. Review requests the existing approval pane for the cached preview intent. Apply is a separate click and calls only `revit_apply_mep_device_placements` for that same intent. Neither action reads the current selection or applies automatically after approval. A terminal apply result stays authoritative for that proposal generation, so a later preview cannot replace it or open another review. That slice left the model at six tools.

[ADR-0017](adr/ADR-0017-pattern-intelligence-and-spatial-grounding.md) is **Accepted** and replaces the unmerged document-calibration draft that used the same number. The model interprets one attached page. Deterministic code reads Revit room geometry, matches room shape, and projects the pattern. The new read is `revit_get_room_layouts` on bridge protocol 17. Server `tools/list` is 15. The model has seven tools, including `bimit_propose_room_pattern`. Pattern review is local WebView state. This slice does not place devices. The live checklist is [BIM_IT_PATTERN_INTELLIGENCE_VALIDATION.md](BIM_IT_PATTERN_INTELLIGENCE_VALIDATION.md) and has not been executed.

[ADR-0018](adr/ADR-0018-pattern-family-resolution-and-controlled-application.md) is **Accepted**. The Assistant resolves a loaded family type for each pattern role. The user selects target rooms, types, and mounting heights in Pattern Review. `revit_get_mep_device_types` is bridge protocol 18. `revit_preview_room_pattern_placements` is bridge protocol 19 and is hidden from the model. The existing MEP review and apply tools dispatch a sibling pattern intent. Server `tools/list` is 17. The model still has seven tools. The live checklist is [BIM_IT_PATTERN_APPLICATION_VALIDATION.md](BIM_IT_PATTERN_APPLICATION_VALIDATION.md).

[ADR-0019](adr/ADR-0019-linked-spatial-context-and-semantic-adaptation.md) is **Accepted**. Pattern grounding reads host Rooms and Rooms from loaded top-level Revit links through `revit_read_spatial_rooms` on bridge protocol 20. Server `tools/list` is 18. The model still has seven tools. A room with an inner loop stays comparable. The proposal may state a small set of spatial rules, and deterministic code adapts those rules in Pattern Review. This slice does not mutate Revit and does not place devices into a linked room. The live checklist is [BIM_IT_LINKED_PATTERN_INTELLIGENCE_VALIDATION.md](BIM_IT_LINKED_PATTERN_INTELLIGENCE_VALIDATION.md). It has not been executed.

[ADR-0020](adr/ADR-0020-pattern-specification-v2.md) is **Accepted**. Each pattern item states a role, a placement, an anchor, a count, and an arrangement. It ends at Pattern Review.

[ADR-0021](adr/ADR-0021-controlled-pattern-application-against-linked-architecture.md) is **Proposed**. The linked architecture is spatial and hosting truth. The MEP host document is the mutation target. The linked document is never transacted. A resolved linked-room pattern is previewed through `revit_preview_room_pattern_placements` on bridge protocol 21, reviewed in the existing Approval Pane, and applied through the existing MEP apply path in one host transaction. A linked wall device needs a `WorkPlaneBased` type, created on the Room-facing linked face converted with `Reference.CreateLinkReference`, or a `OneLevelBased` type, created unhosted on the host Level facing the Room. An interior device needs a host Level resolved by elevation. The mounting height of an unhosted level-based device is its Elevation from Level. Server `tools/list` stays 18. The model still has seven tools. Family loading, linked ceiling and floor hosting, and distributed arrangements stay out of scope.

[ADR-0022](adr/ADR-0022-agent-skills-and-knowledge-architecture.md) is **Accepted**. It separates executable MCP Tools, knowledge, Agent Skills (reusable procedures), future Standard Packs (firm knowledge), the LLM, and the Revit Execution Kernel. Product rule: do not add a specialised Revit capability when a Skill over generic capabilities can express the workflow. A provider-neutral `BimIt.Revit.Skills` registry, referenced only by the Assistant, reads open-format Skill folders from built-in, custom, and user-configured external sources, validates them with fixed bounds, hashes them, and reports same-name Skills as a visible conflict with no source precedence. The model sees Skill metadata only and loads content through the Assistant runtime capability `bimit_read_skill`, which is not a Revit tool. Amended before acceptance: the Assistant model now sees the same generic read-only Revit MCP tools an external MCP agent sees, under their MCP names, through a read facade in the Assistant. The facade discovers trusted reads from Server tools/list annotations, fails closed, removes `instance_id` and `document_id` from the schemas, and injects the bound instance and the fresh active document. This partially supersedes ADR-0014 for model-facing reads only. The five `bimit_*` read wrappers are no longer model-facing. No trusted write reaches the provider. ADR-0022 itself added no Revit MCP tool. The Revit add-in gains no Skill parsing or business logic. It only relays Settings → Skills messages and opens a native folder picker. See [SKILLS.md](SKILLS.md).

[ADR-0027](adr/ADR-0027-layered-revit-capability-admission.md) is **Accepted**. Capability admission is an existing primitive, then a Skill or composition, then evaluation of CAP-0020 when a required read-only long-tail fact is not expressible by those means and is compatible with ADR-0028, then a compiled specialized capability only for an explicit ADR-0027 item 4 reason. That evaluation is not automatic. [ADR-0028](adr/ADR-0028-bounded-generated-csharp-read-executor.md) authorizes one read-only generated-C# surface, [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md). That is the only exception to ADR-0023 §1. ADR-0025 flexible C# stays Research Only as a property-access mechanism. The compiler, execution kernel, local enablement, and the MCP tool `revit_run_csharp_query` are implemented. Policy version 1 uses Bridge protocol 26. Policy version 2 uses Bridge protocol 27, and current binaries do not advertise 26. [CAP-0019](capabilities/CAP-0019-revit-api-symbol-discovery.md) `revit_api.symbols` v1 remains a descriptive read behind `revit_lookup` and `revit_read`. Production `tools/list` is 23. Bridge current version is 27. The policy version 1 Bridge live gate and the official MCP-client live gate are **PASS**. CAP-0020 is live-complete.

[ADR-0031](adr/ADR-0031-transient-revit-ui-interaction.md) is **Accepted**. It applies ADR-0009 section 5: select, clear selection, and focus within the active view are transient human interaction, distinct from read and from persistent write. One generic tool, `revit_ui_interact` ([CAP-0022](capabilities/CAP-0022-revit-ui-interact.md)), runs in trusted Addin code on Bridge protocol 31. It opens no transaction and needs no approval. Generated C# still has no UI access. The BIM-IT Assistant admits it through a dedicated policy; the read policy keeps requiring `readOnlyHint: true`.

[ADR-0032](adr/ADR-0032-linked-model-element-identity-read-and-interaction.md) (Accepted on 2026-12-08) extends this to elements of loaded Revit links on Bridge protocol 32: an opaque `linked_element_ref`, ownership proof before any Revit `Reference`, a linked selection read in CAP-0010, linked select in CAP-0022, and CAP-0020 read policy 6. The linked model stays read-only and the host stays the only mutation target. Status: the linked selection read and select paths are live-validated on Revit 2026.5; read policy 6 execution is covered by automated tests only, its live validation is deferred (see [the validation record](CAP_0022_LINKED_SELECTION_VALIDATION.md)). [ADR-0033](adr/ADR-0033-linked-execution-context-for-generated-write.md) (Accepted on 2026-12-08) adds the linked execution context for generated write on protocol 33. Three representative scenarios passed; the rest of that checklist is deferred.

Still unauthorized: MCP Apps, app-only tools, Streamable HTTP, MRTR, an SDK upgrade, automatic apply after approval, temporary hide/isolate classification, model-supplied code other than CAP-0020, and any write path other than the accepted parameter-apply path and this typed MEP placement path. ADR-0016 Slice 2B does not add a Server, Bridge, or Revit capability.

### Generated write impact evidence

[ADR-0039](adr/ADR-0039-bounded-write-impact-evidence.md) proposes a bounded comparison inside the Revit Addin for [CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md). The host retains every raw impact group. It compares selected committed properties against the restored host only after successful rollback checks. Both local approval surfaces share a presentation of measured values, technical notifications and coverage gaps. Approval authority, intent binding and apply verification remain with the existing controlled-write path.

## Decisions intentionally not made yet

The following remain open architectural questions and must not be treated as settled:

- remote/additional MCP transports, gateways, and hosting model beyond the accepted initial local `stdio` transport;
- authentication and authorization model, except that passing tokens through model context is not an acceptable design direction (ADR-0007);
- packaging and deployment strategy;
- exact interoperability and overlap strategy with Autodesk and third-party Revit MCP implementations;
- extent and form of WebMCP integration;
- Autodesk-cloud MCP service topology (one coherent service vs several specialized services);
- multi-service orchestration implementation technology, if introduced;
- future tool-surface scoping mechanism;
- whether temporary hide/isolate is a transient interaction. ADR-0009 defers that classification until the concrete Revit API behavior is validated. Acceptance of ADR-0009 does not decide it.

These remaining decisions should be made through research, discussion, and ADRs. Do not treat them as implementation work authorized by this document.

## Ecosystem evaluation rule

Architecture research must compare relevant implementations critically. The purpose of comparison is to identify useful patterns, failure modes, interoperability opportunities, and product gaps. It must not turn another implementation's current limitations, roadmap, or architecture into a default constraint on RevitMCP.

## Change policy

Significant architecture changes require an ADR. If code and architecture documentation conflict, the conflict must be surfaced and resolved rather than silently normalized.

## BIM-IT Assistant

[ADR-0013](adr/ADR-0013-bim-it-assistant-local-architecture.md) is **Accepted**. BIM-IT Assistant is a separate local process. The Revit ribbon opens one DockablePane. That pane hosts WPF and a lazy local WebView2. The WebView talks only to the add-in through a closed message set. The add-in talks to the Assistant process over a current-user Named Pipe. The Assistant is an MCP client of `BimIt.Revit.Server` over stdio. The server still uses the existing Bridge.

[ADR-0014](adr/ADR-0014-provider-neutral-assistant-agent-runtime.md) is **Accepted**. The LLM provider sits inside `BimIt.Revit.Assistant`. The first adapter is GitHub Copilot SDK 1.0.21 in empty mode. ADR-0014 recorded the original three read tools. The current adapter exposes five BIM-IT read tools that call the existing MCP session: `bimit_get_model_context`, `bimit_get_warnings`, `bimit_get_active_view_elements`, `bimit_inspect_selection`, and `bimit_explore_selected_mep`. A sixth model tool, `bimit_propose_mep_device_placements`, stores one untrusted session-local MEP device placement proposal. The model cannot set its state or any Revit identity. Every accepted proposal in this slice stays `needs_calibration` because trusted coordinate calibration is not implemented. The proposal tool does not preview, approve, or modify Revit. `bimit_inspect_selection` composes `revit_get_selection` and `revit_get_elements`, injects the native instance id, and inspects at most 10 selected elements. It does not call MEP topology. `bimit_explore_selected_mep` composes `revit_get_selection`, `revit_get_mep_topology`, and `revit_get_elements`. It seeds at most 3 selected elements, walks physical connectivity to depth 2 with at most 25 nodes and 40 edges, and describes at most 10 of those nodes. The topology call omits `domain`, so HVAC, piping, electrical, and cable tray/conduit physical connections all participate. Electrical circuits, loads, and panel membership stay out of scope. Neither tool adds a write. Revit, Bridge, MCP, and the AI provider are independent status lines. The add-in and the WebView do not reference the Copilot SDK.

[ADR-0015](adr/ADR-0015-assistant-document-intake.md) is **Accepted**. One local document can be attached to the current Assistant conversation. The WebView sends `attachDocument` or `removeDocument` and never a filesystem path. The add-in opens a native file dialog and sends the selected path over the trusted current-user pipe. The Assistant process reads the file into an `AssistantDocumentArtifact` with a safe display name, bounded text, and in-memory visual pages. The path does not enter the provider prompt, attachment metadata, transcript, WebView, logs, or Used Tools. Visual pages are in-memory image blobs. v1 accepts `.pdf`, `.png`, `.jpg`, `.jpeg`, `.docx`, `.xlsx`, `.txt`, `.md`, `.csv`, and `.json`, with a 25 MB file limit, 60,000 characters of text, and at most the first 4 PDF pages. An image is decoded only into a bitmap of at most 32 MB and a 4096-pixel edge, then reduced to about 2200 pixels. A header that cannot be decoded inside that allocation is rejected. Document content is untrusted data and does not grant write, approval, shell, MCP, or Revit API authority. Intake is not an MCP tool. `DocumentFormat.OpenXml` 3.5.1 and `PDFtoImage` 5.4.0 are referenced only by `BimIt.Revit.Assistant`.

External MCP clients launch `BimIt.Revit.Server` directly. They do not need the Assistant. The Approval DockablePane remains the trusted approval authority. The Assistant pane cannot approve, preview, or apply a controlled write.

[ASSISTANT_CONNECTIVITY_AND_UX.md](ASSISTANT_CONNECTIVITY_AND_UX.md) records the Product Owner direction from 2026-12-08. Settings → Connections is presentation in the existing WebView. It shows the live GitHub Copilot runtime state, marks OpenAI and Anthropic as unavailable, and explains manual local STDIO for an external client such as ChatGPT Desktop. [ADR-0034](adr/ADR-0034-local-mcp-client-registration.md) adds an explicit registration of the user-level `bim-it_revit` entry for ChatGPT Desktop and Codex. Registered is not a connection. It does not add a provider, a transport, or an approval path. [ADR-0035](adr/ADR-0035-claude-desktop-mcp-registration.md) adds the same kind of registration for Claude Desktop Chat and local Code sessions. It is accepted and implemented. The Product Owner's live check is [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md](P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md). The build writes only the resolved Desktop JSON file after an explicit action. The P1 record is [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md). [ADR-0036](adr/ADR-0036-chatgpt-enterprise-provider-architecture.md) is **Proposed** and blocked pending Enterprise plan-usage eligibility and BIM-IT qualification. The preferred path is Sign in with ChatGPT and the direct Responses API. Codex App Server, API-key billing, and shared credentials are not pursued. No live authentication or inference experiment is authorized. Provider implementation is not started. The P3 UX composer menu is presentation only. The tree has no ChatGPT credential store. [ADR-0037](adr/ADR-0037-anthropic-subscription-feasibility.md) is **Proposed** and deferred. It does not add an Anthropic provider. An employee Claude subscription, the Agent SDK, an unmodified Claude Code host, Messages API credentials, and Linked Billing were reviewed on 2026-12-11. None is both subscription usage without a separate API bill and exclusive BIM-IT tool admission. Claude Desktop registration stays the external client.

[ADR-0026](adr/ADR-0026-assistant-proposal-registry.md) is **Accepted**. The Assistant process keeps one volatile registry that decides which proposal is current for the conversation. MEP device placement and room-pattern payloads stay in `MepDevicePlacementProposalStore` and `RoomPatternStore`. The registry records kind, an in-process generation, and an optional source artifact. Presentation stays in the domain store. It does not store intent, approval, or Revit identity. At acceptance, production `tools/list` was 22 and Bridge protocol was 25. This ADR adds no tool. CAP-0020 later brought the current `tools/list` to 23 and Bridge protocol to 26.

Implemented:

- one BIM-IT Assistant ribbon button and one DockablePane;
- session-only chat timeline with Model Context, Analyze Warnings, and Active View Elements;
- a provider-neutral agent runtime and a GitHub Copilot adapter;
- natural-language turns that call the five read tools through the existing MCP client;
- one session-local untrusted MEP device placement proposal per conversation, kept at `needs_calibration`;
- bounded physical MEP exploration around the current selection, with no MEP quick action;
- one local document attachment per conversation, cleared by New Chat or Remove;
- logged-in-user Copilot authentication, with no BIM-IT token store;
- truthful Revit/Bridge, Assistant, MCP, and AI Provider status;
- Agent Skills from built-in, custom, and external folders, with Settings → Skills, metadata-only disclosure, and `bimit_read_skill` (ADR-0022).

Not implemented:

- an OpenAI, Anthropic, or local-model provider; Settings → Connections names OpenAI and Anthropic as unavailable and does not connect them; ADR-0037 defers Anthropic;
- GitHub OAuth product UI;
- Standard Packs and an MCP Skills extension adapter;
- a general tool-permission UI;
- persistent chat history;
- write tools from chat;
- token streaming;
- MCP Apps;
- HTTP or remote MCP;
- arbitrary Revit API execution;
- a selection quick action or slash command;
- an MEP exploration quick action or slash command;
- preview, review, and apply orchestration for an Assistant MEP placement proposal; live validation of the proposal slice is pending and listed in [CURRENT_STATE.md](CURRENT_STATE.md);
- MEP device placement, routing, or diagram-to-model creation from an attachment.

Bridge v12 returns `document_id` on an active CAP-0001 document and accepts `revit_query_elements` with `scope=active_view` and `filters: {}`. Document scope still requires a filter. A negotiated v11 connection keeps the older wire behavior. The Assistant does not invent a document id.
