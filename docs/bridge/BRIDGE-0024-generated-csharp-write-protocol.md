# BRIDGE-0024: Generated C# write protocol

- Status: Historical as of 2026-12-03 (PR #144). Protocol 28 carried CAP-0021 write policy 1; current binaries use write policy 2 on protocol 29, see [BRIDGE-0025](BRIDGE-0025-csharp-policy-v3-protocol.md), and do not advertise 28.
- Date: 2026-12-01
- Capability: [CAP-0021](../capabilities/CAP-0021-controlled-generated-csharp-write.md)
- Architecture: [ADR-0029](../adr/ADR-0029-controlled-generated-csharp-write-executor.md)
- Related: [BRIDGE-0023](BRIDGE-0023-csharp-query-policy-v2-protocol.md) (protocol 27, CAP-0020 policy v2)

## Why the protocol changes

BRIDGE-0001 requires a new protocol version when a newer peer requires a guarantee that an older peer does not provide under the same version. Controlled generated C# write is a new transport contract and a new security guarantee. It must not silently reuse protocol 27.

## RPC

| Method | Role |
| --- | --- |
| `revit.preview_csharp_write` | Compile, policy, preview execute, rollback, intent |
| `revit.apply_csharp_write` | Apply exact approved intent |

`SupportsGeneratedCSharpWrite` is true only for `{28}`. Numeric `version >= N` checks are not used.

`SupportsRunCSharpQuery` remains true for `{27, 28}` so CAP-0020 policy v2 stays available on both negotiated 27 and 28.

## Advertisement

A full current host that composes both `IRevitRunCSharpQueryService` and `IRevitGeneratedCSharpWriteService` with the complete protocol-25 prefix advertises:

```text
[28, 27, 25, 24, ..., 1]
```

Protocol 26 remains historical and is not advertised.

A full host with the C# query service but without the generated-write service advertises `RunCSharpQueryPolicyV2Versions`:

```text
[27, 25, 24, ..., 1]
```

## Negotiation matrix

| Server | Addin | Selected | CAP-0020 | CAP-0021 |
| --- | --- | --- | --- | --- |
| current `[28, 27, 25, …]` | current `[28, 27, 25, …]` | 28 | available | available |
| current `[28, 27, 25, …]` | query-only `[27, 25, …]` | 27 | available | unavailable before execution |
| query-only `[27, 25, …]` | current `[28, 27, 25, …]` | 27 | available | unavailable before execution |
| either side offers only unknown `29` | — | none / reject | — | — |

Unknown protocol 29 supports nothing.

## What protocol 28 preserves

Protocol 28 preserves every protocol-27 capability by explicit membership, including CAP-0020 policy v2 `revit.run_csharp_query`. Production `tools/list` becomes 25 (`revit_preview_csharp_write` and `revit_apply_csharp_write` added). As of the 2026-12-02 product decision, local write activation is on unless `csharp_write_enabled` is explicitly false. A missing file or a valid schema-1 file that omits the key is enabled. Malformed configuration stays fail-closed. CAP-0020 `csharp_query_enabled` is unchanged and still defaults off. The 2026-12-01 capability acceptance had shipped write default-off.
