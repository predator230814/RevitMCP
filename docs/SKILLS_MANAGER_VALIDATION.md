# Skills Manager · live Revit validation

**In progress · Revit 2026.5 · PR #167.** The Product Owner operates Revit and the scratch model. The validation uses a disposable Skills profile and synthetic packages. Keep paths and file content out of evidence.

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

**Live retest pending.** Restore the three-way conflict and open Resolve. Change one linked package and choose Local without refreshing. Expect the stale warning, three disabled choice buttons and four available Skills. Check that settings did not change, including after Reload. Verify that a new Resolve action allows one deliberate choice and that the choice survives restart.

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
- [ ] Inspect each conflicting copy before the final choice.
- [ ] Change a participant before choosing and verify the stale choice fails.
- [ ] Choose again and verify just one remains available after restart. Check all files remain.
- [ ] Edit a companion, reload and check **Updated** and stale preview dismissal. Temporarily disconnect a library and verify **Unavailable**. Restore it, then remove a test child from the readable library and check **Removed**.
- [ ] Verify the 33-file package is rejected. Inspect disabled Skills as plain text and check that paths do not appear in the page or diagnostics.
- [ ] Ask for a read-only task matching the available synthetic Skill. Check the Skill read activity and that disabled copies are absent. No write or approval is required.

Record versions, pass/fail and sanitized observations. Unlink test sources and restore the disposable profile.
