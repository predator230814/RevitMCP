# P2B.2 Claude Desktop MCP registration

- Status: Proposed work order for [ADR-0035](adr/ADR-0035-claude-desktop-mcp-registration.md).
- Date: 2026-12-10

The contract is the ADR. This note is the implementation plan. It is not an implementation. Do not run the live check while the ADR is only proposed.

## Contract

- Canonical id: `bim-it_revit`, the existing `CodexUserConfig.ServerId`.
- Native JSON edit in the Addin. No Claude CLI and no new NuGet package. The parser is `System.Text.Json`. The editor does not reserialize the file.
- The splice helper is `JsonUserConfig`. It takes the parent property name and the server id. `ClaudeDesktopRegistration` owns the path rule and the allowed keys. No client registry and no merge with the Codex state machine.
- File: the one resolved `claude_desktop_config.json` from ADR-0035. If two candidates exist, fail closed with `claude_config_ambiguous`. If none exist, create the file only when the Claude-Data package directory or `%APPDATA%\Claude` already exists, in that order. Do not create those directories.
- Modify only `mcpServers.bim-it_revit` in that file. Do not touch `config.json`, `mcp-user-tool-toggles.json`, `~/.claude.json`, `~/.claude\settings.json`, a project `.mcp.json`, Codex `config.toml`, or an enterprise policy file.
- Preserve unrelated JSON. `coworkUserFilesPath`, `preferences`, other servers, key order, whitespace, and the file's newline stay. Invalid JSON, a comment, a trailing comma, a duplicate key, and an ambiguous `bim-it_revit` object are left untouched.
- `register` is idempotent. Opening Settings does not write. `register` and `update` require the Claude card's button.
- An outdated path requires `update`. The page shows the current command and the command the update will write. The update splices that command string only.
- Do not replace a conflicting entry. Do not re-enable a disabled server. `enabled: false` and `disabled: true` are disabled. Do not write `enabled: true` on create.
- A new member is `command` plus `args: []`. No `type`, `env`, `cwd`, `enabled`, or `disabled`.
- An existing object may contain only `command`, empty or omitted `args`, omitted or `stdio` `type`, omitted or true `enabled`, and omitted or false `disabled`. Any other key, including `env`, `cwd`, and `url`, is a conflict.
- Malformed input, a concurrent change, a lock, or a failed write leaves the existing file unchanged. Replacement uses `McpConfigFile`. The remaining race in ADR-0034 is not claimed closed. The ceiling is 256 KiB.
- The executable path comes from `McpServerExecutable.Resolve`. The shared apostrophe check stays. The WebView and the model send an action only.
- Registered means the user entry was read back, or was already correct. It is not a live connection.
- Keep the P2A visual identity, the ChatGPT card, and a manual fallback.

Out of scope: standalone Claude Code CLI, IDE extensions, an Anthropic provider runtime, API credentials, MCPB packaging, HTTP, tunnels, new Revit capabilities, approval changes, WSL, SSH, cloud sessions, and any edit to the Codex registration.

## Page contract

Closed actions on the existing WebView boundary. The Codex message stays `{ "type": "mcpClients", "action": "refresh" | "register" | "update" }`. Claude is a new type, `claudeDesktop`, with the same three actions. Reject a path, a command, an enabled flag, extra members, and an unknown action. `refresh` is read-only. A `client` field on `mcpClients` stays rejected.

The Claude snapshot is a sibling of `mcpClients`. It reports presence (`detected` or `not_detected`), one registration state, a stable detail code, and `connection: unknown`. It does not add or rename Codex snapshot fields. The manual block may display the resolved executable path and, when known, the one config path. The host recomputes both on every action and does not accept them back.

Registration states: `not_configured`, `configured`, `outdated`, `disabled`, `conflict`, `failed`. `configured` is the verified registration. `disabled` and `conflict` have no write button. `failed` has no write button and shows the manual steps. `outdated` shows the intended command change and the update button.

New detail sentences, in the same voice as the existing ones:

- `claude_config_ambiguous`: "More than one Claude Desktop configuration file was found. None was changed."
- `claude_home_missing`: "Claude Desktop has no configuration file yet. BIM-IT did not create its data folder."
- `cwd`: "The bim-it_revit entry has a working directory. It was not changed."
- `transport`: "The bim-it_revit entry is not a local command. It was not changed."

Reuse the existing sentences for a lock, a concurrent change, a foreign command, arguments, environment settings, a disabled server, and a second server that already launches the executable.

## Page copy

One card, after the ChatGPT card. The mark is the inline Claude SVG already used for Anthropic on AI Providers. The button is a new element with class `mcp-action` and the existing labels Add server and Update server. Do not change the `.mcp-action` rule. Do not retarget `#mcp-action`.

- Title: Claude Desktop.
- Lead: One registration for Chat and for local Code sessions in Claude Desktop. claude.ai cannot launch this executable.
- Evidence: BIM-IT does not report Claude as connected.
- Presence label: Claude Desktop. Values stay Installed and Not found.
- Manual summary: Manual setup steps.
- Step 1: Open Settings. In the current layout, choose Desktop app, Manage next to Extensions, then Local MCP servers. In the older layout, choose Developer, then Edit Config.
- Step 2: Add the server bim-it_revit. Set the command to the absolute path of BimIt.Revit.Server.exe on this computer. Do not enter a URL.
- Step 3: In the JSON file the command is a quoted string. Write each backslash twice.
- Step 4: Save, quit Claude Desktop completely, and open it again. A development build is the existing path block.

