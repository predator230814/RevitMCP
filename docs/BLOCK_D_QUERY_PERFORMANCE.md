# Block D: query performance and inventory reliability

- Status: Tech Lead review of the sanitized live record is accepted. The D.1.0b architecture is accepted in [ADR-0038](adr/ADR-0038-temporary-working-sets.md) and [D1_0B_WORKING_SETS_ROADMAP.md](D1_0B_WORKING_SETS_ROADMAP.md), ahead of any specialized compiled documentation-inventory operation. D.1.0b.1 capture is implemented separately and was not live-validated. This note does not implement Working Sets. Documentation only. No production code, budget, tool, or policy change.
- Date: 2026-12-14
- Base: `6aee9b2280b327b9878b2de5a436cb1390c839fd` (`6aee9b22`)
- Product Owner: Dave approved Block D, starting with project preparation and intelligent documentation workflows. This note records D.1.0a findings and the D.1.0b direction. It does not implement either.
- Admission: [ADR-0027](adr/ADR-0027-layered-revit-capability-admission.md). Read executor: [ADR-0028](adr/ADR-0028-bounded-generated-csharp-read-executor.md), [CAP-0020](capabilities/CAP-0020-bounded-generated-csharp-read.md).

## Recommendation

Do not raise a budget or add an MCP tool in this note. Tech Lead review of the 2026-12-15 live record is accepted. Prioritize the D.1.0b Working Sets architecture before committing to a specialized compiled documentation-inventory operation. [ADR-0038](adr/ADR-0038-temporary-working-sets.md) specifies a later capture tool so the existing read tool can stay read-only. That tool is not added here. This note does not implement Working Sets.

The compiled host-inventory operation on the existing `revit_read` registry stays a candidate, not a commitment. It was the slice that would follow if a level, view, and sheet inventory failed because `revit_query_elements` could not page past 100 references or because a generated read returned a dump that exceeds 1,024 nodes, or if BN-D001 step 6 finished with the workflow incomplete. Linked-wall visibility and fire-rating aggregation stay on bounded C# until a log shows `CSHARP_QUERY_BUDGET_EXCEEDED` or `CSHARP_QUERY_RESULT_TOO_LARGE` rather than a tool timeout or a compile failure. A successful count and a 50-name C# page are successful calls. They do not show that every matching view and sheet was inventoried, and they do not show that the workflow was efficient. Identity completeness against the local digests is unverified, so this record does not close that candidate and does not start it.

## What this note will not do

- It does not treat the reported counts as a measured baseline.
- It does not assign a cause to UC-D001 or UC-D002. No session log was available in the repository.
- It does not increase the loop budget, the result caps, the 15-second capability timeout, the 40-second C# timeout, or the 360-second Assistant turn.
- It does not add a tool, change a production policy, or implement Working Sets, a Skill, or a compiled operation.

## Roadmap

| Slice | State | Content |
| --- | --- | --- |
| D.1.0a | This note, in review | Failure classes, admission check, benchmark definitions, log request, and the candidate next slice. |
| D.1.0a implementation | Not started. Not committed. | The compiled host-inventory candidate. It waits until the Working Sets architecture is written. |
| D.1.0b | Accepted in [ADR-0038](adr/ADR-0038-temporary-working-sets.md). Not implemented by this note. | Provider-neutral temporary element sets. Architecture before any compiled documentation-inventory operation. |

## Reported observations

These are reported observations. They are not an independent measurement, and they are not evidence that one particular limit fired.

**UC-D001 — Project documentation inventory.** A real detached electrical project was reported to have about 7 levels, 699 views, and 95 sheets. BIM-IT Assistant returned partial results after read failures and timeouts. Claude Desktop obtained more information and still could not complete the inventory with structured tools.

**UC-D002 — Linked wall analysis.** BIM-IT Assistant reported 6,222 architectural linked walls and 193 structural linked walls, without establishing active-view visibility. A later fire-rating parameter discovery request failed with an execution-budget message.

The C1 probe record already published "6,222 walls" for one architectural link on a detached workshared host ([LINKED_MODEL_REVIT_API_PROBES.md](LINKED_MODEL_REVIT_API_PROBES.md)). The same integer appears in UC-D002. This note does not treat that match as proof of the same session. That probe did not measure active-view visibility or a fire-rating parameter. The structural count 193 is not in that probe table.

## Failure classes that already exist

The classes below are independent. A message that says "budget" or "timeout" can belong to only one of them. The MCP text the client shows is the discriminator. None of these values is a proposal to change the bound.

