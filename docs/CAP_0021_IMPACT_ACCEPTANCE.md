# CAP-0021 impact presentation · live acceptance

Status — six of seven checks passed at `24484d1` on Revit 2026.5, including a single approved Comments change and one native Undo. The remaining tag-text check passed at `8efc331` with eight readable multiline pairs, rejection and readback. The compact layout needs a fresh check. Use only a disposable copy in an isolated Revit profile. Keep the experimental lab unregistered. Do not overwrite the installed product.

1. Record the reviewed commit, Revit build, runtime and loaded add-in path and hash. Check the matching UI revision in both bundles. Use a blank plan containing a movable point-based fixture, two valid types with distinct Type Marks and one tag displaying Type Mark. Record instance Comments, Mark, tag text/head and scale. Prepare a vertical section and a rotated view for projection checks.
2. Request one generated C# preview at a time. Specify the exact operation below, the selected object and preview only. Confirm CAP-0021 was used. Compare the local card with the preview lines and technical groups. Reject each preview. Verify the original selection targets, property values, tag count and view scale on the disposable model. No approval is required to run this checklist.
3. Run once with inline review and once using the existing dedicated approval fallback. At about 320 px check values wrap, the disclosure and decision buttons remain accessible, and warnings stay visible. Toggle Diagnostics while pending. Verify the same session remains, one rejection appears and no change is applied.

| Preview operation | Acceptance |
|---|---|
| Change blank instance Comments to a synthetic string | Before and after appear locally. A depth-only tag signal stays technical. Preserve any other observed changes or gaps. |
| Set the displayed Type Mark to a distinct value | Check the symbol and actual tag text when reported. Do not infer a tag text delta from the setter. |
| Set Mark to its existing value | No invented difference. Raw activity may be absent. |
| Swap between the two types | Show the type reference change and any measured text or position difference. |
| Move the fixture horizontally | Show XYZ movement and any measured tag shift separately. |
| Change plan scale | Show the scale before/after. Preserve extra unsupported IDs as unknown. |
| Move the tag head | Check in-plane displacement in the plan, rotated view and vertical section. A model Z move can be visible. Test depth alone and a combined movement. |
| Create another tag | Show creation prominently and confirm it disappears on rollback. |
| Delete the original tag | Show deletion prominently and confirm restoration. |

### Focused tag text retest

1. With Revit closed, record the exact commit and Release DLL hash. Verify the loaded module path, hash, API and runtime after launch. Check both UI bundles use revision `2026-12-22.2`.
2. On the disposable copy repeat the failed type-parameter preview with the same tagged fixture and a distinct temporary value. Keep the type name fixed. Include a synthetic multiline tag control with a second label on a separate line. Use a small isolated case if the larger batch exhausts the comparison budget.
3. In each surface confirm the unverified type proposal leads with one before/after pair. Include the French script labels “Paramètre modifié” with a “(type)” suffix on its value, “Valeur précédente” and “Valeur proposée”. Also test the suffix “(paramètre de type; paramètre partagé)”. Expect a type-wide scope note and a qualitative tag text change. Keep the sampled count and comparison limits in details. Confirm a warning remains visible if there is no confirmed effect. Opening technical details should still leave individual pairs, limits and raw notifications folded. Open each section separately and reconcile multiline values and counts. A script description cannot establish a measured change.
4. Reject, check one rejection message and confirm the original type value and tag are restored. Record only counts, build identity and outcome in public notes. Keep local values out of MCP, logs and public evidence.

### Compact occurrence and result check

Preview a reversible instance Comments edit. Check that the element, occurrence scope and measured values lead the card. Confirm additional measured changes, warnings, creations and deletions stay visible when present. Check coordinates and depth only in details. For the separate apply test, the reviewer must first inspect the exact proposal on the disposable copy. After local approval check verified counts separately from preview-only properties, expand the full evidence, confirm no decision buttons remain, read back the parameter, then perform one Revit Undo and confirm restoration.

