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

Pending live validation. Use a disposable project with synthetic sheets, views and schedules. Record the commit, Revit build, loaded DLL and both UI revisions (`2026-12-23.1` on reviewed build `819d40a`). Retest table dividers separately on Assistant `2026-12-23.2` with the approval pane still at `2026-12-23.1`. Run the preview checks in the inline Assistant and the dedicated approval pane. Reject previews unless performing the separate reversible apply check.

The renderer can promote a bounded top-level title or summary that starts with a recognized English or French action and fits the broad host activity. This check cannot validate the objects, quantities or meaning of the claim. The pilot counts below are synthetic test cases. Reconcile live totals with the actual model.

- [ ] **Create and place.** Preview five lighting sheets with views, a view on E301, and general notes and room schedules on E300. Confirm the operation leads under the unverified script label. Five sheets and 75 Revit creations can coexist. Check totals, grouped notifications and the named sample in details.
- [ ] **Destructive preview only.** Preview removal of 95 disposable sheets. Check the full deletion count (2,234 in the fixture) and warnings before opening details. Repeat with a missing title and with a creation title masking deletions. Confirm deletions remain prominent. Reject and check the sheets still exist.
- [ ] **Coverage.** Check one partial notice for unidentified deletions, more than eight named creations, and an edit beyond the 32-element comparison budget. Inspect the reason and unknown counts. A complete ID list can still lack names or categories, since deleted elements are described after deletion. Verify a fully measured single edit has no partial notice.
- [ ] **Apply and undo.** Inspect one reversible Comments edit, then approve locally. Confirm the result separates the proposed operation, historical values and verified creation/deletion counts. Check observed modification notifications and limits in details. Read back the actual value and undo once. Confirm the result cannot approve again.
- [ ] **Copy.** With Diagnostics on and off, use the mouse and keyboard on two different replies. Paste into a plain-text editor. Check original headings, lists, fences, pipes and line breaks, with no title, activity or tool metadata. Confirm brief feedback, no copy action on user or in-progress rows, and a quiet failure if clipboard access is unavailable.
- [ ] **Tables.** At 320 px and a wide dock, check long schedule names, escaped pipes, code and numeric alignment. Tab to the table and scroll with arrow keys. The conversation and composer should stay in place. Raw HTML must remain text. The [browser layout fixture](../tests/BimIt.Revit.Addin.Tests/Ui/table-layout.html) can also be opened locally in Edge to check both widths.