| Class | Bound in code | Code the client can see | Message the client can see |
| --- | --- | --- | --- |
| Read loop budget | `CSharpQueryLimits.LoopCharges` = 10,000. One charge per entry of a `for`, `foreach`, `while`, or `do` body inserted by `LoopChargeRewriter`. LINQ method calls and query comprehensions are not rewritten. | `CSHARP_QUERY_BUDGET_EXCEEDED` | `The C# query could not be completed.` The sentence `The generated code exceeded the loop budget of 10000 iterations.` is the internal exception. `RevitRunCSharpQueryService` does not put it on the MCP error. |
| Read result size | 1,024 nodes, depth 8, 16,000 serialized characters. No partial result. | `CSHARP_QUERY_RESULT_TOO_LARGE` | The same generic C# message. |
| Read compile | At most 8 diagnostics, message flattened to 180 characters. | `CSHARP_QUERY_COMPILE_FAILED` | The same generic C# message, plus diagnostics. |
| Read policy | Policy 3, or policy 6 when the connection is protocol 32 or 33. | `CSHARP_QUERY_POLICY_REJECTED` | The same generic C# message, plus diagnostics. |
| Compiler process | 30 seconds, request ≤ 32,768 bytes, response ≤ 262,144 bytes. | `CSHARP_QUERY_COMPILER_FAILED` | The same generic C# message. |
| C# tool deadline | `ServerTimeouts.RunCSharpQueryTimeout` = 40 seconds. | `REVIT_EXECUTION_TIMEOUT` | `The C# query timed out.` |
| Ordinary tool deadline | `ServerTimeouts.CapabilityTimeout` = 15 seconds. | `REVIT_EXECUTION_TIMEOUT` | For element query: `The Revit query request timed out.` Inspection, describe-parameters, and read operations have their own sentences in `NamedPipeBridgeClient`. |
| Predicate candidate budget | 10,000 candidates after coarse filters. Predicate-free queries do not use it. No partial result. | `QUERY_CANDIDATE_LIMIT` | `The query exceeded the candidate limit.` |
| Assistant result budget | `AssistantMcpReadFacade.MaxResultCharacters` = 120,000. The call fails. It is not truncated. | `result_too_large` | `The {tool} result is too large to return in full ({n} characters). Call it again with a smaller limit or a narrower filter.` |
| Compiled-read result budget | `ReadResultBudget.MaxCharacters` = 120,000. | `RESULT_TOO_LARGE` | `The read operation result is too large.` |
| Assistant provider turn | `AssistantProviderTimeouts.Turn` = 360 seconds. Chat IPC is 7 minutes. | No Revit error code. | `The AI provider did not answer in time.` |
| Generated-write loop budget | `GeneratedCSharpWriteLimits.LoopCharges` = 5,000,000. Not the read budget. | status `loop_budget_exceeded` | `The generated code exceeded the generated C# write loop budget of 5000000 iterations.` |
| Assistant repair budget | Starts only after the first `revit_preview_csharp_write` in that turn. A pure read turn is not limited by it. | `assistant_read_budget_exhausted` or `assistant_discovery_budget_exhausted` | `A failed preview is not a reason to repeat model-fact discovery.` or `Eight symbol reads are the limit after a compile failure.` |

A blocking Revit API call is not interrupted by the loop budget (ADR-0028). The 40-second and 15-second deadlines stop the Bridge wait. They are not proof that the Revit call itself stopped.

When the Bridge reports `REVIT_EXECUTION_TIMEOUT`, the Server keeps that code and the sentence in the table. A timeout or cancellation that reaches the Server as a raw `TimeoutException`, `IOException`, or `OperationCanceledException` is returned as `INSTANCE_UNAVAILABLE` with `The selected Revit instance is not available.` That sentence is a transport failure. It does not by itself mean the Revit process exited. The code is the discriminator. Several C# failures share `The C# query could not be completed.` and are told apart by `CSHARP_QUERY_BUDGET_EXCEEDED`, `CSHARP_QUERY_RESULT_TOO_LARGE`, `CSHARP_QUERY_COMPILE_FAILED`, `CSHARP_QUERY_POLICY_REJECTED`, `CSHARP_QUERY_COMPILER_FAILED`, and `CSHARP_QUERY_EXECUTION_FAILED`.

## What the current primitives can return

Admission order for both use cases:

1. **Existing primitives.** `revit_query_elements` (CAP-0002, CAP-0018) searches the host document, or the host active view. It does not traverse linked documents. A `RevitLinkInstance` can match only as a host element. `limit` is 1..100 (default 50) and bounds the returned `element_refs`, not the scan. `QueryElementsMatchPlan` collects every match, sorts by `UniqueId`, then slices. `matched_count` and `truncated` say when the slice is short. There is no cursor, so references after the first 100 sorted ids cannot be requested. Document scope requires a filter. Category match uses the localized category display name. `revit_get_elements` (CAP-0003) inspects 1..10 host `element_refs` and can return `source` `instance` or `type` for at most 10 parameter names and 20 entries. It does not accept an ADR-0032 `linked_element_ref`. `revit_query_parameter_bindings` reads the active host document's `ParameterBindings` and labels each binding instance or type. It does not read a linked document. `revit_get_context` returns the active view summary, not an inventory of views or sheets. The registered reads are `project.user_worksets`, `revit_api.metadata`, `revit_api.element_properties`, and `revit_api.symbols`. None of them inventories levels, views, sheets, or linked walls. `project.user_worksets` is a Revit workset inventory. It is not D.1.0b.
2. **Skill or composition.** A Skill can tell the model to ask for counts and pages. It cannot page past the 100-reference slice, and it cannot aggregate inside Revit. This slice does not add a Skill.
3. **Bounded C# (CAP-0020).** This is the only current way to read elements inside a loaded link, through the host `Document` and `linkedElementRef` on policy 6. It is also the only current way to return a host name list longer than the 100-reference slice. The local opt-in defaults off. A disabled setting returns `CSHARP_QUERY_DISABLED` before the compiler starts.
4. **Compiled read.** Justified only for a reason in ADR-0027 item 4. The candidate reason for host documentation inventory is stable document semantics plus specialized performance: the agent needs counts and a bounded name page, CAP-0002 cannot page, and a two-field row for every view does not fit the C# node cap. That candidate stays gated on the logs. Linked walls do not yet have that justification, because an aggregating C# result of a few integers fits the node cap, and a single `foreach` of 6,222 walls is under 10,000 charges.

### Contract arithmetic, not a measured timing

Node count: the root `List<T>`, array, `Dictionary<string, T>`, or anonymous object is not a node. Each list element is a node. Each property of an anonymous element is another node (`CSharpQueryResultCopier`).

