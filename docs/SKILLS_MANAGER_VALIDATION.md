# Skills Manager · live Revit validation

**Functional checks passed · Revit 2026.5 · PR #167.** The Product Owner operated Revit with a scratch model, a disposable Skills profile and synthetic packages. Tests 1 through 6A passed on `6f24585`. Test 6B failed on that build and passed on `1a38932`, which also passed the remaining checks through test 9. The original failure and the limits of the investigation are recorded below.

### Preflight

- Installed Revit executable version 26.5.10.38. Release builds of the add-in, Assistant and Server completed with zero warnings and errors at commit `6f24585`.
- Verified matching build identifiers for the add-in, Assistant, Skills, Server and both IPC assemblies. Checked byte equality of both IPC assemblies and the deployed Assistant HTML, CSS and JavaScript against source.
- Verified the development manifest targets the test add-in. Isolated the original Skills profile before startup. Verified two valid test library layouts with two and one manifests respectively. The separate limit test has one manifest and 32 companions.
- Revit 2026.5 loaded the matched add-in from the validation deployment. The running module reports commit `6f24585`.
- Verified the running Assistant executable against the deployment. The loaded Assistant, IPC and Skills modules each report commit `6f24585`. The disposable profile had no saved settings or local copies at first launch.

### Live observations at `6f24585`

- **Test 1 · PASS — Initial catalog.** The Product Owner confirmed the docked pane and supplied a screenshot. The list showed exactly Revit Model Query and Revit Safe Write, both On and Available, with a total of two available Skills. Search, the status filter, Reload, Add Skills and the collapsed Advanced section were visible.
- **Test 2 · PASS — Search, filters and persistence.** The Product Owner verified readable and canonical searches, the availability count, the Disabled filter, reload, reopening Settings and both pane widths. The disposable version 1 settings contained exactly one disabled key, `built-in/revit-safe-write`, with no linked sources or local copies.
- **Test 3A · PASS — Single-folder preview and cancellation.** The preview showed only Room Review. Cancel left both built-in Skills listed, with one available. Both manifests and the companion matched their pre-test hashes. No link, local copy or staging entry was created. The Product Owner confirmed manually re-enabling Revit Safe Write. This accounted for the only settings change. Reload showed two available Skills, consistent with the empty disabled list.
- **Test 3B · PASS — Individual link.** The Product Owner confirmed three available Skills after reload, Room Review marked Linked, Level Check absent and one individual link in Advanced. Version 1 settings contained exactly the selected Room Review folder in `external_skills`, with no library links or disabled keys. Both manifests and the companion were unchanged. The local folder contained no copies or staging entries.
- **Test 3C · PASS — Unlink.** After Unlink and Reload, the Product Owner confirmed two available built-ins, no Room Review entry and no external link in Advanced. The settings file matched its pre-link contents byte for byte. Both source folders remained in place, all three files matched their pre-link hashes and the local folder remained empty.
- **Test 4A · PASS — Library preview.** The Product Owner confirmed Link library (2) listed Level Check and Room Review before confirmation. With that preview open, only the Room Review companion was edited. Verified its hash changed while both manifests and settings remained unchanged.
- **Test 4B · PASS — Stale preview rejected.** The Product Owner saw "The selection changed. Preview it again." The count stayed at two available Skills. Settings matched the pre-preview file byte for byte. Both link lists and the local folder were empty. The three source files matched their post-edit hashes.
- **Test 4C · PASS — Library link.** The Product Owner confirmed four available Skills after reload, both linked entries attributed to Demo-A and one library with two Skills in Advanced. Settings contained exactly one library, no individual links and no disabled keys. All three original files were unchanged and the local folder remained empty.
- **Test 4D · PASS — Discovery on reload.** After View Check was added to Demo-A, the Product Owner confirmed five available Skills, a New indicator and linked provenance for View Check, and a single library with three Skills in Advanced. All three packages passed the deployed reader. Settings and the original package files were unchanged, and the local folder stayed empty.
- **Test 5A · PASS — Selective import.** The Product Owner confirmed four available Skills and two Room Review entries in conflict, Local and Linked · Demo-A, each with Resolve. Only Room Review was copied. The deployed package reader validated both copies with matching package hashes. SKILL.md and guide.txt matched byte for byte. No staging entries remained. Settings and all source files were unchanged.
- **Test 5B · PASS — Repeat import blocked.** The Product Owner saw "Already installed. Local copies cannot be overwritten." Confirmation was unavailable. After Cancel, the local manifest and companion retained their hashes and modification times. There was one local copy, no staging entry and no change to settings or source files.
- **Test 5C · PASS — Independent local copy.** After the linked companion changed, the Product Owner confirmed that only the Demo-A copy showed Updated. File inspection showed revision A3 for the linked copy and A2 for the local copy. Both remained in conflict with four available Skills. The local hashes and modification times were unchanged, and both packages passed validation.
- **Test 6A · PASS — Three-way conflict.** The Product Owner reported four available Skills and an open Resolve panel with Local, Demo-A and Demo-B in conflict. Verified exactly two library links, no individual links, no disabled keys and three valid, distinct Room Review packages. With the panel open, only the Demo-B manifest was edited. Its package remained valid. Settings and the other two copies were unchanged.
- **Test 6B · FAIL — Stale choice and persisted state disagree.** The Product Owner reported one activation of Keep this for Local after Demo-B changed. The page showed "The conflict changed. Review all copies again.", three conflicts and four available Skills. Settings went from zero disabled keys to both linked copies disabled. A separate registry read and the Product Owner’s Reload both confirmed five available Skills with Local enabled. No package changed after the planned edit. The cause of the live write remains unconfirmed.

