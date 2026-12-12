# ADR-0037: Anthropic subscription feasibility for BIM-IT Assistant

- Status: Proposed. Deferred. No reviewed path uses an employee's Claude subscription inside BIM-IT Assistant without separate API billing and still keeps exclusive BIM-IT tool admission.
- Date: 2026-12-11
- Product Owner: This record is research. It is not an acceptance of an Anthropic provider.
- Scope: Bounded feasibility. No Anthropic adapter, OAuth client, credential store, live sign-in, or inference call is authorized.

## Context

BIM-IT Assistant answers natural language inside one local process per Revit process. [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md) keeps that process outside the Revit capability host and outside the trusted approval authority. [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md) puts a provider-neutral runtime in that process. The accepted adapter is GitHub Copilot in empty mode. BIM-IT owns the conversation, the exact Revit instance binding, the MCP client, tool exposure, Skills, and the approval boundary. The model cannot supply `instance_id` or `document_id`. Provider skills, provider MCP servers, shell, and filesystem tools stay off.

The question for this record is narrower than "can Claude be a later adapter." It is whether BIM-IT can officially integrate Claude so that each employee uses their own Claude subscription, with no separate API bill, while the Assistant keeps that exclusive admission.

[ADR-0035](ADR-0035-claude-desktop-mcp-registration.md) already registers `bim-it_revit` for Claude Desktop Chat and local Code sessions. That path is an external MCP client. The person is using Claude. Claude is not an Assistant provider, and it does not implement `IAssistantAgentRuntime`.

[ADR-0036](ADR-0036-chatgpt-enterprise-provider-architecture.md) is the neighboring OpenAI proposal. It stays Proposed and blocked. This record does not change it.

## How to read the evidence

Official pages were read on 2026-12-11. No Claude account was signed in, and no token or API call was made.

- **Verified.** A statement read from an official Anthropic page on that date.
- **Assumption.** A BIM-IT reading the sources do not settle.
- **Restriction.** A limit those pages place on a product, a plan, or a runtime. A restriction is not an implementation choice.

## Verified facts

### Messages API authentication

