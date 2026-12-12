# P3.0 ChatGPT Enterprise provider

- Status: Proposed work order for [ADR-0036](adr/ADR-0036-chatgpt-enterprise-provider-architecture.md). Blocked pending Enterprise plan-usage eligibility and BIM-IT qualification.
- Date: 2026-12-11
- Acceptance: Dave authorized this documentation on 2026-12-11. The provider stays unaccepted until those two facts are confirmed.
- Revision: 2026-12-11. The Tech Lead approved the architecture at `759396f`. Sign in with ChatGPT and the direct Responses API remain the preferred path. Codex App Server, API-key billing, and shared credentials are not pursued. The questions for OpenAI and the tenant administrator stay open. No live authentication or inference experiment is authorized. Provider implementation is not started. The P3 UX composer menu is presentation only and still offers GitHub Copilot alone.

GitHub Copilot stays the only selectable Assistant provider until this work is approved. Approval means the Product Owner accepts the ADR, the feasibility gate below has passed, and a later slice explicitly enables selection. ChatGPT Desktop registration ([ADR-0034](adr/ADR-0034-local-mcp-client-registration.md)) stays an external MCP client. It is not this provider.

## Eligibility conclusion

Enterprise **identity** sign-in is verified. Enterprise **plan usage** is not. Public docs name Plus and Pro, and for commercial apps also Go and Business. They do not name Enterprise as a plan that can pay for Responses API calls. BIM-IT's qualification for the open-source plan-usage flow is also unconfirmed: the Assistant is local, the repository is public, and it has no license. Neither fact is a documented partner or private-client grant.

Do not implement the provider on an assumption. Do not replace the gap with API-key billing or with Codex login. The next step is the written questions below, then P3.1 only if those answers leave path A open.

## Two paths, compared with Copilot

Evidence, assumptions, and preview limits are in ADR-0036. The conclusion is:

**Path A stays the proposed provider.** Sign in with ChatGPT plan sharing, then the direct Responses API, behind `IAssistantAgentRuntime`. It can match the Copilot empty-mode boundary: BIM-IT owns the tool allow-list, Skills, instance binding, the in-memory transcript, and the Revit approval pane. Enterprise plan usage and BIM-IT’s qualification for that flow stay unconfirmed.

**Path B is not selected and is not a bypass.** Codex App Server `account/login/start` with `type: "chatgpt"` is Codex’s own login. Codex holds the tokens. The app-server page says that authentication has never been permitted for commercial or hosted services, and it points commercial embedding at Sign in with ChatGPT. Codex the product is documented for Enterprise accounts, including separate local and cloud controls and, on some agreements, USD token billing. That product statement does not grant `chatgpt.tokens.use.direct`.

Path B is a second agent. Published flags can turn off some tools (`features.shell_tool`, `web_search = "disabled"`, multi-agent, plugins). They do not document an empty mode. `features.unified_exec` still leaves one-shot `exec_command`. `dynamicTools` is experimental. Codex keeps its own transcript, skills, and command/file approval channel. Exclusive BIM-IT control of tool admission, Skills, Revit binding, and trusted approval is not established. The protocol schema is generated from the installed Codex version. WebSocket is experimental and unsupported.

Supplying a Sign in with ChatGPT token to app-server (`env_key` or experimental `chatgptAuthTokens`) is neither path. It keeps path A’s eligibility problem and adds path B’s agent surface.

| | Copilot today | Path A | Path B |
|---|---|---|---|
| Credential | Existing GitHub login. No BIM-IT token. | Assistant-held plan token, only after a grant. | Codex-held ChatGPT login. |
| Tool surface | BIM-IT allow-list only. | BIM-IT function tools only. | Codex shell, filesystem, MCP, and other built-ins, plus experimental dynamic tools. |
| Approval | Revit pane. | Revit pane. | Codex approvals as well as the Revit pane. |
| Enterprise inference | Copilot plan, already in use. | Unconfirmed. | Codex product use is documented. Embedding permission is not. |

## Questions to ask before any live sign-in

### OpenAI

