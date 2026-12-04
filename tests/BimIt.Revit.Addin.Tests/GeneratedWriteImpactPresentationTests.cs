using System.Text.Json;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

/// <summary>
/// UI-1 regression suite: the approval card headline must represent every observed created,
/// modified, and deleted element, never only parameter filters and view templates. There is no
/// "intentional vs indirect" split any more; <see cref="GeneratedWritePreviewBuilder.Build"/> is
/// the single source both the approval UIs and the Assistant summary read from.
/// </summary>
public sealed class GeneratedWriteImpactPresentationTests
{
    [Fact]
    public void Ordinary_element_modifications_are_reported_in_primary_lines_and_summary()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [],
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "L1", Category = "Luminaires" },
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "L2", Category = "Luminaires" },
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "L3", Category = "Luminaires" },
            ],
            [],
            null,
            otherDocumentsUnchanged: true);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("Luminaires", StringComparison.Ordinal) && line.Contains("3", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("Aucun élément créé", StringComparison.Ordinal));
        Assert.Contains("Luminaires", preview.Summary, StringComparison.Ordinal);
        Assert.Contains(preview.ImpactLines, line => line.Contains("Luminaires", StringComparison.Ordinal) && line.Contains("modifié", StringComparison.Ordinal));
    }

    [Fact]
    public void Ordinary_element_creations_including_tags_are_reported()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = null, Category = "Etiquettes pour luminaires" },
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = null, Category = "Etiquettes pour luminaires" },
            ],
            [],
            [],
            null,
            otherDocumentsUnchanged: true);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("Créer", StringComparison.Ordinal) && line.Contains("Etiquettes pour luminaires", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("Aucun élément créé", StringComparison.Ordinal));
        Assert.Contains(preview.ImpactLines, line => line.Contains("Etiquettes pour luminaires", StringComparison.Ordinal) && line.Contains("créé", StringComparison.Ordinal));
        // Created tags must reach the MCP preview lines and, through them, the Assistant summary.
        Assert.Contains(preview.ToLines(), line => line.Contains("Etiquettes pour luminaires", StringComparison.Ordinal));
    }

    [Fact]
    public void Ordinary_element_deletions_are_reported_and_suppress_the_zero_deleted_fallback()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [],
            [],
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "Mur A", Category = "Murs" },
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "Mur B", Category = "Murs" },
            ],
            null,
            otherDocumentsUnchanged: true);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("Supprimer", StringComparison.OrdinalIgnoreCase) && line.Contains("Murs", StringComparison.Ordinal));
        Assert.Contains(preview.ImpactLines, line => line.Contains("Murs", StringComparison.Ordinal) && line.Contains("supprimé", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.ImpactLines, line => line.Contains("0 élément supprimé", StringComparison.Ordinal));
    }

    [Fact]
    public void Mixed_categories_and_operation_kinds_all_appear_together()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "Tag 1", Category = "Etiquettes pour luminaires" }],
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "L1", Category = "Luminaires" },
                new ObservedWriteObject { Kind = ObservedWriteKind.ParameterFilter, Name = "Filtre" },
                new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit" },
            ],
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "Mur", Category = "Murs" }],
            null,
            otherDocumentsUnchanged: true);

        // Five distinct groups: created tag, modified luminaire, modified filter, modified template,
        // deleted wall. Every one of them must reach the primary summary, not only the filter/template.
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Etiquettes pour luminaires", StringComparison.Ordinal));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Luminaires", StringComparison.Ordinal));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("filtre", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("gabarit", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Murs", StringComparison.Ordinal));
        Assert.Equal(5, preview.PrimaryLines.Count);

        foreach (var fragment in new[] { "Etiquettes pour luminaires", "Luminaires", "Murs" })
        {
            Assert.Contains(preview.ImpactLines, line => line.Contains(fragment, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Genuine_no_op_preview_still_reports_no_changes()
    {
        var preview = GeneratedWritePreviewBuilder.Build([], [], [], null, otherDocumentsUnchanged: true);

        Assert.Equal(["Aucun élément créé, modifié ou supprimé."], preview.PrimaryLines);
        Assert.Equal("Aucun élément créé, modifié ou supprimé.", preview.Summary);
        // The deleted-count fallback line is the only impact line; it truthfully says zero, it does
        // not assert anything was created or modified.
        Assert.Equal(["0 élément supprimé"], preview.ImpactLines);
    }

    [Fact]
    public void Truncated_samples_are_disclosed_and_the_group_counts_are_not_presented_as_the_total()
    {
        var sample = Enumerable.Range(0, 3)
            .Select(index => new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "E" + index, Category = "Luminaires" })
            .ToList();

        var preview = GeneratedWritePreviewBuilder.Build(
            [],
            sample,
            [],
            null,
            otherDocumentsUnchanged: true,
            totalModified: 5_000);

        Assert.Contains(preview.ImpactLines, line => line.Contains("Luminaires", StringComparison.Ordinal) && line.Contains("3", StringComparison.Ordinal));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("tronqué", StringComparison.OrdinalIgnoreCase) && line.Contains("5000", StringComparison.Ordinal));
        var note = Assert.Single(preview.ImpactLines, line => line.Contains("tronqué", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("3", note, StringComparison.Ordinal);
        Assert.Contains("5000", note, StringComparison.Ordinal);
    }

    [Fact]
    public void A_complete_sample_produces_no_truncation_note()
    {
        var sample = new[] { new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "E0", Category = "Luminaires" } };

        var preview = GeneratedWritePreviewBuilder.Build(
            [],
            sample,
            [],
            null,
            otherDocumentsUnchanged: true,
            totalCreated: 0,
            totalModified: 1,
            totalDeleted: 0);

        Assert.DoesNotContain(preview.ImpactLines, line => line.Contains("tronqué", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Filter_and_template_workflows_keep_their_human_readable_names_and_target_list()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.ParameterFilter, Name = "Résistance au feu" }],
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit A" },
                new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit B" },
            ],
            [],
            null,
            otherDocumentsUnchanged: true);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("Créer 1 filtre de vue", StringComparison.Ordinal));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Modifier 2 gabarits de vue", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(preview.VerifiedRows, row => row.Label == "Filtre" && row.Value == "Résistance au feu");
        Assert.Equal("2 gabarits — afficher la liste", preview.TargetsLabel);
        Assert.Equal(["Gabarit A", "Gabarit B"], preview.Targets);
    }

    [Fact]
    public void Elements_without_a_usable_category_or_name_get_a_generic_description()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = null, Category = null }],
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = null, Category = null }],
            [],
            null,
            otherDocumentsUnchanged: true);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("1 élément", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("Aucun élément créé", StringComparison.Ordinal));
        // A created element with neither a usable name nor a category still counts, but it has
        // nothing safe to show by name, so it produces no named row.
        Assert.Empty(preview.VerifiedRows);
    }

    [Fact]
    public void A_suspicious_looking_element_name_is_excluded_from_the_named_rows_but_still_counted()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "new Transaction(doc, \"x\")", Category = "Luminaires" },
            ],
            [],
            [],
            null,
            otherDocumentsUnchanged: true);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("Luminaires", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.VerifiedRows, row => row.Value.Contains("Transaction", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.ToLines(), line => line.Contains("Transaction", StringComparison.Ordinal));
    }

    [Fact]
    public void Approval_card_and_generated_write_lines_present_the_same_observed_facts()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = null, Category = "Etiquettes pour luminaires" }],
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "L1", Category = "Luminaires" }],
            [],
            null,
            otherDocumentsUnchanged: true);

        var model = new ApprovalReviewRenderModel(
            "session-1",
            DateTimeOffset.Parse("2026-12-03T12:00:00Z"),
            DateTimeOffset.Parse("2026-12-03T12:10:00Z"),
            [],
            generatedCSharpWrite: new ApprovalGeneratedCSharpWriteReviewModel(preview));
        var cardJson = ApprovalReviewJson.SerializeRender(model);
        using var document = JsonDocument.Parse(cardJson);
        var cardText = VisibleText(document.RootElement);

        // What the human approval card shows and what revit_preview_csharp_write returns as `lines`
        // (and therefore what the Assistant summarizes, per AssistantGeneratedCSharpWriteFacade.
        // ProjectPreviewForAssistant) must agree on both changes: neither surface may show one
        // without the other.
        var assistantText = string.Join('\n', preview.ToLines());
        foreach (var fragment in new[] { "Etiquettes pour luminaires", "Luminaires" })
        {
            Assert.Contains(fragment, cardText, StringComparison.Ordinal);
            Assert.Contains(fragment, assistantText, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Aucun élément créé", cardText, StringComparison.Ordinal);
        Assert.DoesNotContain("Aucun élément créé", assistantText, StringComparison.Ordinal);
    }

    [Fact]
    public void Applied_summary_reports_the_same_ordinary_impact_as_the_preview()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [],
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "L1", Category = "Luminaires" }],
            [],
            null,
            otherDocumentsUnchanged: true);

        var applied = preview.AppliedSummaryLines(250);

        Assert.Contains(applied, line => line.Contains("Luminaires", StringComparison.Ordinal));
        Assert.Contains(applied, line => line.Contains("Annuler disponible via l'Undo Revit.", StringComparison.Ordinal));
        Assert.DoesNotContain(applied, line => line.Contains("Aucun élément créé", StringComparison.Ordinal));
    }

    private static string VisibleText(JsonElement element)
    {
        var builder = new System.Text.StringBuilder();
        AppendVisible(element, builder);
        return builder.ToString();
    }

    private static void AppendVisible(JsonElement element, System.Text.StringBuilder builder)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    AppendVisible(property.Value, builder);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    AppendVisible(item, builder);
                }

                break;
            case JsonValueKind.String:
                builder.Append(' ');
                builder.Append(element.GetString());
                break;
        }
    }
}
