# ADR-0040 — One Workspace for the existing Assistant

- Status: Proposed
- Date: 2026-12-29
- Scope: Workspace Foundation 15.1

## Context

The DockablePane remains the primary entry point. A wider, movable surface helps a person position drawings and spot conflicts while keeping the conversation in view. A separate tool window per workflow would multiply host integrations. A second chat WebView would need synchronization of input, attachments, activity and review delivery.

## Decision

A conversation card opens one resizable, modeless WPF window. The pane host transfers its **existing WebView2 control** to the window and leaves a return button behind. Closing returns that same control. There is one composer, one Add-in transcript, one Assistant process, one current-user pipe and one provider session with the same Skills and instance binding ([ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md)). No new startup action or ribbon entry is needed. This choice trades simultaneous editing in two windows for a single input source. Verify WPF focus, DPI and ownership inside Revit before release.

### Draft lifetime and edits

- The Assistant process owns the in-memory `SheetLayoutStore`. It activates one unbound proposal in the [ADR-0026 registry](ADR-0026-assistant-proposal-registry.md). Starting a sheet supersedes the previous proposal. A later proposal, New Chat or shutdown invalidates the draft. Closing the window leaves it current. There is no recovery across process loss.
- The registry generation stays internal. The typed projection carries a separate random draft ID, revision, paper size and bounded viewport data. The Add-in caches the projection for rendering. The page owns selection and transient drag feedback only.
- The page sends a single-use submission token for opening, editing and sending chat. The Add-in consumes it before queueing. A move carries the draft ID, expected revision, viewport name and integer X/Y in millimetres. The serial Assistant request loop checks currentness, identity, revision and bounds before replacing the draft once. A rejected edit returns the current projection. No automatic retry follows an uncertain commit.
- Selection, drag feedback and rectangle intersections run locally. Pointer release and **Set position** send a typed move through Assistant IPC without a model turn. The Assistant also recognizes a bounded user command such as `Move Plan 20 mm right`. It uses the same move operation. Other chat turns receive the active draft’s latest geometry as bounded synthetic context. Model responses cannot commit edits.

### Host boundary and portability

The WPF host owns the native window. The bundled Workspace shell owns panel layout. The sheet editor accepts DOM mounts, a snapshot and a commit callback. It renders bundled SVG and fixed drawing paths. The Assistant adapter alone maps these to local page messages. No dynamic scripts, provider markup, remote navigation, host objects or third-party graphics library are required.

An MCP Apps adapter could mount this editor in an isolated client view, receive structured snapshots and forward validated edits to the same authority. It would need its own lifecycle, capability negotiation, isolation and stale-action handling. A client may lack native floating windows or access to the conversation. Portability therefore covers the editor contract only. No MCP Apps host, WebMCP, new MCP tool, generic renderer or compatibility claim is included.

### Safety and limits

The synthetic sheet has no Revit identities or execution semantics. [ADR-0027](ADR-0027-layered-revit-capability-admission.md) continues to govern any later Revit capability. [ADR-0009](ADR-0009-agent-human-interaction-and-trusted-approval-boundary.md) and [ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md) keep approval with the Add-in. A review returns the control to the pane before presentation. Workspace cannot dispatch an approval. Future review presentation must reuse Add-in-owned intents, delivery, approval, revalidation and audit.

The prototype uses an A1 synthetic sheet with three fixed-size views. Overlap warnings compare viewport rectangles only. There is no sheet extraction, save, apply, 3D or document modification. See [evidence and the single Revit smoke test](../workspace/README.md).

## 15.2 amendment · Production planner

The [read-only batch](../workspace/PRODUCTION_PLANNER.md) reuses the same window, page, conversation, registry entry and typed move. A successful `/plan` replaces the entire proposal and binds its generation to the current [attachment](ADR-0015-assistant-document-intake.md). The Assistant parses structured cells while it owns the document. It retains the source row and worksheet independently of the bounded conversational text. A failed import never publishes a partial replacement.

One draft ID and revision cover all sheets. The optional typed batch links each rectangle to a unique source row key such as R4. Duplicate names remain inspectable. The page selects a sheet locally. A move can change only an existing key's draft coordinates. Revit identities are evidence and cannot authorize an edit. The provider receives untrusted row data and current positions, without the draft ID or registry generation.

The Assistant composes existing reads under [ADR-0027](ADR-0027-layered-revit-capability-admission.md). A fixed optional CAP-0020 query supplies scope boxes. No new tool, bridge contract, model write, measured geometry or execution semantics. Firm rules remain [Skill guidance](ADR-0022-agent-skills-and-knowledge-architecture.md).