1. Does ChatGPT Enterprise include `chatgpt.tokens.use.direct` and `POST /v1/responses`, or do the published plan lists exclude it?
2. Does this public repository, which has no license, qualify for the local open-source Sign in with ChatGPT flow, or is the commercial interest form required?
3. Which retention, training, Compliance API, and admin-audit rules apply to Enterprise Responses calls made with `store: false`?
4. May a local third-party Windows product embed `account/login/start` with `type: "chatgpt"`, given that app-server authentication has never been permitted for commercial or hosted services?
5. Confirm that native Codex login does not waive Sign in with ChatGPT eligibility, and that `chatgptAuthTokens` is not a substitute.
6. Is there a supported non-experimental configuration that disables shell, one-shot `exec_command`, filesystem tools, network, web search, MCP, apps, plugins, multi-agent, hooks, and Codex skills, and leaves only host-executed tools?
7. Can `thread/start` be ephemeral, and does `history.persistence = "none"` keep the transcript out of `CODEX_HOME`?
8. Does an unknown `clientInfo.name` block Enterprise Codex use, or only Compliance Logs attribution?
9. On a token-based Enterprise agreement, is embedded app-server usage billed in USD to the workspace, and is that the employee’s ChatGPT plan rather than a separate API bill?

### Tenant administrator

Read the existing console. Change nothing.

1. Is Sign in with ChatGPT identity allowed, and is there a separate Enterprise control for using the ChatGPT plan? Which role can change it?
2. Can a member set an app usage limit on this workspace?
3. Is Codex Local enabled, and is Codex Cloud still off?
4. Which Codex billing model applies: allowance, credits, or token-based USD? What is the member limit and the reset?
5. Do current requirements restrict login method, workspace, sandbox, shell, MCP, or web search?
6. Can members switch from the Enterprise workspace to a personal ChatGPT account?
7. Do guest or view-only seats block Codex Local as well as Codex Cloud?

## P3.0 — this proposal

[ADR-0036](adr/ADR-0036-chatgpt-enterprise-provider-architecture.md) and this plan are the architecture record. The Tech Lead approved that record at `759396f`. Dave authorized the documentation merge. The ADR stays Proposed and blocked.

P3.0 is design. Provider implementation is not started. The P3 UX composer menu is a later presentation slice and does not start the provider. No live authentication or inference experiment is authorized.

## P3.1 — feasibility gate

A separate Product Owner approval starts this slice, and only after the OpenAI and tenant-admin questions above have answers that still leave path A available. It is the smallest observation that can confirm or reject Enterprise plan usage for path A. It is not a provider implementation. It does not start Codex, and it does not call `account/login/start`. A path A refusal does not open a path B experiment.

Before any browser sign-in:

1. Confirm in writing, from OpenAI's current docs or from OpenAI, whether a locally installed BIM-IT build with this repository's license status may use the open-source Sign in with ChatGPT flow. If OpenAI requires the commercial interest form, stop and record that. The form is not an API-billing design.
2. Ask the tenant admin to read the existing Admin Console and report whether an Enterprise workspace has a plan-usage permission distinct from identity sign-in, and whether employee usage limits exist. Record the answer. Change no setting.

Only if both answers leave the flow available, one employee signs in to their own Enterprise workspace with the official loopback flow:

- The probe is temporary and lives outside `BimIt.Revit.Assistant`, `BimIt.Revit.Addin`, and `BimIt.Revit.Server`. It is not merged as product code.
- It uses the system browser and `http://127.0.0.1` with the documented path. It does not read ChatGPT Desktop, Codex, or browser stores.
- The prompt is a fixed public sentence with no Revit model, no Skill, and no customer document. Revit stays closed.
- Record granted scope names, HTTP status, `error.code` when present, and whether `response.completed` arrived. Record no token, authorization code, email, or raw credential file.
- If `chatgpt.tokens.use.direct` is absent, stop before `POST /v1/responses`.
- If the call returns `subscription_sharing_user_not_eligible`, stop. That is the blocker, recorded as such.
- If the no-content call completes, one extra call may send a local echo function tool, still with no Revit data, using the tool form in the current preview page. `subscription_sharing_unsupported_capability` sends the adapter design back for revision.
- Then revoke the refresh token, delete the local probe files, and say whether revocation was confirmed.

The validation write-up follows the P1 rule: no project name, no person name, no token. A failure closes the provider. It does not open an API-key slice.

P3.1 also leaves the data-governance gap in ADR-0036 unresolved unless OpenAI documents which Enterprise retention and training rules cover these calls. Model content waits on a separate Product Owner acceptance of that gap.

## P3.2 — Assistant authentication boundary

Starts only after P3.1 shows an Enterprise workspace can grant `chatgpt.tokens.use.direct`.

- Sign-in, refresh, revocation, and DPAPI storage live in `BimIt.Revit.Assistant`.
- One `urn:uuid:` host id per Windows user, created before the first sign-in, shared by every Assistant process of that user, with one refresh lock.
- IPC and the WebView carry an action (`start`, `sign-out`, `select account`) and, after validation, email, plan-usage state, and a safe error code. They do not carry tokens, codes, or PKCE material.
- Identity without plan usage is stored and shown, and the runtime stays `unavailable`.
- Account and workspace become active only after the matching validated registration. A declined or ineligible grant does not switch billing path or selected provider.
- Automated tests use fake token responses and a temporary directory. They do not open a browser, call OpenAI, or read a real profile.

