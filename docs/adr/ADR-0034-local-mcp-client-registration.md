# ADR-0034: Local STDIO registration for ChatGPT Desktop and Codex

- Status: Accepted
- Date: 2026-12-10
- Product Owner: Dave, accepted 2026-12-10
- Tech Lead: approved 2026-12-10, including the refinements in this decision
- Plan: [P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md](../P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md)

## Context

P1 showed that ChatGPT Desktop, configured by hand, can launch `BimIt.Revit.Server.exe` over local STDIO. P2A explains that setup in Settings → Connections and does not write a client file. It does not report the external client as connected.

ChatGPT Desktop, the Codex CLI, and the IDE extension share one user Codex configuration. The documented file is `config.toml` in the Codex home. On Windows that home is `%USERPROFILE%\.codex` unless `CODEX_HOME` is set to a valid directory. The desktop steps remain Settings, MCP servers, Add server, STDIO, command, Save, Restart. A server is a `[mcp_servers.<name>]` table. `command` is required for STDIO. `args` is optional.

[ADR-0012](ADR-0012-bim-it-product-family-and-specialized-mcp-services.md) keeps the MCP implementation name `RevitMCP.Server`. That name is not the Codex table key. [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md) keeps external clients on the server, independent of the Assistant. [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md) keeps provider adapters inside the Assistant process. This decision is not an adapter, not a Revit capability, and not a change to approval.

The user file already holds other MCP servers, comments, and security settings. A rewrite that drops them is not acceptable.

## Decision drivers

- One stable server id: `bim-it_revit`.
- Register only after an explicit user action, and make that action idempotent.
- Preserve unrelated configuration, comments, security settings, and existing MCP servers.
- Never modify a project config or an enterprise policy file.
- Never silently replace a conflicting entry, and never re-enable a disabled server.
- A malformed file, a concurrent change, a lock, or a failed write must leave the existing file intact.
- The executable path comes only from trusted native resolution. The WebView and the model supply no path and no command.
- Registered means the user file was verified. It does not mean the client has a live session.
- Keep the P2A pane, and keep a manual fallback.
- No mandatory Codex CLI dependency. A TOML package is allowed only when it preserves unrelated bytes and the tests show that.

## Options considered

### Option A: Leave registration as the P2A manual steps

Advantages: no external write.

Disadvantages: every machine repeats the absolute path by hand. P1 already showed that the path is the fragile part.

### Option B: Call `codex mcp add`

Advantages: the CLI is a documented writer.

Disadvantages: Codex is not guaranteed to be installed or on PATH. The desktop app and the npm CLI are different binaries. The CLI may reserialize a file that holds other servers and security settings. A mandatory CLI dependency couples the Addin to an AI-client layout.

### Option C: Native edit of the user `config.toml` in the Addin

Advantages: one explicit write serves ChatGPT Desktop and Codex. The editor can change only the `bim-it_revit` table. The server and the provider runtime stay unaware. No Codex binary is required.

Disadvantages: the editor must fail closed on TOML it cannot prove. A project file or a cloud policy can still hide or disable the server. This decision does not try to discover that policy.

## Decision

Option C is accepted.

The editor is Tomlyn 2.11.2 (BSD-2-Clause). A custom general-purpose parser was the first implementation. It rejected quoted keys, dotted assignments, inline tables, multiline strings, and nested tables anywhere in the file. That fail-closed behavior is correct for syntax the editor cannot prove, and it made a realistic ChatGPT config unusable. Extending the custom parser would mean maintaining a second TOML implementation. Tomlyn is the maintained parser.

Tomlyn 2.11.2 targets `net8.0`, `net10.0`, and `netstandard2.0`. The `net8.0` and `net10.0` assets have no extra dependencies. The Addin is `net8.0-windows` for Revit 2025 and 2026 and `net10.0-windows` for Revit 2027, so NuGet selects the matching asset. The `netstandard2.0` asset depends on `System.Text.Json` 10 and is not the asset this project uses. `Tomlyn.dll` is copied beside the add-in because `CopyLocalLockFileAssemblies` is already on. The build fails if that DLL is missing from the output. There is no extra native binary.

