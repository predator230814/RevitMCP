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

internal enum SheetObjectKind { None, Sheet, Viewport, SchedulePlacement }

internal sealed class ObservedWriteObject
{
    public SheetObjectKind SheetObject { get; init; }
    public ObservedWriteKind Kind { get; init; }

    public string? Name { get; init; }

    public string? Category { get; init; }

    public bool IsTag { get; init; }
}

internal sealed record GeneratedWriteRow(string Label, string Value);

/// <summary>
/// ImpactLines retain the unfiltered host accounting. PrimaryLines qualify modification
/// notifications using bounded property evidence. Only the local review receives measured values.
/// </summary>
internal sealed class GeneratedWritePreview
{
    public required string Title { get; init; }

    public required string Summary { get; init; }

    public required IReadOnlyList<string> PrimaryLines { get; init; }

    /// <summary>
    /// Technical groups for every observed created, modified, and
    /// deleted element. Shown under "Impact observé" in both approval UIs and included in the
    /// MCP preview <c>lines</c>. The Assistant projects qualitative signals separately.
    /// </summary>
    public required IReadOnlyList<string> ImpactLines { get; init; }

    public IReadOnlyList<MeasuredRow> MeasuredRows { get; init; } = [];

    public int MeasuredHeadlineCount { get; init; }

    public int ComparisonLineCount { get; init; }
    public IReadOnlyList<string> CardActions { get; init; } = [];
    public int CreatedCount { get; init; }
    public int ModifiedCount { get; init; }
    public int DeletedCount { get; init; }
    public string? DeletionScope { get; init; }
    public bool UnidentifiedDeletionsOnly { get; init; }
    public bool NoAction { get; init; }
    public bool Incomplete { get; init; }
    public IReadOnlyList<string> DisplayLimits { get; init; } = [];
    public string? ProposedOperation { get; init; }
    public bool CreationProposed { get; init; }
    public string? CreationTopic { get; init; }

