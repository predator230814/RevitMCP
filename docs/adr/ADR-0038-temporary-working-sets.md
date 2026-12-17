# ADR-0038: Temporary working sets

- Status: **Accepted** on 2026-12-15. Dave, the Product Owner, accepted this revised configuration, including the session-token outcomes in section 5: a released token cannot publish again, a malformed token is `WORKING_SET_NOT_FOUND`, and an already purged set is `WORKING_SET_NOT_FOUND`. Tech Lead review of the implementation replaced epoch and tombstone bookkeeping with an Addin-issued lease. The accepted caps, the 30-minute idle rule, and that non-resurrection rule are unchanged. D.1.0b.1 is implemented. Tech Lead review accepted the lease and the delayed-failure correction. Admission also closes when shutdown is cancelled while waiting for the session lock, and an open already in progress does not keep the token it receives after that. Live validation is prepared and was not run. The acceptance record itself did not add a registry, tool, budget, policy, or production-code change.
- Date: 2026-12-15
- Baseline: `79c8ea1290127eaefdd6cd32dc60dde722704488` (`79c8ea1` on `main`). Accepted against `41e45a159babd66fa1e6087f0fc6c8b85ae5323b` (`41e45a1` on `main`).
- Product Owner: Dave approved the D.1.0b direction in [BLOCK_D_QUERY_PERFORMANCE.md](../BLOCK_D_QUERY_PERFORMANCE.md) and accepted this ADR on 2026-12-15.
- Extends: [ADR-0006](ADR-0006-document-and-element-reference-identity.md) (host identity), [ADR-0032](ADR-0032-linked-model-element-identity-read-and-interaction.md) (linked identity)
- Preserves: [ADR-0028](ADR-0028-bounded-generated-csharp-read-executor.md), [ADR-0029](ADR-0029-controlled-generated-csharp-write-executor.md), [ADR-0030](ADR-0030-trusted-revit-execution-context-for-generated-write.md), [ADR-0031](ADR-0031-transient-revit-ui-interaction.md), [ADR-0033](ADR-0033-linked-execution-context-for-generated-write.md), [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md), [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md)
- Roadmap: [D1_0B_WORKING_SETS_ROADMAP.md](../D1_0B_WORKING_SETS_ROADMAP.md)

## Context

Agents can already search a host document and a loaded link, but they cannot keep a large result. [ADR-0005](ADR-0005-agent-context-and-token-efficiency.md) requires filters, limits, and explicit truncation so a query stays inside the model context. [ADR-0006](ADR-0006-document-and-element-reference-identity.md) then says an `element_ref` is only meaningful with its `document_id`. Those two rules together mean a later call can use a reference only when the model still has it.

The Block D live record shows why that fails for inventory and linked-wall work. Bounded pages of 50 identities can walk a host view inventory and a host sheet inventory, and one page of a whole-link wall inventory. Identity completeness against the local digests was not verified. Linked visibility was not verified. The record is in [BLOCK_D_QUERY_PERFORMANCE.md](../BLOCK_D_QUERY_PERFORMANCE.md). This ADR does not repeat project numbers, document ids, digests, or element identities from that run, and it does not rerun it.

The caps that force the paging are unchanged and are not a proposal to raise them:

- `revit_query_elements` returns at most 100 `element_refs` and has no cursor.
- [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md) copies the return value through `CSharpQueryResultCopier`: 1,024 nodes, depth 8, 16,000 characters, and no partial result. The root container is not a node. Each list element is a node. A list of thousands of identity strings fails `CSHARP_QUERY_RESULT_TOO_LARGE`.
- The read loop budget is `CSharpQueryLimits.LoopCharges` = 10,000. One charge per entry of a rewritten `for`, `foreach`, `while`, or `do` body. LINQ method calls are not rewritten.
- Generated read and generated write stay on the existing deny lists. Read policies are 3 and 6. Write policy is 7.

A working set here is a temporary, provider-neutral collection of element identities. It is not a Revit workset and it is not `project.user_worksets`.

## Decision drivers

- Any MCP client can use the set. The mechanism does not depend on BIM-IT Assistant or on a model vendor.
- Membership is captured inside the trusted Revit execution boundary. It does not travel through the current C# JSON result copier, and it does not travel through the model.
- Stored values are immutable identities. Live Revit objects stay inside the call that captured or resolved them.
- Host members use ADR-0006 `element_ref`. Linked members use ADR-0032 `linked_element_ref`, including link-instance ownership. A bare linked `UniqueId` is not a member.
- A pipe connection is not an MCP client session. Session ownership has to match the connection lifetime that the code actually has.
- Publication of a set is atomic. A failed, rejected, or cancelled capture leaves no set.
- A captured set is a snapshot. A live query result is a different thing.
- Capture and reuse leave the Revit selection unchanged. [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md) remains the only selection writer.
- Membership is not approval. [ADR-0008](ADR-0008-controlled-write-safety-model.md), [ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md), and the frozen write context in [ADR-0030](ADR-0030-trusted-revit-execution-context-for-generated-write.md) and [ADR-0033](ADR-0033-linked-execution-context-for-generated-write.md) stay as they are.
- Existing C# budgets, deny lists, local opt-in, and protocol 33 behavior stay in force.

## Options considered

### Capture mechanisms

**A. Page identities through the model, and let the client remember them.** This is the Block D procedure. Each page fits the copier. The model has to carry every identity into the next turn. A whole-link wall inventory does not finish that way in one workflow, and a host inventory finishes only as many bounded pages. Rejected as the retention mechanism.

