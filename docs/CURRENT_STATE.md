# BIM-IT Revit MCP Current State

_Last updated: 2026-12-30_

## Production planner 15.2

Attach the [pilot](workspace/PRODUCTION_PLANNER.md) and send `/plan` to resolve a small XLSX or CSV batch against the active project. Workspace shows sheet and view matches, conflicts and estimated layouts. Only the Assistant draft changes. The [roadmap](D1_1_GENERAL_BIM_STANDARDS_ROADMAP.md#batch-production) covers later creation and controlled application. The integrated 15.2 Revit smoke test is pending.

## Workspace Foundation 15.1

[Proposed ADR-0040](adr/ADR-0040-assistant-workspace.md) adds a synthetic sheet demo to the Assistant. Use `/sheet` and **Open Workspace**. The same conversation moves into a modeless window, and the Assistant owns a revisioned draft until replacement, reset or shutdown. [Workspace Foundation passed on Revit 2026.5](workspace/REVIT_2026_5_SMOKE.md).

## Generated write impact presentation

The [CAP-0021 evidence slice](adr/ADR-0039-bounded-write-impact-evidence.md) is on main. Both local reviews and successful apply results can display a short, explicitly unverified script proposal alongside host evidence. The Assistant can copy completed Markdown replies and scroll wide tables. The [Revit 2026.5 live record](CAP_0021_IMPACT_ACCEPTANCE.md#electrical-documentation-and-assistant-ux) distinguishes the reviewed build from the simulated fallback test and lists remaining checks.

## D.1.0 closeout and first natural-language functional test

The Product Owner and Tech Lead accepted D.1.0 and the first natural-language functional test. The [Block D query review](BLOCK_D_QUERY_PERFORMANCE.md) and the [Working Sets slices](D1_0B_WORKING_SETS_ROADMAP.md) are closed. The compiled host-inventory operation remains a candidate.

In the functional test, the agent identified walls in a linked architectural model, filtered them using the request context and successfully selected the matching walls in Revit. After the initial selection, it discovered an alternate fire-rating parameter that conflicted with the first. The test did not establish which parameter was authoritative. Working Sets were available. The workflow did not need or exercise them. Only the UI selection changed. No Revit document was modified.

The next proposed work is the [D.1.1 general BIM standards roadmap](D1_1_GENERAL_BIM_STANDARDS_ROADMAP.md).

## Select by Working Set (D.1.0b.3)

D.1.0b.2 completed Revit 2026.5 validation and merged in PR #159. Protocol 36 adds `revit_select_working_set` as the 29th production tool. [Revit 2026.5 live validation](D1_0B3_WORKING_SET_SELECTION.md#revit-20265-live-record) was completed on build `9ea7c6b`. The slice merged in PR #160.

## Explicit working-set drop (D.1.0b.2)

D.1.0b.1 capture and reuse merged in PR #158. D.1.0b.2 adds `revit_drop_working_set` on protocol 35. The server advertises 28 tools. The Addin deletes one owned set under the publication lock using its stored document ID. Capture and compiler policies remain as recorded below. See the [drop contract and live procedure](D1_0B2_WORKING_SET_DROP.md).

## Working Sets live validation (2026-12-16)

The Tech Lead accepted the first disposable-model results for D.1.0b.1 on `9a0b34b`. Host, filtered and linked memberships matched independent digests. The final session captured the same linked wall from two placements, then resolved both pairs on reuse. Native and MCP checks found the host clean and its selection empty before capture, after capture and after reuse. Live checks are complete and ready for final Tech Lead review. See the [live validation record](D1_0B1_WORKING_SETS_LIVE_VALIDATION.md) for the measurements and the scope of document-close evidence.

## Read this first (2026-12-15)

**Working Sets capture (D.1.0b.1, live validation prepared).** Dave, the Product Owner, accepted [ADR-0038](adr/ADR-0038-temporary-working-sets.md) on 2026-12-15, against main at `41e45a1`. D.1.0b.1 now implements that slice: an Addin-owned registry of host and linked element identities, read policy 8, Bridge protocol 34, and `revit_capture_working_set`. A named-pipe connection is not the session. The Addin issues one lease per MCP server and Revit instance. A malformed token returns `WORKING_SET_NOT_FOUND` and issues no lease. Release rejects that token for later publication, including a release during an in-flight capture, and that server process does not open it again. An abandoned lease, idle for 30 minutes with no live set, no reserved suspension, and no in-flight capture, is reclaimed so it cannot fill the 16 session slots permanently. The old token is not reissued. A late failure for an older token does not drop the lease that replaced it. Tech Lead review accepted that correction and the lease. Admission closes when shutdown starts, including when shutdown is cancelled while it waits for the session lock. An open already in progress does not keep the token it receives after that. A cancelled document close reserves the capacity of each still-valid suspended set and restores those sets. An already purged set returns `WORKING_SET_NOT_FOUND`. `WORKING_SET_EXPIRED` is only the owning token observing a record that is still stored. `revit_run_csharp_query` stays read-only on policy 6. Protocol 34 preserves protocol 33. A full host without the working-set service still advertises 33. Production `tools/list` is 27. Selection, controlled-write approval, budgets, and timeouts are unchanged. Explicit drop, select-by-set, and write-from-set are not in this slice. Live Revit was not run. The disposable-model procedure is [D1_0B1_WORKING_SETS_LIVE_VALIDATION.md](D1_0B1_WORKING_SETS_LIVE_VALIDATION.md). Dave's authorization is required before Revit 2026.5 is opened. The roadmap is [D1_0B_WORKING_SETS_ROADMAP.md](D1_0B_WORKING_SETS_ROADMAP.md). The Block D live record is unchanged: identity completeness against the local digests is unverified, and linked visibility is unverified.

## Read this first (2026-12-14)

**Block D query performance (D.1.0a).** Documentation only, from main at `6aee9b22`. No budget, tool, policy, or production-code change. Tech Lead accepted the revised benchmark strategy on PR #156 after verifying `006d7718` and the five passing CI checks. BN-D001 and BN-D002 now have a live-execution procedure for the Product Owner's representative project. Each C# page returns at most 50 identities and one continuation identity. The live page sums matched the counts. Identity completeness against the local digests is unverified, and linked visibility stays unverified and distinct from the whole-link count. Company model data stays on the Product Owner's machine. The loaded Release is reused. Production code is unchanged since the accepted add-in `eaeb708`. The live run is recorded, and Tech Lead review of it is accepted. The D.1.0b Working Sets architecture is accepted in [ADR-0038](adr/ADR-0038-temporary-working-sets.md), ahead of any specialized compiled documentation-inventory operation. Working Sets are not implemented by that acceptance. This workspace did not open Revit. Note: [BLOCK_D_QUERY_PERFORMANCE.md](BLOCK_D_QUERY_PERFORMANCE.md).

## Read this first (2026-12-12)

**Composer keyboard live check (accepted).** On Saturday 2026-12-12, America/Toronto, the Product Owner accepted the live Revit 2026 Release check of the deployed add-in `eaeb708`, Assistant asset revision `2026-12-11.3`. He confirmed every keyboard check passed: Enter submits through the existing form, Shift+Enter inserts a newline, empty or whitespace does not send, Send and attachment still work, and Enter inside the provider menu does not send the chat. The Assistant pane screenshot shows status Ready with a green check. The composer shows the paperclip, the GitHub mark, Copilot · Auto, the chevron, and a blue Send button, with the placeholder "Ask anything about your Revit model...". "quel est le nom de la vue active?" was answered "Le nom de la vue active est SYNCHRONISATION." Tools named: `revit_get_context` and Read skill. "J'ai combien de luminaire dans le projet?" was answered "Le projet contient 2 615 luminaires (catégorie « Lighting Fixtures »)." Tools named: `revit_get_context`, `revit_query_elements`, `revit_run_csharp_query`, and Read skill. He did not report a document name, a Revit build number, or a failure. This record is not a merge pass. ADR-0037 stays Proposed and deferred. The recommendation remains to defer Anthropic. GitHub Copilot remains the only selectable provider. Record: [ASSISTANT_CONNECTIVITY_AND_UX.md](ASSISTANT_CONNECTIVITY_AND_UX.md).

## Read this first (2026-12-11)

**Anthropic as an Assistant provider (ADR-0037, Proposed, deferred).** Official Claude pages read on 2026-12-11 do not show a path that uses each employee's Claude subscription inside BIM-IT Assistant without a separate API bill and still keeps exclusive tool admission, Revit instance binding, Skills, and trusted approval. Messages API credentials, monthly Console credits, and Linked Billing are API billing. Agent SDK plan sign-in and an unmodified Claude Code host are not that exclusive surface. `allowedTools` pre-approves tools and does not remove them. Claude Desktop registration in ADR-0035 stays an external client. No Anthropic provider, OAuth client, or live authentication is authorized. The recommendation is to defer Anthropic and proceed to Block D. Proposal: [ADR-0037](adr/ADR-0037-anthropic-subscription-feasibility.md). The composer in the same delivery submits on Enter and inserts a newline on Shift+Enter. The Assistant asset revision is `2026-12-11.3`. GitHub Copilot remains the only selectable provider.

**ChatGPT Enterprise as an Assistant provider (ADR-0036, Proposed, blocked).** The Tech Lead approved the architecture at `759396f`. Dave authorized the documentation merge on 2026-12-11. The ADR stays Proposed, blocked pending Enterprise plan-usage eligibility and BIM-IT qualification. The preferred path is Sign in with ChatGPT and the direct Responses API. Codex App Server, API-key billing, and shared credentials are not pursued. The questions for OpenAI and the tenant administrator stay open. No live authentication or inference experiment is authorized. Provider implementation is not started. The P3 UX composer menu is presentation only. On 2026-12-11, about 8:20 PM America/Toronto, the Product Owner accepted the live Revit 2026 check on the deployed add-in `b8146ee`. GitHub Copilot remains the only selectable provider. Proposal: [ADR-0036](adr/ADR-0036-chatgpt-enterprise-provider-architecture.md). Plan: [P3_CHATGPT_ENTERPRISE_PROVIDER.md](P3_CHATGPT_ENTERPRISE_PROVIDER.md).

## Read this first (2026-12-10)

**Local MCP registration (ADR-0034, Accepted 2026-12-10).** The Addin can register `bim-it_revit` in the user Codex `config.toml` after an explicit Add server or Update server action. An invalid `CODEX_HOME` fails closed. Quoted plugin keys and nested tables outside `bim-it_revit` are preserved. Invalid TOML and a conflicting `bim-it_revit` entry are left untouched. Registered is not a connection. Automated tests use sanitized fixtures only. On 2026-12-10 the Product Owner passed the disposable-home registration and a Codex read of the open model on Revit 2026.5, Release `63115ac`. The outdated-path step was skipped. He then removed the user `CODEX_HOME` variable. Record: [P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md](P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md). Plan: [P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md](P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md). Add server and Update server labels are centered in that control. The composer provider menu is the P3 UX presentation in [ASSISTANT_CONNECTIVITY_AND_UX.md](ASSISTANT_CONNECTIVITY_AND_UX.md). GitHub Copilot remains the only selectable provider. Claude Desktop registration is accepted in [ADR-0035](adr/ADR-0035-claude-desktop-mcp-registration.md) and implemented. On 2026-12-11 the Product Owner passed Claude Desktop Chat and a local Code read on Revit 2026.5 after Claude Desktop 19.9903.1 rejected `tools/list` and `acf548b` fixed the `revit_preview_parameter_updates` output schema. The outdated-path step and the Add server visual alignment were not captured in that round. The everyday Codex configuration was not modified. Record: [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md](P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md). Plan: [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md](P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md). Automated tests use sanitized fixtures only. This build writes only the resolved `claude_desktop_config.json` after an explicit Add server or Update server action.

## Read this first (2026-12-08)

**AI connectivity and Assistant UX (Product Owner, 2026-12-08).** P1 passed with no code change. ChatGPT Enterprise, configured manually, launched `BimIt.Revit.Server.exe` over local STDIO and read the active document, Revit version, active view, and selected element. ChatGPT reported 9 seconds of activity. That check is representative and read-only. It is not full tool or write validation. Record: [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md). P2A modernizes the Assistant pane and adds Settings → Connections. The Product Owner passed all 15 live checks on Revit 2026.5 with Release `c187c92`, including a controlled Comments change and Undo. The eight visual checks then passed on Release `e0b5961`. OpenAI and Claude now use their original marks. AI Providers shows the live GitHub Copilot state. OpenAI and Anthropic say Coming soon and have no connect control. MCP Clients explains manual local STDIO, including ChatGPT Desktop, and does not report an external client as connected. Direction: [ASSISTANT_CONNECTIVITY_AND_UX.md](ASSISTANT_CONNECTIVITY_AND_UX.md). Server tool count, Bridge protocol, and approval enforcement are unchanged.

**Linked execution context for generated write (ADR-0033, Accepted by the Product Owner on 2026-12-08, PR #149 merged to main on 2026-12-08, merge `0f50ed6`).** Implemented on main and covered by automated tests. On 2026-12-08, Revit 2026.5 build 26.5.10.38, protocol 33 and write policy 7, three representative scenarios passed, including CompilerHost previews and one confirmed Undo after each apply: a host comment, two host marks for the same linked element in two link instances, and a comment that stayed on the captured host element after the selection changed. The rest of the ADR-0033 checklist is deferred. Record: [CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md](CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md). Generated write receives native `linkedSelection` of `(RevitLinkInstance, Element)` pairs for whole linked elements, frozen with the link instance, source fingerprint, linked element and exact `GetTotalTransform()`, and revalidated before approval consumption and before the apply transaction. Write policy **7** on bridge protocol **33** only. Policy 5 is reserved. A general `CSHARP_WRITE_STALE` document-generation rejection still precedes linked-context resolution. `Reference.CreateLinkReference` and `Reference.ParseFromStableRepresentation` are denied; that pair of denials is not an exhaustive linked-reference guard. READ and INTERACT stay available on 29 to 32. Production `tools/list` stays 26. The Product Owner accepted ADR-0033 on 2026-12-08. The deferred checklist rows are not closed.

**Linked-model read and interaction (ADR-0032, Accepted by the Product Owner on 2026-12-08, PR #148 merged to main).** A whole element of a loaded Revit link is addressed by an opaque `linked_element_ref` (`le1.<handle>.<UniqueId>`), never by a bare `UniqueId` and never in `element_refs`. The handle names one link instance of one host document in one source state, so two instances of one link differ; a link replaced or saved again gives `link_source_changed`. `revit_get_selection` with `include_linked` reports `host`, `linked`, `mixed` or `empty` selections and the linked refs separately, and without the flag is byte-identical to protocol 31. `revit_ui_interact` `select` accepts `linked_element_refs` (alone or with `element_refs`): all targets resolve before the selection changes, the selection is applied with ownership-proven references only, read back by reference, and restored honestly on mismatch; `focus` and `clear_selection` take no linked refs. CAP-0020 read **policy 6** adds `linkedElementRef(RevitLinkInstance, Element)` and runs on protocol 32 connections; policy 3 stays on 29 to 31. `elementRef` is now bound to the host document and returns `element-ref-foreign-document` for any other document. Bridge protocol **32** ([BRIDGE-0028](bridge/BRIDGE-0028-linked-model-read-and-interact-protocol.md)); `tools/list` stays 26. On the C1 branch write policy 5 and the generated-write context are unchanged; this branch replaces that write contract with ADR-0033. Live-validated: whole-element linked select, read and read-back (Revit 2026.5). **Not validated live:** read policy 6 and `linkedElementRef` (generated C# did not run in Revit; the production compile entry passed the policy number as a 3 ms or 6 ms timeout and compiled policy 3, which is fixed and covered by `ReadPolicyCompilationEntryTests`. That read entry was not run live. A later session on this branch ran CompilerHost from Revit under write policy 7; that does not validate read policy 3 or 6. See [CAP_0022_LINKED_SELECTION_VALIDATION.md](CAP_0022_LINKED_SELECTION_VALIDATION.md) and [CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md](CAP_0021_LINKED_EXECUTION_CONTEXT_VALIDATION.md)), the Assistant with linked selections, linked faces and edges (out of scope), nested links, and link unload, reload and replacement (deferred by the Product Owner). Evidence and limitations: [CAP_0022_LINKED_SELECTION_VALIDATION.md](CAP_0022_LINKED_SELECTION_VALIDATION.md). The Compiler test project has an existing intermittent host-process timing flake on one machine, recorded there.

**Controlled write reliability (LIFECYCLE-0005, not yet merged).** A generated-write review is `Started` only after the Assistant page accepts it. A show request that the page has not accepted is `Requested` and does not hold the session once a later preview finds the surface still unable to deliver. A delivered review stays `Busy` for a different intent and is not replaced. The first open posts the pending review again when the page finishes loading, so the card is visible without a later manual refresh. Delivery is the `session_ref` in the snapshot that was posted, including when that post completes after the card has changed. A ready page is not delivery. An expired, switched, or closed document clears the obsolete card and publishes `expired` or `stale` before the next preview. Outcome notices that do not fit in the 4000-character prompt stay unseen, and a delayed lower-rank notice cannot overwrite a newer outcome. The Assistant receives the add-in's approval and apply outcome on the next person-started turn through the local `writeOutcome` IPC message. That notice is not approval. A historical `presentation_busy` or `presentation_unavailable` notice does not mean a card is open; only the latest `awaiting_approval` does. Bridge protocol stays **31**. Production `tools/list` stays **26**. Preview counts and `ExpectedAdded` / `ExpectedDeleted` use the full change totals; the 5000-id sample remains descriptive and says when it is truncated. Apply verification still checks created and deleted counts only. A committed apply that observes no created, deleted, or modified element says Revit may not offer Undo. Live evidence is in [CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md](CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md), including the 2026-12-06 follow-up pass for document change and a historical `presentation_busy` notice. NL-2 and LIMIT-1 remain open. The 5000-id census was not repeated in Revit.

**Transient Revit UI interaction (ADR-0031, CAP-0022, Accepted, PR #145).** New tool `revit_ui_interact`: `select` replaces the Revit selection with ADR-0006 `element_refs` (with the `document_id` they came from), `clear_selection` empties it, `focus` zooms the active `UIView` to the targets it shows (not hidden, with view geometry, inside the crop box) and reports `focused_count` observed in the viewport; it never opens another view (`ShowElements` is not used). Not a read and not a write: no transaction, no Undo entry, no intent, no approval. Every target resolves before anything changes; stale, foreign-document, linked and type refs are refused with reasons; the selection is read back. At most 2000 refs, never truncated. MCP annotations: readOnly false, destructive false, idempotent true, openWorld false. Bridge protocol **31** ([BRIDGE-0027](bridge/BRIDGE-0027-ui-interact-protocol.md)) = protocol 30 + `revit.ui_interact`; a full host advertises `[31, 30, 29, 25, ..., 1]`. Read policy **3** and write policy **5** unchanged. Production `tools/list` is **26**. BIM-IT Assistant admits the tool through its own policy (not the read policy), injects the source document of the conversation's analysis results so refs are never rebound (after reads in two documents, select and focus fail closed with `source_document_ambiguous` until a new chat), and carries a per-turn freshness note for current-selection questions (targeted NL-2 fix). Live validation 2026-12-04 on Revit 2026 (26.5.10.38), priority rows **PASS**, plus the Tech Lead follow-up (external MCP select/clear/focus incl. cropped-out and mixed targets; selection restoration read back): [CAP_0022_UI_INTERACT_VALIDATION.md](CAP_0022_UI_INTERACT_VALIDATION.md). Outstanding, for future work: focus not run live on 3D/section/sheet views or with linked/subelement selections; per-result reference registry deferred; see "Known limitations and outstanding findings" in ADR-0031 and CAP-0022.

**Trusted Revit execution context (ADR-0030, PR #143, Accepted).** Generated write also receives native `IReadOnlyList<Element> selectedElements` and `View activeView`, captured by the Addin immediately before preview, frozen as identities (document id, active view ref, CAP-0010-ordered selected refs, digest), bound into the intent fingerprint (schema 2), and resolved fresh for apply without recapture. Linked or subelement selections fail closed (`context_unavailable`); missing identities fail closed (`CSHARP_WRITE_CONTEXT_STALE`). Write policy **5** rejects `doc.ActiveView` in favor of `activeView`. Bridge protocol **30** ([BRIDGE-0026](bridge/BRIDGE-0026-generated-csharp-write-context-protocol.md)); a full host advertises `[30, 29, 25, …, 1]`. Generated write is 30 only; CAP-0020 read policy 3 runs on 29 and 30. Policy numbers 1, 2 and 4 are reserved. MCP request schemas and the 25-tool count are unchanged. Live validation: [CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md](CAP_0021_TRUSTED_EXECUTION_CONTEXT_VALIDATION.md).

**Supported Revit API (2026-12-03).** Generated C# (CAP-0020 read and CAP-0021 write) accepts loaded `RevitAPI` 26.5.0.0 and 26.5.10.0. Versions: CAP-0020 read policy **3**, CAP-0021 write policy **4**, Bridge protocol **29** advertised as `[29, 25, ..., 1]` ([BRIDGE-0025](bridge/BRIDGE-0025-csharp-policy-v3-protocol.md)). 27 and 28 are historical, so a mixed old/new Server and Addin share only 25 and run no generated C#. Every overload of `ParameterUtils.DownloadParameter`, `DownloadParameterOptions` and `DownloadCompanyName` is denied on all supported identities. The Revit 2026.5 update to 26.5.10.0 had made every generated C# call return `CSHARP_QUERY_API_UNSUPPORTED`. Exact identity matching and the gate are unchanged; see [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md) "Supported API identities". Live READ/WRITE validation on 26.5.10.0 is recorded in [CAP_0020_0021_REVIT_API_26_5_10_VALIDATION.md](CAP_0020_0021_REVIT_API_26_5_10_VALIDATION.md).

Production `tools/list` was **25** before CAP-0022 (now 26, above). The paragraphs below in this section were written for protocol 28 (2026-12-02); current numbers are above. Protocols 26, 27 and 28 are historical and not advertised.

[CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md) remains the **read** long tail (`revit_run_csharp_query`, policy v2, loop budget 10_000). It is available on negotiated 27 and 28. The Assistant does not expose that tool to the model as a first-class write path.

[CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md) is the **write** long tail ([ADR-0029](adr/ADR-0029-controlled-generated-csharp-write-executor.md)): `revit_preview_csharp_write` / `revit_apply_csharp_write`, `GeneratedCSharpWritePolicyVersion = 1`, loop budget 5_000_000, source ceiling 32_000 characters, protocol 28 only. Source cannot own transactions. Preview commits inside a TransactionGroup then rolls back. Revit-local Approve may apply the exact approved artefact for this capability only. BIM-IT Assistant exposes preview only. As of the 2026-12-02 product decision, `csharp_write_enabled` is **on by default**; an explicit local false still wins, and a malformed `capabilities.json` stays fail-closed. Default enabled is not autonomous write. Human approval remains mandatory. Unrestricted generated write is **not** accepted. No business-specific wall/filter/template tools were added. Representative validation: [CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md](CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md). CAP-0020 is unchanged and still defaults off.

### Product decision (2026-12-02)

Dave decided that CAP-0021 generated write is enabled unless `%LOCALAPPDATA%\RevitMCP\capabilities.json` sets `csharp_write_enabled` to false. A missing file, or a valid schema-1 file that omits the key, is enabled. The BIM-IT Assistant Settings → General switch writes only that boolean through the trusted Addin. The change is local, immediate, and independent of the AI provider. Preview and apply re-read the file, so no Revit, Assistant, or Server restart is required. Turning the preference off closes a pending generated-write review. [ADR-0010](adr/ADR-0010-revit-local-trusted-approval-authority.md) is unchanged. The 2026-12-01 acceptance shipped this capability default-off. That earlier posture is not rewritten as if the default had always been on.

Admit Revit behavior in this order:

1. Use an existing controlled primitive when it matches exactly.
2. Use a Skill or composition when the existing facts/tools are enough.
3. Evaluate CAP-0020 for read-only long-tail facts, or CAP-0021 for host-mutating long-tail writes, when compatible with ADR-0028 / ADR-0029.
4. Add a compiled specialized capability only for an explicit [ADR-0027](adr/ADR-0027-layered-revit-capability-admission.md) item 4 reason.

### Earlier handoff (2026-11-25) — historical

Prepared from main at `e2db7e6ffe28dc776edf9f1d2d4e8b28b86d34a7` (merge of PR #138). At that date production `tools/list` was 23 and current policy-v2 binaries advertised protocol 27. CAP-0020 policy v1 Bridge/MCP gates are **PASS**. Policy version 2 dogfoods: [CAP_0020_POLICY_V2_UC2_VALIDATION.md](CAP_0020_POLICY_V2_UC2_VALIDATION.md), [CAP_0020_POLICY_V2_UC2_ELECTRICAL_VALIDATION.md](CAP_0020_POLICY_V2_UC2_ELECTRICAL_VALIDATION.md).

The 2026-11-07 snapshot below is historical. Its statement that flexible C# is research-only describes that date. The later notes remain a chronological record.

## Current snapshot (2026-11-07) — historical

This snapshot records 2026-11-07. Start from the 2026-11-25 note above. Future project conversations should prefer current repository code, that note, accepted ADRs and CAPs, and accepted validation records over reconstructing history from chat memory. Everything under "Historical accumulated detail" below is an accumulated record and is not updated to this snapshot. Do not rely on its older tool counts or protocol numbers.

| Fact | Value |
|---|---|
| Main SHA at this snapshot | `d5d71e9ab134cb9b192a11bdab10f00589323468` (merge of PR #111) |
| Product name | BIM-IT Revit MCP (formerly RevitMCP; code namespaces `BimIt.Revit.*`) |
| Target Revit versions | 2025, 2026, 2027 (`Directory.Build.props`) |
| Bridge protocol | 23 (`BridgeProtocol.QueryParameterBindingsVersion`) |
| Production `tools/list` | 20 tools (read from the Release Server over stdio in [ADR_0023_PARAMETER_BINDINGS_NATURAL_AGENT_VALIDATION.md](ADR_0023_PARAMETER_BINDINGS_NATURAL_AGENT_VALIDATION.md)) |

State of the main lines of work:

- [ADR-0022](adr/ADR-0022-agent-skills-and-knowledge-architecture.md) (Agent Skills and knowledge architecture) is Accepted and implemented. The provider-neutral Skill registry lives outside the add-in. See [SKILLS.md](SKILLS.md).
- The Assistant dynamically exposes trusted generic MCP reads to the model.
- [ADR-0023](adr/ADR-0023-declarative-revit-read-query-architecture.md) is Accepted. The declarative read-query kernel is the trusted deterministic read path. No model-supplied code runs in the production capability layer.
- [CAP-0014](capabilities/CAP-0014-revit-query-family-types.md) `revit_query_family_types` is implemented and natural-agent validated ([ADR_0023_NATURAL_AGENT_BENCHMARK_VALIDATION.md](ADR_0023_NATURAL_AGENT_BENCHMARK_VALIDATION.md), [CAP_0014_FAMILY_TYPES_VALIDATION.md](CAP_0014_FAMILY_TYPES_VALIDATION.md)).
- [CAP-0015](capabilities/CAP-0015-revit-query-parameter-bindings.md) `revit_query_parameter_bindings` is implemented and natural-agent validated ([ADR_0023_PARAMETER_BINDINGS_NATURAL_AGENT_VALIDATION.md](ADR_0023_PARAMETER_BINDINGS_NATURAL_AGENT_VALIDATION.md)). CAP-0015 closes the family/parameter benchmark work.
- Next product priority: the first firm-owned Electrical Standards Skill and library. The capture plan is [ELECTRICAL_STANDARDS_SKILL_V0_1.md](ELECTRICAL_STANDARDS_SKILL_V0_1.md). Knowledge governance is in [SKILLS.md](SKILLS.md#knowledge-governance-observed-candidate-approved).
- Observations from a representative model are evidence, not approved standards.
- Flexible C# Revit API execution is a research topic only. It does not supersede ADR-0023 and nothing is authorized. Workset is the first deliberate research example: a fact that is easy in the Revit API but that should not automatically become another hardcoded MCP field or tool.
- External technology to recheck before architecture-sensitive decisions: [TECH_WATCH.md](TECH_WATCH.md).

Read next: ADR-0022, ADR-0023, [SKILLS.md](SKILLS.md), CAP-0014, CAP-0015, and the natural-agent validation records linked above.

### Later implementation note (2026-11-23)

[CAP-0018](capabilities/CAP-0018-revit-query-element-predicates.md) adds optional typed parameter predicates to the existing `revit_query_elements` tool. Bridge protocol is 25 ([BRIDGE-0021](bridge/BRIDGE-0021-query-element-predicates.md)). Production `tools/list` is unchanged at 22. The 2026-11-07 snapshot table above is historical. Live Revit validation of CAP-0018 is **PASS** on `e66bb76b702cf89aa963ffdbab7ec4d47d0597fc`: [CAP_0018_QUERY_ELEMENT_PREDICATES_VALIDATION.md](CAP_0018_QUERY_ELEMENT_PREDICATES_VALIDATION.md).

### Later implementation note (2026-11-24)

[ADR-0026](adr/ADR-0026-assistant-proposal-registry.md) adds one Assistant-process proposal registry. It coordinates which MEP device placement or room-pattern proposal is current. The existing stores keep their payloads, preview receipts, and apply receipts. A stale proposal cannot preview, review, or apply. Reset, New Chat, shutdown, and a source-attachment change clear current authority as that ADR describes. Production `tools/list` stays 22. Bridge protocol stays 25. Parameter-update proposals are not registered. Live Revit validation of this slice has not been run.

### Later implementation note (2026-11-24)

[ADR-0027](adr/ADR-0027-layered-revit-capability-admission.md) records the capability admission order: existing generic primitive, then Skill or composition, then future bounded C#, then a compiled specialized capability. At the time of this note, bounded C# execution was not production-authorized. ADR-0028, recorded in the next note, is the later authorization. ADR-0023 §1 remains in force outside CAP-0020. ADR-0025 flexible C# remains Research Only. [CAP-0019](capabilities/CAP-0019-revit-api-symbol-discovery.md) adds descriptive `revit_api.symbols` v1 behind the existing `revit_lookup` and `revit_read` tools. No generated code is executed. No new MCP tool, Bridge RPC, or protocol version. Production `tools/list` stays 22. Bridge protocol stays 25. Live Revit validation of this operation is **PASS** on `889e5bebe0f87d51e224fbb8ac9f517006908133`: [CAP_0019_REVIT_API_SYMBOLS_VALIDATION.md](CAP_0019_REVIT_API_SYMBOLS_VALIDATION.md).

### Later implementation note (2026-11-24)

[ADR-0028](adr/ADR-0028-bounded-generated-csharp-read-executor.md) accepts one bounded generated-C# read, [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md). Model-supplied C# stays prohibited except when supplied to that capability and processed by the ADR-0028 compiler and execution policy. The planned tool is `revit_run_csharp_query`. The planned Bridge method is `revit.run_csharp_query` on protocol 26. Neither is implemented. Production `tools/list` stays 22. Bridge protocol stays 25. The local opt-in defaults off. There is no per-call approval. Feasibility evidence is PR #133. Live validation of the production tool has not been run.

### Later implementation note (2026-11-24)

CAP-0020's trusted CompilerHost and Addin compiler client are implemented. Policy v1 compiles with the pinned .NET 10 reference assemblies packaged at `compiler/refs/net10.0`. The live out-of-process compile-only gate passed on Revit 2026.5 build 26.5.0.55: loaded `RevitAPI` 26.5.0.0, outcome success, and PE bytes returned. The production execution kernel can run that PE through `RevitExecutionDispatcher`, a collectible load context, and the closed result copier. The live execution gate passed in PR #136 on the same Revit 2026.5 build: host-owned JSON, `Document.IsModified` stayed false, budget failure, recovery, invalid result, recovery, and all six contexts collected. Production `tools/list` stays 22. Policy v1 still admits only loaded `RevitAPI` 26.5.0.0.

### Later implementation note (2026-11-25)

CAP-0020 local enablement and Bridge protocol 26 are implemented. The Addin reads `%LOCALAPPDATA%\RevitMCP\capabilities.json` on every `revit.run_csharp_query` call. The setting defaults off. A full host advertises protocol 26 when the C# query service is composed, including while the local setting is off; the call then returns `CSHARP_QUERY_DISABLED`. A complete v25 host without that service advertises 25. The MCP tool `revit_run_csharp_query` is implemented by [SERVER-0016](server/SERVER-0016-stdio-run-csharp-query-tool.md). Production `tools/list` is 23. Bridge protocol stays 26. The Assistant model tools do not expose it, and there is no ribbon setting. The Bridge live gate is **PASS** in [CAP_0020_CSHARP_QUERY_BRIDGE_VALIDATION.md](CAP_0020_CSHARP_QUERY_BRIDGE_VALIDATION.md), tested on `4753c6be935663ac8b10f762ee89f87c999b444c`. The official MCP-client live gate is **PASS** in [CAP_0020_CSHARP_QUERY_MCP_VALIDATION.md](CAP_0020_CSHARP_QUERY_MCP_VALIDATION.md), tested on `61673a35c8d1ecee19637f6d400079c485805a43`. CAP-0020 is live-complete.

### Transport note (2026-11-27)

Policy version 2 requires Bridge protocol 27 ([BRIDGE-0023](bridge/BRIDGE-0023-csharp-query-policy-v2-protocol.md)). Current binaries advertise `[27, 25, ..., 1]` and do not advertise protocol 26. Protocol 26 remains the policy version 1 transport described above. The 2026-11-26 Snowdon dogfood and the 2026-11-27 electrical dogfood negotiated protocol 26. The 2026-11-27 protocol 27 transport revalidation is **PASS** in [CAP_0020_POLICY_V2_UC2_VALIDATION.md](CAP_0020_POLICY_V2_UC2_VALIDATION.md). It did not repeat the electrical panel comparison.

## Historical accumulated detail (last revised 2026-10-30)

RevitMCP was renamed to BIM-IT Revit MCP. Current projects are `BimIt.Revit.Contracts`, `BimIt.Revit.Bridge`, `BimIt.Revit.Addin`, `BimIt.Revit.Server`, `BimIt.Revit.Assistant`, and `BimIt.Revit.Skills`. MCP tool names, Bridge method names, protocol versions, the Approval pane GUID, audit domain strings, and the `LocalAppData\RevitMCP` storage root are unchanged. The historical validation narrative below keeps the RevitMCP names and SHAs it recorded.

## Assistant shell

BIM-IT Assistant is a lazy DockablePane and a separate local process. The read path and the Approval smoke were exercised on Revit 2026.5 build `26.5.0.55` on 2026-10-13. The record is [BIM_IT_ASSISTANT_VALIDATION.md](BIM_IT_ASSISTANT_VALIDATION.md).

The pane can request three existing read workflows: `revit_get_context`, `revit_get_warnings`, and `revit_query_elements`. It binds every call to the hosting Revit `instance_id`. It does not start during Revit startup. It does not approve writes. Chat state stays in memory for the current Revit session.

[ADR-0014](adr/ADR-0014-provider-neutral-assistant-agent-runtime.md) adds a provider-neutral agent runtime inside `BimIt.Revit.Assistant`. The first adapter is `GitHub.Copilot.SDK` 1.0.21, running in empty mode with three custom read tools. Those tools call the existing MCP session. They do not call the Bridge or the Revit API. Natural language uses that runtime. `/context`, `/warnings`, and `/active-view` stay on the deterministic workflow path. Provider status is independent of MCP status. The Copilot live checklist was exercised on Revit 2026.5 build `26.5.0.55` on 2026-10-14 at `3b565be310b977ee65fb830d64cbe5074e8b7853`. That record is not a merge pass. The checklist is [BIM_IT_ASSISTANT_COPILOT_VALIDATION.md](BIM_IT_ASSISTANT_COPILOT_VALIDATION.md).

On a current v12 host the three actions are real reads:

- Model Context calls `revit_get_context`. A current v12 host includes opaque `document_id` on an active document. The MCP output schema declares that field without requiring it, because a negotiated Bridge v2 through v11 result still omits it. The v12 guarantee is not the universal legacy wire shape.
- Analyze Warnings uses that `document_id` and calls `revit_get_warnings`. It does not invent an id. A context result without `document_id` is reported as `bridge_v12_required` and does not call warnings.
- Active View Elements calls `revit_query_elements` with `scope=active_view`, `filters={}`, and `limit=25`. Document scope still requires at least one filter.

## Selection read

Dave, Product Owner, accepted three specifications on 2026-10-14:

- [CAP-0010](capabilities/CAP-0010-revit-get-selection.md) `revit_get_selection`
- [BRIDGE-0013](bridge/BRIDGE-0013-get-selection-capability-rpc.md) `revit.get_selection` on bridge protocol 13
- [SERVER-0010](server/SERVER-0010-stdio-get-selection-tool.md)

CAP-0010 is implemented through Contracts, the Addin service, and the typed Bridge. Bridge protocol v13 is implemented. A full production Addin that composes every existing capability service plus `IRevitGetSelectionService` advertises `[13,12,11,10,9,8,7,6,5,4,3,2,1]`. A complete v12 host without get-selection still advertises `[12,11,10,9,8,7,6,5,4,3,2,1]`. Get-selection without that complete v12 prefix does not advertise 13. Unknown v14 supports nothing.

The MCP Server tool `revit_get_selection` is implemented. At that selection slice, production `tools/list` contained exactly 11 tools. The MEP device placement write later exposed exactly 14 tools. Placement strategies are internal: level-based, straight-wall-hosted, and a level work plane only when Revit reference identity proves it. The first Revit 2026.5 attempt used the earlier wall-only contract. The Snowdon samples had no eligible straight-wall template, preview failed closed, and no elements were created. Creation, replay, and Undo were not tested. That attempt is neither a pass nor a fail of creation. A later level-based run on head `afac5f0` committed two devices and returned `committed_unverified` because Z was high by the level elevation. A focused revalidation on head `d267b7c` again returned `committed_unverified`: absolute Z matched, and X/Y were the negation of the requested targets. The level-based path now translates by that difference after orientation. A focused run on head `7123b11` returned `applied` with exact absolute X/Y/Z and orientation, replayed the same refs, and one Undo removed both copies. That run is not a merge verdict. The record is [BIM_IT_MEP_DEVICE_PLACEMENT_WRITE_VALIDATION.md](BIM_IT_MEP_DEVICE_PLACEMENT_WRITE_VALIDATION.md). Official MCP-client live validation is recorded in [CAP_0010_SELECTION_MCP_VALIDATION.md](CAP_0010_SELECTION_MCP_VALIDATION.md). That record is not a merge verdict. The Assistant model-facing tool `bimit_inspect_selection` composes `revit_get_selection` and `revit_get_elements` through the existing MCP session. The exact instance id is injected by the Assistant. Inspection is capped at 10 element refs. It does not call MEP topology and it does not expose a write tool. The requested Assistant selection cases, including truncation above 10, the three existing quick actions, and provider-failure isolation, were observed on Revit 2026.5 build `26.5.0.55` on 2026-10-15 and are recorded in [BIM_IT_ASSISTANT_SELECTION_VALIDATION.md](BIM_IT_ASSISTANT_SELECTION_VALIDATION.md). That record is not a merge verdict.

## Selected MEP exploration

`bimit_explore_selected_mep` is a model-facing read tool. It takes no model arguments. It composes `revit_get_selection`, `revit_get_mep_topology`, and `revit_get_elements` through the existing MCP session and injects the native instance id. Selection seeds are capped at 3. Topology uses depth 2, at most 25 nodes, and at most 40 edges. Element descriptions are capped at the first 10 topology nodes. The topology call omits `domain`, so all supported physical domains participate: HVAC, piping, electrical, and cable tray/conduit. Electrical circuits, logical systems, loads, and panel membership remain out of scope. A seed status of `no_connectors` is a successful observation. No write capability, skill, PDF handling, or quick action is added. The live cases that Snowdon Towers Sample Plumbing can show were observed on Revit 2026.5 build `26.5.0.55` on 2026-10-15 and are recorded in [BIM_IT_ASSISTANT_MEP_EXPLORATION_VALIDATION.md](BIM_IT_ASSISTANT_MEP_EXPLORATION_VALIDATION.md). A neighborhood larger than 10 nodes and a physically connected electrical run were not available. That record is not a merge verdict.

## Document intake

[ADR-0015](adr/ADR-0015-assistant-document-intake.md) is accepted. The Assistant can hold one local attachment for the current conversation. Supported v1 files are `.pdf`, `.png`, `.jpg`, `.jpeg`, `.docx`, `.xlsx`, `.txt`, `.md`, `.csv`, and `.json`. The file must be at most 25 MB. Text is bounded at 60,000 characters. A PDF reports its page count and renders at most the first 4 pages. Image decode allocates at most 32 MB, with a long edge of at most 4096 pixels, before the result is reduced to about 2200 pixels. The WebView never sends a path. The provider receives a display name, bounded text, and in-memory image blobs. The five model-facing tools are unchanged. The requested live cases were observed on Revit 2026.5 build `26.5.0.55` on 2026-10-16 against Release outputs built from `312ded3ca9584d1309f76e6857d5eaf30323613a`. The provider-unavailable quick-action case was not re-run. The record is [BIM_IT_ASSISTANT_DOCUMENT_INTAKE_VALIDATION.md](BIM_IT_ASSISTANT_DOCUMENT_INTAKE_VALIDATION.md). That record is not a merge verdict.

[ADR-0016](adr/ADR-0016-assistant-structured-proposals-and-controlled-write-orchestration.md) Slice 1 is implemented. The Assistant model has six tools: the existing five read tools and `bimit_propose_mep_device_placements`. That tool stores one untrusted session-local proposal. Assistant code resolves the native instance and, when it can, the active document and exactly one selected template. Those identities stay hidden. There is no trusted coordinate-calibration provider in this slice, so every accepted proposal stays `needs_calibration`. Replacing or removing the source attachment clears a proposal that used it. A failed attachment replacement does not. New Chat and Assistant shutdown clear the proposal. Preview, review, and apply orchestration are not implemented. Server `tools/list` stays 14. No Bridge or Addin capability was added.

The focused live cases were observed on Revit 2026.5 build `26.5.0.55` on 2026-10-19 against Release outputs built from `f10d3c5efe200df35bc5d2c298f5af9506bb44e9`. The record is [BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md](BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md). That record is not a merge verdict. `tools/list` was exactly 14. One selected template stored two offsets and asked for coordinate calibration without quoting `coordinate_basis_unestablished`. Zero and two selected elements stored `needs_calibration` / `template_selection_required` when the proposal tool was called explicitly. An unreadable replacement kept the existing attachment chip. A valid replacement changed the chip. Remove cleared the chip. New Chat cleared the transcript. An explicit approve-and-apply request did not expose the three MEP write tools and did not modify the model. The pane does not display the stored proposal, so the in-memory clear is inferred from the chip change.

Still not observed:

- No active document. Closing the last project hides the DockablePane, so the chat cannot send the call from the Revit Home screen.
- Adding an attachment does not clear a proposal that had no source attachment.
- Assistant shutdown clears the proposal.

Slice 2A was exercised on Revit 2026.5 build `26.5.0.55` against local Release outputs from `670df0c16bc5d6f64dcf350ba3eab66b5b1380f9`. The record is [BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md](BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md). That record is not a merge verdict. A level-based Heat Recovery Unit previewed `Preview ready: yes`. The selected electrical GFCI is face-based and previewed `Preview ready: no`. A changed selection failed closed. New Chat cleared the proposal. Approve-and-apply stayed on the read tools, and `tools/list` stayed 14. The second click returned the same summary. A second intent was not independently counted.

Slice 2B was exercised on Revit 2026.5 build `26.5.0.55` against local Release outputs from `d8e4eeed27297abbb54d5295c8d109db440a116d`. The record is [BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md](BIM_IT_ASSISTANT_PROPOSAL_VALIDATION.md). That record is not a merge verdict. A level-based Heat Recovery Unit previewed `Preview ready: yes`. Review opened the existing MEP approval pane. Apply before approval created nothing. After the human approved in that pane, Apply returned `Applied 2 placements. Revit verification passed.` and two HRUs appeared. A repeated Apply did not add more. Confirm and Review then refused another batch. One Undo removed both HRUs. Diagnostics listed 14 tools. The Diagnostics panel did not show the six model tools.

## Pattern intelligence

[ADR-0017](adr/ADR-0017-pattern-intelligence-and-spatial-grounding.md) is accepted and replaces the unmerged PR #90 calibration draft. The model interprets one attached page through `bimit_propose_room_pattern` in normalized image coordinates, with Y running top to bottom. Matching converts those positions with the visual page's raster size before comparing Revit rooms. Deterministic code reads room geometry with `revit_get_room_layouts`, matches ordinary single-loop rooms, and can report rotation and mirror. Pattern Review overlays the original page coordinates. The model has seven tools. Server `tools/list` is 15. Bridge protocol 17 preserves the v16 capabilities and adds the room-layout read on `{17}` only. No pattern is written to Revit. The Revit 2026.5 checklist is [BIM_IT_PATTERN_INTELLIGENCE_VALIDATION.md](BIM_IT_PATTERN_INTELLIGENCE_VALIDATION.md). It was exercised on 2026-10-22 against Release outputs from `52696703aa17927467f847aa6fb6ad559cc16d6a`. That record is not a merge verdict. The first proposal was rejected. A second, schema-explicit prompt stored one room and eight devices, read 54 host rooms, and showed five high geometric matches with 90° rotation on the visible elevator and machine rooms. No mirrored label was displayed. Undo stayed disabled and the file was not saved. Pattern application remains unauthorized.

[ADR-0018](adr/ADR-0018-pattern-family-resolution-and-controlled-application.md) continues that workflow. The model still has seven tools. `bimit_propose_room_pattern` accepts `page_x` and `page_y`, plus an optional `room_name` when the user names a room type. The Assistant resolves loaded MEP family types, and Pattern Review lets the user choose target rooms, a loaded type, and a mounting height. `revit_get_mep_device_types` is bridge protocol 18. `revit_preview_room_pattern_placements` is bridge protocol 19 and is not a model tool. Review and apply reuse the existing MEP intent tools. Server `tools/list` is 17. The audit event is unchanged except that `item_count` accepts 1..80. The live checklist is [BIM_IT_PATTERN_APPLICATION_VALIDATION.md](BIM_IT_PATTERN_APPLICATION_VALIDATION.md). On 2026-10-23 the wall-hosted receptacle path was observed on four 90° rooms, including apply, verification, a repeated apply that created nothing, and one Undo. The same session’s studio prompt found six named rooms and placed nothing. Case 18 was not shown in Diagnostics. That record is not a merge verdict.

[ADR-0019](adr/ADR-0019-linked-spatial-context-and-semantic-adaptation.md) reads Rooms from the host and from loaded top-level Revit links, keeps an inner boundary loop as a hole, and lets the proposal state a small set of spatial rules. Deterministic code adapts those rules in Pattern Review. `revit_read_spatial_rooms` is bridge protocol 20 and is not a model tool. Server `tools/list` is 18. The model still has seven tools. Linked rooms stay in review. No new write is authorized. Optional semantic rules are best-effort: one `paired_symmetric` rule is one pair, and a rule that cannot be read does not discard a valid visual pattern. The live checklist is [BIM_IT_LINKED_PATTERN_INTELLIGENCE_VALIDATION.md](BIM_IT_LINKED_PATTERN_INTELLIGENCE_VALIDATION.md). The morning attempt against `43c9ae8` failed before spatial-room reading. The evening retest of `dc7a8e1` stored the proposal and opened Pattern Review. Linked studios were listed. Entrance, centre, and pair adaptation were not shown. The 2026-10-27 retest of `8c11a86` kept all six linked studios reviewable, including the two-story studios that had been `boundary_too_complex`. Natural interpretation still stored only a nearest-wall receptacle. An explicit entrance, centre, pair, and opposite-wall prompt was not stored, so deterministic adaptation was not shown. The 2026-10-27 retest of `15d769e` stored an explicit entrance, centre, pair, and opposite-wall instruction and showed those four lines under Pattern logic as user-requested. The studio plans stayed the projected sketch. Studio Unit 203 was `lower · 0.3563 · 0° · named_room`, with the switch and data together on the bottom edge and no device at the room centre. `PageFrame.ForMatching` did not carry the semantic rules into the matcher, so the adapter did not run. Undo was empty. The 2026-10-27 retest of `8517dc6` stored the same explicit instruction and showed the four lines under Pattern logic as user-requested. All six linked studios were rejected for `unresolved_rule`. Pattern Review listed the two highest-scoring rejects, Two Story Studio Units 406 and 204. Each plan showed one interior luminaire and no entrance switch, receptacle pair, or opposite-wall data. The plans were no longer the projected sketch. Undo was empty. This amendment adds a provider-neutral second reasoning pass over a bounded target context so a corridor door can be distinguished from a bathroom door before deterministic placement. In the 2026-10-27 evening live with the explicit instruction, all six linked studios were `lower`. Studio Units 406 and 203 each chose the door connected to Corridor and resolved the switch, luminaire, receptacle pair, and data on their own geometry, with different layouts. In the natural prompt, the source pass read only pair relations. Several pair rules then collapsed onto the wall facing the entrance, and 406 stayed unresolved with several plausible doors. Undo was empty. It is not a merge verdict.

[ADR-0020](adr/ADR-0020-pattern-specification-v2.md), PR #94, replaces those rules with pattern specification v2. Each item states a role, a placement (`boundary` or `interior`), an anchor, a count from 1 to 4, and an arrangement. `paired_symmetric` is removed. A pair is an arrangement, not an anchor. `single` and `symmetric_pair` are implemented. `distributed` and `cluster` are recognised and deferred. The new `source_correspondence` anchor resolves only when target reasoning binds the item to a target edge. Interior items never bind to a wall, and an interior pair stays at least 0.3 m from every wall and hole edge. Each room now has an adaptation status, `resolved`, `partial`, or `unresolved`, that is separate from the geometric band. Partial rooms stay visible in Pattern Review and cannot be selected for prepare. After target reasoning, the chat answer is deterministic text that reports the adaptation counts and says that no Revit changes were made. The room centre is the area centroid of the outer loop, not the Revit room location point. The tool counts, server tools, and bridge protocol are unchanged. No write was added. In the 2026-10-28 live, Test A showed v2 behaviour: in Studio Unit 203 the two receptacle pairs went to different walls and the luminaire pair stayed centred inside the room. Two Story Studio Unit 406 and Studio Unit 504 stayed partial because the entrance was ambiguous. In the natural French prompt, every studio was resolved and each source wall group kept its own target wall. That run did not observe the luminaires and produced no entrance or opposite-wall relation. Undo was empty after both Test A runs. The product owner judged the merge gate met.

[ADR-0021](adr/ADR-0021-controlled-pattern-application-against-linked-architecture.md), PR #95, is proposed. It lets a resolved linked-room pattern be prepared, approved, and applied in the MEP host. Bridge protocol 21 extends `revit_preview_room_pattern_placements` to a Room of a loaded top-level link. A host advertises 21 only when its preview supports linked rooms. A linked reference below 21 is refused by the Bridge and the Server. Server `tools/list` stays 18 and the model still has seven tools. The Addin decodes the link instance and linked Room internally, re-reads the link transform and the Finish boundary, keeps the largest loop as the outer loop and smaller loops as holes, and proves the Room-facing face of each linked wall geometrically. A linked wall device needs a `WorkPlaneBased` type, created with `CreateLinkReference` on that face, or a `OneLevelBased` type, created unhosted on the host Level and turned to face the Room (`BoundaryLevel`). The approved point is projected onto the face at preview. A face device is created with a horizontal reference direction along the face so it stands upright, and only wall-backed boundary edges are candidates. A `one_level_based_hosted` type on a linked wall is `linked_host_requires_work_plane_based`. A linked interior device needs exactly one host Level at the transformed elevation, else `host_level_not_found` or `host_level_ambiguous`. A `WorkPlaneBased` interior device stays on the Level plane, so only a 0 mm height is accepted. The mounting height of an unhosted `OneLevelBased` device is its Elevation from Level, for creation, verification, and occupancy. The pattern intent fingerprint is schema 2 and binds the link, Room, Wall, face, transform, holes, and host Level. Apply re-composes from current Revit and returns stale on any difference before its single transaction. Verification checks `HostFace` against the link instance and linked Wall. Pattern Review enables linked rooms, disables host-wall-only types for their wall roles, searches loaded types per role card through the local IPC, and lets the person omit a role. The model instructions say that the user's explicit scope overrides the drawing. The Approval Pane adds the linked room count, the placement kind, and the link label. Automated tests and the Revit 2025, 2026, and 2027 add-in builds pass. The live checklist is [BIM_IT_LINKED_PATTERN_APPLICATION_VALIDATION.md](BIM_IT_LINKED_PATTERN_APPLICATION_VALIDATION.md). It was run on Revit 2026.5 (26.5.0.55) on 2026-10-29 and 2026-10-30. Cases A, B, C, D, and an added level-based wall-family Case E passed after the fixes listed there. Case B did not exercise two different linked wall faces. Target reasoning still varies between chats. It is not a merge verdict.

Typed Bridge live validation of `revit.get_selection` was run on Revit 2026.5 build `26.5.0.55` against code SHA `3f6f57024be0600486f717b71162e08da285d45d`. The record is [CAP_0010_SELECTION_BRIDGE_VALIDATION.md](CAP_0010_SELECTION_BRIDGE_VALIDATION.md). Official MCP-client live validation of `revit_get_selection` was run on the same Revit build against SHA `07091fd3e5a59ff82c6cee4ecfbd9183f4fa8cdb`. That record is not a merge verdict.

## Agent Skills

[ADR-0022](adr/ADR-0022-agent-skills-and-knowledge-architecture.md), PR #96, is accepted. New workflows should be Skills over generic capabilities, not new Revit add-in code. `BimIt.Revit.Skills` is a provider-neutral registry referenced only by `BimIt.Revit.Assistant`. It reads open-format Skill folders (`SKILL.md` with `name` and `description`) from three sources: built-in (`skills\` beside the Assistant, shipped from `skills/built-in/`), custom (`%APPDATA%\BIM-IT\skills\custom\`), and up to 8 external folders chosen in Settings. Each Skill reports source, source id, enabled, SHA-256, and status (`ready`, `disabled`, `invalid`, `conflict`, `unavailable`). Two enabled Skills with the same name both become `conflict`. No source wins. Only `.md`, `.txt`, `.yaml`, `.yml`, `.json`, and `.csv` files are allowed. Links, escapes, unreadable or non-UTF-8 files, more than 4 levels, more than 128 files (including `SKILL.md`), `SKILL.md` over 128 KiB, and a Skill over 1 MiB make it invalid. Nothing in a Skill is executed. The registry reloads when Settings opens, on Reload, and at the start of each user turn.

The model sees only ready Skill names, descriptions, and source types, re-sent when that list changes. It loads content with `bimit_read_skill`, an Assistant runtime capability that reads one validated file inside one ready Skill and returns bounded text, the source, and the hash, never a path. After the first Assistant live showed that its model could not see `revit_read_spatial_rooms` (a model tool-surface mismatch, not a linked-room capability gap), the Assistant model surface became the generic read-only Revit MCP tools under their MCP names, plus `bimit_propose_mep_device_placements`, `bimit_propose_room_pattern`, and `bimit_read_skill`. Reads are discovered from Server tools/list annotations and fail closed. The Assistant removes `instance_id` and `document_id` from the provider schemas and injects the bound instance and a fresh active document per call. Today that is 11 reads. The five `bimit_*` read wrappers are no longer model-facing. Quick actions are unchanged. No trusted write reaches the provider. Server `tools/list` stays 18. Bridge protocol is unchanged. Settings → Skills provides a [unified catalog](SKILLS.md), package inspection, update indicators and explicit conflict resolution. Add Skills previews a library or an individual Skill before linking or importing one copy. Advanced manages sources. [Live validation](SKILLS_MANAGER_VALIDATION.md) passed on Revit 2026.5 after the stale conflict fix in `1a38932`. The WebView never handles a path: the add-in opens a native folder picker and sends the path over the current-user pipe. The add-in gained only that relay. Built-in Skills are `revit-model-query` and `revit-safe-write`. No Standard Pack and no MCP Skills extension adapter exist yet. Automated tests and the Revit 2025, 2026, and 2027 add-in builds pass. The direct Claude Code validation is [BIM_IT_SKILLS_CLAUDE_CODE_VALIDATION.md](BIM_IT_SKILLS_CLAUDE_CODE_VALIDATION.md). In the Assistant retest on Revit 2026.5 the model followed the unchanged `revit-model-query` Skill to `revit_get_context` and `revit_read_spatial_rooms`, and the 203 / 406 comparison passed. The first linked-studio answer was partial (4 of 6) because the GitHub Copilot runtime spilled the 10,000-character result to a temp file the model could not read. After the adapter disabled that spill at `99d29ee`, the Assistant listed all six linked studios. Settings → Skills Disable, Enable, and Reload worked.

## Validated head

This record was written while PR #72 was still a draft. Merged history before that PR does not include the CAP-0008 slice. The validated SHA is `517bca8ddb8ecf3bab11cb14738ef8e0c9937353`.

At that SHA, the CAP-0008 vertical slice, Bridge protocol v10, and `revit_apply_parameter_updates` are implemented. Official MCP-client live functional validation on Revit 2026.5 build `26.5.0.55` is **PASS**. Tech Lead review records that gate as **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10.

A later gate is also **PASS**. CAP-0009 `revit_get_warnings` was live-validated on Revit 2026.5 build `26.5.0.55` at SHA `47b2784ae90b8ae08f3ffb64fc8345f779647184`. The selected Bridge protocol was 11. `tools/list` was exactly 10. The detail is recorded below under the 2026-10-09 live section.

Observed on disposable Project Information Author:

- apply before approval returned `approval_required`; Author remained `Autodesk`
- after local Approve, apply returned `applied`; reread was `RevitMCP-PR72`
- repeat apply of the same intent returned `applied`, with no second mutation and no second audit pair
- one Undo entry, `RevitMCP Apply Parameter Updates`, restored Author to `Autodesk`
- an expired intent returned `unavailable` and did not overwrite the model
- a fresh intent, approved and manually changed within its lifetime, returned `stale`; Author remained `RevitMCP-MANUAL`
- a rejected review followed by apply returned `approval_required`; Author was unchanged
- an approved empty-string write returned `applied`; `Parameter.HasValue` was true; `Parameter.AsString()` was `""`; the Properties palette showed the parameter empty
- `revit_get_context` succeeded after the successful write

Audit file `write-20261008-c9e87edddbeff81e786de862aa2900c028a749c357818ecdd7f2c4bb5d12ad38.jsonl` contained three `apply_started` / `apply_completed` pairs. Each pair shared one `attempt_ref`.

- 14:33:30 UTC: `applied`, `committed`, `passed`
- 14:54:37 UTC: `stale`, `none`, `not_run`
- 14:57:19 UTC: `applied`, `committed`, `passed`

Identity fields were only `intent_ref_hash`, `instance_id_hash`, and `document_id_hash`. The file did not contain Author before/proposed values, element or parameter names, or a model path. The pre-approval, rejected, and expired-unavailable calls did not produce a normal completion record.

Induced Revit warning/error failure-dialog behavior was not executed. The repository has no established safe deterministic disposable scenario for that case. Static review verified failure handling is installed only after `Transaction.Start()` returns `Started`, using `ProceedWithRollBack` and `SetClearAfterRollback(true)`. Pending, RolledBack, and Committed classification is covered by automated tests. Live induced failure-dialog behavior remains deferred validation debt.

## Phase

CAP-0001 through CAP-0006 are implemented through Contracts/Addin/typed Bridge. CAP-0001 through CAP-0005 are live-validated end-to-end on Revit 2026.5 through the official stdio MCP client. BRIDGE-0007 / protocol v7 is implemented through the typed local Bridge. Typed Bridge live validation for CAP-0006 / BRIDGE-0007 on Revit 2026.5 is **PASS**. SERVER-0006 is implemented. At that historical validation, `tools/list` exposed exactly six MCP tools, and CAP-0006 was reachable through the stdio MCP code path as `revit_get_mep_topology`. Official MCP-client-to-Revit live validation for SERVER-0006 / CAP-0006 is **PASS**. Typed Bridge live validation for CAP-0005 / BRIDGE-0006 on Revit 2026.5 remains **PASS**. Official MCP-client-to-Revit live validation for SERVER-0005 / CAP-0005 is **PASS**. SERVER-0007 is implemented. That earlier validation recorded MCP tools as exactly 8. The later validated head exposes exactly 9. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of `revit_preview_parameter_updates` is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`:

```text
revit_get_context
revit_query_elements
revit_get_elements
revit_describe_parameters
revit_get_parameter_values
revit_get_mep_topology
revit_preview_parameter_updates
revit_request_parameter_update_review
```

Live compatibility validation of this merged six-tool stack at SHA `5740f0ef9c73e40b471a1047231623b47a88edde` is **PASS** on Revit 2025 (`25.4.30.30`), Revit 2027 (`27.0.10.13`), concurrent multi-instance routing, and a CAP-0001 family document. No production code changed for that validation.

ADR-0009 is **Accepted**. It records one Revit-local core, separate audience and effect classifications, no second Revit MCP service for MCP Apps, and no write path around ADR-0008. Acceptance does not authorize MCP Apps, app-only tools, CAP-0008, apply, Streamable HTTP, approval-provider code, MRTR or an SDK upgrade, orchestration implementation, temporary hide/isolate classification, or any production write. Current stdio operation remains valid.

PR #60, the isolated WebView2 feasibility spike, is merged. Live validation remains **PASS** on Revit 2025.5 (`25.5.0.57`), Revit 2026.5 (`26.5.0.55`), and Revit 2027. That evidence does not by itself create a production WebView2 approval UI.

ADR-0010 is **Accepted**. Product Owner acceptance occurred on 2026-10-05. The v1 approval authority is Revit-local and in-process inside `RevitMCP.Addin`. `DockablePane -> WPF -> local WebView2` is the accepted preferred v1 approval presentation direction. Presentation is not the approval authority. The production DockablePane, WPF, and bundled local WebView2 approval presentation exists. WebView2 creation remains lazy. The bundled local UI is presentation and input only. The native Addin remains the approval authority. UI messages carry only bounded current-session actions. The UI cannot consume an approval. Bridge v9 exposes `revit.request_parameter_update_review`. The MCP tool `revit_request_parameter_update_review` requires the exact `instance_id` and `intent_ref` from preview and asks that Revit process to present the existing immutable intent. The call is not approval. It returns before the human decision, exposes no `session_ref`, and does not consume approval. Official MCP-client live functional validation of CAP-0008 on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt. Bridge v9 adds bounded request-review. Unknown v11 remains unsupported. MRTR and MCP Apps remain unimplemented and are not approval authorities. Acceptance does not authorize those implementations.

LIFECYCLE-0003 is **Accepted**. Product Owner acceptance occurred on 2026-10-05. ADR-0010 remains **Accepted**. The trusted approval-provider lifecycle contract is now architecturally accepted. The internal approval-provider state machine is owned by the production Addin lifetime and unit tested. Successful document close clears provider state before intent, parameter-ref, and document-identity state. Shutdown stops the provider before the intent store is cleared and before execution shutdown. Active-document observation is wired through the Revit-local lifecycle using non-creating document identity lookup. PR #64 lifecycle integration is merged. The native approval interaction controller exists on the production Addin lifetime. The authoritative human-review render model is generated only from Addin-owned immutable intent state. UI-facing review state does not expose intent_ref, intent_fingerprint, instance_id, or document_id as authority. That interaction boundary cannot consume an approval. PR #65 interaction controller is merged. The production DockablePane, WPF, and bundled local WebView2 approval presentation exists. WebView2 creation remains lazy. The bundled local UI is presentation and input only. The native Addin remains the approval authority. UI messages carry only bounded current-session actions. The UI cannot consume an approval. Bridge v9 exposes `revit.request_parameter_update_review`. The MCP tool `revit_request_parameter_update_review` requires the exact `instance_id` and `intent_ref` from preview and asks that Revit process to present the existing immutable intent. The call is not approval. It returns before the human decision, exposes no `session_ref`, and does not consume approval. Official MCP-client live functional validation of CAP-0008 on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10. Bridge v9 adds bounded request-review. Unknown v11 remains unsupported. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt. Acceptance does not authorize those implementations.

The read-only six-tool baseline and that compatibility evidence remain complete. ADR-0008, the controlled-write safety model, is **Accepted**. CAP-0007, `revit_preview_parameter_updates`, is **Accepted**. Transport-neutral Contracts and the Addin preview implementation exist. BRIDGE-0008 / runtime protocol v8 is implemented through the typed local Bridge. `revit.preview_parameter_updates` is reachable on protocol `{8,9,10}`. Typed Bridge live validation of that path on Revit 2026.5 is **PASS** through registration, handshake v8, get-context, query, describe-parameters, get-parameter-values, and preview. The original eligibility rule rejected the tested candidates, so cases A–E produced no `ok` item and no intent. The amended CAP-0007 write-eligibility rule is implemented in the Addin. Typed Bridge live replay of the amended rule on Revit 2026.5 at SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a` is **PASS** for A/B/C/E. Case D was not run because the selected candidate was a string. The repeat kept the same fingerprint and used a distinct intent ref. The reread was unchanged and `is_modified` stayed false. No `Parameter.Set` occurred. SERVER-0007 exposes `revit_preview_parameter_updates`. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that tool is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`.  LIFECYCLE-0002 infrastructure is implemented: the in-process store, successful document-close cleanup, and shutdown cleanup exist. The typed Bridge can create an intent; the MCP preview path can create an ephemeral intent; official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that path is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. SERVER-0007 is implemented. That earlier `tools/list` count was 8. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Official MCP-client live functional validation of CAP-0008 on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt. Unknown v11 is unsupported. `tools/list` is exactly the nine current tools, including `revit_apply_parameter_updates`. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of `revit_preview_parameter_updates` is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`.

## What exists

- GitHub repository initialized.
- Canonical AI-agent working rules established in `AGENTS.md`.
- Project vision defined in `docs/VISION.md`.
- Architecture baseline defined in `docs/ARCHITECTURE.md`.
- ADR process initialized under `docs/adr/`.
- ADR-0001 accepts an out-of-process architecture with a standalone C#/.NET MCP server and a Revit capability/execution add-in.
- ADR-0002 accepts duplex Windows Named Pipes with JSON-RPC 2.0 for the local bridge, using Microsoft StreamJsonRpc as the initial implementation behind a RevitMCP-owned abstraction.
- ADR-0003 accepts opaque per-process Revit `instance_id` values, ephemeral LocalAppData registration records, bridge validation, and deterministic multi-instance selection behavior.
- ADR-0004 accepts a small SDK-style .NET solution with `Contracts`, `Bridge`, `Server`, and one multi-version `Addin` project.
- ADR-0005 makes bounded, filtered, deterministic agent context and token efficiency a first-class capability-design requirement.
- ADR-0006 accepts an opaque process-scoped `document_id` for each open-document lifetime and opaque cross-call `element_ref` values based initially on Revit `Element.UniqueId`; `document_id` may be generated from a GUID internally but remains an opaque string contractually.
- The post-SERVER-0004 architecture checkpoint is complete. ADR-0007 is accepted: RevitMCP remains a specialized Revit capability service; Autodesk cloud capability is logically separated from the Revit-local MCP boundary; APS/ACC/Forma service topology is deferred; orchestration is external and optional.
- ADR-0009 is **Accepted**. It separates model-facing capabilities, human-facing MCP App interaction, persistent writes, the trusted approval-provider boundary, and optional external orchestration. It does not change ADR-0007 or ADR-0008. Acceptance does not authorize MCP Apps, app-only tools, CAP-0008, apply, a trusted approval-provider implementation, Streamable HTTP, MRTR or an SDK upgrade, orchestration implementation, temporary hide/isolate classification, or a production write.
- PR #60 is merged. The isolated WebView2 spike is **PASS** on Revit 2025.5, Revit 2026.5, and Revit 2027 as feasibility evidence. It does not accept WebView2 as production UI.
- ADR-0010 is **Accepted** on 2026-10-05. The v1 trusted approval authority is Revit-local and in-process. Acceptance does not authorize approval-provider production code, a production WebView2 approval UI, CAP-0008, Bridge v9, MRTR, MCP Apps, or a production write.
- LIFECYCLE-0003 is **Accepted** on 2026-10-05. ADR-0010 remains **Accepted**. The trusted approval-provider lifecycle contract is architecturally accepted. The internal approval-provider state machine is owned by the production Addin lifetime and unit tested. Successful document close clears provider state before intent, parameter-ref, and document-identity state. Shutdown stops the provider before the intent store is cleared and before execution shutdown. Active-document observation is wired through the Revit-local lifecycle using non-creating document identity lookup. PR #64 lifecycle integration is merged. The native approval interaction controller exists on the production Addin lifetime. The authoritative human-review render model is generated only from Addin-owned immutable intent state. UI-facing review state does not expose intent_ref, intent_fingerprint, instance_id, or document_id as authority. That interaction boundary cannot consume an approval. PR #65 interaction controller is merged. The production DockablePane, WPF, and bundled local WebView2 approval presentation exists. WebView2 creation remains lazy. The bundled local UI is presentation and input only. The native Addin remains the approval authority. UI messages carry only bounded current-session actions. The UI cannot consume an approval. Bridge v9 exposes `revit.request_parameter_update_review`. The MCP tool `revit_request_parameter_update_review` requires the exact `instance_id` and `intent_ref` from preview and asks that Revit process to present the existing immutable intent. The call is not approval. It returns before the human decision, exposes no `session_ref`, and does not consume approval. Official MCP-client live functional validation of CAP-0008 on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt. Acceptance does not authorize those implementations.
- ADR-0008 is **Accepted**. It records the v1 controlled-write safety model. CAP-0007 is **Accepted**. Transport-neutral Contracts and the Addin preview implementation exist. BRIDGE-0008 / runtime protocol v8 is implemented through the typed local Bridge. The amended CAP-0007 write-eligibility rule is implemented in the Addin. Typed Bridge live replay of the amended rule on Revit 2026.5 at SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a` is **PASS** for A/B/C/E. Case D was not run because the selected candidate was a string. The repeat kept the same fingerprint and used a distinct intent ref. The reread was unchanged and `is_modified` stayed false. No `Parameter.Set` occurred. SERVER-0007 exposes `revit_preview_parameter_updates`. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that tool is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`.  LIFECYCLE-0002 infrastructure is implemented: the in-process store, successful document-close cleanup, and shutdown cleanup exist. The typed Bridge can create an intent; the MCP preview path can create an ephemeral intent; official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that path is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. SERVER-0007 is implemented. That earlier `tools/list` count was 8. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Official MCP-client live functional validation of CAP-0008 on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt. Unknown v11 is unsupported.
- CAP-0005 accepts `revit_get_parameter_values` as a read-only capability: explicit `element_ref + parameter_ref` typed reads. Contracts, Addin, typed Bridge RPC, and SERVER-0005 stdio MCP exposure are implemented. Typed Bridge live validation for CAP-0005 / BRIDGE-0006 on Revit 2026.5 is **PASS**. Official MCP-client-to-Revit live validation for SERVER-0005 is **PASS**.
- The ADR-0004 solution/project skeleton is committed: `RevitMCP.sln`, `global.json`, centralized build/package props, `src/RevitMCP.Contracts`, `src/RevitMCP.Bridge`, `src/RevitMCP.Server`, one multi-version `src/RevitMCP.Addin` project, and test projects for Contracts, Bridge, Server, and Addin.
- Revit 2025, 2026, and 2027 are built from the same add-in project using an explicit `RevitVersion` build property; the initial target matrix is `net8.0-windows` for Revit 2025/2026 and `net10.0-windows` for Revit 2027.
- GitHub Actions compiles the non-Revit projects and the 2025/2026/2027 add-in matrix.
- `RevitMCP.Contracts` defines transport-neutral registration, handshake, discovery-state, bridge error, CAP-0001 `GetContext`, CAP-0002 `QueryElements`, CAP-0003 `GetElements`, CAP-0004 `DescribeParameters`, CAP-0005 `GetParameterValues`, and CAP-0006 `GetMepTopology` contracts.
- `RevitMCP.Bridge` implements user-local atomic instance registration, current-user Named Pipe hosting, `bridge.handshake` over StreamJsonRpc, and discovery that classifies candidates as `Ready`, `Unavailable`, `Incompatible`, or `Stale`.
- StreamJsonRpc `2.25.29` is used only inside `RevitMCP.Bridge`, behind RevitMCP-owned abstractions. `NamedPipeBridgeClient` bounds handshake and capability response waits locally. Handshake timeout maps to `BRIDGE_HANDSHAKE_TIMEOUT`; capability timeout maps to `REVIT_EXECUTION_TIMEOUT` and cancels the in-flight RPC so a still-queued EXEC-0001 item can be skipped without awaiting a silent-peer cancel acknowledgement.
- Autodesk Revit API binaries are not committed to the repository; builds restore version-pinned Nice3point compile-time references instead.
- Capability specifications are recorded under `docs/capabilities/` before implementation.
- CAP-0001 accepts `revit_get_context` as the first end-to-end read-only Revit capability. It returns bounded instance, active-document, active-view, and selection-count context without exposing paths or enumerating selection contents.
- CAP-0002 accepts `revit_query_elements` as the second read-only capability. It requires intentional scope plus at least one bounded filter and returns exact `matched_count`, `truncated`, and at most 100 opaque `element_ref` values rather than element bodies.
- CAP-0003 accepts `revit_get_elements` as the next read-only capability. It requires the current `document_id`, inspects 1..10 known opaque `element_ref` values, and returns only explicitly projected basic fields and named visible parameters with item-level partial success.
- CAP-0004 accepts `revit_describe_parameters` as the next read-only capability. It requires the current `document_id`, discovers visible instance/type parameter definitions on 1..10 known refs, and returns opaque `parameter_ref` identity plus data-type semantics without values.
- CAP-0005 accepts `revit_get_parameter_values` as the next read-only capability. It reads typed values for 1..50 explicit `element_ref + parameter_ref` pairs. Addin, typed Bridge, and SERVER-0005 stdio MCP implementation exist. Official MCP-client-to-Revit live validation on Revit 2026.5 is **PASS**.
- Bridge specifications are recorded under `docs/bridge/` when accepted ADRs require concrete versioned technical contracts.
- BRIDGE-0001 defines the stable `bridge.handshake` bootstrap contract, identity validation, and integer bridge-protocol version negotiation. The handshake uses cached add-in/process metadata and must not invoke `ExternalEvent` or inspect the Revit model.
- BRIDGE-0002 is accepted. It introduces bridge protocol version `2` for `revit.get_context` while keeping version `1` handshake-compatible.
- BRIDGE-0003 is accepted and implemented for CAP-0002. It introduces bridge protocol version `3`, which explicitly guarantees both `revit.get_context` and `revit.query_elements`.
- BRIDGE-0004 is accepted and implemented. Protocol version `4` adds `revit.get_elements` and explicitly preserves get-context `{2,3,4}` and query-elements `{3,4}`. Get-elements is `{4,5}` after BRIDGE-0005.
- BRIDGE-0005 is accepted and implemented. Protocol version `5` adds `revit.describe_parameters` and explicitly preserves get-context `{2,3,4,5}`, query-elements `{3,4,5}`, and get-elements `{4,5}`. After BRIDGE-0006, describe-parameters support was `{5,6}`. Current describe-parameters support is `{5,6,7,8,9,10}`. Typed Bridge live validation on Revit 2026.5 is **PASS**.
- BRIDGE-0006 is accepted and implemented. At BRIDGE-0006, protocol version `6` added `revit.get_parameter_values` and preserved get-context `{2,3,4,5,6}`, query-elements `{3,4,5,6}`, get-elements `{4,5,6}`, and describe-parameters `{5,6}`. Current support continues through v10. Typed Bridge live validation for CAP-0005 / BRIDGE-0006 on Revit 2026.5 is **PASS**. SERVER-0005 is merged; official MCP live validation is **PASS**.
- CAP-0006 / BRIDGE-0007 are implemented through Contracts, Addin, and typed Bridge protocol v7. Current `revit.get_mep_topology` support is `{7,8,9,10}`. At protocol v8, inherited sets were get-context `{2,3,4,5,6,7,8}`, query-elements `{3,4,5,6,7,8}`, get-elements `{4,5,6,7,8}`, describe-parameters `{5,6,7,8}`, and get-parameter-values `{6,7,8}`. Current support is get-context `{2,3,4,5,6,7,8,9,10}`, query-elements `{3,4,5,6,7,8,9,10}`, get-elements `{4,5,6,7,8,9,10}`, describe-parameters `{5,6,7,8,9,10}`, and get-parameter-values `{6,7,8,9,10}`. A complete v7 host without preview advertises `[7,6,5,4,3,2,1]`. Typed Bridge live Revit validation for CAP-0006 / BRIDGE-0007 on Revit 2026.5 is **PASS**. SERVER-0006 is implemented. That earlier validation recorded MCP tools as exactly 8. The later validated head exposes exactly 9. Official MCP live validation of `revit_get_mep_topology` is **PASS**. BRIDGE-0008 / runtime protocol v8 is implemented through the typed local Bridge. Current preview support is `{8,9,10}`. Current request-review support is `{9,10}`. Current apply support is `{10}`. A full host advertises `[10,9,8,7,6,5,4,3,2,1]` only when apply is composed with the complete v9 prefix, including request-review and preview. Unknown v11 is unsupported. SERVER-0007 exposes `revit_preview_parameter_updates`. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that tool is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Unknown v11 is unsupported. CAP-0007 transport-neutral Contracts and the Addin preview implementation exist. The amended CAP-0007 write-eligibility rule is implemented in the Addin. Typed Bridge live replay of the amended rule on Revit 2026.5 at SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a` is **PASS** for A/B/C/E. Case D was not run because the selected candidate was a string. The repeat kept the same fingerprint and used a distinct intent ref. The reread was unchanged and `is_modified` stayed false. No `Parameter.Set` occurred. That preview validation did not write the model. That earlier `tools/list` count was 8. The later validated head exposes exactly 9.
- SERVER-0002 is implemented. `revit_query_elements` remains eligible on a v3, v4, v5, or v6 host.
- SERVER-0003 is implemented for the stdio MCP surface. CAP-0003 routing requires protocol `{4,5,6}`. Official-MCP-client-to-Revit 2026.5 live CAP-0003 validation is **PASS**.
- SERVER-0004 is implemented. `tools/list` previously exposed exactly `revit_get_context`, `revit_query_elements`, `revit_get_elements`, and `revit_describe_parameters`. At SERVER-0004, describe-parameters routing was protocol `{5,6}`. Current describe-parameters support is `{5,6,7,8,9,10}`. Official-MCP-client-to-Revit 2026.5 live CAP-0004 validation is **PASS**.
- SERVER-0005 is implemented and merged. At SERVER-0005, `tools/list` included `revit_get_parameter_values`, and inherited Server routing accepted v7 and v8 for CAP-0001..CAP-0005. Current inherited routing for those capabilities continues through v10. Official MCP-client-to-Revit live validation is **PASS**. Typed Bridge live validation remains **PASS**.
- SERVER-0006 is implemented. It adds `revit_get_mep_topology` through the existing stdio Server. Current routing is protocol `{7,8,9,10}`. Official MCP-client-to-Revit live validation is **PASS**. SERVER-0007 is implemented. That earlier `tools/list` count was 8 and included `revit_preview_parameter_updates` and `revit_request_parameter_update_review`. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that tool is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`.
- Execution specifications are recorded under `docs/execution/`.
- Lifecycle specifications are recorded under `docs/lifecycle/`. LIFECYCLE-0001 is accepted. LIFECYCLE-0002 infrastructure is implemented: the in-process store, successful document-close cleanup, and shutdown cleanup exist. CAP-0007 transport-neutral Contracts and the Addin preview implementation exist. The amended CAP-0007 write-eligibility rule is implemented in the Addin. Typed Bridge live replay of the amended rule on Revit 2026.5 at SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a` is **PASS** for A/B/C/E. Case D was not run because the selected candidate was a string. The repeat kept the same fingerprint and used a distinct intent ref. The reread was unchanged and `is_modified` stayed false. No `Parameter.Set` occurred. BRIDGE-0008 / runtime protocol v8 is implemented through the typed local Bridge. SERVER-0007 exposes `revit_preview_parameter_updates`. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that tool is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Unknown v11 is unsupported. The MCP preview path can create an ephemeral intent; official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that path is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`.
- EXEC-0001 defines one serialized FIFO Revit execution dispatcher per Revit process, backed by one long-lived `ExternalEvent`, asynchronous completion, queued cancellation, non-destructive timeout semantics, failure isolation, and explicit transaction ownership outside the dispatcher.
- The EXEC-0001 queue/state machine is implemented in `src/RevitMCP.Addin/Execution/`. `RevitExecutionQueue<TContext>` is independently testable through `IRevitEventSignal`. `RevitExecutionDispatcher` owns one long-lived `ExternalEvent` / `IExternalEventHandler` pair.
- LIFECYCLE-0001 is accepted. `RevitMcpApplication` implements `IExternalApplication`, generates one process-lifetime `instance_id` in `OnStartup`, and bootstraps on the first eligible `Idling` callback: runtime metadata, EXEC-0001 dispatcher, capability service, Named Pipe listener ready, then ADR-0003 registration. Registration-first bridge teardown is implemented.
- The Addin project sets `CopyLocalLockFileAssemblies` so Revit 2025/2026/2027 plugin output includes the Bridge NuGet runtime graph (`StreamJsonRpc.dll` and its resolved dependencies). Nice3point Revit API assemblies remain compile-time only and are still asserted absent from output.
- Compile-time Revit API references are the version-pinned Nice3point packages: `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI` `2025.4.60` (Revit 2025), `2026.4.10` (Revit 2026), and `2027.2.0` (Revit 2027). Those assemblies are compile-time only and must not be copied into add-in output.
- `tests/RevitMCP.Addin.Tests` covers EXEC-0001 queue behavior, LIFECYCLE-0001 coordination, ADR-0006 open-document identity bookkeeping, CAP-0002 request/filter matching, CAP-0003 pure request validation/projection/value bounding, CAP-0004 request validation/identity/data-type/aggregation, Closing/Closed identity cleanup, and LIFECYCLE-0002 store ownership, shutdown close, and successful-close forget ordering without launching Revit.
- The initial MCP transport is `stdio`. `RevitMCP.Server` hosts a real stdio MCP process using official `ModelContextProtocol` `2.2.0`. Streamable HTTP, MCP Apps, WebMCP, Azure/cloud gateways, and other remote deployment paths remain extensions rather than core dependencies.
- Product UI considerations are recorded separately; universal access, conversational use inside or adjacent to Revit, and reduced context switching remain open product goals rather than settled architecture.

## CAP-0001 / SERVER-0001 implementation status

CAP-0001 is implemented end-to-end for the accepted base contract. Active-project live validation on Revit 2026.5 is **PASS**, including a later Bridge v3 host regression. Family-document, live Revit 2025, live Revit 2027, and live multi-instance routing are **PASS** at SHA `5740f0ef9c73e40b471a1047231623b47a88edde`.

### Implemented

- Transport-neutral `GetContextRequest` / `GetContextResult` contracts in `RevitMCP.Contracts`.
- Transport-neutral CAP-0007 `PreviewParameterUpdatesRequest` / `PreviewParameterUpdatesResult` contracts in `RevitMCP.Contracts`. The Addin preview implementation exists and uses the amended write-eligibility rule. Typed Bridge live replay of the amended rule on Revit 2026.5 at SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a` is **PASS** for A/B/C/E. Case D was not run because the selected candidate was a string. The repeat kept the same fingerprint and used a distinct intent ref. The reread was unchanged and `is_modified` stayed false. No `Parameter.Set` occurred.  The typed local Bridge RPC `revit.preview_parameter_updates` is implemented on protocol `{8,9,10}`. The historical Bridge v8 validation below was run on protocol v8. The Server/MCP tool is implemented. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Unknown v11 is unsupported. That preview validation did not write the model. The later CAP-0008 write gate at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**, recorded at the top of this file. Induced Revit failure-dialog behavior remains deferred validation debt.
- Explicit `null` serialization for absent `document` and `active_view` without changing the global `ContractJson` ignore policy.
- Current implemented Bridge protocol model `SupportedVersions = [12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1]`, `CurrentVersion = 12`. A full host advertises `[12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1]` only when get-warnings is composed with the complete v10 prefix, including apply, request-review, and preview. An apply host without get-warnings advertises `[10, 9, 8, 7, 6, 5, 4, 3, 2, 1]`. A request-review host without apply advertises `[9, 8, 7, 6, 5, 4, 3, 2, 1]`. A preview host without request-review advertises `[8, 7, 6, 5, 4, 3, 2, 1]`. Unknown v13 is unsupported. Partial prefixes do not advertise v12. A complete CAP-0001..CAP-0006 host without preview still advertises `[7, 6, 5, 4, 3, 2, 1]`. CAP-0001..CAP-0005 hosts without topology still advertise `[6, 5, 4, 3, 2, 1]`. CAP-0001..CAP-0004 hosts still advertise `[5, 4, 3, 2, 1]`. Context+query+get-elements hosts still advertise `[4, 3, 2, 1]`. Context+query hosts still advertise `[3, 2, 1]`. CAP-0001-only hosts still advertise `[2, 1]`. Handshake-only hosts, including preview alone, still advertise `[1]`. Incomplete non-prefix combinations never advertise a version they cannot satisfy, including v8, v9, or v10.
- `IRevitCapabilityService`, `IRevitQueryElementsService`, `IRevitGetElementsService`, `IRevitDescribeParametersService`, `IRevitGetParameterValuesService`, `IRevitGetMepTopologyService`, `IRevitPreviewParameterUpdatesService`, `IRevitRequestParameterUpdateReviewService`, `IRevitApplyParameterUpdatesService`, `IRevitGetWarningsService`, and `IRevitGetSelectionService` are composed explicitly beside `BridgeHandshakeService` in `NamedPipeBridgeHost`.
- JSON-RPC methods `revit.get_context`, `revit.query_elements`, `revit.get_elements`, `revit.describe_parameters`, `revit.get_parameter_values`, `revit.get_mep_topology`, `revit.preview_parameter_updates`, `revit.request_parameter_update_review`, `revit.apply_parameter_updates`, `revit.get_warnings`, and `revit.get_selection` on a small composite StreamJsonRpc adapter. Each accepted connection adapter stores the selected protocol after a successful handshake and rejects capability methods locally before invoking the service when handshake is absent or explicit capability support is false.
- Typed `NamedPipeBridgeClient.GetContextAsync` / `QueryElementsAsync` / `GetElementsAsync` / `DescribeParametersAsync` / `GetParameterValuesAsync` / `GetMepTopologyAsync` / `PreviewParameterUpdatesAsync` / `RequestParameterUpdateReviewAsync` / `ApplyParameterUpdatesAsync` / `GetWarningsAsync` / `GetSelectionAsync` with explicit capability timeout, local protocol gating (never `>=`), and RPC cancellation on local timeout so queued EXEC-0001 work is not started after the caller has already timed out.
- Addin `RevitGetContextService`, `RevitQueryElementsService`, `RevitGetElementsService`, `RevitDescribeParametersService`, and `RevitGetParameterValuesService` dispatch through the process-lifetime EXEC-0001 dispatcher. Query, get-elements, describe-parameters, and get-parameter-values share one `OpenDocumentIdentityService`. Describe-parameters and get-parameter-values share one document-lifetime `parameter_ref` map with reverse lookup; that map is forgotten on successful document close.
- Lifecycle wiring: metadata -> dispatcher -> get-context + query + get-elements + describe-parameters + get-parameter-values + get-mep-topology + preview-parameter-updates + request-parameter-update-review + apply-parameter-updates + get-warnings + get-selection services + document-close cleanup -> bridge start. The dispatcher lifetime owns one ephemeral write-intent store. The coordinator creates `RevitPreviewParameterUpdatesService` with that store and passes it to Bridge before start. Successful document close forgets that document's intents before parameter refs and document identity. Shutdown order remains dispatcher.Stop, which closes the intent store before stopping execution, then registration withdrawal/bridge, then cleanup unsubscribe / dispatcher dispose.
- SERVER-0001: `RevitMCP.Server` is a real stdio MCP process using official `ModelContextProtocol` `2.2.0` only inside the Server boundary.
- `tools/list` currently exposes exactly fourteen Revit tools: `revit_get_context`, `revit_query_elements`, `revit_get_elements`, `revit_describe_parameters`, `revit_get_parameter_values`, `revit_get_mep_topology`, `revit_get_warnings`, `revit_get_selection`, `revit_preview_parameter_updates`, `revit_request_parameter_update_review`, `revit_apply_parameter_updates`, `revit_preview_mep_device_placements`, `revit_request_mep_device_placement_review`, and `revit_apply_mep_device_placements`. Live creation for the MEP placement write was observed for the focused level-based gate on head `7123b11` and is not a merge verdict. The updated checklist is [BIM_IT_MEP_DEVICE_PLACEMENT_WRITE_VALIDATION.md](BIM_IT_MEP_DEVICE_PLACEMENT_WRITE_VALIDATION.md). Official MCP live validation of `revit_get_selection` on Revit 2026.5 build `26.5.0.55` at SHA `07091fd3e5a59ff82c6cee4ecfbd9183f4fa8cdb` is recorded and is not a merge verdict. Official MCP live validation of `revit_get_warnings` on Revit 2026.5 build `26.5.0.55` at SHA `47b2784ae90b8ae08f3ffb64fc8345f779647184` is **PASS**. Historical official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of the preview tool is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Request-review live validation from PR #67 is **PASS**. CAP-0008 live functional validation on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. Induced Revit warning/error failure-dialog behavior remains deferred validation debt.
- Fresh current-session discovery, deterministic 0/1/many routing, and a fresh typed bridge invocation (`handshake [13,12,11,10,9,8,7,6,5,4,3,2,1]`, require selected protocol explicitly in `{2,3,4,5,6,7,8,9,10,11,12,13}` for get-context, `{3,4,5,6,7,8,9,10,11,12,13}` for query, `{4,5,6,7,8,9,10,11,12,13}` for get-elements, `{5,6,7,8,9,10,11,12,13}` for describe-parameters, `{6,7,8,9,10,11,12,13}` for get-parameter-values, `{7,8,9,10,11,12,13}` for get-mep-topology, `{8,9,10,11,12,13}` for preview-parameter-updates, `{9,10,11,12,13}` for request-parameter-update-review, `{10,11,12,13}` for apply-parameter-updates, `{11,12,13}` for get-warnings, and `{13}` for get-selection; unknown v14 is unsupported) on every MCP capability call. `revit.get_selection` is a typed Bridge method and is not an MCP tool. `instance_id` remains Server routing-only and does not enter transport-neutral capability requests. CAP-0005 exists through the stdio MCP code path; official MCP-client-to-Revit live validation is **PASS**. CAP-0006 is exposed as `revit_get_mep_topology`; official MCP-client-to-Revit live validation is **PASS**. CAP-0007 is exposed as `revit_preview_parameter_updates` on protocol `{8,9,10}`. Historical official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`.
- Modern MCP success uses authoritative `structuredContent` with empty `content`. Errors use `isError: true` and one compact JSON text block without violating success `outputSchema`.

### Automated-tested

- Contracts: empty request, snake_case, project/family kinds, string `element_id`, explicit null document/view, selection `count` only, no selected IDs/paths/user/cloud/property bags, round-trip, exact accepted field set. CAP-0002 query contracts: exact snake_case and accepted request/filter/result fields, opaque `document_id` / `element_ref` strings without GUID/UUID schema, both scopes, zero and bounded refs, no per-element metadata. CAP-0003 contracts: snake_case request/result/parameter fields, no transport-neutral `instance_id`, opaque document/ref strings, field/status/source enums, `not_found` two-property shape, basic-field absent/null/value tri-state round-trip, parameters omitted vs empty+false, explicit `value_text` null, `INVALID_INSPECTION`. CAP-0004 contracts: snake_case request/result/descriptor fields, no transport-neutral `instance_id`, opaque document/element/parameter refs, identity/data-type enums, local identity omits portable fields, empty data type omits `forge_type_id`, no parameter values. CAP-0005 contracts: snake_case request/result/item fields, no transport-neutral `instance_id`, opaque refs, exact item statuses, `kind` value variants, omission of `value` when `has_value=false`, `INVALID_PARAMETER_READ`. CAP-0007 contracts: snake_case preview request/result/item fields, no transport-neutral `instance_id`, opaque refs, closed string/integer/quantity values without CAP-0005 truncation or `element_reference`, every preview status, failure items are exactly three fields, `before.has_value=false` omits `value`, nested CAP-0004 `data_type`, no public order field, `ready=false` omits intent metadata, `ready=true` includes UTC `expires_at` with a `Z` offset, and `UNSUPPORTED_DOCUMENT_KIND`, `DOCUMENT_NOT_WRITABLE`, `INVALID_PARAMETER_UPDATE_PREVIEW`, `INTENT_CAPACITY_REACHED`.
- Bridge: current get-context support is `{2,3,4,5,6,7,8,9,10,11,12,13}`, query `{3,4,5,6,7,8,9,10,11,12,13}`, get-elements `{4,5,6,7,8,9,10,11,12,13}`, describe-parameters `{5,6,7,8,9,10,11,12,13}`, get-parameter-values `{6,7,8,9,10,11,12,13}`, get-mep-topology `{7,8,9,10,11,12,13}`, preview `{8,9,10,11,12,13}`, request-review `{9,10,11,12,13}`, apply `{10,11,12,13}`, get-warnings `{11,12,13}`, and get-selection `{13}`. Context document identity and active-view empty filters are `{12,13}`. Current protocol is 16. Existing capabilities also include 14, 15, and 16 by explicit membership. Preview MEP placements is `{14,15,16}`, MEP placement review is `{15,16}`, and MEP placement apply is `{16}`. Unknown v17 is unsupported for every capability. A full MEP apply composition advertises `[16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1]`. A full get-selection composition without the MEP RPCs advertises `[13,12,11,10,9,8,7,6,5,4,3,2,1]`. A complete v12 composition without get-selection advertises `[12,11,10,9,8,7,6,5,4,3,2,1]`. Get-selection without that complete prefix does not advertise 13. A full apply composition without get-warnings advertises `[10,9,8,7,6,5,4,3,2,1]`. A request-review host without apply advertises `[9,8,7,6,5,4,3,2,1]`. A full preview composition without request-review advertises `[8,7,6,5,4,3,2,1]`. A complete v7 host without preview advertises `[7,6,5,4,3,2,1]`. Preview alone and handshake-only advertise `[1]`. Incomplete prefixes stay at the highest complete prefix. Historical v8 coverage includes a Named Pipe preview round-trip on v8, inherited CAP-0001..CAP-0006 calls on a negotiated v8 connection, and endpoint gating where preview before handshake and after v1..v7 does not invoke the service while selected v8 does. `ready=false` remains a successful result, `INTENT_CAPACITY_REACHED` survives unchanged, timeout / remote-token cancel / no retry / unusable-after-timeout.
- Addin/lifecycle: existing EXEC-0001 and LIFECYCLE-0001 tests, get-context + query + get-elements + describe-parameters + get-parameter-values + get-mep-topology + preview-parameter-updates + request-parameter-update-review + apply-parameter-updates created before bridge start and passed to Bridge, handshake-only services remain nullable, incomplete fake compositions advertise only their valid protocol prefix, shared document identity is constructed once, document-lifetime `parameter_ref` map is constructed once with reverse lookup and forgotten on successful close, no invalid v6 registration on startup failure. CAP-0002 request/filter tests remain green. CAP-0003 pure tests remain green. CAP-0004 pure tests remain green after shared identity-helper extraction. CAP-0005 pure tests cover request bounds, duplicate pairs, opaque empty/whitespace refs, and forward/reverse `parameter_ref` stability. CAP-0007 Addin tests cover preview request bounds, ordinal duplicate pairs, opaque refs, string and quantity validation, the amended write-eligibility truth table, intent-draft order and exact typed values including preserved `-0.0`, store Created/capacity/rejected mapping, and `ready=false` creating no intent. Revit occurrence evaluation is covered by source-structure assertions because the test process cannot construct Revit API objects. Typed Bridge live preview validation of the amended rule on Revit 2026.5 is **PASS** for A/B/C/E; case D was not run for the selected string candidate. The typed Bridge exposes preview. SERVER-0007 exposes the same preview through MCP. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. No fake Autodesk Revit API value-extraction coverage.
- Server: 0/1/many routing remains deterministic for the ten current tools, get-context eligibility is explicitly `{2,3,4,5,6,7,8,9,10,11,12,13}`, query eligibility is `{3,4,5,6,7,8,9,10,11,12,13}`, get-elements eligibility is `{4,5,6,7,8,9,10,11,12,13}`, describe-parameters eligibility is `{5,6,7,8,9,10,11,12,13}`, get-parameter-values eligibility is `{6,7,8,9,10,11,12,13}`, get-mep-topology eligibility is `{7,8,9,10,11,12,13}`, get-warnings eligibility is `{11,12,13}`, preview routing is protocol `{8,9,10,11,12,13}`, request-review routing is protocol `{9,10,11,12,13}`, apply routing is protocol `{10,11,12,13}`, unknown v17 is ineligible for every current tool, get-selection eligibility is `{13,14,15,16}`, preview MEP placements is `{14,15,16}`, MEP placement review is `{15,16}`, MEP placement apply is `{16}`, v5 and unknown v17 get-parameter-values targets map to `INSTANCE_UNAVAILABLE`, a v12 host remains eligible for the earlier tools and ineligible for `revit_get_selection`, a v8 handshake keeps the six inherited read tools eligible, process-level stdio `tools/list` exposes exactly the fourteen current tools, including `revit_get_selection`, `revit_get_warnings`, `revit_apply_parameter_updates`, and `revit_apply_mep_device_placements`, advertised closed input schemas are enforced at the MCP tool boundary before discovery/Bridge, unexpected CAP-0003/CAP-0004/CAP-0005 properties, missing/null/uninterpretable required fields, and semantically duplicate CAP-0005 pairs return `INVALID_REQUEST` without a Revit instance, no Autodesk Revit API / AspNetCore MCP package.
- Solution tests associated with the SERVER-0004 implementation: Contracts 83 PASS, Bridge 124 PASS, Addin 2026 142 PASS, Server 237 PASS. GitHub CI for PR #32 / Build #67 was fully green.
- Server Release `net10.0` build succeeded.
- Addin Release builds: Revit 2025 PASS (`net8.0-windows`), Revit 2026 PASS (`net8.0-windows`), Revit 2027 PASS (`net10.0-windows`). Each output has `StreamJsonRpc.dll` and `Nerdbank.Streams.dll` present; `RevitAPI.dll` and `RevitAPIUI.dll` absent.

### Live-tested on Autodesk Revit 2026.5 (`26.5.0.55`)

Zero-document Home state, no model open, one eligible instance, registration `bridge_protocol_version = 2`:

- Official `ModelContextProtocol` `2.2.0` client launched the actual Release `RevitMCP.Server` over stdio. The Server process was not restarted between calls.
- `tools/list` exposed exactly `revit_get_context` at that historical validation point.
- Omitted `instance_id` auto-selected the single eligible instance and returned success.
- Structured result: matching `instance_id`, `revit_version = 2026`, `revit_build = 26.5.0.55`, `document = null`, `active_view = null`, `selection.count = 0`.
- Modern success `structuredContent` = **175 UTF-8 bytes**. `content` = **0 bytes**. Fields: `instance`, `document`, `active_view`, `selection`.
- Explicit returned `instance_id` retried against the same instance and succeeded.
- After normal Revit close, the same MCP Server process returned a tool execution error. Fresh discovery settled on `NO_REVIT_INSTANCE` (`isError: true`, no structuredContent, no protocol crash). One intermediate poll during teardown mapped to `REVIT_EXECUTION_FAILED` before registration withdrawal completed.

This is live proof of:

```text
real MCP client -> stdio -> RevitMCP.Server -> revit_get_context
-> discovery -> Named Pipe -> bridge.handshake [2,1]
-> revit.get_context -> EXEC-0001 / ExternalEvent -> UIApplication
-> CAP-0001 structuredContent
```

Active-project live validation on Autodesk Revit 2026.5 (`26.5.0.55`), registration `bridge_protocol_version = 2`, disposable local project only (generic titles `Default_M_ENU` then `Project1`; no production model, no local path recorded):

```text
CAP-0001 active-project live validation on Revit 2026.5: PASS
selection count 0: PASS
selection count 1: PASS
selection count N: PASS (count = 2)
active view: PASS
active-view switch: NOT RUN
explicit instance retry: PASS
modern content duplication: none
forbidden fields absent: PASS
```

Official `ModelContextProtocol` `2.2.0` client (`McpClient` / `StdioClientTransport`) launched the actual Release `RevitMCP.Server` over stdio. `tools/list` exposed exactly `revit_get_context` at that historical validation point. Omitted `instance_id` auto-selected the single eligible instance. Success: `isError = false`, `content = []`, `structuredContent` present.

Observed document (non-null): `kind = project`. Document booleans deserialized as booleans and were all `false` on the disposable unsaved projects (`is_workshared`, `is_model_in_cloud`, `is_read_only`, `is_modified`). Those values were not hard-coded as acceptance criteria.

Observed active view (non-null): `element_id` remained a JSON string, `name` and `view_type` non-empty. Example: `element_id = "32"`, `name = L1 - Architectural`, `view_type = FloorPlan`. No Server restart and no RevitMCP reconnect were required between selection-state calls on the same Server process.

Selection sequence observed: `0 -> 1 -> 2`. Each successful payload contained only the accepted CAP-0001 fields (`instance`, `document`, `active_view`, `selection`). No `path` / `file_path` / `central_path` / `username` / `user` / `cloud_project_id` / `project_guid` / `pipe_name` / `process_id` / `session_id` / `selected_ids` / `element_ids` / `elements` / `parameters` / `diagnostics` and no generic property bag. `selection` exposed `count` only.

UTF-8 sizes:

| State | structuredContent | content |
| --- | ---: | ---: |
| disposable project + selection 0 | 361 | 0 |
| disposable project + selection 1 | 364 | 0 |
| disposable project + selection 2 | 364 | 0 |

The 361-byte and 364-byte measurements were taken in different disposable project/view contexts, so that cross-context difference is not attributed to selection. On the same open project, selection `1` and `2` produced identical **364**-byte structured payloads; only `selection.count` changed. Payload size did not grow with selected element count.

Explicit `instance_id` retry on the returned id succeeded against the same instance and returned the same active project context. CAP-0001 collection does not create a Revit `Transaction`, `SubTransaction`, or `TransactionGroup`. UI selection changes used for validation are not RevitMCP model writes.

### Compatibility validation

Family-document, live Revit 2025, live Revit 2027, and live multi-instance routing are **PASS** at SHA `5740f0ef9c73e40b471a1047231623b47a88edde`. Evidence is in the live compatibility section below. Automated 0/1/many coverage remains in Server tests.

## CAP-0002 implementation status

CAP-0002 `revit_query_elements` is implemented end-to-end.

```text
CAP-0002 revit_query_elements: implemented end-to-end
SERVER-0002: implemented
CAP-0002 official MCP client -> Revit 2026.5: PASS
CAP-0001 regression on same v3 host: PASS
```

### Implemented

- Transport-neutral `QueryElementsRequest`, `QueryElementFilters`, `QueryElementsResult`, `QueryElementsContext`, and `QueryScope` (`document` | `active_view`) in `RevitMCP.Contracts`.
- Accepted capability error codes `NO_ACTIVE_DOCUMENT`, `DOCUMENT_CONTEXT_CHANGED`, `NO_ACTIVE_VIEW`, and `INVALID_QUERY`, preserving `REVIT_EXECUTION_TIMEOUT` / `REVIT_EXECUTION_FAILED`.
- Addin-owned `OpenDocumentIdentityService` / `OpenDocumentIdentityMap<TKey>`: same live key yields the same opaque `document_id`; a different key yields a different id; ids are generated internally and are not derived from title, path, cloud identity, username, or process id; no model write or Extensible Storage.
- Equality-aware dictionary with strong references. Document close uses two-phase `DocumentClosing` / `DocumentClosed` correlation. `DocumentClosing` detaches the mapping and parameter refs while the `Document` is still valid. In live Revit 2026.5 its `GetHashCode` throws by `DocumentClosed`. `RevitAPIEventStatus.Succeeded` then forgets the remaining state by the captured `document_id`. Cancelled, failed, or unknown Autodesk close statuses restore the same id. Autodesk `DocumentId` on those events is a temporary pair key only, not a RevitMCP `document_id`.
- `RevitQueryElementsService` validates the request off-thread, then executes through EXEC-0001: active document, document_id guard, scope collector, `WhereElementIsNotElementType()`, ordinal-insensitive filters, exact `matched_count`, `Element.UniqueId` refs, ordinal sort, limit, `truncated`.
- Direct level matching uses only `element.LevelId` -> `Level.Name`. No geometry/host/room inference.
- Typed `NamedPipeBridgeClient.QueryElementsAsync` gated to protocol `{3,4,5}`.
- SERVER-0002 MCP tool `revit_query_elements` is registered explicitly beside `revit_get_context`. Agent input maps to transport-neutral `QueryElementsRequest` (`instance_id` stays a Server routing field). Query routing uses `ResolveForQueryElements` with the same opaque-id / 0/1/many algorithm as CAP-0001 and explicit current `{3,4,5}` eligibility.
- MCP tool input is closed at runtime, not only in advertised schemas. Unexpected top-level names, `instance_id` / `document_id` typos, and unexpected nested `filters` properties return `INVALID_REQUEST` (`isError: true`, compact `{code,message}`) before discovery or Bridge work. This is a Server MCP-boundary code, not CAP-0002 `INVALID_QUERY`.

Accepted CAP-0002 v1 design:

- Read-only query of the active document only.
- Required `scope = document | active_view`.
- At least one filter required from category name, family name, type name, level name, or name text substring.
- Filter arrays use OR within the array; different filter dimensions are ANDed.
- Revit `ElementType` objects are not returned as query population.
- Linked-document contents, parameter filters, bounding boxes, arbitrary view ids, geometry, worksets, phases, design options, and pagination are deferred.
- `limit` defaults to 50 and is capped at 100.
- Result is only `context { instance_id, document_id }`, exact `matched_count`, `truncated`, and bounded opaque `element_refs`.
- `document_id` is an opaque active-document lifetime guard from ADR-0006; explicit mismatch returns `DOCUMENT_CONTEXT_CHANGED` rather than silently using another active document.
- `element_ref` is opaque and initially based on Revit `Element.UniqueId`, not a numeric `ElementId` intended for retention.
- After BRIDGE-0006, the historical capability sets were get-context `{2,3,4,5,6}`, query-elements `{3,4,5,6}`, get-elements `{4,5,6}`, describe-parameters `{5,6}`, and get-parameter-values `{6}`. At that point `BridgeProtocol.SupportedVersions = [6,5,4,3,2,1]`. Current support is recorded above and continues through v10.
- SERVER-0002 originally added the second stdio MCP tool while preserving fresh discovery, typed Bridge calls, strict structured output, and empty modern text content. SERVER-0003 and SERVER-0004 later added the third and fourth tools.

### Live-tested typed Bridge query on Autodesk Revit 2026.5 (`26.5.0.55`)

Autodesk-provided modeled sample **Snowdon Towers Sample HVAC** (`rme_advanced_sample_project.rvt` was not installed locally). No production/client model. No `.rvt` committed. No save back into the source sample.

```text
registration.bridge_protocol_version = 3
handshake [3,2,1] -> selected 3
GetContextAsync on that v3 connection -> success
QueryElementsAsync -> success
CAP-0001 MCP on the v3 host -> PASS
```

Observed document-scope evidence (`scope=document`, category `Mechanical Equipment`): `matched_count = 37`, omitted `document_id` returned a non-empty opaque id, explicit retry returned the same id and the same ordinal refs. Zero-match unknown category: count 0 / empty refs / `truncated=false`. Multi-dimension: `Air Terminals` AND level `L2` = 37; `Air Terminals` AND `text_contains=Supply` = 332. `text_contains=Supply` = 419; `text_contains=Diffuser` = 35. Truncation: same filters with `limit=1` kept `matched_count=37`, one ref, `truncated=true`. UTF-8 Bridge result sizes: normal 37-ref payload **2215** bytes; truncated payload **270** bytes; zero-match **213** bytes.

`scope=active_view` on floor plan `L2` (`FloorPlan`) returned **9** Mechanical Equipment refs, a strict subset of the 37 document-scope matches. Cover-sheet iteration did not widen to document scope.

Invalid empty filters over the real Bridge returned `INVALID_QUERY`. Activating disposable `Project1` in the same Revit process with the previous HVAC `document_id` returned `DOCUMENT_CONTEXT_CHANGED` and did not query Project1. Switching back to still-open HVAC reused the same `document_id`. Closing HVAC without saving and reopening the same Autodesk sample assigned a new `document_id`; the previous id then returned `DOCUMENT_CONTEXT_CHANGED`.

Official `ModelContextProtocol` `2.2.0` `McpClient` / `StdioClientTransport` launched Release `RevitMCP.Server.exe` against that v3 host and called `revit_query_elements`:

```text
tools/list count = 2
revit_get_context
revit_query_elements
```

Observed MCP document-scope Mechanical Equipment: `matched_count = 37`, `structuredContent` **1949** UTF-8 bytes, `content` **0**. Explicit `document_id` retry returned the same id and the same 37 refs. Truncation `limit=1`: `matched_count = 37`, one ref, `truncated=true`, **220** bytes. Zero-match unknown category: count 0 / empty refs / `truncated=false` / **173** bytes / `isError=false`. Multi-filter `Air Terminals` AND `L2`: `matched_count = 37`, **1949** bytes.

Cover Sheet `active_view` returned **0** Mechanical Equipment refs (did not widen). Floor plan `L2` (`FloorPlan`) returned **9** refs, a subset of the 37, **604** bytes.

Activating disposable `Project1` and querying with the HVAC `document_id` returned `DOCUMENT_CONTEXT_CHANGED` (`isError=true`, no structuredContent, one compact JSON text block). CAP-0001 `revit_get_context` on the same Server/v3 host remained success with empty `content` (HVAC Cover Sheet **383** bytes; HVAC L2 **368** bytes; Project1 **364** bytes).

Forbidden fields (paths, username, cloud ids, PID, pipe, session, per-element names/ids/parameters/geometry/diagnostics) were absent from successful query structured content.

CAP-0002 query collection does not create a Revit `Transaction`, `SubTransaction`, or `TransactionGroup`.

## CAP-0003 implementation status

```text
CAP-0003 contracts/shaping: implemented
CAP-0003 Revit element resolution: implemented
CAP-0003 visible parameter extraction: implemented
BRIDGE-0004 runtime/v4: implemented
typed Bridge CAP-0003 live Revit 2026.5: PASS

SERVER-0003 MCP tool: implemented
CAP-0003 official MCP-client-to-Revit 2026.5 live validation: PASS
SERVER-0003 end-to-end MCP validation: PASS
CAP-0001 and CAP-0002 regression on the same v4 host: PASS

current runtime Bridge: v5
current MCP tools: 4
```

CAP-0003 Revit inspection is implemented through the typed local Bridge and exposed as the third stdio MCP tool. Official `ModelContextProtocol` `2.2.0` `McpClient` / `StdioClientTransport` reached live Autodesk Revit 2026.5 through Release `RevitMCP.Server.exe`.

Accepted v1 design:

- read-only inspection of known opaque refs in the active document;
- `document_id` is required as an ADR-0006 active-document guard;
- input contains 1..10 unique `element_ref` values and result item order preserves request order;
- explicit projection is required;
- basic fields are limited to `name`, `category_name`, `family_name`, `type_name`, `level_name`;
- requested fields are present with `null` when unavailable; unrequested fields are omitted;
- optional `parameter_names` accepts 1..10 unique Revit display names, matched `OrdinalIgnoreCase` without trimming;
- visible parameters are inspected on the target element (`source=instance`) and resolved type (`source=type`);
- duplicate visible parameters with the same display name are retained rather than silently choosing one;
- parameter results expose only name/source/bounded `value_text`/value truncation, not parameter ids/GUIDs or raw storage values;
- at most 20 parameter entries per element and 512 characters per non-null `value_text`;
- missing/deleted/unresolvable refs are item-level `status=not_found`, allowing partial batch success;
- no all-parameters mode, geometry, connectors, parameter write identity, or raw internal-unit double output;
- all Revit work must use EXEC-0001 and create no transaction.

Accepted BRIDGE-0004 design:

```text
protocol 1 -> handshake
protocol 2 -> + get_context
protocol 3 -> + query_elements
protocol 4 -> + get_elements
```

Explicit accepted capability sets after BRIDGE-0004 implementation:

```text
get_context    = {2,3,4}
query_elements = {3,4}
get_elements   = {4}
```

A host may advertise `[4,3,2,1]` only when get-context + query-elements + get-elements are all functional.

Accepted SERVER-0003 design adds exactly one third MCP tool, `revit_get_elements`, through the existing stdio Server. It preserves fresh routing, strict MCP closed-input enforcement, authoritative structured output with empty modern `content`, and explicit v4 capability gating. The MCP tool is implemented and live-validated on Revit 2026.5.

### Implemented in this slice

- Transport-neutral CAP-0003 contracts and Addin-local pure validation/projection/value bounding from the previous slice remain unchanged.
- One small Addin-internal `ElementBasicMetadataResolver` shared by CAP-0002 filters and CAP-0003 basic fields (`element.Name`, `Category?.Name`, `GetTypeId()` / `ElementType.FamilyName` / `ElementType.Name`, `LevelId` / `Level.Name`) with the same per-execution type/level caches. CAP-0002 observable semantics are unchanged.
- `RevitGetElementsService : IRevitGetElementsService` validates off-thread, then executes through EXEC-0001: active document, ordinal `document_id` guard, `Document.GetElement(requestedRef)` without parsing, `ElementType` -> item-level `not_found`, exact requested-ref echo, visible `GetOrderedParameters()` instance/type matching before value formatting, and the existing pure shaper.
- Addin-local `RevitParameterValueReader`: `HasValue == false` -> null; String `AsString()`; Integer prefer `AsValueString()` else invariant `AsInteger()`; Double only `AsValueString()` else null (never `AsDouble()`); ElementId referenced name or null (never numeric id).
- Bridge protocol v4 advertisement/gating and typed `NamedPipeBridgeClient.GetElementsAsync`.
- Existing Server tools understand inherited v4 via `BridgeProtocol.SupportsGetContext` / `SupportsQueryElements`.
- SERVER-0003: explicit `GetElementsApplicationService`, `ResolveForGetElements` / `IsGetElementsEligible`, closed CAP-0003 MCP schemas, and `revit_get_elements` registration beside the existing two tools. `instance_id` remains Server routing state and does not enter `GetElementsRequest`.

### Live-tested typed Bridge inspection on Autodesk Revit 2026.5 (`26.5.0.55`)

Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**. Temporary local copy only. No production/client model. No `.rvt` committed. No save back into the source sample.

```text
registration.bridge_protocol_version = 4
handshake [4,3,2,1] -> selected 4
GetContextAsync on that v4 connection -> success (Snowdon Towers Sample HVAC, Cover Sheet)
QueryElementsAsync on that v4 connection -> success (Mechanical Equipment matched_count = 37)
GetElementsAsync -> success
```

Basic projection of one Mechanical Equipment ref (`163dfb52-e8ff-4ce3-8c1c-c35b84917839-0016579f`) requested all five fields: one `ok` item, exact requested ref echo, same `instance_id` / `document_id`, `name = Heat Recovery Unit (HRU)`, `category_name = Mechanical Equipment`, `family_name = HeatRecoveryUnit`, `type_name = Heat Recovery Unit (HRU)`, `level_name = L4`. UTF-8 Bridge payload **482** bytes. No numeric ElementId.

Subset `fields = ["name"]` returned only `element_ref`, `status`, and `name`. Category/family/type/level and parameter fields were omitted. UTF-8 **317** bytes.

Partial batch `[valid-ref, "not-a-revit-element-ref"]`: item 1 `ok`, item 2 `not_found`, request order preserved, whole call successful. UTF-8 **410** bytes.

Observed visible parameters (display names from the Autodesk sample):

- instance `Mark` on the HRU, requested as `mark` (OrdinalIgnoreCase): returned name `Mark`, `value_text = HRU409`;
- type `Type Mark` on the HRU: present with explicit `value_text = null`;
- nonexistent `NotARealParameterName`: no entries;
- instance `Flow` on Supply Air Terminal `48x4 1/4-8 In Inlet 2-Slot`: `100 CFM` (formatted Revit text, not a raw internal-unit double);
- type `Width` on Supply Air Terminal `4" DIA`: `0' - 6"`;
- instance `Schedule Level` on that air terminal: `L2` / `L1 - Block 37` (referenced element name, never a numeric ElementId).

Populated parameter payloads: Mark/Type Mark **692** bytes; Flow/Manufacturer batch **2309** bytes; Width/Model batch **2450** bytes.

Document guard: `GetElementsAsync` with an explicit non-matching `document_id` while HVAC remained active returned top-level `DOCUMENT_CONTEXT_CHANGED` and did not inspect items. No fallback. A subsequent inspection with the live HVAC `document_id` (`6dd3fbcc-5cbc-4d3c-8785-fc989993ec95`) continued to succeed. Disposable Project1 activation was not required for this guard proof.

A later official-MCP-client-to-Revit 2026.5 CAP-0003 validation used the same Snowdon Towers Sample HVAC session (`bridge_protocol_version = 4`, `revit_build = 26.5.0.55`) and Release `RevitMCP.Server.exe` built from `main` `1958091`. Official `ModelContextProtocol` `2.2.0` `McpClient` / `StdioClientTransport`:

```text
tools/list count = 3
revit_get_context
revit_get_elements
revit_query_elements
```

No Bridge/internal `revit.get_*` / `revit.query_*` / handshake tools.

```text
CAP-0001 official MCP on the v4 host: PASS
CAP-0002 official MCP on the v4 host: PASS
CAP-0003 official MCP basic / parameters / mixed / partial not_found: PASS
CAP-0003 official MCP active-document switch -> DOCUMENT_CONTEXT_CHANGED: PASS
```

`revit_get_context` success: Snowdon Towers Sample HVAC, Cover Sheet, `content = []`, structuredContent **383** bytes. `revit_query_elements` Mechanical Equipment: `matched_count = 37`, `content = []`, structuredContent **1949** bytes. Two real refs were reused for inspection (`163dfb52-e8ff-4ce3-8c1c-c35b84917839-0016579f`, `163dfb52-e8ff-4ce3-8c1c-c35b84917839-001659cf`).

MCP `revit_get_elements` evidence (modern success `isError = false`, `content = []`):

- basic five-field projection of both refs: two `ok` items in request order, same instance/document ids, `name = Heat Recovery Unit (HRU)`, `category_name = Mechanical Equipment`, `family_name = HeatRecoveryUnit`, `type_name = Heat Recovery Unit (HRU)`, `level_name = L4`. UTF-8 **614** bytes. No unrequested fields.
- parameter-only `Mark` / `Type Mark`: instance `Mark` = `HRU409` / `HRU407`; type `Type Mark` present with explicit `value_text = null`. UTF-8 **698** bytes.
- mixed `fields=["name"]` + `parameter_names=["Mark"]`: only `name` plus the parameter pair. UTF-8 **608** bytes.
- partial `[valid-ref, "not-a-revit-element-ref"]`: `ok` then `not_found` (`element_ref` + `status` only). UTF-8 **307** bytes.
- Supply Air Terminal observation: instance `Flow` = `100 CFM` (formatted, not a raw double); instance `Schedule Level` = `L2` (referenced name, not a numeric ElementId); requested `Width` produced no entries on that first Supply ref. UTF-8 **425** bytes.

Document guard: MCP `revit_get_elements` with an explicit non-matching `document_id` while HVAC remained active returned top-level `DOCUMENT_CONTEXT_CHANGED` (`isError = true`, no structuredContent, one compact JSON text block). No fallback.

Active-document switch on the same official MCP path: after activating disposable `Project1` in the same Revit 2026.5 process, `revit_get_context` returned `title = Project1` (`structuredContent` **364** bytes, `content = []`). `revit_get_elements` with the previous HVAC `document_id` (`6dd3fbcc-5cbc-4d3c-8785-fc989993ec95`) and a previously real HVAC `element_ref` then returned top-level `DOCUMENT_CONTEXT_CHANGED` (`isError = true`, no structuredContent, one compact JSON text block). No retry or fallback onto Project1. Switching back to still-open HVAC reused the same `document_id`; `revit_get_context` returned Snowdon Towers Sample HVAC / Cover Sheet (**383** bytes) and `revit_get_elements` on that same HVAC ref succeeded (`status = ok`, `name = Heat Recovery Unit (HRU)`, **244** bytes).

Forbidden CAP-0003 fields (paths, username, cloud ids, PID, pipe, session, numeric element/parameter ids, GUIDs, raw doubles, geometry, bounding boxes, connectors, stack traces) were absent from successful MCP inspection payloads.

CAP-0003 inspection creates no Revit `Transaction`, `SubTransaction`, or `TransactionGroup`.

## CAP-0004 implementation status

```text
CAP-0004 contracts/shaping: COMPLETE
CAP-0004 Revit parameter discovery: COMPLETE
BRIDGE-0005 runtime/v5: COMPLETE
typed Bridge CAP-0004 live Revit 2026.5: PASS

SERVER-0004 spec: accepted
SERVER-0004 MCP tool: implemented
official MCP CAP-0004 live validation: PASS
current implemented Bridge protocol: v5
current MCP tools: 4
```

CAP-0004 Revit discovery is implemented through the typed local Bridge. BRIDGE-0005 is implemented: typed-Bridge live validation on Revit 2026.5 is **PASS**. SERVER-0004 is implemented in the existing stdio Server: explicit fourth MCP tool `revit_describe_parameters`, strict closed MCP input validation before discovery/Bridge, `instance_id` routing-only and absent from `DescribeParametersRequest`, omitted `source` maps to `both`, omitted `limit` maps to `50`, fresh discovery/client/handshake per invocation, no retry/fallback, modern success `structuredContent` with `content=[]`, compact JSON TextContent errors, read-only. Official MCP-client CAP-0004 live validation on Revit 2026.5 is **PASS**.

Accepted v1 design remains as specified in `docs/capabilities/CAP-0004-revit-describe-parameters.md`. `parameter_ref` is Addin-owned, document-scoped, and forgotten on successful document close. Identity kind uses Revit built-in / shared / local APIs rather than ForgeTypeId string parsing. Data-type kind uses `Definition.GetDataType()` plus `UnitUtils.IsMeasurableSpec`, `Category.IsBuiltInCategory`, and `SpecUtils.IsSpec`.

### Live-tested typed Bridge discovery on Autodesk Revit 2026.5 (`26.5.0.55`)

Tested SHA `238487ce72c72e6149226aa68c53715f8e3becc1`. Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**. Temporary local copy only. No production/client model. No `.rvt` committed. No save back into the source sample. No writes. The live validation harness remains untracked under `tools/`.

```text
registration.bridge_protocol_version = 5
handshake [5,4,3,2,1] -> selected 5
CAP-0001 GetContextAsync regression: PASS
CAP-0002 QueryElementsAsync regression: PASS
CAP-0003 GetElementsAsync regression on v5: PASS
CAP-0004 DescribeParametersAsync through real NamedPipeBridgeClient: PASS
opaque parameter_ref stability across repeated calls: PASS
name_contains=Flow: PASS
mixed valid + invalid ref -> ok + not_found: PASS
```

Observed on Cover Sheet / two live Air Terminal refs: built-in identity with `parameter_type_id` (example `Assembly Code` / `autodesk.revit.parameter:assemblyCode-1.0.0`); measurable MEP data type (`Flow` / `autodesk.spec.aec.hvac:airFlow-2.0.0`, plus built-in `Max Flow` / `Min Flow`). Shared parameters were not observed naturally on those elements; that absence is not a failure.

### Live-tested official MCP CAP-0004 on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-09-21. Tested SHA `42fcb5506e1df5ef6a559a11fa6d2f55cdd1e4c2`. Release `RevitMCP.Server` `0.1.0` (`net10.0`) through official `ModelContextProtocol` `2.2.0` `McpClient` / `StdioClientTransport`. Revit 2026 / `26.5.0.55`, Bridge protocol `5`. Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**, disposable TEMP copy only. No production/client model. No `.rvt` committed. No save back into the source sample. No writes. The live validation harness remains untracked under `tools/`.

```text
official ModelContextProtocol 2.2.0 client
-> stdio RevitMCP.Server
-> MCP tools
-> Named Pipe bridge protocol v5
-> EXEC-0001
-> Revit 2026.5 API
```

```text
SERVER-0004 official MCP -> Revit 2026.5 live gate: PASS
tools/list exactly 4: PASS
CAP-0001 regression: PASS
CAP-0002 regression: PASS
CAP-0003 regression: PASS
CAP-0004 basic: PASS
parameter_ref stability while document remains open: PASS
built_in identity: PASS
measurable MEP Flow datatype: PASS
name_contains Flow: PASS
mixed ok/not_found: PASS
DOCUMENT_CONTEXT_CHANGED: PASS
malformed MCP input -> INVALID_REQUEST before discovery: PASS
modern structured success/error behavior: PASS
bounded payloads: PASS
no write / no Revit transaction: PASS
```

Representative observations:

```text
CAP2 Air Terminals: matched_count = 509, truncated = true
CAP4 basic: 2 valid refs, source omitted -> both, limit omitted -> 50,
            matched_count = 63, returned descriptors = 50, truncated = true
parameter_ref stability: 50/50 returned refs stable across a repeated request
                         in the same open document
built-in example: Assembly Code, identity.kind = built_in,
                  parameter_type_id present, guid absent
MEP datatype: Flow, identity.kind = local on this model,
              data_type.kind = measurable_spec,
              forge_type_id = autodesk.spec.aec.hvac:airFlow-2.0.0
Max Flow / Min Flow: identity.kind = built_in, data_type.kind = measurable_spec
name_contains = Flow: matched_count = 3, truncated = false,
                      all three returned names contain Flow
mixed: valid ref -> ok, fake ref -> not_found, overall MCP result remains success
wrong document: DOCUMENT_CONTEXT_CHANGED, isError = true,
                no structuredContent, one compact JSON TextContent
malformed MCP request: INVALID_REQUEST before discovery/Bridge
```

Shared parameter identity was not naturally observed in this model during this live gate. That is not a failure: automated coverage already exists, and the model was not modified to manufacture a shared parameter.

Representative live-validation UTF-8 payload sizes (not contractual SLAs):

| Call | UTF-8 bytes |
| --- | ---: |
| get_context | 383 |
| query_elements | 2573 |
| get_elements | 412 |
| describe_parameters basic / 50 descriptors | 15118 |
| describe_parameters filtered Flow | 1244 |
| describe_parameters mixed | 13455 |
| INVALID_REQUEST | 87 |
| DOCUMENT_CONTEXT_CHANGED | 108 |

Safety: disposable model copy, read-only, no Revit transaction, no parameter modification, no element creation/deletion, `is_modified=false`. CAP-0004 results exposed no parameter values, raw numeric values, numeric durable ElementId, `Parameter.Id`, formulas, geometry, connectors, or paths.

This means CAP-0004 / BRIDGE-0005 / SERVER-0004 are now end-to-end implemented and validated for the Revit 2026.5 reference environment. Live Revit 2025 and Revit 2027 compatibility validation is **PASS** and recorded in the compatibility section.

## CAP-0005 implementation status

```text
CAP-0005 contracts/Addin/typed Bridge: implemented
BRIDGE-0006 runtime/v6: implemented
typed Bridge CAP-0005 live Revit 2026.5: PASS

SERVER-0005 MCP tool: implemented
official MCP CAP-0005 live validation: PASS
current implemented Bridge protocol: v6
current MCP tools: 5
```

CAP-0005 typed value reads are implemented through the typed local Bridge as `NamedPipeBridgeClient.GetParameterValuesAsync` and through SERVER-0005 as the fifth stdio MCP tool `revit_get_parameter_values`. Official MCP-client-to-Revit live validation on Revit 2026.5 is **PASS**.

Accepted v1 design remains as specified in `docs/capabilities/CAP-0005-revit-get-parameter-values.md`. Runtime semantics are unchanged by this live-validation record. `parameter_ref` remains Addin-owned, document-scoped, and forgotten on successful document close. CAP-0005 consumes the exact minted CAP-0004 refs; it does not fall back to display-name matching.

### Live-tested typed Bridge values on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-09-22. Tested SHA `12f45a5946cd502f008693e990ba43559d1c478c`. Production Addin output and real `NamedPipeBridgeClient`. Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**, disposable TEMP copy only. No production/client model. No `.rvt` committed. No save back into the source sample. No writes. The live validation harness remains untracked under `tools/`.

```text
registration.bridge_protocol_version = 6
handshake [6,5,4,3,2,1] -> selected 6
CAP-0001 GetContextAsync regression: PASS
CAP-0002 QueryElementsAsync regression: PASS
CAP-0003 GetElementsAsync regression: PASS
CAP-0004 DescribeParametersAsync regression: PASS
CAP-0004 parameter_ref -> CAP-0005 GetParameterValuesAsync chaining: PASS
```

Observed typed values on naturally present Autodesk-sample parameters:

- String (Host, IfcGUID, Mark, System Classification, System Name);
- Integer (Critical Path, Export to IFC, Export Type to IFC; observed values were `0`);
- measurable Quantity, including Flow = `100` with `data_type.kind = measurable_spec`, `data_type.forge_type_id = autodesk.spec.aec.hvac:airFlow-2.0.0`, and `unit_type_id = autodesk.unit.unit:cubicFeetPerMinute-1.0.1`. Quantity payload is `{kind, value, unit_type_id}` only; no raw internal-unit double field is exposed;
- ElementId-backed references: Phase Created resolved to `New Construction` with an eligible `element_ref`; System Type resolved to `Exhaust Air` with no `element_ref` (ElementType-like target). No numeric ElementId;
- `has_value=false` (Comments, Cost, Max Flow, Min Flow, Type Image).

Observed item statuses: `parameter_ref_not_found`, `element_not_found`, and `parameter_not_present` (valid Flow instance ref on a target that does not carry that parameter).

Document guard: activating disposable `Project1` and retrying the previous HVAC `document_id` returned top-level `DOCUMENT_CONTEXT_CHANGED` with no fallback. Switching back to still-open HVAC reused the same `document_id` and the same minted Flow `parameter_ref`. After close without save and reopen of the same TEMP copy: a new `document_id` was assigned; the old `parameter_ref` returned `parameter_ref_not_found`; a newly minted Flow ref on the same UniqueId resolved to `ok` quantity 100 CFM.

Safety: no `Transaction` / `SubTransaction` / `TransactionGroup`, no parameter modification, no element creation/deletion, no save, `is_modified=false` before and after.

Naturally **not** observed in this Autodesk sample; recorded rather than manufactured:

- `unsupported_value` / unit-conversion-failure path;
- a clearly non-Boolean non-zero integer.

This means CAP-0005 / BRIDGE-0006 are implemented and live-validated through the typed local Bridge for the Revit 2026.5 reference environment. Official MCP-client-to-Revit live validation of SERVER-0005 / CAP-0005 is recorded below. Live Revit 2025 and Revit 2027 compatibility validation is **PASS** and recorded in the compatibility section.

### Live-tested official MCP SERVER-0005 on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-09-22. Tested SHA `edd862bfbaaed1241e0730294d644ec30f54cff7`. Release `RevitMCP.Server` `0.1.0` (`net10.0`) through official `ModelContextProtocol` `2.2.0` `McpClient` / `StdioClientTransport`. Revit 2026 / `26.5.0.55`, Bridge protocol `6`. Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**, disposable TEMP copy `RevitMCP-SERVER0005-Snowdon-HVAC.rvt` only. No production/client model. No `.rvt` committed. No save back into the source sample. No writes. The live validation harness remains untracked under `tools/`.

```text
official ModelContextProtocol 2.2.0 client
-> stdio RevitMCP.Server
-> fresh discovery/routing
-> NamedPipeBridgeClient
-> handshake Bridge v6
-> Addin
-> EXEC-0001
-> Revit 2026.5 API
```

```text
SERVER-0005 official MCP -> Revit 2026.5 live gate: PASS
tools/list exactly 5: PASS
CAP-0001 get_context: PASS
CAP-0002 query Air Terminals: PASS
CAP-0004 describe Flow: PASS
CAP-0004 parameter_ref -> CAP-0005 get values: PASS
Flow 100 CFM + unit_type_id: PASS
parameter_ref_not_found item-level success: PASS
element_not_found item-level success: PASS
mixed ok + item errors remain success: PASS
DOCUMENT_CONTEXT_CHANGED: PASS
malformed MCP input -> INVALID_REQUEST before discovery: PASS
modern structured success/error behavior: PASS
no write / no Revit transaction: PASS
```

Representative observations:

```text
registration.bridge_protocol_version = 6
revit_build = 26.5.0.55
document title = RevitMCP-SERVER0005-Snowdon-HVAC
is_modified before/after = false
CAP2 Air Terminals: matched_count = 509, truncated = true
CAP4 name_contains=Flow minted instance Flow
  parameter_ref = aea63cbb-2dfb-4c8b-8306-4ff41b894933
  data_type.kind = measurable_spec
  data_type.forge_type_id = autodesk.spec.aec.hvac:airFlow-2.0.0
CAP5 Flow: status=ok, has_value=true, value.kind=quantity,
  value.value=100,
  unit_type_id=autodesk.unit.unit:cubicFeetPerMinute-1.0.1
quantity payload is {kind, value, unit_type_id} only
no raw/internal Revit double, no numeric ElementId
unknown parameter_ref -> item parameter_ref_not_found, isError=false
unknown element_ref -> item element_not_found, isError=false
mixed batch of those three pairs remains isError=false
wrong document_id -> DOCUMENT_CONTEXT_CHANGED, isError=true,
  no structuredContent, one compact JSON TextContent
malformed extra property -> INVALID_REQUEST, not NO_REVIT_INSTANCE,
  not INVALID_PARAMETER_READ
```

Representative live-validation UTF-8 payload sizes (not contractual SLAs):

| Call | UTF-8 bytes |
| --- | ---: |
| get_context | 389 |
| query_elements | 2573 |
| describe_parameters Flow | 1166 |
| get_parameter_values Flow | 474 |
| parameter_ref_not_found | 272 |
| element_not_found | 255 |
| mixed | 743 |
| INVALID_REQUEST | 87 |
| DOCUMENT_CONTEXT_CHANGED | 108 |

Safety: disposable TEMP model copy, read-only, no `Transaction` / `SubTransaction` / `TransactionGroup`, no parameter modification, no element creation/deletion, no save, `is_modified=false` before and after.

Naturally **not** observed during this official MCP gate; recorded rather than manufactured:

- `unsupported_value` / unit-conversion-failure path.

This is already covered by automated tests. Typed Bridge live validation remains **PASS**.

### Live-tested typed Bridge topology on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-09-22. Tested SHA `98f0a491601679596c4e66691007971d2b892480`. Real `NamedPipeBridgeClient` -> Bridge v7 -> Addin -> EXEC-0001 -> Revit. Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**, disposable TEMP copy only. No production/client model. No `.rvt` committed. No save back into the source sample. No writes. The live validation harness remains untracked under `tools/`.

```text
NamedPipeBridgeClient
-> handshake Bridge v7, supported [7,6,5,4,3,2,1]
-> Addin
-> EXEC-0001
-> Revit 2026.5 API
```

```text
CAP-0006 / BRIDGE-0007 typed-Bridge live gate: PASS
registration.bridge_protocol_version = 7
revit_build = 26.5.0.55
handshake selected = 7
physical HVAC adjacency: PASS
multi-hop / minimum depth / canonical undirected edges: PASS
deterministic repeat: PASS
max_depth truncation: PASS
max_edges=10 truncation, no hidden nodes: PASS
unknown seed -> not_found, call success: PASS
wrong document_id -> DOCUMENT_CONTEXT_CHANGED: PASS
no write / no save: PASS
no_connectors: not naturally observed
```

Representative seed: Round Duct / Tees, category Ducts, `element_ref` `04be4628-f152-40c0-a439-566f04daea9a-001642dd`. Wide HVAC request: 20 nodes, 19 edges, max depth 6, truncated for depth. The identical request repeated with the same ordered seeds, nodes, edges, `truncated`, and `truncation_reasons`. Depth 1 kept 3 nodes and 2 edges and reported depth truncation. `max_edges=10` kept 11 nodes and 10 edges; every non-seed node still had an emitted edge to a node at depth - 1.

The first live attempt returned `ok` seeds with zero edges. A connected-reference diagnostic showed `ReferenceEquals=false` and `Document.Equals=true` for a physical HVAC mate in the same open document. `ResolveOwnerRef` now uses `EqualityComparer<Document>.Default.Equals`. The retest above is on that fix.

Safety: disposable TEMP model copy, read-only, no `Transaction` / `SubTransaction` / `TransactionGroup`, no parameter modification, no element creation/deletion, no save, `is_modified=false` before and after.

Naturally **not** observed; recorded rather than manufactured:

- `no_connectors` (the host model query for Walls matched nothing; architecture in this sample is not a host category).

### Live-tested official MCP SERVER-0006 on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-09-24. Tested SHA `b7be3989b802f8cdb7a960e1a98e290ac7eb1006`. Release `RevitMCP.Server` `0.1.0` (`net10.0`) through official `ModelContextProtocol` `2.2.0` `McpClient` / `StdioClientTransport`. Revit 2026 / `26.5.0.55`, Bridge protocol `7`. Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**, disposable TEMP copy `RevitMCP-SERVER0006-Snowdon-HVAC.rvt` only. No production/client model. No `.rvt` committed. No save back into the source sample. No writes. The live validation harness remains untracked under `tools/`.

```text
official ModelContextProtocol 2.2.0 client
-> stdio RevitMCP.Server
-> fresh discovery/routing
-> NamedPipeBridgeClient
-> handshake Bridge v7
-> Addin
-> EXEC-0001
-> Revit 2026.5 API
```

```text
SERVER-0006 official MCP -> Revit 2026.5 live gate: PASS
tools/list exactly 6: PASS
revit_get_context: PASS
HVAC seed through revit_query_elements: PASS
revit_get_mep_topology: PASS
physical HVAC adjacency: PASS
multi-hop depth / minimum-hop: PASS
canonical undirected edges: PASS
deterministic repeat: PASS
max_depth truncation: PASS
max_edges=10 truncation, no hidden nodes: PASS
unknown seed -> not_found, call success: PASS
wrong document_id -> DOCUMENT_CONTEXT_CHANGED: PASS
malformed MCP input -> INVALID_REQUEST: PASS
modern structured success / compact error: PASS
no write / no save: PASS
no_connectors: not naturally observed
```

Representative seed: Round Duct / Tees, category Ducts, `element_ref` `04be4628-f152-40c0-a439-566f04daea9a-001642dd`. Wide HVAC request: 20 nodes, 19 edges, max depth 6, truncated for depth. The identical MCP request repeated with the same ordered seeds, nodes, edges, `truncated`, and `truncation_reasons`. Depth 1 kept 3 nodes and 2 edges and reported depth truncation. `max_edges=10` kept 11 nodes and 10 edges; every non-seed node still had an emitted edge to a node at depth - 1. Success responses used `isError=false`, authoritative `structuredContent`, and `content=[]`. `INVALID_REQUEST` and `DOCUMENT_CONTEXT_CHANGED` used `isError=true`, no success-shaped structured content, and one compact JSON text block.

Safety: disposable TEMP model copy, read-only, no `Transaction` / `SubTransaction` / `TransactionGroup`, no parameter modification, no element creation/deletion, no save, `is_modified=false` before and after.

Naturally **not** observed; recorded rather than manufactured:

- `no_connectors` (the host model query for Walls matched nothing).

### Typed Bridge CAP-0007 / BRIDGE-0008 on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-09-30. Tested SHA `eb62f7b022c4183a1b8a5c80b75f2b0bbdd95134`. Real `NamedPipeBridgeClient` and the merged protocol-v8 Addin. Autodesk-provided modeled sample **Snowdon Towers Sample HVAC**, disposable local copy only. No production model. No local path recorded. No username recorded. No `Parameter.Set`. No save.

```text
registration advertises bridge protocol 8
-> handshake selects protocol 8
-> revit.get_context
-> revit.query_elements
-> revit.describe_parameters
-> revit.get_parameter_values
-> revit.preview_parameter_updates
```

BRIDGE-0008 protocol v8 live transport and execution on Revit 2026.5, build `26.5.0.55`, add-in `1.0.0.0`, is **PASS** through that path.

The original CAP-0007 eligibility rule required `IsReadOnly == false` and `UserModifiable == true`. Tested instance candidates reported `IsReadOnly=false` and `UserModifiable=false`, including ordinary non-shared and built-in parameters. Preview returned `parameter_not_writable`. Cases A–E did not produce an `ok` item. No intent was produced. The model remained unmodified. `is_modified` was false before the preview attempts and false afterward.

That session used the pre-amendment Addin. The amended replay is recorded next.

### Amended CAP-0007 write eligibility on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-10-01. Tested SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a`. Real `NamedPipeBridgeClient` and the protocol-v8 Addin built from that head. Same disposable local copy of **Snowdon Towers Sample HVAC**. No production model. No local path recorded. No username recorded. No `Parameter.Set`. No save.

The candidate was Project Information / Author, a non-shared string instance parameter. Under the original rule the same class of parameter returned `parameter_not_writable`.

- A: `ok`, `ready=true`, with an intent ref and fingerprint. **PASS**.
- B: the same fingerprint and a distinct intent ref. **PASS**.
- C: `no_change`, `ready=false`, and no intent metadata. **PASS**.
- D: not run. The selected candidate was a string, so `invalid_unit` did not apply. This is not a PASS.
- E: the typed reread was unchanged. `is_modified` was false before the previews and false afterward. **PASS**.

No model write occurred.

### Official SERVER-0007 MCP live gate on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-10-02. Validated SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Official ModelContextProtocol 2.2.0 client to the Release stdio Server built from that head, then fresh instance discovery, Named Pipe Bridge, negotiated protocol v8, Addin `1.0.0.0`, EXEC-0001, and Autodesk Revit 2026.5. Disposable local project only. No production model. No local path recorded. No username recorded.

`tools/list` returned exactly 7 tools. No internal Bridge RPC name was exposed. `revit_preview_parameter_updates` annotations were `readOnlyHint=false`, `destructiveHint=false`, `idempotentHint=false`, and `openWorldHint=false`.

The selected candidate was Project Information / Author, an instance string parameter with `has_value=true` and data type `spec` / `autodesk.spec:spec.string-2.0.0`.

- A: `ok`, `ready=true`, with non-empty opaque intent ref, fingerprint, and `expires_at`. **PASS**.
- B: the same fingerprint and a distinct intent ref. **PASS**.
- C: `no_change`, `ready=false`, and no intent metadata. **PASS**.
- D: not run. The selected candidate was a string, so `invalid_unit` did not apply.
- E: the typed reread was unchanged. `is_modified` was false before the previews and false afterward. **PASS**.

A malformed preview string longer than 512 characters returned `INVALID_REQUEST` at the MCP boundary. A wrong opaque `document_id` returned `DOCUMENT_CONTEXT_CHANGED`. No `Parameter.Set`, transaction, save, or sync occurred.

## Live compatibility validation at `5740f0e`

Date: 2026-09-24. Tested git SHA `5740f0ef9c73e40b471a1047231623b47a88edde` (`Merge pull request #43`). No production code changed. The live harness stayed untracked under `tools/`.

Client/Server path for every case:

```text
official ModelContextProtocol 2.2.0 McpClient / StdioClientTransport
-> Release RevitMCP.Server net10.0 (stdio)
-> Bridge handshake SupportedVersions [7,6,5,4,3,2,1]
-> Addin -> EXEC-0001 -> Revit
```

Each registration advertised `bridge_protocol_version = 7` before the MCP calls. `tools/list` was exactly these six names, in ordinal order, with no Bridge RPC methods:

```text
revit_describe_parameters
revit_get_context
revit_get_elements
revit_get_mep_topology
revit_get_parameter_values
revit_query_elements
```

Success responses used `isError=false`, authoritative `structuredContent`, and `content=[]`.

### Revit 2025 — PASS

Host: Autodesk Revit 2025, journal `Release: 2025.4.3`, `Build: 20250815_1515(x64)`, `FileVersion` / `revit_build` `25.4.30.30`, language `FRA`. Add-in: existing `net8.0-windows` Release `RevitMCP.Addin.dll`. Journal `AddInLoadFailureMessage: NoError`. Journal also recorded Nice3point `RevitAPI` / `RevitAPIUI` `25.4.60.0` conflicting with preloaded `25.4.30.0`; the add-in still started and served protocol 7.

Disposable project: TEMP copy titled `RevitMCP-COMPAT-2025` (source `DynamoSample_2025.rvt`). Instance `1d259165-7a9d-48fb-a3ac-c15f75668f18`.

- `revit_get_context`: `revit_version=2025`, `revit_build=25.4.30.30`, `document.kind=project`, `document.title=RevitMCP-COMPAT-2025`, `is_modified=false`.
- `revit_query_elements`: English category names Walls, Doors, Floors, Ducts, Furniture, Generic Models, Columns, and Levels each returned `matched_count=0`. `text_contains=a` returned `matched_count=3071`, 5 refs.
- Bounded `revit_get_elements`: ref `00c6c04a-12df-4dad-941f-b193ceb216ca-0000225e`, `status=ok`, `name=Phase - New`, `category_name=Matériaux`.
- After those reads, `is_modified=false` and the title was unchanged. No save.

### Revit 2027 — PASS

Host: Autodesk Revit 2027, journal `Release: 2027.0.1`, `Build: 20260330_1515(x64)`, `FileVersion` / `revit_build` `27.0.10.13`, language `ENU`. Add-in: accepted `net10.0-windows` Release `RevitMCP.Addin.dll`. Journal `AddInLoadFailureMessage: NoError`. Journal also recorded Nice3point `RevitAPI` / `RevitAPIUI` `27.2.0.0` conflicting with preloaded `27.0.10.0`; the add-in still started and served protocol 7.

Disposable project: TEMP copy titled `RevitMCP-COMPAT-2027`, opened from a copy of the 2025 Dynamo sample. The journal recorded an in-memory upgrade from Revit 2025 to Revit 2027 and the host prompt to save afterward. Disk last-modification time reported on open was `19-Dec-2024`. Instance `997fcf5f-b85e-4a43-8b18-386a4f7cd678`.

- `revit_get_context`: `revit_version=2027`, `revit_build=27.0.10.13`, `document.kind=project`, `document.title=RevitMCP-COMPAT-2027`, `is_modified=false`.
- `revit_query_elements` category Walls: `matched_count=38`, 5 refs.
- Bounded `revit_get_elements`: ref `17836a3c-e764-47fa-a2e0-08216444f621-0007882c`, `status=ok`, `name=CL_W1`, `category_name=Walls`.
- After those reads, `is_modified=false` and the title was unchanged. RevitMCP did not save the upgraded model.

### Multi-instance routing — PASS

Concurrent eligible instances: the Revit 2025 project above and the Revit 2027 project above. Both registration files were discovered.

Omitted `instance_id` on `revit_get_context` returned compact `INSTANCE_REQUIRED` (`isError=true`, no `structuredContent`) with candidates already sorted by ordinal `instance_id`:

```text
1d259165-7a9d-48fb-a3ac-c15f75668f18  2025  25.4.30.30
997fcf5f-b85e-4a43-8b18-386a4f7cd678  2027  27.0.10.13
```

Explicit `instance_id` returned that instance only: 2025 title `RevitMCP-COMPAT-2025` / build `25.4.30.30`, and 2027 title `RevitMCP-COMPAT-2027` / build `27.0.10.13`. The two document titles stayed distinct. Unknown id `missing-instance-id` returned `INSTANCE_NOT_FOUND`.

Closing the disposable Revit 2025 process removed its registration file. A later explicit call for `1d259165-7a9d-48fb-a3ac-c15f75668f18` returned `INSTANCE_NOT_FOUND`. The still-open Revit 2027 instance still returned its own title `RevitMCP-COMPAT-2027`.

Naturally **not** observed; recorded rather than manufactured:

- `INSTANCE_UNAVAILABLE` (teardown deleted the registration, so the closed id was `INSTANCE_NOT_FOUND`);
- an ineligible protocol instance (both live instances advertised protocol 7).

### CAP-0001 family document — PASS

Host: the same Revit 2025 `25.4.30.30` / `20250815_1515(x64)`. Disposable family: TEMP copy of `rac_basic_sample_family.rfa`, title `RevitMCP-COMPAT-Family`. Instance `1b662de0-ae26-44b8-9fde-670566125c57`, protocol 7.

`revit_get_context` returned `document.kind=family`, `document.title=RevitMCP-COMPAT-Family`, `revit_build=25.4.30.30`, `is_modified=false` before and after. `tools/list` remained exactly 6. The accepted CAP-0001 contract already required `kind=family` for an active family document, so the contract was not extended.

A command-line open of a copied Metric Column `.rft` exited before a family document stayed open. The `.rfa` copy is the family document that was validated.

## What does not exist yet

- CAP-0008 apply is implemented and the live functional gate at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**; ADR-0008 is **Accepted** as the safety model, CAP-0007 is **Accepted**, its transport-neutral Contracts and Addin preview implementation exist, the amended CAP-0007 write-eligibility rule is implemented in the Addin, typed Bridge live replay of the amended rule on Revit 2026.5 at SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a` is **PASS** for A/B/C/E, case D was not run because the selected candidate was a string, the repeat kept the same fingerprint and used a distinct intent ref, the reread was unchanged and `is_modified` stayed false, and no `Parameter.Set` occurred,  BRIDGE-0008 / runtime protocol v8 is implemented through the typed local Bridge, SERVER-0007 exposes `revit_preview_parameter_updates` and official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`, LIFECYCLE-0002 infrastructure is implemented (in-process store, successful document-close cleanup, and shutdown cleanup), the MCP preview path can create an ephemeral intent, Bridge v9 request-review is implemented, protocol v10 is implemented, and the validated head exposes exactly 9 tools;
- no APS/ACC/Forma MCP, orchestrator, or dynamic tool-list exposure;
- no full/all-parameter element dump or whole-document parameter catalog;
- local parameter identity remains document-scoped; built-in/shared canonical identity and opaque `parameter_ref` now exist for later read/write chaining;
- official MCP-client-to-Revit live validation for SERVER-0005 / CAP-0005 on Revit 2026.5 is **PASS**; typed Bridge live validation remains **PASS**;
- CAP-0006 / BRIDGE-0007 typed Bridge live validation on Revit 2026.5 is **PASS**; SERVER-0006 official MCP live validation of `revit_get_mep_topology` is **PASS**;
- live Revit 2025, live Revit 2027, multi-instance routing, and CAP-0001 family-document validation are **PASS** at SHA `5740f0ef9c73e40b471a1047231623b47a88edde`;
- no persistent cross-session document identity/addressing model;
- no request scheduling/fairness policy for multiple clients beyond FIFO serialization required by EXEC-0001;
- no write-locking or transaction concurrency policy;
- no deployment or packaging model;
- PR #64 lifecycle integration is merged. The approval-provider state machine and the native approval interaction controller are owned by the production Addin lifetime. The authoritative human-review render model is generated only from Addin-owned immutable intent state and does not expose intent_ref, intent_fingerprint, instance_id, or document_id as authority. That interaction boundary cannot consume an approval. The production DockablePane, WPF, and bundled local WebView2 approval presentation exists. WebView2 creation remains lazy. Bridge v9 request-review is implemented. Official MCP-client live functional validation of CAP-0008 on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt. ADR-0010 is **Accepted**. PR #60 WebView2 feasibility evidence remains **PASS** on Revit 2025.5, Revit 2026.5, and Revit 2027;
- no finalized user-facing Revit UI strategy;
- ADR-0009 is **Accepted** and does not implement MCP Apps, app-only tools, a trusted approval provider, CAP-0008/apply, Streamable HTTP, MRTR, an SDK upgrade, an orchestrator, temporary hide/isolate classification, or a production write.

## Current priorities

1. The read-only six-tool baseline and its live compatibility validation are complete. SERVER-0007 is implemented. That earlier `tools/list` count was 8. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of `revit_preview_parameter_updates` is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`.
2. ADR-0008 is **Accepted**. CAP-0007 is **Accepted**. Transport-neutral Contracts and the Addin preview implementation exist. The amended CAP-0007 write-eligibility rule is implemented in the Addin. Typed Bridge live replay of the amended rule on Revit 2026.5 at SHA `47465bdcd2ac569307648e9a37ba7053ac8fd56a` is **PASS** for A/B/C/E. Case D was not run because the selected candidate was a string. The repeat kept the same fingerprint and used a distinct intent ref. The reread was unchanged and `is_modified` stayed false. No `Parameter.Set` occurred. BRIDGE-0008 / runtime protocol v8 is implemented through the typed local Bridge. SERVER-0007 exposes `revit_preview_parameter_updates`. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that tool is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. LIFECYCLE-0002 infrastructure is implemented: the in-process store, successful document-close cleanup, and shutdown cleanup exist. The typed Bridge can create an intent; the MCP preview path can create an ephemeral intent; official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation of that path is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. Unknown v11 is unsupported. SERVER-0007 is implemented. That earlier `tools/list` count was 8. Official MCP-client to stdio Server to Bridge v8 to Revit 2026.5 validation is **PASS** at SHA `1ca66811734cec00401e627162a7b2e4d0a136b1`. That earlier work did not write the model. None of them authorizes MRTR implementation or an MCP SDK upgrade. CAP-0008 apply at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is implemented and the live functional gate is **PASS**.
3. ADR-0010 is **Accepted**. Product Owner acceptance occurred on 2026-10-05. The v1 approval authority is Revit-local and in-process. LIFECYCLE-0003 is **Accepted**. Product Owner acceptance occurred on 2026-10-05. ADR-0010 remains **Accepted**. The trusted approval-provider lifecycle contract is now architecturally accepted. The internal approval-provider state machine is owned by the production Addin lifetime and unit tested. Successful document close clears provider state before intent, parameter-ref, and document-identity state. Shutdown stops the provider before the intent store is cleared and before execution shutdown. Active-document observation is wired through the Revit-local lifecycle using non-creating document identity lookup. PR #64 lifecycle integration is merged. The native approval interaction controller exists on the production Addin lifetime. The authoritative human-review render model is generated only from Addin-owned immutable intent state. UI-facing review state does not expose intent_ref, intent_fingerprint, instance_id, or document_id as authority. That interaction boundary cannot consume an approval. PR #65 interaction controller is merged. The production DockablePane, WPF, and bundled local WebView2 approval presentation exists. WebView2 creation remains lazy. The bundled local UI is presentation and input only. The native Addin remains the approval authority. UI messages carry only bounded current-session actions. The UI cannot consume an approval. Bridge v9 exposes `revit.request_parameter_update_review`. The MCP tool `revit_request_parameter_update_review` requires the exact `instance_id` and `intent_ref` from preview and asks that Revit process to present the existing immutable intent. The call is not approval. It returns before the human decision, exposes no `session_ref`, and does not consume approval. That lifecycle integration does not authorize CAP-0008, `revit_apply_parameter_updates`, Bridge v9, a Server write tool, `Parameter.Set`, a Revit `Transaction`, `SubTransaction`, or `TransactionGroup`, save or sync, MRTR, MCP Apps, an SDK upgrade, authentication architecture, an external approval provider, attestation, or any production write. PR #65 interaction controller is merged. UI messages carry only bounded current-session actions. The UI cannot consume an approval. Official MCP-client live functional validation of CAP-0008 on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10. Bridge v9 adds bounded request-review. Unknown v11 remains unsupported. Induced Revit warning/error failure-dialog behavior was not executed and remains deferred validation debt.

## Known constraints

- Revit API execution-context and transaction constraints must be respected.
- The solution should remain usable by multiple MCP-compatible clients and LLMs where technically possible.
- Existing Autodesk and third-party Revit MCP implementations should be benchmarked for useful patterns, limitations, interoperability opportunities, and product gaps; they do not determine whether RevitMCP should continue or whether an overlapping capability should exist.
- The architecture should preserve viable paths for both local agents and remote/cloud agents, subject to security, information-governance, and deployment-policy requirements.
- Local Revit IPC is intentionally separate from remote/cloud connectivity; future Azure or other hosted components must not require exposing the local Named Pipe directly.
- Revit process IDs are diagnostics, not the stable RevitMCP client-facing identity. ADR-0003 defines `instance_id` for process-lifetime identity.
- Instance discovery records are candidates only; a validated BRIDGE-0001 handshake is required before an instance is considered ready.
- The handshake is a stable bootstrap contract and must not depend on negotiated capability traffic in order to negotiate a compatible bridge protocol version.
- The handshake must not invoke the Revit execution queue or `ExternalEvent`; it is answered from cached add-in/process metadata.
- Capability requests requiring Revit API access must be dispatched through EXEC-0001 rather than executed on bridge/background threads.
- Revit API work is serialized FIFO in the initial dispatcher. Multiple bridge connections do not imply concurrent Revit API execution.
- Cancellation/timeout before execution prevents queued work from starting; a caller timeout after Revit execution begins must not forcibly abort the Revit thread or an active Revit API operation.
- The execution dispatcher must not automatically create Revit transactions. Transaction policy belongs to capability/application logic and future accepted write specifications.
- Revit instance identity is distinct from document identity.
- ADR-0006 `document_id` is opaque, process/open-document-lifetime scoped, and may use a generated GUID internally without exposing UUID semantics in the contract.
- Cross-call element handles for query/inspection capabilities use opaque `element_ref` semantics based initially on Revit `Element.UniqueId`; numeric `ElementId` must not become the durable chaining contract.
- CAP-0001 `active_view.element_id` remains unchanged because it describes current context rather than a durable element handle.
- Revit-version-specific API differences should be confined to a compatibility boundary rather than scattered throughout capability or MCP-facing code.
- Autodesk Revit 2026.5 (`26.5.0.55`) preloads a .NET 10 generation host and RevitAPI `26.5.0.0` while the current 2026 add-in remains `net8.0-windows` compiled against Nice3point `2026.4.10`. The add-in loaded and completed handshake plus ExternalEvent-backed capabilities on that host; this is recorded compatibility evidence, not authorization to change the accepted TFM/API matrix.
- Autodesk Revit 2025 (`25.4.30.30`, build `20250815_1515(x64)`) preloads RevitAPI `25.4.30.0` while the 2025 add-in remains `net8.0-windows` compiled against Nice3point `2025.4.60`. The journal recorded that assembly conflict and `AddInLoadFailureMessage: NoError`. Handshake, `revit_get_context`, query, and bounded inspection completed on that host.
- Autodesk Revit 2027 (`27.0.10.13`, build `20260330_1515(x64)`) preloads RevitAPI `27.0.10.0` while the 2027 add-in remains `net10.0-windows` compiled against Nice3point `2027.2.0`. The journal recorded that assembly conflict and `AddInLoadFailureMessage: NoError`. Handshake, `revit_get_context`, query, and bounded inspection completed on that host.
- Cross-version compatibility requires all supported Revit add-in variants to compile in CI; local compilation against one Revit release is insufficient.
- Capability contracts are transport-neutral below the MCP adapter and must not depend on a specific LLM/client.
- `revit_get_context` is bounded by design: no model enumeration, selection enumeration, file paths, usernames, or cloud project identifiers in the base result.
- CAP-0002 remains bounded by intentional filters, a maximum of 100 returned references, exact server-side match counting, and no per-element detail payload.
- CAP-0003 is bounded by at most 10 inspected refs, explicit field/parameter projection, at most 20 returned parameter entries per element, and 512-character parameter display values. It has no all-parameters mode.
- Parameter display-name lookup in CAP-0003 is intentionally a read-oriented localized convenience. It does not establish a stable language-independent/write-safe parameter identity.
- CAP-0003 must not expose raw Revit internal-unit doubles as if they were portable quantities; machine-readable quantity/unit semantics require a separate accepted design.
- Bridge capability compatibility is explicit, not numeric. Current implementation is handshake `{1,2,3,4,5,6,7,8,9,10}`, get-context `{2,3,4,5,6,7,8,9,10}`, query-elements `{3,4,5,6,7,8,9,10}`, get-elements `{4,5,6,7,8,9,10}`, describe-parameters `{5,6,7,8,9,10}`, get-parameter-values `{6,7,8,9,10}`, get-mep-topology `{7,8,9,10}`, preview-parameter-updates `{8,9,10}`, request-parameter-update-review `{9,10}`, and apply-parameter-updates `{10}`. Unknown v11 is unsupported. Official MCP-client live functional validation of apply on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. Induced Revit failure-dialog behavior remains deferred validation debt.
- A host must not advertise bridge protocol version 2 unless a functional `revit.get_context` capability service is attached; version 3 requires get-context + query-elements; accepted version 4 requires get-context + query-elements + get-elements; accepted version 5 requires those plus describe-parameters; accepted version 6 requires those plus get-parameter-values; accepted version 7 requires those plus get-mep-topology; accepted version 8 requires that complete prefix plus preview-parameter-updates. Preview alone does not advertise v8. Version 9 requires that complete prefix plus request-parameter-update-review. A preview host without request-review advertises v8, not v9. Version 10 requires that complete v9 prefix plus apply-parameter-updates. Apply without request-review does not advertise v10.
- WebMCP must remain in scope as an emerging integration surface.
- The public repository must not contain confidential internal discussions, project information, credentials, or organization-specific sensitive details.
- Arbitrary AI-generated code execution inside Revit is not part of the normal production capability surface.
- The broader Revit UI and chat strategy remains open. ADR-0010 accepts `DockablePane -> WPF -> bundled local WebView2` as the preferred v1 approval presentation direction. Native `RevitMCP.Addin` remains the approval authority. The production approval presentation is a DockablePane, WPF host, and bundled local WebView2 page. It is not the approval authority and cannot consume an approval.

## Next task

PR #67 is merged. Main before PR #72 contained Bridge v9 request-review. Official MCP-client to stdio Server to Bridge v9 to Revit 2026.5 live validation of request-review is **PASS**. The trusted approval UI before/proposed replay is **PASS**. That earlier validation recorded `tools/list` as exactly 8 tools.

PR #68 is merged. PR #69 is merged. ADR-0011, CAP-0008, and LIFECYCLE-0004 are **Accepted**. Dave, Product Owner, accepted them on 2026-10-07. CAP-0008 conforms to Accepted ADR-0011 and includes `audit_failed`.

The process-owned LIFECYCLE-0004 apply-attempt store infrastructure is implemented. The process-owned ADR-0011 v1 local audit-writer infrastructure is implemented. The CAP-0008 apply path, Bridge protocol v10, and `revit_apply_parameter_updates` are implemented. Official MCP-client live functional validation on Revit 2026.5 build `26.5.0.55` at SHA `517bca8ddb8ecf3bab11cb14738ef8e0c9937353` is **PASS**. `tools/list` was exactly 9 and the selected Bridge protocol was 10.

The remaining checkpoint is a later live exercise of induced Revit warning/error failure-dialog behavior, once a safe deterministic disposable scenario exists. That scenario was not run and is not passed.

CAP-0009 `revit_get_warnings` is **Accepted** and implemented. Dave, Product Owner, accepted it on 2026-10-09. It is a bounded read of persistent failures posted on the active document. Contracts, Addin, Bridge protocol 11, and the stdio MCP tool are implemented. Typed-Bridge and official MCP live validation on Revit 2026.5 build `26.5.0.55` at SHA `47b2784ae90b8ae08f3ffb64fc8345f779647184` is **PASS**. User-interface work is outside this capability. The induced failure-dialog exercise remains deferred validation debt.

BRIDGE-0011 is implemented. It names `revit.get_warnings` on bridge protocol version 11 and preserves protocol versions 1 through 10 by explicit sets. That Revit 2026.5 session recorded a full-host advertisement whose selected protocol was 11. BRIDGE-0012 later specifies protocol v12. v11 is not redefined: a negotiated v11 connection still omits `document_id` and still rejects an empty filter object. Unknown v13 is unsupported.

### Live-tested CAP-0009 on Autodesk Revit 2026.5 (`26.5.0.55`)

Date: 2026-10-09. Tested SHA `47b2784ae90b8ae08f3ffb64fc8345f779647184`, the merge of PR #75. Same Revit session for both documents. No production model. No `.rvt` committed. No save. `is_modified` stayed false before and after. The live harness remains untracked under `tools/`. Revit 2025 and Revit 2027 were not in this session. Description truncation, unresolved element ids, and an empty `failure_key` filter were not manufactured.

Typed Bridge, real `NamedPipeBridgeClient`, handshake selected protocol 11 with supported versions `[11,10,9,8,7,6,5,4,3,2,1]`:

- Autodesk sample **Snowdon Towers Sample Plumbing**: `matched_count` 7, counts `document_corruption=0`, `error=0`, `warning=7`, `other=0`, 3 definition rows. Truncation reason `elements` on 2 returned messages. An element filter kept 2 messages and reported `missing-ref` in `unmatched_element_refs`. `max_warnings=1` kept `matched_count` 7, returned 1 message, and reported truncation reason `warnings`. A wrong `document_id` returned `DOCUMENT_CONTEXT_CHANGED`.
- New empty **Project1**, same session: `matched_count` 0, all four counts 0, `truncated` false. A wrong `document_id` returned `DOCUMENT_CONTEXT_CHANGED`.

Official MCP client `ModelContextProtocol.Client.McpClient` 2.2.0 through stdio `RevitMCP.Server`:

- `tools/list` was exactly 10 tools and included `revit_get_warnings`. No dotted Bridge RPC name was exposed.
- **Project1**: `matched_count` 0, all four counts 0, `truncated` false, and `unmatched_element_refs` was absent. A wrong `document_id` returned `DOCUMENT_CONTEXT_CHANGED`.
- **Snowdon Towers Sample Plumbing**: `matched_count` 7, the same four counts, truncation reason `elements`. The element filter kept 2 messages and reported `missing-ref`. `max_warnings=1` returned 1 message with truncation reason `warnings`. A wrong `document_id` returned `DOCUMENT_CONTEXT_CHANGED`.
