# D.1.0b Working Sets roadmap

- Status: Proposed with [ADR-0038](adr/ADR-0038-temporary-working-sets.md). Documentation only. No implementation is authorized until that ADR is accepted.
- Date: 2026-12-15
- Baseline: `79c8ea1290127eaefdd6cd32dc60dde722704488`
- Parent: [BLOCK_D_QUERY_PERFORMANCE.md](BLOCK_D_QUERY_PERFORMANCE.md)

ADR-0038 is the decision. This note is the implementation sequence, the slice contract, and the acceptance bar. It does not add a tool, a protocol, or a policy.

## Sequence

| Slice | State | What it contains |
| --- | --- | --- |
| D.1.0b.0 | This proposal, in review | ADR-0038 and this roadmap. |
| D.1.0b.1 | Not started. Requires acceptance of ADR-0038. | The minimal vertical slice: registry, read policy 8, Bridge protocol 34, `revit_capture_working_set`, Assistant admission of that one tool, automated tests. |
| D.1.0b.2 | Not started. Separate decision. | Explicit drop, select-by-set through CAP-0022, and write-from-set through the frozen intent. Each is its own review. |
| D.1.0a implementation | Still not committed. | The compiled host-inventory candidate. It waits until working sets exist, and then it publishes into the same registry or it stays a candidate. |

D.1.0b.1 does not raise a budget, a timeout, or the 2,000-reference interact bound. It does not run live Revit. The Block D scenarios already measured on 2026-12-15 are not rerun for D.1.0b.0 or D.1.0b.1.

## D.1.0b.1 contract

### Tool

`revit_capture_working_set`

MCP arguments: `document_id` (required), `source` (required, 1 to 8,000 characters), `source_set_id` (optional), `instance_id` (optional, existing routing rule). Unknown fields are rejected. `session_token` is not an argument.

Annotations: `readOnlyHint` false, `destructiveHint` false, `idempotentHint` false, `openWorldHint` false. All four are explicit. A missing hint fails Assistant admission.

Bridge method: `revit.capture_working_set` on protocol 34 only. The Bridge request adds `session_token`, set by the Server from the token it minted at process start. The release method is `revit.release_working_sets` with that token and no document id. It drops every set for the token.

### Result

On success the structured result keeps the CAP-0020 evidence fields (`result`, `source_sha256`, `cache_key`, `policy_version`, `revit_api`, `compile_outcome`, `duration_ms`, `result_characters`) and adds:

| Field | When |
| --- | --- |
| `policy_version` | 8 |
| `working_set` | A set was inserted. `set_id`, `member_count`, `host_count`, `linked_count`, `expires_at`, `membership_sha256`. |
| `source_set` | A source set was bound. `member_count`, `host_count`, `linked_count`, `membership_sha256`. |

`result` is the generated return value. `working_set` is the published snapshot. Neither field contains member identities.

### Errors

Existing CAP-0020 codes stay on their current paths (`CSHARP_QUERY_DISABLED`, `INVALID_CSHARP_QUERY`, `CSHARP_QUERY_API_UNSUPPORTED`, `CSHARP_QUERY_POLICY_REJECTED`, `CSHARP_QUERY_COMPILE_FAILED`, `CSHARP_QUERY_COMPILER_FAILED`, `CSHARP_QUERY_DOCUMENT_NOT_READY`, `CSHARP_QUERY_BUDGET_EXCEEDED`, `CSHARP_QUERY_EXECUTION_FAILED`, `CSHARP_QUERY_INVALID_RESULT`, `CSHARP_QUERY_RESULT_TOO_LARGE`). Each of them publishes nothing.

| Code | When |
| --- | --- |
| `WORKING_SET_NOT_BOUND` | The call neither staged a capture nor bound a source set. |
| `WORKING_SET_CAPTURE_REPEATED` | `captureMembers` was invoked twice. |
| `WORKING_SET_MEMBER_REJECTED` | A visited element failed the host or linked identity rule. `details.reason` plus `failing_count`. |
| `WORKING_SET_CAPACITY` | The set, the session-document slot, or the process slot would exceed the ADR-0038 caps. |
| `WORKING_SET_NOT_FOUND` | Unknown id, malformed id, or a session that does not own the set. Same message for all three. |
| `WORKING_SET_EXPIRED` | The owning session presented a set past its monotonic lifetime. |
| `WORKING_SET_DOCUMENT_MISMATCH` | The set belongs to this session and to a different `document_id` than the active document. |
| `WORKING_SET_STALE` | Reuse could not resolve every member. `details.reason` plus `failing_count`. The set remains. |
| `BRIDGE_PROTOCOL_INCOMPATIBLE` | The negotiated protocol is below 34. Nothing is compiled and nothing is published. |

