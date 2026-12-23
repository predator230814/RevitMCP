using System.Collections.Immutable;
using System.Text.Json;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using Xunit;
using static BimIt.Revit.Addin.GeneratedCSharpWrite.ImpactValue;

namespace BimIt.Revit.Addin.Tests;

public sealed class WriteImpactEvidenceTests
{
    private static readonly Point X = new(1, 0, 0);
    private static readonly Point Y = new(0, 1, 0);
    private static readonly Point Z = new(0, 0, 1);
    private static readonly Head Plan = new(42, new(3, 2, 0), X, Y, Z);

    private static ImpactSnapshot Snapshot(params (ImpactField Key, ImpactValue Value)[] fields) =>
        new("identity", "host kind", fields.ToImmutableDictionary(x => x.Key, x => x.Value), false);

    private static ElementEvidence Compare(ImpactField field, ImpactValue before, ImpactValue after) =>
        ElementEvidence.Compare(Snapshot((field, before)), Snapshot((field, after)));

    [Theory]
    [InlineData("A1/B2", true)]
    [InlineData("A1\r\nB2", false)]
    [InlineData("A1\nB2", false)]
    [InlineData("A1\rB2", false)]
    [InlineData("A1\tB2", false)]
    [InlineData("SHAFT <2> {B}", false)]
    public void Eight_annotation_pairs_survive_local_review_without_entering_summary_lines(string annotation, bool accepted)
    {
        Assert.Equal(accepted, GeneratedWriteProposalParser.Accepts(annotation));
        var change = Compare(ImpactField.TagText, new Text(annotation), new Text(annotation + " Δ"));
        var preview = GeneratedWritePreviewBuilder.Build([],
            Enumerable.Repeat(new ObservedWriteObject { IsTag = true }, 8).ToArray(), [], null, true,
            evidence: Enumerable.Repeat(change, 8).ToArray());
        using var json = JsonDocument.Parse(Render(preview));
        var rows = json.RootElement.GetProperty("measuredRows");
        Assert.Equal(8, rows.GetArrayLength());
        foreach (var row in rows.EnumerateArray())
        {
            Assert.Equal("« " + annotation + " »", row.GetProperty("before").GetString());
            Assert.Equal("« " + annotation + " Δ »", row.GetProperty("after").GetString());
        }

        Assert.DoesNotContain(annotation, string.Join("\n", preview.ToLines().Concat(preview.AppliedSummaryLines())));
    }

    [Fact]
    public void Withheld_values_missing_labels_and_unmeasured_objects_remain_distinct()
    {
        foreach (var unsafeText in new[] { "A\0B", "A\u202eB", "\uD800", new string('B', ImpactBudget.MaxTextLength + 1) })
        {
            var tag = Compare(ImpactField.TagText, new Text("💡"), new Text(unsafeText));
            var type = Compare(ImpactField.Type, new Reference(1, null), new Reference(2, "Example"));
            var preview = GeneratedWritePreviewBuilder.Build([], [new(), new(), new()], [], null, true,
                evidence: [tag, type, ElementEvidence.Unknown]);
            Assert.Equal(2, preview.MeasuredRows.Count);
            Assert.Equal("« 💡 »", preview.MeasuredRows[0].Before);
            Assert.StartsWith("Valeur masquée", preview.MeasuredRows[0].After);
            Assert.Equal("Nom indisponible", preview.MeasuredRows[1].Before);
            Assert.Contains("indéterminé", preview.Summary);
        }
    }

