# Assistant connectivity and UX direction

- Status: Approved by the Product Owner on 2026-12-08, before business-workflow work
- Slice in this change: P2A, Assistant presentation only
- P1 record: [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md)
- Architecture: [ADR-0013](adr/ADR-0013-bim-it-assistant-local-architecture.md), [ADR-0014](adr/ADR-0014-provider-neutral-assistant-agent-runtime.md)

## Direction

The Assistant pane stays a compact dark DockablePane. The existing BIM-IT logo stays in the upper left. The provider selector sits with the message composer. Connection status stays short and matches runtime state. Diagnostics stays available and is visually quiet. New Chat, Settings, attachment, and Send stay on the existing message boundary. The three quick actions stay Model context, Analyze warnings, and Active view elements.

Settings keeps General and Skills and adds Connections. Connections has two sections:

- **AI Providers.** GitHub Copilot shows the live runtime state already posted to the page (`ready`, `starting`, `unavailable`, `not_configured`, or the raw state if a later build adds one). OpenAI and Anthropic are named as unavailable future integrations. They have no connect control and no simulated session.
- **MCP Clients.** An external client launches `BimIt.Revit.Server.exe` itself over local STDIO. That client is not an Assistant AI provider. The page explains manual ChatGPT Desktop setup. It does not detect, configure, or show that client as connected. The only session line it fills from evidence is the Assistant's own server session.

The ChatGPT Desktop steps follow the OpenAI desktop MCP documentation checked on 2026-12-08 ([Model Context Protocol](https://learn.chatgpt.com/docs/extend/mcp)): Settings, MCP servers, Add server, STDIO, command set to the absolute path of `BimIt.Revit.Server.exe`, Save, then Restart in that app. chatgpt.com cannot launch this local executable. A development build is `src/BimIt.Revit.Server/bin/Release/net10.0/BimIt.Revit.Server.exe`. BIM-IT does not write that client's configuration and does not store a credential.

## What this slice does not change

- Server, Bridge, production `tools/list`, and Bridge protocol
- Approval enforcement and controlled-write review
- The closed WebView message set and content security policy
- Provider selection: the only selectable provider remains GitHub Copilot
- Skills, attachments, diagnostics, chat, proposals, and the generated-write preference

No new provider runtime, client registration, HTTP transport, or tunnel is included.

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

## Revit validation checklist

Load the add-in built from this change. Automated tests do not open Revit.

1. Open BIM-IT Assistant. The BIM-IT logo is in the upper left, and the pane is dark.
2. Resize the pane to about 320 px and about 480 px. Header, quick actions, composer, and settings do not scroll sideways.
3. The provider control sits with the composer and offers GitHub Copilot. The short status matches Diagnostics: Ready, Starting, Unavailable, AI provider unavailable, or Connected.
4. Diagnostics still opens and still lists Revit/Bridge, Assistant, MCP, and AI Provider.
5. New chat, attach, and send still work. The three quick actions still run.
6. Settings opens General, Skills, and Connections. General still toggles generated model changes. Skills still lists skills.
7. AI Providers shows GitHub Copilot with the live runtime state. OpenAI and Anthropic say Not available and have no Connect button.
8. MCP Clients explains local STDIO and the ChatGPT Desktop steps. It does not say ChatGPT is connected.
9. Approval still appears only on the existing review path. This slice does not approve or apply a change.
