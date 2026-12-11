# P3.0 ChatGPT Enterprise provider

- Status: Proposed work order for [ADR-0036](adr/ADR-0036-chatgpt-enterprise-provider-architecture.md)
- Date: 2026-12-11
- Acceptance: pending. Dave is the Product Owner.

The ADR is the contract. This note is the sequence. P3.0 publishes both and stops. It contains no product code, no credential experiment, no paid API call, no Admin Console change, and no merge.

GitHub Copilot stays the only selectable Assistant provider until this work is approved. Approval means the Product Owner accepts the ADR, the feasibility gate below has passed, and a later slice explicitly enables selection. ChatGPT Desktop registration ([ADR-0034](adr/ADR-0034-local-mcp-client-registration.md)) stays an external MCP client. It is not this provider.

## Eligibility conclusion

Enterprise **identity** sign-in is verified. Enterprise **plan usage** is not. Public docs name Plus and Pro, and for commercial apps also Go and Business. They do not name Enterprise as a plan that can pay for Responses API calls. BIM-IT's qualification for the open-source plan-usage flow is also unconfirmed: the Assistant is local, the repository is public, and it has no license. Neither fact is a documented partner or private-client grant.

Do not implement the provider on an assumption. Do not replace the gap with API-key billing. The next step is P3.1.

## P3.0 — this proposal

Deliver [ADR-0036](adr/ADR-0036-chatgpt-enterprise-provider-architecture.md) and this plan as a draft pull request to `main`.

Done when the draft is open. No further slice starts from this pull request.

## P3.1 — feasibility gate

A separate Product Owner approval starts this slice. It is the smallest observation that can confirm or reject Enterprise plan usage. It is not a provider implementation.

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

Recorded 2026-12-10 in [ASSISTANT_CONNECTIVITY_AND_UX.md](ASSISTANT_CONNECTIVITY_AND_UX.md). Independent of P3.1. It can be implemented while the gate is open.

- Replace the native `#provider` presentation: alignment, padding, typography, and menu, at about 320 px and about 480 px pane width.
- `AssistantProviderChoice` still accepts only `github-copilot`. The posted `selectProvider` action stays that id.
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
- Codex app-server and any second agent runtime
- ChatGPT Desktop or Codex credential import
- Hosted MCP, tunnels, and HTTP exposure of `BimIt.Revit.Server`
- New Revit tools, Bridge protocol changes, and approval changes
- Enterprise Admin Console edits
- Copying credentials to another machine
- Streaming tokens into the WebView
- A French Canadian catalog

## Acceptance for P3.0

- ADR-0036 is Proposed and linked from the ADR index.
- Verified facts, preview limitations, assumptions, and the Enterprise blocker are separate.
- The plan gates implementation on P3.1 and gates model content on the data-governance decision.
- `main` behavior is unchanged.
