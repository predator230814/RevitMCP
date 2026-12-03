using System.Globalization;
using System.Text.Json;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

internal enum ObservedWriteKind
{
    Element = 0,
    View = 1,
    ViewTemplate = 2,
    ParameterFilter = 3,
}

internal sealed class ObservedWriteObject
{
    public ObservedWriteKind Kind { get; init; }

    public string? Name { get; init; }

    public string? Category { get; init; }
}

internal sealed record GeneratedWriteRow(string Label, string Value);

/// <summary>
/// Human preview of one generated write. Primary lines are the intentional ask.
/// Intentional impact is what BIM-IT observed on the direct targets. Indirect impact
/// is Revit follow-on and stays out of the first pane view.
/// </summary>
internal sealed class GeneratedWritePreview
{
    public required string Title { get; init; }

    public required string Summary { get; init; }

    public required IReadOnlyList<string> PrimaryLines { get; init; }

    public required IReadOnlyList<string> IntentionalImpact { get; init; }

    public required IReadOnlyList<string> IndirectImpact { get; init; }

    public required IReadOnlyList<string> VerifiedLines { get; init; }

    public required IReadOnlyList<GeneratedWriteRow> ProposedRows { get; init; }

    public required IReadOnlyList<GeneratedWriteRow> VerifiedRows { get; init; }

    public required IReadOnlyList<string> Targets { get; init; }

    public string? TargetsLabel { get; init; }

    public required IReadOnlyList<string> Warnings { get; init; }

    public required string LinkedLine { get; init; }

    /// <summary>ADR-0030 frozen execution context, stated for the person who approves.</summary>
    public string? ContextLine { get; init; }

    public required string RollbackLine { get; init; }

    public required bool RolledBack { get; init; }

    public long? AnalysisMilliseconds { get; init; }

    public IReadOnlyList<string> AppliedSummaryLines(long? applyMilliseconds = null)
    {
        var lines = new List<string>(IntentionalImpact);
        if (lines.Count == 0)
        {
            lines.AddRange(PrimaryLines.Where(line => !string.Equals(line, GeneratedWritePreviewBuilder.NotAppliedYet, StringComparison.Ordinal)));
        }

        lines.Add("Modèle lié non modifié");
        if (AnalysisMilliseconds is > 0)
        {
            lines.Add("Analyse BIM-IT : " + FormatDuration(AnalysisMilliseconds.Value));
        }

        if (applyMilliseconds is > 0)
        {
            lines.Add("Application au modèle : " + FormatDuration(applyMilliseconds.Value));
        }

        lines.Add("Annuler disponible via l'Undo Revit.");
        return lines;
    }

    internal static string FormatDuration(long milliseconds)
    {
        if (milliseconds < 1000)
        {
            return milliseconds.ToString(CultureInfo.InvariantCulture) + " ms";
        }

        var seconds = milliseconds / 1000.0;
        return seconds.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " s";
    }

    public IReadOnlyList<string> ToLines()
    {
        var lines = new List<string> { Title };
        lines.AddRange(PrimaryLines);
        if (ProposedRows.Count > 0)
        {
            lines.Add("Détails");
        }

        foreach (var row in ProposedRows)
        {
            lines.Add(row.Label + ": " + row.Value);
        }

        if (IntentionalImpact.Count > 0)
        {
            lines.Add("Impact ciblé observé");
            lines.AddRange(IntentionalImpact);
        }

        if (IndirectImpact.Count > 0)
        {
            lines.Add("Impact Revit indirect observé");
            lines.AddRange(IndirectImpact);
        }

        foreach (var row in VerifiedRows)
        {
            lines.Add(row.Label + ": " + row.Value);
        }

        if (TargetsLabel is not null)
        {
            lines.Add(TargetsLabel);
        }

        if (!string.IsNullOrEmpty(ContextLine))
        {
            lines.Add(ContextLine);
        }

        foreach (var warning in Warnings)
        {
            lines.Add(warning);
        }

        return lines;
    }
}

internal static class GeneratedWritePreviewBuilder
{
    public const string TitleText = "Modification proposée";

    public const string RollbackText = "Aucun changement n'a encore été appliqué.";

    public const string NotAppliedYet = "Aucun changement n'est encore appliqué.";

