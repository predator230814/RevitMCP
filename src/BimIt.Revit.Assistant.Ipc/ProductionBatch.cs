namespace BimIt.Revit.Assistant.Ipc;

// Revit references are evidence only. Edits target a draft-local row key.
public sealed record PlanItem(string Name, string State, string? ElementRef = null, string? Issue = null)
{
    internal bool IsValid() => ProductionBatch.Label(Name) && (State switch
    {
        "existing" => ProductionBatch.Label(ElementRef) && Issue is null,
        "proposed" => ElementRef is null && Issue is null,
        "unresolved" => ElementRef is null && ProductionBatch.Label(Issue),
        _ => false,
    });
}

public sealed record ProductionRow(
    int Row, string SheetName, PlanItem Sheet, PlanItem View,
    PlanItem? Level, PlanItem? ViewTemplate, PlanItem? TitleBlock, PlanItem? ScopeBox,
    string? ViewType, int? Scale, string? DetailLevel)
{
    public string Key => "R" + Row.ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal bool IsValid() => Row is >= 2 and <= 1048576 && ProductionBatch.Label(SheetName)
        && Sheet?.IsValid() == true && View?.IsValid() == true
        && new[] { Level, ViewTemplate, TitleBlock, ScopeBox }.All(item => item is null || item.IsValid() && item.State != "proposed")
        && (View.State == "existing" ? ProductionBatch.Label(ViewType) && Scale is >= 0 && ProductionBatch.Label(DetailLevel)
            : ViewType is null && Scale is null && DetailLevel is null);
}

public sealed record InventoryCounts(int Sheets, int Views, int Templates, int Levels, int TitleBlocks, int? ScopeBoxes);

public sealed record ProductionBatch(
    string DocumentId, string File, string Worksheet, InventoryCounts Inventory, IReadOnlyList<ProductionRow> Rows)
{
    public const int MaxRows = 12;
    public const int MaxPerSheet = 6;

    internal static bool Label(string? text) => !string.IsNullOrWhiteSpace(text)
        && text.Length <= 180 && !text.Any(char.IsControl);

    internal bool IsValid(IReadOnlyList<SheetViewport> views) =>
        Label(DocumentId) && Label(File) && !File.Contains('/') && !File.Contains('\\') && Label(Worksheet)
        && Inventory is { Sheets: >= 0, Views: >= 0, Templates: >= 0, Levels: >= 0, TitleBlocks: >= 0, ScopeBoxes: null or >= 0 }
        && Rows is { Count: > 0 and <= MaxRows } && Rows.Count == views.Count
        && Rows.All(row => row?.IsValid() == true)
        && Rows.Select(r => r.Key).SequenceEqual(views.Select(v => v.Name))
        && Rows.GroupBy(r => r.Sheet.Name, StringComparer.OrdinalIgnoreCase).All(g => g.Count() <= MaxPerSheet);
}
