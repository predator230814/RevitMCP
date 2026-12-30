# BIM-IT Workspace 15.1

For the read-only 15.2 batch, see the [production planner, pilot files and smoke test](PRODUCTION_PLANNER.md).

[Proposed ADR-0040](../adr/ADR-0040-assistant-workspace.md) describes the shared session, draft lifetime and safety boundaries.

## One Revit smoke test · [PASS on Revit 2026.5](REVIT_2026_5_SMOKE.md)

1. Open BIM-IT Assistant in a test project. Choose **Try sheet layout** in an empty chat or send `/sheet`. Click **Open Workspace**. Move the window to a second monitor if available, resize it and confirm Revit remains interactive.
2. Drag **Detail** onto **Plan**. Check both overlap warnings. Set Detail to X 526 and Y 48, then choose **Set position**. The warning should clear. Collapse and restore each side panel. These interactions should add no chat turns.
3. Send **Move Plan 20 mm right** once. Plan should move 20 mm right with a single revision increment (X 48 to 68 if Plan was untouched). Close the window. Check the same conversation in the pane and reopen the card to verify the positions and revision. Expect no Revit changes or approval request.

## Standalone evidence

These are WebView2 captures from the built Add-in UI in a standalone WPF harness. It used the Assistant host and named pipe with simulated MCP and provider connections. The harness verified a local command, a property edit, both panels collapsing, closing and reopening, a pointer drag clearing the overlap, and return to the pane for a simulated review. No Revit session or live inference was used.

[Conversation card](card.png) · [Return to the pane](pane.png)

![Plan after the local chat adjustment](adjusted.png)

![Detail overlaps Plan after a property edit](overlap.png)
