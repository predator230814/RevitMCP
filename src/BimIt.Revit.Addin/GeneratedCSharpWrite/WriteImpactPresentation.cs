using System.Globalization;
using System.Text;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

// Local approval values never enter the generated-write lines sent over the Bridge.
internal sealed record MeasuredRow(string Label, string Before, string After, bool Technical, string? Movement,
    ImpactField Field, string Category, string Subject, string Property);

internal sealed class WriteImpactPresentation
{
    public List<MeasuredRow> Rows { get; } = [];
    public List<string> Primary { get; } = [];
    public List<string> Coverage { get; } = [];
    public int MeasuredHeadlineCount { get; private set; }
    public bool Incomplete { get; private set; }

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

                var subject = category switch
                {
                    "Luminaires" => "Luminaire",
                    "Etiquettes pour luminaires" or "Étiquettes pour luminaires" => "Étiquette de luminaire",
                    _ => category,
                };
                var ordinal = modified.Count == 1 ? "" : $" · n° {i + 1} de l’aperçu";
                var before = Format(delta.Field, delta.Before);
                var after = Format(delta.Field, delta.After);
                if (delta.Before is ImpactValue.Reference && before == after)
                {
                    property += " (références distinctes)";
                }

                var caption = subject;
                if (delta.Field is ImpactField.Comments or ImpactField.Mark or ImpactField.TypeMark &&
                    GeneratedWritePreviewBuilder.TryHumanName(modified[i].Name, out var name) &&
                    name.Length <= ImpactBudget.MaxTextLength)
                {
                    caption += " " + LocalText(name);
                }

                result.Rows.Add(new MeasuredRow($"{subject}{ordinal} · {property}", before, after, delta.Technical,
                    Movement(delta), delta.Field, subject, caption, property));
            }
        }

        foreach (var (label, count) in measured)
        {
            result.Primary.Add($"Mesuré · {label}" + (count > 1 ? $" (×{count})" : ""));
        }

        result.MeasuredHeadlineCount = result.Primary.Count;
        foreach (var (category, count) in unknown)
        {
            var signal = GeneratedWritePreviewBuilder.Clause("Modifier", category, count);
            result.Primary.Add($"Impact indéterminé · signal Revit « {signal} »");
        }

        if (partial > 0)
        {
            result.Primary.Add($"Comparaison incomplète malgré des différences mesurées · {partial}");
        }

        result.Incomplete = unknown.Count > 0 || partial > 0;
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

    private static string? Movement(FieldDifference delta)
    {
        if (delta.Field != ImpactField.TagHead || delta.Before is not ImpactValue.Point a ||
            delta.After is not ImpactValue.Point b)
        {
            return null;
        }

        var parts = new List<string>();
        void Axis(double feet, string positive, string negative)
        {
            if (Math.Abs(feet) <= ImpactValue.Tolerance)
            {
                return;
            }

            var mm = Math.Abs(feet) * 304.8;
            var distance = mm < 0.01 ? "moins de 0,01" : mm.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"));
            parts.Add(distance + " mm vers " + (feet > 0 ? positive : negative));
        }

        Axis(b.X - a.X, "la droite", "la gauche");
        Axis(b.Y - a.Y, "le haut", "le bas");
        return string.Join(", ", parts);
    }

    // Local text nodes only. Script claims have a separate, stricter policy.
    private static string LocalText(string? text)
    {
        if (text is null)
        {
            return "Sans valeur";
        }

        if (text.Length == 0)
        {
            return "Vide";
        }

        if (text.Length > ImpactBudget.MaxTextLength)
        {
            return "Valeur masquée (trop longue)";
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (!Rune.TryGetRuneAt(text, i, out var rune) ||
                Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format ||
                (Rune.IsControl(rune) && rune.Value is not ('\r' or '\n' or '\t')))
            {
                return "Valeur masquée (caractère non autorisé)";
            }

            i += rune.Utf16SequenceLength - 1;
        }

        return "« " + text + " »";
    }

    private static string Format(ImpactField field, ImpactValue value)
    {
        static string Scalar(double n) => n.ToString("R", CultureInfo.InvariantCulture);

        return value switch
        {
            ImpactValue.Text { Value: null } when field == ImpactField.TagText => "Texte indisponible",
            ImpactValue.Text text => LocalText(text.Value),
            ImpactValue.Number n => n.Value.ToString(CultureInfo.InvariantCulture),
            ImpactValue.Flag flag => flag.Value ? "Oui" : "Non",
            ImpactValue.Angle a => Scalar(a.Radians) + " rad",
            ImpactValue.Reference r => r.Id == -1 ? "Aucun" : r.Label is null ? "Nom indisponible" : LocalText(r.Label),
            ImpactValue.Point p when field == ImpactField.TagDepth => Scalar(p.Z) + " pi",
            ImpactValue.Point p when field == ImpactField.TagHead => $"({Scalar(p.X)}, {Scalar(p.Y)}) pi",
            ImpactValue.Point p => $"({Scalar(p.X)}, {Scalar(p.Y)}, {Scalar(p.Z)}) pi",
            _ => "Valeur indisponible",
        };
    }
}
