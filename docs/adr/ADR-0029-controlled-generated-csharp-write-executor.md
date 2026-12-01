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

Apply revalidates intent and freshness, consumes the approval once, re-executes the exact approved assembly/source, uses one transaction `BIM-IT Generated C# Action`, returns the result, produces one Undo, and forbids replay. If Revit-local Approve already consumed the approval, an external `revit_apply_csharp_write` call fails closed.

## Policy and limits

Production policy version is `GeneratedCSharpWritePolicyVersion = 1` (CompilerHost). It allows transactional host Revit mutations compatible with the analyzer and denies, at minimum: source-owned transactions, filesystem, network, process/shell, reflection, dynamic invocation, arbitrary assembly loading, Revit UI, save/save-as, sync, open/close, import/export, print, link load/unload, family edit/load, external-resource effects, and linked-document mutation.

Loop budget is `1_000_000` cooperative charges for preview and apply. CAP-0020 remains `10_000`. The model cannot configure either limit.

## Assistant orchestration

Admission for writes:

1. existing controlled write primitive when it matches exactly
2. Skill / composition
3. generated C# write for the long tail
4. compiled specialized capability only with an architectural justification

BIM-IT Assistant exposes the generic **preview** tool to the model when enabled. It does not expose apply as a model-controlled write. Interactive apply comes from the trusted Approve click.

## What is not accepted

- autonomous / unattended write without Revit-local approval
- OS/process sandbox claims
- business-specific tools derived from the representative benchmark
- using CAP-0020 as a write path

## Consequences

- Production `tools/list` becomes 25 when both write tools are registered (`revit_preview_csharp_write`, `revit_apply_csharp_write`).
- Bridge current advertisement with the write service composed is `[28, 27, 25, ..., 1]`.
- CAP-0020 remains available on negotiated 27 and 28; generated write requires 28.
- Residual risk remains: this is not an OS sandbox; linked objects obtained through the host can still be mutated by ordinary Revit methods unless caught by other-document observation.
