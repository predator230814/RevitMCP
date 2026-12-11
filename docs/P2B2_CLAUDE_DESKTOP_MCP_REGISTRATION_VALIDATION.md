# P2B.2 Claude Desktop MCP registration — live check

- Date: 2026-12-11, America/Toronto
- Host: Revit 2026.5, build 26.5.10.38
- Client: Claude Desktop, MCP server `bim-it_revit`
- Claude Desktop: updated to 19.9903.1 during the check
- Passing server: Release `acf548b` on `cursor/p2b2-claude-desktop-mcp-adr-d9be`
- Result: Chat and a local Code session passed after the schema fix. This is not a merge pass.

This record sits beside [P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md](P2B1_LOCAL_MCP_REGISTRATION_VALIDATION.md). The procedure is [P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md](P2B2_CLAUDE_DESKTOP_MCP_REGISTRATION.md).

## Before the schema fix

Revit showed Claude Desktop as Registered before the schema fix. Claude Desktop updated to 19.9903.1 during the check. The local Code client discarded `tools/list` because `revit_preview_parameter_updates` declared a bare `oneOf` at the root of `outputSchema` and did not include `"type": "object"`. The first Claude attempt then used pyrevit on the same Revit session. pyrevit was not unregistered.

`acf548b` adds `"type": "object"` beside that root `oneOf`. The returned preview payloads stay the same. CI on `acf548b` was green, 5 checks. Dave fully quit Claude Desktop before the retry. BIM-IT did not close it.

## Local Code, about 12:54 PM

After the fix, the local Code session called `bim-it_revit` `revit_get_context` and `revit_get_selection`. An earlier call in that session still saw the drafting view `SYNCHRONISATION` and an empty selection. The later read returned:

- active document `525413_E_EG_dave.otis_détaché`, a workshared detached project, not in the cloud, not read-only, modified
- Revit 2026, build 26.5.10.38
- active view `{3D - dave.otis}`, ThreeD, element id 5621685
- one selected element, opaque reference `0b5ff5db-3993-477f-b6f6-63a92ea1ddb5-004f5b96`

## Chat, about 12:57 PM

Chat called `bim-it_revit` `revit_get_context`, `revit_get_selection`, and `revit_get_elements`. The document and the Revit build were the same. The active view was `{3D - dave.otis}`, element id 5621685. One element was selected: category Luminaires, family `Tt_LUM_Rectangle_Mural(P)`, type `L21 (EXTÉRIEUR DESSUS PORTES)`, level null.

## What was not run

The outdated-path step was not run. The Add server visual alignment was not separately captured this round. Write, approval, and the rest of the tool list were not exercised. The everyday Codex configuration was not modified.