The editor parses with `SyntaxParser` and validates with `TomlSerializer.Deserialize<TomlTable>`. It does not reserialize the document. An update replaces the command string's source span, and the working-directory span only when that change is shown. A new table is appended to the original text. The original and the candidate are both validated, including duplicate keys and a key that conflicts with a table, before any write. If either check fails, the destination is unchanged.

### Home and file

If `CODEX_HOME` is unset, the file is `%USERPROFILE%\.codex\config.toml`. An explicit register may create that directory and a new file when `bim-it_revit` is absent.

If `CODEX_HOME` is set, including set to an empty value, it is valid only when it is an absolute path to a directory that already exists. Any other value is invalid. The operation fails closed with `codex_home_invalid` and does not read, create, or write the default home. The file, when the variable is valid, is `$CODEX_HOME\config.toml`.

The only file this decision may create or modify is that user `config.toml`. It does not read or write project `.codex\config.toml`, `requirements.toml`, `managed_config.toml`, or a cloud policy cache. WSL, cloud policy discovery, installation packaging, and other client adapters are out of scope.

### The only entry

The canonical id is `bim-it_revit`. The editor may create or update only `[mcp_servers.bim-it_revit]`.

A new table is exactly:

```toml
[mcp_servers.bim-it_revit]
command = '<absolute path>'
args = []
enabled = true
```

The path is a TOML literal string. The editor rejects a path that contains a single quote or a newline. `args` is the empty array. No `env`, `cwd`, `enabled_tools`, approval mode, or `environment_id` is added on create. An update does not add those keys either.

The path is the result of the existing Addin resolution (`AssistantDeployment.FindAssistant`, then `FindServer`), and only when the file name is `BimIt.Revit.Server.exe`. `BIMIT_REVIT_SERVER` is honored by that resolver and then rejected when the file name differs. The WebView cannot supply the path. The model cannot supply it.

### When a write is allowed

Opening Connections only reads. `register` and `update` run only from an explicit control.

- `register` appends the table when `bim-it_revit` is absent and no other `mcp_servers` command uses the file name `BimIt.Revit.Server.exe`. When the existing `bim-it_revit` command already equals the resolved path, args are omitted or empty, and `enabled` is omitted or true, `register` writes nothing and reports registered. That is the idempotent case.
- `update` replaces the `command` value only when `bim-it_revit` exists, its command file name is `BimIt.Revit.Server.exe`, `enabled` is omitted or true, and the full path differs. The page shows the current command and the command the update will write. If that table's `cwd` is the previous command's directory and the new directory differs, the page also shows the current working directory and the directory the update will write, and the same edit points `cwd` there. Any other `cwd` stays and is not described as a change. The update writes only when the file and the resolved paths still match that shown change, including whether `cwd` moves. If they differ, it writes nothing and the page shows the new change. The user confirms again. The written strings are the ones shown. Other user-controlled keys stay, including `startup_timeout_sec`, comments, and keys this slice does not interpret. `register` on an outdated entry does not change the path.

No write in these cases:

- `bim-it_revit` has `enabled = false`. The product does not re-enable it.
- `bim-it_revit` exists and its command file name is not `BimIt.Revit.Server.exe`.
- `bim-it_revit` has non-empty args, an env table, or an `environment_id` other than omitted or `local`.
- Another server id already launches `BimIt.Revit.Server.exe`. A second table is not added.
- The file is malformed, larger than the fixed ceiling, locked, or changed since it was read.
- The executable does not resolve, or the resolved file name is not `BimIt.Revit.Server.exe`.

Those cases use the manual fallback. The fallback shows the resolved path and the literal-string block. The person can also follow the desktop steps. chatgpt.com cannot launch the executable.

### Integrity