### Test 6B investigation

The registry checks all enabled conflicting keys and package hashes before saving. Its rejection branch returns before the write. The focused regression passed. The running build has no per-request trace that identifies which action wrote these settings.

An isolated replay used the deployed page in headless Edge, the matched add-in page parser, IPC framing in memory, Assistant handler and registry with synthetic profiles. The harness simulated the WebView relay outside Revit.

- Eight single-click trials rejected the stale choice and preserved settings through Reload. Replaying the same stale request also failed without writing.
- The rejection returns a refreshed group version. The page immediately binds Keep this to that new version. A second activation after the response succeeded. Two timed double-activation trials also submitted a fresh choice and saved it. The page then showed success, unlike the reported live sequence. This demonstrates a risk without establishing a second activation in Revit.
### Correction and repeat of 6B

The page now binds **Resolve** to one group version. Submitting a choice disables every **Keep this** button before posting to the host. A rejected choice or a changed group requires a new **Resolve** action. File inspection and Reload cannot reactivate a rejected choice. The registry still checks the entire group before saving.

**Test 6B · PASS on 1a38932 — Stale choice rejected through Reload.** Verified the loaded Add-in and Assistant builds. With Resolve open, only Demo-B changed from B2 to B3. The Product Owner confirmed "The conflict changed. Review all copies again." The capture shows all three copies in conflict and the prompt "Select Resolve to review the current copies." In this state the page disables all three Keep this buttons. After Reload, without reopening Resolve, the Product Owner still saw four available Skills and three conflicts. Independent reads before and after Reload confirmed two library links, no disabled keys and all three Room Review copies in conflict. The settings file matched the pre-choice contents and modification time. All monitored package files matched the post-edit baseline.

**Test 6C · PASS on 1a38932 — Inspecting copies preserves the rejected state.** The Product Owner inspected guide.txt in Local (A2) and Demo-A (A3), then SKILL.md in Demo-B (B3). All three Keep this buttons stayed disabled without reopening Resolve. An independent check confirmed the revisions, unchanged files and settings, four available Skills and three copies in conflict.

**Test 6D · PASS on 1a38932 — Explicit choice saved.** The Product Owner reopened Resolve, confirmed all three Keep this buttons were enabled and chose Local. Before Reload, an independent registry read confirmed five available Skills, Local ready and no remaining conflicts. The only settings changes were the two disabled keys for Room Review in Demo-A and Demo-B. Both libraries stayed linked. All five files across the three copies matched their pre-choice hashes.

**Test 6E · PASS on 1a38932 — Choice persists after restart.** The Product Owner confirmed five available Skills after Reload and a full Revit restart. Advanced still listed both libraries. Verified the running Add-in and Assistant matched 1a38932. An independent registry read confirmed Local ready, both linked Room Review copies disabled and no conflicts. The settings file retained its contents and modification time from 6D. All five Room Review files were present with unchanged contents.

### Updates and source availability on `1a38932`

**Test 7A · PASS — Read-only inspection of a disabled copy.** The Product Owner opened guide.txt for Room Review in Demo-A and confirmed revision A3 in the read-only preview. With that preview open, only this file changed to A4. An independent registry read confirmed that only the Demo-A Room Review package hash changed. It remained disabled, with five available Skills and unchanged settings.

**Test 7B · PASS — Stale preview cleared on Reload.** The Product Owner confirmed five available Skills. Only the disabled Room Review copy in Demo-A showed Updated. The A3 preview disappeared and the page prompted the user to select the file again. Reopening guide.txt showed A4. The settings and monitored files matched the post-edit baseline.

