# D.1.0b Working Sets roadmap

- Status: Accepted with [ADR-0038](adr/ADR-0038-temporary-working-sets.md) on 2026-12-15. Dave, the Product Owner, accepted the revised configuration, including initial session-token admission, released-token rejection, and bounded session bookkeeping. D.1.0b.1 is implemented. [Revit 2026.5 live validation](D1_0B1_WORKING_SETS_LIVE_VALIDATION.md) is complete and PR #158 merged.
- Date: 2026-12-15
- Baseline: `79c8ea1290127eaefdd6cd32dc60dde722704488`. Accepted against `41e45a159babd66fa1e6087f0fc6c8b85ae5323b`.
- Parent: [BLOCK_D_QUERY_PERFORMANCE.md](BLOCK_D_QUERY_PERFORMANCE.md)

ADR-0038 is the decision. This note is the implementation sequence, the slice contract, and the acceptance bar. It does not add a tool, a protocol, or a policy.

## Sequence

| Slice | State | What it contains |
| --- | --- | --- |
| D.1.0b.0 | Accepted by the Product Owner on 2026-12-15 | ADR-0038 and this roadmap, including the session-token rules below. |
| D.1.0b.1 | Implemented and live-tested on Revit 2026.5. Merged in PR #158. | Capture and reuse: registry, idle renewal, read policy 8, Bridge protocol 34, `revit_capture_working_set`, Assistant admission including `IdempotentHint`, New Chat token rotation, automated tests. |
| D.1.0b.2 | Complete, merged in PR #159. [Revit 2026.5 evidence](D1_0B2_WORKING_SET_DROP.md). | Explicit drop of one owned set. |
| D.1.0b.3 | Validated on Revit 2026.5, pending Tech Lead review. [Live evidence](D1_0B3_WORKING_SET_SELECTION.md#revit-20265-live-record). | Verified transient selection by set on protocol 36. |
| D.1.0a implementation | Still not committed. | The compiled host-inventory candidate. It waits until working sets exist, and then it publishes into the same registry or it stays a candidate. |

D.1.0b.1 does not raise a budget, a timeout, or the 2,000-reference interact bound. It does not run live Revit. The Block D scenarios already measured on 2026-12-15 are not rerun for D.1.0b.0 or D.1.0b.1.

## D.1.0b.1 contract

### Tool

`revit_capture_working_set`

MCP arguments: `document_id` (required), `source` (required, 1 to 8,000 characters), `source_set_id` (optional), `instance_id` (optional, existing routing rule). Unknown fields are rejected. `session_token` is not an argument.

Annotations: `readOnlyHint` false, `destructiveHint` false, `idempotentHint` false, `openWorldHint` false. All four are explicit. A missing hint fails Assistant admission.

Bridge methods on protocol 34 only: `revit.open_working_set_session`, `revit.capture_working_set`, and `revit.release_working_sets`. The open RPC is internal. The capture request adds `session_token`, set by the Server from the lease the Addin issued for that Revit instance. Release uses that token and no document id. It drops every set for the token, and that server process does not open the same lease again.

### Result

On success the structured result keeps the CAP-0020 evidence fields (`result`, `source_sha256`, `cache_key`, `policy_version`, `revit_api`, `compile_outcome`, `duration_ms`, `result_characters`) and adds:

| Field | When |
| --- | --- |
| `policy_version` | 8 |
| `working_set` | A set was inserted. `set_id`, `member_count`, `host_count`, `linked_count`, `expires_at`, `membership_sha256`. |
| `source_set` | A source set was bound and the call succeeded. `member_count`, `host_count`, `linked_count`, `membership_sha256`, `expires_at`. |

`result` is the generated return value after the CAP-0020 copier: 1,024 nodes, depth 8, 16,000 characters. `working_set` and `source_set` are host-built summaries. The registry does not serialize membership into any of them. A successful reuse returns the renewed `source_set.expires_at`. A failed reuse does not change the stored deadline.

### Errors

Existing CAP-0020 codes stay on their current paths (`CSHARP_QUERY_DISABLED`, `INVALID_CSHARP_QUERY`, `CSHARP_QUERY_API_UNSUPPORTED`, `CSHARP_QUERY_POLICY_REJECTED`, `CSHARP_QUERY_COMPILE_FAILED`, `CSHARP_QUERY_COMPILER_FAILED`, `CSHARP_QUERY_DOCUMENT_NOT_READY`, `CSHARP_QUERY_BUDGET_EXCEEDED`, `CSHARP_QUERY_EXECUTION_FAILED`, `CSHARP_QUERY_INVALID_RESULT`, `CSHARP_QUERY_RESULT_TOO_LARGE`). Each of them publishes nothing.

| Code | When |
| --- | --- |
| `WORKING_SET_NOT_BOUND` | The call neither staged a capture nor bound a source set. |
| `WORKING_SET_CAPTURE_REPEATED` | `captureMembers` was invoked twice. |
| `WORKING_SET_MEMBER_REJECTED` | A visited element failed the host or linked identity rule. `details.reason` plus `failing_count`. |
| `WORKING_SET_CAPACITY` | The set, the session-document slot, or the process slot would exceed the ADR-0038 caps. |
| `WORKING_SET_NOT_FOUND` | Malformed id, unknown id, another session's id, a token that is not a live lease, or an already purged id. Same message for all of these. Another session does not receive `WORKING_SET_EXPIRED`. `WORKING_SET_SESSION_ENDED` is internal to the bridge and is returned to the model as this code. |
| `WORKING_SET_EXPIRED` | The owning session presented a set past its 30-minute idle time. The record is removed. Elements are not resolved. |
| `WORKING_SET_DOCUMENT_MISMATCH` | The set belongs to this session and to a different `document_id` than the active document. |
| `WORKING_SET_STALE` | Reuse could not resolve every member. `details.reason` plus `failing_count`. The set remains. |
| `BRIDGE_PROTOCOL_INCOMPATIBLE` | The negotiated protocol is below 34. Nothing is compiled and nothing is published. |

Errors omit source text, member identities, paths, link fingerprints, and stack traces.

### Publication

Follow ADR-0038 sections 5, 6, and 8. The Addin issues the lease. The registry insert is one locked update after the copier accepts the return value. The lock also covers purge, release, reclaim, and document-close forget. A released token does not receive a new insert. A malformed token is rejected before compile and issues no lease. Release during an in-flight capture denies that capture, so the insert does not publish. The registry keeps at most 16 live leases. A lease idle for 30 minutes with no live set, no reserved suspension, and no in-flight capture is reclaimed, and the old token is not reissued. A capacity miss removes no set that is still inside its idle window, including a set reserved by a cancelled close. An in-flight client timeout can still insert one unreachable set; that residual waits for idle expiry, release, or process end. An already purged set returns `WORKING_SET_NOT_FOUND`. `WORKING_SET_EXPIRED` is only the owning token observing a record that is still stored.

### Policy and protocol

- Add read policy 8 to the CompilerHost. Dispatch on the number. Do not route policy 8 through the policy 6 entry.
- Leave `BridgeProtocol.ReadPolicyFor` returning 6 for protocols 32, 33, and 34.
- Add 34 only by explicit membership on every support predicate that currently accepts 33, including generated write. `SupportsGeneratedCSharpWrite` becomes `{33, 34}`.
- Reject unknown 35.
- The CAP-0020 output schema continues to accept `policy_version` 3 or 6 only. Policy 8 is legal only on the new tool's schema.

### Assistant

A dedicated admission, separate from `AssistantReadToolPolicy` and from the write facade. It stays in D.1.0b.1. It accepts this tool only when all four hints are present and match, and the argument set is exactly `document_id`, `source`, and optional `source_set_id`. BIM-IT injects `instance_id` and the conversation's `document_id` under the same single-document rule CAP-0022 uses for select. The model cannot pass `session_token`.

`AssistantMcpToolDescriptor` does not carry `IdempotentHint` today, and `McpAssistantToolSession.InitializeAsync` does not copy it. D.1.0b.1 adds the field and copies `tool.Annotations?.IdempotentHint`. Admission tests, all automated:

- `readOnlyHint` false, `destructiveHint` false, `idempotentHint` false, `openWorldHint` false, exact name and arguments: admitted.
- Any of the four hints null: rejected.
- `idempotentHint` true, including a descriptor that otherwise matches: rejected.
- The read facade still rejects the tool because `readOnlyHint` is false.
- The UI-interaction policy does not admit this tool, and this policy does not admit `revit_ui_interact`.

On `AssistantIpcKind.ResetConversation`, the owned session disposes its stdio client and starts a new one. The old server releases only its token. The new server draws a new token. External clients are other processes and are not released. The test uses two tokens in one registry: New Chat drops the Assistant token's sets and leaves the other token's sets in place. An insert that arrives after release does not recreate the released token's set.

### Budgets that stay put

`CSharpQueryLimits.LoopCharges` 10,000, `MaxNodes` 1,024, `MaxDepth` 8, `MaxSerializedCharacters` 16,000, source ceiling 8,000, compiler timeout 30 seconds, C# tool deadline 40 seconds, capability deadline 15 seconds, Assistant turn 360 seconds, interact bound 2,000. The host charges one loop charge per element it visits while staging.

## Tradeoffs

| Choice | What it costs | What it protects |
| --- | --- | --- |
| New tool instead of a side effect on `revit_run_csharp_query` | `tools/list` becomes 27 in D.1.0b.1. One more schema. | The read tool stays read-only. Clients can allow-list capture separately. |
| Policy 8 instead of extending policy 6 | A compiler dispatch case and a new cache-key input. | Protocol 32 and 33 reads compile exactly as they do today. |
| Protocol 34 includes write policy 7 | `SupportsGeneratedCSharpWrite` grows from `{33}` to `{33, 34}`. | A client that negotiates the new high version does not lose preview and apply. |
| Session token minted by the stdio server process | A killed server leaks sets until idle expiry. An external client that never restarts its process keeps one token across its own chats. | Assistant New Chat rotates only that process's token. Two MCP clients in one Revit process do not read each other's sets. |
| Immutable sets, no in-place replace | A refinement is a new set and consumes a slot. | Publication stays one insert. A failed refinement cannot strip a published set. |
| 10,000-member cap equal to the loop budget | A capture that also walks the same elements in source can still hit `CSHARP_QUERY_BUDGET_EXCEEDED`. | The slice does not raise the budget the Block D review refused to raise. |
| 30-minute idle TTL, renewed only by a successful reuse | A set that is not reused for 30 minutes must be captured again. The model cannot pass a longer lifetime. | Active reuse keeps the snapshot. Wall-clock changes do not extend it. A failed call does not renew it. |
| No select and no write in D.1.0b.1 | The agent still cannot push a large set onto the Revit selection or into an approval in this slice. | Selection and approval stay on their accepted tools. A set larger than 2,000 refs is not forced through CAP-0022. |
| Assistant admission inside D.1.0b.1 | The Assistant policy surface grows by one tool. | The client that hit the inventory limit can call the tool. The read facade does not have to start trusting non-read-only tools. |

## Risks

- **Orphan slot.** A call that finishes after the client has timed out inserts a set the client never sees. One slot, until expiry. There is no list API to recover the id. The test for this residual is a unit test that completes the work item after the token is cancelled past `TryBegin`, and asserts the entry exists and is not enumerable.
- **Shared stdio process.** Claude Desktop and the Assistant are different processes and different tokens. Assistant New Chat rotates the Assistant token. An external client that keeps one process across its own chats still has one token, because it does not send BIM-IT New Chat. The contract does not invent a conversation id that client does not send.
- **Policy 6 is not live-validated.** Policy 8 adds parameters on top of that entry. Automated tests can prove the entry shape. They cannot prove linked capture inside Revit. D.1.0b.1 does not claim that proof.
- **Visibility.** A linked working set is not evidence that those walls are visible in the active view. The tool description and the Assistant description say the set is the staged snapshot.
- **Budget shape.** One host walk of a whole-link wall collection fits under 10,000 charges only when the body does not also walk those elements. A nested parameter walk still fails `CSHARP_QUERY_BUDGET_EXCEEDED` and publishes nothing. That failure is the existing contract, not a defect in the registry.
- **Digest misuse.** `membership_sha256` lets a local harness compare a snapshot with a fresh computation. It is not a completeness verdict by itself, which is the Block D rule: a matching count with an unverified digest is not completeness. The field does not publish the identities.
- **Write creep.** A later author can be tempted to pass `capturedHost` into a transaction. Policy 7 does not have that parameter. Review of D.1.0b.1 rejects any write-policy diff.

## Acceptance criteria for D.1.0b.1

Automated. No live Revit. No company model. No published identities.

1. A host capture of more than 50 elements and at most 10,000 elements returns `working_set.member_count` equal to the distinct host identities, a `set_id` of the `ws1.` shape, and a `result` that contains no identity string. The copier node count stays within 1,024. The selection recorded before the call equals the selection recorded after it.
2. A linked capture stores ADR-0032 refs. Two link instances with the same linked `UniqueId` produce two members. A bare `UniqueId` staged as a host ref for a linked element fails `WORKING_SET_MEMBER_REJECTED` and leaves the registry unchanged.
3. A second call with `source_set_id` returns an aggregate in `result` and `source_set.member_count`, and the result JSON does not contain the member strings. `source_set.expires_at` is 30 minutes after that success. The stored member list and digest are unchanged. A derivative `captureMembers` in that call inserts a second set and leaves the first set's members intact. A call that fails `WORKING_SET_STALE` or `CSHARP_QUERY_RESULT_TOO_LARGE` leaves the previous deadline unchanged.
4. `CSHARP_QUERY_RESULT_TOO_LARGE`, `CSHARP_QUERY_BUDGET_EXCEEDED`, `CSHARP_QUERY_POLICY_REJECTED`, and a cancel that hits the item before `TryBegin` each leave the registry unchanged.
5. A source-fingerprint change between capture and reuse returns `WORKING_SET_STALE` and does not resolve the member under the new fingerprint. A deleted host member does the same with `host_element_not_found`.
6. A different session token, and a different `document_id`, cannot read the set. The other session receives `WORKING_SET_NOT_FOUND`, including when the set is idle-expired. The owning session, after 30 minutes without a successful reuse, receives `WORKING_SET_EXPIRED` while the record is still stored, and `WORKING_SET_NOT_FOUND` for that id once the record has been purged. A successful reuse at 29 minutes returns a new `expires_at` and the set still resolves. Filling all 16 process set slots returns `WORKING_SET_CAPACITY` and leaves the existing sets in place. A malformed token is not issued and returns `WORKING_SET_NOT_FOUND`. Release rejects a later publication of that token with `WORKING_SET_NOT_FOUND` and does not recreate the set. Sixteen abandoned leases do not keep their slots after 30 minutes with no live set. The next issue succeeds, and the old tokens cannot publish or read the old sets. Two Revit instances receive two leases. A server that released its lease does not open it again.
7. Successful document close drops the sets for that `document_id` and does not release the lease. A cancelled close restores every still-valid suspended set. Publications made while the close is suspended cannot consume the reserved capacity. A set whose lease was released during the suspension is not restored.
8. A host whose highest version is 33 does not advertise protocol 34, and a connection negotiated at 33 rejects `revit.capture_working_set` before compile. A connection negotiated at 34 still runs `revit.run_csharp_query` at policy 6 and `revit.preview_csharp_write` at policy 7. Policy 3 and policy 6 compiler fixtures keep their current outcomes.
9. `revit_run_csharp_query` metadata remains `ReadOnly` true and `OpenWorld` false. The new tool's metadata is the four annotations in the contract. The Assistant descriptor carries `IdempotentHint`. The read policy still rejects the new tool. The dedicated admission accepts only the four explicit false hints and the exact arguments, and rejects a null `IdempotentHint`, a true `IdempotentHint`, and `revit_ui_interact`. Assistant New Chat drops only the Assistant token's sets.
10. `Document.IsModifiable` true, a family document, and a `document_id` mismatch fail on the existing document-gate codes and publish nothing.

Live Revit validation uses a disposable model. It records counts, match or mismatch of digests, error codes, and durations. It does not record document titles, paths, `element_ref` values, `linked_element_ref` values, or digest hex. It does not rerun the 2026-12-15 company-model procedure as the acceptance gate for this slice. The procedure is [D1_0B1_WORKING_SETS_LIVE_VALIDATION.md](D1_0B1_WORKING_SETS_LIVE_VALIDATION.md). It is prepared and has not been run. Dave's authorization is required before Revit 2026.5 is opened.

## Product Owner acceptance

Dave accepted this revision on 2026-12-15:

- 30-minute idle expiry, renewed only after a successful reuse, with the new `expires_at` returned. No model-controlled lifetime.
- Caps of 8 sets per session per document, 16 per Addin process, and 10,000 members per set. No silent eviction of a valid set.
- Explicit drop as D.1.0b.2, immediately after capture and reuse.
- Dedicated Assistant admission inside D.1.0b.1, including the `IdempotentHint` projection and New Chat token rotation.
- A session token is admitted only by the first successful publication. A malformed token is rejected with `WORKING_SET_NOT_FOUND` and writes no tombstone. Release rejects that token for later publication, including when release happens before any set exists. Session bookkeeping retains at most 16 released-token tombstones. An already purged set returns `WORKING_SET_NOT_FOUND`.

Tech Lead review of the implementation replaced the epoch and tombstone mechanism with an Addin-issued lease. The accepted caps, the 30-minute idle rule, the ban on silent eviction of a valid set, and the rule that a released token cannot publish again stay. A lease idle for 30 minutes with no live set, no reserved suspension, and no in-flight capture is reclaimed, so an abandoned client cannot fill the 16 session slots permanently. The old token is not reissued. A cancelled close keeps the capacity of each still-valid suspended set.

Policy 8, protocol 34, the CAP-0020 result bounds, immutable membership, fresh resolution, linked ownership, and the existing write-approval guarantees stay as specified. This note does not implement any of it.
