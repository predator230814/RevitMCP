# Production planner 15.2 · Read-only pilot

Attach [pilot.xlsx](pilot.xlsx) or the equivalent [pilot.csv](pilot.csv) in the existing Assistant. Choose **Plan sheets** or send `/plan`, then **Open Workspace**. Select a table row to see its sheet. The inspector shows the file, worksheet or CSV, source row, matches, opaque references and available view configuration. Table selection stays local. Drag a rectangle, use **Set position** or send `Move R4 20 mm right` to revise only the draft.

![Standalone Workspace with a synthetic project snapshot and the duplicate name highlighted on both rows](production-pilot.png)

This standalone Edge capture uses simulated project references. The UI check exercised selection, a typed position change, sheet-local overlap warnings and reopening. A separate Assistant harness ran the workbook against an already open detached Revit 2026.5 project through the existing Server. It checked all six inventory kinds, both duplicate rows and a draft revision. An in-memory variant matched all six kinds by identity. Neither check covers the integrated Revit window.

## Input contract

One row describes one view on a sheet. Repeat the sheet number, sheet name and title block consistently. Use these seven headers in order on row 1.

| Column | Meaning |
| --- | --- |
| SheetNumber | Required text. Keep leading zeroes. This groups the preview and identifies a project sheet. |
| SheetName | Required. Different names for the same number flag the whole group. |
| ViewName | Required. Repeated names flag all affected rows, even on different sheets. Reusable legends and schedules need a later policy. |
| Level | Optional existing level name. |
| ViewTemplate | Optional existing view template name. |
| TitleBlock | Optional type name or `Family / Type` for disambiguation. |
| ScopeBox | Optional existing scope box name. |

Use a single visible XLSX worksheet with literal text cells, explicit cell addresses and visible rows. No merged cells, numbers formatted as identifiers, formulas or extra tabs. CSV is UTF-8 with commas, doubled quotes inside quoted fields and one physical line per record. Blank lines preserve subsequent row numbers. A value may contain up to 120 characters after trimming. The pilot accepts up to 12 data rows and 6 views per sheet. An invalid record, a truncated attachment or an exceeded bound rejects the batch. A successful `/plan` replaces the draft with a fresh snapshot at revision 1. Replacing or removing its source clears the batch.

Matching uses trimmed ordinal case-insensitive equality within each kind. One match binds the Revit reference. An absent sheet number or view name is proposed. Ambiguous matches, conflicts and unmatched requested dependencies stay unresolved. Empty optional cells make no request. A match establishes identity only. It makes no assertion about compatibility, placeability, assignment or compliance with a firm standard.

## Inventory and evidence

The Assistant uses the hosting instance, checks the active project before and after collection and verifies the context of each paged read. It requires complete traversals, consistent counts and unique references. Each collection is bounded to 100 pages and 10,000 items. The draft projection is limited to 64,000 serialized bytes. There is no model transaction or lock. Re-run `/plan` after switching documents or changing the model.

| Existing read | Evidence and limits |
| --- | --- |
| `revit_get_context` | Active project and document identity. The result is a snapshot, with no subscription to changes. |
| `revit_read` with `revit_api.element_properties` v1 | ViewSheet number and name, Level name, View name, template flag, type, scale and detail level. Sheets are excluded from view candidates. Mixed-view crop and discipline getters can fail. No current template, scope or level assignment, view range or dependent-view relationship is inferred. |
| `revit_query_family_types` | All host `OST_TitleBlocks` symbols including unplaced types. No sheet instance, dimensions, printable area or parameter mapping inferred. |
| `revit_run_csharp_query` | A fixed bounded read of `OST_VolumeOfInterest` names and references. Scope boxes lack a dedicated concrete class for the property read. Category display names are localized. No spreadsheet input enters the query. If the local opt-in is off or the query returns an error, scope inventory is unavailable and requested boxes remain unresolved. |

**Geometry is entirely estimated.** A1 paper and the grid of draft rectangles are assumptions in paper millimetres from the upper left. Overlap checks cover only these rectangles on the selected sheet. No measured sheet outline, title block, view extent, crop, viewport position or label clearance is available in this slice.

## One short live smoke test · pending

1. With matching Assistant and Add-in builds in an authorized scratch project, attach the pilot. For a guaranteed existing match, use a private copy and replace C2 and D2 with a unique existing plan name and its level. Keep C3 and C5 identical. Choose **Plan sheets** and **Open Workspace**.
2. Compare the inventory and R2 view reference, scale and level match with the project. Expect four rows, two sheet previews, one duplicate name flagged on R3 and R5, and clearly marked estimated geometry. Check any other unresolved dependencies against the scratch file.
3. Select R4, send `Move R4 20 mm right` once and verify X changes from 40 to 60 mm at r2. R2 stays at 40. Close and reopen the card. Check the same conversation and revision, no approval prompt and no Revit changes. Remove the attachment and check the batch disappears.

Keep project names, screenshots and inventory private. The automated tests exercise the same fixture with synthetic identities. The [batch roadmap](../D1_1_GENERAL_BIM_STANDARDS_ROADMAP.md#batch-production) covers the deferred stages.
