# ADR-0036: ChatGPT Enterprise provider for BIM-IT Assistant

- Status: Proposed
- Date: 2026-12-11
- Product Owner: Dave (acceptance pending)

## Context

BIM-IT Assistant answers natural language inside one local process per Revit process. [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md) keeps that process outside the Revit capability host and outside the trusted approval authority. [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md) puts a provider-neutral runtime in that process. The accepted adapter is GitHub Copilot. The runtime contract is `IAssistantAgentRuntime`: initialize, send one turn, reset the conversation, and dispose. Provider status is `not_configured`, `starting`, `ready`, or `unavailable`.

The target organization uses ChatGPT Enterprise. The intended Assistant experience is that each employee signs in with their own corporate ChatGPT account and consumes the usage their plan already authorizes. Sign in with ChatGPT is the preferred sign-in. Individual API keys, a shared API credential, and a separate OpenAI API bill are outside the intended experience.

ChatGPT Desktop and Codex can already launch `BimIt.Revit.Server.exe` over local STDIO. [P1](../P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md) recorded one representative Enterprise read on that path. [ADR-0034](ADR-0034-local-mcp-client-registration.md) can register that client. That path is an external MCP client. It is not an Assistant provider, it does not exercise `IAssistantAgentRuntime`, and it does not show that an Enterprise workspace can pay for Assistant inference.

[ADR-0022](ADR-0022-agent-skills-and-knowledge-architecture.md) keeps Skills as guidance in a provider-neutral registry. The Assistant model sees ready Skill summaries and loads one file through `bimit_read_skill`. Reads, `revit_ui_interact`, proposal tools, and generated-write preview stay on the existing Assistant facades. `AssistantProviderChoice` accepts only `github-copilot`. The composer control is the native select `#provider` in `src/BimIt.Revit.Addin/Assistant/Ui/index.html`. Its redesign is recorded as P3 UX in [ASSISTANT_CONNECTIVITY_AND_UX.md](../ASSISTANT_CONNECTIVITY_AND_UX.md).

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

## Options considered

### Option A: Leave OpenAI on the external MCP client

ChatGPT Desktop remains a local STDIO client of `BimIt.Revit.Server`. The Assistant provider remains GitHub Copilot.

Advantages: P1 already exercised a representative Enterprise read. The Assistant stores no ChatGPT credential.

Disadvantages: the conversational product, Skills, and Assistant proposals stay on Copilot. The employee does not use their ChatGPT plan inside BIM-IT Assistant.

This option remains available. ADR-0034 is unchanged. It does not meet the Assistant provider direction.

### Option B: Codex app-server as a second agent runtime

The SIWC access token is handed to Codex app-server. App-server owns tools, threads, and child agents.

Advantages: OpenAI documents that configuration for the same plan-usage token, including local thread resume with `store: false`.

Disadvantages: app-server is a second agent runtime. It can run shell and MCP tools. Token renewal restarts it. Tool exposure and approval policy would sit in that runtime. That conflicts with ADR-0013 and ADR-0014.

### Option C: Direct Responses API behind `IAssistantAgentRuntime`

The Assistant implements the documented open-source Sign in with ChatGPT flow and calls `POST /v1/responses` itself. Existing facades execute tools. The Copilot adapter stays in place.

Advantages: one runtime contract, one tool policy, one approval boundary, account-specific model discovery, and no second agent. Plan usage is attempted only when `chatgpt.tokens.use.direct` is granted.

Disadvantages: the preview limitations apply. Enterprise eligibility and BIM-IT's qualification are unresolved. The Assistant must retain the transcript because the route will not.

### Option D: API key or shared platform billing

Rejected for this provider. The product direction is the employee's ChatGPT plan. The OpenAI harness note that a declined grant can fall back to an API key is not adopted.

## Decision

Option C is proposed, and it is gated.

The proposed provider is an Assistant-local adapter that implements `IAssistantAgentRuntime`. It uses the official Sign in with ChatGPT open-source/local flow and, when the grant includes `chatgpt.tokens.use.direct`, the public Responses API. It does not use Codex app-server. It does not read ChatGPT Desktop, Codex, or browser credential stores.

GitHub Copilot remains the only selectable provider until this ADR is accepted, the feasibility gate has passed, and a later implementation slice is approved. The P3 UX dropdown redesign is in the plan and does not add a selectable provider.

No production adapter, OAuth client, credential store, or live call is authorized by publishing this ADR.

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
- The feasibility gate can reject the provider before any product code exists. A rejection is a product result, not a prompt to add API billing.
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
