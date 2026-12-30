using System.Text.Json;
using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Addin.Assistant;

internal sealed partial class AssistantShell
{
    // Presentation only. The Assistant returns a complete replacement after each commit.
    private SheetLayout? _sheet;
    private string _submission = Guid.NewGuid().ToString("N");
    private bool _editingSheet;
    private string? _workspaceError;

    internal bool CanPresentWorkspace => _sheet is not null && _approvalReview is null && _assistantState == "ready";

    internal void WorkspaceClosed()
    {
        _submission = Guid.NewGuid().ToString("N");
        PostSnapshot();
    }

    private void ClearWorkspace()
    {
        _sheet = null;
        _workspaceError = null;
        _submission = Guid.NewGuid().ToString("N");
    }

    private void AddWorkspaceSnapshot(Dictionary<string, object?> snapshot)
    {
        snapshot["submission"] = _busy || _editingSheet ? null : _submission;
        snapshot["workspaceOpen"] = CanPresentWorkspace && _pane?.WorkspaceOpen == true;
        snapshot["editingSheet"] = _editingSheet;
        snapshot["workspaceError"] = _workspaceError;
        if (_sheet is { } sheet && _assistantState == "ready")
        {
            snapshot["sheet"] = JsonSerializer.SerializeToElement(sheet, AssistantIpc.Options);
        }
    }

    // Consume the page ticket before enqueueing. A duplicate must never wait behind
    // the first submission and execute on a later revision.
    private bool AcceptSubmission(AssistantPageParse parsed)
    {
        if (parsed.Token != _submission || _busy || _editingSheet)
        {
            PostSnapshot();
            return false;
        }

        _submission = Guid.NewGuid().ToString("N");
        _workspaceError = null;
        return true;
    }

    private void HandleWorkspace(AssistantPageParse parsed)
    {
        if (!CanPresentWorkspace || !AcceptSubmission(parsed))
        {
            return;
        }

        if (parsed.Intent == AssistantPageIntent.OpenWorkspace)
        {
            if (_pane?.OpenWorkspace() != true)
            {
                _workspaceError = "Workspace could not open. Your draft is still in the Assistant.";
            }

            PostSnapshot();
            return;
        }

        if (_pane?.WorkspaceOpen != true || parsed.Move is not { } edit
            || _sheet?.Id != edit.Id || _sheet.Revision != edit.Revision)
        {
            PostSnapshot();
            return;
        }

        _editingSheet = true;
        PostSnapshot();
        Sequence(() => MoveViewportAsync(edit));
    }

    private async Task MoveViewportAsync(SheetMove edit)
    {
        try
        {
            using var timeout = new CancellationTokenSource(_timeouts.Workflow);
            var response = await _link.MoveViewportAsync(edit, timeout.Token).ConfigureAwait(false);
            if (response?.Kind != AssistantIpcKind.SheetResult)
            {
                throw new InvalidOperationException();
            }

            if (_sheet?.Id == edit.Id)
            {
                _sheet = response.Sheet;
                _workspaceError = response.IsError ? "Move rejected. Check the current position and try again." : null;
            }
        }
        catch (Exception)
        {
            // An unknown commit outcome must never be retried automatically.
            ClearWorkspace();
            _workspaceError = "Move not confirmed. Use /sheet to retrieve the current draft.";
        }
        finally
        {
            _editingSheet = false;
            PostSnapshot();
        }
    }
}