- A list of 699 strings is 699 nodes, under 1,024. Whether those strings also fit in 16,000 serialized characters is not measured.
- A list of 699 anonymous values with two properties is 2,097 nodes, over 1,024. The call fails with `CSHARP_QUERY_RESULT_TOO_LARGE` and returns nothing.
- A list of 6,222 strings is over 1,024 nodes. A handful of counts is a few nodes.

Loop count, only when the source contains an instrumented loop:

- One `foreach` over 6,222 walls is 6,222 charges, under 10,000.
- A nested `foreach` that enters its body once per wall is at least 12,444 charges, over 10,000, and fails with `CSHARP_QUERY_BUDGET_EXCEEDED`.
- A LINQ method call or a query comprehension with no `for`, `foreach`, `while`, or `do` does not spend that budget. A slow call can still hit `The C# query timed out.`

This arithmetic does not say which shape UC-D002 used.

### Host inventory (UC-D001)

If `revit_query_elements` succeeds, `matched_count` can already answer "how many" for one category, and `truncated: true` means the names of the other matches are not in the payload. `revit_get_elements` can name at most 10 of the 100 returned references per call. The other matches, when `matched_count` is about 699, have no second page.

A generated read can return the count as an integer. It can return 699 view names only as a compact value that stays within 1,024 nodes and 16,000 characters. It cannot return 699 two-field rows in one result.

The Assistant facade's `duration_ms` in the turn log includes the injected `revit_get_context` that precedes a document-bound tool. It is not a pure Revit execution time. `RunCSharpQueryResult.duration_ms` is the Addin execution duration after the document gate, and it is present on success. Failures do not carry it.

Claude Desktop is an external MCP client (ADR-0035). It is not under the Assistant 360-second turn or the Assistant repair budget. It is under the same Server timeouts and the same result caps. That difference is a contract fact. It is not an explanation of UC-D001 until the error codes are known.

`SERVER-0016` says the Assistant model tools do not expose `revit_run_csharp_query`. Current `AssistantReadToolPolicy` exposes a tool when `readOnlyHint` is true, `openWorldHint` is false, and the schema is bindable. `RunCSharpQueryMcpTools` sets those hints. The 2026-12-12 current-state record says the Assistant used `revit_run_csharp_query` for a luminaire count. The code and that later record win. The local opt-in still defaults off, so a machine without `csharp_query_enabled: true` still receives `CSHARP_QUERY_DISABLED`.

### Linked walls (UC-D002)

Whole-document inventory and active-view visibility are different questions.

- A collector on a linked document counts walls in that document. It does not say the wall is visible in the host active view.
- CAP-0002 `scope=active_view` uses `FilteredElementCollector(hostDocument, activeView.Id)`. Linked contents are not in that collector.
- ADR-0032 gives each wall a `linked_element_ref` that includes the link instance, so two instances of one link stay distinct. It does not define visibility. The C1 probes did not measure it.
- A reported pair of counts with no visibility statement is consistent with a whole-link count. It is not evidence that those walls are, or are not, visible in the active view. The visibility rule remains unprobed. This note does not invent one.

Instance parameters and type parameters are also different.

- CAP-0003 reads `GetOrderedParameters` on the host element (`source: instance`) and, when a type exists, on that type (`source: type`). The same display name can occur on both.
- CAP-0018 evaluates a predicate on the source carried by the `parameter_ref`.
- Neither path accepts a linked element. A generated read that walks only the wall's own parameters does not establish that a fire-rating value is absent from the wall type. The benchmark requires the result to say which surface was read.

`elementRef` on a linked element returns `element-ref-foreign-document`. Cross-call identity for a linked wall is `linkedElementRef` (policy 6). Policy 6 is not live-validated (ADR-0032).

## Logs the Product Owner can provide

No live log was in the repository. The files below already exist. Paste the named lines only. Do not paste generated source, element names, sheet numbers, view names, parameter values, file paths, or a model name.

**Assistant turns.** `%LOCALAPPDATA%\RevitMCP\generated-csharp-write-turn.log`, written by `GitHubCopilotAgentRuntime.WriteTurnTrace`. For each UC-D001 and UC-D002 turn, the timestamp line, the `calls=` summary, every `call` line (`name`, `start_ms`, `duration_ms`, `repeated`, `symbols`), and the `budget engaged=` line. The file does not store the argument fingerprint. `repeated=yes` means the same tool name and arguments, ignoring `instance_id` and `document_id`, occurred earlier in that turn. `repeated=` on the summary line is the count of such fingerprints, not their text.

**Structured tool errors.** The MCP `code` and `message` for each failed call, and no other payload. Match them to the table above. In particular, record whether the fire-rating failure was `CSHARP_QUERY_BUDGET_EXCEEDED`, `CSHARP_QUERY_RESULT_TOO_LARGE`, `CSHARP_QUERY_COMPILE_FAILED`, `CSHARP_QUERY_POLICY_REJECTED`, `CSHARP_QUERY_COMPILER_FAILED`, `REVIT_EXECUTION_TIMEOUT`, `QUERY_CANDIDATE_LIMIT`, `result_too_large`, `loop_budget_exceeded`, `assistant_read_budget_exhausted`, or `The AI provider did not answer in time.`

**Successful C# calls, if the client still has the structured result.** `source_sha256`, `policy_version`, `compile_outcome`, `duration_ms`, `result_characters`, and the error code if any. Omit `result` when it contains project text. A count-only result may be copied as integers.

