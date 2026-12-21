# Assistant connectivity and UX direction

- Status: Approved by the Product Owner on 2026-12-08, before business-workflow work
- Slice in this change: P2A, Assistant presentation only
- P1 record: [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md)
- Architecture: [ADR-0013](adr/ADR-0013-bim-it-assistant-local-architecture.md), [ADR-0014](adr/ADR-0014-provider-neutral-assistant-agent-runtime.md)
- P2B.1: [ADR-0034](adr/ADR-0034-local-mcp-client-registration.md), accepted 2026-12-10. Plan: [P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md](P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md).
- P2B.2: [ADR-0035](adr/ADR-0035-claude-desktop-mcp-registration.md), accepted 2026-12-11. Plan: [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md](P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md). Implemented. Live check: [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md](P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION_VALIDATION.md).

## Direction

The Assistant pane stays a compact dark DockablePane. The existing BIM-IT logo stays in the upper left. The provider selector sits with the message composer. Connection status stays short and matches runtime state. Diagnostics stays available and is visually quiet. New Chat, Settings, attachment, and Send stay on the existing message boundary. The three quick actions stay Model context, Analyze warnings, and Active view elements.

Settings keeps General and Skills and adds Connections. Connections has two sections:

- **AI Providers.** GitHub Copilot shows the live runtime state already posted to the page (`ready`, `starting`, `unavailable`, `not_configured`, or the raw state if a later build adds one). OpenAI and Anthropic are named as future integrations and show Coming soon. They have no connect control and no simulated session.
- **MCP Clients.** An external client launches `BimIt.Revit.Server.exe` itself over local STDIO. That client is not an Assistant AI provider. The page can register the user-level `bim-it_revit` entry for ChatGPT Desktop and Codex after Add server or Update server. It does not show that client as connected. The only live session line is the Assistant's own server session. Manual steps stay available. The 2026-12-08 P2A pass was manual-only; ADR-0034 is the registration contract.

