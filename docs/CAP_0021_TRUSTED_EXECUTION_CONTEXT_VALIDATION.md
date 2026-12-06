# CAP-0021 trusted execution context — live validation checklist

- Status: **Run on 2026-12-03, HEAD c32ead0.** Priority rows PASS. B6, B8, D4 and live A2 are NOT RUN. Separate findings UI-1, UI-2, UI-3, NL-1, NL-2 and LIMIT-1 are recorded under Results. **UI-1 fixed and live-regressed on HEAD 164a10c** (see "UI-1 fix" and "Live regression" below). UI-2, UI-3, NL-1, and the 5000-id expected-count defect are addressed by LIFECYCLE-0005 on `feat/controlled-write-reliability`. Live regression of that slice was run on 2026-12-05 (see "Block B live regression" below). The review follow-up was run on 2026-12-06 (see "Review follow-up live regression" below). NL-2 and LIMIT-1 remain open. The 5000-id census was not repeated in Revit.
- Architecture: [ADR-0030](adr/ADR-0030-trusted-revit-execution-context-for-generated-write.md)
- Contract: [CAP-0021](capabilities/CAP-0021-controlled-generated-csharp-write.md) "Trusted execution context"; [BRIDGE-0026](bridge/BRIDGE-0026-generated-csharp-write-context-protocol.md)
- Prior evidence for the unchanged mechanism: [CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md](CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md)

Record for each run: date, Revit version and build, `RevitAPI` identity, branch and commit, model name, tester, and the result of every row (PASS / FAIL / N/A with a note). Attach the developer trace lines (`contextSelected=` and `contextDigest=`) and the audit `intent_fingerprint_schema_version` for at least one apply.

## Setup

1. Build the branch, deploy Addin, Server, and CompilerHost together. Start Revit 2026.5 (`RevitAPI` 26.5.0.0).
2. Open a host project with: lighting fixtures in a floor plan, several pinned elements, a writable text parameter such as Comments, and one loaded RVT link with visible elements.
3. Confirm `csharp_write_enabled` is not false in `%LOCALAPPDATA%\RevitMCP\capabilities.json`.
4. Connect an external MCP client. Confirm `tools/list` returns 25 tools and the Addin registration advertises protocol **30**.

## A. Protocol and compatibility

