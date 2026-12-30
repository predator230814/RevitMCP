using BimIt.Revit.Assistant.Ipc;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace BimIt.Revit.Assistant;

internal sealed record PlanRequest(int Row, string Number, string Sheet, string View, string Level,
    string Template, string TitleBlock, string ScopeBox);

// Parse the same attachment once. Ordinary chat still accepts non-planning workbooks.
internal sealed record ProductionInput(string Worksheet, IReadOnlyList<PlanRequest> Rows, string? Error = null)
{
    private static readonly string[] Header =
        ["SheetNumber", "SheetName", "ViewName", "Level", "ViewTemplate", "TitleBlock", "ScopeBox"];

    public static ProductionInput Read(AssistantDocumentArtifact? file)
    {
        if (file is null || file.IsDisposed || file.Kind is not (AssistantDocumentKind.Spreadsheet or AssistantDocumentKind.Csv))
            return Failed("Attach a planning XLSX or CSV before sending /plan.");
        if (file.TextTruncated)
            return Failed("The attachment was truncated. Use a smaller file. No rows imported.");
        return file.Kind == AssistantDocumentKind.Csv
            ? Parse("CSV", Csv(file.TextContent ?? ""))
            : file.WorkbookInput ?? Failed("Use one visible worksheet with literal text cells and no merged cells.");
    }

    public static ProductionInput? Workbook(WorkbookPart workbook, SharedStringTable? shared)
    {
        try
        {
            var sheets = workbook.Workbook!.Sheets!.Elements<Sheet>().ToArray();
            if (sheets.Length != 1 || sheets[0].State?.Value is { } state && state != SheetStateValues.Visible
                || workbook.GetPartById(sheets[0].Id!.Value!) is not WorksheetPart part
                || part.Worksheet!.Descendants<MergeCell>().Any()
                || part.Worksheet.Descendants<Column>().Any(c => c.Hidden?.Value == true))
                return null;
            return Parse(sheets[0].Name!.Value!, ExcelRows(part, shared));
        }
        catch (Exception)
        {
            // Do not surface package diagnostics or filenames to chat.
            return null;
        }
    }

    private static IEnumerable<(int, string[])> ExcelRows(WorksheetPart part, SharedStringTable? shared)
    {
        int previous = 0;
        foreach (var row in part.Worksheet!.Elements<SheetData>().Single().Elements<Row>())
        {
            var number = checked((int)row.RowIndex!.Value);
            if (number <= previous || number > 1048576 || row.Hidden?.Value == true)
                throw new InvalidDataException();
            previous = number;
            var fields = new string?[Header.Length];
            foreach (var cell in row.Elements<Cell>())
            {
                if (cell.CellFormula is not null) throw new InvalidDataException();
                if (cell.CellValue is null && cell.InlineString is null) continue;
                var reference = cell.CellReference!.Value!;
                int column = reference[0] - 'A';
                var type = cell.DataType?.Value;
                if (column < 0 || column >= fields.Length || fields[column] is not null
                    || reference != $"{reference[0]}{number}"
                    || (type != CellValues.SharedString && type != CellValues.InlineString && type != CellValues.String))
                    throw new InvalidDataException();
                if (type == CellValues.SharedString)
                {
                    if (!int.TryParse(cell.CellValue?.Text, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out int index))
                        throw new InvalidDataException();
                    fields[column] = shared?.Elements<SharedStringItem>().ElementAtOrDefault(index)?.InnerText
                        ?? throw new InvalidDataException();
                }
                else
                {
                    fields[column] = AssistantOpenXmlReader.CachedValue(cell, shared) ?? "";
                }
            }

            yield return (number, fields.Select(f => f ?? "").ToArray());
        }
    }

    // One physical line per record. Quotes escape commas and doubled quotes only.
    private static IEnumerable<(int, string[])> Csv(string text)
    {
        int number = 0;
        foreach (var line in text.Split('\n'))
        {
            number++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var fields = new List<string>();
            int i = 0;
            while (true)
            {
                var field = new System.Text.StringBuilder();
                bool quoted = i < line.Length && line[i] == '"';
                if (quoted) i++;
                while (i < line.Length && (quoted || line[i] != ','))
                {
                    char c = line[i++];
                    if (c == '"')
                    {
                        if (!quoted) throw new InvalidDataException();
                        if (i == line.Length || line[i] == ',')
                        {
                            quoted = false;
                            break;
                        }

                        if (line[i++] != '"') throw new InvalidDataException();
                    }

                    field.Append(c);
                }

                if (quoted) throw new InvalidDataException();
                fields.Add(field.ToString());
                if (i == line.Length) break;
                i++;
            }

            yield return (number, fields.ToArray());
        }
    }

    private static ProductionInput Parse(string worksheet, IEnumerable<(int Number, string[] Fields)> records)
    {
        var rows = new List<PlanRequest>();
        bool header = false;
        try
        {
            foreach (var (number, fields) in records)
            {
                var f = fields.Select(s => s.Trim()).ToArray();
                if (!header)
                {
                    if (number != 1 || !f.SequenceEqual(Header))
                        return Failed("Expected row 1 to contain " + string.Join(", ", Header) + " in that order.");
                    header = true;
                    continue;
                }

                if (f.Length != Header.Length) return Failed($"Row {number} must have seven columns.");
                if (f.All(string.IsNullOrEmpty)) continue;
                if (f.Take(3).Any(string.IsNullOrEmpty) || f.Any(s => s.Length > 120 || s.Any(char.IsControl) || s.StartsWith('=')))
                    return Failed($"Check row {number}. Supply sheet number, sheet name and view name. Use literal text up to 120 characters.");
                if (rows.Count == ProductionBatch.MaxRows || rows.Count(r => StringComparer.OrdinalIgnoreCase.Equals(r.Number, f[0])) >= ProductionBatch.MaxPerSheet)
                    return Failed($"Row {number} exceeds the pilot limit of 12 rows or 6 views per sheet. No rows imported.");

                rows.Add(new(number, f[0], f[1], f[2], f[3], f[4], f[5], f[6]));
            }
        }
        catch (InvalidDataException)
        {
            return Failed("Check CSV quotes or XLSX cell addresses and types. Use visible rows of literal text without formulas.");
        }

        return rows.Count > 0 ? new(worksheet, rows.AsReadOnly()) : Failed("No planning rows found.");
    }

    private static ProductionInput Failed(string message) => new("", [], message);
}