**B. Raise the copier caps and return every identity in one `revit_run_csharp_query` result.** The list would still enter the model context, which is the cost ADR-0005 and ADR-0006 already refused for unbounded queries. It also raises a budget this program has refused to raise. Rejected.

**C. Have the MCP Server append pages into its own list.** Membership would still cross the Bridge and the model on every page. The Server process does not hold live Revit documents and cannot apply the ADR-0032 ownership rule at capture time. Rejected.

**D. A compiled read operation that both inventories and retains.** [ADR-0027](ADR-0027-layered-revit-capability-admission.md) item 4 still governs a specialized inventory. Block D puts the working-set architecture ahead of that operation. A later compiled operation may publish into the registry this ADR defines. This slice does not add that operation. Deferred, not rejected as a future publisher.

**E. A trusted host delegate, invoked by bounded C# inside EXEC-0001, copies identities into an Addin registry before the result copier runs.** The copier sees only the small return value. The Bridge carries a set id and counts. The model never receives the member list. Accepted.

### Session ownership

The connection lifetime was inspected in the current code, on the baseline above.

- Every capability application service, including `RunCSharpQueryApplicationService`, opens a `NamedPipeBridgeClient` with `ConnectAsync`, performs one handshake, invokes its RPC, and disposes the client. `DisposeAsync` closes the pipe. Capture stays on that one connection: when the server does not already hold a lease for the instance, it calls `revit.open_working_set_session` and then `revit.capture_working_set` before dispose. It does not keep the pipe open between tool calls.
- `BridgeHandshakeService` selects the highest protocol both sides list, and stores it on that connection. `StreamJsonRpcBridgeAdapter` reads that connection-local version when it chooses the read policy.
- [EXEC-0001](../execution/EXEC-0001-revit-execution-queue.md) allows many bridge connections to enqueue on one Revit dispatcher. Cancellation removes a queued item that has not started. `RevitExecutionQueue` unregisters that cancellation when the item starts, and does not interrupt Revit work that has already entered the external event.
- The MCP server is the stdio host in `ServerHost` (`WithStdioServerTransport`). One client launch is one server process. This product does not use a streamable-HTTP MCP session id.

**S1. Treat the pipe as the session.** A set would die at the end of the call that created it, which is before the next tool call. Rejected. A pipe connection is not an MCP client session.

**S2. One document-scoped name, shared by every client of that Revit process.** Two agents that both capture "views" would overwrite or read each other. Block D requires session isolation as well as document isolation. Rejected.

**S3. Possession of an unguessable set id, with no session check.** A set id that appears in another client's transcript would resolve. Document binding would still hold. Session isolation would not. Rejected as the ownership rule.

**S4. The Addin registry keys each set by a session lease the Addin issued for one MCP Server process and one Revit instance, plus `document_id`, plus the set id.** The token is attached on the Bridge request for this capability and is never part of the MCP schema, the tool result, or the model context. A different server process has a different token. The same server process has a different token for each Revit instance. Accepted. The earlier epoch-and-tombstone form of this rule is replaced. A released token is still never reissued, and an abandoned lease no longer holds its slot after the idle window.

What S4 does not provide by itself: stdio gives no conversation id. A killed server process does not run a release hook; its sets remain until idle expiry, document close, or Revit shutdown. The named-pipe ACL (`PipeOptions.CurrentUserOnly` in `JsonRpcFactory`) remains the trust boundary. The session token separates MCP server processes that can already speak to the pipe. It is not a new user authentication.

`AssistantHost` keeps one `McpAssistantToolSession` for the process. `ResetConversation` clears the transcript, attachment, proposals, and provider conversation, and it does not dispose that session. Without a further rule, New Chat would keep the previous chat's sets. Section 5 defines token rotation for that path. An external MCP client is a different server process and a different token. Rotation of the Assistant token does not release it. An external client that keeps one process across its own chats still has one token, because that client does not send BIM-IT New Chat.

### MCP tool contract

Tool annotations are the MCP `ToolAnnotations` of specification 2025-06-18. `readOnlyHint: true` means the tool does not modify its environment. The default is false. `destructiveHint` is meaningful only when the tool is not read-only, and its default is true. Annotations are hints. This product still sets them to match behavior, because `AssistantReadToolPolicy` admits a tool only when `readOnlyHint` is true and `openWorldHint` is false. `revit_run_csharp_query` is registered with `ReadOnly = true` and `OpenWorld = false`.

**T1. Publish a set as a side effect of `revit_run_csharp_query` and leave `readOnlyHint` true.** The registry write modifies the tool's environment. The hint would be false. The Assistant read policy would keep treating the tool as a pure read. Rejected.

**T2. Flip `readOnlyHint` on `revit_run_csharp_query`.** Annotations are static per tool. Every query, including one that stores nothing, would leave the Assistant read policy. Clients that allow-list the read tool would inherit a retaining side effect. Rejected.

**T3. A new tool, with honest annotations, leaving `revit_run_csharp_query` unchanged.** The new tool can add a registry entry, so `readOnlyHint` is false. It does not change the Revit model, the selection, or an existing set, so `destructiveHint` is false (the default would otherwise say the tool is destructive). A second call with the same arguments mints a new set id when it captures, so `idempotentHint` is false. The domain is the local Revit process, so `openWorldHint` is false. Accepted.

