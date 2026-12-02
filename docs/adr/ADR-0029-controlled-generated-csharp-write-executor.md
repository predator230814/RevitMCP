# ADR-0029: Controlled generated-C# Revit write executor

- Status: Accepted
- Date: 2026-12-01
- Accepted: 2026-12-01 by Dave, Product Owner
- Product Owner: Dave
- Contract: [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md)
- Bridge: [BRIDGE-0024](../bridge/BRIDGE-0024-generated-csharp-write-protocol.md)
- Evidence: [CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md](../CAP_0021_GENERATED_CSHARP_WRITE_VALIDATION.md)

## Context

[ADR-0028](ADR-0028-bounded-generated-csharp-read-executor.md) / [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md) authorize bounded generated C# for the **read** long tail only. [ADR-0027](ADR-0027-layered-revit-capability-admission.md) keeps admission order: primitive → Skill → bounded generated code → compiled specialized capability.

The `spike/generic-csharp-assistant` end-to-end gate proved a **write** long tail without business-specific tools: natural Assistant request → generated host-mutating C# → compile/policy/repair → real TransactionGroup preview with inner commit, impact capture, and group rollback → Revit-local human approval → Approve applying the exact approved artefact in one transaction with one Undo, linked documents unchanged.

This ADR accepts that mechanism as production architecture. It does not authorize arbitrary unrestricted generated write. It does not add wall, fire-rating, filter, or template MCP tools.

## Decision

Authorize one controlled generated-C# write surface: CAP-0021, MCP tools `revit_preview_csharp_write` and `revit_apply_csharp_write`, Bridge protocol 28.

### Generated source

The generated method receives only:

- `Document doc`
- `Func<Element, string> elementRef`

No `UIDocument`. The source may read the host and linked documents and may perform transactional mutations of the **host** document. The source never owns the transaction.

### Transaction authority

BIM-IT owns:

- preview `TransactionGroup`
- preview inner `Transaction`
- group rollback
- apply `Transaction` named `BIM-IT Generated C# Action`

The source must not create `Transaction`, `SubTransaction`, or `TransactionGroup`.

### Preview pattern

```text
TransactionGroup
  -> inner Transaction
  -> generated source
  -> inner Commit
  -> capture DocumentChanged / impact
  -> build authoritative human preview
  -> TransactionGroup.RollBack()
```

A successful preview leaves no persistent host mutation from that group.

### Rollback authority

Revit is the transactional authority. `Document.IsModified` is telemetry only and is not a rollback gate.

Minimum rollback / repair gates include:

- `TransactionGroup.RollBack() == RolledBack`
- no open host transaction
- observed added elements gone after rollback
- tracked deletions restored when verifiable
- host element identity coherent with the pre-preview snapshot
- no `DocumentChanged` from a non-host document
- no identified non-transactional external effect

This is not a bit-for-bit proof of every internal Revit state.

### Other-document protection

Document identity uses the repository’s reliable equality (`Document.Equals` after a `ReferenceEquals` fast path). Non-host `DocumentChanged` remains fail-closed.

### Approval specialization of ADR-0010

[ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md) remains the Revit-local approval authority. The model, Server, and client still cannot approve.

For CAP-0021 only, **Approve** means: apply immediately the exact currently approved intent inside Addin-owned authority. There is no second confirmation and no required second LLM turn. Reject and Cancel never apply.

Other production controlled writes keep their existing approve-then-separate-apply behavior unless a later ADR changes them. This ADR does not silently rewrite ADR-0010 for those writes.

### Apply

Apply revalidates intent and freshness, owns one `ControlledApplyAttemptStore` attempt, writes `ControlledWriteAuditWriter` started/completed events, consumes the approval once, re-executes the exact approved assembly/source, uses one transaction `BIM-IT Generated C# Action`, returns the result, produces one Undo, and forbids replay after a terminal outcome (including uncertain responses). If Revit-local Approve already consumed the approval, an external `revit_apply_csharp_write` call fails closed.

### Post-write verification (specialization of ADR-0008 decision 15)

[ADR-0008](ADR-0008-controlled-write-safety-model.md) decision 15 requires post-write verification before a normal success. Parameter updates re-read parameter values. CAP-0021 specializes that decision: authoritative evidence is host `DocumentChanged` impact observed during apply (added/deleted counts), compared for coherence with the preview intent census. The generated script / `script_result` is **not** authoritative proof. Non-host `DocumentChanged` fails closed before commit when observed before commit, or yields a failed verification when observed as part of impact accounting. A committed transaction whose impact does not match the preview intent is `committed_unverified` / `CSHARP_WRITE_UNVERIFIED`, not a normal success.

