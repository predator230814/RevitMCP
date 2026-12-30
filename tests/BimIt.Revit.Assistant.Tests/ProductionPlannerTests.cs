using System.Text.Json;
using BimIt.Revit.Assistant.Ipc;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class ProductionPlannerTests
{
    private const string Header = "SheetNumber,SheetName,ViewName,Level,ViewTemplate,TitleBlock,ScopeBox\n";

    internal static string Pilot(string extension) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../..", "docs", "workspace", "pilot." + extension));

    private static ProductionInput Csv(string text, bool truncated = false)
    {
        using var file = new AssistantDocumentArtifact("test.csv", AssistantDocumentKind.Csv, 10, text, truncated, [], false, null);
        return ProductionInput.Read(file);
    }

    [Fact]
    public void Both_pilots_preserve_source_rows_and_conflicts_and_match_actual_refs()
    {
        using var book = AssistantDocumentReader.Read(Pilot("xlsx")).Artifact!;
        using var csv = AssistantDocumentReader.Read(Pilot("csv")).Artifact!;
        var input = ProductionInput.Read(book);
        Assert.Equal("Batch", input.Worksheet);
        Assert.Equal(4, input.Rows.Count);
        Assert.Equal(input.Rows.ToArray(), ProductionInput.Read(csv).Rows.ToArray());
        var draft = ProductionPlanner.Resolve(book.DisplayName, input, new("doc",
            [new("s", "Ground floor", "P-101")], [new("v", "LEVEL 1", ViewType: "FloorPlan", Scale: 100, DetailLevel: "Fine")],
            [], [new("l", "Level 1")], [], []));
        var rows = draft.Batch!.Rows;
        Assert.Equal("pilot.xlsx", draft.Batch.File);
        Assert.Equal("s", rows[1].Sheet.ElementRef);
        Assert.Equal("v", rows[0].View.ElementRef);
        Assert.Equal(100, rows[0].Scale);
        Assert.Equal("l", rows[0].Level!.ElementRef);
        Assert.Equal("proposed", rows[2].Sheet.State);
        Assert.Equal("proposed", rows[2].View.State);
        Assert.Equal("unresolved", rows[2].Level!.State);
        Assert.Equal(["R3", "R5"], rows.Where(r => r.View.Issue == "Duplicate view name in batch").Select(r => r.Key));
        Assert.False((draft with { Views = draft.Views.Reverse().ToArray() }).IsValid());
        Assert.False((draft with { Batch = draft.Batch with { Rows = [rows[0] with { View = new("Fake", "existing") }, .. rows.Skip(1)] } }).IsValid());
    }

    [Fact]
    public void Match_by_family_when_type_is_ambiguous_and_never_guess_missing_inventory()
    {
        var input = Csv(Header + "\n\"01\",\"Plan, \"\"A\"\"\",East,,Fine,A1,North\n01,Other,West,,Fine,A1,North\n02,Two,West 2,,,F / A1,");
        Assert.Equal(3, input.Rows[0].Row);
        Assert.Equal("Plan, \"A\"", input.Rows[0].Sheet);
        var draft = ProductionPlanner.Resolve("test.csv", input, new("doc", [], [],
            [new("t", "Fine")], [], [new("1", "A1", Family: "F"), new("2", "A1", Family: "G")], null));
        var rows = draft.Batch!.Rows;
        Assert.Equal("01", rows[0].Sheet.Name);
        Assert.Equal("unresolved", rows[0].Sheet.State);
        Assert.Equal("unresolved", rows[1].Sheet.State);
        Assert.Equal("t", rows[0].ViewTemplate!.ElementRef);
        Assert.Equal("unresolved", rows[0].TitleBlock!.State);
        Assert.Equal("Inventory unavailable", rows[0].ScopeBox!.Issue);
        Assert.Equal("1", rows[2].TitleBlock!.ElementRef);
    }

    [Fact]
    public void Reject_partial_or_malformed_batches_in_full()
    {
        var good = Header + "01,One,First,,,,\n";
        Assert.NotNull(Csv(good, true).Error);
        foreach (var invalid in new[] { "01,X,\"unfinished,,,,", "01,X,V,,,", "01,X,V,,,,,extra", "01,X,=1,,,,", ",X,V,,,," })
        {
            var rejected = Csv(good + invalid);
            Assert.Empty(rejected.Rows);
            Assert.NotNull(rejected.Error);
        }

        Assert.NotNull(Csv(Header + string.Concat(Enumerable.Repeat("1,A,B,,,,\n", 7))).Error);
        Assert.NotNull(Csv(Header + string.Concat(Enumerable.Range(1, 13).Select(i => $"{i},A,B,,,,\n"))).Error);
    }

    [Fact]
    public void Workbook_formulas_or_extra_worksheets_cannot_be_silently_imported()
    {
        using var stream = new MemoryStream();
        stream.Write(File.ReadAllBytes(Pilot("xlsx")));
        stream.Position = 0;
        using var doc = SpreadsheetDocument.Open(stream, true);
        var part = doc.WorkbookPart!;
        var shared = part.SharedStringTablePart?.SharedStringTable;
        var cell = part.WorksheetParts.Single().Worksheet!.Descendants<Cell>().Last();
        cell.CellFormula = new CellFormula("1+1");
        Assert.NotNull(ProductionInput.Workbook(part, shared)!.Error);
        cell.CellFormula = null;
        part.Workbook!.Sheets!.Append(new Sheet { Name = "Extra", SheetId = 2 });
        Assert.Null(ProductionInput.Workbook(part, shared));
    }

    [Theory]
    [InlineData("switch")]
    [InlineData("missing")]
    [InlineData("cursor")]
    [InlineData("duplicate")]
    public async Task Inconsistent_inventory_never_replaces_a_draft(string failure)
    {
        using var file = AssistantDocumentReader.Read(Pilot("csv")).Artifact!;
        var store = new SheetLayoutStore(new());
        store.LocalTurn("/sheet");
        var previous = store.Current;
        var turn = await store.PlanAsync(file, new InventorySession(failure), "instance", default);
        Assert.True(turn.IsError);
        Assert.Same(previous, store.Current);
    }

    internal sealed class InventorySession(string failure = "") : IAssistantToolSession
    {
        public Task<AssistantMcpReadiness> InitializeAsync(CancellationToken token) =>
            Task.FromResult(new AssistantMcpReadiness(true, 0, [], null));

        public Task<AssistantToolCall> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken token)
        {
            Assert.Equal("instance", arguments["instance_id"]);
            if (tool == "revit_get_context")
                return Reply(new { instance = new { instance_id = "instance" }, document = new { kind = "project", document_id = "doc" } });
            Assert.Equal("doc", arguments["document_id"]);
            var context = new { instance_id = "instance", document_id = failure == "switch" ? "changed" : "doc" };
            if (tool == "revit_query_family_types")
            {
                Assert.Contains("OST_TitleBlocks", JsonSerializer.Serialize(arguments));
                return Reply(new { context, complete = true, next_cursor = (string?)null, returned_count = 0,
                    summary = new { matched_type_count = 0 }, types = Array.Empty<object>() });
            }

            if (tool == "revit_run_csharp_query")
            {
                Assert.DoesNotContain("Pilot", (string)arguments["source"]!);
                return Task.FromResult(new AssistantToolCall(true, "disabled", null, null));
            }

            Assert.Equal("revit_read", tool);
            var type = JsonSerializer.SerializeToElement(arguments["inputs"]).GetProperty("type_name").GetString();
            bool view = type == "Autodesk.Revit.DB.View";
            bool second = arguments.ContainsKey("cursor");
            var elements = !view ? Array.Empty<object>() : new object[] {
                new { element_ref = second && failure != "duplicate" ? "template" : "plan", values = new object[] {
                    new { name = "Name", text = second ? "Template" : "Level 1" },
                    new { name = "IsTemplate", boolean = second }, new { name = "ViewType", text = "FloorPlan" },
                    new { name = "Scale", integer = 50 }, new { name = "DetailLevel", text = "Fine" },
                } }
            };
            bool complete = !view || second && failure != "cursor" || failure == "missing";
            return Reply(new { context, operation = "revit_api.element_properties", contract_version = 1,
                complete, next_cursor = complete ? null : "more", result = new { elements, returned_count = elements.Length,
                    summary = new { type_name = type, matched_element_count = view ? 2 : 0 } } });
        }

        private static Task<AssistantToolCall> Reply(object data) =>
            Task.FromResult(new AssistantToolCall(false, null, null, JsonSerializer.SerializeToElement(data)));
    }
}
