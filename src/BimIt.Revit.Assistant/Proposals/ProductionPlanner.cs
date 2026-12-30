using System.Text.Json;
using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Assistant;

internal static class ProductionPlanner
{
    private static bool Same(string? a, string b) => StringComparer.OrdinalIgnoreCase.Equals(a?.Trim(), b);

    public static SheetLayout Resolve(string file, ProductionInput input, ProductionInventory model)
    {
        var rows = new List<ProductionRow>();
        var views = new List<SheetViewport>();
        foreach (var request in input.Rows)
        {
            var group = input.Rows.Where(r => Same(r.Number, request.Number)).ToArray();
            var number = group[0].Number;
            var sheet = Match(number, model.Sheets.Where(s => Same(s.Number, number)), true, out var actual);
            if (group.Any(r => !Same(r.Sheet, request.Sheet)) || actual is not null && !Same(actual.Name, request.Sheet))
                sheet = new(number, "unresolved", Issue: "Conflicting names for this sheet number");
            else if (group.Any(r => !Same(r.TitleBlock, request.TitleBlock)))
                sheet = new(number, "unresolved", Issue: "Conflicting title blocks for this sheet");

            var view = Match(request.View, model.Views.Where(v => Same(v.Name, request.View)), true, out var existing);
            if (input.Rows.Any(r => r.Row != request.Row && Same(r.View, request.View)))
            {
                view = new(request.View, "unresolved", Issue: "Duplicate view name in batch");
                existing = null;
            }

            var row = new ProductionRow(request.Row, request.Sheet, sheet, view,
                Reference(request.Level, model.Levels), Reference(request.Template, model.Templates),
                Reference(request.TitleBlock, model.Titles), Reference(request.ScopeBox, model.Scopes),
                existing?.ViewType, existing?.Scale, existing?.DetailLevel);

            // Estimated paper rectangles only. Never infer a measured extent from a view scale.
            var index = rows.Count(r => r.Sheet.Name == number);
            int height = group.Length <= 2 ? 420 : group.Length <= 4 ? 205 : 130;
            views.Add(new(row.Key, 40 + index % 2 * 390, 36 + index / 2 * (height + 18), 360, height));
            rows.Add(row);
        }

        var counts = new InventoryCounts(model.Sheets.Length, model.Views.Length, model.Templates.Length,
            model.Levels.Length, model.Titles.Length, model.Scopes?.Length);
        var batch = new ProductionBatch(model.DocumentId, file, input.Worksheet, counts, rows.AsReadOnly());
        var draft = new SheetLayout(Guid.NewGuid(), 1, 841, 594, views.AsReadOnly(), batch);
        if (!draft.IsValid() || JsonSerializer.SerializeToUtf8Bytes(draft, AssistantIpc.Options).Length > 64000)
            throw new InvalidDataException();
        return draft;
    }

    private static PlanItem? Reference(string name, InventoryElement[]? inventory)
    {
        if (name.Length == 0) return null;
        if (inventory is null) return new(name, "unresolved", Issue: "Inventory unavailable");
        return Match(name, inventory.Where(i => Same(i.Name, name)
            || i.Family is not null && Same($"{i.Family} / {i.Name}", name)), false, out _);
    }

    private static PlanItem Match(string name, IEnumerable<InventoryElement> candidates, bool canPropose, out InventoryElement? match)
    {
        var items = candidates.Take(2).ToArray();
        match = items.Length == 1 ? items[0] : null;
        return items.Length switch
        {
            1 => new(name, "existing", items[0].Id),
            0 when canPropose => new(name, "proposed"),
            0 => new(name, "unresolved", Issue: "No match in project"),
            _ => new(name, "unresolved", Issue: "Multiple project matches"),
        };
    }
}