    [Fact]
    public void Comments_and_depth_only_notification_have_separate_relevance_and_local_values()
    {
        var lamp = Compare(ImpactField.Comments, new Text(null), new Text("Local value"));
        var tag = Compare(ImpactField.TagHead, Plan, Plan with { Position = new(3, 2, 2.75) });
        Assert.Equal(ImpactField.TagDepth, Assert.Single(tag.Differences).Field);
        var preview = GeneratedWritePreviewBuilder.Build([],
            [new() { Category = "Lampes" }, new() { Category = "Étiquettes" }], [],
            """{"title":"Invented claim","warnings":["Check this"]}""", true, evidence: [lamp, tag]);
        Assert.Contains("Commentaires", preview.Summary);
        Assert.DoesNotContain("Position dans la vue", preview.Summary);
        Assert.DoesNotContain("Invented", preview.Summary);
        Assert.Equal(2, preview.MeasuredRows.Count);
        Assert.True(preview.MeasuredRows[1].Technical);
        Assert.Contains(preview.ImpactLines, s => s.Contains("Étiquettes", StringComparison.Ordinal));
        var lines = string.Join("\n", preview.ToLines());
        Assert.Contains("Détails proposés par le script", lines);
        Assert.Contains("Commentaires", lines);
        Assert.DoesNotContain("Local value", lines);
        Assert.Contains("Non vérifié", string.Join("\n", preview.AppliedSummaryLines()));
        using var json = JsonDocument.Parse(Render(preview));
        var row = json.RootElement.GetProperty("measuredRows")[0];
        Assert.Equal("Sans valeur", row.GetProperty("before").GetString());
        Assert.Equal("« Local value »", row.GetProperty("after").GetString());
        Assert.Equal("Check this", json.RootElement.GetProperty("warnings")[0].GetString());
    }

    [Fact]
    public void Applied_summary_separates_verified_counts_from_preview_measurements_and_raw_notifications()
    {
        var lamp = Compare(ImpactField.Comments, new Text("Old value"), new Text("New value"));
        var tag = Compare(ImpactField.TagHead, Plan, Plan with { Position = new(3, 2, 1) });
        var preview = GeneratedWritePreviewBuilder.Build([],
            [new() { Category = "Lampes" }, new() { Category = "Étiquettes", IsTag = true }, new()],
            [], null, true, evidence: [lamp, tag, ElementEvidence.Unknown]);
        var lines = preview.AppliedSummaryLines(observedAdded: 0, observedDeleted: 0, observedModified: 3).ToList();
        var comparison = lines.IndexOf("Comparaison des propriétés dans l’aperçu uniquement");
        var technical = lines.IndexOf("Notifications techniques Revit de l’aperçu");
        Assert.True(comparison > 0 && technical > comparison);
        Assert.Contains(lines.Take(comparison), line => line.Contains("Non vérifié après application"));
        Assert.Contains("Notifications de modification à l’application · 3 (non comparées à l’aperçu).", lines);
        var measured = string.Join("\n", lines[comparison..technical]);
        Assert.Contains("Commentaires", measured);
        Assert.Contains("profondeur", measured);
        Assert.Contains("indéterminé", measured);
        Assert.DoesNotContain("Position dans la vue", measured);
        Assert.Equal(preview.ImpactLines, lines.Skip(technical + 1).Take(preview.ImpactLines.Count));
        Assert.DoesNotContain("New value", string.Join("\n", lines));
        Assert.DoesNotContain("Impact observé au preview", lines);
    }

    [Fact]
    public void Type_mark_label_and_type_swap_preserve_annotation_changes()
    {
        var before = Snapshot((ImpactField.TagText, new Text("A")), (ImpactField.TagHead, Plan),
            (ImpactField.Orientation, new Text("Horizontal")), (ImpactField.Leader, new Flag(false)));
        var after = Snapshot((ImpactField.TagText, new Text("B")), (ImpactField.TagHead, Plan with { Position = new(3, 2, 1) }),
            (ImpactField.Orientation, new Text("Vertical")), (ImpactField.Leader, new Flag(true)));
        var tag = ElementEvidence.Compare(before, after);
        Assert.Equal([ImpactField.TagText, ImpactField.Leader, ImpactField.Orientation],
            tag.Differences.Where(d => !d.Technical).Select(d => d.Field));
        Assert.Equal(EvidenceState.Measured, Compare(ImpactField.TypeMark, new Text("A"), new Text("B")).State);
        Assert.Equal(EvidenceState.Measured, Compare(ImpactField.Type, new Reference(1, "A"), new Reference(2, "A")).State);
        Assert.Equal(EvidenceState.CheckedFieldsMatch, Compare(ImpactField.Type, new Reference(1, "A"), new Reference(1, "B")).State);
    }