## P3.3 — Responses adapter

Starts only after P3.2. Implements `IAssistantAgentRuntime` with direct `POST /v1/responses`.

- `store: false`, `stream: true`, success only on `response.completed`. The product still returns one turn. Token deltas stay inside the adapter.
- Instructions carry BIM-IT guidance and Skill summaries. No `system` role item. No `previous_response_id`. The transcript is in-memory and cleared on New Chat, reset, and shutdown.
- Tools go through the existing read policy, UI-interaction admission, proposal tools, `bimit_read_skill`, and generated-write preview. The adapter adds no tool and no hosted MCP connector.
- Model slug comes from that account's `GET /v1/models` display set. A different JSON shape fails closed.
- Unsupported preview fields are omitted. A local input bound fails the turn in the Assistant when it is exceeded.
- The OpenAI .NET client, if used, is referenced only by `BimIt.Revit.Assistant`. The access token is set on that client in memory. It is not an environment variable and not a Copilot or Server setting.
- Tests use a local fake HTTP server. CI makes no OpenAI call. GitHub Copilot tests stay green.

## P3 UX — composer provider dropdown

Recorded 2026-12-10 in [ASSISTANT_CONNECTIVITY_AND_UX.md](ASSISTANT_CONNECTIVITY_AND_UX.md). Independent of P3.1. It can be implemented while the gate is open. The composer menu is implemented as presentation. The Product Owner accepted the live Revit check on 2026-12-11, about 8:20 PM America/Toronto, on the deployed add-in `b8146ee`. The record is the P3 UX checklist in that note. GitHub Copilot stays the only selectable provider.

- `#provider` is a compact menu: the GitHub mark, Copilot · Auto, and a chevron. The menu opens above the composer at about 320 px and about 480 px pane width.
- `AssistantProviderChoice` still accepts only `github-copilot`. The posted `selectProvider` action stays that id.
- The host snapshot is the provider state. Manage AI providers opens Settings → Connections → AI Providers.
- AI Providers still shows live Copilot state. OpenAI and Anthropic still say Coming soon and have no connect control.
- The redesign adds no runtime, no transport, and no approval path.
- Automated UI-message tests still reject an unknown provider id. Revit check is the existing P2A checklist items for the composer and AI Providers, plus the new control at both widths.

A ChatGPT row is not part of this phase.

## P3.4 — explicit selection and Revit validation

Starts only after the Product Owner accepts ADR-0036, P3.1 has passed, and the Product Owner has accepted the data-governance gap for model content.

- The person chooses ChatGPT explicitly. Copilot remains selectable. A ChatGPT error leaves the choice unchanged.
- The redesigned control shows the validated email and the plan-usage state. It does not show a workspace name unless a verified field exists.
- The first Revit pass is read-only: model context, one Skill load, and one selection question, on the employee's own Enterprise account, against a non-production model the Product Owner names.
- Preview and approval, if exercised, use the existing card and Revit-local Approve. This slice adds no write authority.
- The write-up records the account's model slug, safe error codes, and whether plan usage was consumed. It records no token and no customer identifier beyond what P1 already allows.

## Out of scope

- TetraAgent research, endpoints, or credentials
- API keys, shared platform keys, and Organization billing
- Implementing Codex app-server, native Codex login, or `chatgptAuthTokens`
- A live Codex sign-in, including as a fallback when path A is refused
- ChatGPT Desktop or Codex credential import
- Hosted MCP, tunnels, and HTTP exposure of `BimIt.Revit.Server`
- New Revit tools, Bridge protocol changes, and approval changes
- Enterprise Admin Console edits and license-file changes
- Copying credentials to another machine
- Streaming tokens into the WebView
- A French Canadian catalog

## Acceptance for P3.0

- ADR-0036 is Proposed, blocked pending Enterprise plan-usage eligibility and BIM-IT qualification, and linked from the ADR index.
- Verified facts, preview limitations, assumptions, and the Enterprise blocker are separate.
- Path A and path B are compared with Copilot. Path B is not selected and is not a bypass.
- The OpenAI and tenant-admin questions are listed. No live authentication or inference experiment is authorized. Provider implementation is not started. The P3 UX composer menu is presentation only.
- The plan gates implementation on P3.1 and gates model content on the data-governance decision.
- `main` behavior is unchanged.