    public static GeneratedWritePreview Build(
        IReadOnlyList<ObservedWriteObject> created,
        IReadOnlyList<ObservedWriteObject> modified,
        IReadOnlyList<ObservedWriteObject> deleted,
        string? proposalJson,
        bool otherDocumentsUnchanged,
        long? analysisMilliseconds = null,
        string? contextLine = null)
    {
        var proposal = GeneratedWriteProposalParser.Parse(proposalJson);
        var intentionalCreated = created.Where(IsIntentional).ToList();
        var intentionalModified = modified.Where(IsIntentional).ToList();
        var intentionalDeleted = deleted.Where(IsIntentional).ToList();
        var indirectModified = modified.Where(item => !IsIntentional(item)).ToList();
        var intentionalCreatedGroups = Group(intentionalCreated);
        var intentionalModifiedGroups = Group(intentionalModified);
        var intentionalDeletedGroups = Group(intentionalDeleted);
        var indirectGroups = Group(indirectModified);
        var summaryParts = new List<string>();
        foreach (var group in intentionalCreatedGroups)
        {
            summaryParts.Add(Clause("créer", group.Key, group.Value));
        }

        foreach (var group in intentionalModifiedGroups)
        {
            summaryParts.Add(Clause("modifier", group.Key, group.Value));
        }

        foreach (var group in intentionalDeletedGroups)
        {
            summaryParts.Add(Clause("supprimer", group.Key, group.Value));
        }

        var intentionalImpact = new List<string>();
        intentionalImpact.AddRange(Phrases(intentionalCreatedGroups, "créé"));
        intentionalImpact.AddRange(Phrases(intentionalModifiedGroups, "modifié"));
        intentionalImpact.AddRange(Phrases(intentionalDeletedGroups, "supprimé"));
        if (intentionalDeletedGroups.Count == 0)
        {
            intentionalImpact.Add("0 élément supprimé");
        }

        var indirectImpact = Phrases(indirectGroups, "modifié").ToList();
        var verified = intentionalImpact.Concat(indirectImpact).ToList();

        var verifiedRows = new List<GeneratedWriteRow>();
        foreach (var item in intentionalCreated)
        {
            if (verifiedRows.Count >= 8 || !TryHumanName(item.Name, out var name))
            {
                continue;
            }

            verifiedRows.Add(new GeneratedWriteRow(RowLabel(item), name));
        }

        var templateTotal = intentionalCreated.Count(item => item.Kind == ObservedWriteKind.ViewTemplate)
            + intentionalModified.Count(item => item.Kind == ObservedWriteKind.ViewTemplate);
        var targets = new List<string>();
        CollectTargets(intentionalCreated, targets);
        CollectTargets(intentionalModified, targets);
        string? targetsLabel = templateTotal > 1
            ? templateTotal.ToString(CultureInfo.InvariantCulture) + " gabarits — afficher la liste"
            : null;

        var primary = BuildPrimary(intentionalCreatedGroups, intentionalModifiedGroups, intentionalDeletedGroups);
        return new GeneratedWritePreview
        {
            Title = TitleText,
            Summary = Sentence(summaryParts),
            PrimaryLines = primary,
            IntentionalImpact = intentionalImpact,
            IndirectImpact = indirectImpact,
            VerifiedLines = verified,
            ProposedRows = proposal.Rows,
            VerifiedRows = verifiedRows,
            Targets = targets,
            TargetsLabel = targetsLabel,
            Warnings = proposal.Warnings,
            LinkedLine = Linked(proposal.LinkedSource, otherDocumentsUnchanged),
            ContextLine = contextLine,
            RollbackLine = RollbackText,
            RolledBack = true,
            AnalysisMilliseconds = analysisMilliseconds is > 0 ? analysisMilliseconds : null,
        };
    }

    /// <summary>
    /// States the ADR-0030 frozen context: apply uses this selection and view even if the person
    /// changes them in Revit before approving.
    /// </summary>
    public static string ContextLine(int selectedCount, string? activeViewName)
    {
        var selection = selectedCount switch
        {
            0 => "aucun élément sélectionné",
            1 => "1 élément sélectionné",
            _ => selectedCount.ToString(CultureInfo.InvariantCulture) + " éléments sélectionnés",
        };
        var view = string.IsNullOrWhiteSpace(activeViewName)
            ? "vue active capturée"
            : "vue active « " + activeViewName.Trim() + " »";
        return "Contexte figé au preview : " + selection + ", " + view + ".";
    }