    [Fact]
    public void No_op_and_tolerance_only_speak_for_checked_fields()
    {
        var match = Compare(ImpactField.Mark, new Text("A"), new Text("A"));
        Assert.Equal(EvidenceState.CheckedFieldsMatch, match.State);
        Assert.Equal(match.State, Compare(ImpactField.Position, X, new Point(1, 1e-10, 0)).State);
        var preview = GeneratedWritePreviewBuilder.Build([], [new()], [], null, true, evidence: [match]);
        Assert.Contains("sur les champs comparés", preview.Summary);
        Assert.DoesNotContain("Aucun élément", preview.Summary);
        Assert.Empty(preview.MeasuredRows);
    }

    [Fact]
    public void Model_movement_view_scale_and_tag_movement_are_measured_even_with_one_generic_notification()
    {
        var preview = GeneratedWritePreviewBuilder.Build([],
            [new(), new() { Kind = ObservedWriteKind.View }, new(), new()], [], null, true, evidence:
            [
                Compare(ImpactField.Position, X, Z),
                Compare(ImpactField.Scale, new Number(100), new Number(50)),
                Compare(ImpactField.TagHead, Plan, Plan with { Position = new(4, 2, 0) }),
                ElementEvidence.Unknown,
            ]);
        Assert.Equal(3, preview.MeasuredRows.Count);
        Assert.Contains("Échelle", preview.Summary);
        Assert.Contains("Position XYZ", preview.Summary);
        Assert.Contains("Position dans la vue", preview.Summary);
        Assert.Contains("indéterminé", preview.Summary);
        Assert.Contains("Notifications de modification · éléments · 3", preview.ImpactLines);
    }

    [Fact]
    public void Rotated_and_vertical_views_project_into_owner_axes_and_preserve_simultaneous_depth()
    {
        var vertical = new Head(1, X, Y, Z, X);
        var displayed = Compare(ImpactField.TagHead, vertical, vertical with { Position = new(1, 0, 2) });
        var change = Assert.Single(displayed.Differences);
        Assert.Equal(ImpactField.TagHead, change.Field);
        Assert.Equal(new Point(0, 2, 1), change.After);
        var s = Math.Sqrt(0.5);
        var rotated = new Head(2, new(0, 0, 0), new(s, s, 0), Z, new(s, -s, 0));
        var depth = Compare(ImpactField.TagHead, rotated, rotated with { Position = new(s, -s, 0) });
        Assert.True(Assert.Single(depth.Differences).Technical);
        var both = Compare(ImpactField.TagHead, rotated, rotated with { Position = new(s, -s, 2) });
        Assert.Equal([ImpactField.TagHead, ImpactField.TagDepth], both.Differences.Select(d => d.Field));
        foreach (var invalid in new[] { rotated with { Owner = 3 }, rotated with { Normal = Z }, Plan with { Owner = 2 } })
        {
            Assert.Equal(EvidenceState.Unknown, Compare(ImpactField.TagHead, rotated, invalid).State);
        }
    }

    [Fact]
    public void Creation_and_deletion_remain_primary_when_comparison_is_incomplete()
    {
        var before = Snapshot((ImpactField.Mark, new Text("A")), (ImpactField.Position, X));
        var after = Snapshot((ImpactField.Mark, new Text("B")));
        var partial = ElementEvidence.Compare(before, after);
        var tag = new ObservedWriteObject { Category = "Étiquettes" };
        var preview = GeneratedWritePreviewBuilder.Build([tag], [new()], [tag], null, true, evidence: [partial]);
        Assert.Contains("Créer · Étiquettes · 1", preview.Summary);
        Assert.Contains("Supprimer · Étiquettes · 1", preview.Summary);
        Assert.Contains("incomplète", preview.Summary);
        Assert.Single(preview.MeasuredRows);
        Assert.DoesNotContain("0 élément supprimé", preview.ImpactLines);
        Assert.Equal(EvidenceState.Unknown, ElementEvidence.Compare(before, before with { Incomplete = true }).State);
        Assert.Equal(EvidenceState.Unknown, ElementEvidence.Compare(before, after with { Identity = "other" }).State);
        Assert.Equal(EvidenceState.Unknown, ElementEvidence.Compare(before, after with { Kind = "other" }).State);
        Assert.Equal(EvidenceState.Unknown, Compare(ImpactField.Scale, new Number(50), new Text("50")).State);
    }