| # | Check | Expected |
| --- | --- | --- |
| A1 | Current Server + current Addin | Selected 30. CAP-0020 (`policy_version` 3) and CAP-0021 (`policy_version` 5) available. |
| A2 | Protocol-29 peer (PR #144 build), if available | Selected 29. CAP-0020 works. Generated write refused with `BRIDGE_PROTOCOL_INCOMPATIBLE` before any Revit call. Covered by automated tests; live only if a #144 build is at hand. |
| A3 | CAP-0020 `return doc.ActiveView.Name;` (opt-in enabled) | Succeeds, read policy 3 unchanged. |
| A4 | Preview write source `return doc.ActiveView.Name;` | `policy_rejected`, violation names the injected `activeView` variable. No transaction. |

## B. Capture semantics

| # | Check | Expected |
| --- | --- | --- |
| B1 | Select 3 host elements. Preview `return new { n = selectedElements.Count, v = activeView.Name };` | `previewed`, `selected_count = 3`, `active_view_ref` set, `script_result` shows the active view name. Approval pane shows "Contexte figé au preview : 3 éléments sélectionnés, vue active « … »". |
| B2 | Clear selection. Same preview | `selected_count = 0`, no fallback to document elements, context line says "aucun élément sélectionné". |
| B3 | Select more than 100 elements (for example 250). Preview a count | `selected_count` equals the Revit selection count. No truncation. |
| B4 | Tab-select an element inside the RVT link. Preview | `context_unavailable`, message about a linked model, `repair_allowed = false`, no TransactionGroup started. |
| B5 | Select the RVT link instance itself (whole link). Preview a count | `previewed`; the link instance is one host element. |
| B6 | Select a face or edge reference if the UI allows it. Preview | `context_unavailable` (subelement). |
| B7 | Select ordinary whole host elements of several categories (walls, fixtures, tags, a grid, a view on a sheet if selectable) | `previewed`. **Confirms the ADR-0030 assumption that whole-element selections report `REFERENCE_TYPE_NONE`.** Record any category that fails closed. |
| B8 | Active view is a sheet, a 3D view, a schedule | `previewed` with that view as `activeView`, or a clear source error; never a different view. |

## C. Representative writes

| # | Scenario | Expected |
| --- | --- | --- |
| C1 | Unpin selected elements (CAP-0021 example source) | Preview lists only the selected pinned elements as modified. Approve: one transaction `BIM-IT Generated C# Action`, one Undo restores pins. |
| C2 | Set Comments = "Reviewed" on selected elements | Only selected elements modified. Approve, verify values, one Undo. |
| C3 | Select lighting fixtures and other elements in a floor plan. Create tags for the selected lighting fixtures in `activeView` (`IndependentTag.Create(doc, activeView.Id, new Reference(e), …)`) | Preview adds one tag per selected lighting fixture, in the captured view only. Approve, tags appear in that view. One Undo removes them. |

## D. Frozen context after preview

| # | Check | Expected |
| --- | --- | --- |
| D1 | Preview C1 with selection S1. Change selection to S2. Approve | Only S1 elements are unpinned. S2 untouched. |
| D2 | Preview C3 in view V1. Switch to view V2 (open or activate). Approve | Tags created in V1, none in V2. |
| D3 | Preview, then delete one selected element, then Approve | Existing freshness check fails first (`CSHARP_WRITE_STALE`); nothing applied. |
| D4 | Preview, close the captured view's document context (switch active document), Approve | Fails closed (`CSHARP_WRITE_STALE`); nothing applied. |
| D5 | Preview two intents with different selections | Different intent fingerprints in trace/audit; each Approve applies its own selection. |

## E. Unchanged guarantees

| # | Check | Expected |
| --- | --- | --- |
| E1 | Reject in the approval pane | Nothing applied. Model unchanged. |
| E2 | Cancel / close the review | Nothing applied. |
| E3 | Preview leaves no change | Undo history has no preview entry; `Document.IsModified` telemetry only. |
| E4 | Approve applies the exact approved assembly | `source_sha256` in audit equals preview. |
| E5 | One Undo after apply | Restores the full change. |
| E6 | External `revit_apply_csharp_write` after Revit-local Approve already applied | Fails closed (approval consumed / already applied). No second change. |
| E7 | Audit file | `apply_started` and `apply_completed` events present; `intent_fingerprint_schema_version = 2`. |
| E8 | Source that tries `Autodesk.Revit.UI`, a `Transaction`, or `doc.Save()` | `policy_rejected`. |

## F. Natural-language workflows

| # | Client | Prompt (example) | Expected |
| --- | --- | --- | --- |
| F1 | BIM-IT Assistant | "Désépingle les éléments sélectionnés." | First tool call is `revit_preview_csharp_write` using `selectedElements`; no `revit_get_selection` / `bimit_inspect_selection` first; no element ids in source. Approval pane shows the frozen context. |
| F2 | BIM-IT Assistant | "Mets 'Vérifié' dans Commentaires pour la sélection." | Same pattern. |
| F3 | BIM-IT Assistant | "Étiquette les luminaires sélectionnés dans cette vue." | Source filters `selectedElements` to lighting fixtures and tags in `activeView`. |
| F4 | BIM-IT Assistant | Run F1 with an empty selection | Reports nothing selected; does not act on the whole model. |
| F5 | External MCP client | Same requests as F1 and F3 | Preview then human Approve in Revit; external apply not required. Result includes `selected_count` and `active_view_ref`. |
| F6 | Either | Run F1 with a linked element selected | Agent reports `context_unavailable` and asks for host elements; no retry loop. |

## Results (2026-12-03, HEAD c32ead0)

Environment: Revit 2026.5 build `26.5.10.38`, `RevitAPI` 26.5.10.0, detached disposable copy of a workshared project (`525413_E_EG_dave.otis_détaché`). Branch `feat/cap0021-trusted-execution-context` rebased on main `a4dce25` (PR #144). Release build deployed from `c32ead0`; SHA-256 (first 16 hex): `BimIt.Revit.Addin.dll` 3ea06d81a2f28e64, `BimIt.Revit.CompilerHost.dll` 616a2f419055f844, `BimIt.Revit.Server.exe` f5763a4d27642b19, `BimIt.Revit.Assistant.exe` 5f92512c49d83e73. GitHub Actions run 47172870679: success. External MCP client: `tools/validation/RevitMCP.Cap0021UndoGate`. Actions in Revit and what was seen there are reported by the operator (Product Owner); trace and audit lines were read from `%LOCALAPPDATA%\RevitMCP`.

### A. Protocol and compatibility

| # | Result | Evidence |
| --- | --- | --- |
| A1 | PASS | Registration `bridge_protocol_version: 30`; `tools/list` 25; READ `policy_version` 3, `revit_api.version` 26.5.10.0; WRITE `policy_version` 5 |
| A2 | NOT RUN live | No protocol-29 build deployed. Covered by automated tests: negotiation selects 29, the Addin Bridge gate refuses write on 29, 28 and 25, and the Server refuses before calling |
| A3 | PASS (automated) | CAP-0020 `doc.ActiveView` still compiles under read policy 3 |
| A4 | PASS | WRITE `return doc.ActiveView.Name;` returns `policy_rejected`, "Use the injected activeView variable…" |

### B. Capture semantics

| # | Result | Evidence |
| --- | --- | --- |
| B1 | PASS | Multi-element selection captured; `selected_count` matches the Revit selection count |
| B2 | PASS | Empty selection: `previewed`, `selected_count` 0, no document fallback, context line "aucun élément sélectionné" |
| B3 | PASS | 658 elements captured (Revit count 658), no truncation |
| B7 | PASS | Whole elements of 9 categories (Luminaires 244, Etiquettes pour luminaires 232, Dispositifs d'éclairage 60, Etiquettes de pièces 44, Etiquettes multicatégories 28, Lignes 24, Etiquettes de dispositifs d'éclairage 21, Tableaux/Baies 3, Notes textuelles 2). No false subelement rejection |
| B4 | PASS | Linked child selected with Tab: `context_unavailable` "…element inside a linked model…", no TransactionGroup, `repair_allowed` false. Revit `GetElementIds()` reported 0 selected for it |
| B5 | PASS | Whole RVT link instance: `previewed`, 1 element, "Liens RVT: 1" |
| B6 | NOT RUN | Face or edge selection not attempted |
| B8 | NOT RUN | Sheet, 3D or schedule as active view not attempted (a ceiling plan and a drafting view were used) |

### C. Representative writes (external MCP client)

| # | Result | Evidence |
| --- | --- | --- |
| C1 Unpin | PASS | 3 selected, the 2 pinned unpinned, third untouched. Apply `Committed verified=true`, sha `949d2f4b…` equals the preview, 106 ms. Audit `apply_started` and `apply_completed`, `intent_fingerprint_schema_version` 2, applied / committed / passed. Replay returns `CSHARP_WRITE_ALREADY_APPLIED`. One Ctrl+Z re-pinned both |
| C2 Comments | PASS | 3 fixtures, Commentaires = Vérifié checked in Properties, `verified=true`, one Ctrl+Z restored |
| C3 Tags | PASS | 4 selected (3 fixtures and 1 other element): 3 tagged, 1 ignored, `added_count` 3, created in the captured view, `verified=true`, one Ctrl+Z removed them |

### D. Frozen context after preview

| # | Result | Evidence |
| --- | --- | --- |
| D1 Selection change | PASS | Preview on 3 fixtures (digest `ed0741bc…`, identical to C1: capture is deterministic). The operator then selected only a 4th pinned fixture and approved: only the 2 original fixtures were unpinned, the 4th stayed pinned |
| D2 View change | PASS | Tag preview in ÉCLAIRAGE - NIVEAU 2 - AILE D; the operator opened another view, then approved: tags created in the captured view only |
| D3 Deleted target | PASS | Preview on 2 fixtures; the operator deleted one, then approved: "Le document Revit a changé après le preview. Aucune modification n'a été appliquée." No apply trace or audit event |
| D4 | NOT RUN | Switching the active document not attempted |
| D5 | PASS | Different selections gave different digests; the same selection gave the same digest |

### E. Unchanged guarantees

| # | Result | Evidence |
| --- | --- | --- |
| E1 Reject | PASS | Several no-op cards rejected, nothing applied |
| E2 Cancel | PASS | Card closed, nothing applied |
| E3 Preview leaves no change | PASS | Every preview `rolled_back: true`, trace `TransactionGroupRolledBack`, `hostUnchanged=True` |
| E4 Exact assembly | PASS | The apply sha equals the preview `source_sha256` on every apply |
| E5 One Undo | PASS | One Ctrl+Z restored C1, C2, C3, D1 and F1 to F4 (operator) |
| E6 Replay | PASS | `CSHARP_WRITE_ALREADY_APPLIED` |
| E7 Audit | PASS | Started and completed events, fingerprint schema 2 |
| E8 Prohibitions | PASS | `doc.ActiveView` rejected live; UI, transactions and save covered by automated tests |

### F. Natural-language workflows (BIM-IT Assistant, GitHub Copilot provider Ready)

| # | Prompt | Result | Tool calls before the write preview |
| --- | --- | --- | --- |
| F1 | Désépingle les éléments sélectionnés. | PASS: 3 selected, 2 unpinned, applied and undone | `bimit_read_skill` (local guidance) only. No selection read. 15 s |
| F2 | Inscris « Vérifié » dans le paramètre Commentaires des éléments sélectionnés. | PASS: built-in instance Comments on 3 elements, applied and undone | None. 13 s |
| F3 | Étiquette les luminaires sélectionnés dans cette vue. | PASS: 4 tags in the captured view after one automatic compile repair (`ElementId.IntegerValue` does not exist in 2026), applied and undone | `bimit_read_skill`. 23 s |
| F4 | Change le type des éléments sélectionnés pour un autre type compatible. | PASS: asked which type instead of choosing one (0 tool calls). After "Quels types compatibles sont disponibles ?" (a read-only turn using `revit_get_selection`, `revit_query_family_types`, `revit_get_elements`) and "Utilise L2 (TOILETTE CHAMBRE)": a single preview call, 2 fixtures converted, applied and undone | None in the write turn. 10 s |
| F5 | Analyse la sélection, puis applique la modification demandée. | PASS in a New chat: read the current selection (read-only turn) and asked which change to apply. FAIL in the same long conversation: 0 tool calls, answered from history (see NL-1 and NL-2) | Not applicable |
| F6 | External MCP client | PASS: all of C and D were driven by an external MCP stdio client, with approvals in Revit | Not applicable |

The Copilot provider showed "Unavailable" in an earlier session. It was not reproduced: the panel showed Ready, and a probe with SDK 1.0.21 and the Assistant's client options outside Revit authenticated via `gh` (Copilot Business seat). Treated as transient.

### UI-1 fix (2026-12-03, review round 4)

Tech Lead merge blocker, fixed. `GeneratedWritePreviewBuilder.IsIntentional` (filter/view-template-only classification) is removed entirely; there is no "intentional vs indirect" split any more. `PrimaryLines`, `Summary`, and the renamed `ImpactLines` (was `IntentionalImpact`; `IndirectImpact` is retired) are all built from the full, unfiltered `created`/`modified`/`deleted` observation, so every element kind the host actually saw — ordinary modifications, created tags, deletions — reaches the card headline, the MCP preview `lines`, the Assistant summary, and the applied summary. The approval UI's separate "Impact Revit indirect observé" section is gone; both UIs now show one "Impact observé" section fed by `impactLines`. Filter/template friendly names, the gabarit target list, and the ADR-0030 frozen-context line are unchanged. `DocumentChangeProbe.IdSample` truncation (`StoreLimit` 5000) is now disclosed: `Build` takes the true `Scope.Added/Modified/Deleted.Total` counts and adds a "Liste tronquée" note when the sample is incomplete, instead of presenting the sample's grouped counts as the whole observed impact. `ExpectedAdded`/`ExpectedDeleted` (apply-time verification) and the compiler/policy/transaction/intent-fingerprint/approval-authority layers are untouched.

Reported separately, not fixed here (unchanged, pre-existing, and out of this task's scope): `ExpectedAdded`/`ExpectedDeleted` on `GeneratedCSharpWriteIntent` are set from the same bounded sample (`host.Created.Count`/`host.Deleted.Count`), not from `Scope.Added.Total`/`Scope.Deleted.Total`. For an ordinary selection this is never observed to diverge, but a generated write whose observed added or deleted count exceeds `StoreLimit` (5000) would record an `ExpectedAdded`/`ExpectedDeleted` short of the true total, and the apply-time impact verification (`GeneratedCSharpWriteImpactVerification.Matches`, which does compare against `Total`) would then report `CSHARP_WRITE_UNVERIFIED` for a legitimate bulk write rather than pass it. This is a correctness note for the Tech Lead, not a presentation defect, and it was not introduced or made worse by this change.

Tests: `tests/BimIt.Revit.Addin.Tests/GeneratedWriteImpactPresentationTests.cs` (new, 12 tests: ordinary modifications, ordinary creations including tags, ordinary deletions, mixed categories and kinds together, a genuine no-op, a truncated sample and a complete one, the existing filter/template workflow, generic descriptions for nameless/categoryless elements, a suspicious-looking name excluded from named rows, approval-card/Assistant-lines consistency, and the applied summary); `GeneratedCSharpWriteApproveApplyTests.Primary_preview_reports_every_observed_element_including_ordinary_modifications` (rewritten from the old "hides indirect impact" test, which encoded the bug); `InlineApprovalPresentationTests` updated for the `impactLines`/"Impact observé" rename; one new Assistant-side test, `AssistantGeneratedCSharpWriteFacadeTests.An_ordinary_element_impact_line_reaches_the_assistant_summary_unaltered`. 3,017 tests pass (Contracts 557, Addin 965, Bridge 270, Compiler 158, Assistant 370, Server 697), 0 warnings.

#### Live regression (2026-12-03, HEAD 164a10c)

Scope per Tech Lead instruction: four short scenarios only, not the full B2 checklist. Deployed hashes: `BimIt.Revit.Addin.dll` e8674c2afbf6ef3a, `BimIt.Revit.CompilerHost.dll` 2fb1d9646c7f4320, `BimIt.Revit.Server.exe` 075a1571992579f1, `BimIt.Revit.Assistant.exe` 12d46b0798ebac05. Driven by the external MCP stdio harness (`tools/validation/RevitMCP.Cap0021UndoGate`) against the deployed Server, with the approval card observed live in Revit 2026.5 (RevitAPI 26.5.10.0, detached test copy, protocol 30).

| # | Scenario | Preview `lines` (primary + Impact observé) | Approval card (live) |
| --- | --- | --- | --- |
| 1 | Genuine no-op, empty selection | `Aucun élément créé, modifié ou supprimé.` / `0 élément supprimé` | PASS: card showed the same no-op line, not a false positive |
| 2 | Unpin 2 selected, previously-pinned luminaires | `Modifier 2 Luminaires`, `Modifier 2 Etiquettes pour luminaires` / `2 Luminaires modifiés`, `2 Etiquettes pour luminaires modifiés`, `0 élément supprimé` | PASS: card matched; Product Owner noted the tag is reported modified even though unpin changes no visible tag attribute — accepted as a faithful host observation (Revit recomputes the tag), not a presentation defect |
| 3 | Set Comments = "Vérifié" on the same 2 luminaires | `Modifier 1 vue`, `Modifier 1 élément`, `Modifier 2 Luminaires`, `Modifier 2 Etiquettes pour luminaires` / matching Impact observé | PASS: card matched, no misleading zero-impact line despite the mixed category set |
| 4 | Create tags for 3 selected, untagged luminaires | `Créer 3 Etiquettes pour luminaires` / `3 Etiquettes pour luminaires créés`, 3× `Élément: Aligné au centre` | PASS: card matched |

All four previews were rejected after confirmation (not applied); apply/undo mechanics were already covered by the earlier full B2 live validation above and were not re-tested here, per the Tech Lead's "short check" instruction. One transient repeat of UI-3 (a card from scenario 1 stayed pending and silently absorbed the first scenario-2 preview) was observed and cleared by re-running the preview once the stale card was rejected; this is the already-recorded UI-3 finding, not a new defect, and no second occurrence was seen in scenarios 3–4.

### Separate findings (not fixed in this PR)

- **UI-2, duplicated failure text (minor).** The stale-target failure card repeats its sentence twice.
- **UI-3, hidden approval card.** A review presented while the Assistant panel had not been opened left the provider `Busy` and hid later cards (seen during PR #144 validation). Switching `csharp_write_enabled` off and on cleared it.
- **NL-1, approval outcome not reflected in the conversation.** After a Revit-local Approve and an Undo, the Assistant later stated that the preview was still waiting for approval.
- **NL-2, analysis from history.** In a long conversation, "Analyse la sélection…" was answered from earlier turns with zero tool calls; a New chat behaved correctly.
- **LIMIT-1, a linked child blocks every generated write (characterized).** While a linked child is selected, even a write that never reads `selectedElements` returns `context_unavailable`. Workaround: Esc, or select host elements.

### Block B live regression (2026-12-05)

LIFECYCLE-0005 addresses UI-2, UI-3, NL-1, and the 5000-id expected-count note above. Automated coverage on `feat/controlled-write-reliability`: an undelivered review does not keep the session, a delivered review stays busy for a different intent, outcome notices keep rank across duplicates and New Chat, failure titles follow the transaction outcome, and id samples at 4999, 5000, and 5001 keep the full total. The 5000-id census was not repeated in Revit. NL-2 and LIMIT-1 stay open.

Committed HEAD at the start of the live pass: `b991230f93f870aa261e98298b880205a48908cf`. Revit 2026.5.10.38, `RevitAPI` 26.5.10.0, protocol 31, detached model `525413_E_EG_dave.otis_détaché`. The manifest loaded `src\BimIt.Revit.Addin\bin\2026\Release\net8.0-windows\BimIt.Revit.Addin.dll`. Tester: Dave. The first session ran that committed build. The retest ran the same path after the uncommitted first-open and zero-impact Undo fixes were rebuilt into it.

| Check | Evidence | Result |
| --- | --- | --- |
| First open, committed build | Instance `9a650670-c8ec-4bb4-8305-9097d9580f41`, document `15c3b119-30e1-4faf-95d2-dacbcbc621ab`, journal `journal.0073.txt`, PID 2752. Preview before the Assistant had been opened returned `Requested`. The pane opened on the normal page. The card `Controle sans changement` appeared after Diagnostics. | FAIL, then fixed in source |
| Busy does not replace a visible card | A second preview while that card was visible returned `Busy`. The card stayed `Controle sans changement`. | PASS |
| Reject | Reject cleared the card. Nothing was applied. | PASS |
| Preview when the page is already ready | The next preview returned `Started`. The card `Troisieme apercu` appeared without Diagnostics. | PASS |
| No-op apply on the committed build | Approve titled the result `Modification appliquée`, verified 0 created and 0 deleted, and said Undo was available. The Undo menu had no `BIM-IT Generated C# Action`. | FAIL, then fixed in source |
| Real modification | One selected host luminaire. Preview observed 4 modified and 0 created or deleted. Approve set Comments to `BIM-IT live`. The result labeled those lines as preview impact and did not treat the comment value as verified. One Undo named `BIM-IT Generated C# Action` removed the comment. | PASS |
| NL-1 on the committed build | After Retry, the next person-started turn distinguished the preview that was not shown from `applied_verified`, and did not treat `applied_verified` as the current model. It also described a historical `presentation_busy` notice as a card still waiting while the pane was the normal page. | PARTIAL; prompt wording fixed in source, not retested after the rebuild |
| First open, rebuilt binaries | Instance `903eea13-4552-48a9-873b-cadfecd53436`, document `b7203c47-da0d-476d-b520-87f25eca0239`, journal `journal.0074.txt`, PID 42752. The Assistant was not opened first. Preview intent `94474df92fae07fdfa1bf16ffaf5b34a7b8b9501e084b58d753fa8b34cac883b` returned `Requested`, rolled back, 0 created, 0 modified, 0 deleted, active view SYNCHRONISATION, empty selection. The card `Carte au premier affichage` was visible without Diagnostics. | PASS |
| Zero-impact Undo sentence | Approve of that card titled the result `Modification appliquée`. It verified the created and deleted counts, said modified elements, categories, and parameter values are not verified, observed 0 created and 0 deleted, and said Revit may not offer Undo. The Undo menu had no `BIM-IT Generated C# Action`. | PASS |

### Review follow-up (automated, then live on 2026-12-06)

Tech Lead review of `6f78c23740ed888f3d4f443a2c9d44abeee8e941` left three reliability findings. The follow-up at `34966069fa23ca5f430b291f146d4cca9ba5a66c` keeps Bridge protocol 31, read policy 3, write policy 5, and 26 MCP tools.

- Presentation reconciles with the provider session on expiry, document change, and document close, publishes `expired` or `stale`, and clears the obsolete card before the next preview. A ready page does not count as delivery until the posted snapshot contains that session. A delayed post confirms the `session_ref` in that snapshot, not the review current when the post finishes. An apply already in flight is not cleared.
- The outcome prompt includes only complete notices within 4000 characters and marks only those versions seen. A notice that changes between the read and the mark stays unseen.
- The add-in outcome log uses the same rank rule as the Assistant ledger, so a delayed presentation notice cannot overwrite a terminal outcome in a later snapshot. An acknowledgement is sent only for an accepted payload. A flush that overlaps another is queued, not dropped.

### Review follow-up live regression (2026-12-06)

Revit 2026.5.10.38, `RevitAPI` 26.5.10.0, protocol 31, PID 48132, journal `journal.0075.txt`, instance `64cfcbc5-3022-4b44-9c33-a0ee75caa2d2`. The manifest loaded the Release add-in built 2026-12-05 20:11. Tester: Dave. Expiry was not waited out; document change was the lifecycle path. Nothing was approved or applied. NL-2, LIMIT-1, and the 5000-id census stay open.

| Check | Evidence | Result |
| --- | --- | --- |
| First open on the follow-up build | Document `1ff95b2f-af2d-43f1-a89d-dbd3b10237bb`, `525413_E_EG_dave.otis_détaché`, view SYNCHRONISATION, empty selection. The Assistant was not opened first. Preview intent `a341a0f651d77b1dbb6eeea652f9ba7fb1baab653a4dabbe72f8f26a2ef58d29`, title `Suivi premiere ouverture`, returned `Requested`, rolled back, 0 created, 0 modified, 0 deleted. The card was visible without Diagnostics. | PASS |
| Busy does not replace a visible card | A second preview, intent `89fe40805cf2fdb4d2f679ace77d2a288fb26c06b55e76b4ba198311c7c44cb1`, title `Deuxieme pendant la carte`, returned `Busy`. The card stayed `Suivi premiere ouverture`. | PASS |
| Document change, then a new preview | Switching the active document removed that card. The new document was `80c27617-c875-44e1-9d28-93c56f161a6a`, Snowdon Towers Sample Electrical, view COVER SHEET. The next preview, intent `6bd8df572d3661d299682bf884c51cd789ddba895562f6122b2e84852d634e95`, title `Apercu apres changement`, returned `Started`, rolled back, 0 created, 0 modified, 0 deleted. The card was visible with COVER SHEET. | PASS |
| Reject | Reject cleared the card and returned the normal page. Nothing was applied. | PASS |
| NL-1, historical `presentation_busy` | On the next person-started turn, with no New Chat, the Assistant did not say a card was open. It described `presentation_busy` in the past: that preview was not shown because another review was already waiting. It also reported one `stale` notice and one `rejected` notice, and said neither was applied. It called the busy notice the last preview; the latest preview in the session was the rejected card. | PASS |
