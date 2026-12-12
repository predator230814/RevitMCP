# ADR-0036: ChatGPT Enterprise provider for BIM-IT Assistant

- Status: Proposed. Blocked pending Enterprise plan-usage eligibility and BIM-IT qualification.
- Date: 2026-12-11
- Product Owner: Dave authorized the documentation merge on 2026-12-11. The provider stays Proposed until those two facts are confirmed.
- Revision: 2026-12-11. The Tech Lead approved this architecture at `759396f`. Sign in with ChatGPT and the direct Responses API remain the preferred path. Codex App Server, API-key billing, and shared credentials are not pursued. The questions for OpenAI and the tenant administrator stay open. No live authentication or inference experiment is authorized. Provider implementation is not started. The P3 UX composer menu is presentation only and still offers GitHub Copilot alone.

## Context

BIM-IT Assistant answers natural language inside one local process per Revit process. [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md) keeps that process outside the Revit capability host and outside the trusted approval authority. [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md) puts a provider-neutral runtime in that process. The accepted adapter is GitHub Copilot. The runtime contract is `IAssistantAgentRuntime`: initialize, send one turn, reset the conversation, and dispose. Provider status is `not_configured`, `starting`, `ready`, or `unavailable`.

The target organization uses ChatGPT Enterprise. The intended Assistant experience is that each employee signs in with their own corporate ChatGPT account and consumes the usage their plan already authorizes. Sign in with ChatGPT is the preferred sign-in. Individual API keys, a shared API credential, and a separate OpenAI API bill are outside the intended experience.

ChatGPT Desktop and Codex can already launch `BimIt.Revit.Server.exe` over local STDIO. [P1](../P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md) recorded one representative Enterprise read on that path. [ADR-0034](ADR-0034-local-mcp-client-registration.md) can register that client. That path is an external MCP client. It is not an Assistant provider, it does not exercise `IAssistantAgentRuntime`, and it does not show that an Enterprise workspace can pay for Assistant inference.

[ADR-0022](ADR-0022-agent-skills-and-knowledge-architecture.md) keeps Skills as guidance in a provider-neutral registry. The Assistant model sees ready Skill summaries and loads one file through `bimit_read_skill`. Reads, `revit_ui_interact`, proposal tools, and generated-write preview stay on the existing Assistant facades. `AssistantProviderChoice` accepts only `github-copilot`. The composer control is the custom menu `#provider` in `src/BimIt.Revit.Addin/Assistant/Ui/index.html`. Its redesign is recorded as P3 UX in [ASSISTANT_CONNECTIVITY_AND_UX.md](../ASSISTANT_CONNECTIVITY_AND_UX.md).

This ADR proposes the provider architecture. It does not implement it. A later feasibility gate, in [P3_CHATGPT_ENTERPRISE_PROVIDER.md](../P3_CHATGPT_ENTERPRISE_PROVIDER.md), stands in front of any provider implementation and in front of any live credential use.

TetraAgent is a possible later provider behind the same runtime contract. This ADR does not investigate it.

## How to read the evidence

Each later section keeps four labels:

- **Verified.** Read from an official OpenAI page, from the public OpenID configuration, or from this repository, on 2026-12-11.
- **Preview limitation.** A restriction OpenAI documents for ChatGPT plan usage through the Responses API.
- **Assumption.** A BIM-IT choice among documented options, or a reading that the sources do not settle.
- **Unresolved.** A fact the product needs and the sources do not establish. Enterprise plan usage is in this class.

## Verified capabilities

Retrieved 2026-12-11.

### Identity sign-in includes Enterprise

