# D.1.0b.1 working-set live validation

- Status: **Live checks complete on Revit 2026.5. Final Tech Lead review pending.**
- Slice: D.1.0b.1 capture and reuse. [ADR-0038](adr/ADR-0038-temporary-working-sets.md). [SERVER-0017](server/SERVER-0017-stdio-capture-working-set-tool.md).
- Target: Revit 2026.5. Record the build string Revit shows. Do not copy a build number from an older record.
- Pull request: https://github.com/predator230814/RevitMCP/pull/158 (draft). Do not merge from this procedure.

Dave authorizes live sessions and fixture creation. Automated tests run outside Revit.

## Accepted disposable-model results

Revit 2026.5 build 26.5.10.38, revision `9a0b34b`. The Tech Lead accepted the [sanitized session record on PR 158](https://github.com/predator230814/RevitMCP/pull/158#issuecomment-7777836033).

| Check | Observed result |
| --- | --- |
| Host capture and reuse | 1,496 host members, independent digest match, 55 ms capture. Reuse returned the original count and digest in 16 ms and renewed expiry. |
| Filtered derivative | 733 members, independent digest match. The original remained readable with its initial count and digest. |
| Large linked capture | 1,938 members from one placement, 107 ms, independent digest match. A linked-only identity used in a host lookup returned `WORKING_SET_MEMBER_REJECTED`. The existing set retained its count and digest. |
| Isolation and New Chat | A second server received `WORKING_SET_NOT_FOUND`. After New Chat, a successful document-bound selection read established context, the old Assistant set returned `WORKING_SET_NOT_FOUND`, and a fresh capture succeeded. The external client retained access to its original set. |
| Model and selection | Native and MCP selection were empty before and after. Both interfaces reported the model already modified at the start and still modified at the end. |
| Document close | The owner read 1,496 immediately before close. The same request after close returned `CSHARP_QUERY_DOCUMENT_NOT_READY` with no count. This demonstrates live loss of access at the document gate. The automated [registry close test](../tests/BimIt.Revit.Addin.Tests/WorkingSetRegistryTests.cs) separately checks that after `Forget`, even a later restore leaves the removed set unfindable. |

## Final two-placement and clean-host results

The operator saved a disposable copy of the existing test host with two placements of one loaded link before starting read-only validation. pyRevit independently identified both placements and verified that the same wall resolved in each. Two separate policy 6 reads issued opaque references for those native pairs. The occurrence handles differed and both member identities matched the native wall. The local baseline used the ordinal sort, newline join and UTF-8 SHA-256 described below. It was computed before capture.

| Observation | Before capture | After capture | After reuse |
| --- | --- | --- | --- |
| Host / linked membership | Expected 0 / 2 | 0 / 2, digest match | 0 / 2, digest match |
| Native selected element IDs / references | 0 / 0 | 0 / 0 | 0 / 0 |
| MCP selection | Empty | Empty | Empty |
| Native `Document.IsModified` / MCP `is_modified` | false / false | false / false | false / false |

Capture took 16 ms under policy 8. Reuse took 17 ms and verified both original occurrence/wall pairs directly in the bound snapshot. The [final PR record](https://github.com/predator230814/RevitMCP/pull/158#issuecomment-7782802729) contains the sanitized results.

## Fixture for a repeat run

Acceptance uses a disposable model. Do not use the company model, and do not rerun the 2026-12-15 company-model procedure as this gate. The disposable model needs one host category with more than 50 elements and at most 10,000, and one loaded link that contains elements. When that link is placed twice, use those two instances for the linked-identity check. If the disposable model has no loaded link, linked capture stays blocked and the session is not acceptance.

## What may leave the machine

Local notes may hold the comparison. The pull request, this document, and any later public record may contain only:

- the selected protocol number and the `tools/list` count and names
- member counts, host counts, and linked counts
- digest match or mismatch
- error codes
- call counts, durations, and result sizes
- whether the selection was unchanged, and whether `is_modified` stayed false
- pass or fail for each check below

Do not put project numbers, document titles, paths, document ids, SHA-256 hex, link filenames, element identities, or set ids into the pull request or into public docs. Company-model data stays on Dave's machine.

## Build and load

Build these Release outputs on Windows, from the repository root, at the revision under test. Record `git rev-parse HEAD` in the local notes before Revit starts. That SHA is the head of draft PR 158.

| Piece | Output |
| --- | --- |
| Revit 2026 add-in | `src/BimIt.Revit.Addin/bin/2026/Release/net8.0-windows/BimIt.Revit.Addin.dll` |
| Assistant | `src/BimIt.Revit.Assistant/bin/Release/net10.0/BimIt.Revit.Assistant.exe` |
| MCP server | `src/BimIt.Revit.Server/bin/Release/net10.0/BimIt.Revit.Server.exe` |

```text
dotnet build src/BimIt.Revit.Addin/BimIt.Revit.Addin.csproj -c Release -p:RevitVersion=2026
dotnet build src/BimIt.Revit.Assistant/BimIt.Revit.Assistant.csproj -c Release
dotnet build src/BimIt.Revit.Server/BimIt.Revit.Server.csproj -c Release
```

Assistant and Server target `net10.0`. Revit 2026 still needs the .NET 10 runtime for those two processes. The add-in build packages `BimIt.Revit.CompilerHost.exe` under `compiler\` next to the add-in. Do not point Revit at a folder that failed that check.

Load `BimIt.Revit.Addin.dll` from that 2026 Release folder. The application class is `BimIt.Revit.Addin.RevitMcpApplication`. This repository does not generate a Revit `.addin` manifest. Point the existing Revit 2026 add-in manifest at that DLL. The usual development manifest location is:

```text
%APPDATA%\Autodesk\Revit\Addins\2026\
```

The pane finds the Assistant and Server by walking up from the loaded add-in directory to the repository build output. Load the DLL from the repository output above so that walk succeeds. `BIMIT_REVIT_ASSISTANT` and `BIMIT_REVIT_SERVER` can override those paths.

Stop here until Dave authorizes opening Revit 2026.5.

## Budgets and guarantees that stay as they are

Do not call a write, preview, apply, proposal, or save tool. Capture uses the existing C# query timeout. Release uses the existing capability timeout. Read policies 3 and 6, write policy 7, the local approval gate, the 2,000-reference interact bound, and the CAP-0020 result bounds are not changed by this session. A working set is not approval and it is not a Revit workset.

## Independent baseline

Before each capture, on the same disposable model and outside the MCP server, count the identities that capture will stage and compute the digest the registry uses:

- Host members are ADR-0006 `element_ref` strings. Linked members are ADR-0032 `linked_element_ref` strings. A bare linked UniqueId is not a member.
- Concatenate the host list, then the linked list. Sort that sequence with ordinal comparison. Join with a newline (`\n`). SHA-256 the UTF-8 bytes. Compare the lowercase hex with `membership_sha256`.
- Record match or mismatch, and the three counts. Do not record the hex or the identity strings.

The capture source returns a number, the member count. It does not return the member list. The result JSON must not contain an identity string.

## Checks

Record every tool call: the tool name, `duration_ms` and `result_characters` when the result has them, and the running call count.

1. **Protocol 34 and the 27-tool surface.** From the local add-in registration, record only the bridge protocol integer. Expected value: 34. `tools/list` on the Release server is exactly these 27 names, in this order: `revit_apply_csharp_write`, `revit_apply_mep_device_placements`, `revit_apply_parameter_updates`, `revit_capture_working_set`, `revit_describe_parameters`, `revit_get_context`, `revit_get_elements`, `revit_get_mep_device_types`, `revit_get_mep_topology`, `revit_get_parameter_values`, `revit_get_room_layouts`, `revit_get_selection`, `revit_get_warnings`, `revit_lookup`, `revit_preview_csharp_write`, `revit_preview_mep_device_placements`, `revit_preview_parameter_updates`, `revit_preview_room_pattern_placements`, `revit_query_elements`, `revit_query_family_types`, `revit_query_parameter_bindings`, `revit_read`, `revit_read_spatial_rooms`, `revit_request_mep_device_placement_review`, `revit_request_parameter_update_review`, `revit_run_csharp_query`, `revit_ui_interact`. `revit_get_context` succeeds. Do not copy `document_id` into the public record. `policy_version` on a successful capture is 8.

2. **Host capture.** `revit_get_selection` before the call. Capture more than 50 and at most 10,000 host identities. `working_set.member_count` and `host_count` equal the independent baseline. `linked_count` is 0. Digest match. `result` is the count, with no identity string. `revit_get_selection` after the call has the same count, and the selection Revit shows is unchanged. `revit_get_context` `is_modified` stays false. An independent local read of `Document.IsModified` stays false.

3. **Linked capture.** Stage linked identities from the loaded link. Two link instances that share one linked UniqueId are two members. `linked_count` equals that independent count. Digest match. A second capture that stages a bare UniqueId for a linked element returns `WORKING_SET_MEMBER_REJECTED` and does not change the member count of the set already stored.

4. **Reuse and idle renewal.** Call again with `source_set_id`. `source_set.member_count` matches the stored count. The digest still matches the first capture. `source_set.expires_at` is 30 minutes after this success. Record that the deadline moved, and the delta in minutes. Do not wait out the 30-minute idle window in this session. `WORKING_SET_EXPIRED` is not a required observation here.

5. **Immutable derivative.** In that reuse, `captureMembers` stores a second set. The first set's member count and digest match are unchanged. The new set has its own member count. Record both counts and both match or mismatch results.

6. **Client isolation.** A second stdio server process, pointed at the same Revit instance, cannot read the first process's set. The error code is `WORKING_SET_NOT_FOUND`. The first process still reads its own set, and the member count is unchanged.

7. **Assistant New Chat.** From BIM-IT Assistant, capture a set, retain its ID locally and verify reuse. Start New Chat and establish the same document with a successful document-bound read such as `revit_get_selection`. Retry that exact set ID and verify `WORKING_SET_NOT_FOUND`. Context lookup alone can leave the conversation unbound and return `no_source_document` before registry access. A capture in the new chat succeeds with its own count. A set owned by the other stdio process is still readable by that process.

8. **Document-close cleanup.** Close the disposable document successfully. A later call does not return the previous member count for that document. Record the error code. Do not record the document id. Reopening a model is a different document for this check.

9. **Selection and the model, after the whole session.** The selection count from `revit_get_selection` equals the count taken before the first capture, and the selection Revit shows is the same. `is_modified` is still false on `revit_get_context` and on the independent local read. No write, preview, apply, proposal, or save tool was called.

## After the session

Keep the local notes on Dave's machine. A later public record, if Dave asks for one, uses only the fields in "What may leave the machine". This procedure does not authorize opening Revit. Dave's authorization does.