**Test 7C · PASS — Temporary outage.** After one Reload with Demo-A temporarily renamed, the Product Owner confirmed three available Skills, Library · Unavailable in Advanced and no Removed message. Local Room Review remained enabled and Demo-B remained disabled. An independent registry read confirmed both libraries were still registered. Restoring the original folder name preserved all monitored files and settings.

**Test 7D · PASS — Automatic recovery.** After Reload, the Product Owner confirmed five available Skills and Library · 3 for Demo-A, with no Unavailable or Removed message. Level Check and View Check returned without relinking. The Room Review selection persisted. All monitored files and settings matched the pre-outage baseline.

**Test 7E · PASS — Removal from a readable library.** With View Check temporarily moved outside Demo-A, the Product Owner confirmed four available Skills, Removed · View Check and Library · 2, with no Unavailable warning. The registry still listed Level Check as ready. After restoring View Check, an independent registry read confirmed five available Skills and three entries in Demo-A. All monitored files and settings matched the pre-test baseline.

### Package limits and file inspection on `1a38932`

**Test 8A · PASS — Link blocked at 33 files.** The Product Owner saw “The Skill has more than 32 files.” with no local path, no way to confirm and five Skills still available. An independent preview of the separate test folder returned the same diagnostic and no confirmation token. The folder contained 33 files including SKILL.md. Settings were unchanged, with two library links and no individual links. Room Review remained the only local copy.

**Test 8B · PASS — Inspect disabled copies.** The Product Owner confirmed read-only text for Demo-A guide.txt (A4) and Demo-B SKILL.md (B3), with no local paths displayed. Both copies stayed off. An independent registry read confirmed five available Skills, with only the local Room Review copy in the ready summaries. Settings and all monitored files were unchanged.

### Assistant activity on `1a38932`

**Test 9 · PASS — Read-only use of the selected copy.** The Product Owner confirmed two completed reads from the custom source, one for SKILL.md and one for guide.txt. The response showed one Skill consulted, the expected synthetic marker, the local revision A2 and the active view type. No write or approval request was observed. An independent registry check confirmed that only the local Room Review copy was available to the model. Both linked copies remained disabled. The loaded Add-in and Assistant matched the corrected build. Settings and monitored package files were unchanged.

### Browser screenshots

These captures use the production Assistant page in headless Edge with synthetic Settings messages. They cover the [catalog](skills-manager/catalog.png), [Add Skills](skills-manager/add.png), [library preview](skills-manager/link.png), [import selection](skills-manager/preview.png) and [conflict choice](skills-manager/conflict.png). The live observations above record the separate Revit tests.

### Live checklist

Prepare a test library with two valid Skills, `room-review` and `level-check`. Add a short companion text file to one. Prepare a second valid library with another `room-review`. Keep the invalid 33-file Skill in a third test folder outside both libraries so it cannot block the three-way conflict test.

- [x] Open Settings → Skills and verify the initial built-in catalog and controls.
- [x] Check narrow and wide panes. Search by readable name and canonical name. Filter, toggle, reload and verify persistence after reopening.
- [x] Preview a single Skill and cancel. Verify that no source is registered and no files are copied or changed.
- [x] Link the single Skill and confirm its sibling stays absent.
- [x] Unlink and verify both folders remain intact.
- [x] Preview the library and verify both direct Skills are listed.
- [x] Edit a package before confirmation and verify a fresh preview is required.
- [x] Link the library from a fresh preview and verify both Skills are available.
- [x] Add a direct child to a linked library and verify discovery on Reload.
- [x] Import only one selected Skill from a library.
- [x] Verify no overwrite on repeat import.
- [x] Verify the linked and local companions in the live catalog after editing only the original.
- [x] Link the second library and verify all three conflicting copies appear in Resolve.
- [x] Inspect each conflicting copy before the final choice.
- [x] Change a participant before choosing and verify the stale choice fails.
- [x] Choose again and verify just one remains available after restart. Check all files remain.
- [x] Edit a companion, reload and check **Updated** and stale preview dismissal.
- [x] Temporarily disconnect a library and verify **Unavailable** without **Removed**.
- [x] Verify automatic recovery on Reload without relinking.
- [x] Move a test child out of a readable library and check **Removed**.
- [x] Verify the 33-file package is rejected without exposing a local path in the diagnostic.
- [x] Inspect disabled Skills as plain text and check that paths do not appear in the page or diagnostics.
- [x] Ask for a read-only task matching the available synthetic Skill. Check the Skill read activity and that disabled copies are absent. No write or approval is required.

### Cleanup completed

After Revit and the Assistant exited, both test libraries were unlinked from the disposable profile. The isolated test profile has no remaining links or disabled keys. All monitored package files retained their contents. The original Skills directory was restored by renaming it back into place. The active Revit 2026 manifest matched the original backup byte for byte and its add-in assembly was present.
