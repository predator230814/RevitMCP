# ADR-0035: Local STDIO registration for Claude Desktop

- Status: Proposed
- Date: 2026-12-10
- Plan: [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md](../P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md)

## Context

[ADR-0034](ADR-0034-local-mcp-client-registration.md) registers `bim-it_revit` in the user Codex `config.toml` after an explicit action. That one file serves ChatGPT Desktop and Codex. Claude Desktop uses a different file and a different format. This decision adds a second card under Settings → Connections → MCP Clients. It does not replace the Codex editor, the ChatGPT card, or the Anthropic provider row.

The audience is BIM and engineering professionals. The card uses the Claude mark already shown on AI Providers, the existing Add server and Update server labels, and plain setup steps. It does not ask the person to install a CLI.

Claude Desktop Chat and a local Code session in the same Desktop app both load MCP servers from `claude_desktop_config.json`. Anthropic's Desktop reference says the app loads that file into local Code sessions, alongside servers from `~/.claude.json` and a project `.mcp.json`. The standalone Claude Code CLI does not load `claude_desktop_config.json`. Import into the CLI with `claude mcp add-from-claude-desktop` is documented for macOS and WSL only. The Product Owner excludes standalone Claude Code CLI registration and Claude Code IDE extension registration. This decision writes the Desktop file only.

A local STDIO server in that file is not a remote connector. Anthropic's connector article says `claude_desktop_config.json` uses the machine's network. claude.ai and a Cowork session that runs in the cloud do not launch this executable. A Cowork session running locally on the device can use the same file. Cowork is not a target of this decision.

The verified configuration on this Windows machine, read on 2026-12-10 and not modified, disagrees with the single path in the MCP project's Windows guide. The conflict and the path rule are below.

[ADR-0012](ADR-0012-bim-it-product-family-and-specialized-mcp-services.md) keeps the implementation name `RevitMCP.Server`. That name is not the JSON key. [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md) keeps external clients on the server. [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md) keeps provider adapters inside the Assistant process. This decision is not an Anthropic adapter, not a credential store, and not a change to approval.

## Decision drivers

- One stable server id: `bim-it_revit`.
- One Claude Desktop card. One explicit, idempotent registration serves Chat and local Code sessions because they share the Desktop file.
- Native JSON edit in the Addin. No mandatory Claude CLI.
- Preserve unrelated JSON, other MCP servers, preferences, and enterprise policy. A reserialization that rewrites those bytes is not acceptable.
- Never silently replace a conflicting entry, and never re-enable a disabled server.
- A malformed file, a duplicate key, a concurrent change, a lock, or a failed write leaves the existing file intact.
- The executable path comes only from the existing Addin resolution. The WebView and the model supply no path and no command.
- Registered means the user file was verified. It does not mean Claude has a live session.
- Keep a manual fallback that names the file the app is using.
- Leave the accepted ChatGPT and Codex registration unchanged.
- Keep the JSON edit reusable for a later JSON client without a client framework.

## Evidence checked on 2026-12-10

Read only. No Claude, Codex, or policy file was written.

The installed app is the MSIX package `Claude` version `18.35363.2.0`, family name `Claude_pzs8sxrjxfjjc`. The Desktop executable is `%LOCALAPPDATA%\Microsoft\WindowsApps\claude-desktop.exe`. `CLAUDE_CONFIG_DIR` is unset.

The file the app is using:

`C:\Users\DAVE.OTIS\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\claude_desktop_config.json`

It is 4481 bytes, UTF-8, no BOM, and LF line endings. It is strict JSON. The top-level keys are `coworkUserFilesPath` and `preferences`. There is no `mcpServers` member. The folder's `README.txt`, written by the app, says this folder holds Claude's settings and that older files may remain in `%APPDATA%\Claude`.

Also present, and not write targets:

- `%LOCALAPPDATA%\Claude\logs\mcp.log`, the log location in Anthropic's help center. The file exists and is empty.
- `%USERPROFILE%\.claude.json`, which has a root `mcpServers` object. That is Claude Code user configuration.
- `%USERPROFILE%\.claude\settings.json`
- `%USERPROFILE%\.codex\config.toml`, the ADR-0034 file
- `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc\config.json`, application state including the sign-in cache
- `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc\mcp-user-tool-toggles.json`, per-owner tool toggles, not the server list

Absent:

- `%APPDATA%\Claude\`, the directory in the MCP project's Windows guide
- `%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude\claude_desktop_config.json`. The directory exists. The config file does not.
- `C:\Program Files\ClaudeCode\managed-mcp.json` and `managed-settings.json`
- `C:\ProgramData\ClaudeCode\managed-mcp.json` and `managed-settings.json`
- `HKCU\SOFTWARE\Policies\Claude`, `HKLM\SOFTWARE\Policies\Claude`, `HKCU\SOFTWARE\Policies\ClaudeCode`, and `HKLM\SOFTWARE\Policies\ClaudeCode`

### What the official sources say

Checked 2026-12-10.

Anthropic's help center article on local MCP servers leads with desktop extensions (`.mcpb`) and the Extensions page. It does not give the JSON path. It puts logs at `%LOCALAPPDATA%\Claude\logs` on Windows. Connection status is in the chat box under Connectors, or under Local MCP servers on the Extensions page. The older layout is Settings → Developer.

Anthropic's remote-connector article names `claude_desktop_config.json` as the local STDIO mechanism and separates it from connectors that originate at Anthropic's servers.

Anthropic's Desktop reference says local Code sessions load `claude_desktop_config.json`. The standalone CLI does not. The same reference tells the person to quit Desktop before editing a server `env` block, then reopen Desktop.

Anthropic's HIPAA setup page says the Desktop data folder on Windows is `%APPDATA%\Claude`, or `%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude` for the installer from Anthropic, and to check both. It does not name `%LOCALAPPDATA%\Claude-Data`.

The MCP project's "Connect to local MCP servers" guide, spec pages dated 2025-11-25 and 2026-07-28, says the Windows file is `%APPDATA%\Claude\claude_desktop_config.json` and shows `mcpServers` with `command` and `args`. Windows paths in that example escape backslashes.

These sources conflict on the Windows directory. The running app on this machine resolves the conflict: version `18.35363.2.0` stores the file under `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc\`. Writing the MCP guide's path would create a file this install does not read, and the page would report registered for a server Desktop never starts. This decision follows the file the installed app uses, and it fails closed when more than one candidate exists.

The official examples do not define `enabled` or `disabled`. A feature request for an `enabled` flag remains a request, not a schema. This decision still treats `enabled: false` and `disabled: true` as a disabled server so a later or hand-written flag is not deleted.

## Options considered

### Option A: Manual steps only

Advantages: no external write. The current page already explains ChatGPT by hand.

Disadvantages: the person must find which of the documented directories this install uses, then escape a Windows path. P1 showed that the path is the fragile part. P2B.1 exists so that work is not repeated for every client.

### Option B: `claude mcp add`

Advantages: a documented writer for Claude Code.

Disadvantages: the Product Owner excludes the standalone CLI and the IDE extension. The command writes `~/.claude.json`, which the CLI and the IDE share. Desktop Chat is documented to read `claude_desktop_config.json`, not that file. The CLI is not guaranteed to be installed. A mandatory CLI dependency repeats the coupling ADR-0034 rejected.

### Option C: Always create `%APPDATA%\Claude\claude_desktop_config.json`

Advantages: one path, matching the MCP project guide.

Disadvantages: that directory is absent on the verified MSIX install. The app's file is elsewhere. A successful write would be a false registration.

### Option D: Native edit of the one resolved Desktop file

Advantages: Chat and local Code sessions share that file. The editor can add or update only `bim-it_revit`. Unrelated keys stay as original bytes. No Claude binary and no new package are required. `System.Text.Json` is already in the Addin.

Disadvantages: the path has to be resolved, because the published directories disagree. The editor must fail closed on JSON it cannot prove. An enterprise allowlist can still hide the server. This decision does not discover that policy.

## Decision

Option D is the proposed decision. It is not an implementation, and it does not change ADR-0034.

The editor is `System.Text.Json`, which the Addin already uses. No JSON package is added. The editor parses and validates the document. It does not reserialize it. An update replaces the `command` string's source span. A new member is inserted into the original text. The original and the candidate are both validated, including duplicate keys, before any write. If either check fails, the destination is unchanged.

`JsonDocument` on these target frameworks accepts duplicate property names. Duplicate detection is a separate scan over the token stream so .NET 8 and .NET 10 behave the same. A duplicate key is `duplicate_definition`. The file is left untouched.

The splice helper is one type, `JsonUserConfig`. Its methods take the parent property name and the server id. Those two strings are the coordinates a later JSON client would pass. Claude's registration type owns the path rule, the allowed keys, and the card. There is no client registry and no shared state machine with the Codex editor. Codex keeps Tomlyn and `CodexUserConfig`.

The canonical id remains `CodexUserConfig.ServerId`, `bim-it_revit`. The executable file name remains `CodexUserConfig.ExecutableFileName`.

### Which file

The only file this decision may create or modify is `claude_desktop_config.json` in exactly one of these locations. The package family is Anthropic's published family `Claude_pzs8sxrjxfjjc`, matched without case sensitivity.

1. `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc\claude_desktop_config.json`
2. `%APPDATA%\Claude\claude_desktop_config.json`
3. `%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude\claude_desktop_config.json`

If more than one of those files exists, the operation fails closed with `claude_config_ambiguous`. It reads nothing further for a write and does not choose one.

If exactly one file exists, that file is the file.

If none of the files exist:

- When the directory `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc` already exists, an explicit register may create the JSON file there.
- Otherwise, when the directory `%APPDATA%\Claude` already exists, an explicit register may create the JSON file there.
- Otherwise the result is `claude_home_missing`. The operation does not create `%LOCALAPPDATA%\Claude-Data`, `%APPDATA%\Claude`, or the package `LocalCache` directory.

Inspect and refresh never create a file or a directory. `Claude-3p`, `%USERPROFILE%\.claude.json`, `%USERPROFILE%\.claude\`, a project `.mcp.json`, `config.json`, `mcp-user-tool-toggles.json`, log files, and every managed-settings path stay unread for writes and are never modified. Registry policy under `SOFTWARE\Policies\Claude` and `SOFTWARE\Policies\ClaudeCode` is not read or written.

There is no documented Desktop equivalent of `CODEX_HOME`. `CLAUDE_CONFIG_DIR` redirects Claude Code's home. This decision does not honor it and does not point a test at the real Desktop file.

### The only entry

The editor may create or update only `mcpServers.bim-it_revit`.

A new member is exactly:

```json
"bim-it_revit": {
  "command": "C:\\BIM-IT\\BimIt.Revit.Server.exe",
  "args": []
}
```

`command` is a JSON string. Backslashes in the Windows path are escaped. The editor does not add `type`, `env`, `cwd`, `enabled`, or `disabled`. Anthropic's own Desktop example accepts `"type": "stdio"` and says omitting it changes nothing. Empty `args` matches the shape the MCP guide uses for a command with no extra arguments.

The path is the result of `McpServerExecutable.Resolve`. That resolver already requires the file name `BimIt.Revit.Server.exe` and rejects a path that contains a single quote or a newline, because the Codex literal rule lives in the shared check. This decision does not loosen that check. A path that also contains a double quote or any other control character is rejected before a JSON string is written. The WebView cannot supply the path.

When `mcpServers` is absent, the editor inserts that property into the root object. `coworkUserFilesPath`, `preferences`, and every other existing member stay byte for byte, including key order, whitespace, and the file's own newline. A new file uses CRLF and no BOM. An existing BOM is preserved.

### When a write is allowed

Opening Connections only reads. `register` and `update` run only from the Claude card's button. The existing `mcpClients` message remains the Codex action. Claude uses a separate message type, `claudeDesktop`, with the same three actions: `refresh`, `register`, and `update`. A path, a command, an enabled flag, or any other member is rejected. `refresh` is read-only.

- `register` inserts the member when `bim-it_revit` is absent and no other `mcpServers` command uses the file name `BimIt.Revit.Server.exe`. When the existing command already names that executable, `args` is omitted or empty, and the full path matches the resolved path, `register` writes nothing and reports registered. Comparison of the two paths is the existing ordinal-ignore-case full-path comparison. A matching path is not rewritten to change slash style.
- `update` replaces the `command` string only when `bim-it_revit` exists, its command file name is `BimIt.Revit.Server.exe`, the full path differs, and the object contains only the keys this decision understands. The page shows the current command and the command the update will write. The update writes only when the file and the resolved path still match that shown change. If they differ, it writes nothing and the page shows the new change. The user confirms again. Other keys stay. `register` on an outdated entry does not change the path.

Keys understood on an existing object: `command`; `args` omitted or an empty array; `type` omitted or `stdio`; `enabled` omitted or true; `disabled` omitted or false. Any other key, including `env`, `cwd`, `url`, and `headers`, is a conflict. The object is left untouched. `cwd` is in this list because Anthropic's Desktop examples do not define it, and a command change that left a stale working directory would be a guess.

No write in these cases:

- `enabled` is false, or `disabled` is true. The product does not remove that key and does not write `enabled: true`.
- `enabled` is true and `disabled` is true together. The flag is ambiguous.
- The command file name is not `BimIt.Revit.Server.exe`.
- `args` is present and is not an empty array.
- Another server id already launches `BimIt.Revit.Server.exe`.
- The root value is not one JSON object, the file has a comment, a trailing comma, a duplicate key, or bytes that are not UTF-8.
- The file is larger than 256 KiB, locked, or changed since it was read.
- The executable does not resolve, or the resolved file name is not `BimIt.Revit.Server.exe`.
- More than one candidate file exists, or no existing directory is eligible for create.

Those cases use the manual fallback. The fallback shows the resolved executable path, the JSON string block, and the one config path when the location is known. When two files exist, it says that none was changed. claude.ai cannot launch the executable.

Absence of `bim-it_revit` is not a disabled state. The official file has no reliable off switch, and the toggles file is a different document. The next explicit Add server may insert the member. A disable flag that is stored only outside `claude_desktop_config.json` is not visible here. This decision does not hunt for it.

### Integrity

The editor snapshots the file bytes and edits that snapshot. It does not replace the file when the edited bytes equal the snapshot.

Replacement and create use the existing `McpConfigFile` exclusive lock, temporary file, `File.Replace`, and read-back. The remaining race after the lock is released is the one ADR-0034 records. It is not closed. Registered is reported only when the read-back bytes are the intended file, or when the existing member already matched and nothing was written.

A locked file and a file that changed before the lock is taken are left untouched. Temporary files are removed. There is no backup copy inside the Claude data folder.

The connection state stays unknown. The page does not say Claude is connected.

### Presentation

The P2A pane stays. The ChatGPT and Codex card stays, including its registration line, its button, and its manual steps. Claude is a second card:

- The mark is the Claude mark already used on the Anthropic provider row. It is inline SVG. The page does not load a remote image.
- The title is Claude Desktop.
- The lead says one registration covers Chat and local Code sessions in Claude Desktop, and that claude.ai cannot launch the executable.
- A presence line says Installed or Not found. Presence is `claude-desktop.exe` under WindowsApps, or the package family directory. It is not the `claude` CLI on `PATH`.
- The registration line uses the existing state words. Registered is not the green Ready color.
- The button uses the existing `mcp-action` class and the existing Add server and Update server labels. It is a separate button. The ChatGPT button is not retargeted.
- Manual steps stay collapsible. They name Settings → Desktop app → Extensions → Local MCP servers, and the older Settings → Developer → Edit Config path. They say to quit Claude Desktop completely and open it again. A path breaks only after slashes.

The clients introduction states that the page does not show ChatGPT, Codex, or Claude as connected.

AI Providers is unchanged. Anthropic stays Coming soon and has no connect control.

### What registration does not mean

Desktop reads the file when it starts. A session that is already open can keep the previous server list until the person quits and reopens the app.

Anthropic's managed-MCP document says local Code sessions check `allowedMcpServers` and `deniedMcpServers` against this file by default, and Chat and Cowork do not, unless `desktopMcpServersListScope` widens that check. `isLocalDevMcpEnabled` and the organization switch "Allow local MCP servers" can stop the server from starting. A `managed-mcp.json` on a remote machine can suppress these servers in an SSH session. This decision does not read or edit those policies. A verified file can still be blocked.

Claude Code's MCP document says a server from `claude_desktop_config.json` does not receive MCP tasks in the desktop app. Ordinary tool calls are the capability this registration exposes. Tasks are out of scope.

An SSH or cloud Code session is not the local session this card registers. WSL is not a target. In a WSL session Anthropic says these servers run on Windows. That behavior is not part of the contract to validate.

## Consequences

- One explicit registration can serve Claude Desktop Chat and a local Code session. It does not serve the standalone CLI, an IDE extension, claude.ai, or a cloud Cowork session.
- The Addin gains a JSON splice editor and a Claude registration type. It does not gain an Anthropic package, a CLI dependency, or an MCPB package.
- The Codex TOML editor, its tests, and its card stay. The shared executable resolver stays strict about apostrophes.
- A trusted allowlist, an organization switch, or a second copy of the JSON file can still hide or block the server. An ambiguous pair of files produces no write.
- The server implementation name, tool list, Bridge, approval, and the GitHub Copilot adapter are unchanged.

## References

- [ADR-0012](ADR-0012-bim-it-product-family-and-specialized-mcp-services.md)
- [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md)
- [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md)
- [ADR-0034](ADR-0034-local-mcp-client-registration.md)
- [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md](../P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md)
- [Getting Started with Local MCP Servers on Claude Desktop](https://support.claude.com/en/articles/10949351-getting-started-with-local-mcp-servers-on-claude-desktop), checked 2026-12-10
- [Get started with custom connectors using remote MCP](https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp), checked 2026-12-10
- [Enterprise configuration for Claude Desktop](https://support.claude.com/en/articles/12622667-enterprise-configuration-for-claude-desktop), checked 2026-12-10
- [Desktop application](https://code.claude.com/docs/en/desktop), checked 2026-12-10
- [Connect Claude Code to tools via MCP](https://code.claude.com/docs/en/mcp), checked 2026-12-10
- [Control MCP server access for your organization](https://code.claude.com/docs/en/managed-mcp), checked 2026-12-10
- [Set up Claude Code (local mode) for a HIPAA-ready organization](https://code.claude.com/docs/en/hipaa-setup), checked 2026-12-10
- [Connect to local MCP servers](https://modelcontextprotocol.io/docs/2025-11-25/develop/connect-local-servers), MCP project guide, checked 2026-12-10