The Claude Platform authentication page documents credentials for Claude Console accounts and organizations at `platform.claude.com`. A Developer API key is the credential for the APIs that call Claude, including Messages. If `ANTHROPIC_API_KEY` is set, the platform SDK and the CLI use it and do not look for CLI sign-in or Workload Identity Federation. A credential passed in code comes before that variable. Source: [Authentication](https://platform.claude.com/docs/en/manage-claude/authentication).

Claude Code's own authentication page says `ANTHROPIC_API_KEY` is sent as the `X-Api-Key` header. Subscription OAuth from `/login` is a later Claude Code login method, after cloud-provider credentials, `ANTHROPIC_AUTH_TOKEN`, and `ANTHROPIC_API_KEY`. When that environment variable is set, Claude Code uses API pay-as-you-go billing for the key's account even if a claude.ai subscription is also signed in. Sources: [Claude Code authentication](https://code.claude.com/docs/en/authentication) and [Manage API key environment variables in Claude Code](https://support.claude.com/en/articles/12304248-manage-api-key-environment-variables-in-claude-code).

Those pages do not document a Claude.ai subscription token as a Messages API credential for a third-party application.

### Individual subscription use and third-party products

[Legal and compliance](https://code.claude.com/docs/en/legal-and-compliance) separates the two.

OAuth authentication is intended exclusively for purchasers of Claude Free, Pro, Max, Ultra, Team, and Enterprise plans, and it is designed to support ordinary use of Claude Code and other native Anthropic applications.

Developers building products or services that interact with Claude's capabilities, including those using the Agent SDK, should use API key authentication through Claude Console or a supported cloud provider. Anthropic does not permit third-party developers to offer Claude.ai login into their own applications, or to route requests through Free, Pro, Max, or Ultra plan credentials on behalf of their users. Developers may not collect, store, or intermediate Claude.ai credentials or session tokens. Sign-in to a Claude account must complete through Anthropic's own flow.

The same page does not treat that as a ban on an end user signing in to the unmodified Claude Code binary with their own Claude subscription, including where a platform hosts that binary. Hosting has its own conditions, recorded below.

[Log in to your Claude account](https://support.claude.com/en/articles/13189465-log-in-to-your-claude-account) says subscription usage is designed to support ordinary use of native Anthropic applications, including the Claude web, desktop, and mobile applications and Claude Code. The preferred way for third-party software, tools, or services, including open-source projects, is API key authentication through Claude Console or a supported cloud provider, or linked billing in apps that offer it. Anthropic may draw use of certain third-party tools from usage credits rather than subscription limits, and the user is responsible for those credit charges. Third-party tools that misrepresent their identity, attempt to route third-party traffic against subscription limits, or otherwise violate the applicable terms are prohibited. The developer section of that article repeats the same direction: API key authentication or linked billing. It does not limit that direction to Free, Pro, Max, or Ultra.

### Agent SDK and subscription usage

[Use the Claude Agent SDK with your Claude plan](https://support.claude.com/en/articles/15036540-use-the-claude-agent-sdk-with-your-claude-plan), updated 7 October 2026, says Max, Ultra, and Team plans include monthly API credits. Those credits cover the Claude API, Claude Managed Agents, and the Claude Agent SDK and `claude -p` when they run with an API key from the linked Claude Console organization. The same update says that signing in with the Claude plan is unchanged: the Agent SDK and `claude -p` still draw from subscription limits.

The 15 June 2026 update on that page says previously announced Agent SDK changes are paused. For now, Claude Agent SDK, `claude -p`, and third-party app usage still draw from subscription limits.

That page describes how usage is counted. It does not repeal the legal page's rule for developers. The legal page still tells developers, including Agent SDK developers, to use API key authentication, and it still forbids offering Claude.ai login inside their own applications and routing Free, Pro, Max, or Ultra credentials on behalf of users.

### Embedding the unmodified Claude Code runtime

The legal page allows a customer to preinstall or run Claude Code in their products or services only under the Commercial Terms, unless the parties have agreed otherwise, and only if all of these hold:

- The Claude Code binary is not modified. It is installed and run as Anthropic published it.
- The customer does not remove, disable, or restrict any authentication method built into it. That includes Claude account sign-in and the user's own API key.
- The customer does not pay for, resell, or intermediate Claude usage on end users' behalf. Each end user authenticates with their own Anthropic API key, Claude subscription credentials, or a third-party inference credential. That usage is billed directly to the end user.
- The Claude Code or Anthropic names and logos are not used as part of the product, a feature, or a company name, and are not used to suggest that Anthropic built, endorses, or is partnered with the product. Plain text may say that the product runs Claude Code.

Advertised Pro, Max, and Ultra limits assume ordinary, individual usage of Claude Code and the Agent SDK.

### Claude Platform OAuth and Linked Billing

[Claude Platform OAuth](https://platform.claude.com/docs/en/manage-claude/oauth-apps/overview) is a beta. It is how a customer approves a product to use their Claude organization. Linked billing lets that organization pay Anthropic for Claude usage in the product. The product registers an OAuth app. Anthropic does not issue a client secret. The product's back end authenticates to `auth.claude.com` with a token from its own identity provider, through Workload Identity Federation. An Admin or Billing role in the customer organization approves the link. Calling Claude with one's own organization credentials does not require this OAuth app.

[Linked billing](https://platform.claude.com/docs/en/manage-claude/oauth-apps/linked-billing) bills a customer only when that customer's Claude organization pays Anthropic directly for API usage, through prepaid credits or invoiced billing. An organization that has only a Claude subscription, with no Claude API access of its own, cannot link the app. An organization billed through AWS, Google Cloud, or Azure cannot be billed this way. Monthly API credits that come with Max, Ultra, and Team plans cannot pay for a request that an app bills to a customer. Credit bought in the Console, or invoiced billing, can. A request that cannot be billed to the customer is refused. It is not moved onto the app's bill.

The product's own rate limits, model access, service tier, data retention, and encryption keys apply to linked requests. The customer's zero data retention, business associate agreement, and customer-managed keys do not.

### Monthly API credits are not the chat subscription

[API credits for Max, Ultra, and Team plans](https://platform.claude.com/docs/en/about-claude/api-credits-for-subscribers) says those plans include monthly Claude Platform credits after the subscriber links one Console organization. Max is $100 USD, Ultra is $200 USD, and Team is pooled and capped at $500 USD. Free, Pro, and Enterprise are not eligible. The credits cover the Claude API, Claude Managed Agents, the Agent SDK, and the Console playground. They do not cover Claude Code, extra usage in the Claude apps, or any cloud platform. They do not change Claude or Claude Code usage limits. When the credits are gone, API requests stop unless the organization has purchased credits, auto-reload, or invoiced billing. Usage is never charged to the Claude plan. [How do I pay for my Claude API usage?](https://support.claude.com/en/articles/8977456-how-do-i-pay-for-my-claude-api-usage) says the same credits cannot pay for Claude usage in third-party apps that is billed through linked billing.

### Team and Enterprise

[Use Claude Code with your Team or Enterprise plan](https://support.claude.com/en/articles/11845131-use-claude-code-with-your-team-or-enterprise-plan) says Claude Code is included with every Team seat, with more usage on a Premium seat. On a new or self-serve Enterprise plan it is included with the Enterprise seat. On older Enterprise plans it depends on the seat type. A usage-based Enterprise plan, including self-serve Enterprise, has no per-seat usage limit. Usage is consumption billed at API rates. A Team plan or a seat-based Enterprise plan can enable usage credits so members continue after the included limit. Monthly Team API credits cannot be used in Claude Code or the Claude apps, including for extra usage. The sign-in the article describes is Claude Code's own "Claude account with subscription" login, or the Code tab in Claude Desktop.

Claude Code authentication also says an administrator can require a login method and an organization id through managed settings. That is a control on Claude Code. It is not a BIM-IT provider grant.

### Tool admission is not `allowedTools`

The Agent SDK documents two layers. Sources: [Give Claude custom tools](https://code.claude.com/docs/en/agent-sdk/custom-tools), [Configure permissions](https://code.claude.com/docs/en/agent-sdk/permissions), [Agent SDK reference](https://code.claude.com/docs/en/agent-sdk/typescript), and [Configure your agent](https://code.claude.com/docs/en/agent-sdk/configuration).

- `tools: ["Read", "Grep"]` is availability. Only those built-ins are in Claude's context. Unlisted built-ins are removed. MCP tools are unaffected.
- `tools: []` removes all built-ins. Claude can then use only the session's MCP tools.
- `allowedTools` is permission. The listed tools are pre-approved, apart from calls that no allow rule approves, including reads from network paths. Tools left off the list stay available. Their calls follow the permission mode. The reference states that this option does not restrict Claude to only those tools.
- A bare name in `disallowedTools`, such as `"Bash"`, removes that built-in from context. A scoped rule such as `"Bash(rm *)"` leaves the tool available and denies matching calls.
- `permissionMode: "dontAsk"` denies calls that would prompt. Calls approved by `allowedTools` or by settings allow rules still run, as do calls that need no approval in the default mode. `allowedTools` does not constrain `bypassPermissions`. In that mode, unlisted tools such as `Bash`, `Write`, and `Edit` are still approved.
- An allow rule never reaches `canUseTool`. A callback placed there does not see those calls.
- When `settingSources` is omitted, `query()` loads the same user, project, and local settings as the Claude Code CLI. Passing `[]` skips those three filesystem sources. Endpoint-managed policy loads in all cases. Server-managed settings are fetched when the session authenticates with an organization credential on an eligible configuration.
- `strictMcpConfig: true` uses the servers passed in `mcpServers` and ignores project `.mcp.json`, user settings, plugin-provided MCP servers, and claude.ai connectors. The default is false.
- `skills` limits the main agent's Claude Code skills. That option is Claude Code's skill list. It is not the BIM-IT Skill registry in [ADR-0022](ADR-0022-agent-skills-and-knowledge-architecture.md).

The Copilot adapter's comparison point is `CopilotClientMode.Empty`, an empty custom-tool list, no Copilot-hosted MCP servers, skills disabled, and a permission callback that allows only an exposed custom tool. `allowedTools` is not that control.

## Assumptions

These are BIM-IT readings. The sources do not settle them.

- The omission of Team and Enterprise from the sentence that forbids routing Free, Pro, Max, or Ultra credentials is not a published exception that lets a third-party Assistant offer Claude.ai login for those plans. The developer direction on both the legal page and the login article is API key authentication or linked billing, and the login article forbids routing third-party traffic against subscription limits without naming a plan exception.
- The 15 June 2026 pause describes current usage accounting for third-party apps. It is not a grant to collect Claude.ai tokens or to put Claude.ai login inside BIM-IT Assistant.
- Configuring `tools`, `disallowedTools`, `settingSources`, and `strictMcpConfig` is Agent SDK configuration of the developer path. It is not the unmodified Claude Code product the legal page allows an end user to sign in to. This record does not treat that configuration as a way to keep subscription OAuth while deleting Claude Code's own tools.
- A direct Messages API adapter could execute only BIM-IT tools, because the application would define and run them. That shape would match the Assistant's admission model. It still requires a Console credential or Linked Billing. Neither is the employee's chat subscription without a separate API bill.
- Block D is the next product step after this deferral. This ADR does not define Block D.

## Restrictions

- BIM-IT will not offer Claude.ai login inside Assistant, collect or store Claude.ai credentials or session tokens, or route Assistant traffic through Free, Pro, Max, or Ultra plan credentials.
- BIM-IT will not modify the Claude Code binary, and it will not remove or restrict a built-in authentication method in order to hide API-key billing.
- BIM-IT will not adopt API-key billing, a shared key, monthly Console credits, or Linked Billing as a silent fallback for a missing subscription. Linked Billing is a separate organization API bill. Monthly Max, Ultra, and Team credits are Console credits. They do not cover Claude Code, they cannot pay third-party linked billing, and exhausted credits are not charged back to the Claude plan. Free, Pro, and Enterprise are not eligible for those credits. A subscription-only organization cannot link an OAuth app. Usage-based Enterprise Claude Code is billed at API rates.
- `allowedTools`, including with `dontAsk`, is not exclusive tool admission. Default settings load user, project, and local Claude Code configuration. Endpoint-managed policy still loads when those sources are skipped. MCP tools survive a `tools` list that removes built-ins unless MCP discovery is separately constrained, and that constraint is SDK configuration rather than a subscription grant.
- Claude Code skills, the Agent tool, shell, filesystem tools, and external MCP servers are not BIM-IT Skills, not the Assistant MCP client, and not the Revit approval authority. An unmodified Claude Code session does not inject the bound Revit instance or stop a model change at the Approval pane.
- Claude Platform OAuth is beta. This record does not authorize an OAuth app, an identity provider, or a live link.
- ADR-0035 stays the external Claude Desktop client. It is not this provider.

## Options considered

### Option A: Leave Claude on the external MCP client

Claude Desktop remains a local STDIO client of `BimIt.Revit.Server` under ADR-0035. The Assistant provider remains GitHub Copilot.

Advantages: the person uses their own Claude subscription inside Claude. BIM-IT stores no Claude credential. The server's tool list is the client's tool list, which is a different product from the Assistant's narrowed surface, and it is already accepted for that client.

Disadvantages: Skills, proposals, and the Assistant conversation stay on Copilot. This option does not put Claude inside `IAssistantAgentRuntime`.

This option remains available. It is not an Anthropic provider.

### Option B: Messages API with a Developer API key, monthly credits, or Linked Billing

The Assistant would call Messages itself and execute only BIM-IT tools.

Advantages: tool admission, instance binding, Skills, and trusted approval can stay in the Assistant, on the same pattern ADR-0014 uses for Copilot and ADR-0036 proposes for Responses.

Disadvantages: the documented credential is a Console API credential or Linked Billing. Both are API billing. Monthly plan credits are a Console balance, not the chat allowance, and they cannot pay linked third-party usage. A subscription-only organization cannot link. This option misses the employee-subscription requirement.

### Option C: Agent SDK or `claude -p` signed in with the employee's Claude plan

Advantages: the help article says a plan sign-in still draws from subscription limits, and the June 2026 pause says third-party app usage currently does too.

Disadvantages: the legal page tells Agent SDK developers to use API keys and forbids Claude.ai login inside a third-party application and routing Free, Pro, Max, or Ultra credentials. The product would be holding or intermediating a Claude.ai session, which that page forbids. `allowedTools` would not remove shell, filesystem, MCP, or agent tools. Default settings and managed policy can put them back.

### Option D: Host the unmodified Claude Code binary

Advantages: the legal page permits an end user to sign in to that binary with their own subscription, including when a platform hosts it, without BIM-IT paying for the usage.

Disadvantages: the binary cannot be modified, and built-in authentication methods cannot be restricted, so the user's API key remains a billing path and takes precedence when `ANTHROPIC_API_KEY` is set. The published runtime is Claude Code, with its own shell, filesystem, MCP, skills, and agent tools. That is not exclusive BIM-IT admission, not Revit instance binding, and not the trusted Approval pane. Stripping those tools would leave the unmodified-binary condition.

## Decision

Defer an Anthropic provider. Proceed to Block D.

No option above is both an official employee-subscription integration without separate API billing and a BIM-IT-owned tool surface. Option A stays the accepted Claude relationship. Options B, C, and D are not selected.

GitHub Copilot remains the only selectable provider. `AssistantProviderChoice` stays `github-copilot` only. OpenAI and Anthropic stay Coming soon on AI Providers, with no connect control and no simulated session. ADR-0014's runtime contract is unchanged. ADR-0035 is unchanged. ADR-0036 is unchanged.

No production adapter, package reference, OAuth client, credential store, or live authentication or inference experiment is authorized by publishing this ADR.

## Consequences

- Assistant implementation does not gain an Anthropic type, endpoint, or sign-in.
- A later proposal can reopen an Anthropic adapter only when an official path documents employee-subscription usage for a third-party product and BIM-IT can still admit only its own tools. This record does not treat the June 2026 usage-accounting pause as that path.
- Employees who want Claude in the Revit MCP server continue to use Claude Desktop as an external client.
- The composer keyboard change in the same delivery is presentation. It does not select a provider.

## References

- [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md), [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md), [ADR-0022](ADR-0022-agent-skills-and-knowledge-architecture.md), [ADR-0035](ADR-0035-claude-desktop-mcp-registration.md), [ADR-0036](ADR-0036-chatgpt-enterprise-provider-architecture.md)
- [Legal and compliance](https://code.claude.com/docs/en/legal-and-compliance)
- [Use the Claude Agent SDK with your Claude plan](https://support.claude.com/en/articles/15036540-use-the-claude-agent-sdk-with-your-claude-plan)
- [Log in to your Claude account](https://support.claude.com/en/articles/13189465-log-in-to-your-claude-account)
- [Claude Platform OAuth](https://platform.claude.com/docs/en/manage-claude/oauth-apps/overview), [Linked billing](https://platform.claude.com/docs/en/manage-claude/oauth-apps/linked-billing)
- [Authentication](https://platform.claude.com/docs/en/manage-claude/authentication), [Claude Code authentication](https://code.claude.com/docs/en/authentication)
- [API credits for Max, Ultra, and Team plans](https://platform.claude.com/docs/en/about-claude/api-credits-for-subscribers)
- [Use Claude Code with your Team or Enterprise plan](https://support.claude.com/en/articles/11845131-use-claude-code-with-your-team-or-enterprise-plan)
- [Agent SDK custom tools](https://code.claude.com/docs/en/agent-sdk/custom-tools), [permissions](https://code.claude.com/docs/en/agent-sdk/permissions), [TypeScript reference](https://code.claude.com/docs/en/agent-sdk/typescript)
