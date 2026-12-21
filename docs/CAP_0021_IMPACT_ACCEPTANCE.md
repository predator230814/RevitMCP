# CAP-0021 impact presentation · live acceptance

Status — pending production validation. Use only a synthetic disposable copy in an isolated Revit profile. Keep the experimental lab unregistered. Do not overwrite the installed product.

1. Record the reviewed commit, Revit build, runtime and loaded add-in path and hash. Check the matching UI revision in both bundles. Use a blank plan containing a movable point-based fixture, two valid types with distinct Type Marks and one tag displaying Type Mark. Record instance Comments, Mark, tag text/head and scale. Prepare a vertical section and a rotated view for projection checks.
2. Request one generated C# preview at a time. Specify the exact operation below, the selected object and preview only. Confirm CAP-0021 was used. Compare the local card with the preview lines and technical groups. Reject each preview. Verify the original selection targets, property values, tag count and view scale on the disposable model. No approval is required to run this checklist.
3. Run once with inline review and once using the existing dedicated approval fallback. At about 320 px check values wrap, the disclosure and decision buttons remain accessible, and warnings stay visible. Toggle Diagnostics while pending. Verify the same session remains, one rejection appears and no change is applied.

| Preview operation | Acceptance |
|---|---|
| Change blank instance Comments to a synthetic string | Before and after appear locally. A depth-only tag signal stays technical. Preserve any other observed changes or gaps. |
| Set the displayed Type Mark to a distinct value | Check the symbol and actual tag text when reported. Do not infer a tag text delta from the setter. |
| Set Mark to its existing value | No invented difference. Raw activity may be absent. |
| Swap between the two types | Show the type reference change and any measured text or position difference. |
| Move the fixture horizontally | Show XYZ movement and any measured tag shift separately. |
| Change plan scale | Show the scale before/after. Preserve extra unsupported IDs as unknown. |
| Move the tag head | Check in-plane displacement in the plan, rotated view and vertical section. A model Z move can be visible. Test depth alone and a combined movement. |
| Create another tag | Show creation prominently and confirm it disappears on rollback. |
| Delete the original tag | Show deletion prominently and confirm restoration. |

Also exercise a batch above 32 modified IDs, a long text value, an unsupported object and an annotation with a leader. Compare unique raw totals against the preview diagnostics. Record unknown counts, field omissions, any warnings and time spent on the UI thread. Include a deliberately inaccurate script title. It must appear only as unverified script content. Check that stale or foreign-document cases retain their existing vetoes. Do not publish model values or screenshots from private projects.