The clients introduction becomes: An external client starts the local server itself. This page does not show ChatGPT, Codex, or Claude as connected.

The ChatGPT card's own sentences stay. AI Providers stays, including Anthropic Coming soon.

Strings that are fixed copy use `data-copy` keys under `connections.claude`. Strings filled from runtime state use `assistantCopy`.

## Work

1. Add `JsonUserConfig` and `ClaudeDesktopRegistration` in the Addin. Tests use sanitized fixture strings and a temporary directory. They do not read `%LOCALAPPDATA%\Claude-Data`, `%APPDATA%\Claude`, `%USERPROFILE%\.claude.json`, or `%USERPROFILE%\.codex`. Cover a file shaped like the verified Desktop file (`coworkUserFilesPath`, a `preferences` object, no `mcpServers`), a file that already has another server, the idempotent match, a command-only update, preservation of a neighboring server and of `preferences` bytes, rejection of a conflicting command, `enabled: false`, `disabled: true`, `env`, non-empty args, `url`, `cwd`, a duplicate key, a second server that launches `BimIt.Revit.Server.exe`, an update that does not match the shown change, two candidate files, a missing data directory that is not created, a lock, a byte change between read and replace, and a create that does not overwrite an existing file.
2. Add the `claudeDesktop` message beside `mcpClients`. Parser tests reject a path and a command. Existing `mcpClients` tests stay green, including rejection of unknown members.
3. Add the Claude card only. Keep the logo, dark pane, hidden composer, AI Providers, OpenAI mark, Claude mark on the provider row, ChatGPT card, and existing `data-copy` keys. `Registered` is not the green Ready color. Paths break only after slashes.
4. Build the Addin and run the Addin tests with `C:\Program Files\dotnet\dotnet.exe`. Do not start Revit in CI. Do not start Claude Desktop in CI.

## Validation plan

Do not run this plan as part of publishing the ADR. Automated tests in the implementation use fixtures only.

### Automatic

The work list above is the automatic gate. A test that opens the real `claude_desktop_config.json`, `.claude.json`, or `.codex\config.toml` is a failure of the gate.

### Live check for Dave

This check writes the real Desktop file. Anthropic does not document an override that redirects `claude_desktop_config.json` the way `CODEX_HOME` redirects Codex. `CLAUDE_CONFIG_DIR` is not that override. The implementation must not perform this check.

1. Quit Claude Desktop.
2. Copy the resolved `claude_desktop_config.json` to a folder outside Claude-Data. On the machine checked for this ADR, that file is `C:\Users\DAVE.OTIS\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\claude_desktop_config.json`. Record its hash, and the hashes of `%USERPROFILE%\.claude.json` and `%USERPROFILE%\.codex\config.toml`. The product does not write a backup into the Claude data folder.
3. Start Revit with this Addin build. Open Assistant, Settings, Connections, MCP Clients.
4. Expect the Claude card at Not registered when `bim-it_revit` is absent. Expect the ChatGPT card's registration to be unchanged. Presence may say Installed, because the probe looks for `claude-desktop.exe`, not at the JSON entry.
5. Click Add server on the Claude card. Expect Registered. Open the Desktop JSON and confirm `mcpServers.bim-it_revit` with the resolved command and an empty `args` array. Confirm `coworkUserFilesPath`, `preferences`, and any other server are unchanged. Confirm `.claude.json` and the Codex file still have the hashes from step 2.
6. Click Add server again. The Desktop file bytes stay the same and the state stays Registered. The page does not say Claude is connected.
7. Quit Claude Desktop completely and open it again. In Chat, ask for the four P1 facts: active document, Revit version, active view, and selected element. Start a new local Code session in the Desktop app. The session is local, not SSH, not WSL, and not cloud. Ask for the same four facts. The Assistant still does not say Claude is connected.
8. The outdated-path step needs a second existing `BimIt.Revit.Server.exe`. If none is available, skip it and say so. If one is available, point the command at it, reopen MCP Clients, expect Update available and the shown command change, click Update server, and confirm only that command changed.
9. Visual check, including the Add server button deferred from P2B.1: the Claude card shows the original Claude mark, and both the Claude button and the ChatGPT button use the same centered Add server or Update server label. No new button chrome.

After the check, the person may restore the copied JSON if the `bim-it_revit` entry should not remain. Restoring is a manual file copy. The product does not delete the entry.

## Acceptance

- No write without the Claude `register` or `update` action.
- A second `register` on a matching entry does not change the file and still reports registered.
- A disabled `bim-it_revit`, a foreign command on that id, an extra key, and a second object that already launches `BimIt.Revit.Server.exe` produce no write.
- An outdated path is unchanged until the explicit update, and that update shows the intended command.
- Two candidate config files, and a missing data directory, produce no write and no new directory.
- Unsupported syntax, a lock, and a file that changed before replacement leave the original bytes in place.
- `preferences` and `coworkUserFilesPath` from a fixture shaped like the verified file survive a register byte for byte.
- The Codex message, the Codex file, and the ChatGPT card behave as they do under ADR-0034.
- The page never shows Claude, ChatGPT, or Codex as connected.
