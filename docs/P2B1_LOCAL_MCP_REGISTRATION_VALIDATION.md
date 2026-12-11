# P2B.1 local MCP registration — disposable Codex live check

- Date: 2026-12-10, America/Toronto
- Host: Revit 2026.5, build 26.5.10.38
- Build: Release `63115ac` on `cursor/p2b1-local-mcp-registration-2635`
- Client: Codex, MCP server `bim-it_revit`
- Home: a disposable `CODEX_HOME` only
- Result: registration and a representative read passed. The outdated-path step was skipped.

This record sits beside [P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md](P1_CHATGPT_ENTERPRISE_STDIO_VALIDATION.md). The procedure is [P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md](P2B1_LOCAL_MCP_CLIENT_REGISTRATION.md). This is not a merge pass.

## What the Product Owner confirmed

- MCP Clients started at Not registered. Add server moved it to Registered.
- A second register left no Add server button. The page did not report the client as connected.
- Codex showed `bim-it_revit` enabled, with 26 tools and about 7,000 tokens.
- Codex, using MCP `bim-it_revit`, returned:
  - active document `525413_E_EG_dave.otis_détaché`
  - Revit 2026 (build 26.5.10.38)
  - active view `{3D - DAVE.OTIS}` (3D view, ID 5628269)
  - selected element `GÉNÉRATRICE` (1 element), category Tableaux/Baies, family `Tt_EQE_Distribution_Divers`, type `GÉNÉRATRICE`
- Activity was about 9 seconds.

## What was not run

The outdated-path step was skipped because no second `BimIt.Revit.Server.exe` was available. Write, approval, and the rest of the tool list were not exercised. The 9 seconds and the token count are what Codex reported. They are not a BIM-IT benchmark.

## After the check

The Product Owner removed the user `CODEX_HOME` variable. Everyday MCP settings were not removed. The everyday Codex configuration was not the file under test.