**Local opt-in.** Only the boolean `csharp_query_enabled` from `%LOCALAPPDATA%\RevitMCP\capabilities.json` at the time of the session. Do not send the rest of the file.

**Generated write, only if a preview actually ran.** From `%LOCALAPPDATA%\RevitMCP\generated-csharp-write-attempt.log`, the header line (`sha`, `phase`, `status`, `transaction_started`, `repair_allowed`) and, from the JSON, `loop_budget`, `loop_charges`, `exception_type`, and `message`. Stop at `----- source -----`. Do not send `generated-csharp-write-preview.log` until it has been checked for source text.

**Claude Desktop.** That client does not write the Assistant turn log. The same error `code` and `message`, plus `duration_ms` and `result_characters` on success, are the useful record.

**Context that is safe to add.** Revit build, UI language, active-view kind (plan, sheet, 3D, schedule) without the view name, and whether the C# opt-in was on. The reported counts stay labeled as reported.

## Benchmarks

Read-only. Run on a disposable project or on the Product Owner's own model. Publish integers, error codes, hashes, and durations. Do not publish names, paths, or parameter values. Do not change a budget to make a scenario pass. pyRevit may be used the way the C1 probe used it: an independent count, not a product dependency.

The Assistant turn log is the timing record for Assistant runs. An external MCP client records `duration_ms` from a successful C# result and the timeout message from a failed one. A second client, or a pyRevit count of the same three host categories and of walls per link instance, is the independent check. Publish whether the integers match. A mismatch is a finding. It is not a reason to trust either side silently.

### BN-D001 Host documentation inventory

Steps 1–5 are call probes. A successful count and a successful 50-name page do not establish that the documentation inventory finished, and they do not establish that the workflow is efficient. Step 6 is the workflow.

1. `revit_get_context`. Keep `document_id`. Do not publish the document title.
2. Three `revit_query_elements` calls, `scope=document`, `limit=100`, one category display name each, in the UI language of that Revit, for levels, views, and sheets. Record `matched_count`, `truncated`, `returned_count` or the length of `element_refs`, the error code, and the turn-log `duration_ms`. Do not record the references.
3. The same three calls with `scope=active_view`. A schedule or other view that cannot be iterated returns `NO_ACTIVE_VIEW`. That is a result, not a crash.
4. If the opt-in is on, one CAP-0020 body whose result is only three integers: level count, view count, sheet count. Record `source_sha256`, `policy_version`, `duration_ms`, `result_characters`, or the error code. The body uses one loop per category and returns no names.
5. One CAP-0020 body that returns at most 50 view names as a `List<string>` and no other fields. Record the same fields. This checks that one bounded page fits the character cap. It does not inventory the remaining views, and it does not inventory sheets.

#### Step 6 — end-to-end inventory of every matching view and every matching sheet

Cover every host view and every host sheet that step 2 counted, using the bounds that already exist. Do not raise `limit`, the 10-reference inspection cap, the 50-name page size used in step 5, the 1,024-node cap, or the 16,000-character cap. Levels stay in steps 2 and 4. This step does not add a level-name workflow.

Two paths, both read-only:

- **Primitive batches.** For views, then for sheets: take the `element_refs` step 2 actually returned (at most 100) and name them with `revit_get_elements`, at most 10 references per call, requesting the `name` field only. There is no cursor, so matches past that slice are not available to this path. Record them as not accounted.
- **C# batches, only when the opt-in is on.** Separate pages for views and for sheets. Each page returns at most 50 host `element_ref` values and one continuation identity, and no names. Order is ordinal on that identity string, the same order `QueryElementsMatchPlan` uses. The next page starts strictly after the continuation. Stop a category when the continuation is empty. A short page is not complete unless the distinct identities from the pages match the independent baseline in the live procedure.

Publish this record and no names:

| Field | What to record |
| --- | --- |
| `views_matched`, `sheets_matched` | Step 2 `matched_count`. |
| `views_accounted`, `sheets_accounted` | Distinct host `element_ref` values collected from the pages. Count locally. Do not publish the references. |
| `duplicates` | Identities that appeared in more than one page. |
| `completeness` | `complete` only when the distinct identities equal the independent baseline for the same `document_id` and the same unchanged document. A matching count alone is not completeness. `incomplete` includes every call succeeding while the remainder past the first slice was never returned. |
| `total_calls` | Every MCP call that belonged to step 6: context, query, inspection, and C#. The Assistant turn-log `calls=` value is the model-facing count. Injected `revit_get_context` calls are not separate lines in that log. An external client counts each MCP call it made. Say which count was used. |
| `calls_succeeded`, `calls_failed` | A call succeeds when it returns a closed result. A call fails when it returns an error code or a timeout message. These two numbers are not the workflow verdict. |
| `compilation_count` | CAP-0020 starts one CompilerHost per admitted call and does not keep a compiler or a compilation cache. Count a call when it returns success or `compile_outcome`, or one of `CSHARP_QUERY_POLICY_REJECTED`, `CSHARP_QUERY_COMPILE_FAILED`, `CSHARP_QUERY_BUDGET_EXCEEDED`, `CSHARP_QUERY_EXECUTION_FAILED`, `CSHARP_QUERY_INVALID_RESULT`, `CSHARP_QUERY_RESULT_TOO_LARGE`. Do not count `CSHARP_QUERY_DISABLED`, `INVALID_CSHARP_QUERY`, or `CSHARP_QUERY_API_UNSUPPORTED`. Record `CSHARP_QUERY_COMPILER_FAILED` and `REVIT_EXECUTION_TIMEOUT` beside that count. A timeout does not prove the child started. |
| `distinct_source_sha256` | How many different bodies were compiled. The same hash on two calls is a repeated compilation, because the cache is not persistent. |
| `repeated_discovery` | From the turn log, the summary `repeated=` count and the number of `call` lines with `repeated=yes`, by tool name. The log does not store the fingerprint text. Also count C# calls that reuse a `source_sha256`. A symbol read with `symbols=yes` and `repeated=yes` is repeated discovery. A new hash that only advances a continuation is continued inventory, not a repeat. |
| `elapsed_ms` | One Assistant turn: the turn-log `elapsed_ms` for the workflow, plus each call's `duration_ms`. That per-call figure includes the injected context read and is not Addin execution time. A successful C# result's own `duration_ms` is Addin time after the document gate. If the workflow spans turns or uses an external client, add the recorded call durations and name that clock. Do not substitute a single page's `duration_ms` for the workflow. |
| `workflow_complete` | True only when `completeness` is `complete` and the provider turn did not end the remaining batches with `The AI provider did not answer in time.` |

