# P2B.1 local MCP client registration

- Status: Implementation plan. Depends on [ADR-0034](adr/ADR-0034-local-mcp-client-registration.md).
- Date: 2026-12-10

Implement only after ADR-0034 is accepted. This note is the work order. The contract is the ADR.

## Contract

- Canonical id: `bim-it_revit`.
- Native TOML edit in the Addin. No Codex CLI. No new TOML package. ADR-0034 records why.
- Home: valid `CODEX_HOME`, otherwise `%USERPROFILE%\.codex\config.toml`.
- Modify only that user file's `bim-it_revit` entry. Do not touch project configs or enterprise policy files.
- Preserve unrelated configuration, comments, security settings, and other MCP servers.
- `register` is idempotent. Opening Settings does not write. `register` and `update` require a button.
- Do not replace a conflicting entry. Do not re-enable a disabled server. Do not update a disabled server.
- Malformed input, a concurrent change, a lock, or a failed write leaves the existing file unchanged.
- The executable path comes from `AssistantDeployment` resolution and must be named `BimIt.Revit.Server.exe`. The WebView and the model send an action only.
- Registered means the user entry was read back, or was already correct. It is not a live connection.
- Keep the P2A visual identity and the manual fallback.

Out of scope: WSL, cloud policy discovery, installation packaging, HTTP, credentials, an OpenAI provider adapter, other clients, approval changes, and any new Revit capability.

## Page contract

Closed actions on the existing WebView boundary: `refresh`, `register`, `update`. Reject a path, a command, extra members, and an unknown action. `refresh` is read-only.

The snapshot reports presence (`detected` or `not_detected`) for ChatGPT Desktop and Codex, one registration state, a stable detail code, and `connection: unknown`. The manual block may display the resolved path. The host recomputes that path on every action and does not accept it back.

Registration states: `not_configured`, `configured`, `outdated`, `disabled`, `conflict`, `failed`. `configured` is the verified registration. `disabled` and `conflict` have no write button. `failed` has no write button and shows the manual steps.

## Work

1. Add the classifier and surgical editor in the Addin. Tests use fixture strings and a temporary directory. They do not read the developer Codex home. Cover the idempotent match, a command-only update, preservation of a neighboring server and a comment, rejection of a conflicting command, a disabled table, a non-server file name, a single quote in the path, a lock, and a byte change between read and replace.
2. Add the three actions to `AssistantPageMessages` and the snapshot field. Parser tests reject a path and a command.
3. Update MCP Clients only. Keep the logo, dark pane, hidden composer, AI Providers, OpenAI mark, and `data-copy` keys. One shared registration line and one button. `Registered` is not the green Ready color. The manual steps stay collapsible and include the literal-string block. A path breaks only after slashes.
4. Build the Addin and run the Addin tests. Do not start Revit in CI.
5. One ChatGPT Desktop live check, same read as P1: active document, Revit version, active view, selected element. Before and after, the other servers in the user file are unchanged. After ChatGPT answers, the pane still does not say the client is connected. Record that check beside the P1 note when it is run. Update `ASSISTANT_CONNECTIVITY_AND_UX.md` and `CURRENT_STATE.md` in that implementation, not before.

## Acceptance

- No write without `register` or `update`.
- A second `register` on a matching entry does not change the file and still reports registered.
- A disabled `bim-it_revit`, a foreign command on that id, and a second table that already launches `BimIt.Revit.Server.exe` produce no write.
- A failed or contended write leaves the original bytes in place.
- The page never shows ChatGPT or Codex as connected.