### Linked-document mutation policy

Linked-document mutation is **not authorized**. Known unsafe paths (for example foreign `Document.Create*` / `Delete` and non-host `Autodesk.Revit.Creation` receivers) are rejected by the static policy. BIM-IT opens the preview/apply transactions only on the host. Non-host `DocumentChanged` fails closed. Revit linked documents are not writable through the host transaction. Residual risk remains because the analyzer is not a complete provenance proof that every object reachable from a link never receives a mutator; keep that residual in TECH_WATCH.

## Policy and limits

Production policy version is `GeneratedCSharpWritePolicyVersion = 1` (CompilerHost). It allows transactional host Revit mutations compatible with the analyzer and denies, at minimum: source-owned transactions, filesystem, network, process/shell, reflection, dynamic invocation, arbitrary assembly loading, Revit UI, save/save-as, sync, open/close, import/export, print, link load/unload, family edit/load, and external-resource effects. Linked-document mutation is not authorized under the linked-document policy above.

Loop budget is `5_000_000` cooperative charges for preview and apply. CAP-0020 remains `10_000`. The model cannot configure either limit.

Generated-write source is limited to `32_000` characters. CAP-0020 read source remains `8_000`. The compiler request wire bound is 256 KiB and does not raise the read ceiling. A source past the write ceiling is `CSHARP_WRITE_SOURCE_TOO_LARGE` with `actual_characters` and `max_characters`.

One generated-write preview or apply uses a 120 second server timeout. CAP-0020 stays at 40 seconds. The 360 second Assistant timeout is the whole turn, not one write call.

These are different bounds. Execution safety bounds are the source ceilings, loop charges, per-call timeouts, and the compiler wire bound. Assistant repair budgets are the 360 second turn, six preview attempts, and eight exact symbol reads during repair. Supported API identity is `RevitAPI` 26.5.0.0 and is not a size or time budget.

## Assistant orchestration

Admission for writes:

1. existing controlled write primitive when it matches exactly
2. Skill / composition
3. generated C# write for the long tail
4. compiled specialized capability only with an architectural justification

BIM-IT Assistant exposes the generic **preview** tool to the model when enabled. It does not expose apply as a model-controlled write. Interactive apply comes from the trusted Approve click.

The Assistant discovery budget for generated-write repair (bounded symbol reads after compile failure, at most six previews) engages only after the first `revit_preview_csharp_write` call. Pure read-only turns are not limited by that budget: CAP-0020 and `revit_api.symbols` remain available normally.

The production Assistant provider turn timeout is **360 seconds**. That value is the whole turn, not one write call. One preview or apply call is capped at 120 seconds. A successful abort after turn timeout leaves the provider Ready; Unavailable is only for failed abort-and-recreate recovery.

BIM-IT Assistant projects a successful preview to `status = preview_ready`, `approval_required = true`, and a human summary. That projection is Assistant-specific. The server contract still returns `rolled_back`, `transaction_status`, and the other fields an external MCP client needs to follow preview, approval, and apply. The person is told to examine the proposal in the BIM-IT approval pane. The pane says that no change has been applied yet.

## Product decision (2026-12-02)

Dave, Product Owner, decided on 2026-12-02:

- Generated write is enabled by default.
- An explicit local OFF is supported. `%LOCALAPPDATA%\RevitMCP\capabilities.json` with `"csharp_write_enabled": false` always wins. A missing file, or a valid schema-1 file that omits the key, is enabled.
- Malformed configuration stays fail-closed and is not overwritten by the settings control.
- Human approval remains mandatory. Default enabled is not autonomous write.
- [ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md) is unchanged. The model, Server, and MCP client cannot change this preference. BIM-IT Assistant Settings is a trusted Addin control.

This note does not rewrite the 2026-12-01 acceptance. That acceptance shipped CAP-0021 default-off. This decision changes the local default and adds the Assistant settings control. Protocol stays 28. Production `tools/list` stays 25. CAP-0020 is unchanged.

## What is not accepted

- autonomous / unattended write without Revit-local approval
- OS/process sandbox claims
- business-specific tools derived from the representative benchmark
- using CAP-0020 as a write path

## Consequences

- Production `tools/list` becomes 25 when both write tools are registered (`revit_preview_csharp_write`, `revit_apply_csharp_write`).
- Bridge current advertisement with the write service composed is `[28, 27, 25, ..., 1]`.
- CAP-0020 remains available on negotiated 27 and 28; generated write requires 28.
- Residual risk remains: this is not an OS sandbox; linked-document mutation is not authorized, known unsafe paths are statically denied, host-only transactions and non-host DocumentChanged fail closed, but the analyzer is not a complete provenance proof.
