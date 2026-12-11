# P2B.1 local MCP client registration

- Status: Accepted work order for [ADR-0034](adr/ADR-0034-local-mcp-client-registration.md).
- Date: 2026-12-10

The contract is the ADR. This note is the implementation. The Product Owner ran the live check on 2026-12-10. The result is below and in [P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md](P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md).

## Contract

- Canonical id: `bim-it_revit`.
- Native TOML edit in the Addin. No Codex CLI. The parser is Tomlyn 2.11.2. ADR-0034 records why. The editor does not reserialize the file.
- Home: if `CODEX_HOME` is unset, `%USERPROFILE%\.codex\config.toml`. If `CODEX_HOME` is set and is not an absolute path to an existing directory, fail closed and do not write the default home.
- Modify only that user file's `bim-it_revit` entry. Do not touch project configs or enterprise policy files.
- Preserve unrelated configuration, comments, security settings, and other MCP servers.
- Quoted plugin keys, dotted assignments, inline tables, multiline strings, and nested tables outside `bim-it_revit` are preserved. Invalid TOML, a duplicate or conflicting key, and an ambiguous or conflicting `bim-it_revit` entry are left untouched.
- `register` is idempotent. Opening Settings does not write. `register` and `update` require a button.
- An outdated path requires `update`. The page shows the current command and the command the update will write. When the working directory will move with that command, the page shows that change too. An update writes only the change that was shown. Other user-controlled settings stay.
- Do not replace a conflicting entry. Do not re-enable a disabled server. Do not update a disabled server.
- Malformed input, a concurrent change, a lock, or a failed write leaves the existing file unchanged. Replacement is atomic. The remaining race after the exclusive lock is released is documented in ADR-0034 and is not claimed closed.
- The executable path comes from `AssistantDeployment` resolution and must be named `BimIt.Revit.Server.exe`. The WebView and the model send an action only.
- Registered means the user entry was read back, or was already correct. It is not a live connection.
- Keep the P2A visual identity and the manual fallback.

Out of scope: WSL, cloud policy discovery, installation packaging, HTTP, credentials, an OpenAI provider adapter, other clients, approval changes, and any new Revit capability.

## Page contract

Closed actions on the existing WebView boundary: `refresh`, `register`, `update`. Reject a path, a command, extra members, and an unknown action. `refresh` is read-only.

The snapshot reports presence (`detected` or `not_detected`) for ChatGPT Desktop and Codex, one registration state, a stable detail code, and `connection: unknown`. The manual block may display the resolved path. The host recomputes that path on every action and does not accept it back.

Registration states: `not_configured`, `configured`, `outdated`, `disabled`, `conflict`, `failed`. `configured` is the verified registration. `disabled` and `conflict` have no write button. `failed` has no write button and shows the manual steps. `outdated` shows the intended command change, and the working-directory change when that directory will move, and the update button.

## Work

1. Add the classifier and surgical editor in the Addin. Tests use sanitized fixture strings and a temporary directory. They do not read the developer Codex home. Cover the idempotent match, a command-only update that preserves user-controlled keys, preservation of a neighboring server, a comment, a quoted plugin key, and a nested table on another server, rejection of a conflicting command, a disabled table, a non-server file name, a single quote in the path, duplicate definitions, a table/value conflict, a nested table on `bim-it_revit`, an update that does not match the shown change, an invalid `CODEX_HOME` that does not create the default home, a lock, a byte change between read and replace, and a create that does not overwrite an existing file.
2. Add the three actions to `AssistantPageMessages` and the snapshot field. Parser tests reject a path and a command.
3. Update MCP Clients only. Keep the logo, dark pane, hidden composer, AI Providers, OpenAI mark, and `data-copy` keys. One shared registration line and one button. `Registered` is not the green Ready color. The manual steps stay collapsible and include the literal-string block. A path breaks only after slashes.
4. Build the Addin and run the Addin tests with `C:\Program Files\dotnet\dotnet.exe`. Do not start Revit in CI.
5. Dave runs the live check below. Automated tests stay on fixtures. Do not point a test, or this implementation pass, at the everyday `%USERPROFILE%\.codex\config.toml`.