    public IReadOnlyList<string> Coverage { get; init; } = [];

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
            "Vérifié à l'application : le nombre d'éléments créés et le nombre d'éléments supprimés correspondent à l’aperçu.",
            "Non vérifié après application : les éléments modifiés, leurs catégories et leurs propriétés. Les mesures de l’aperçu ne sont pas une preuve de l’état final.",
        };
        if (observedAdded is int added && observedDeleted is int deleted)
        {
            lines.Add($"Observations à l’application · créations {added} · suppressions {deleted}");
        }

        if (observedModified is int modified)
        {
            lines.Add($"Notifications de modification à l’application · {modified} (non comparées à l’aperçu).");
        }

        lines.Add("Modèle lié non modifié");
        if (ComparisonLineCount > 0)
        {
            lines.Add("Comparaison des propriétés dans l’aperçu uniquement");
            lines.AddRange(PrimaryLines.Take(ComparisonLineCount));
            lines.AddRange(Coverage);
        }

        lines.Add("Notifications techniques Revit de l’aperçu");
        lines.AddRange(ImpactLines);
        if (ImpactLines.Count == 0)
        {
            lines.AddRange(PrimaryLines.Where(line => !string.Equals(line, GeneratedWritePreviewBuilder.NotAppliedYet, StringComparison.Ordinal)));
        }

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
        if (NoAction) lines.Add("Aucune modification à approuver.");
        if (DeletionScope is not null)
        {
            lines.Add("Suppressions détectées dans l’aperçu. " + DeletionScope);
        }
        if (Incomplete)
        {
            lines.Add(DisplayLimits.Count > 0
                ? "Aperçu partiel · identification incomplète des éléments."
                : "Aperçu partiel · certains effets restent indéterminés.");
        }
        lines.AddRange(PrimaryLines);
        lines.AddRange(Coverage);
        foreach (var warning in Warnings)
        {
            lines.Add("Avertissement du script · " + warning);
        }

        if (ProposedRows.Count > 0)
        {
            lines.Add("Détails proposés par le script · non vérifiés");
        }

        foreach (var row in ProposedRows)
        {
            lines.Add(row.Label + ": " + row.Value);
        }

        if (ImpactLines.Count > 0)
        {
            lines.Add("Impact observé · notifications Revit, effets non confirmés");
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
        int? totalDeleted = null,
        IReadOnlyList<ElementEvidence>? evidence = null)
    {
        var proposal = GeneratedWriteProposalParser.Parse(proposalJson);
        var createdGroups = Group(created);
        var modifiedGroups = Group(modified);
        var deletedGroups = Group(deleted);
        var impact = new List<string>();
        if ((totalModified ?? modified.Count) > 0)
        {
            impact.Add($"Notifications Revit · créations {totalCreated ?? created.Count}, modifications {totalModified ?? modified.Count}, suppressions {totalDeleted ?? deleted.Count}");
        }

        impact.AddRange(Phrases(createdGroups, "créé"));
        foreach (var (category, count) in modifiedGroups)
        {
            impact.Add($"Notifications de modification · {Plural(category, count)} · {count}");
        }
        impact.AddRange(Phrases(deletedGroups, "supprimé"));
        if (deletedGroups.Count == 0 && totalDeleted is null or 0)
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

        var presentation = WriteImpactPresentation.Build(modified, evidence ?? []);
        var modifiedCount = totalModified ?? modified.Count;
        if (modifiedCount > ImpactBudget.MaxElements)
        {
            presentation.Coverage.Insert(0, $"Comparaison incomplète. Au plus {ImpactBudget.MaxElements} éléments examinés sur {modifiedCount}.");
        }

        var primary = presentation.Primary;
        var comparisonLineCount = primary.Count;
        primary.AddRange(createdGroups.Select(group => Capitalize(Clause("créer", group.Key, group.Value))));
        primary.AddRange(deletedGroups.Select(group => Capitalize(Clause("supprimer", group.Key, group.Value))));
        var actions = new List<string>();
        AddTruncationNote(primary, "créés", created.Count, totalCreated);
        AddTruncationNote(primary, "modifiés", modified.Count, totalModified);
        AddTruncationNote(primary, "supprimés", deleted.Count, totalDeleted);
        if (primary.Count == 0)
        {
            primary.Add("Aucun élément créé, modifié ou supprimé.");
            actions.Add(primary[0]);
        }

        // The ID census may be complete even when the local review cannot identify
        // deleted objects (read after deletion), or only lists a subset of names.
        var limits = new List<string>();
        if (created.Count > verifiedRows.Count)
        {
            limits.Add($"Noms affichés · {verifiedRows.Count} sur {totalCreated ?? created.Count} créations.");
        }

        var unidentified = deleted.Count(item => item.Kind == ObservedWriteKind.Element && string.IsNullOrWhiteSpace(item.Category));
        if (unidentified > 0)
        {
            limits.Add($"Suppressions de catégorie inconnue · {unidentified}.");
        }

        if (templateTotal > targets.Count)
        {
            limits.Add($"Noms de gabarits affichés · {targets.Count} sur {templateTotal}.");
        }

        var operation = proposal.Operation(totalCreated ?? created.Count, modifiedCount, totalDeleted ?? deleted.Count);
        return new GeneratedWritePreview
        {
            Title = TitleText,
            Summary = string.Join(" · ", primary),
            MeasuredRows = presentation.Rows,
            MeasuredHeadlineCount = presentation.MeasuredHeadlineCount,
            ComparisonLineCount = comparisonLineCount,
            CardActions = actions,
            CreatedCount = totalCreated ?? created.Count,
            ModifiedCount = modifiedCount,
            DeletedCount = totalDeleted ?? deleted.Count,
            DeletionScope = DescribeDeletions(deleted, totalDeleted ?? deleted.Count, unidentified),
            UnidentifiedDeletionsOnly = unidentified > 0 && unidentified == deleted.Count && (totalCreated ?? created.Count) == 0,
            // Modification notifications alone do not establish a no-op. A failed
            // placement may create and remove a temporary viewport during preview.
            NoAction = (totalCreated ?? created.Count) == 0 && (totalDeleted ?? deleted.Count) == 0 &&
                presentation.Rows.Count == 0 && (modifiedCount == 0 ||
                    proposal.Summary is "Aucun placement proposé." or "No placement proposed."),
            ProposedOperation = operation.Text,
            CreationProposed = operation.Creation,
            CreationTopic = CreationTopic(created),
            DisplayLimits = limits,
            Incomplete = presentation.Incomplete || limits.Count > 0 ||
                modifiedCount > modified.Count || modifiedCount > ImpactBudget.MaxElements ||
                totalCreated > created.Count || totalDeleted > deleted.Count,
            Coverage = presentation.Coverage,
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

    private static string Capitalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        return char.ToUpper(text[0], CultureInfo.GetCultureInfo("fr-FR")) + text[1..];
    }

    // Use only observed preview classes to describe the operation, never the script's
    // title, claimed quantities or localized category names.
    private static string? CreationTopic(IReadOnlyList<ObservedWriteObject> created)
    {
        var sheets = created.Any(item => item.SheetObject == SheetObjectKind.Sheet);
        var views = created.Any(item => item.SheetObject == SheetObjectKind.Viewport);
        var schedules = created.Any(item => item.SheetObject == SheetObjectKind.SchedulePlacement);
        if (sheets) return views ? "Création de feuilles et placement de vues." : "Création de feuilles.";
        if (views && schedules) return "Placement de vues et de nomenclatures.";
        if (views) return "Placement de vue sur feuille.";
        if (schedules) return "Placement de nomenclature sur feuille.";
        return null;
    }

    private static string? DescribeDeletions(IReadOnlyList<ObservedWriteObject> deleted, int total, int unidentified)
    {
        if (total == 0) return null;

        // A sheet or schedule is also a Revit View. Prefer its observed category.
        // Neither a proposal nor a modification notification identifies a deletion.
        var categories = deleted.Select(item =>
                item.Kind is ObservedWriteKind.Element or ObservedWriteKind.View && !string.IsNullOrWhiteSpace(item.Category)
                    ? item.Category.Trim() : Singular(item))
            .Where(label => label != "élément")
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
        var scope = categories.Length == 0 ? "" :
            "Catégories identifiées dans l’aperçu · " + string.Join(", ", categories.Take(3)) + (categories.Length > 3 ? "…" : ".");
        if (unidentified > 0 || total > deleted.Count || categories.Length == 0)
        {
            scope += " La portée exacte des suppressions est inconnue.";
        }
        return scope.Trim();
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
            // A localized Revit category is a label, often already plural. Do not
            // attach a guessed gender or a singular participle to that label.
            if (!IsKnownKind(group.Key) && group.Key != "élément")
            {
                var action = participle == "créé" ? "Créations" : "Suppressions";
                yield return $"{action} · {group.Key} · {group.Value}";
                continue;
            }

            yield return group.Value.ToString(CultureInfo.InvariantCulture)
                + " "
                + Plural(group.Key, group.Value)
                + " "
                + Agree(group.Key, group.Value, participle);
        }
    }

    internal static string Clause(string verb, string singular, int count)
    {
        if (count == 1 && singular is "Etiquettes pour luminaires" or "Étiquettes pour luminaires")
        {
            return verb + " une étiquette de luminaire";
        }

        if (!IsKnownKind(singular) && singular != "élément")
        {
            return $"{verb} · {singular} · {count}";
        }

        return verb + " " + count.ToString(CultureInfo.InvariantCulture) + " " + Plural(singular, count);
    }

    internal static string Singular(ObservedWriteObject item)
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

    internal static string Plural(string singular, int count)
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

        return "Modèle lié\nSource déclarée par le script · " + source + "\nAucune modification du modèle lié";
    }

    internal static bool TryHumanName(string? name, out string safe)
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
    string? LinkedSource,
    string? Title = null,
    string? Summary = null)
{
    public static GeneratedWriteProposal Empty { get; } = new([], [], null);

    // Presentation hint only. Never infer intent from category totals or let
    // a free-form detail labelled "Opération" stand in for a top-level claim.
    public (string? Text, bool Creation) Operation(int created, int modified, int deleted)
    {
        foreach (var text in new[] { Title, Summary })
        {
            if (string.IsNullOrEmpty(text) || text.Length > 120 ||
                text.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is
                    UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
            {
                continue;
            }

            var space = text.IndexOf(' ');
            if (space <= 0)
            {
                continue;
            }

            var verb = text[..space].ToLowerInvariant();
            var creation = verb is "create" or "add" or "place" or "créer" or "création" or "ajouter" or "ajout" or "placer" or "placement";
            var compatible = verb switch
            {
                "delete" or "remove" or "supprimer" or "suppression" => deleted > 0,
                "change" or "set" or "update" or "rename" or "move" or "modifier" or "définir" or "renommer" or "déplacer"
                    => modified > 0 && deleted == 0,
                _ => creation && created > 0 && deleted == 0,
            };
            if (compatible)
            {
                return (FormatOperation(text), creation);
            }
        }

        return (null, false);
    }

    private string FormatOperation(string text)
    {
        // Only normalize a leading quantity of sheets. Never rewrite names or
        // derive a business quantity from the host element totals.
        var words = text.Split(' ', 4);
        if (words.Length < 3 || (words[2].TrimEnd('.').ToLowerInvariant() is not ("feuilles" or "sheets") &&
            !text.Contains(" lighting sheets", StringComparison.OrdinalIgnoreCase)))
        {
            return text;
        }

        words[1] = words[1].ToLowerInvariant() switch
        {
            "deux" or "two" => "2", "trois" or "three" => "3", "quatre" or "four" => "4",
            "cinq" or "five" => "5", "six" => "6", "sept" or "seven" => "7",
            "huit" or "eight" => "8", "neuf" or "nine" => "9", "dix" or "ten" => "10",
            _ => words[1],
        };
        var title = string.Join(" ", words);
        var placements = Rows.Where(row => row.Label.Equals("Placement", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (title.StartsWith("Créer ", StringComparison.OrdinalIgnoreCase) &&
            !title.Contains("vue", StringComparison.OrdinalIgnoreCase) &&
            placements.Length == 1 &&
            placements[0].Value.TrimEnd('.') is "Une vue par feuille" or "Une vue par feuille, centrée sur la feuille")
        {
            var combined = title.TrimEnd('.') + " et placer leurs vues";
            if (combined.Length <= 120)
            {
                return combined;
            }
        }

        return title;
    }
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
            TryString(root, "summary", out var summary);
            return new GeneratedWriteProposal(rows, warnings, string.IsNullOrWhiteSpace(linked) ? null : linked, title, summary);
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