**T4. Expose the set as an MCP resource.** Resource listing would enumerate sets. The intent store already refuses listing, prefix search, and "recent" lookup. Capture still needs a tool that runs inside Revit. Rejected for this slice.

## Decision

### 1. A working set is an immutable snapshot of identities

A working set is an Addin-owned record of element identities captured during one successful call. It is temporary. It is not written into the Revit model, the ADR-0003 registration file, or a durable database. The process starts with an empty registry. Restart does not restore sets.

The set is immutable after publication. A later capture publishes a new set. There is no in-place insert, remove, or replace of members. The Block D word "replacing" is a new capture. Idle renewal changes the deadline only. The previous set stays until explicit drop, idle expiry, document close, session release, or process end. A valid set is never removed to free a capacity slot.

### 2. The Addin owns the registry

The registry lives in the Revit add-in process, beside `OpenDocumentIdentityService` and the ADR-0032 link-handle table. The MCP Server and the Bridge are the only way a client reaches it. The Server routes and injects the session token. The Bridge carries the RPC. Neither stores membership.

The registry retains strings, counts, timestamps, and the membership digest. It does not retain `Document`, `Element`, `Reference`, `ElementId`, a file path, a link path, or a source-fingerprint value as a separate field. The ADR-0032 handle already binds the linked identity to the source fingerprint. Live objects exist only inside the EXEC-0001 call that captures or resolves.

### 3. Member identity

Each member is one of:

- a host member: the ADR-0006 `element_ref` of an element whose `Document` is the active host document;
- a linked member: the ADR-0032 `linked_element_ref` of a whole element that passes ADR-0032 section 2 for the `(RevitLinkInstance, Element)` pair at capture time.

A host `RevitLinkInstance` is a host member. It does not expand into the linked document. Walls inside that link are linked members, each with their own linked reference, so two instances of one link stay distinct.

Capture rejects the whole call, and publishes nothing, when any visited element fails those rules. The host does not skip the bad element and keep the rest. Null elements fail the call. Linked element types, nested links, and pairs that fail the ownership rule fail the call with `WORKING_SET_MEMBER_REJECTED` and a reason from the existing linked vocabulary. The error carries a failing count and no identity, path, or fingerprint.

Duplicate identities collapse to one member. The digest is order-independent: SHA-256, lowercase hex, of the UTF-8 bytes of the stored identity strings sorted with ordinal comparison and joined with `\n`. Host and linked identities are different strings. The digest is returned on the set summary so a later local comparison can be done without returning the identities. This ADR does not claim the Block D digests were compared.

### 4. Document binding

Every set stores the ADR-0006 `document_id` of the active project document at capture. Reuse requires all of the following:

- the request `document_id` matches the active document, under the existing document gate (`document_mismatch` when it does not);
- the set's stored `document_id` is that same id;
- the session token matches.

A set captured in one open document is not resolved against another. Close and reopen assign a new `document_id` (ADR-0006). Old sets do not follow the new id.

Successful document close drops every set for that `document_id`, using the same two-phase Closing/Closed correlation as `DocumentCloseIdentityCleanup`: detach while the document is still valid, forget after a successful close, restore after a cancelled or failed close. A cancelled close leaves the sets in place.

### 5. Session ownership

The Addin issues a session lease when the MCP Server calls `revit.open_working_set_session`. The lease is 32 bytes from the cryptographic random source already used for intent refs, lowercase hex, 64 characters. The Server stores one lease for each Revit instance it is talking to. The token is not an MCP argument, not a tool result, and not written to the turn log. A token issued for one Revit instance is unknown on another instance.

The Server attaches that instance's lease to the Bridge capture request. Existing MCP schemas gain no field. The MCP schema rejects unknown fields, so the model cannot supply the token. The Server overwrites the Bridge field from the lease it holds. It does not mint the token.

The Addin looks up a set by the exact session token, the exact `document_id`, and the exact set id. Lookup order and the expired-versus-not-found split are in section 6. There is no list, prefix, or "recent sets" operation.

On server shutdown the Server closes lease admission before it waits for the session lock, including when that wait is cancelled. An open that was already admitted does not keep the token it receives after shutdown has begun. That token is released and is not cached. The Server sends one release RPC for each lease it still holds, on that instance's pipe, and it opens no lease after shutdown starts. It does not open a lease in order to release it, and it does not send one instance's token to another instance. Release drops only entries stored under that token. Revit process shutdown drops every lease. Successful document close drops every set for that `document_id`, whichever token owns it, and does not release the lease. A server process that dies without the release leaves its sets until idle reclaim, document close, or Revit shutdown.

### New Chat rotates the Assistant token

`AssistantHost.RunAsync` constructs `ownedSession` once. The `ResetConversation` branch calls `outcomes.OnNewChat`, clears documents and proposal stores, and calls `runtime.ResetConversationAsync`. The MCP client stays up.

D.1.0b.1 changes that branch. The owned session disposes its current stdio client, which shuts down that server process, and then calls `InitializeAsync`, which starts a new server process. The old process releases only the leases it holds. The new process holds none. Its next capture opens a new empty lease. That is a new session. It does not reopen a lease the old process released, and it does not rebind the old sets. The `IAssistantToolSession` object the provider already holds is the same object. The tool surface is read again from the new `tools/list`.