    private static bool IsIntentional(ObservedWriteObject item)
    {
        return item.Kind is ObservedWriteKind.ParameterFilter or ObservedWriteKind.ViewTemplate;
    }

    /// <summary>
    /// First pane view: only create / modify / delete bullets. Criteria, appearance,
    /// linked-model notes, and rollback status stay under View details.
    /// </summary>
    private static IReadOnlyList<string> BuildPrimary(
        List<KeyValuePair<string, int>> created,
        List<KeyValuePair<string, int>> modified,
        List<KeyValuePair<string, int>> deleted)
    {
        var lines = new List<string>();
        foreach (var group in created)
        {
            lines.Add(Capitalize(Clause("créer", group.Key, group.Value)));
        }

        foreach (var group in modified)
        {
            lines.Add(Capitalize(Clause("modifier", group.Key, group.Value)));
        }

        foreach (var group in deleted)
        {
            lines.Add(Capitalize(Clause("supprimer", group.Key, group.Value)));
        }

        if (lines.Count == 0)
        {
            lines.Add("Aucun élément créé, modifié ou supprimé.");
        }

        return lines;
    }

    private static string Capitalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        return char.ToUpper(text[0], CultureInfo.GetCultureInfo("fr-FR")) + text[1..];
    }

    private static void CollectTargets(IReadOnlyList<ObservedWriteObject> items, List<string> targets)
    {
        foreach (var item in items)
        {
            if (targets.Count >= 80 || item.Kind != ObservedWriteKind.ViewTemplate)
            {
                continue;
            }

            if (TryHumanName(item.Name, out var name) && !targets.Contains(name, StringComparer.Ordinal))
            {
                targets.Add(name);
            }
        }
    }

    private static List<KeyValuePair<string, int>> Group(IReadOnlyList<ObservedWriteObject> items)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var key = Singular(item);
            counts.TryGetValue(key, out var count);
            counts[key] = count + 1;
        }

        return counts.ToList();
    }

    private static IEnumerable<string> Phrases(List<KeyValuePair<string, int>> groups, string participle)
    {
        foreach (var group in groups)
        {
            yield return group.Value.ToString(CultureInfo.InvariantCulture)
                + " "
                + Plural(group.Key, group.Value)
                + " "
                + Agree(group.Key, group.Value, participle);
        }
    }

    private static string Clause(string verb, string singular, int count)
    {
        return verb + " " + count.ToString(CultureInfo.InvariantCulture) + " " + Plural(singular, count);
    }

    private static string Sentence(List<string> clauses)
    {
        if (clauses.Count == 0)
        {
            return "Aucun élément créé, modifié ou supprimé.";
        }

        var text = string.Join(" et ", clauses);
        return char.ToUpper(text[0], CultureInfo.GetCultureInfo("fr-FR")) + text[1..] + ".";
    }

    private static string Singular(ObservedWriteObject item)
    {
        return item.Kind switch
        {
            ObservedWriteKind.ParameterFilter => "filtre de vue",
            ObservedWriteKind.ViewTemplate => "gabarit de vue",
            ObservedWriteKind.View => "vue",
            _ => string.IsNullOrWhiteSpace(item.Category) ? "élément" : item.Category!.Trim(),
        };
    }

    private static bool IsKnownKind(string singular)
    {
        return singular is "filtre de vue" or "gabarit de vue" or "vue";
    }

    private static string Plural(string singular, int count)
    {
        if (count == 1)
        {
            return singular;
        }

        return singular switch
        {
            "filtre de vue" => "filtres de vue",
            "gabarit de vue" => "gabarits de vue",
            "vue" => "vues",
            "élément" => "éléments",
            _ => singular,
        };
    }

    private static string Agree(string singular, int count, string masculine)
    {
        var word = singular == "vue" ? masculine + "e" : masculine;
        if (count > 1)
        {
            word += "s";
        }

        return word;
    }

    private static string RowLabel(ObservedWriteObject item)
    {
        return item.Kind switch
        {
            ObservedWriteKind.ParameterFilter => "Filtre",
            ObservedWriteKind.ViewTemplate => "Gabarit",
            ObservedWriteKind.View => "Vue",
            _ => "Élément",
        };
    }

    private static string Linked(string? source, bool otherDocumentsUnchanged)
    {
        if (!otherDocumentsUnchanged)
        {
            return "Modèle lié\nUn autre document a été modifié.";
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            return "Modèle lié\nAucune modification du modèle lié";
        }

        return "Modèle lié\n" + source + " utilisé comme source de données\nAucune modification du modèle lié";
    }

    private static bool TryHumanName(string? name, out string safe)
    {
        safe = "";
        if (!GeneratedWriteProposalParser.Accepts(name))
        {
            return false;
        }

        safe = name!.Trim();
        return !safe.All(char.IsDigit);
    }
}