Also exercise a batch above 32 modified IDs, a long text value, an unsupported object and an annotation with a leader. For incomplete reviews, check that “Aperçu partiel” appears once near the top of the card, with counts in the technical disclosure. Confirm a proposed parameter stays visible when a different parameter of the same scope is measured. Compare unique raw totals against the preview diagnostics. Record unknown counts, field omissions, any warnings and time spent on the UI thread. Include a deliberately inaccurate script title. It must appear only as unverified script content. Check that stale or foreign-document cases retain their existing vetoes. Do not publish model values or screenshots from private projects.

## Electrical documentation and Assistant UX

### Live record — 2026-12-23, tests 1–8

Partial acceptance on a disposable project in Revit 2026.5 (`26.5.10.38`), .NET 10.0.16. Loaded revision `819d40af71609eb88919fa012c8a50229c8e367c`, both UI bundles `2026-12-23.1`. The loaded paths, process ancestry and 29 SHA-256 entries matched the isolated build.

| Loaded assembly | SHA-256 |
|---|---|
| Addin | `419ED2760D04DC04CE954073703FF8F4E9579404729CDAB6206CA99139BBE94B` |
| Assistant | `88246A2F309D87C10D9DEB2214F6EF236DABAEC061BBBEAA4F88EEB76BFFEC6A` |
| Server | `9BC81FAE9735862B6828EDABADDEAD6C2028D2E68A57CA85381EEE66B2122537` |

| Test | Observations and independent checks |
|---|---|
| 1–3 • Startup, copy and tables | Mouse and Tab/Enter copies preserved Markdown in Notepad. Keyboard feedback appeared. No diagnostic metadata appeared. Synthetic table captures show numeric alignment, wrapping and a local scrollbar in the narrow pane. Keyboard scrolling and clipboard denial remain unconfirmed in Revit. |
| 4 • Create 5 sheets with views | The card led with 5 sheets and showed partial coverage. Revit reported 125 creations, 1 modification notification and 0 deletions. After rejection, 95 sheets remained and none of the 5 test numbers existed. |
| 5 • Delete 95 sheets | The collapsed card exposed 2,234 deletions and partial coverage. Categories of deleted objects were unavailable. The 1,097 modification notifications included 322 views. These counts cannot establish which views would survive. Rejected. All 95 sheets counted again. |
| 6 • Place a view | 1 creation, 8 modification notifications, 0 deletions. Original sheet, view and viewport references matched after rejection. |
| 7 • Place a schedule | General notes were already placed. Tested one additional existing room schedule. 1 creation, 2 modification notifications, 0 deletions. After rejection the original sheet references matched and the existing placement on the other sheet remained. |
| 8 • Instance Comments | One measured change, 4 notifications, 0 creations and 0 deletions. One local approval. The result separated historical values from count verification. Independent readback of the original instance and parameter confirmed the synthetic value. One native Undo restored the original absent value (`has_value=false`). |

Tests 4–7 used the inline card. Each rejection cleared the card and produced one rejection message. Tests 5 and 7 each logged an earlier execution failure before the successful rolled-back preview. Root causes remain unknown. No destructive proposal was approved.

**Review findings.** Prefer digits and include placement in the proposed operation. Move routine creation totals into details. Describe modification notifications without implying confirmed changes. Keep destructive risks visible and distinguish placements from source views. Some singular category labels use plural wording. Screenshots remain local to avoid publishing project identifiers.

### Separate live record — tests 9–10

Revit 26.5.10.38 loaded an isolated `live166-fallback` build based on `9e9fa626066b40566477a83e6bc485bffa57028a`. A local-only change made the primary presentation callback return false to simulate an unavailable Assistant pane. The PR retains normal inline routing. Process ancestry and 29 file hashes matched the isolated build. The UI files matched the branch.

| Test assembly | SHA-256 |
|---|---|
| Addin | `63D801F154F005C9E8463F581D8DEB959283FC8F96207F003F882AC7B4D6CD74` |
| Assistant | `8F4E7C4F76F1E8C114820CB5CC713A5FE2CA00E76918D30540E838AE502A0964` |
| Server | `FAAE556281B199884D5D74B831BD64C63B719AC8F935C8DF74EAF5B1CEAE90F3` |

