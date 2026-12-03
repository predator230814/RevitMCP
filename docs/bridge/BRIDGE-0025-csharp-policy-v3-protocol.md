# BRIDGE-0025: Generated C# policy revision (protocol 29)

- Status: Implemented in PR #144. Live validation on RevitAPI 26.5.10.0 in [CAP_0020_0021_REVIT_API_26_5_10_VALIDATION.md](../CAP_0020_0021_REVIT_API_26_5_10_VALIDATION.md).
- Date: 2026-12-03
- Capabilities: [CAP-0020](../capabilities/CAP-0020-bounded-generated-csharp-read.md), [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md)
- Architecture: [ADR-0028](../adr/ADR-0028-bounded-generated-csharp-read-executor.md) (policy versioning), [ADR-0029](../adr/ADR-0029-controlled-generated-csharp-write-executor.md)
- Supersedes for current binaries: [BRIDGE-0023](BRIDGE-0023-csharp-query-policy-v2-protocol.md) (protocol 27) and [BRIDGE-0024](BRIDGE-0024-generated-csharp-write-protocol.md) (protocol 28), both now historical

## Why the protocol changes

[BRIDGE-0001](BRIDGE-0001-handshake-and-version-negotiation.md) requires a new protocol version when a newer peer needs a guarantee that an older peer does not provide under the same version. Precedent: policy 1 to policy 2 moved protocol 26 to 27 ([BRIDGE-0023](BRIDGE-0023-csharp-query-policy-v2-protocol.md)).

Policy numbers: READ is **3**, WRITE is **4**. **1** (historical write) and **2** (historical read) are reserved and never reused. The CompilerHost dispatches on `PolicyVersion` alone, and the response validation, the cache key, and the shared entry-point signature do not distinguish a historical mode from a current one, so a reused number would let a mixed Addin/CompilerHost pair run one policy under the other's label. A current CompilerHost rejects 1 and 2 in both modes with `invalid_request`, and the Addin rejects any CompilerHost response whose policy number differs from the request. Tests: `CompilerPolicyNumberCompatibilityTests`.

Three guarantees change together:

1. The deny inventory grows. Every overload of `ParameterUtils.DownloadParameter`, `DownloadParameterOptions` and `DownloadCompanyName` is rejected on the resolved member symbol. This applies to previously supported identities too.
2. Reviewed `RevitAPI` identities are 26.5.0.0 and 26.5.10.0 (`CompilerProtocol.SupportedApiVersions`). Exact identity equality between the loaded assembly and the compiler reference is unchanged.
3. The Server output schema for `revit_run_csharp_query` declares `policy_version` 3 and `revit_api.version` in `{26.5.0.0, 26.5.10.0}`. A Server built before this change declares only 26.5.0.0 and policy 2, so it would reject results from a 26.5.10.0 Addin.

## Versions

| Item | Before | After |
| --- | --- | --- |
| CAP-0020 read policy | 2 | **3** |
| CAP-0021 write policy | 1 | **4** (policy numbers 1 and 2 are reserved, see below) |
| Current Bridge protocol | 28 | **29** |
| Current advertisement | `[28, 27, 25, …, 1]` | `[29, 25, 24, …, 1]` |
| `SupportsRunCSharpQuery` | `{27, 28}` | `{29}` |
| `SupportsGeneratedCSharpWrite` | `{28}` | `{29}` |
| Reviewed RevitAPI | 26.5.0.0 | 26.5.0.0, 26.5.10.0 |
| Server output schema | policy 2, version 26.5.0.0 | policy 3, version enum |
| Production `tools/list` | 25 | 25 |

All other capabilities keep explicit membership: every predicate that included 28 also includes 29. Protocols 26, 27, and 28 are historical and not advertised.

## Mixed deployments

| Server | Addin | Selected | Generated C# |
| --- | --- | --- | --- |
| current `[29, 25, …]` | current `[29, 25, …]` | 29 | CAP-0020 and CAP-0021 available |
| current | historical 28 `[28, 27, 25, …]` | 25 | unavailable. Non-C# tools work. |
| current | historical 27 or 26 | 25 | unavailable. Non-C# tools work. |
| historical 28, 27, or 26 | current | 25 | unavailable. Non-C# tools work. |
| current | offers only unknown `30` | none | rejected |

No pair runs generated C# under a different policy, and an old Server never sees a 26.5.10.0 result it cannot validate. With 25 selected, `revit_run_csharp_query` and the write tools return `BRIDGE_PROTOCOL_INCOMPATIBLE` (explicit instance) or no eligible instance (unspecified). The Addin, CompilerHost, and Server ship together, so a mixed pair is a partial upgrade. Explicit-instance calls still reach the handshake and fail with the protocol message.

A Revit session that composes the C# query service advertises `[29, 25, …]` whether or not the write service is composed. Calling a write RPC on an endpoint without the write service returns the existing "not available on this endpoint" error.

## Interaction with PR #143

PR #143 (trusted execution context, ADR-0030) currently proposes write policy 3 and protocol 29. Once this change merges those numbers are taken (3 is the read policy, 4 is write policy 4, 29 is this protocol). On rebase, #143 needs: write policy **5**, protocol **30**, `SupportsGeneratedCSharpWrite = {30}`, `SupportsRunCSharpQuery = {29, 30}`, advertisement `[30, 25, …]`, its BRIDGE document renumbered **BRIDGE-0026**, and ADR-0030 text updated to say write policy 5. Policy numbers 1 and 2 stay reserved. #143 has not been modified. #143 has not been modified.
