# D.1.0b.2 explicit working-set drop

`revit_drop_working_set` requires `document_id` and `set_id` and accepts optional `instance_id`. The MCP server injects its existing lease for that instance. Protocol 35 adds the drop RPC and preserves protocol 34 capabilities. The tool has readOnly=false, destructive=true, idempotent=true and openWorld=false.

The Addin compares the exact stored document and owner under the registry lock. Removing the record frees its capacity immediately. Derivatives are independent records. A successful drop returns `{"dropped":true}`. A repeat or another client's lookup returns `WORKING_SET_NOT_FOUND`. An owner supplying another document gets `WORKING_SET_DOCUMENT_MISMATCH`. An owner observing a stored expired record in the correct document gets `WORKING_SET_EXPIRED` once. Drop uses the existing capability timeout and requires no active document or Revit transaction.

## Deterministic live procedure

After Dave authorizes a disposable model, keep client A connected throughout. Use the protocol 35 Release host. Verify the 28 names in tools/list and the four drop annotations. Record selection and modification state. Keep all identifiers local.

1. On A capture an empty source S with `captureMembers(capturedHost, capturedLinked); return 0;`. Bind S and use the same source to create derivative D.
2. On a second server B, drop S using A's document and set IDs. Expect `WORKING_SET_NOT_FOUND`. On A, drop S with a different nonempty document ID. Expect `WORKING_SET_DOCUMENT_MISMATCH`.
3. On A, drop S with its original document ID. Require exactly `{"dropped":true}`. Repeat and require `WORKING_SET_NOT_FOUND`. Reusing S must also return that code.
4. On A reuse D with `return capturedHost.Count + capturedLinked.Count;`. Require zero and the original digest. Drop D. Compare final selection and modification state with the baseline.

Record counts, digest comparisons and error codes. Live validation is pending.