Rotation is not a model tool and not an MCP argument. The model cannot name another client's token. Release never takes a document id alone, so sets held by Claude Desktop or Codex stay. Those clients are other stdio processes.

Before dispose, the Assistant stops admitting new calls and waits for calls already admitted, up to the existing reset budget. A call is pinned to the client that admitted it. That call cannot reach the replacement client. If rotation is cancelled or the replacement does not become ready, the previous client is disposed and is not published again. Later calls fail closed until a later rotation fully succeeds. New Chat still clears the conversation, and the status reports the MCP client not ready. The old token is not handed to another client. The race with publication is in section 8.

### Addin-issued session lease

A session token is 64 lowercase hexadecimal characters. The Addin rejects any other shape before the compiler starts and before any registry mutation. A rejected shape does not issue a lease and returns `WORKING_SET_NOT_FOUND`.

The Addin issues the lease. Issuing takes one of the 16 live lease slots immediately, before any set exists. A 17th issue returns `WORKING_SET_CAPACITY` and creates nothing. A failed capture after a successful issue holds that lease until it is abandoned, released, or the process stops. Activity starts at issue and moves only on a successful insert or a successful reuse. Entering a call does not extend the lease.

A lease is abandoned when monotonic time since its last activity is at least 30 minutes and it has no non-expired stored set, no valid reserved suspension, and no in-flight capture. Reclaim removes that lease and its expired stored sets. A call that is entering its own lease does not reclaim that lease, so the owning token can still observe `WORKING_SET_EXPIRED` while the record is stored. Another issue reclaims abandoned leases, including that one, when it needs a slot. There is no tombstone list and no epoch. The old token is not remembered and is not reissued. A later issue may use the freed slot. That later lease is empty. It does not see the old sets. Absence of the unguessable token is the denial.

Explicit release removes the lease immediately, drops its sets, and marks each of its in-flight captures denied. Finish of a denied capture inserts nothing. A later lookup, reuse, or publication for that token returns `WORKING_SET_NOT_FOUND` and inserts nothing. The message is the same message as an unknown id. Sets owned by any other token stay. Release of a token that is not a live lease, and release of a malformed token, change nothing. The same server process does not open that lease again. A new server process may open a new empty lease. It cannot present the old token, so it cannot rebind the old sets.

Before compile, Enter of a well-formed token that is not a live lease returns `WORKING_SET_SESSION_ENDED` on the bridge. That code is internal. The MCP boundary maps it to `WORKING_SET_NOT_FOUND` and does not retry the capture inside the same call. If this server process released the lease, it does not open a replacement. If the lease was reclaimed as abandoned and this process did not release it, the next capture opens a new empty lease. A late session-ended report drops the cached lease only when that report names the token still cached, so an old failure does not invalidate the replacement. After shutdown has started, including a shutdown cancelled while it waits for the session lock, this process opens no further lease. An open already in progress does not cache the token it receives after admission has closed.

Document close does not release the lease. The same lease may publish for a later `document_id` while its activity is inside 30 minutes. After that idle window, with no live set, no reservation, and no in-flight capture, the lease is reclaimed.

Capture holds at most 16 in-flight operation records. Each record is the token and the document id for a call that has entered and has not yet left. An in-flight record keeps its lease from being reclaimed. Release, purge, lookup, publication, and document-close forget share one lock. One operation examines at most 16 set records, 16 live leases, 16 in-flight records, and 16 closed-document ids.

Protocol 34 is not released. The handshake does not carry `working_set_epoch`. That field was removed before any protocol-34 release. Isolation is the per-instance lease, not an epoch inside the token.

### Bounded closed-document bookkeeping

Successful close still drops every set for that `document_id`. The registry remembers at most 16 closed document ids. Remembering every closed id for the life of the Revit process would be unbounded. When a 17th id must be remembered, the oldest id leaves the table. An in-flight capture that already entered for that id stays denied, so that call still publishes nothing. A capture that has not entered, for an id that has left the table, is not treated as closed.

Cancelled close detaches the document's sets and reserves their capacity. The reservation counts toward the 16 live sets and toward the 8 sets for that session and document, for every non-expired set whose lease is still live. A new publication cannot reuse that capacity. Restore puts back every non-expired suspended set whose lease is still live. It does not skip a set because the stored table was filled, and it does not evict another session's set. A set whose lease was released during the suspension does not count and is not restored. An expired suspended set is not restored.

### 6. Capacity, idle expiry, and stale references

Accepted constants. They are fixed in the Addin. The model cannot set them.

| Constant | Value | Why |
| --- | --- | --- |
| Members per set | 10,000 | Same number as `CSharpQueryLimits.LoopCharges`. The host charges one per visited element against that existing budget. This ADR does not raise it. |
| Live sets per session per document | 8 | Enough for a host inventory plus a handful of link inventories in one server process. |
| Live sets per Addin process | 16 | Bounds several sessions in one Revit process, and bounds expiry cleanup. |
| Live session leases | 16 | One Addin-issued lease per MCP server and Revit instance. The 17th issue is `WORKING_SET_CAPACITY` and creates nothing. An abandoned lease is reclaimed after 30 minutes with no live set, no reserved suspension, and no in-flight capture. The old token is not reissued. Explicit release frees the slot immediately, and that server does not open it again. A live set is not removed to free a lease. |
| In-flight captures | 16 | Pins a call that has entered until it leaves, so release and document close still deny that call after table cleanup. |
| Closed-document ids | 16 | Bounds close bookkeeping. An in-flight capture keeps the closed denial if its id leaves the table. |
| Idle lifetime | 30 minutes | Monotonic elapsed time, same clock split as [LIFECYCLE-0002](../lifecycle/LIFECYCLE-0002-ephemeral-write-intent-store.md). Renewed only after a successful reuse. |

