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
/// Human preview of one generated write. Every observed created, modified, and deleted
/// element is represented here: <see cref="PrimaryLines"/>, <see cref="Summary"/>, and
/// <see cref="ImpactLines"/> are all built from the same unfiltered host observation
/// (<c>RevitGeneratedWritePreviewHost.Created</c>/<c>Modified</c>/<c>Deleted</c>). No element
/// kind or selection membership is used to decide what counts as impact: the previous
/// filter/view-template-only split caused ordinary element changes (and created tags) to be
/// reported as if nothing had happened. There is no "intentional vs indirect" distinction
/// because the host cannot reliably attribute a later Revit regeneration to the generated
/// source; everything the host saw is shown.
/// </summary>
internal sealed class GeneratedWritePreview
{
    public required string Title { get; init; }

    public required string Summary { get; init; }

    public required IReadOnlyList<string> PrimaryLines { get; init; }

    /// <summary>
    /// Phrase-style bullets ("N éléments modifiés") for every observed created, modified, and
    /// deleted element. Shown under "Impact observé" in both approval UIs and included in the
    /// MCP preview <c>lines</c> and the Assistant summary.
    /// </summary>
    public required IReadOnlyList<string> ImpactLines { get; init; }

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

    public IReadOnlyList<string> AppliedSummaryLines(long? applyMilliseconds = null, int? observedAdded = null, int? observedDeleted = null, int? observedModified = null)
    {
        var lines = new List<string>
        {
            "Vérifié à l'application : le nombre d'éléments créés et le nombre d'éléments supprimés correspondent au preview.",
            "Non vérifié : les éléments modifiés, les catégories et les valeurs de paramètres observés au preview ne sont pas une preuve après application.",
        };
        if (observedAdded is int added && observedDeleted is int deleted)
        {
            lines.Add(
                "Observé à l'application : "
                + added.ToString(CultureInfo.InvariantCulture)
                + " créé(s), "
                + deleted.ToString(CultureInfo.InvariantCulture)
                + " supprimé(s).");
        }

        lines.Add("Impact observé au preview");
        lines.AddRange(ImpactLines);
        if (ImpactLines.Count == 0)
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

        var nothingObserved = observedAdded == 0 && observedDeleted == 0 && observedModified == 0;
        lines.Add(nothingObserved
            ? "Aucun élément créé, modifié ou supprimé n'a été observé à l'application. Revit peut ne pas proposer d'Undo."
            : "Annuler disponible via l'Undo Revit.");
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

        if (ImpactLines.Count > 0)
        {
            lines.Add("Impact observé");
            lines.AddRange(ImpactLines);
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

    /// <param name="created">Every element the host observed created, from <c>RevitGeneratedWritePreviewHost.Created</c>.</param>
    /// <param name="modified">Every element the host observed modified. Not filtered by kind: an ordinary
    /// element the generated source changed and a Revit-regenerated side effect are not reliably
    /// distinguishable from this observation alone, so both are reported.</param>
    /// <param name="deleted">Every element the host observed deleted.</param>
    /// <param name="totalCreated">
    /// The true created count from <c>DocumentChangeProbe.Scope.Added.Total</c>, when known. <paramref name="created"/>
    /// is a bounded sample (<c>DocumentChangeProbe.IdSample</c> caps stored ids); when the total exceeds the
    /// sample, a note is added so the grouped counts are never presented as the complete total.
    /// </param>
    /// <param name="totalModified">The true modified count, see <paramref name="totalCreated"/>.</param>
    /// <param name="totalDeleted">The true deleted count, see <paramref name="totalCreated"/>.</param>
    public static GeneratedWritePreview Build(
        IReadOnlyList<ObservedWriteObject> created,
        IReadOnlyList<ObservedWriteObject> modified,
        IReadOnlyList<ObservedWriteObject> deleted,
        string? proposalJson,
        bool otherDocumentsUnchanged,
        long? analysisMilliseconds = null,
        string? contextLine = null,
        int? totalCreated = null,
        int? totalModified = null,
        int? totalDeleted = null)
    {
        var proposal = GeneratedWriteProposalParser.Parse(proposalJson);
        var createdGroups = Group(created);
        var modifiedGroups = Group(modified);
        var deletedGroups = Group(deleted);
        var summaryParts = new List<string>();
        foreach (var group in createdGroups)
        {
            summaryParts.Add(Clause("créer", group.Key, group.Value));
        }

        foreach (var group in modifiedGroups)
        {
            summaryParts.Add(Clause("modifier", group.Key, group.Value));
        }

        foreach (var group in deletedGroups)
        {
            summaryParts.Add(Clause("supprimer", group.Key, group.Value));
        }

        var impact = new List<string>();
        impact.AddRange(Phrases(createdGroups, "créé"));
        impact.AddRange(Phrases(modifiedGroups, "modifié"));
        impact.AddRange(Phrases(deletedGroups, "supprimé"));
        if (deletedGroups.Count == 0)
        {
            impact.Add("0 élément supprimé");
        }

        AddTruncationNote(impact, "créés", created.Count, totalCreated);
        AddTruncationNote(impact, "modifiés", modified.Count, totalModified);
        AddTruncationNote(impact, "supprimés", deleted.Count, totalDeleted);

        var verifiedRows = new List<GeneratedWriteRow>();
        foreach (var item in created)
        {
            if (verifiedRows.Count >= 8 || !TryHumanName(item.Name, out var name))
            {
                continue;
            }

            verifiedRows.Add(new GeneratedWriteRow(RowLabel(item), name));
        }

        var templateTotal = created.Count(item => item.Kind == ObservedWriteKind.ViewTemplate)
            + modified.Count(item => item.Kind == ObservedWriteKind.ViewTemplate);
        var targets = new List<string>();
        CollectTargets(created, targets);
        CollectTargets(modified, targets);
        string? targetsLabel = templateTotal > 1
            ? templateTotal.ToString(CultureInfo.InvariantCulture) + " gabarits — afficher la liste"
            : null;

        var primary = BuildPrimary(createdGroups, modifiedGroups, deletedGroups).ToList();
        AddTruncationNote(primary, "créés", created.Count, totalCreated);
        AddTruncationNote(primary, "modifiés", modified.Count, totalModified);
        AddTruncationNote(primary, "supprimés", deleted.Count, totalDeleted);
        return new GeneratedWritePreview
        {
            Title = TitleText,
            Summary = Sentence(summaryParts),
            PrimaryLines = primary,
            ImpactLines = impact,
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
    /// <see cref="DocumentChangeProbe.IdSample"/> stores at most <c>StoreLimit</c> ids even when more were
    /// observed. When the sample is incomplete, state that plainly instead of presenting the grouped counts
    /// (built only from the sample) as the whole observed impact.
    /// </summary>
    private static void AddTruncationNote(List<string> impact, string pluralParticiple, int sampleCount, int? total)
    {
        if (total is not int observedTotal || observedTotal <= sampleCount)
        {
            return;
        }

        impact.Add(
            "Liste tronquée : "
            + sampleCount.ToString(CultureInfo.InvariantCulture)
            + " éléments "
            + pluralParticiple
            + " affichés sur "
            + observedTotal.ToString(CultureInfo.InvariantCulture)
            + " observés au total.");
    }

    /// <summary>
    /// States the ADR-0030 frozen context: apply uses this selection and view even if the person
    /// changes them in Revit before approving.
    /// </summary>
    public static string ContextLine(int selectedCount, string? activeViewName, int linkedCount = 0, int linkInstanceCount = 0)
    {
        var selection = selectedCount switch
        {
            0 => "aucun élément sélectionné",
            1 => "1 élément sélectionné",
            _ => selectedCount.ToString(CultureInfo.InvariantCulture) + " éléments sélectionnés",
        };
        var linked = linkedCount <= 0 ? "" : ", " + LinkedClause(linkedCount, linkInstanceCount);
        var view = string.IsNullOrWhiteSpace(activeViewName)
            ? "vue active capturée"
            : "vue active « " + activeViewName.Trim() + " »";
        return "Contexte figé au preview : " + selection + linked + ", " + view + ".";
    }

    private static string LinkedClause(int linkedCount, int linkInstanceCount)
    {
        var elements = linkedCount == 1
            ? "1 élément lié sélectionné"
            : linkedCount.ToString(CultureInfo.InvariantCulture) + " éléments liés sélectionnés";
        var instances = linkInstanceCount == 1
            ? "1 instance de lien"
            : linkInstanceCount.ToString(CultureInfo.InvariantCulture) + " instances de lien";
        return elements + " dans " + instances;
    }

    /// <summary>
    /// First pane view: every observed create / modify / delete bullet, for every element kind.
    /// Criteria, appearance, linked-model notes, and rollback status stay under View details.
    /// This must only read "Aucun élément créé, modifié ou supprimé." when the three group lists
    /// are genuinely all empty.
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
