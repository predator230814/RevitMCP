using System.Text.Json.Serialization;

namespace BimIt.Revit.Assistant.Ipc;

// Paper millimetres from the upper left. These identifiers never refer to Revit elements.
public sealed record SheetViewport(string Name, int X, int Y, int Width, int Height);

public sealed record SheetLayout(Guid Id, int Revision, int Width, int Height, IReadOnlyList<SheetViewport> Views)
{
    public bool IsValid() =>
        Id != Guid.Empty && Revision > 0 && Width == 841 && Height == 594
        && Views is { Count: 3 }
        && Views.All(v => v is not null && v.Name is "Plan" or "Section" or "Detail"
            && v.Width is > 0 and <= 841 && v.Height is > 0 and <= 594
            && v.X >= 0 && v.X <= Width - v.Width && v.Y >= 0 && v.Y <= Height - v.Height)
        && Views.Select(v => v.Name).Distinct().Count() == Views.Count;
}

public sealed record SheetMove(Guid Id, int Revision, string Name, [property: JsonRequired] int X, [property: JsonRequired] int Y)
{
    public bool IsValid() => Id != Guid.Empty && Revision > 0 && Name is "Plan" or "Section" or "Detail"
        && X is >= 0 and < 841 && Y is >= 0 and < 594;
}