`calls_succeeded` can equal `total_calls` while `workflow_complete` is false. That is an incomplete inventory, not an efficient one. `workflow_complete` can also be false because a later batch failed after earlier batches succeeded. Record both verdicts. Do not collapse them.

Independent check: the baseline in the live procedure, taken from the same document state, not a second copy of `matched_count`. Compare distinct identities, not names. The benchmark is informative when each probe has a code or a count and step 6 has the record above. It does not, by itself, accept a new operation.

### BN-D002 Linked walls

Keep whole-document inventory, active-view visibility, and parameter source in separate results.

1. Whole-link inventory, one link instance at a time. Pages return at most 50 `linked_element_ref` values and one continuation identity. The identity is `linkedElementRef(instance, wall)`, never a bare `UniqueId` and never a host `element_ref`. Two instances of one link stay two inventories (ADR-0032). This result has no visibility field.
2. Active-view visibility is a different call and a different identity set. It is not the whole-link count and it is not a filter applied after the fact to that count. This repository has not defined the visibility rule. Record `visibility_unprobed` and skip the comparison. Do not invent the rule in the live run. If a later cited rule exists, its pages use their own continuation and their own baseline, and those numbers are never written into the whole-link fields.
3. Parameter source, on a sample of at most 20 walls or as a histogram of counts. For the fire-rating display name used in that model, report how many sample walls had a value on the instance surface, the type surface, both, or neither. Do not publish the values. Do not use a nested parameter `foreach` over every wall. Read the named parameter on the wall and on its type.
4. Do not run a nested scan of every parameter of every wall on a company model. The contract arithmetic above already predicts `CSHARP_QUERY_BUDGET_EXCEEDED` for that shape when the nested body runs once per wall and the wall count is 6,222.

Independent check: the whole-link baseline in the live procedure, one set of `linked_element_ref` values per link instance, from the same document state. The visibility slot is not that baseline. The C1 figure 6,222 is a prior probe, not this benchmark's expected value.

### What the benchmarks decide

| Recorded outcome | Next implementation |
| --- | --- |
| BN-D001 steps 2, 4, and 5 succeed, including a count and a 50-name page | Call successes only. They do not decide the workflow. Run step 6. |
| BN-D001 step 6 records `workflow_complete` true | The existing calls covered every matching view and every matching sheet. Publish `total_calls`, `compilation_count`, `elapsed_ms`, and `repeated_discovery` with that verdict. Those measures are the efficiency evidence. This note sets no numeric pass bar and does not treat the verdict as acceptance of a new operation. |
| BN-D001 step 6 records `workflow_complete` false | The inventory workflow did not finish. A high `calls_succeeded` does not change that. The candidate compiled read stays open for host inventory. |
| BN-D001 category query returns `The Revit query request timed out.`, or step 4, 5, or a step 6 batch returns `CSHARP_QUERY_RESULT_TOO_LARGE`, `CSHARP_QUERY_BUDGET_EXCEEDED`, or `The C# query timed out.` | That call failed. If step 6 is also `workflow_complete` false, the candidate compiled read is justified for host inventory. |
| BN-D002 whole-link pages match their baseline and step 3 returns a source histogram inside the current caps | No compiled linked-wall operation. |
| BN-D002 baseline or step 3 returns `CSHARP_QUERY_BUDGET_EXCEEDED` or `CSHARP_QUERY_RESULT_TOO_LARGE` on that aggregating body, not on a page and not on a dump | A later slice may consider a compiled linked-wall aggregate. It is not part of the next slice. |
| The code is `CSHARP_QUERY_COMPILE_FAILED`, `CSHARP_QUERY_POLICY_REJECTED`, or `CSHARP_QUERY_DISABLED` | Fix the call or the opt-in. Do not add an operation and do not raise a budget. |
| The Assistant text is `The AI provider did not answer in time.` while individual tools succeeded | The turn deadline fired. The tool ceilings did not. Do not raise the 360-second turn in that slice. |

## Candidate operation, if the log or BN-D001 justifies it

One new operation id on the existing `revit_lookup` / `revit_read` tools (CAP-0016, ADR-0024). No new MCP tool. No protocol bump beyond what CAP-0016 already requires for a registered operation. Cursor pagination, fingerprint, and `ReadResultBudget` stay as they are. `page_size` stays inside the existing 1..200 range.

The result is host-only: a count of levels, of views, and of sheets, plus one page of compact rows. A row carries a kind, a display name, and the existing host `element_ref`. It does not carry a sheet image, a view definition, or a parameter dump. Linked documents are out of this operation.

