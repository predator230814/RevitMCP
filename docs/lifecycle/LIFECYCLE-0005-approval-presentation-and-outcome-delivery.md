# LIFECYCLE-0005: Approval presentation delivery and Assistant outcome notification

- Status: Accepted
- Date: 2026-12-04
- Decision: Product Owner, Controlled Write Reliability — Block B

## Purpose

Make a pending Revit-local review reachable, and give the Assistant the add-in's later approval and apply outcome.

This refines [LIFECYCLE-0003](LIFECYCLE-0003-revit-local-approval-provider-lifecycle.md) presentation. It does not move approval authority, consume an approval, or add an apply tool.

## Relationship

[ADR-0010](../adr/ADR-0010-revit-local-trusted-approval-authority.md) stays in force. The trusted Addin still records the only Approve or Reject. A notification is not a decision and cannot be consumed.

[CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md) is the generated-write caller. Other controlled writes keep their existing review status enums. Bridge protocol stays 31. Production `tools/list` stays 26. The Assistant IPC pipe gains two message types, `writeOutcome` and `writeOutcomeAck`. They are local to the Addin and the Assistant process. They are not Bridge methods and not MCP tools.

An older Assistant that does not understand `writeOutcome` rejects the frame. The Addin waits at most two seconds, keeps the notice, and retries before the next chat and after the next hello. Approval and apply do not wait on that send and do not fail if the Assistant is down.

## 1. Requested presentation is not delivery

`DockablePane.Show()` only asks Revit to show the Assistant pane. It does not mean the person can see or act on the review.

| Delivery | Meaning |
| --- | --- |
| `Requested` | The pane was asked to open, or the review was stored, and the page has not yet accepted a snapshot that contains it. |
| `Delivered` | That snapshot was posted to a ready page, or the surface has no separate delivery signal and the show call succeeded. |
| Failed | The show call failed, or the Assistant surface failed before delivery. |

`presentation_status` on a generated-write preview uses the existing string field:

- `Started` or `AlreadyActive` only when delivery is `Delivered`.
- `Requested` when the session is held and delivery is not confirmed.
- `Busy` when a different live review still holds the single session.
- `Unavailable` when this preview did not take the session.
- `Terminal` when that intent is already decided.

`Requested` is not a new Bridge status enum. Parameter-update and MEP review results still map only `Started`, `AlreadyActive`, `Busy`, `Terminal`, and `Unavailable`.

## 2. The pending review stays reachable

A delivered review stays the active session when the pane is hidden or shown again. Reopening the Assistant republishes the same session. Hiding is not a decision.

The first time the pane is created, an approval show sets the open request before `Show()`, and attaching the pane host honors an open request that is already set. A `pageReady` message that arrives before navigation has completed is dropped. When navigation completes, the host posts the current snapshot again, including a review requested before the first open.

The page being able to receive messages is not delivery. Delivery is recorded only when a posted snapshot contains that review's session. A different session in the snapshot does not confirm the current review. A post that completes later confirms the `session_ref` in that posted snapshot. It does not read the review that is current when the post finishes.

When the provider drops its active session because the intent expired, the active document changed, or the document closed, presentation publishes `expired` if the intent is no longer live and `stale` if it is, then clears the card. The next preview is not rejected by that obsolete render model. A session the provider still holds stays. An apply already in flight is left to finish once.

If the Assistant surface fails initialization while it is the presented target, the session ends with no decision. The intent stays eligible for a new preview.

## 3. An undelivered review does not block the next one

Before a new review starts, a session that is still `Requested` and whose surface is still not deliverable is dismissed with no decision. The outcome is `presentation_unavailable`. The new preview may then start.

A delivered session is not dismissed to make room. A different intent receives `Busy`. The visible card stays the one the person can still decide. This path never replaces that card with the new intent and never approves it.

`AlreadyActive` for the same intent may refresh that card. If the refresh cannot be shown, the existing session and card stay. The refresh does not dismiss them.

Expiry and an active-document change still end the session with no decision, as LIFECYCLE-0003 requires. The outcome is `expired` when the intent is no longer live, and `stale` when the decision is refused while the intent is still live.

## 4. Outcome notification

The Addin keeps a process-local log of generated-write outcomes. It is not written to the model, the intent store, or the approval decision record.

The Assistant process stores the same notices in a ledger keyed by `intent_ref`, for its bound `instance_id`, with the `document_id` on each notice. The next user turn prepends unseen notices to the provider prompt. The chat transcript stays the person's words. No model turn is started only to deliver a notice.

Notices are ordered by a monotonic sequence. A duplicate sequence is ignored. A later notice replaces an earlier one for the same intent only when its rank is greater or equal:

1. `presentation_requested`
2. `awaiting_approval`
3. `presentation_busy`, `presentation_unavailable`
4. `applying`
5. `rejected`, `dismissed`, `expired`, `stale`
6. `applied_verified`, `committed_unverified`, `failed`, `indeterminate`

New Chat drops terminal notices (ranks 5 and 6) and keeps a still-pending review so the new conversation can see it. A provider session that is recreated after a timeout marks the current notices unseen, because that session no longer has the earlier turn. Assistant process restart takes a snapshot from the Addin on hello.

`presentation_busy` and `presentation_unavailable` record that a preview was not shown at that moment. They do not mean a card is open now. Only the latest `awaiting_approval` notice means a card is still waiting.

The add-in log uses the same rank rule as the Assistant ledger. A delayed lower-rank notice does not replace a newer outcome, including in a later snapshot. The prompt stays within 4000 characters and contains only whole notices. Only those exact versions are marked seen. Notices that did not fit, and a version that changed after it was read, stay for a later turn. An acknowledgement is sent only after the Assistant accepts the payload. A flush that starts while another is sending is kept and runs after it.

`applied_verified` means the apply transaction committed and the created and deleted counts matched the preview census. It does not prove the same modified elements or parameter values. It is not the current model after Undo or a later edit. The existing current-state freshness note stays in force.

The model is not given apply, and the notice is not an approval token. `session_ref` is not sent.
