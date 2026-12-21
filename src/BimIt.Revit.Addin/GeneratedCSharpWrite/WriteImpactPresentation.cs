using System.Globalization;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

// Local approval values never enter the generated-write lines sent over the Bridge.
internal sealed record MeasuredRow(string Label, string Before, string After, bool Technical);

internal sealed class WriteImpactPresentation
{
    public List<MeasuredRow> Rows { get; } = [];
    public List<string> Primary { get; } = [];
    public List<string> Coverage { get; } = [];
    public int MeasuredHeadlineCount { get; private set; }

    public static WriteImpactPresentation Build(
        IReadOnlyList<ObservedWriteObject> modified,
        IReadOnlyList<ElementEvidence> evidence)
    {
        var result = new WriteImpactPresentation();
        var unknown = new Dictionary<string, int>(StringComparer.Ordinal);
        var measured = new Dictionary<string, int>(StringComparer.Ordinal);
        var matches = 0;
        var partial = 0;
        var depth = 0;
        for (var i = 0; i < modified.Count; i++)
        {
            var category = GeneratedWritePreviewBuilder.Singular(modified[i]);
            var entry = i < evidence.Count ? evidence[i] : ElementEvidence.Unknown;
            if (entry.State == EvidenceState.Unknown)
            {
                unknown[category] = unknown.GetValueOrDefault(category) + 1;
                continue;
            }

            if (entry.State == EvidenceState.CheckedFieldsMatch)
            {
                matches++;
                continue;
            }

            if (entry.Incomplete)
            {
                partial++;
            }

            foreach (var delta in entry.Differences)
            {
                var property = Property(delta.Field);
                var label = category + " · " + property;
                if (delta.Technical)
                {
                    depth++;
                }
                else
                {
                    measured[label] = measured.GetValueOrDefault(label) + 1;
                }

                var prefix = modified.Count == 1 ? "" : $"Objet {i + 1} · ";
                var before = Format(delta.Field, delta.Before);
                var after = Format(delta.Field, delta.After);
                if (delta.Before is ImpactValue.Reference && before == after)
                {
                    label += " (références distinctes)";
                }

                result.Rows.Add(new MeasuredRow(prefix + label, before, after, delta.Technical));
            }
        }

        foreach (var (label, count) in measured)
        {
            result.Primary.Add($"Mesuré · {label}" + (count > 1 ? $" (×{count})" : ""));
        }

        result.MeasuredHeadlineCount = result.Primary.Count;
        foreach (var (category, count) in unknown)
        {
            result.Primary.Add($"Impact indéterminé · signal Revit « Modifier {count} {GeneratedWritePreviewBuilder.Plural(category, count)} »");
        }

        if (partial > 0)
        {
            result.Primary.Add($"Comparaison incomplète malgré des différences mesurées · {partial}");
        }

        if (matches > 0)
        {
            result.Primary.Add($"Notifications sans différence sur les champs comparés · {matches}");
        }

        if (depth > 0)
        {
            result.Primary.Add($"Variation de profondeur des étiquettes · {depth} (technique)");
        }

        if (modified.Count > 0)
        {
            result.Coverage.Add("Comparaison limitée aux champs contrôlés. Autres effets indéterminés.");
        }

        if (modified.Any(item => item.IsTag))
        {
            result.Coverage.Add("Étiquettes · tracé des repères, références et visibilité non vérifiés.");
        }

        return result;
    }

    private static string Property(ImpactField field) => field switch
    {
        ImpactField.Comments => "Commentaires",
        ImpactField.Mark => "Identifiant",
        ImpactField.TypeMark => "Identifiant du type",
        ImpactField.Type => "Type",
        ImpactField.Name => "Nom",
        ImpactField.Pinned => "Verrouillage",
        ImpactField.Position => "Position XYZ",
        ImpactField.Rotation => "Rotation",
        ImpactField.Scale => "Échelle",
        ImpactField.Template => "Gabarit",
        ImpactField.Detail => "Niveau de détail",
        ImpactField.CropActive => "Cadrage actif",
        ImpactField.CropVisible => "Cadre visible",
        ImpactField.DisplayStyle => "Style visuel",
        ImpactField.TagText => "Texte de l’étiquette",
        ImpactField.TagHead => "Position dans la vue (droite, haut)",
        ImpactField.TagDepth => "Profondeur dans la vue",
        ImpactField.Leader => "Présence de repère",
        ImpactField.Orphaned => "Étiquette orpheline",
        ImpactField.Orientation => "Orientation",
        _ => "Propriété",
    };

    private static string Format(ImpactField field, ImpactValue value)
    {
        static string Scalar(double n) => n.ToString("R", CultureInfo.InvariantCulture);
        static string SafeText(string? text) => text switch
        {
            null => "Sans valeur",
            "" => "Vide",
            _ when GeneratedWriteProposalParser.Accepts(text) &&
                !text.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) => "« " + text + " »",
            _ => "Valeur non affichée",
        };

        return value switch
        {
            ImpactValue.Text text => SafeText(text.Value),
            ImpactValue.Number n => n.Value.ToString(CultureInfo.InvariantCulture),
            ImpactValue.Flag flag => flag.Value ? "Oui" : "Non",
            ImpactValue.Angle a => Scalar(a.Radians) + " rad",
            ImpactValue.Reference r => r.Id == -1 ? "Aucun" : SafeText(r.Label),
            ImpactValue.Point p when field == ImpactField.TagDepth => Scalar(p.Z) + " pi",
            ImpactValue.Point p when field == ImpactField.TagHead => $"({Scalar(p.X)}, {Scalar(p.Y)}) pi",
            ImpactValue.Point p => $"({Scalar(p.X)}, {Scalar(p.Y)}, {Scalar(p.Z)}) pi",
            _ => "Valeur non affichée",
        };
    }
}
