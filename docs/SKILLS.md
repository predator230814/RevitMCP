# BIM-IT Skills

Decision record: [ADR-0022](adr/ADR-0022-agent-skills-and-knowledge-architecture.md).

## Tools, Skills, and Standard Packs

| | What it is | Example |
|---|---|---|
| **Tool** | An executable capability with a schema, served by BIM-IT Revit MCP. Tools read Revit or run a controlled write. | `revit_read_spatial_rooms` |
| **Skill** | A folder of instructions that tells an agent how to do a task with existing tools. Guidance only. | `revit-model-query` |
| **Standard Pack** | Versioned firm or project knowledge: role mappings, preferred family types, mounting heights, symbols. Not implemented yet. | a future firm electrical pack |

Rule: if a workflow can be written as a Skill over generic tools, write a Skill. Do not add a specialised Revit tool for it.

When a required read-only fact is not expressible by current primitives or by composing them, evaluate `revit_run_csharp_query` under [ADR-0028](adr/ADR-0028-bounded-generated-csharp-read-executor.md) and [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md). Use it only when that fact is needed and the query fits that policy. A result kept in a firm Skill is `observed`, with provenance. Capture does not make it `candidate` or `approved`, and it does not create a capability. A compiled read operation is a later promotion that needs an explicit [ADR-0027](adr/ADR-0027-layered-revit-capability-admission.md) item 4 reason. `project.user_worksets` v1 remains supported and is not the pattern for the next inventory.

When a required host-document mutation is not expressible by an existing controlled-write primitive or Skill composition, evaluate `revit_preview_csharp_write` under [ADR-0029](adr/ADR-0029-controlled-generated-csharp-write-executor.md) and [CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md). Prefer one self-contained generated program over many discovery reads. Do not add a business-specific compiled write capability for that request by default. CAP-0020 remains read-only and is not a write path. Approval stays Revit-local; the Assistant must not call apply.

## Folder format

```
my-skill/
├── SKILL.md
└── references/          optional companion files
    └── rules.md
```

`SKILL.md` begins with YAML front matter:

```
---
name: my-skill
description: Use when the user wants to … (what it does and when to use it)
---

# Instructions in Markdown
```

- `name`: 1 to 64 lowercase letters, digits, and single hyphens. It must equal the folder name.
- `description`: 1 to 1024 characters. The agent decides from this line whether to load the Skill, so say what it does and when to use it.
- Other portable fields such as `license` or `metadata` are allowed and ignored.

This is the open Agent Skills format. The same folder works in Claude Code and other Skill-aware agents.

## Sources