internal readonly record struct GeneratedWriteProposal(
    IReadOnlyList<GeneratedWriteRow> Rows,
    IReadOnlyList<string> Warnings,
    string? LinkedSource)
{
    public static GeneratedWriteProposal Empty { get; } = new([], [], null);
}

internal static class GeneratedWriteProposalParser
{
    public static GeneratedWriteProposal Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return GeneratedWriteProposal.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return GeneratedWriteProposal.Empty;
            }

            var root = document.RootElement;
            var rows = new List<GeneratedWriteRow>();
            if (TryString(root, "title", out var title))
            {
                rows.Add(new GeneratedWriteRow("Opération", title));
            }

            ReadDetails(root, rows);
            var warnings = ReadWarnings(root);
            TryString(root, "linked_source", out var linked);
            return new GeneratedWriteProposal(rows, warnings, string.IsNullOrWhiteSpace(linked) ? null : linked);
        }
        catch (JsonException)
        {
            return GeneratedWriteProposal.Empty;
        }
    }

    public static bool Accepts(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var value = text.Trim();
        if (value.Length is 0 or > 180)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (character is '{' or '}' or '<' or '>' or '\r' or '\n' or '\t')
            {
                return false;
            }
        }

        if (value.Contains("SHA", StringComparison.OrdinalIgnoreCase)
            || value.Contains("ElementId", StringComparison.Ordinal)
            || value.Contains("UniqueId", StringComparison.Ordinal)
            || value.Contains("Autodesk.Revit", StringComparison.Ordinal)
            || value.Contains("Transaction", StringComparison.Ordinal)
            || value.Contains("policy", StringComparison.OrdinalIgnoreCase)
            || value.Contains(".dll", StringComparison.OrdinalIgnoreCase)
            || value.Contains("GetFilter", StringComparison.Ordinal)
            || value.Contains("ParameterFilter", StringComparison.Ordinal)
            || value.Contains("script_result", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var run = 0;
        foreach (var character in value)
        {
            if (Uri.IsHexDigit(character))
            {
                run++;
                if (run >= 32)
                {
                    return false;
                }
            }
            else
            {
                run = 0;
            }
        }

        return true;
    }

    private static void ReadDetails(JsonElement root, List<GeneratedWriteRow> rows)
    {
        if (!root.TryGetProperty("details", out var details))
        {
            return;
        }

        if (details.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in details.EnumerateArray())
            {
                if (rows.Count >= 12 || item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (TryString(item, "label", out var label) && TryString(item, "value", out var value))
                {
                    rows.Add(new GeneratedWriteRow(label, value));
                }
            }

            return;
        }

        if (details.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in details.EnumerateObject())
        {
            if (rows.Count >= 12 || property.Value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var label = property.Name;
            var value = property.Value.GetString();
            if (Accepts(label) && Accepts(value))
            {
                rows.Add(new GeneratedWriteRow(label.Trim(), value!.Trim()));
            }
        }
    }

    private static IReadOnlyList<string> ReadWarnings(JsonElement root)
    {
        if (!root.TryGetProperty("warnings", out var warnings) || warnings.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var lines = new List<string>();
        foreach (var item in warnings.EnumerateArray())
        {
            if (lines.Count >= 6 || item.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var text = item.GetString();
            if (Accepts(text))
            {
                lines.Add(text!.Trim());
            }
        }

        return lines;
    }

    private static bool TryString(JsonElement element, string name, out string value)
    {
        value = "";
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var text = property.GetString();
        if (!Accepts(text))
        {
            return false;
        }

        value = text!.Trim();
        return true;
    }
}
