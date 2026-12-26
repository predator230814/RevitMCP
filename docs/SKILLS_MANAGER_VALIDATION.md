# Skills Manager · live Revit validation

**Pending.** Use a matched Assistant and add-in build in an authorized test session. Use a disposable profile, a scratch model and synthetic content only. Keep paths and file content out of evidence.

### Browser screenshots

These captures use the production Assistant page in headless Edge with synthetic Settings messages. They cover the [catalog](skills-manager/catalog.png), [Add Skills](skills-manager/add.png), [library preview](skills-manager/link.png), [import selection](skills-manager/preview.png) and [conflict choice](skills-manager/conflict.png). Native picker and Revit integration still need live verification.

### Live checklist

Prepare a test library with two valid Skills, `room-review` and `level-check`. Add a short companion text file to one. Prepare a second library with another `room-review` and a separate invalid package containing 33 files.

- [ ] Open Settings → Skills in narrow and wide panes. Search by readable name and canonical name. Filter, toggle, reload and verify persistence after reopening.
- [ ] Preview a single Skill, cancel and check that nothing changed. Link it and confirm its sibling stays absent. Unlink and verify both folders remain intact.
- [ ] Preview the library. Edit a package before confirmation and verify a fresh preview is required. Link the library, then add a child and reload.
- [ ] Import only one selected Skill from a library. Verify no overwrite on repeat import. Edit the original and check that the local copy stays unchanged.
- [ ] Create a three-way conflict with the second library. Inspect each copy. Change a participant before choosing and verify the stale choice fails. Choose again and verify just one remains available after restart. Check all files remain.
- [ ] Edit a companion, reload and check **Updated** and stale preview dismissal. Temporarily disconnect a library and verify **Unavailable**. Restore it, then remove a test child from the readable library and check **Removed**.
- [ ] Verify the 33-file package is rejected. Inspect disabled Skills as plain text and check that paths do not appear in the page or diagnostics.
- [ ] Ask for a read-only task matching the available synthetic Skill. Check the Skill read activity and that disabled copies are absent. No write or approval is required.

Record versions, pass/fail and sanitized observations. Unlink test sources and restore the disposable profile.