The Help Center article [Sign in with ChatGPT](https://help.openai.com/en/articles/20001410-sign-in-with-chatgpt) says identity sign-in is available to authenticated ChatGPT users, including users in Enterprise organizations. Availability for organization members also depends on the organization's admin settings. The same article says this availability describes identity sign-in.

Identity scopes can yield a stable account identifier, name, email, and profile picture. They do not grant ChatGPT conversations, files, tokens, billing data, or OpenAI API resources. The developer [quickstart](https://developers.openai.com/siwc/quickstart) separates those identity scopes from the Responses API scopes required for plan usage. A person can finish identity sign-in and decline plan usage.

### Plan usage is a separate grant

[Using your ChatGPT plan in other apps and sites](https://help.openai.com/en/articles/20001542-using-your-chatgpt-plan-in-other-apps-and-sites) says a person chooses whether a participating app may use their ChatGPT plan. Eligible requests then draw on the included allowance or applicable credits. The app does not receive an OpenAI API key, and plan usage does not by itself give the app ChatGPT conversations or memory. Signing in again does not silently reverse an earlier refusal or restore a spent limit.

The open-source guide [Registration and sign-in](https://developers.openai.com/siwc/token-sharing-open-source/sign-in) requires the granted token scopes to include `chatgpt.tokens.use.direct` before inference. A valid ID token is not that permission.

OpenAI's error guide says plan-usage failures stop inference and that OpenAI does not switch the request onto another billing path. `subscription_sharing_user_not_eligible` means plan usage is unavailable for the selected user, workspace, or policy. The client is told to explain the restriction and to stop repeating the request and the OAuth loop. Source: [Errors and recovery](https://developers.openai.com/siwc/token-sharing-open-source/errors-and-recovery).

### Who the published plan lists name

The developer quickstart says eligible ChatGPT Plus and Pro users can use their plan in participating apps, and that plan usage is available to all open-source partners and selected private clients. Sign in with ChatGPT for selected commercial partners is a limited trial.

The Help Center plan-usage article names Go, Plus, Pro, and Business for plan usage in participating commercial apps and sites. Business Standard and Premium members have an included allowance subject to workspace controls. Usage-based Business members use workspace credits with permission. The same article says supported open-source tools remain available to all ChatGPT users. It does not name Enterprise in the plan lists.

### Local open-source registration

The [open-source overview](https://developers.openai.com/siwc/token-sharing-open-source) documents ChatGPT plan usage for open-source and locally hosted apps. A paid or remotely hosted app is directed to an interest form. The flow is a public client: no client secret and no partner API key.

Verified registration facts from the sign-in guide and the token reference:

- First registration uses `client_id=dynamic_agent_client`, then the callback returns an issued client id. The sentinel value is not the id to store or to use at the token endpoint.
- The issued client is bound to the authenticated user and to the workspace selected during registration. `sub` and email are account identity. They are not workspace identifiers.
- The host identifier `ext_agent_host_id` is chosen and persisted before the first sign-in. It is an opaque host label, not a credential. Documented forms are a JWK thumbprint URI, a `urn:uuid:` URI, and `did:key`. OpenAI does not verify possession of a corresponding private key.
- One issued client can be reused from more than one host for the same user and workspace. Each host keeps its own host id. Restarting the app does not by itself create a host.
- Authorization is an authorization-code grant with PKCE `S256`, a fresh `state`, and a fresh OIDC `nonce`. The redirect is `http://127.0.0.1:<port>/auth/callback`. The scheme, host, and path stay fixed. `localhost` is not a substitute. The port may change on a later sign-in.
- Requested scopes are `openid profile email` plus `offline_access resource.invoke chatgpt.tokens.use.direct`. The resource is `https://api.openai.com/v1`.
- The system browser is the user agent. The loopback listener is running before the browser opens.
- The token request is a form-encoded `authorization_code` grant to the token endpoint, with the issued client id, the code, the PKCE verifier, the same redirect URI, and the same resource.
- The ID token is checked against OpenAI's published JWKS: signature, issuer, audience equal to the issued client id, expiration, and the nonce for that attempt. A returning sign-in must match the selected account before credentials are replaced. A callback client id that differs from the client id for that attempt is rejected.
- With `offline_access`, the token response includes a refresh token. Access tokens last one hour (`expires_in` 3600). Refresh tokens last 30 days, rotate on each successful refresh, and are serialized so two callers cannot race one token. The response also includes `earliest_refresh_at`.
- Sign-out revokes the refresh token at the discovery `revocation_endpoint`. An empty HTTP 200, including for an already-invalid token, means revocation succeeded. Revocation does not delete the registered client. If local sign-out finishes without a confirmed revocation, the local tokens are cleared and the person is told that remote revocation was not confirmed. Disconnect in ChatGPT Settings remains available to the person.
- Credential guidance is a local file per issued client and verified account, written atomically, owner-only on Unix (`0600`), excluded from source control and logs. Access tokens, refresh tokens, and ID tokens stay out of browser storage, URLs (except `id_token_hint` on the authorize request, which is redacted from logs), analytics, and support transcripts.

The public discovery document `https://auth.openai.com/.well-known/openid-configuration`, retrieved 2026-12-11, matches the documented issuer `https://auth.openai.com`, authorization endpoint `https://auth.openai.com/api/accounts/authorize`, token endpoint `https://auth.openai.com/api/accounts/oauth/token`, revocation endpoint `https://auth.openai.com/api/accounts/oauth/revoke`, and JWKS `https://auth.openai.com/.well-known/jwks.json`. It advertises `RS256`, PKCE `S256`, and token-endpoint authentication method `none`. Its `scopes_supported` list is `openid`, `profile`, `email`, and `offline_access`. The plan-usage scope names are absent from that list. Discovery lists are often incomplete. The granted scopes on a token response are the authority. This ADR does not treat the discovery list as a denial.

### Account catalog and Responses calls

[Models and inference](https://developers.openai.com/siwc/token-sharing-open-source/models-and-inference) says the model list is `GET https://api.openai.com/v1/models` with the same access token used for inference. The documented response has a `models` array. Entries with `visibility` `list` are the display set. The UI shows `display_name` and sends `slug`. The list is refreshed when the ChatGPT account changes. Codex app-server may use a bundled catalog. The direct request is the one that reflects the signed-in account.

Inference is `POST https://api.openai.com/v1/responses` with that bearer token. The documented route is the public API host. ChatGPT `backend-api` hosts are outside this flow. Each call sets `store` to false and `stream` to true. The input is an array that carries the context for that request. Success is the `response.completed` event. A usage failure can arrive as `response.failed` after bytes have already streamed. `response.incomplete`, transport errors, and a stream that ends without `response.completed` are separate outcomes. The published samples set the client retry count to zero. Sample model ids in that guide are examples, not a BIM-IT allow-list.

The .NET sample constructs `ResponsesClient` with the OAuth access token in an `ApiKeyCredential` and sets the endpoint to `https://api.openai.com/v1`. The sample process reads the token from an environment variable. That is an example packaging detail.

### Tenant controls that are actually specified

For identity, global admins manage organization application permissions under External access in the OpenAI Admin Console. A workspace owner or admin does not automatically hold that tenant permission. Where no explicit identity policy is set, sign-in is enabled, and existing allow or deny lists continue to apply. Allowing sign-in does not allow delegated data access. The member still completes authorization. Source: the identity Help Center article above.

For Business plan usage, the plan-usage Help Center article specifies a separate admin choice, Use ChatGPT plan, per app under Tenant settings > External access, plus a workspace percentage under Usage limits > ChatGPT plan > Usage in other services. Member app limits and a member's choice to turn plan usage off do not override the organization permission or the workspace percentage. Permission to sign in and permission to use the plan are separate. Those steps are written for Business workspaces.

For Go, Plus, and Pro, the same article gives the member Settings > Usage and a weekly per-app percentage of the overall allowance. The percentage is a cap. It does not reserve a private pool. The developer accounts guide says Plus has a five-hour usage total shared across apps that use the plan, and that this five-hour limit does not apply to Pro.

Enterprise workspace owners can allow or block account switching. Each signed-in ChatGPT account keeps its own chats, files, memory, settings, and subscription. An administrator of a managed Enterprise, Edu, Healthcare, Business, or Teachers account may access and control data in that managed account, subject to the organization's configuration. Sources: [Managing workspace settings in ChatGPT Enterprise](https://help.openai.com/en/articles/8411955-managing-workspace-settings-in-chatgpt-enterprise) and [Data access for your managed ChatGPT account](https://help.openai.com/en/articles/20001067-data-access-for-your-managed-chatgpt-account).

### Data handling that is specified for neighboring products

[Data controls in ChatGPT](https://help.openai.com/en/articles/7730893-data-controls-in-chatgpt) and [How your data is used to improve model performance](https://help.openai.com/en/articles/5722486-how-your-data-is-used-to-improve-model-performance) say OpenAI does not use content from ChatGPT Business, Enterprise, or Edu workspaces to train its models by default. API inputs and outputs are not used to train foundation models by default. A limited subset of API customers, described on OpenAI's enterprise privacy pages, may have API content used for safety classifiers and safety evaluations. Managed workspaces can have their own retention, Memory, compliance, and access settings. The organization's agreement applies to administrator-managed ChatGPT use.

[Chat and file retention in ChatGPT](https://help.openai.com/en/articles/8983778-chat-and-file-retention-in-chatgpt) describes ChatGPT chat and file retention, including workspace retention and a 30-day deletion schedule, with security and legal exceptions. The plan-usage route separately requires `store: false` and forbids `previous_response_id` on HTTP, so the client sends the history it still needs on each call. WebSocket continuation is limited to responses from the same authenticated connection and is not persistent conversation storage.

### Repository facts

`predator230814/RevitMCP` is a public GitHub repository. GitHub reports `license: null`. The tree contains no `LICENSE` file. ADR-0013 places the Assistant on the local machine, one process per Revit process, reached through the Addin and a current-user pipe. The WebView origin is `https://bimit-revit-assistant.local/` and is not the approval origin. `AssistantProviderChoice.IsKnown` is true only for `github-copilot`.

## Preview limitations

From [Preview limitations](https://developers.openai.com/siwc/token-sharing-open-source/preview-limitations), for ChatGPT plan usage through `https://api.openai.com/v1`, directly or through Codex app-server:

- HTTP inference sets `store` false and `stream` true. `input` is an array. Guidance uses `instructions` or developer messages. An input item with `role` `system` is rejected.
- The request omits `background`, `conversation`, `max_output_tokens`, `max_tool_calls`, `metadata`, `moderation`, `multi_agent`, `prompt`, `prompt_cache_retention`, `safety_identifier`, `temperature`, `top_logprobs`, `top_p`, `truncation`, `user`, and `previous_response_id`.
- Supported tools are function or custom tools grouped in namespaces, or tools supplied through `additional_tools` input items. Web search remains subject to model and account or workspace policy.
- Image generation, file search, Code Interpreter, native computer use, hosted MCP and connectors, and Responses `tool_search` are unsupported. Client-side execution does not make `tool_search` supported. `programmatic_tool_calling` is not accepted in top-level `tools` on this route.
- Text, images, and files are supported when the selected model accepts them. Audio and video input, the Files upload API, and the transcription API are outside this flow.
- Codex app-server speaks stdio to the app and HTTP to Responses. It can run shell and MCP tools and coordinate child agents. Those are separate from hosted Responses tools. Configurations that emit `tool_search` fail. The app refreshes the OAuth token itself. With the documented `env_key` setup, app-server is restarted with the renewed token before a saved thread is resumed.

The preview page states the namespace and `additional_tools` requirement and does not publish the JSON shape in the pages read for this ADR. An implementation re-reads that shape before coding it. This ADR does not invent the shape.

## Assumptions

These are BIM-IT choices or interim readings. They are not OpenAI guarantees.

- The Assistant installation for one Windows user on one machine is one agent host. Its `ext_agent_host_id` is a `urn:uuid:` value created before the first sign-in and reused across Revit restarts and Revit versions. A JWK thumbprint remains a documented alternative. The UUID form is enough for the first slice because OpenAI does not verify the private key.
- Every Assistant process for that Windows user shares the host id and the credential records. Refresh uses one cross-process lock in that user session, because a rotated refresh token is single-use.
- Windows storage that matches the documented owner-only local file is a current-user DPAPI blob under `%LOCALAPPDATA%\BIM-IT\Assistant\Siwc\`, replaced atomically, with one record per issued client id. The WebView, the Addin, MCP arguments, and logs do not receive the blob.
- The OAuth user agent is the system browser. The loopback listener runs in the Assistant process. The WebView is not the redirect target.
- The .NET sample's environment variable is an example. The product token stays on the HTTP client inside the Assistant process. It is not placed in an environment block inherited by the MCP server, the Copilot child, or Revit.
- `Ready` continues to mean the selected provider can accept a turn. A completed identity sign-in whose grant lacks `chatgpt.tokens.use.direct` stays off `Ready`. The connection surface can still show that identity and plan usage are different facts.
- The sentence "supported open-source tools remain available to all ChatGPT users" is not read as an Enterprise plan-usage grant. It sits beside named plan lists that omit Enterprise. See Unresolved.
- Public visibility of this repository is not read as OpenAI open-source-partner status. See Unresolved.
- BIM-IT will not copy the coding-harness suggestion to offer the person's own API key when plan usage is declined. The product direction for this provider is the employee's ChatGPT plan. A missing grant ends inference for this provider.
- Selecting GitHub Copilot is an explicit person action through the existing provider control. A ChatGPT failure does not change the selected provider.
- No Revit project content is sent on this provider until the Product Owner accepts the data-governance gap below, or until OpenAI documents which retention and training rules apply to Enterprise plan-usage calls.

## Unresolved

### Enterprise plan usage

Public docs name Plus and Pro for plan usage in the developer quickstart, and Go, Plus, Pro, and Business for plan usage in commercial apps. Enterprise is named for identity sign-in. Enterprise is not named in those plan-usage lists. Business admin steps for Use ChatGPT plan are not stated to apply to Enterprise. The open-source sentence about "all ChatGPT users" does not say Enterprise workspaces can spend plan usage.

**Blocker.** Enterprise plan usage is unconfirmed. Identity sign-in for an Enterprise user can succeed while inference remains unauthorized. This ADR does not assume the missing grant. It does not substitute API-key billing, a shared key, or ChatGPT Desktop's session as a hidden replacement.

The bounded next step is the feasibility gate in the plan. That gate observes an existing tenant. It does not change enterprise policy. If the token response omits `chatgpt.tokens.use.direct`, or if inference returns `subscription_sharing_user_not_eligible`, the provider implementation stops.

### Whether BIM-IT qualifies for the open-source flow

The documented plan-usage audience is open-source partners, selected private clients, and, through a limited trial, selected commercial partners. Local hosting matches ADR-0013. The repository is public and has no license. BIM-IT is not named as an open-source partner or as a selected private client. The pages read on 2026-12-11 do not define the license or distribution test behind "open-source".

**Qualification is unconfirmed.** Local installation is the deployment shape the open-source guide describes. It is not, by itself, a grant. The feasibility gate includes a written qualification check before any employee credential is used. A commercial interest form, if OpenAI requires one, is a qualification question. Filling it is not permission to add API billing.

### Enterprise admin and employee controls for plan usage

Identity controls for organizations are verified. Business plan-usage controls are verified. The equivalent Enterprise controls for Use ChatGPT plan, workspace sharing percentages, and employee app limits are not in the pages read for this ADR. Workspace owners can block account switching. That is a different control.

The feasibility record asks the tenant admin what the Admin Console shows for this application class. BIM-IT does not change those settings.

### Workspace display name

The issued client is bound to the workspace chosen in the browser during registration. The verified access-token claims and the discovery `claims_supported` list do not include a workspace name. The product shows the validated email and the fact of a workspace binding. It shows a workspace name only when a later verified field supplies one. Switching workspace is a new registration with its own issued client id, completed and validated before it becomes active.

### Data governance for plan-usage calls

`store: false` stops the client from asking this route to store the response, and the client keeps its own transcript. That flag does not identify which enterprise agreement, retention schedule, Compliance API, safety-classifier use, or admin audit applies when the bearer token comes from an Enterprise workspace.

Neighboring rules are verified and are not interchangeable:

- Enterprise ChatGPT workspace content is excluded from model training by default.
- API content is excluded from foundation-model training by default, with a documented safety-classifier exception for a subset of API customers.
- Managed-account admins can access managed ChatGPT data as the organization's configuration allows.
- ChatGPT chat retention follows the workspace policy and the deletion schedule in the retention article.

Which of those regimes covers `chatgpt.tokens.use.direct` calls is unresolved. Until that is resolved, or the Product Owner accepts the gap, Assistant turns that contain model content, Skill text, or attachments stay off this provider.

### Model-list shape and tool wire shape

The plan-usage guide shows a `models` array with `visibility`, `slug`, and `display_name`. A client that receives a different JSON shape fails closed and does not substitute a hardcoded catalog. The namespace and `additional_tools` wire shape is re-read at implementation. The feasibility gate can probe one local echo tool only after a no-content completion succeeds. A `subscription_sharing_unsupported_capability` result revises the adapter before product work continues.

## Decision drivers

- Each employee authenticates as themselves and consumes their own authorized ChatGPT plan usage.
- Sign in with ChatGPT is the sign-in method.
- BIM-IT keeps the conversation, the exact Revit instance and document binding, Skills, tool policy, and trusted Revit approval.
- The provider adapter owns sign-in, token renewal, model discovery, and one turn of inference.
- Credentials stay inside the Assistant authentication boundary.
- Identity and authorized inference are separate states. Account, workspace, and billing path change only by an explicit completed action.
- GitHub Copilot keeps working. Anthropic and later providers, including TetraAgent, can implement the same runtime later.
- Core Revit capabilities stay independent of OpenAI.
- The smallest check that can confirm or reject Enterprise plan usage happens before the provider is built.

## Two official paths

Retrieved 2026-12-11. These paths are different grants. Codex login does not answer the Sign in with ChatGPT plan-usage question, and a Sign in with ChatGPT token is not the credential for path B.

### Path A — Sign in with ChatGPT plan sharing through the direct Responses API

This is the path already specified above. The Assistant runs the open-source loopback flow, keeps the tokens, and calls `POST https://api.openai.com/v1/responses` with `store: false` and `stream: true`. Inference waits on `chatgpt.tokens.use.direct`.

The open-source overview also documents a Codex app-server consumer of that same plan-usage token. The preview page says the host refreshes the token and, for the `env_key` setup, restarts app-server with the renewed token. That consumer is still path A’s token. It is not path B.

### Path B — Codex App Server with its own ChatGPT login

Source: [Codex App Server](https://developers.openai.com/codex/app-server), retrieved 2026-12-11. The same text is published on the ChatGPT Learn app-server page.

**Verified.**

- App-server is the protocol Codex uses for rich clients such as the VS Code extension. The stated use is a deep integration inside the host product: authentication, conversation history, approvals, and streamed agent events. The implementation is open source in `openai/codex`.
- The supported local transport for a product client is stdio JSON-RPC 2.0, with the `"jsonrpc":"2.0"` header omitted on the wire. Unix sockets are also listed. WebSocket listen mode is experimental and unsupported. A non-loopback WebSocket listener allows unauthenticated connections by default during rollout.
- The message schema is generated from the Codex CLI that is installed (`codex app-server generate-ts` or `generate-json-schema`). The page says each artifact matches that version exactly.
- `initialize` is required on every connection. `capabilities.experimentalApi` left unset or false keeps the client on the stable surface, and the server rejects experimental methods. Setting it true opts into experimental methods. `dynamicTools` on `thread/start`, and the `item/tool/call` flow, are experimental.
- Native ChatGPT login is `account/login/start` with `type: "chatgpt"` (browser) or `type: "chatgptDeviceCode"`. Codex owns that OAuth flow, persists the tokens, and refreshes them. `account/read` can return `type: "chatgpt"`, an email, and `planType`. The published browser example uses `planType: "plus"`. The example `authUrl` uses a `localhost` callback that app-server hosts.
- `type: "chatgptAuthTokens"` is a different, experimental mode. The host supplies `accessToken`, `chatgptAccountId`, and optional `chatgptPlanType`, and answers `account/chatgptAuthTokens/refresh`. It requires `experimentalApi`. It is not native managed login.
- `type: "apiKey"` stores an OpenAI API key. That mode is outside this product direction.
- The auth section says local or open-source applications that already use app-server authentication may continue, recommends migration to Sign in with ChatGPT for usage visibility, and states that app-server authentication has never been permitted for commercial or hosted services. Sign in with ChatGPT is the launch named for those use cases. A new enterprise integration sets `clientInfo.name` for the Compliance Logs Platform and is told to contact OpenAI to be added to a known-clients list.
- Threads and turns are Codex-owned. New persistent local threads use paginated history by default. `thread/archive` and `thread/delete` operate on stored rollouts. `thread/fork` accepts `ephemeral: true` for an in-memory fork. The `thread/start` example returns `ephemeral: false`. `history.persistence` in config is `save-all` or `none` for `history.jsonl`.
- The protocol includes command execution, a v2 filesystem API (`fs/readFile`, `fs/writeFile`, and the other `fs/*` methods), MCP server calls, app connectors, plugins, skills, hooks, and multi-agent tools. `thread/shellCommand` runs outside the sandbox with full access and does not inherit the thread sandbox policy. `process/spawn` is experimental and also runs outside the sandbox.
- Config keys that narrow that surface, from the [configuration reference](https://learn.chatgpt.com/docs/config-file/config-reference): `features.shell_tool` (command execution tools, stable, on by default); `features.unified_exec` (resumable execution, stable, user opt-out ignored; managed requirements can disable resumable processes and `write_stdin`, and one-shot `exec_command` remains); `web_search` (`disabled`, `cached`, `indexed`, or `live`; default `cached`; `disabled` removes the tool); `features.multi_agent` (on by default, can be pinned off in requirements); `features.plugins` (can be pinned off); `features.apps` (stable, on by default; app traffic is not controlled by the sandboxed-command network proxy); `features.memories` (off by default); `features.view_image` (on by default); per-server `mcp_servers.*.enabled` and `enabled_tools`. `approval_policy` can be `never`, which the reference describes as the non-interactive setting, not as removal of the tools.
- Codex skills are a separate system: `skills/list`, `skills/config/write`, and a `skill` input item on `turn/start`. They are not the BIM-IT Skill registry.
- Codex approvals are a second channel: command execution, file changes, `request_permissions`, and MCP elicitation. The client answers those JSON-RPC requests. Destructive app tool annotations still ask for approval. The Help Center says auto-review can approve an action that would otherwise pause, and that it does not remove workspace restrictions or every approval prompt.
- `$CODEX_HOME` is the documented home for `config.toml`, credential files, logs, and profiles. `cli_auth_credentials_store` is `file` (`CODEX_HOME/auth.json`), `keyring`, `auto`, or `ephemeral` (memory for the current process). The four authentication requirement fields `allowed_login_methods`, `allowed_chatgpt_workspaces`, `cli_auth_credentials_store`, and `chatgpt_base_url` are read from local system requirements or macOS MDM. Cloud-managed requirements ignore them.

**Verified about Codex the product, which is not the same statement as third-party embedding.** Source: [Using Codex with your ChatGPT plan](https://help.openai.com/en/articles/11369540-using-codex-with-your-chatgpt-plan).

- Codex is included across ChatGPT plans, including Free and Go. Codex Cloud is available to eligible Plus, all Pro tiers, Business, Enterprise, Healthcare, and Education accounts, subject to rollout and workspace settings. Codex Cloud is not included with Free or Go.
- Codex Local (CLI, IDE extension, and desktop) is controlled separately from Codex Cloud. Enterprise cloud access is off until the workspace enables it. Guest, K–12, and Enterprise view-only seats cannot create cloud environments.
- Signing in to Codex with a ChatGPT account brings the ChatGPT terms, or the online services agreement for API and ChatGPT Enterprise, Education, or Business users, onto data shared between Codex and ChatGPT.
- Workspace admins set Codex starting model, reasoning, speed, Fast mode, and new-chat behavior under Workspace settings > Models. Managed `requirements.toml` overrides those starting defaults. A member can leave a starting default only when the model is still available and no requirement forbids it.
- For plans that share an allowance, Codex shares that pool with ChatGPT Work and the other named agent surfaces when those features are on the plan. On token-based Enterprise agreements, Codex usage is billed in US dollars instead of deducted from credits. The article tells the member to ask the admin which billing model applies.
- By default, OpenAI does not use Business, Enterprise, or Edu inputs and outputs, including the API, to improve models. Enterprise organizations are among those that cannot opt in to share API data. This sentence is about Codex and those products. It does not identify the retention schedule for an embedded app-server thread.
- When a supported local client signs in with ChatGPT, it can receive workspace requirements. That delivery does not grant workspace access and does not replace RBAC. Source: [Managed configuration](https://learn.chatgpt.com/docs/enterprise/managed-configuration).

**Preview limits and protocol constraints.**

- `dynamicTools` is experimental. Names must follow Responses naming rules and must avoid reserved built-in namespaces. Supplying BIM-IT tools this way does not, on the published page, remove the built-in tools.
- Plugin list, read, install, and uninstall methods are marked under development, with an instruction not to call them from production clients yet.
- Full-history `thread/resume` and `thread/fork` responses are deprecated for paginated threads and emit `deprecationNotice`.
- `features.unified_exec` leaves one-shot `exec_command` available even where managed requirements disable resumable processes.
- WebSocket is not a production transport.

**Assumptions.**

- A dedicated `CODEX_HOME` for the Assistant process would keep that process off the employee’s everyday Codex `auth.json`, `config.toml`, and sessions. The variable is the documented home. The pages do not promise that a private home ignores cloud-delivered workspace requirements after ChatGPT login.
- `history.persistence = "none"`, no `mcp_servers` entries, `web_search = "disabled"`, `features.shell_tool = false`, `features.multi_agent = false`, and `features.plugins = false` are the strongest published narrowing. They are not documented as an empty mode.
- BIM-IT would refuse to call `thread/shellCommand`, `command/exec`, `process/spawn`, and `fs/*`. That is a host choice. It does not delete those methods from the server.

**Unresolved for path B.**

- Whether a locally installed BIM-IT build may embed app-server authentication. The page permits continued use by local or open-source apps and says commercial and hosted services have never been permitted. BIM-IT’s license status is still unresolved, so this permission is unresolved too.
- Whether an Enterprise workspace that can sign in to Codex CLI can also sign in through `account/login/start` inside a third-party host. Product availability is verified. Embedding permission is not.
- Whether any published configuration removes shell, one-shot exec, filesystem tools, network, MCP, apps, plugins, multi-agent, hooks, and Codex skills together, and leaves only host-executed tools. No such empty mode was found.
- Whether `thread/start` itself can be ephemeral. Ephemeral is verified for `thread/fork` only.
- Whether an unknown `clientInfo.name` blocks Enterprise use or only Compliance Logs attribution.
- Which retention and admin-audit rules apply to prompts stored in an app-server rollout when the account is Enterprise.
- The `planType` string an Enterprise seat returns. The examples on the page are `plus`, `pro`, and `business`.

## Comparison with the GitHub Copilot adapter

The accepted adapter is `GitHubCopilotAgentRuntime` in `CopilotClientMode.Empty`, with an isolated base directory, session store disabled, memory disabled, provider skills disabled, no Copilot-hosted MCP servers, and an allow-list of BIM-IT functions. The model cannot supply `instance_id` or `document_id`. Approval stays in the Revit pane. The adapter stores no BIM-IT token. ADR-0014 records this.

| Boundary | Copilot empty mode | Path A, direct Responses | Path B, native Codex login |
|---|---|---|---|
| Who holds the credential | The GitHub user login. BIM-IT stores no token. | The Assistant, in the proposed DPAPI store. | Codex, in its home or memory. BIM-IT does not supply a token. |
| What pays for inference | The Copilot plan already on the machine. | The ChatGPT plan, only with `chatgpt.tokens.use.direct`. Enterprise is unconfirmed. | Codex usage on the ChatGPT account. Enterprise Codex is a documented product. Some Enterprise agreements bill Codex in USD. This is not the SIWC grant. |
| Tool admission | BIM-IT’s allow-list only. | BIM-IT function tools only, within the Responses preview limits. | Codex built-ins plus optional experimental dynamic tools. Partial disable flags exist. No empty mode was found. |
| Skills | BIM-IT registry only. | Same registry, sent as instructions and `bimit_read_skill`. | Codex skill discovery and plugins, separate from the BIM-IT registry. |
| Revit binding | Injected by the Assistant. | Same injection. | Not exclusive while shell, filesystem, or MCP remain available to the agent. |
| Approval | Revit pane only. | Revit pane only. | Codex command, file, permission, and MCP approvals, plus optional auto-review, in addition to the Revit pane. |
| Conversation state | In memory. New Chat resets the provider session. | In memory. `store: false`. No `previous_response_id`. | Persisted threads by default. `history.persistence = "none"` covers `history.jsonl` only. |
| Protocol stability | Pinned `GitHub.Copilot.SDK` 1.0.21. | Public Responses API plus the published preview limits. | Schema taken from the installed Codex version. Experimental opt-in. Deprecation notices. WebSocket unsupported. |

Path A can sit behind `IAssistantAgentRuntime` the way Copilot does. Path B is a second agent runtime. It keeps its own login, its own transcript, and its own approval prompts. Exclusive BIM-IT control of tool admission, Skills, instance binding, and trusted approval is not established for path B.

## Questions still open

No live sign-in, inference call, license change, or Admin Console edit is part of asking them.

### For OpenAI

1. Does ChatGPT Enterprise plan usage through Sign in with ChatGPT include `chatgpt.tokens.use.direct` and `POST /v1/responses`, or do the published Go, Plus, Pro, and Business lists exclude Enterprise?
2. Does this public repository, which has no license, qualify as an open-source partner for the local Sign in with ChatGPT flow, or is the commercial interest form required?
3. Which retention, training, Compliance API, and admin-audit rules apply to an Enterprise workspace’s Responses calls made with `store: false`?
4. May a local third-party Windows product embed `account/login/start` with `type: "chatgpt"`, or does the statement that app-server authentication has never been permitted for commercial or hosted services apply to BIM-IT?
5. Confirm that native Codex ChatGPT login does not waive Sign in with ChatGPT plan-usage eligibility, and that `chatgptAuthTokens` is not a supported substitute for that eligibility.
6. Is there a supported, non-experimental configuration that disables shell, one-shot `exec_command`, filesystem tools, network, web search, MCP, apps, plugins, multi-agent, hooks, and Codex skills, and leaves only host-executed tools?
7. Can `thread/start` be ephemeral, and does `history.persistence = "none"` keep the transcript out of `CODEX_HOME`?
8. Does an unknown `clientInfo.name` block Enterprise Codex use, or only Compliance Logs attribution, and what does known-client registration require?
9. On a token-based Enterprise agreement, is embedded app-server usage billed in USD to the workspace, and is that the employee’s authorized ChatGPT plan rather than a separate API bill?

### For the tenant administrator

Read the existing console. Change nothing.

1. Under External access, is Sign in with ChatGPT identity allowed, and is there a separate Enterprise control for using the ChatGPT plan? Who can change it: a global admin, or a workspace owner?
2. Can a member set an app usage limit on this Enterprise workspace?
3. Is Codex Local enabled for members, and is Codex Cloud still off?
4. Which billing model applies to Codex: included allowance, workspace credits, or token-based USD? What is the member limit and the reset?
5. Do current requirements restrict `allowed_login_methods`, `allowed_chatgpt_workspaces`, sandbox mode, shell, MCP, or web search?
6. Can members switch from the Enterprise workspace to a personal ChatGPT account on the same login?
7. Are any seats guest or view-only, and does that block Codex Local as well as Codex Cloud?

## Options considered

### Option A: Leave OpenAI on the external MCP client

ChatGPT Desktop remains a local STDIO client of `BimIt.Revit.Server`. The Assistant provider remains GitHub Copilot.

Advantages: P1 already exercised a representative Enterprise read. The Assistant stores no ChatGPT credential.

Disadvantages: the conversational product, Skills, and Assistant proposals stay on Copilot. The employee does not use their ChatGPT plan inside BIM-IT Assistant.

This option remains available. ADR-0034 is unchanged. It does not meet the Assistant provider direction.

### Option B: Codex app-server with a Sign in with ChatGPT token

The path A access token is handed to app-server through the documented `env_key` setup or through experimental `chatgptAuthTokens`.

Advantages: OpenAI documents app-server as a consumer of a plan-usage token, including local thread resume with `store: false`.

Disadvantages: this is still the unconfirmed Sign in with ChatGPT grant, plus a second agent runtime. Token renewal restarts app-server in the `env_key` setup. `chatgptAuthTokens` is experimental. Tool exposure and a Codex approval channel sit beside BIM-IT. This option is not native Codex login, and it is not a bypass of path A eligibility.

### Option B2: Codex app-server with native ChatGPT login

`account/login/start` uses `type: "chatgpt"`. Codex holds the credential. BIM-IT does not supply a Sign in with ChatGPT token.

Advantages: Codex the product is documented for Enterprise accounts, with workspace model defaults, separate local and cloud controls, and employee ChatGPT billing rather than an API key the product creates.

Disadvantages: commercial and hosted embedding of app-server authentication is stated as never permitted. The published tool surface is an agent harness, not an empty mode. Dynamic tools are experimental. Codex approvals are a second authority. Conversation state is stored by app-server unless a narrower setting is proven. Native login does not establish `chatgpt.tokens.use.direct` for path A. This option is not selected.

### Option C: Direct Responses API behind `IAssistantAgentRuntime`

The Assistant implements the documented open-source Sign in with ChatGPT flow and calls `POST /v1/responses` itself. Existing facades execute tools. The Copilot adapter stays in place.

Advantages: one runtime contract, one tool policy, one approval boundary, account-specific model discovery, and no second agent. Plan usage is attempted only when `chatgpt.tokens.use.direct` is granted.

Disadvantages: the preview limitations apply. Enterprise eligibility and BIM-IT's qualification are unresolved. The Assistant must retain the transcript because the route will not.

### Option D: API key or shared platform billing

Rejected for this provider. The product direction is the employee's ChatGPT plan. The OpenAI harness note that a declined grant can fall back to an API key is not adopted.

## Decision

Option C is proposed, and it is gated.

The proposed provider is an Assistant-local adapter that implements `IAssistantAgentRuntime`. It uses the official Sign in with ChatGPT open-source/local flow and, when the grant includes `chatgpt.tokens.use.direct`, the public Responses API. It does not use Codex app-server, either with a supplied Sign in with ChatGPT token or with `account/login/start`. It does not read ChatGPT Desktop, Codex, or browser credential stores. Native Codex login stays a compared alternative. A refusal of Enterprise plan usage does not switch the provider to Codex, to an API key, or to a shared credential.

GitHub Copilot remains the only selectable provider until this ADR is accepted, the feasibility gate has passed, and a later implementation slice is approved. The P3 UX composer menu is presentation only and does not add a selectable provider. Provider implementation is not started.

No production adapter, OAuth client, credential store, or live authentication or inference experiment is authorized by publishing this ADR.

### Runtime

`GitHubCopilotAgentRuntime` stays the Copilot implementation. A later `ChatGptPlanAgentRuntime` implements the same interface and is constructed only for an explicit selection. SDK and HTTP types stay inside `BimIt.Revit.Assistant`. They do not cross Assistant IPC or enter the Addin.

`InitializeAsync` reports `starting`, then `ready` only when the active registration has a validated identity, the granted scopes include `chatgpt.tokens.use.direct`, a refreshable access token, and a model slug taken from that account's current catalog. Any earlier condition reports `unavailable` with a stable safe code. `SendAsync` runs one product turn. `ResetConversationAsync` drops the in-memory Responses input for that conversation. Dispose revokes nothing by itself. Sign-out is a separate person action.

The in-memory transcript is the conversation. Each request sends the instructions and the input items the turn needs. `store` is false. `stream` is true. The adapter reads the stream to `response.completed` and returns one `AssistantAgentTurn`. Token deltas are not pushed to the WebView in the first slice. ADR-0014's single-turn product result stays. Tool activity can use the existing `IAssistantActivitySink`.

The BIM-IT guidance now held in `GitHubCopilotSessionBlueprint` remains BIM-IT text. The Responses adapter sends it as `instructions` or developer messages. A `system` role item is not sent. Copilot SDK types stay in the Copilot project.

`max_output_tokens`, `temperature`, `truncation`, `metadata`, `user`, and the other omitted fields are not sent. [ADR-0005](ADR-0005-agent-context-and-token-efficiency.md) still requires BIM-IT to bound what it places in the input. When that local bound is exceeded, the turn fails in the Assistant. The numeric bound is part of the implementation slice, not this proposal.

### Tools, Skills, and approval

The adapter executes tools through the existing Assistant facades. `AssistantReadToolPolicy` still decides generic reads from Server `tools/list` and fails closed. The facade still injects the bound `instance_id` and, when required, a fresh active `document_id`. The model cannot supply either identity. `revit_ui_interact`, proposal tools, `bimit_read_skill`, and generated-write preview stay on their current admission rules. Hosted MCP, `tool_search`, and `programmatic_tool_calling` are not used. Image generation, file search, Code Interpreter, and computer use are not used.

Skills stay in the provider-neutral registry. Summaries travel in the instructions when the ready set changes. Full Skill text is loaded only through `bimit_read_skill`. Skill content grants no approval.

Document intake stays on [ADR-0015](ADR-0015-assistant-document-intake.md): bounded text and in-memory images, no filesystem path in the WebView or the model. The Files API is not used. An image is sent only when the selected account model is known to accept images. Otherwise that attachment fails in the Assistant with a safe code.

Trusted approval is unchanged. The adapter cannot create, satisfy, or skip an approval. CAP-0008 and the Approval pane stay where ADR-0010 put them. Quick actions stay on the deterministic workflow path and keep working when this provider is unavailable.

### Identity, workspace, and billing

The active registration changes only after the person selects it and the new ID token matches that registration, or after a new registration completes validation. A second saved account stays intact. Email may be shown to tell the accounts apart. The issued client id is the workspace binding. A workspace change is a new registration. Plan usage is read from the granted scopes and from inference errors. It is not inferred from the email domain or from the word Enterprise.

When the grant lacks `chatgpt.tokens.use.direct`, the adapter keeps the identity record, marks plan usage disabled, and refuses inference. A later enablement repeats OAuth for that issued client with the full scope set. Ordinary sign-in does not force consent on every visit. `prompt=consent` is the mechanism documented as available now. `force_reconsent=true` waits until OpenAI says it is deployed for this integration.

`subscription_sharing_user_not_eligible` and `chatpass_v2_scope_not_authorized` stop the provider. They are not retried and they do not start an API-key path. `subscription_sharing_usage_limit_exceeded` pauses plan-usage calls and points the person at ChatGPT Settings → Usage. `subscription_sharing_usage_unavailable` and direct-admission `503` may use a short bounded backoff and they preserve credentials. `401` and an unusable refresh token clear the unusable tokens and ask for sign-in again with the saved issued client id. Safe codes cross IPC. Token bodies, authorization URLs, and raw provider payloads do not.

The connection snapshot may carry the validated email, a plan-usage state, a model display name, and a safe code. It does not carry access tokens, refresh tokens, ID tokens, authorization codes, or PKCE verifiers.

### What stays unchanged until a later approved slice

- `AssistantProviderChoice` remains `github-copilot` only.
- OpenAI and Anthropic remain Coming soon on AI Providers, with no connect control and no simulated session.
- The Copilot empty-mode runtime, `gh` sign-in, and isolated `COPILOT_HOME` behavior in ADR-0014 stay.
- Server `tools/list`, Bridge protocol, and approval enforcement stay.
- External ChatGPT Desktop and Codex registration stay a client-registration feature.

## Consequences

- Publishing this ADR records a proposal and a blocker. It does not make ChatGPT selectable and it does not change tenant policy.
- The feasibility gate can reject the provider before any product code exists. A rejection is a product result. It does not switch the design to Codex native login, API-key billing, or a shared credential.
- If the gate passes, the adapter still has to obey the preview limitations, including client-side conversation state and the supported tool forms.
- One Windows user running two Revit sessions shares one host id and one refresh lock.
- A second machine is a second host. Copying the credential directory between machines is out of scope.
- Sign-out that cannot confirm revocation must say so. Disconnect in ChatGPT Settings is the person's control when the local client cannot finish revocation.
- The P3 UX redesign can ship as presentation work while Copilot remains the only accepted choice. The redesigned control gains a ChatGPT choice only in the implementation slice that this ADR still withholds.
- Anthropic and TetraAgent remain future adapters of `IAssistantAgentRuntime`. This decision adds no type, endpoint, or credential for TetraAgent.

## References

- [ADR-0005](ADR-0005-agent-context-and-token-efficiency.md), [ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md), [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md), [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md), [ADR-0015](ADR-0015-assistant-document-intake.md), [ADR-0022](ADR-0022-agent-skills-and-knowledge-architecture.md), [ADR-0034](ADR-0034-local-mcp-client-registration.md)
- [P3_CHATGPT_ENTERPRISE_PROVIDER.md](../P3_CHATGPT_ENTERPRISE_PROVIDER.md)
- [ASSISTANT_CONNECTIVITY_AND_UX.md](../ASSISTANT_CONNECTIVITY_AND_UX.md), [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](../P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md)
- Sign in with ChatGPT: [overview](https://developers.openai.com/siwc), [quickstart](https://developers.openai.com/siwc/quickstart), [open-source overview](https://developers.openai.com/siwc/token-sharing-open-source), [registration and sign-in](https://developers.openai.com/siwc/token-sharing-open-source/sign-in), [accounts and sessions](https://developers.openai.com/siwc/token-sharing-open-source/profiles-and-sessions), [models and inference](https://developers.openai.com/siwc/token-sharing-open-source/models-and-inference), [token reference](https://developers.openai.com/siwc/token-sharing-open-source/token-reference), [errors and recovery](https://developers.openai.com/siwc/token-sharing-open-source/errors-and-recovery), [preview limitations](https://developers.openai.com/siwc/token-sharing-open-source/preview-limitations)
- Help Center: [identity sign-in](https://help.openai.com/en/articles/20001410-sign-in-with-chatgpt), [plan usage](https://help.openai.com/en/articles/20001542-using-your-chatgpt-plan-in-other-apps-and-sites), [Enterprise workspace settings](https://help.openai.com/en/articles/8411955-managing-workspace-settings-in-chatgpt-enterprise), [managed account access](https://help.openai.com/en/articles/20001067-data-access-for-your-managed-chatgpt-account), [data controls](https://help.openai.com/en/articles/7730893-data-controls-in-chatgpt), [model-training use](https://help.openai.com/en/articles/5722486-how-your-data-is-used-to-improve-model-performance), [chat and file retention](https://help.openai.com/en/articles/8983778-chat-and-file-retention-in-chatgpt)
- Public discovery, retrieved 2026-12-11: `https://auth.openai.com/.well-known/openid-configuration`
- Codex: [App Server](https://developers.openai.com/codex/app-server), [Using Codex with your ChatGPT plan](https://help.openai.com/en/articles/11369540-using-codex-with-your-chatgpt-plan), [configuration reference](https://learn.chatgpt.com/docs/config-file/config-reference), [managed configuration](https://learn.chatgpt.com/docs/enterprise/managed-configuration)