The ChatGPT Desktop steps follow the OpenAI desktop MCP documentation checked on 2026-12-08 ([Model Context Protocol](https://learn.chatgpt.com/docs/extend/mcp)): Settings, MCP servers, Add server, STDIO, command set to the absolute path of `BimIt.Revit.Server.exe`, Save, then Restart in that app. chatgpt.com cannot launch this local executable. A development build is `src/BimIt.Revit.Server/bin/Release/net10.0/BimIt.Revit.Server.exe`. BIM-IT does not store a credential. A write touches only the user `bim-it_revit` entry, and only after the explicit control.

## What this slice does not change

- Server, Bridge, production `tools/list`, and Bridge protocol
- Approval enforcement and controlled-write review
- The closed WebView message set and content security policy
- Provider selection: the only selectable provider remains GitHub Copilot
- Skills, attachments, diagnostics, chat, proposals, and the generated-write preference

No new provider runtime, HTTP transport, or tunnel is included in P2A. Client registration is the later P2B.1 slice, not this one.

## Language

The interface stays English. New user-facing strings carry stable `data-copy` keys in `src/BimIt.Revit.Addin/Assistant/Ui/index.html`. Strings filled from runtime state live in `assistantCopy` in `app.js`. A later French Canadian catalog can replace those keys. This slice does not add a localization framework.

## Why this is not a new ADR

P2A does not change process topology, transports, tool contracts, or the trust boundary. [ADR-0014](adr/ADR-0014-provider-neutral-assistant-agent-runtime.md) already says a later adapter can implement the same runtime contract. This note does not authorize that adapter.

These later choices need Tech Lead review before implementation:

- an OpenAI, Anthropic, or local-model runtime
- automatic MCP client registration
- credential handling
- HTTP or a tunnel
- treating an external client as connected without evidence from that client
- the shape of the French Canadian catalog

## P3 — composer provider dropdown

Product Owner, 2026-12-10: the provider dropdown in the message composer needs a redesign. The control was the native select `#provider` in `src/BimIt.Revit.Addin/Assistant/Ui/index.html`. Its alignment, padding, typography, and menu were not part of P2B.1.

This requirement does not change the provider set. GitHub Copilot stays the only selectable provider. OpenAI and Anthropic stay Coming soon on AI Providers, with no connect control and no simulated session. The redesign does not add a provider runtime, a transport, or an approval path.

The presentation is implemented. `#provider` is a compact menu button in the composer bar: the original GitHub mark, the label Copilot · Auto, and a chevron. The menu opens above the composer. GitHub Copilot is the only row, and the host snapshot's `active` flag marks it selected. The same snapshot supplies the state text. Manage AI providers opens Settings → Connections → AI Providers. The page posts `selectProvider` with `github-copilot` only. `AssistantProviderChoice` still rejects every other id. The WebView content security policy and local asset policy are unchanged. The Assistant asset revision is `2026-12-11.3`.

Enter in the message field submits the current composer form. Shift+Enter inserts a newline. The field's key handler calls `requestSubmit` on that form, so the existing submit listener remains the only `sendCommand` post. Empty and whitespace-only text is not sent. A repeated Enter keydown does not submit again. Enter during IME composition, including the Enter that commits a composition, does not submit. Enter in the provider menu, Settings, and the approval controls is not handled by that field listener. The attachment control stays a button, and Send stays the form's submit button.

[ADR-0037](adr/ADR-0037-anthropic-subscription-feasibility.md) is Proposed and deferred. Anthropic stays Coming soon. The keyboard change does not add a provider. The recommendation remains to defer Anthropic.

[ADR-0036](adr/ADR-0036-chatgpt-enterprise-provider-architecture.md) stays Proposed and blocked pending Enterprise plan-usage eligibility and BIM-IT qualification. ChatGPT would be added only after acceptance and a feasibility gate. The sequence is [P3_CHATGPT_ENTERPRISE_PROVIDER.md](P3_CHATGPT_ENTERPRISE_PROVIDER.md).

### Live Revit keyboard checklist

Load the add-in built from `eaeb708`. Automated tests do not open Revit. The Assistant asset revision is `2026-12-11.3`. GitHub Copilot stays the only selectable provider.

#### Live check result — 2026-12-12

The Product Owner accepted this check on Saturday 2026-12-12, America/Toronto, on the Revit 2026 Release add-in deployed from `eaeb708`, asset revision `2026-12-11.3`. He wrote: "tout fonctionne parfaitement. Je te confirme que les test sont tous success." Every keyboard check passed. This record is not a merge pass. He did not report a document name, a Revit build number, or a failure.

1. Enter submits through the existing form.
2. Shift+Enter inserts a newline.
3. Empty or whitespace does not send.
4. Send and attachment still work.
5. Enter inside the provider menu does not send the chat.

The screenshot of the Assistant pane shows status Ready with a green check. The composer shows the paperclip, the GitHub mark, Copilot · Auto, the chevron, and a blue Send button. The placeholder is "Ask anything about your Revit model...".

Two questions were asked:

- "quel est le nom de la vue active?" The answer was "Le nom de la vue active est SYNCHRONISATION." Tools named: `revit_get_context` and Read skill.
- "J'ai combien de luminaire dans le projet?" The answer was "Le projet contient 2 615 luminaires (catégorie « Lighting Fixtures »)." Tools named: `revit_get_context`, `revit_query_elements`, `revit_run_csharp_query`, and Read skill.

### Live Revit visual checklist (P3 UX)

Load the add-in built from this change. Automated tests do not open Revit. GitHub Copilot stays the only selectable provider.

#### Live check result — 2026-12-11

The Product Owner accepted this check on Revit 2026, about 8:20 PM America/Toronto, on the deployed add-in `b8146ee`. All six checks passed. This record is not a merge pass.

1. The closed and open selector were accepted. The closed state shows the GitHub mark, Copilot · Auto, and the chevron beside the attachment and Send buttons.
2. Resizing the pane produced no overflow.
3. Arrow keys, Tab, and Escape worked.
4. Manage AI providers opened the right page.
5. Return to chat worked.
6. A simple Copilot question worked. The question was how many electrical outlets are in the project. The Assistant status was Ready. The answer was 1732 placed outlets in the host model, including normal, USB, special, and emergency outlets, including ceiling and floor devices, and excluding direct connections and other electrical devices. Tools used: `revit_get_context`, `revit_query_family_types`, and Read skill.

## Live validation (2026-12-08, P2A)

The Product Owner completed all 15 live checks on Revit 2026.5 using Release `c187c92`, including a controlled Comments change to `P2A`, the approval card, and Undo. Functional validation passed. Visual quality was refined after that pass. The observations below are kept as recorded.

The Product Owner confirmed the BIM-IT logo is visible in the upper left. Follow-up: make the logo a little larger, and match the "Assistant" title beside it to the logo. Addressed in the visual polish: the same `logo.png` is larger, and the title is vertically centered with it.

Settings pages open. The message composer stays visible behind Settings. The Product Owner said it should not. Hide the chat zone while Settings is open. Addressed in the visual polish: the composer is hidden while Settings is open. A delivered approval review stays on screen and is not reported as visible when it is covered.

GitHub Copilot showed `GitHub Copilot · Ready`, matching Diagnostics. Remove or rewrite the explanatory sentence under the provider title. Consider showing Ready in green. Addressed in the visual polish: the card shows the live state only, and Ready uses the success color.

OpenAI and Anthropic showed Not available, with no Connect button. The visual polish changes that label to Coming soon. They still have no Connect control and no simulated session.

MCP Clients showed the manual ChatGPT Desktop STDIO steps and stated that BIM-IT does not report ChatGPT as connected. The development executable path wrapped in the middle of `Server`. Keep that path on whole path segments. Addressed in the visual polish: the steps sit in a collapsible section, the status stays truthful, and the path breaks only after slashes.

Model context and Analyze warnings returned the same facts as before. Present those results with bullets and line breaks so they are easier to read. Still open. Result formatting is a separate follow-up.

Active view elements matched the open view (24 returned) but showed a dense list of raw identifiers. Present that result for a person, not as a wrapped id dump. Still open. Result formatting is a separate follow-up.

Generated model changes was ON. Toggling it produced no error.

A Comments change on one selected element showed the approval card. Approve applied `P2A`. Undo restored the previous value. The Product Owner wants both the approval card and the Revit result shorter. Still open. The approval-card redesign is a separate follow-up. Approval enforcement and controlled-write semantics are unchanged.

The checklist passed on Revit 2026.5 with Release `c187c92`. The visual polish is not another Revit pass.

## Final visual validation (2026-12-09, P2A)

The Product Owner completed the eight visual checks on Revit 2026.5 using Release `e0b5961`. The loaded add-in was `DB780A1A83B73522`, the Assistant `84C6BB619F104006`, and the server `B2891539778AC9AE`.

Passed: logo and header proportions, composer layout, aligned paperclip, provider selector and Send, Settings hiding the composer, AI Providers and MCP Clients, expandable MCP steps with the executable path intact, an approval card that stayed reachable while Settings was open, and a return to chat with a sent message.

During that pass the OpenAI mark differed from the original, and the Claude mark did not. The Product Owner accepted the layout and asked for the original marks. This change applies those marks. GitHub stays as accepted. ChatGPT Desktop keeps the OpenAI mark. Result formatting and the shorter approval card stay open.

## Revit validation checklist

Load the add-in built from this change. Automated tests do not open Revit.

1. Open BIM-IT Assistant. The BIM-IT logo is in the upper left, and the pane is dark.
2. Resize the pane to about 320 px and about 480 px. Header, quick actions, composer, and settings do not scroll sideways.
3. The provider control sits with the composer and offers GitHub Copilot. The short status matches Diagnostics: Ready, Starting, Unavailable, AI provider unavailable, or Connected.
4. Diagnostics still opens and still lists Revit/Bridge, Assistant, MCP, and AI Provider.
5. New chat, attach, and send still work. The three quick actions still run.
6. Settings opens General, Skills, and Connections. General still toggles generated model changes. Skills still lists skills.
7. AI Providers shows GitHub Copilot with the live runtime state. OpenAI and Anthropic say Coming soon and have no Connect button.
8. MCP Clients explains local STDIO and the ChatGPT Desktop steps. It does not say ChatGPT is connected.
9. Approval still appears only on the existing review path. This slice does not approve or apply a change.

## Normal presentation and Diagnostics

The Assistant starts with Diagnostics off. During a turn it shows the current step. Afterward it counts distinct Skill names from completed runtime reads with validated details. Repeated files from one Skill count once. A start alone or a completion without details cannot increase the count. The summary flags unconfirmed reads, truncated text and incomplete recording at the 32-event limit. A read establishes no conclusion about model correctness.

Enable **Diagnostics** to see Used Tools and expand **Activities** on earlier responses in the same conversation. The toggle changes presentation only. New Chat clears the transcript and disclosure state. Errors, warnings, the trusted review card and rejection feedback remain independent of the toggle.

### Live Revit check for this change (pending)

Use a disposable project, matching Release binaries and Assistant assets `2026-12-21.1`. Record the Revit build. Use synthetic Skills only.

1. At 320 and 480 px, add two external folders with the native picker, import a Skill and open the custom folder. Collapse one source, search by description and filter by status. Toggle a duplicate to resolve a conflict. Check that Reload preserves filters, group state and selection without horizontal scrolling.
2. Inspect `SKILL.md`, two references and a file longer than 64,000 characters. Check the truncation notice. Change or remove a reference outside the pane before selecting it again. Check that stale text clears. Disconnect a test source, reload, then remove the unavailable folder.
3. With Diagnostics off, ask a question requiring multiple references. Check compact progress, the distinct Skill count and absence of technical activity details. Turn Diagnostics on after the reply and compare the count with recorded completions. Expand a file, toggle twice, then send another question. Verify the earlier disclosures and separate histories. Check the limit notice in both modes if a turn reaches the ceiling.
4. In each mode request a controlled preview, check warnings and toggle Diagnostics while review is pending. Reject in the original mode. Expect one “Proposition rejetée.”, no pending card and no model change. Check persistence after reopening the pane and clearing after New Chat. Record any unexercised cases as pending.

## Per-turn activities — original trace validation procedure

Use a disposable project and synthetic Skills with distinct names and reference files. Record the Revit build and Assistant revision. The live record below identifies the checks completed so far.

1. Enable Diagnostics and send a read-only chat request. Watch the Working card during execution. After the reply, expand Activities and compare the event order with what was visible live. Each response starts collapsed. A start alone establishes only that the operation began.
2. Ask for specific information from two references of the first Skill and one from the second. Check the exact validated names and relative files for the reads that occurred. Expand each successful read and compare its source and package SHA-256 with Settings. Repeat a read and check that both occurrences remain visible.
3. Read a synthetic reference longer than 64,000 characters and compare its truncation indicator with a short reference. Request a missing reference. If the agent attempts it, check that no successful file read or raw arguments appear for that attempt. Record any scenario the agent did not exercise as unverified.
4. Inspect a turn that reaches the 32-event ceiling. Verify the limit notice and chronological prefix. Send a second question, inspect both histories, then start New Chat and verify both disappear. Interrupt a running request and check that its live activity clears and stays out of the following turn.
5. In the disposable project, request a controlled-write preview. Expand the history and confirm that doing so leaves the proposal pending. Reject it using the existing Revit approval controls. Verify that the card disappears and the conversation shows “Proposition rejetée.” once. Refresh the panel and check that the confirmation persists, then start New Chat and check that it clears. Record the actual checks separately from this procedure.

The rejection confirmation is emitted from the trusted Revit outcome after it is recorded. An invalid or dismissed outcome produces no rejection confirmation. Repeated rejection notices for the same retained intent are ignored. The confirmation uses fixed text and includes no intent identifier or model summary. Automated tests cover these cases.

### Live record — 2026-12-21

Dave exercised the natural-language workflow in a test model in Revit 2026. Loaded module paths and local file hashes were checked against the prepared builds. Revit reported product version `20261015_1515(x64)`. The Assistant displayed Ready. Private model and Skill details remain in the local record outside this repository.

On `c86a9d4`, Assistant asset revision `2026-12-18.2`, Dave confirmed visible live activities, exact names for three Skills, four distinct reference files, source and package hashes, and `Truncated: No`. The first response recorded 26 events and the next recorded eight. He confirmed that the previous history and expanded details survived snapshot refreshes, the new response started collapsed, and New Chat cleared the conversation. Traces supplied after each response support these observations.

The first rejection removed the approval card without a visible confirmation. After the correction and a verified restart on `fc080c1`, Dave supplied a new pending preview, then rejected it. His screenshot shows one “Proposition rejetée.” message and the approval card absent. He checked the selected element's parameter in Revit and confirmed it retained its initial empty value. Closing and reopening the Assistant pane preserved the single confirmation. New Chat then cleared the response, confirmation and activities, with the approval card still absent.

The preview response's trace contained the safe-write Skill read and preparation phases. It did not expose a distinct preview operation. The live exercise validates the observed preview/rejection path. Approved application, actual reference truncation, unsafe metadata rejection, the 32-event ceiling and in-flight cancellation remain untested live. Automated suites previously passed 417 Assistant tests and 1,244 add-in tests; the rejection correction passed all 1,246 add-in tests. This record is for Tech Lead review and does not constitute merge approval.