Publication stores a monotonic origin and reports `expires_at` as that instant plus 30 minutes, ISO-8601 `Z`. The wall clock is not the enforcement clock. Moving it does not extend a set.

A reuse renews the origin only when the call returns success: the source set resolved, the generated method returned, `CSharpQueryResultCopier` accepted `result`, and a staged derivative, if any, was inserted. The response `source_set.expires_at` is the new deadline. Membership, digest, `document_id`, and session token stay as published. A capture that does not bind a source set does not renew any other set. A failed call, including `WORKING_SET_STALE`, a budget or copier failure, and `WORKING_SET_CAPACITY`, does not renew.

Capacity is checked after the bounded purge. The count includes stored sets still inside their idle window and valid suspended sets whose lease is still live. If the new set would exceed 8 for that session and document, or 16 for the process, or 10,000 members, the call returns `WORKING_SET_CAPACITY`, inserts nothing, and removes no set that is still inside its window. There is no oldest-set eviction. Issuing a 17th live lease is the same code and creates no lease.

Explicit drop is D.1.0b.2, the slice immediately after capture and reuse, and before select-by-set or write-from-set. Drop deletes one set owned by the calling token. It is not part of D.1.0b.1. Until drop exists, a full slot waits for idle expiry, New Chat release, document close, or process end.

Purge runs under the registry lock on lookup, publication, reuse, release, and document close. The store holds at most 16 records, counting expired records not yet removed. One purge examines at most those 16 records and removes the expired ones, except an id the owning token is presenting in this lookup. That id is classified first. There is no background sweeper and no walk of the Revit model.

Lookup of a presented id, once the request token is known:

1. A malformed set id returns `WORKING_SET_NOT_FOUND` and does not scan the registry. A token that is not 64 lowercase hexadecimal characters returns `WORKING_SET_NOT_FOUND` and does not scan or issue a lease.
2. A token that is not a live lease returns `WORKING_SET_NOT_FOUND` and does not scan membership for a distinguishing message. This covers a released token, a reclaimed token, and a token this Addin never issued. The denial does not depend on remembering the token.
3. A token that does not own that id returns `WORKING_SET_NOT_FOUND`, with the same message as an unknown id. This covers another session, an id that never existed, and an id that was already purged. Another session does not receive `WORKING_SET_EXPIRED`, including when its target is already idle-expired.
4. The owning token, with a different stored `document_id` from the active document, returns `WORKING_SET_DOCUMENT_MISMATCH`. The set stays, including when it is already idle-expired, so a later matching-document read can still observe expiry. The deadline is not renewed.
5. The owning token, presenting an id whose record is still stored and whose idle time has elapsed, removes that record and returns `WORKING_SET_EXPIRED`. Elements are not resolved. The deadline is not renewed. An already purged set is not this case.
6. Otherwise the members are resolved fresh, as below.

`WORKING_SET_EXPIRED` is only that owning-token observation of a record that is still stored. Purge, an earlier expiry observation, release, or document close may already have removed the record. Presenting that id then returns `WORKING_SET_NOT_FOUND`, including for the token that used to own it. The presented id is classified against the record still stored at the start of the locked lookup. Purge in that same lock may remove other expired records. It does not turn an already absent id into `WORKING_SET_EXPIRED`.

At reuse, before the generated method runs, the Addin resolves every member:

- a host member resolves in the bound document by its `element_ref`;
- a linked member resolves with ADR-0032 section 2.

Any miss fails the whole use with `WORKING_SET_STALE`, a `details.reason`, and a failing count. No identity is returned. The set is left as published. The failed member is not rebound to another element, another link instance, or a reloaded source with a new fingerprint. The generated method does not run. Reasons reuse the existing vocabulary (`host_element_not_found`, `link_not_found`, `link_not_loaded`, `link_source_changed`, `linked_element_not_found`, `linked_element_type`, `linked_nested_link`, `linked_reference_unavailable`). The first failing reason in storage order is the one reported.

An empty set is valid. Reuse of an empty set runs the method with empty lists.

### 7. Capture and reuse happen inside one new read policy

Read policy **8** is the next free compiler policy number. Numbers 1, 2, 4, and 5 stay reserved. Policy 3 and policy 6 stay the CAP-0020 policies. Write policy 7 stays the generated-write policy and does not receive the capture delegate or the captured lists.

Policy 8 keeps every policy 6 deny, bound, using, and `elementRef` / `linkedElementRef` rule. It changes the entry the CompilerHost emits:

```csharp
object Execute(
    Document doc,
    Func<Element, string> elementRef,
    Func<RevitLinkInstance, Element, string> linkedElementRef,
    IReadOnlyList<Element> capturedHost,
    IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> capturedLinked,
    Action<IEnumerable<Element>, IEnumerable<(RevitLinkInstance, Element)>> captureMembers,
    Action charge)
```

`capturedHost` and `capturedLinked` are empty when the call did not pass a `source_set_id`. When it did, they are the live objects resolved for this call only. The method must not store them.

