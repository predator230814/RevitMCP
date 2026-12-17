# D.1.0b.2 explicit working-set drop

`revit_drop_working_set` requires `document_id` and `set_id` and accepts optional `instance_id`. The MCP server injects its existing lease for that instance. Protocol 35 adds the drop RPC and preserves protocol 34 capabilities. The tool has readOnly=false, destructive=true, idempotent=true and openWorld=false.

The Addin compares the exact stored document and owner under the registry lock. Removing the record frees its capacity immediately. Derivatives are independent records. A successful drop returns `{"dropped":true}`. A repeat or another client's lookup returns `WORKING_SET_NOT_FOUND`. An owner supplying another document gets `WORKING_SET_DOCUMENT_MISMATCH`. An owner observing a stored expired record in the correct document gets `WORKING_SET_EXPIRED` once. Drop uses the existing capability timeout and requires no active document or Revit transaction.

## Deterministic live procedure

After Dave authorizes a disposable model, keep client A connected throughout. Use the protocol 35 Release host. Verify the 28 names in tools/list and the four drop annotations. Record selection and modification state. Keep all identifiers local.

1. On A capture S from the disposable host using the source below. Require two host members and zero linked members. Bind S and create derivative D with `captureMembers(new[] { capturedHost[0] }, capturedLinked); return 1;`. Record D's count and digest locally before dropping S.

   ```csharp
   var members = new List<Element>();
   foreach (var element in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Conduit).WhereElementIsNotElementType())
   {
       members.Add(element);
       if (members.Count == 2) { break; }
   }
   captureMembers(members, capturedLinked);
   return members.Count;
   ```
2. On a second server B, drop S using A's document and set IDs. Expect `WORKING_SET_NOT_FOUND`. On A, drop S with a different nonempty document ID. Expect `WORKING_SET_DOCUMENT_MISMATCH`.
3. On A, drop S with its original document ID. Require exactly `{"dropped":true}`. Repeat and require `WORKING_SET_NOT_FOUND`. Reusing S must also return that code.
4. On A reuse D with `return capturedHost.Count + capturedLinked.Count;`. Require one host member and the same digest recorded for D in step 1. Drop D.
5. In BIM-IT Assistant, establish the active document with a successful document-bound selection read. Capture a fresh set with the two-member source above. In the same conversation call `revit_drop_working_set` with its set ID. Verify the actual tool call and the structured success, then reuse that ID and require `WORKING_SET_NOT_FOUND`. Compare native and MCP selection and modification state with the baseline.

## Revit 2026.5 live record

The tested Release build was `5353e31` on Revit 2026.5 build 26.5.10.38. The instance advertised protocol 35 and selected 35 during the handshake. The server listed 28 tools. Drop advertised all four annotations specified above.

| Check | Observation |
| --- | --- |
| Ownership and document binding | The second server received `WORKING_SET_NOT_FOUND`. The owner using a different document ID received `WORKING_SET_DOCUMENT_MISMATCH`. |
| Owner drop | The owner dropped a two-member host set and received exactly `{"dropped":true}`. Both a repeated drop and reuse of the original returned `WORKING_SET_NOT_FOUND`. |
| Derivative independence | After the source was dropped, the derivative still resolved one host member, zero linked members, and the same membership digest recorded before the drop. Its owner then successfully dropped it. |
| BIM-IT Assistant | An initial session used an older server and exposed capture only. After verifying the panel's server argument against the tested Release, the Assistant captured two members, called drop, received `{"is_error":false,"structured":{"dropped":true}}`, and received `WORKING_SET_NOT_FOUND` on reuse. |
| Model and selection | The direct MCP test started from a clean document with zero native selected IDs and zero native references. MCP reported the same clean state and empty selection after both drops. For the Assistant run, the same document returned `is_modified=false` with identical empty selection snapshots immediately before and after the test. |
| Independent pyRevit check | On the same open document, the native tuple `(Document.IsModified, selected element ID count, selected reference count)` was `(False, 0, 0)` before capture and `(False, 0, 0)` after the reuse attempt. Between readings, the Assistant captured two host conduits, dropped their set (`{"dropped":true}`), and received `WORKING_SET_NOT_FOUND` on reuse. The final pyRevit reading verified the document against the one retained at baseline. |
