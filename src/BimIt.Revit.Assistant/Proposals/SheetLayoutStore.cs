using System.Text.RegularExpressions;
using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Assistant;

// The Assistant host serializes pipe requests. Only this store commits paper coordinates.
internal sealed partial class SheetLayoutStore(AssistantProposalRegistry registry)
{
    private AssistantProposalAuthority _authority;
    private SheetLayout? _draft;

    public SheetLayout? Current => registry.IsCurrent(_authority) ? _draft : null;

    public void Clear()
    {
        registry.Release(_authority);
        _draft = null;
    }

    public bool Move(SheetMove edit)
    {
        var draft = Current;
        if (draft is null || edit.Id != draft.Id || edit.Revision != draft.Revision || !edit.IsValid())
        {
            return false;
        }

        var views = draft.Views.ToArray();
        var index = Array.FindIndex(views, v => v.Name == edit.Name);
        var view = views[index];
        if (edit.X + view.Width > draft.Width || edit.Y + view.Height > draft.Height
            || (edit.X == view.X && edit.Y == view.Y))
        {
            return false;
        }

        views[index] = view with { X = edit.X, Y = edit.Y };
        _draft = draft with { Revision = checked(draft.Revision + 1), Views = Array.AsReadOnly(views) };
        return true;
    }

    // A deliberately small local language. Never interpret model output as an edit.
    [GeneratedRegex(@"^move (?:the )?(plan|section|detail)(?: viewport)? ([1-9][0-9]{0,2}) ?mm (right|left|up|down)[.!]?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Adjustment();

    public AssistantAgentTurn? LocalTurn(string text)
    {
        text = text.Trim();
        if (text == "/sheet")
        {
            if (Current is null)
            {
                _authority = registry.Activate(AssistantProposalKind.SheetLayout, null);
                _draft = new SheetLayout(Guid.NewGuid(), 1, 841, 594, Array.AsReadOnly<SheetViewport>(
                    [new("Plan", 48, 48, 424, 280), new("Section", 48, 370, 424, 150), new("Detail", 526, 48, 260, 280)]));
            }

            return new("BIM-IT Assistant", "The synthetic sheet is ready. Drag a viewport or try “Move Plan 20 mm right”. Changes stay in this chat.", false);
        }

        var match = Adjustment().Match(text);
        if (!match.Success || Current is not { } draft)
        {
            return null;
        }

        var view = draft.Views.Single(v => v.Name.Equals(match.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
        var distance = int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        var (dx, dy) = match.Groups[3].Value.ToLowerInvariant() switch
        {
            "right" => (distance, 0),
            "left" => (-distance, 0),
            "up" => (0, -distance),
            _ => (0, distance),
        };
        var edit = new SheetMove(draft.Id, draft.Revision, view.Name, view.X + dx, view.Y + dy);
        return Move(edit)
            ? new("BIM-IT Assistant", $"Moved {view.Name} to X {edit.X} mm, Y {edit.Y} mm on the synthetic sheet.", false)
            : new("BIM-IT Assistant", "That move would leave the sheet. The draft is unchanged.", true);
    }

    public string WithContext(string text)
    {
        if (Current is not { } draft)
        {
            return text;
        }

        var views = string.Join("; ", draft.Views.Select(v => $"{v.Name} x={v.X} y={v.Y} w={v.Width} h={v.Height}"));
        return $"[Synthetic Workspace draft r{draft.Revision}, {draft.Width} x {draft.Height} mm, top-left origin, Y down. " +
            $"Current positions supersede previous positions. {views}. For this draft answer from these data only. " +
            "It has no Revit counterpart. Only the user can edit via the canvas or a command like Move Plan 20 mm right.]\n" + text;
    }
}