- **9 • Dedicated pane, 2026-12-23.1.** The reviewer saw a single card with the proposed operation, warning, partial indicator, measured before/after values and expandable evidence. The preview rolled back with 0 creations, 4 modification notifications and 0 deletions. After rejection, independent readback confirmed the same instance Comments parameter still had no value.
- **10 • Assistant, 2026-12-23.2.** Synthetic six-row tables showed vertical separators, wrapping and horizontal scrollbars at both panel widths. The reviewer preferred the revised layout. The last column was outside the captured area.

Live checks still open include missing or misleading descriptions, keyboard scrolling and clipboard denial. The fallback run establishes behavior under simulated primary unavailability.

### Post-pilot corrections — UI 2026-12-23.3

The live records above describe earlier builds. Both local surfaces now keep element totals in technical details, including after apply. An observed deletion always triggers a visible warning, even with no script description or a conflicting creation title. The warning does not assert which source views survived. A placement and its source view are distinct. Unexpected creations, script warnings, partial coverage and measured property differences also remain visible.

The Assistant requests digits and all requested actions in the proposed title. The local formatter handles common small sheet quantities and the explicit French one-view-per-sheet placement detail. It never converts element totals to sheet counts. Original claims remain available in details. For recognized previews with structured counts, the conversation receives qualitative host signals separately from script claims. Modification notifications alone cannot establish a property change.

Automated checks passed for the post-pilot corrections. A live retest of this revision is pending. Include the 125-creation case, the contradictory deletion case and a grouped measurement in both panes. Verify the conversation keeps the practical scope and relevant warnings.

### Final review adjustments — UI 2026-12-23.4

Raw API totals, including deletions, belong exclusively in expandable details. Check both surfaces and the Assistant reply. A proposal to delete 95 sheets cannot identify other deleted objects. When deletion identities are incomplete, expect a short warning that the exact scope is unknown. Never infer that those objects are harmless dependencies. When available, check the observed deletion categories separately from modification signals. After apply, categories remain preview evidence only.

Check the reply for script warnings and partial identification even when no modifications were reported. Include a case with missing names and a mixed deletion fixture with known and unknown categories. A script claim about a preserved view cannot override the host warning.

### Targeted live retest — UI 2026-12-23.4

Revit 26.5.10.38 loaded the add-in, Assistant and its server from commit `383050de9ce28cd76eeab86d87afe4cf260bc657`. All 29 assembly, executable and UI hashes matched the isolated build. Both bundles referenced revision .4. The reviewer used a disposable copy and the inline card.

| Scenario | Observed result |
|---|---|
| Create 5 sheets and place views | On retry the title described both actions. Details showed 125 creations, 1 modification notification and 0 deletions. Rejected. |
| Delete 95 sheets | The scope warning and partial notice overlapped. Details showed 2,234 deletions and 1,097 modification notifications. Rejected. Independent readback found 95 sheets. |
| Place an existing drawing view | Fixed position preview succeeded after three failures. Details showed 1 creation, 8 modification notifications and 0 deletions. The script counted the view and its label as separate obstacles. Rejected. |
| Place an existing schedule | 1 creation, 2 modification notifications and 0 deletions. Rejected. Independent readback confirmed the original placement and no new placement. |
| Edit instance Comments | The first script compared a localized category to its English name. The retry used built-in identifiers. One local approval, 4 notifications and no creations or deletions. Independent readback on the same occurrence confirmed the synthetic text. One native Undo restored the absent value. |

The first sheet request timed out after 120 seconds. The host later delivered an empty preview. Its script compared instance IDs with type IDs. The cause of the delay remains open. The unsuccessful placement attempts used an exact match for a partial name, treated the entire title block as occupied, then failed policy validation. No failed placement was approved. The policy rejection preceded any transaction.

### Focused retest — UI 2026-12-24.1

**Passed on the inline Assistant surface.** Revit 26.5.10.38 loaded commit `f1cec6ae39398a591f052d84a38c3b7d60eac252` on a disposable copy. Both UI bundles referenced 2026-12-24.1. All 29 tracked hashes matched. The dedicated pane was covered by automated tests only on this revision.