`captureMembers` is the trusted staging delegate. The host walks both sequences inside the Revit call, charges the existing loop budget once per visited element, and copies identity strings into a call-scoped stage. The stage is not in the registry. A second invocation in the same call fails `WORKING_SET_CAPTURE_REPEATED` and publishes nothing.

`revit_run_csharp_query` does not compile policy 8. On protocol 34 it still uses `BridgeProtocol.ReadPolicyFor`, which returns policy 6 when the negotiated version is in the linked-selection set. Policy 8 is selected only by the new RPC. Source that calls `captureMembers` under policy 3 or 6 fails compile or policy, as an unknown name, and publishes nothing.

The recommended body stages the filtered collection once and returns a small aggregate (counts, a histogram, a continuation flag). It does not also `foreach` the same elements, because those charges add to the host walk. It does not return the identity list. A return value outside the CAP-0020 copier bounds fails the call and publishes nothing. The registry does not serialize membership into that return value.

The local opt-in is the CAP-0020 opt-in. `csharp_query_enabled` false returns `CSHARP_QUERY_DISABLED` before the compiler starts and publishes nothing.

### 8. Atomic publication

The stage becomes a registry entry only after every earlier step has succeeded, in this order:

1. The document gate has passed and `Document.IsModifiable` is false. No transaction is opened.
2. The optional source set has resolved, or the call has no source set.
3. The generated method has returned without a budget or execution failure.
4. `CSharpQueryResultCopier` has accepted the return value. The copier never sees the stage.
5. The cancellation token is still clear. See the residual below.
6. Under the registry lock, the bounded purge runs, the request token is checked again, capacity is checked, a new set id is drawn, and one immutable entry is inserted. A released or unknown token inserts nothing. A capacity miss inserts nothing, evicts nothing, and returns `WORKING_SET_CAPACITY`. The copied result is not returned on that failure.

The set id is `ws1.` plus 64 lowercase hex characters from 32 cryptographic random bytes. Same generation rule as an intent ref: not derived from the digest, not sequential, redraw on collision up to 8 times, then fail the call and insert nothing. Clients treat it as opaque. A value that is not this shape is `WORKING_SET_NOT_FOUND` without a registry scan that could confuse it with an `element_ref` or a `linked_element_ref`.

A call that neither stages a capture nor binds a source set fails `WORKING_SET_NOT_BOUND` and publishes nothing.

Compile failure, policy rejection, budget exhaustion, execution failure, an invalid or oversized return, a document-gate failure, and a repeated capture all discard the stage. No partial set is visible to any session.

**Cancellation residual.** EXEC-0001 cancels an item that has not started. Once the item has started, Revit work runs to the end. If the client times out after start, the pipe is already disposed, and the in-flight item can still reach the insert. The set then exists without a client holding the id. There is no list API, so the id is unreachable. The set occupies one capacity slot until idle expiry, explicit drop, document close, token release, or process end. It is not evicted to make room for another set. This ADR does not change EXEC-0001 and does not claim exactly-once observation. Publication still happens only after a successful copy, so a thrown execution never publishes.

**Shutdown, New Chat, and close.** Insert, purge, release, and document-close forget take one registry lock. The insert re-reads the token and any in-flight record under that lock. A release that already denied the token wins: the stage is discarded, and a still-connected RPC returns `WORKING_SET_NOT_FOUND`. The insert does not recreate a released token. An id that is already absent returns `WORKING_SET_NOT_FOUND`.

New Chat stops admitting calls, waits for calls already admitted up to the reset budget, then disposes that stdio client. Those admitted calls keep the client they entered with. The server release runs under the registry lock. A set that was inserted before release is dropped with the token. A set that reaches insert after release is not inserted. If rotation is cancelled or the replacement is not ready, the previous client stays disposed and no later call is admitted on it. Revit shutdown clears every token under the same lock, and a later insert does not recreate entries. Document close and insert are the same lock: if insert wins, the close drops the new set; if close wins, the insert sees the document gone, or sees the in-flight record marked closed, and discards the stage. A successful close does not leave a set for that `document_id`. Cancelled close restores every still-valid suspended set. The reservation already counted toward the caps, so a later publication cannot consume that capacity, and restore does not drop a valid set because the table was filled. A released or expired suspended set is not restored.

### 9. Captured membership and live query results stay distinct

`revit_query_elements`, `revit_get_elements`, and `revit_run_csharp_query` do not publish a set. Their results are live reads of the document at that call.

A working set is the identities staged at publication. Elements created later are absent. Elements deleted later fail reuse with `WORKING_SET_STALE`. Reuse does not re-run the original collector.

The tool result has two different fields:

- `result` is the generated return value after `CSharpQueryResultCopier`. CAP-0020 still bounds it: 1,024 nodes, depth 8, and 16,000 characters, with no partial result. It is the live computation of that call.
- `working_set` is present only when an entry was inserted. The host builds it. It carries `set_id`, `member_count`, `host_count`, `linked_count`, `expires_at`, and `membership_sha256`.

`source_set` is present only when an existing set was bound and the call succeeds. The host builds it. It carries the same counts, the stored digest, and `expires_at`. After a successful reuse that value is the renewed deadline.

The registry keeps identity strings so a later call can resolve them. It does not write those strings into `result`, `working_set`, `source_set`, or any other MCP field. There is no second serializer for membership. A body that returns the identities is still subject to the copier, and an oversized graph fails the call and publishes nothing. Reuse resolves fresh elements from the stored identities and does not replace those identities when the live model has changed.