That shape is the ADR-0027 item 4 case "stable engineering semantics" and "specialized performance": the facts are ordinary project-documentation facts, and the agent needs every matching view and sheet without a 699-row generated graph. A successful count and a successful 50-name page do not justify it and do not retire it. Step 6 does. The operation stays a candidate when that workflow is incomplete. When the workflow is complete, the published call count, compilation count, elapsed time, and repeated-discovery count are what a later review uses to judge efficiency. This note does not turn those measures into a new budget.

## D.1.0b — Working Sets (direction only)

The Product Owner approved this direction and accepted the architecture on 2026-12-15. Tech Lead review of the live record puts this architecture ahead of any specialized compiled documentation-inventory operation. This note does not implement Working Sets. The store, the tool contract, and the freshness rules are in [ADR-0038](adr/ADR-0038-temporary-working-sets.md).

Working Sets here are not Revit worksets and not `project.user_worksets`.

- Provider-neutral. Any MCP client can use them. They do not depend on BIM-IT Assistant or on a model vendor.
- Temporary and reusable within a document and a session. They are not written into the Revit model.
- They retain host element identity as ADR-0006 `element_ref` and linked element identity as ADR-0032 `linked_element_ref`, including link-instance ownership. A bare linked `UniqueId` is not a member.
- Creating, replacing, or reading a set does not change the Revit selection. Selection remains the transient `revit_ui_interact` action (ADR-0031).
- Later operations may inspect a set, filter it, select it through that existing transient action, or pass it as an input to a controlled write. A write still requires the trusted approval boundary (ADR-0008, ADR-0010). Membership in a set is not approval.
- Document isolation and session isolation stay. A set from one `document_id` is not resolved against another. Link ownership, source-fingerprint freshness, and document freshness are validated at use. A stale member fails that use and is not rebound.

## Live execution

The Product Owner ran this procedure on 2026-12-15, America/Toronto, against the Release already loaded in his Revit. This workspace did not open Revit and did not rebuild. The sanitized record is below. The procedure itself is unchanged.

### Release

Reuse the Release already loaded in the Product Owner's Revit. The last accepted deployed add-in in this repository is `eaeb708` (2026-12-12 live check). Every commit from that SHA through `6aee9b22`, and every commit on this branch, is documentation. There is no add-in bin in this workspace. Do not run `dotnet build`. Do not copy a new add-in into Revit. Do not restart Revit to pick up this docs commit.

Before any benchmark call, record locally whether `revit_get_context`, `revit_query_elements`, `revit_get_elements`, and `revit_run_csharp_query` are on `tools/list`. Record the negotiated bridge protocol if the client shows it. Policy 6 and `linkedElementRef` are what a protocol 32 or 33 connection runs. An older connection cannot run BN-D002's linked pages. Record that and do not rebuild to change it.

### Company data stays local

The representative project stays on the Product Owner's machine. Local notes may hold `document_id`, identities, and hashes until the comparison is done. Do not commit them, paste them into PR #156, or send them in chat. Publish counts, match or mismatch, error codes, durations, and `view_type`. Do not publish the document title, view name, sheet numbers, parameter values, paths, `element_ref` values, or `linked_element_ref` values.

### Diagnostics already on the machine

This workspace has no `%LOCALAPPDATA%\RevitMCP` directory. On the Product Owner's machine, before the first benchmark call, look only at these if they exist:

| File | What to note |
| --- | --- |
| `generated-csharp-write-turn.log` | Present or absent, byte length, last write time in America/Toronto. Do not paste the file. |
| `generated-csharp-write-attempt.log` | Same. Stop at `----- source -----`. |
| `capabilities.json` | Only the boolean `csharp_query_enabled`. |

If a file is absent, record `absent` and continue. After the run, inspect only the bytes appended past the recorded length. New turn-log lines supply `calls=`, each `call` line, and `budget engaged=`. They are the elapsed time and the repeated-discovery count. Do not create a new log for this procedure.

Leave `csharp_query_enabled` as it already is. If it is false, C# pages and baselines return `CSHARP_QUERY_DISABLED` before the compiler starts. Record that and do not treat it as a failed inventory. Do not edit the file as part of this procedure.

### Same document state

1. `revit_get_context`. Keep `document_id` and `is_modified` locally. Keep `active_view.view_type` for the published record. Discard the title and the view name.
2. Run the baseline, then the pages, without saving, synchronizing, reloading a link, switching documents, or closing the model.
3. `revit_get_context` again. If `document_id` differs, discard the comparison. If `is_modified` changed, record that and do not call the sets the same state.
4. For BN-D002, also record the count of loaded top-level link instances at the start and at the end. A different count means the state changed.

### Page result

Every C# page, for views, for sheets, and for whole-link walls, returns a closed value with:

| Field | Bound |
| --- | --- |
| `ids` | `List<string>`, at most 50. Host pages use `elementRef`. Whole-link pages use `linkedElementRef`. |
| `continuation` | One string. Empty when this is the last page. Otherwise the last identity on this page, and the first identity of the next page is strictly after it in ordinal order. At most 80 characters. A host `element_ref` is a `UniqueId` of at most 60 characters (`LinkedElementRefCodec.MaxUniqueIdLength`). A `linked_element_ref` is `le1.` plus a 12-character handle plus that `UniqueId`, at most 77 characters. |
| `done` | True only when `continuation` is empty. |

The next body embeds that continuation and returns no names and no parameter values. A page that repeats an identity already collected increments `duplicates` and cannot be `complete`. The root object is one anonymous value. Fifty identities plus one continuation plus `done` stay under 1,024 nodes and 16,000 characters. Do not return a two-field row per element.