## Live check for Dave

This check performs a real registration. It does not inspect an already configured entry and stop. It does not use the everyday Codex home. The fixture below is a sanitized stand-in for a realistic file: a comment, a quoted plugin key, and a nested table on another server. Those bytes must remain.

1. Create a new directory that is not `%USERPROFILE%\.codex`. Example: `%LOCALAPPDATA%\BIM-IT\P2B1CodexHome`.
2. Write `config.toml` there. The other command must not be named `BimIt.Revit.Server.exe`. Example:

```toml
# keep this comment
approval_policy = "on-request"

[mcp_servers.other]
command = 'C:\Windows\System32\where.exe'
args = []

[mcp_servers.other.env]
PATH = 'C:\Windows'

[plugins."example-plugin"]
enabled = true
```

3. Start Revit with `CODEX_HOME` set to that directory and load this Addin build. Leave the everyday Codex home alone.
4. Open Assistant, Settings, Connections, MCP Clients. Expect Not registered. Presence lines may still say Installed, because those probes look at the machine, not at `CODEX_HOME`.
5. Click Add server. Expect Registered. Open the disposable `config.toml` and confirm `[mcp_servers.bim-it_revit]`, an empty `args` array, `enabled = true`, the comment, the quoted plugin table, the nested `env` table, and the other server unchanged.
6. Click Add server again, or reopen the page and register once more. The file bytes stay the same and the state stays Registered. The page does not say ChatGPT or Codex is connected.
7. Point that table's `command` at a different existing `BimIt.Revit.Server.exe`, or add `startup_timeout_sec = 30` and change the command path. Reopen MCP Clients. Expect Update available, the current command, and the command the update will write. If `cwd` is the previous command directory, the page also names the working-directory change. Click Update server. Confirm only that shown change, and that `startup_timeout_sec` and the other tables stayed.
8. Start ChatGPT Desktop with the same `CODEX_HOME`, restart it, and ask for the four P1 facts: active document, Revit version, active view, and selected element. The Assistant still does not say the client is connected.
9. Remove `CODEX_HOME` when finished so later sessions use the everyday home again.

## Live check result — 2026-12-10

The Product Owner ran this check on Revit 2026.5, America/Toronto, against Release `63115ac` and a disposable `CODEX_HOME` only. The everyday Codex configuration was not the target, and its MCP settings were not removed. He removed the user `CODEX_HOME` variable when finished.

- MCP Clients started at Not registered. Add server moved it to Registered.
- A second register left no Add server button. The page did not report ChatGPT or Codex as connected.
- Codex showed `bim-it_revit` enabled, with 26 tools and about 7,000 tokens.
- The outdated-path step was skipped. No second `BimIt.Revit.Server.exe` was available.
- Codex, using MCP `bim-it_revit`, returned the active document `525413_E_EG_dave.otis_détaché`, Revit 2026 (build 26.5.10.38), the active view `{3D - DAVE.OTIS}` (3D view, ID 5628269), and one selected element, `GÉNÉRATRICE`, category Tableaux/Baies, family `Tt_EQE_Distribution_Divers`, type `GÉNÉRATRICE`. Activity was about 9 seconds.

This is the registration and representative read. It is not the outdated-path update, and it is not a write or approval pass. The full note is [P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md](P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md), beside [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md).

## Acceptance

- No write without `register` or `update`.
- A second `register` on a matching entry does not change the file and still reports registered.
- A disabled `bim-it_revit`, a foreign command on that id, and a second table that already launches `BimIt.Revit.Server.exe` produce no write.
- An outdated path is unchanged until the explicit update, and that update shows the intended command.
- An invalid `CODEX_HOME` does not create or write `%USERPROFILE%\.codex`.
- Unsupported syntax, a lock, and a file that changed before replacement leave the original bytes in place.
- The page never shows ChatGPT or Codex as connected.