Quoted plugin keys, dotted assignments, inline tables, multiline strings, comments, and nested tables outside `bim-it_revit` are valid Codex syntax. The editor preserves those bytes. A nested table on another server, such as `[mcp_servers.node_repl.env]`, stays. An array of tables that does not launch `BimIt.Revit.Server.exe` stays.

The editor rejects the file, writes nothing, and leaves the original bytes untouched when any of these is true:

- the original or the candidate is not valid TOML, including a duplicate key or a value that conflicts with a table;
- `bim-it_revit` is defined more than once, is not a single table, or its command string cannot be located as one span;
- `bim-it_revit` has a nested table, an env value, `enabled = false`, a foreign command, non-empty args, or an `environment_id` other than omitted or `local`;
- another server already launches `BimIt.Revit.Server.exe`.

The editor snapshots the file bytes and edits that snapshot. It does not replace the file when the edited bytes equal the snapshot.

Replacement of an existing file:

1. Open the destination with a read-only exclusive lock (`FileShare.None`). A sharing violation stops the operation. The detail is `file_locked`. No temporary file remains.
2. Read the bytes through that lock. If they exceed the fixed ceiling, stop with `too_large`. If they differ from the snapshot, stop with `concurrent_modification`. The destination is unchanged.
3. Write the new bytes to a temporary file in the same directory and flush that file while the lock is still held. The temporary name is not `config.toml`.
4. Release the lock. The next call replaces the destination with `File.Replace` and no backup file. On NTFS that replacement is atomic for a reader: the reader sees the previous file or the new file, not a partial write.
5. Read the destination again. Registered is reported only when those bytes are the intended file, or when the existing table already matched and nothing was written. If the read-back differs, the result is failed, not registered. The editor does not write the snapshot back over that result, because the other writer may be newer.

A new file is a complete temporary file followed by `File.Move` onto the destination. `File.Move` does not overwrite. A crash while the temporary file is written does not leave a partial `config.toml`. If the destination already exists, it is left unchanged and the detail is `concurrent_modification`.

A locked file and a file that changed before the lock is taken are left untouched. Temporary files are removed. There is no backup named `config.toml`.

Remaining race: after the exclusive lock is released and before `File.Replace` runs, another process can write the destination and then be overwritten. The temporary file is already complete, and no other work runs in that gap, but the gap is still there. Closing it would require a transactional file system, which this replace does not have. The following read-back refuses to report registered unless the bytes match. It does not restore the loser of that race. Tests cover a held exclusive lock and a file that changes before the consistency read. They do not claim the remaining window is closed.

The connection state stays unknown. The page does not say ChatGPT or Codex is connected.

### Presentation

The P2A pane stays: dark DockablePane, BIM-IT logo, Assistant title, composer hidden while Settings is open, AI Providers unchanged, ChatGPT on the OpenAI mark, English `data-copy` keys, and paths broken only after slashes. Registration uses its own label and does not reuse the green Ready color.

## Consequences

- One explicit registration serves ChatGPT Desktop and Codex because they share the user file. The IDE extension shares that file and has no card in this slice.
- A trusted project config or a cloud allowlist can still hide or disable the server. This decision does not discover or edit that policy.
- The server implementation name, tool list, Bridge, approval, and the GitHub Copilot adapter are unchanged.
- The Addin gains a file editor and a reference to Tomlyn 2.11.2. It does not gain a Codex, OpenAI, or Copilot package reference for this work. `Tomlyn.dll` ships beside the add-in.

## References

- [ADR-0012](ADR-0012-bim-it-product-family-and-specialized-mcp-services.md)
- [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md)
- [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md)
- [ASSISTANT_CONNECTIVITY_AND_UX.md](../ASSISTANT_CONNECTIVITY_AND_UX.md)
- [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](../P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md)
- [P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md](../P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md)
- [Model Context Protocol](https://learn.chatgpt.com/docs/extend/mcp)
- [ChatGPT desktop app for Windows](https://learn.chatgpt.com/docs/windows/windows-app)