### Baseline

One separate CAP-0020 call per category. It is not a page and it does not use a page continuation. Its source is distinct from every page source. It returns two scalars only: the count, and a digest. The identity strings stay inside that call.

The digest is SHA-256, lowercase hex, of the UTF-8 bytes of those identity strings sorted with ordinal comparison and joined with `\n`. `System.Security.Cryptography` is not on the CAP-0020 forbidden list, so the call can compute it. The paging client computes the same digest from the distinct identities the pages returned. Compare the two counts and the two digests on the Product Owner's machine. Publish match or mismatch and the two counts. Do not publish the digest.

Views, sheets, and each link instance each have their own baseline. A category is complete only when both comparisons match. A matching count with a different digest is `incomplete`. `matched_count` from `revit_query_elements` is a probe. It is not the baseline. A baseline that returns the identity list instead of the two scalars is `CSHARP_QUERY_RESULT_TOO_LARGE` for 6,222 walls and is not used.

One `foreach` over the category is the body. Do not add a nested parameter loop. A wall baseline of 6,222 charges is under 10,000. The visibility set, if it is ever collected under a cited rule, has its own digest and is not compared to the whole-link digest.

### Order of work

1. Inspect the local diagnostics and the opt-in boolean.
2. Confirm the loaded Release is the one already running. Do not build.
3. BN-D001 steps 1–5, then the view baseline, the view pages, the sheet baseline, and the sheet pages.
4. BN-D002 whole-link baseline and pages, one link instance at a time. Then the visibility slot, recorded as `visibility_unprobed` unless a rule has been cited before the run.
5. The fire-rating sample stays at most 20 identities taken from the local whole-link set. Report counts by instance surface, type surface, both, or neither. Do not publish values. Do not scan every parameter of every wall.
6. Inspect the appended diagnostics. Fill the step 6 record, including `compilation_count`, `elapsed_ms`, and `repeated_discovery`.
7. `revit_get_context` again and apply the document-state rule.

`calls_succeeded` equal to `total_calls` is still not `workflow_complete`. `workflow_complete` requires the identity comparison for every matching view and every matching sheet. Whole-link completeness is the same comparison per link instance. It does not require a visibility number.

### Readiness

| Check | State |
| --- | --- |
| Procedure written for BN-D001 and BN-D002 | Ready |
| Budgets, tools, and policies | Unchanged |
| Release | Reuse the loaded add-in. No bin in this workspace. No rebuild. |
| Local diagnostics | Not in this workspace. Inspect on the Product Owner's machine when the files exist. |
| Company model data | Stays local |
| Revit | Live run recorded 2026-12-15. This workspace did not open Revit. |

## Live results (2026-12-15)

Read only, on the existing Release, America/Toronto. The diagnostic log has 39 turns. `repeated=no` on every call. No error codes. `budget engaged=no` on every turn. That field is the generated-write discovery budget (`AssistantDiscoveryBudget`). It is not the generated-read loop budget (`CSharpQueryLimits.LoopCharges`, 10,000). The live log never showed the write discovery budget engaged. The read loop budget was not instrumented in that log. Local SHA-256 digests were recorded for the view count, the sheet count, one architectural link, and one structural link. Those digest values are not published. No document id, project number, link filename, element identity, or view title is recorded here. The active view was a synchronization view.

### Turns not assigned to a step

These opening turns come before the view identity walk. They are not assigned to a benchmark step.

| America/Toronto | Turn log |
| --- | --- |
| 07:57:57 | `calls=5`, `elapsed_ms` 17477. Call durations: skill 2, `revit_get_context` 23, `revit_query_elements` 2359, 901, and 1689. |
| 08:02:42 | One C# call, 1759. `elapsed_ms` 9718. |
| 08:05:07 | One C# call, 1054. `elapsed_ms` 5724. |
| 08:06:49 | Two C# calls, 1028 and 1054. `elapsed_ms` 19494. |
| 08:08:19 | One C# call, 1052. `elapsed_ms` 10140. |
| 08:09:40 | One C# call, 1302. `elapsed_ms` 12165. |
| 08:11:04 | One C# call, 1091. `elapsed_ms` 11447. |
| 08:16:35 | One C# call, 1052. `elapsed_ms` 7191. |
| 08:19:58 | One C# call, 1181. `elapsed_ms` 12609. |

### BN-D001 views

Twenty identity pages returned 983 identities. Pages 1–19 each returned 50 identities and a non-empty continuation. Page 20 returned 33 identities and an empty continuation. 950 + 33 = 983. The page sum matches the count, and the final continuation is empty. A local digest for these 983 views was recorded. It was not compared to the paged identities, and duplicates were not checked. Identity completeness against the digest is unverified.

C# `duration_ms` in page order: 1150, 1205, 1233, 1196, 1251, 1184, 1340, 1209, 1245, 1176, 1165, 1150, 1177, 1146, 1146, 1138, 1170, 1154, 1098, 1220. Turn `elapsed_ms` for those pages stayed between 5912 and 12609.

### BN-D001 sheets

95 sheets. Baseline C# `duration_ms` 1171, turn `elapsed_ms` 7887. Page 1 returned 50 identities and a non-empty continuation. C# `duration_ms` 1180, turn `elapsed_ms` 30423. Page 2 returned 45 identities and an empty continuation. C# `duration_ms` 1169, turn `elapsed_ms` 8527. 50 + 45 = 95. The page sum matches the count, and the final continuation is empty. A local digest for these 95 sheets was recorded. It was not compared to the paged identities, and duplicates were not checked. Identity completeness against the digest is unverified.