| Badge | Where | Notes |
|---|---|---|
| BUILT-IN | Beside `BimIt.Revit.Assistant.exe`, from [`skills/built-in/`](../skills/built-in) | Read-only. Updated with BIM-IT releases. |
| CUSTOM | `%APPDATA%\BIM-IT\skills\custom\` | One folder per Skill. Import, edit, or delete in Explorer. |
| EXTERNAL | Linked libraries or individual Skill folders | Libraries follow direct child Skills. Individual links follow exactly one Skill. Up to 8 linked locations in total. |

Settings and disabled Skills are stored in `%APPDATA%\BIM-IT\skills\settings.json`.

Built-in Skills:

- `revit-model-query`: how to inspect, find, and compare model data with the generic read tools.
- `revit-safe-write`: the controlled-write sequence. Chat approval is not Revit approval.

## Status

| Status | Meaning |
|---|---|
| ready | Valid and enabled. The Assistant lists it. |
| disabled | Valid, turned off in Settings. |
| invalid | Fails a rule below. The diagnostic says which. |
| conflict | Another enabled Skill has the same name. Neither is used until one is disabled or removed. No source wins automatically. |
| unavailable | The Skill or its folder cannot be read right now. |

## Inspecting Skills in Settings

Open **Settings → Skills** to search across all sources by readable name, canonical name, description or source label. Filter by status. **Available** means the Assistant can use the Skill. Switch a Skill on or off without changing its files. **Advanced · Manage sources** shows the linked locations, their health, **Unlink**, and **Open local folder**. Unlinking leaves files in place.

Choose **Resolve** to compare all enabled copies with the same canonical name, even when a search hides some of them. Select a copy to inspect its files. **Keep this** disables all other conflicting copies in one settings change. All choice buttons lock as soon as you submit. If a choice is rejected or any copy changes, select **Resolve** again to review the current group. Reloading or inspecting a file cannot renew a rejected choice. There is no default winner.

Select a Skill, then choose `SKILL.md` or a companion file under **Files**. Disabled and conflicting copies remain inspectable. The read-only preview marks shortened content. **Details** shows the canonical name and package SHA-256. Reload preserves filters and selection. If the package changed or a file disappeared, choose a file again.

During the current Settings session, a refresh compares package versions with the last successful catalog. **New** and **Updated** mark additions and changed packages, including companion edits. A **Removed** notice means an entry disappeared from a readable source. An unavailable source keeps its previous comparison baseline until it returns. A missing individually linked folder remains configured and unavailable until restored or unlinked. There is no persistent change history.

Settings sends the Skill key, package SHA-256 and zero-based file position in the registry's ordinal list. Display names can be shortened or normalized. The registry checks the version again against the validated package before returning text. This read-only inspection does not count as a chat Skill read.

## Trust and limits

Skills are guidance. They never grant Revit write or approval authority, and BIM-IT never runs Skill files. A Skill may show code as Markdown text.

- Allowed files: `.md`, `.txt`, `.yaml`, `.yml`, `.json`, `.csv`. Any other file makes the Skill invalid.
- Hidden dot files and folders are ignored and never imported.
- Rejected: symbolic links and junctions, paths outside the Skill folder, unreadable files, non-UTF-8 text.
- Each Skill can contain up to **128 files** including `SKILL.md` and up to 127 companions. The registry rejects the entire Skill if it finds a 129th file.
- `SKILL.md` ≤ 128 KiB, whole Skill ≤ 1 MiB, ≤ 4 folder levels, ≤ 256 directory entries scanned, name ≤ 64 characters.
- OneDrive and SharePoint placeholder files are allowed.
- Paths are never sent to the model or shown in the Assistant page.

## How the Assistant uses Skills

1. At the start of each turn BIM-IT reloads Skills.
2. The model sees each ready Skill's name, description, and badge. Not its content.
3. When a task matches, the model calls `bimit_read_skill` with the Skill name, and optionally a companion file such as `references/rules.md`.
4. BIM-IT revalidates the folder and returns the text, the source, and the hash.
5. The model follows the Skill with the normal BIM-IT tools. Your explicit instructions in chat still win.

`bimit_read_skill` is an Assistant capability, not a Revit MCP tool. It reads only validated files inside one ready Skill.

## Add Skills

Choose **Settings → Skills → Add Skills** and select a mode before opening the native folder picker.

| Mode | Folder containing SKILL.md | Library of direct child Skills |
|---|---|---|
| Link Skills | Follow only this Skill, never its siblings. | Preview all direct Skills. Confirming links the library, including future additions. |
| Import a local copy | Confirm one independent copy. | Select exactly one valid Skill and confirm. |

Linking never copies files. Imported copies do not sync. Import stages the validated bytes under the canonical name and refuses to overwrite an existing copy. Built-in Skills update with BIM-IT releases. Linked changes appear on Reload or at the next turn.

A preview reports conflicts and validation problems. Empty or ambiguous folders, including packages containing nested Skills, need correction or a different selection. A library with invalid entries cannot be linked through the preview. Choose a valid individual folder instead. Cancel to leave settings and files untouched. A new preview replaces the old one. Confirmation expires after five minutes and rechecks the selection before any change.

## Compatibility

Settings remain version 1. Existing `external_sources` entries stay libraries, even when the root later contains a manifest. Existing source IDs and `disabled` keys retain their meanings. The additive `external_skills` list holds exact folder links. Both collections share the eight-location limit. No migration is required.

Older releases ignore individual links and can discard them when saving settings. Back up settings before downgrading. Re-link individual folders after upgrading if necessary. Install the Assistant and add-in together. Older builds cannot process the preview and confirmation messages.

Builds with the previous 32-file limit may reject larger packages or their Settings messages. The [Skills Manager validation record](SKILLS_MANAGER_VALIDATION.md) describes that earlier release.

## Revit smoke test for 128 files

Use a disposable profile and a valid `capacity-check` Skill containing `SKILL.md` and `ref-001.txt` through `ref-127.txt`. In **Settings → Skills**, link that folder and open the available Skill. Select the last file, `ref-127.txt`, and verify that its preview reads `Reference 127`.

## Using the same Skills from another agent

The folders are portable. To use `revit-model-query` from Claude Code against BIM-IT Revit MCP, copy the folder to `.claude/skills/revit-model-query/` in the working folder (or to `~/.claude/skills/`), and add `BimIt.Revit.Server.exe` as a stdio MCP server. See [BIM_IT_SKILLS_CLAUDE_CODE_VALIDATION.md](BIM_IT_SKILLS_CLAUDE_CODE_VALIDATION.md).

## Knowledge governance: observed, candidate, approved

Company and project knowledge is discovered from evidence and approved by people. A representative Revit model is an observation source, not an authority.

| State | Meaning |
|---|---|
| `observed` | Directly evidenced in one or more identified model states. |
| `candidate` | Interpreted as a possible firm or project rule and awaiting BIM review. |
| `approved` | Explicitly confirmed by an authorized BIM or domain lead. |

Rules:

- Frequency in a model does not make something approved.
- A naming prefix does not imply approval.
- Benchmark models can contain legacy, error, or exception content.
- Approval and modification are a human BIM responsibility.
- Provenance stays human-readable: which model state, which query, when, and who reviewed.
- Skills guide reasoning. They never grant write authority. Writes follow the controlled-write policy ([ADR-0008](adr/ADR-0008-controlled-write-safety-model.md)).
- Standard Pack and company knowledge belong to the firm or project, not to the compiled Revit Addin.

Firm standards should normally live in an EXTERNAL Skill source (a Git, SharePoint, or OneDrive-synced folder), not as a BIM-IT built-in Skill. Built-in Skills teach generic BIM-IT and Revit workflows. Company-specific standards stay firm-owned. The first capture plan is [ELECTRICAL_STANDARDS_SKILL_V0_1.md](ELECTRICAL_STANDARDS_SKILL_V0_1.md).

## Future: MCP Skills extension

The registry is independent of the Assistant. A later adapter can publish the same Skills through the MCP `io.modelcontextprotocol/skills` extension, so any MCP client can discover them from BIM-IT. That is not implemented yet. As of 2026-11-07 SEP-2640 is Final, the extension is Beta, and the official C# SDK has an experimental Skills package. No adapter is authorized. See [TECH_WATCH.md](TECH_WATCH.md).