    [Fact]
    public void Unsupported_failed_and_oversized_reads_do_not_shift_pairs_or_hide_raw_totals()
    {
        var batch = new WriteImpactEvidence(new Clock());
        var ids = Enumerable.Range(1, 5000).Select(i => i.ToString()).ToArray();
        var reads = 0;
        batch.Capture(ids, (id, _) =>
        {
            reads++;
            return id switch
            {
                "1" => null,
                "2" => throw new InvalidOperationException(),
                _ => Snapshot((ImpactField.Mark, new Text(id))),
            };
        });
        var result = batch.CompareRestored((id, _) => id == "3" ? throw new InvalidOperationException()
            : Snapshot((ImpactField.Mark, new Text("old"))));
        Assert.Equal(ImpactBudget.MaxElements, reads);
        Assert.All(result.Take(3), r => Assert.Equal(EvidenceState.Unknown, r.State));
        Assert.Equal(new Text("4"), Assert.Single(result[3].Differences).After);
        var preview = GeneratedWritePreviewBuilder.Build([], ids.Select(_ => new ObservedWriteObject()).ToList(),
            [], null, true, totalModified: 5000, evidence: result);
        Assert.Contains("Notifications de modification · éléments · 5000", preview.ImpactLines);
        Assert.Contains("4971", preview.Summary);
        Assert.Contains(preview.Coverage, line => line.Contains("32 éléments examinés sur 5000"));
        Assert.Contains("indéterminé", preview.Summary);
    }

    [Fact]
    public void Failed_comparison_leaves_unknown_and_fatal_host_errors_escape_to_the_session()
    {
        var batch = new WriteImpactEvidence(new Clock(), error => error is not ApplicationException);
        var valid = Snapshot((ImpactField.Mark, new Text("A")));
        batch.Capture(["1", "2"], (_, _) => valid);
        // A corrupt snapshot must never turn a comparison exception into a match.
        var evidence = batch.CompareRestored((id, _) => id == "1" ? valid with { Fields = null! } : valid);
        Assert.Equal(EvidenceState.Unknown, evidence[0].State);
        Assert.Equal(EvidenceState.CheckedFieldsMatch, evidence[1].State);
        var preview = GeneratedWritePreviewBuilder.Build([], [new(), new()], [], null, true, evidence: evidence);
        Assert.Contains("indéterminé", preview.Summary);
        Assert.Contains("Notifications de modification · éléments · 2", preview.ImpactLines);
        Assert.Throws<ApplicationException>(() => batch.CompareRestored((_, _) => throw new ApplicationException()));
        var fatal = new WriteImpactEvidence(new Clock(), _ => false);
        Assert.Throws<ApplicationException>(() => fatal.Capture(["1"], (_, _) => throw new ApplicationException()));
    }

    [Fact]
    public void Limits_apply_independently_on_each_side()
    {
        var clock = new Clock();
        var budget = new ImpactBudget(clock);
        Assert.False(budget.Accept(new string('x', ImpactBudget.MaxTextLength + 1)));
        for (var i = 0; i < 256; i++)
        {
            Assert.True(budget.Accept(new string('a', 128)));
        }

        Assert.False(budget.Accept("b"));
        var batch = new WriteImpactEvidence(clock);
        batch.Capture(["1", "2", "3"], (id, _) =>
        {
            if (id == "2") clock.Tick();
            return Snapshot((ImpactField.Mark, new Text(id)));
        });
        var evidence = batch.CompareRestored((id, _) =>
        {
            clock.Tick();
            return Snapshot((ImpactField.Mark, new Text(id)));
        });
        Assert.Single(evidence);
        var preview = GeneratedWritePreviewBuilder.Build([], [new(), new(), new()], [], null, true, evidence: evidence);
        Assert.Contains("indéterminé", preview.Summary);
        Assert.Contains("Notifications de modification · éléments · 3", preview.ImpactLines);
    }

    internal static string Render(GeneratedWritePreview preview) => ApprovalReviewJson.SerializeRender(
        new ApprovalReviewRenderModel("session", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddMinutes(1),
            [], generatedCSharpWrite: new ApprovalGeneratedCSharpWriteReviewModel(preview)));

    private sealed class Clock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _ticks;
        public void Tick() => _ticks += 25;
    }
}