### 10. The Revit selection stays unchanged

The capture and reuse path does not read or write `UIDocument.Selection`. It does not call `SetElementIds` or `SetReferences`. A call that captures, reuses, or fails leaves the selection as it was.

Selecting from a set remains a later, explicit [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md) request. This slice does not add `working_set_id` to `revit_ui_interact` and does not raise the 2,000-reference bound. A set larger than that bound cannot be selected in one current interact call.

### 11. Controlled write stays frozen and approved

Membership is not an intent, not a fingerprint, and not an approval. Idle renewal does not freeze a write and does not change the snapshot a later write would copy.

This slice does not accept a set id on `revit_preview_csharp_write` or `revit_apply_csharp_write`. Write policy 7 is unchanged. Preview still commits inside a TransactionGroup and rolls back. Apply still runs the exact approved artefact after Revit-local approval. The frozen host selection, active view, and linked selection from ADR-0030 and ADR-0033 are unchanged. A working set is not read as the live selection at preview or at apply.

A later slice may let a preview resolve a set into the frozen execution context. That slice would copy the identities into the intent at preview, include the membership digest in the intent fingerprint, and re-resolve those frozen identities at apply. Apply would not recapture the live set and would not read the live selection. A missing member would fail the apply and mutate nothing. The human approval in ADR-0010 would still be required. Linked ownership would still be the ADR-0032 rule. This ADR records that constraint so the registry shape can serve it. It does not authorize the write.

### 12. Compiler policy change

Required. Policy 8 as specified in section 7. The CompilerHost dispatches on the policy number alone, so 8 is a new number and is not a silent extension of policy 6.

Unchanged:

- Policy 3 entry `(doc, elementRef, charge)` for protocols 29 to 31.
- Policy 6 entry `(doc, elementRef, linkedElementRef, charge)` for `revit.run_csharp_query` on protocols 32, 33, and 34.
- Write policy 7.
- The deny list, source ceiling (8,000 characters), loop budget (10,000), copier caps, compiler request and response ceilings, and the 30-second compiler timeout.
- The cache key algorithm. It already includes the policy number, so a policy 8 compilation is a different artifact from a policy 6 compilation of similar source. Policies 3 and 6 keep their existing keys.
- Reviewed `RevitAPI` identities. Any other loaded identity still returns `CSHARP_QUERY_API_UNSUPPORTED` before the compiler starts.

The implementation adds the policy 8 entry shape and allows the host identifier `captureMembers` the same way policy 6 allows `linkedElementRef`. It does not add a Revit API member to the allow list.

### 13. Bridge protocol change

Required. Protocol 33 binaries reject unknown protocol 34 ([BRIDGE-0029](../bridge/BRIDGE-0029-generated-csharp-write-linked-context-protocol.md)). This ADR specifies protocol **34**. D.1.0b.1 implements it ([BRIDGE-0030](../bridge/BRIDGE-0030-working-sets-protocol.md)). A full host without the working-set service still advertises protocol 33. Live Revit was not run.

Protocol 34 preserves every protocol-33 capability by explicit membership, including generated write on policy 7. `SupportsGeneratedCSharpWrite` becomes `{33, 34}`. A client that negotiates 34 keeps preview and apply. `ReadPolicyFor(34)` returns 6, so `revit.run_csharp_query` on 34 stays policy 6.

Protocol 34 adds three RPCs: `revit.open_working_set_session`, `revit.capture_working_set`, and `revit.release_working_sets`. All three are refused below 34 with `BRIDGE_PROTOCOL_INCOMPATIBLE` before compile and before any registry mutation. Support sets use explicit version lists. A numeric `version >= 34` check is not authorized. Unknown 35 is rejected. The open RPC is an internal bridge call. Protocol 34 is not released, so this adjustment stays inside the bridge. Its result carries `session_token` for the server to store. That result is not an MCP result and is not forwarded to the model.

A full host advertises `[34, 33, 32, 31, 30, 29, 25, …, 1]` only when the working-set service is composed with the complete protocol-33 prefix. A complete protocol-33 host keeps advertising `[33, 32, 31, 30, 29, 25, …, 1]`.

Existing request and result schemas gain no fields. The new Bridge request carries `document_id`, `source`, optional `source_set_id`, and `session_token`. The MCP tool schema carries `document_id`, `source`, and optional `source_set_id`. `instance_id` stays the existing routing argument. `session_token` is not in the MCP schema.

### 14. MCP tool

One new tool, `revit_capture_working_set`, when the implementation is accepted. Production `tools/list` stays 26 until that implementation.

| Annotation | Value |
| --- | --- |
| `readOnlyHint` | false |
| `destructiveHint` | false |
| `idempotentHint` | false |
| `openWorldHint` | false |

The tool description states that the call stores identities in the add-in for this server process and document, leaves the Revit model and the selection unchanged, and does not return the member list. The return value of the C# body is a small aggregate.

External MCP clients see the tool because it is on the server. BIM-IT Assistant does not see it through `AssistantReadToolPolicy`, because that policy requires `readOnlyHint: true`. D.1.0b.1 admits it with a dedicated Assistant policy, on the pattern of `AssistantUiInteractionPolicy` for CAP-0022: exact tool name, exact annotations, exact arguments, injected `instance_id` and `document_id`, and no model-supplied session token. That admission is part of D.1.0b.1. It is not a write admission and not a read-facade admission.