Errors omit source text, member identities, paths, link fingerprints, and stack traces.

### Publication

Follow ADR-0038 section 8. The registry insert is one locked update after the copier accepts the return value. A failure on any earlier step discards the stage. An in-flight client timeout can still insert one unreachable set; that residual is accepted and covered by expiry.

### Policy and protocol

- Add read policy 8 to the CompilerHost. Dispatch on the number. Do not route policy 8 through the policy 6 entry.
- Leave `BridgeProtocol.ReadPolicyFor` returning 6 for protocols 32, 33, and 34.
- Add 34 only by explicit membership on every support predicate that currently accepts 33, including generated write. `SupportsGeneratedCSharpWrite` becomes `{33, 34}`.
- Reject unknown 35.
- The CAP-0020 output schema continues to accept `policy_version` 3 or 6 only. Policy 8 is legal only on the new tool's schema.

### Assistant

A dedicated admission, separate from `AssistantReadToolPolicy` and from the write facade. It accepts this tool only when the four annotations match and the argument set is exactly `document_id`, `source`, and optional `source_set_id`. BIM-IT injects `instance_id` and the conversation's `document_id` under the same single-document rule CAP-0022 uses for select. The model cannot pass `session_token`.

### Budgets that stay put

`CSharpQueryLimits.LoopCharges` 10,000, `MaxNodes` 1,024, `MaxDepth` 8, `MaxSerializedCharacters` 16,000, source ceiling 8,000, compiler timeout 30 seconds, C# tool deadline 40 seconds, capability deadline 15 seconds, Assistant turn 360 seconds, interact bound 2,000. The host charges one loop charge per element it visits while staging.

## Tradeoffs

| Choice | What it costs | What it protects |
| --- | --- | --- |
| New tool instead of a side effect on `revit_run_csharp_query` | `tools/list` becomes 27 in D.1.0b.1. One more schema. | The read tool stays read-only. Clients can allow-list capture separately. |
| Policy 8 instead of extending policy 6 | A compiler dispatch case and a new cache-key input. | Protocol 32 and 33 reads compile exactly as they do today. |
| Protocol 34 includes write policy 7 | `SupportsGeneratedCSharpWrite` grows from `{33}` to `{33, 34}`. | A client that negotiates the new high version does not lose preview and apply. |
| Session token minted by the stdio server process | Two chats in one server process share sets. A killed server leaks sets until expiry. | Two MCP clients in one Revit process do not read each other's sets. The pipe is not mistaken for a session. |
| Immutable sets, no in-place replace | A refinement is a new set and consumes a slot. | Publication stays one insert. A failed refinement cannot strip a published set. |
| 10,000-member cap equal to the loop budget | A capture that also walks the same elements in source can still hit `CSHARP_QUERY_BUDGET_EXCEEDED`. | The slice does not raise the budget the Block D review refused to raise. |
| 30-minute monotonic TTL | A person who leaves and comes back after 30 minutes recaptures. | Sets cannot outlive the conversation by hours, and wall-clock changes cannot extend them. |
| No select and no write in D.1.0b.1 | The agent still cannot push a large set onto the Revit selection or into an approval in this slice. | Selection and approval stay on their accepted tools. A set larger than 2,000 refs is not forced through CAP-0022. |
| Assistant admission inside D.1.0b.1 | The Assistant policy surface grows by one tool. | The client that hit the inventory limit can call the tool. The read facade does not have to start trusting non-read-only tools. |

## Risks

