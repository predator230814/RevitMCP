using System.Text.Json;

namespace BimIt.Revit.Assistant;

internal sealed record InventoryElement(string Id, string Name, string? Number = null,
    string? ViewType = null, int? Scale = null, bool Template = false, string? Family = null, string? DetailLevel = null);

internal sealed record ProductionInventory(string DocumentId, InventoryElement[] Sheets, InventoryElement[] Views,
    InventoryElement[] Templates, InventoryElement[] Levels, InventoryElement[] Titles, InventoryElement[]? Scopes);

// Deterministic Assistant workflow. No spreadsheet value is ever sent to MCP.
internal sealed class ProductionReader(IAssistantToolSession session, string instance)
{
    private const string Properties = "revit_api.element_properties";
    private const string ScopeQuery = """
        var boxes = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_VolumeOfInterest).WhereElementIsNotElementType();
        return boxes.Select(b => new { id = elementRef(b), name = b.Name }).ToList();
        """;

    private readonly HashSet<string> _tools = [];
    public IReadOnlyList<string> UsedTools => _tools.ToArray();

    public async Task<ProductionInventory> ReadAsync(CancellationToken token)
    {
        var document = await ContextAsync(token);
        var sheets = await PagesAsync(document, "ViewSheet", ["Name", "SheetNumber"], token);
        var views = await PagesAsync(document, "View", ["Name", "IsTemplate", "ViewType", "Scale", "DetailLevel"], token);
        var levels = await PagesAsync(document, "Level", ["Name"], token);
        var titles = await PagesAsync(document, "TitleBlock", [], token);

        // Scope boxes have no dedicated concrete Element subclass. Local CAP-0020
        // opt-in and result budgets still apply. Unavailable is distinct from zero.
        var scope = await CallAsync("revit_run_csharp_query", new()
        {
            ["document_id"] = document, ["source"] = ScopeQuery,
        }, token);
        var boxes = scope.IsError ? null : Result(scope).GetProperty("result").EnumerateArray()
            .Select(b => new InventoryElement(Text(b, "id"), Text(b, "name"))).ToArray();

        if (await ContextAsync(token) != document) throw new InvalidDataException();
        return new(document, sheets, views.Where(v => !v.Template && v.ViewType != "DrawingSheet").ToArray(),
            views.Where(v => v.Template).ToArray(), levels, titles, boxes);
    }

    private async Task<string> ContextAsync(CancellationToken token)
    {
        var context = Result(await CallAsync(AssistantTools.GetContext, new(), token));
        var project = context.GetProperty("document");
        if (Text(context.GetProperty("instance"), "instance_id") != instance || Text(project, "kind") != "project")
            throw new InvalidDataException();
        return Text(project, "document_id");
    }

    private async Task<InventoryElement[]> PagesAsync(string document, string type, string[] properties, CancellationToken token)
    {
        bool titles = type == "TitleBlock";
        var className = "Autodesk.Revit.DB." + type;
        var elements = new Dictionary<string, InventoryElement>(StringComparer.Ordinal);
        var cursors = new HashSet<string>();
        string? cursor = null;
        int? total = null;
        do
        {
            var args = new Dictionary<string, object?> { ["document_id"] = document, ["page_size"] = 200 };
            if (cursor is not null) args["cursor"] = cursor;
            if (titles)
                args["category_tokens"] = new[] { "OST_TitleBlocks" };
            else
            {
                args["operation"] = Properties;
                args["contract_version"] = 1;
                args["inputs"] = new { type_name = className, properties };
            }

            var page = Result(await CallAsync(titles ? "revit_query_family_types" : "revit_read", args, token));
            var context = page.GetProperty("context");
            if (Text(context, "instance_id") != instance || Text(context, "document_id") != document)
                throw new InvalidDataException();

            var result = titles ? page : page.GetProperty("result");
            var summary = result.GetProperty("summary");
            if (!titles && (Text(page, "operation") != Properties || page.GetProperty("contract_version").GetInt32() != 1
                || Text(summary, "type_name") != className))
                throw new InvalidDataException();

            int count = summary.GetProperty(titles ? "matched_type_count" : "matched_element_count").GetInt32();
            total ??= count;
            var rows = result.GetProperty(titles ? "types" : "elements");
            if (count != total || count > 10000 || result.GetProperty("returned_count").GetInt32() != rows.GetArrayLength())
                throw new InvalidDataException();
            foreach (var row in rows.EnumerateArray())
            {
                var item = Element(type, row);
                if (!elements.TryAdd(item.Id, item)) throw new InvalidDataException();
            }

            cursor = page.GetProperty("next_cursor").GetString();
            bool complete = page.GetProperty("complete").GetBoolean();
            if (complete != (cursor is null) || complete != (elements.Count == total)
                || cursor is not null && (elements.Count > total || !cursors.Add(cursor) || cursors.Count >= 100))
                throw new InvalidDataException();
        }
        while (cursor is not null);
        return elements.Values.ToArray();
    }

    private static InventoryElement Element(string type, JsonElement row)
    {
        if (type == "TitleBlock")
        {
            if (Text(row, "category_token") != "OST_TitleBlocks") throw new InvalidDataException();
            return new(Text(row, "type_ref"), Text(row, "type_name"), Family: Text(row, "family_name"));
        }

        var values = row.GetProperty("values").EnumerateArray().ToDictionary(v => Text(v, "name"));
        var id = Text(row, "element_ref");
        var name = Text(values["Name"], "text");
        return type switch
        {
            "ViewSheet" => new(id, name, Text(values["SheetNumber"], "text")),
            "View" => new(id, name, ViewType: Text(values["ViewType"], "text"),
                Scale: values["Scale"].GetProperty("integer").GetInt32(),
                Template: values["IsTemplate"].GetProperty("boolean").GetBoolean(),
                DetailLevel: Text(values["DetailLevel"], "text")),
            _ => new(id, name),
        };
    }

    private Task<AssistantToolCall> CallAsync(string tool, Dictionary<string, object?> args, CancellationToken token)
    {
        args["instance_id"] = instance;
        _tools.Add(tool);
        return session.CallAsync(tool, args, token);
    }

    private static JsonElement Result(AssistantToolCall call) =>
        !call.IsError && call.Structured is { } data ? data : throw new InvalidDataException();

    private static string Text(JsonElement obj, string key) =>
        obj.GetProperty(key).GetString() is { Length: > 0 } text ? text : throw new InvalidDataException();
}