`AssistantMcpToolDescriptor` currently stores `ReadOnlyHint`, `DestructiveHint`, and `OpenWorldHint` only. `McpAssistantToolSession.InitializeAsync` copies those three from `tool.Annotations` and does not read `IdempotentHint`. D.1.0b.1 adds `bool? IdempotentHint` and copies `tool.Annotations?.IdempotentHint`. Admission requires all four values to be present: `readOnlyHint` false, `destructiveHint` false, `idempotentHint` false, and `openWorldHint` false. A null hint fails admission. The tests are in the roadmap.

### 15. Minimal vertical slice

The first implementation, D.1.0b.1, is capture and reuse. It is implemented and pending Tech Lead review. Live Revit was not run. It contains:

1. The Addin registry, policy 8, and protocol 34 as specified here, including idle renewal, bounded purge, and the release lock.
2. `revit_capture_working_set` capturing a new set from a host scan, a linked scan, or both.
3. The same tool binding `source_set_id` and returning a small aggregate over that snapshot, with the option to stage one derivative set in that same call. A successful reuse returns the renewed `expires_at`.
4. Dedicated Assistant admission of that one tool, including the `IdempotentHint` projection.
5. Assistant New Chat rotation of the owned MCP session, releasing only the leases that process holds.
6. Automated tests for publication, failure, cancellation-before-start, document binding, session mismatch, stale linked identity, selection unchanged, protocol 33 rejection, idle renewal, capacity without eviction, the four-hint admission, abandoned-lease recovery, one lease per Revit instance, release during an in-flight capture, and cancelled-close capacity.

D.1.0b.1 does not add a drop tool, a select-by-set action, a write-from-set path, a compiled inventory, a Skill, a budget change, or a live Revit run. D.1.0b.2 is explicit drop and comes immediately after D.1.0b.1. Select-by-set and write-from-set stay behind that drop. Live validation stays a later Product Owner procedure. The already measured Block D scenarios are not rerun for this ADR.

## Consequences

- A client can retain a large search result as one opaque id and reuse it inside Revit without placing the member list in the model context.
- `revit_run_csharp_query` stays a read-only tool with its current schema, hints, and policies.
- Protocol 33 peers keep their current behavior. Protocol 34 is additive and explicit.
- The Assistant needs the dedicated admission and the `IdempotentHint` projection, or it will not see the tool. Both are in D.1.0b.1, not in this documentation change.
- Assistant New Chat replaces that client's token. External clients keep theirs.
- A started call that the client has already abandoned can leave one unreachable set until idle expiry, release, or process end. Capacity is bounded. A full registry returns `WORKING_SET_CAPACITY` instead of evicting a valid set.
- Policy 6 is still not live-validated (ADR-0032). Policy 8 is defined on top of that entry. Live execution of policy 8 is not authorized here.
- Linked visibility stays undefined. A working set contains whatever the body staged. It does not assert that a linked wall is visible in the active view.
- The compiled host-inventory candidate in Block D stays a candidate. If it is built later, it should publish through this registry rather than return every row.

## Non-goals

Revit worksets, `project.user_worksets`, persistent sets across Revit restarts, inactive-document targeting, enumeration, in-place edit, selection changes, approval changes, generated-write entry changes, raising any budget or timeout, a visibility rule for linked walls, and a compiled documentation-inventory operation.

## References

- [D1_0B_WORKING_SETS_ROADMAP.md](../D1_0B_WORKING_SETS_ROADMAP.md)
- [BLOCK_D_QUERY_PERFORMANCE.md](../BLOCK_D_QUERY_PERFORMANCE.md)
- [ADR-0002](ADR-0002-named-pipes-json-rpc-local-bridge.md), [ADR-0005](ADR-0005-agent-context-and-token-efficiency.md), [ADR-0006](ADR-0006-document-and-element-reference-identity.md)
- [ADR-0008](ADR-0008-controlled-write-safety-model.md), [ADR-0010](ADR-0010-revit-local-trusted-approval-authority.md)
- [ADR-0027](ADR-0027-layered-revit-capability-admission.md), [ADR-0028](ADR-0028-bounded-generated-csharp-read-executor.md)
- [ADR-0030](ADR-0030-trusted-revit-execution-context-for-generated-write.md), [ADR-0031](ADR-0031-transient-revit-ui-interaction.md), [ADR-0032](ADR-0032-linked-model-element-identity-read-and-interaction.md), [ADR-0033](ADR-0033-linked-execution-context-for-generated-write.md)
- [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md), [CAP-0022](../capabilities/CAP-0022-revit-ui-interact.md)
- [EXEC-0001](../execution/EXEC-0001-revit-execution-queue.md), [LIFECYCLE-0002](../lifecycle/LIFECYCLE-0002-ephemeral-write-intent-store.md)
- [BRIDGE-0029](../bridge/BRIDGE-0029-generated-csharp-write-linked-context-protocol.md)
- MCP ToolAnnotations, specification 2025-06-18: https://modelcontextprotocol.io/specification/2025-06-18/schema

## D.1.0b.3 selection by working set

Protocol 36 admits an existing lease and its document-bound set inside the dispatched interaction. The registry supplies a detached membership snapshot without renewal. CAP-0022 selects 1–2,000 combined host and linked members using its existing exact read-back and restoration rules. The result reports counts and omits member identities, including on resolution errors. See the [MCP contract and live procedure](../D1_0B3_WORKING_SET_SELECTION.md).