### BN-D002

Eleven loaded link instances were listed. Wall baselines were run for two of them.

One architectural link, whole link, not the active view: 6361 walls. C# `duration_ms` 2136, turn `elapsed_ms` 9814. A local digest for these 6361 walls was recorded and was not compared to paged identities. One identity page returned 50 identities and a non-empty continuation. C# `duration_ms` 1328, turn `elapsed_ms` 21560, C# `start_ms` 17896. The other 127 pages were not run. The Product Owner chose one page. Completeness of that identity walk is not established. This 6361 is not the previously reported 6222.

One structural link, whole link: 193 walls. C# `duration_ms` 1728, turn `elapsed_ms` 51746, C# `start_ms` 34622. A local digest for these 193 walls was recorded. No structural identity pages were run, so that digest was not compared to paged identities. This matches the previously reported structural count.

The other listed link instances were not baselined.

Active-view visibility for the architectural link, on the synchronization view: the assistant reported 0 walls visible. C# `duration_ms` 1148, turn `elapsed_ms` 7419. The visibility rule used by the generated code was not captured, so visibility stays unverified. The reported 0 is that view only. It is distinct from the 6361 whole-link count.

Fire rating, 20 walls from the architectural link, whole link, not the empty view: instance 0, type 18, neither 2. C# `duration_ms` 1215, turn `elapsed_ms` 9313. This is a bounded sample, not a census.

### Closing context

`revit_get_context` `duration_ms` 33, turn `elapsed_ms` 3834. `is_modified` was true. The Product Owner reports the undo stack was empty and attributes the flag to activating the assistant. That is his observation.

### Measured split

C# `duration_ms` for a 50-identity page stayed near 1.1–1.3 seconds. The 6361-wall hash was 2.1 seconds (2136 ms). That figure is Revit execution time on the call, after the document gate.

Turn `elapsed_ms` is Assistant time for the whole turn, including time before the tool starts. Three turns were long on that clock while the C# `duration_ms` stayed short. Sheet page 1: `elapsed_ms` 30423, C# `duration_ms` 1180. Architectural wall page: `elapsed_ms` 21560, C# `duration_ms` 1328, `start_ms` 17896. Structural baseline: `elapsed_ms` 51746, C# `duration_ms` 1728, `start_ms` 34622. Those long turns are not a Revit execution timeout.

`budget engaged=no` means the generated-write discovery budget stayed idle. It does not say whether a generated read approached `CSharpQueryLimits.LoopCharges` (10,000). That read loop budget was not instrumented in the turn log. The log contains no error code.

### Accepted clarifications

Tech Lead review of this live record is accepted. These points bound what the record shows.

1. **Digest comparison.** Local SHA-256 digests were recorded for the views (983), the sheets (95), one architectural link (6361), and one structural link (193). None of those digests was compared to the paged identities. Duplicates were not checked. Page sums matched the counts: views, 20 pages ending at 33 with an empty continuation; sheets, 50 + 45 with an empty continuation. Identity completeness against the digest is unverified. The digest values are not published, and this note does not invent a match or a mismatch.
2. **Budgets.** `budget engaged=` is the generated-write discovery budget. It activates only after the first `revit_preview_csharp_write` in that Assistant turn. The generated-read loop budget is separate: `CSharpQueryLimits.LoopCharges` is 10,000, one charge per entry of a rewritten `for`, `foreach`, `while`, or `do` body. The live log never showed the write discovery budget engaged. The read loop budget was not instrumented in that log.
3. **Duration.** `elapsed_ms` on a turn is Assistant time, including time before the tool starts. `duration_ms` on a C# call is Revit execution time after the document gate. Sheet page 1 is `elapsed_ms` 30423 and C# `duration_ms` 1180. The architectural wall page is `elapsed_ms` 21560, C# `duration_ms` 1328, `start_ms` 17896. The structural baseline is `elapsed_ms` 51746, C# `duration_ms` 1728, `start_ms` 34622. Those long turns are not a Revit execution timeout.
4. **699 versus 983 views.** The earlier observation was about 699 views. The live walk counted 983. The collector scopes of the 699 figure are not known. The discrepancy stays unresolved. This note does not guess a filter.
5. **Linked visibility.** The assistant reported 0 architectural-link walls visible in the active synchronization view. The visibility rule used by the generated code was not captured. Visibility stays unverified, and that reported 0 stays distinct from the 6361 whole-link count.
6. **Partial linked-wall inventory.** One architectural page returned 50 identities and a non-empty continuation. The remaining pages were not run, by Product Owner choice. The structural link was counted at 193 with no identity pages. The other listed links were not baselined. The fire-rating sample is 20 architectural-link walls, whole link, not the synchronization view: instance 0, type 18, neither 2. It is not a census.
7. **Next step.** Prioritize the D.1.0b Working Sets architecture before committing to specialized compiled documentation-inventory operations. Do not implement Working Sets in this slice.

## Review questions

Tech Lead review answers the sequencing question: Working Sets architecture comes before a compiled documentation-inventory operation. The visibility rule is still uncaptured. The architecture is accepted in [ADR-0038](adr/ADR-0038-temporary-working-sets.md). Working Sets are not implemented by this note.

1. Is the candidate host-inventory operation the right next slice if the logs match the table, or should the first slice only run BN-D001 and BN-D002?
2. Should the visibility rule for linked walls be probed and written down before any linked aggregate is specified?
3. Is the D.1.0b direction complete enough to keep, with design deferred to its own ADR?