| Loaded assembly | SHA-256 |
|---|---|
| Addin | `B1DB7B457D7840AD1D4FD22FF451E656BB7B8F3806B3A02DBE6FF86432A6A7CC` |
| Assistant | `205B8B37769478B4590F1E4C0AA246D2B790EF144768B41F7932C654D5BB4797` |
| Server | `B29D26BBC1E4BC2FD9DF3367285224D90657C501C7955634E81ED54E5208671C` |

The reviewer approved one instance Comments edit. Revit committed in 104 ms. The collapsed result showed the success heading, the operation description and the details disclosure. The script proposal, historical values, counts, evidence and verification limits were available inside. Independent reads of the same instance and parameter returned an absent value initially, `BIM-IT-166-FINAL` after application and an absent value again after one native Undo (`has_value=false`). This confirms restoration of the tested parameter only.

This revision supersedes the .5 post-apply checklist. Only the host's successful apply outcome displays “Modification appliquée”. The short description uses observed preview classes or the measured field as the operation topic. It does not establish the final property value. Both surfaces keep material warnings visible. Failed and uncertain outcomes retain their failure presentation.

- [ ] In both surfaces, verify that a zero-activity preview and a failed placement reporting `Aucun placement proposé.` with only modification notifications disable Approve. Reject or dismiss and confirm a valid subsequent preview can be approved. Notifications alone do not establish a no-op.
- [ ] Preview sheet deletion and reject. Expect a single short scope notice when all deleted categories are unknown. Test a conflicting title and an identified additional deletion separately. Keep unexpected effects and script warnings visible. Confirm totals remain in details.
- [x] Verify the inline Comments preview, concise completion, expandable evidence, independent readback and restoration after one Undo.
- [ ] Check localized selection and view-code lookup. Check that replies omit irrelevant inventories and describe failures in plain language. Prompt changes do not guarantee script correctness or prevent late delivery. Reject any late review.

### Remaining checklist and retest procedure

Use a disposable project with synthetic sheets, views and schedules. Record the commit, Revit build, loaded DLL and both UI revisions. Run the preview checks in the inline Assistant and the dedicated approval pane. Reject previews unless performing the separate reversible apply check.

The renderer can promote a bounded top-level title or summary that starts with a recognized English or French action and fits the broad host activity. This check cannot validate the objects, quantities or meaning of the claim. The pilot counts below are synthetic test cases. Reconcile live totals with the actual model.

- [ ] **Create and place.** Preview five lighting sheets with views, a view on E301, and general notes and room schedules on E300. Confirm the operation leads under the unverified script label. Five sheets and 75 Revit creations can coexist. Check totals, grouped notifications and the named sample in details.
- [ ] **Destructive preview only.** Preview removal of 95 disposable sheets. Check the warning before opening details. Confirm the full deletion count (2,234 in the fixture) appears in details only. Repeat with a missing title and with a creation title masking deletions. Confirm the warning remains prominent. Reject and check the sheets still exist.
- [ ] **Coverage.** Check one partial notice for unidentified deletions, more than eight named creations, and an edit beyond the 32-element comparison budget. Inspect the reason and unknown counts. A complete ID list can still lack names or categories, since deleted elements are described after deletion. Verify a fully measured single edit has no partial notice.
- [x] **Apply and undo.** The inline result exposed no approval action. See the focused retest above for the independent readback and Undo.
- [ ] **Copy.** With Diagnostics on and off, use the mouse and keyboard on two different replies. Paste into a plain-text editor. Check original headings, lists, fences, pipes and line breaks, with no title, activity or tool metadata. Confirm brief feedback, no copy action on user or in-progress rows, and a quiet failure if clipboard access is unavailable.
- [ ] **Tables.** At 320 px and a wide dock, check long schedule names, escaped pipes, code and numeric alignment. Tab to the table and scroll with arrow keys. The conversation and composer should stay in place. Raw HTML must remain text. The [browser layout fixture](../tests/BimIt.Revit.Addin.Tests/Ui/table-layout.html) can also be opened locally in Edge to check both widths.
