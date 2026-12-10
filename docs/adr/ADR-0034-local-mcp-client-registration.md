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
- No mandatory Codex CLI dependency, and no new TOML package unless one can meet the preservation rule.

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

No TOML package is added. The .NET libraries that round-trip TOML reserialize the document. Reserialization drops comments and can reorder security settings and other servers. That violates the preservation rule. The Addin uses a bounded surgical edit of one table and writes nothing when it cannot prove the edit. A future library is allowed only if it preserves unrelated bytes, comments, and tables and the tests show that. This decision does not take that dependency.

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

The path is a TOML literal string. The editor rejects a path that contains a single quote or a newline. `args` is the empty array. No `env`, `cwd`, `enabled_tools`, approval mode, or `environment_id` is added.

The path is the result of the existing Addin resolution (`AssistantDeployment.FindAssistant`, then `FindServer`), and only when the file name is `BimIt.Revit.Server.exe`. `BIMIT_REVIT_SERVER` is honored by that resolver and then rejected when the file name differs. The WebView cannot supply the path. The model cannot supply it.

### When a write is allowed

Opening Connections only reads. `register` and `update` run only from an explicit control.

- `register` appends the table when `bim-it_revit` is absent and no other `mcp_servers` command uses the file name `BimIt.Revit.Server.exe`. When the existing `bim-it_revit` command already equals the resolved path, args are omitted or empty, and `enabled` is omitted or true, `register` writes nothing and reports registered. That is the idempotent case.
- `update` replaces the `command` value only when `bim-it_revit` exists, its command file name is `BimIt.Revit.Server.exe`, `enabled` is omitted or true, and the full path differs. The page shows the current command and the command the update will write. The user confirms with the update control. If that table's `cwd` is the previous command's directory, the same edit points `cwd` at the new directory. Any other `cwd` stays. Other user-controlled keys stay, including `startup_timeout_sec`, comments, and keys this slice does not interpret. `register` on an outdated entry does not change the path.

No write in these cases:

- `bim-it_revit` has `enabled = false`. The product does not re-enable it.
- `bim-it_revit` exists and its command file name is not `BimIt.Revit.Server.exe`.
- `bim-it_revit` has non-empty args, an env table, or an `environment_id` other than omitted or `local`.
- Another server id already launches `BimIt.Revit.Server.exe`. A second table is not added.
- The file is malformed, larger than the fixed ceiling, locked, or changed since it was read.
- The executable does not resolve, or the resolved file name is not `BimIt.Revit.Server.exe`.

Those cases use the manual fallback. The fallback shows the resolved path and the literal-string block. The person can also follow the desktop steps. chatgpt.com cannot launch the executable.

### Integrity

The editor understands comments, blank lines, standard tables with bare names, and single-line assignments. A dotted table header such as `[mcp_servers.bim-it_revit]` is the Codex form and is supported. A dotted assignment such as `a.b = 1` is not.

The editor rejects the file, writes nothing, and leaves the original bytes untouched when it finds any of these:

- a quoted key, in a table header or an assignment;
- a dotted assignment key;
- an inline table;
- a multiline basic or literal string;
- a duplicate table header or a duplicate key in one table;
- a nested table, including `[mcp_servers.bim-it_revit.env]`, a three-segment header such as `[mcp_servers.other.env]`, or an array of tables.

A ChatGPT config that contains quoted plugin tables or a nested server table is not auto-edited. The page reports that failure and the manual steps stay available.

The editor snapshots the file bytes and edits that snapshot. It does not replace the file when the edited bytes equal the snapshot.

Replacement of an existing file:

1. Open the destination with a read-only exclusive lock (`FileShare.None`). A sharing violation stops the operation. The detail is `file_locked`. No temporary file remains.
2. Read the bytes through that lock. If they exceed the fixed ceiling, stop with `too_large`. If they differ from the snapshot, stop with `concurrent_modification`. The destination is unchanged.
3. Write the new bytes to a temporary file in the same directory. The temporary name is not `config.toml`.
4. Release the lock and replace the destination with `File.Replace` and no backup file. On NTFS that replacement is atomic: a reader sees the previous file or the new file, not a partial write. A new file, when the destination does not yet exist, is created with `FileMode.CreateNew`, so an intervening create is not overwritten.
5. Read the destination again. Registered is reported only when those bytes are the intended file, or when the existing table already matched and nothing was written. If the read-back differs, the result is failed, not registered. The editor does not write the snapshot back over that result, because the other writer may be newer.

A locked file and a file that changed before the lock is taken are left untouched. Temporary files are removed. There is no backup named `config.toml`.

Remaining race: after the exclusive lock is released and before `File.Replace` runs, another process can write the destination and then be overwritten. Closing that window would require a transactional file system, which this replace does not have. The following read-back refuses to report registered unless the bytes match. It does not restore the loser of that race. Tests cover a held exclusive lock and a file that changes before the consistency read. They do not claim the remaining window is closed.

The connection state stays unknown. The page does not say ChatGPT or Codex is connected.

### Presentation

The P2A pane stays: dark DockablePane, BIM-IT logo, Assistant title, composer hidden while Settings is open, AI Providers unchanged, ChatGPT on the OpenAI mark, English `data-copy` keys, and paths broken only after slashes. Registration uses its own label and does not reuse the green Ready color.

## Consequences

- One explicit registration serves ChatGPT Desktop and Codex because they share the user file. The IDE extension shares that file and has no card in this slice.
- A trusted project config or a cloud allowlist can still hide or disable the server. This decision does not discover or edit that policy.
- The server implementation name, tool list, Bridge, approval, and the GitHub Copilot adapter are unchanged.
- The Addin gains a file editor. It does not gain a Codex, OpenAI, or Copilot package reference for this work.

## References

- [ADR-0012](ADR-0012-bim-it-product-family-and-specialized-mcp-services.md)
- [ADR-0013](ADR-0013-bim-it-assistant-local-architecture.md)
- [ADR-0014](ADR-0014-provider-neutral-assistant-agent-runtime.md)
- [ASSISTANT_CONNECTIVITY_AND_UX.md](../ASSISTANT_CONNECTIVITY_AND_UX.md)
- [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](../P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md)
- [P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md](../P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md)
- [Model Context Protocol](https://learn.chatgpt.com/docs/extend/mcp)
- [ChatGPT desktop app for Windows](https://learn.chatgpt.com/docs/windows/windows-app)
