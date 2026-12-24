using BimIt.Revit.Addin.GeneratedCSharpWrite;
using Xunit;
using BimIt.Revit.Addin.Identity;

namespace BimIt.Revit.Addin.Tests;

public sealed class GeneratedWriteImpactAccountingTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4999)]
    [InlineData(5000)]
    [InlineData(5001)]
    [InlineData(5002)]
    public void Id_samples_keep_the_full_total_when_the_stored_ids_are_capped(int count)
    {
        var sample = new DocumentChangeProbe.IdSample();
        for (var index = 0; index < count; index++)
        {
            sample.Add(index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sample.Add(index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        Assert.Equal(count, sample.Total);
        Assert.Equal(Math.Min(count, 5000), sample.Ids.Count);
    }

    [Fact]
    public void Mixed_operations_above_the_sample_limit_keep_independent_totals()
    {
        var added = Fill(5001);
        var modified = Fill(3);
        var deleted = Fill(5000);

        Assert.Equal(5001, added.Total);
        Assert.Equal(5000, added.Ids.Count);
        Assert.Equal(3, modified.Total);
        Assert.Equal(3, modified.Ids.Count);
        Assert.Equal(5000, deleted.Total);
        Assert.Equal(5000, deleted.Ids.Count);
        Assert.True(GeneratedCSharpWriteImpactVerification.Matches(added.Total, deleted.Total, 5001, 5000, 0));
        Assert.False(GeneratedCSharpWriteImpactVerification.Matches(added.Ids.Count, deleted.Total, 5001, 5000, 0));
    }

    [Fact]
    public void Truncation_is_visible_on_the_primary_summary_not_only_in_the_impact_details()
    {
        var sample = Enumerable.Range(0, 5000)
            .Select(index => new ObservedWriteObject { Kind = ObservedWriteKind.Element, Category = "Murs" })
            .ToList();
        var preview = GeneratedWritePreviewBuilder.Build(
            sample,
            [],
            [],
            null,
            otherDocumentsUnchanged: true,
            totalCreated: 5001);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("tronqué", StringComparison.OrdinalIgnoreCase) && line.Contains("5001", StringComparison.Ordinal));
        Assert.Contains(preview.ImpactLines, line => line.Contains("tronqué", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Applied_summary_labels_preview_impact_and_states_what_verification_establishes()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [],
            [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Category = "Luminaires" }],
            [],
            null,
            otherDocumentsUnchanged: true);
        var lines = preview.AppliedSummaryLines(10, observedAdded: 0, observedDeleted: 0);
        var text = string.Join("\n", lines);
        var previewHeading = text.IndexOf("Notifications techniques Revit de l’aperçu", StringComparison.Ordinal);
        var luminaire = text.IndexOf("Notifications de modification · Luminaires · 1", StringComparison.Ordinal);
        Assert.True(previewHeading >= 0 && luminaire > previewHeading);
        Assert.Contains("nombre d'éléments créés", text, StringComparison.Ordinal);
        Assert.Contains("ne sont pas une preuve", text, StringComparison.Ordinal);
        Assert.Contains("Observations à l’application · créations 0 · suppressions 0", text, StringComparison.Ordinal);
        Assert.Contains("Annuler disponible via l'Undo Revit.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_committed_apply_with_no_observed_elements_does_not_promise_undo()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [],
            [],
            [],
            null,
            otherDocumentsUnchanged: true);
        var lines = preview.AppliedSummaryLines(10, observedAdded: 0, observedDeleted: 0, observedModified: 0);
        var text = string.Join("\n", lines);
        Assert.Contains("peut ne pas proposer d'Undo", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Annuler disponible via l'Undo Revit.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Expected_counts_are_taken_from_the_probe_totals()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs"));
        Assert.Contains("ExpectedAdded = outcome.Scope.Added.Total", source, StringComparison.Ordinal);
        Assert.Contains("ExpectedDeleted = outcome.Scope.Deleted.Total", source, StringComparison.Ordinal);
        Assert.Contains("outcome.Scope.Added.Total", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ExpectedAdded = host.Created.Count", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ExpectedDeleted = host.Deleted.Count", source, StringComparison.Ordinal);
    }

    private static DocumentChangeProbe.IdSample Fill(int count)
    {
        var sample = new DocumentChangeProbe.IdSample();
        for (var index = 0; index < count; index++)
        {
            sample.Add("id-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return sample;
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root was not found.");
    }
}