- **Orphan slot.** A call that finishes after the client has timed out inserts a set the client never sees. One slot, until expiry. There is no list API to recover the id. The test for this residual is a unit test that completes the work item after the token is cancelled past `TryBegin`, and asserts the entry exists and is not enumerable.
- **Shared stdio process.** Claude Desktop and the Assistant are different processes and different sessions. Two conversations inside one of those processes are one session if the client keeps the server alive. The contract says so. It does not invent a conversation id the client does not send.
- **Policy 6 is not live-validated.** Policy 8 adds parameters on top of that entry. Automated tests can prove the entry shape. They cannot prove linked capture inside Revit. D.1.0b.1 does not claim that proof.
- **Visibility.** A linked working set is not evidence that those walls are visible in the active view. The tool description and the Assistant description say the set is the staged snapshot.
- **Budget shape.** One host walk of a whole-link wall collection fits under 10,000 charges only when the body does not also walk those elements. A nested parameter walk still fails `CSHARP_QUERY_BUDGET_EXCEEDED` and publishes nothing. That failure is the existing contract, not a defect in the registry.
- **Digest misuse.** `membership_sha256` lets a local harness compare a snapshot with a fresh computation. It is not a completeness verdict by itself, which is the Block D rule: a matching count with an unverified digest is not completeness. The field does not publish the identities.
- **Write creep.** A later author can be tempted to pass `capturedHost` into a transaction. Policy 7 does not have that parameter. Review of D.1.0b.1 rejects any write-policy diff.

## Acceptance criteria for D.1.0b.1

Automated. No live Revit. No company model. No published identities.

1. A host capture of more than 50 elements and at most 10,000 elements returns `working_set.member_count` equal to the distinct host identities, a `set_id` of the `ws1.` shape, and a `result` that contains no identity string. The copier node count stays within 1,024. The selection recorded before the call equals the selection recorded after it.
2. A linked capture stores ADR-0032 refs. Two link instances with the same linked `UniqueId` produce two members. A bare `UniqueId` staged as a host ref for a linked element fails `WORKING_SET_MEMBER_REJECTED` and leaves the registry unchanged.
3. A second call with `source_set_id` returns an aggregate in `result` and `source_set.member_count`, and the result JSON does not contain the member strings. A derivative `captureMembers` in that call inserts a second set and leaves the first set intact.
4. `CSHARP_QUERY_RESULT_TOO_LARGE`, `CSHARP_QUERY_BUDGET_EXCEEDED`, `CSHARP_QUERY_POLICY_REJECTED`, and a cancel that hits the item before `TryBegin` each leave the registry unchanged.
5. A source-fingerprint change between capture and reuse returns `WORKING_SET_STALE` and does not resolve the member under the new fingerprint. A deleted host member does the same with `host_element_not_found`.
6. A different session token, and a different `document_id`, cannot read the set. The other session receives `WORKING_SET_NOT_FOUND`. The owning session, after the monotonic clock advances 30 minutes, receives `WORKING_SET_EXPIRED`.
7. Successful document close drops the sets for that `document_id`. A cancelled close restores them.
8. A host whose highest version is 33 does not advertise protocol 34, and a connection negotiated at 33 rejects `revit.capture_working_set` before compile. A connection negotiated at 34 still runs `revit.run_csharp_query` at policy 6 and `revit.preview_csharp_write` at policy 7. Policy 3 and policy 6 compiler fixtures keep their current outcomes.
9. `revit_run_csharp_query` metadata remains `ReadOnly` true and `OpenWorld` false. The new tool's metadata is the four annotations in the contract. The Assistant read policy still rejects the new tool. The dedicated admission accepts it and rejects a descriptor with any other annotation or any extra argument.
10. `Document.IsModifiable` true, a family document, and a `document_id` mismatch fail on the existing document-gate codes and publish nothing.

Live Revit validation, when the Product Owner later asks for it, uses a disposable model. It records counts, match or mismatch of digests, error codes, and durations. It does not record document titles, paths, `element_ref` values, `linked_element_ref` values, or digest hex. It does not rerun the 2026-12-15 company-model procedure as the acceptance gate for this slice.

## What review can still change

The 30-minute lifetime and the slot caps (8 and 16). ADR-0038 puts the dedicated Assistant admission inside D.1.0b.1; review can pull that admission into a later slice and leave the first implementation to external MCP clients. The capture boundary, the session rule, the immutable snapshot, and the decision to keep membership out of the result copier are the architecture this review is asked to accept or send back.
