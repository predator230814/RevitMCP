using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.Assistant;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using Jint;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class WriteImpactCardTests
{
    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Local_cards_show_measurements_and_risk_before_details_and_keep_claims_separate(string surface)
    {
        var delta = new ElementEvidence(EvidenceState.Measured, true, [
            new FieldDifference(ImpactField.Comments, new ImpactValue.Text("Before C"), new ImpactValue.Text("After C")),
            new FieldDifference(ImpactField.TagText, new ImpactValue.Text("A\n<em>B</em>"), new ImpactValue.Text("C\r\nD")),
            new FieldDifference(ImpactField.TagHead, new ImpactValue.Point(0, 0, 0), new ImpactValue.Point(0, 100 / 304.8, 0)),
            new FieldDifference(ImpactField.Mark, new ImpactValue.Text("Extra\nA"), new ImpactValue.Text("Extra\nB")),
            new FieldDifference(ImpactField.TagDepth, new ImpactValue.Point(0, 0, 0), new ImpactValue.Point(0, 0, 7)),
        ]);
        var item = new ObservedWriteObject { Category = "Objects", IsTag = true };
        var preview = GeneratedWritePreviewBuilder.Build([item], [item, item], [item],
            """{"title":"Script claim","warnings":["Warning A"]}""", true, evidence: [delta, ElementEvidence.Unknown]);
        var (visible, all) = Render(surface, preview);
        foreach (var text in new[] { "Commentaires", "Avant", "Before C", "Après", "After C",
                     "Créations détectées", "Suppressions détectées", "Warning A", "Occurrence", preview.RollbackLine })
        {
            Assert.Contains(text, visible);
        }

        Assert.DoesNotContain("Script claim", visible);
        Assert.DoesNotContain("Comparaison incomplète", visible);
        Assert.Contains("indéterminé", all);
        Assert.Contains("incomplète", all);
        Assert.Contains("A\n<em>B</em>", visible);
        Assert.Contains("C\r\nD", visible);
        Assert.Contains("100 mm vers le haut", visible);
        Assert.Contains("Extra\nB", visible);
        Assert.DoesNotContain("références", visible);
        Assert.Contains("références", all);
        Assert.Contains("Extra\nB", all);
        Assert.DoesNotContain("100 mm vers le haut", string.Join("\n", preview.ToLines().Concat(preview.AppliedSummaryLines())));
        Assert.DoesNotContain("profondeur", visible);
        Assert.Contains("profondeur", all);
        Assert.DoesNotContain("7 pi", visible);
        Assert.Contains("7 pi", all);
        Assert.Contains("Notifications de modification · Objects · 2", all);
        Assert.Contains("non vérifiés", all);
        Assert.Contains("Script claim", all);
    }

    [Theory]
    [InlineData("Approval", false)]
    [InlineData("Assistant", false)]
    [InlineData("Approval", true)]
    [InlineData("Assistant", true)]
    public void Type_proposal_is_distinct_from_grouped_measurements_and_unknowns(string surface, bool applied)
    {
        var tags = Enumerable.Range(1, 8).Select(i => new ElementEvidence(EvidenceState.Measured, false,
            [new(ImpactField.TagText, new ImpactValue.Text($"Old\n{i}"), new ImpactValue.Text($"New\n{i}"))]));
        var items = Enumerable.Repeat(new ObservedWriteObject { Category = "Tags", IsTag = true }, 8)
            .Append(new ObservedWriteObject { Category = "Unclassified" }).ToArray();
        var preview = GeneratedWritePreviewBuilder.Build([], items, [],
            """{"details":{"Type":"Sample","Paramètre du type":"Code","Valeur":"A → B"},"warnings":["Check extent"]}""",
            true, totalModified: 193, evidence: tags.Append(ElementEvidence.Unknown).ToArray());
        var (visible, all) = Render(surface, preview, applied);
        if (applied)
        {
            Assert.Contains("Mise à jour des étiquettes.", visible);
            Assert.DoesNotContain("A → B", visible);
            Assert.Contains("A → B", all);
        }
        else
        {
            Assert.Contains("Proposition du script · non vérifiée", visible);
            Assert.Contains("Paramètre du type · Code", visible);
            Assert.Contains("Avant A", visible);
            Assert.Contains("Après B", visible);
            Assert.Contains("plusieurs étiquettes", visible);
        }
        Assert.DoesNotContain("8", visible);
        Assert.Contains("toutes les occurrences du type", visible);
        Assert.Contains("Différences mesurées dans l’aperçu (8)", all);
        Assert.Contains("éléments examinés", all);
        Assert.Contains("Check extent", visible);
        Assert.Contains("Détails techniques Revit", visible);
        Assert.Equal(!applied, visible.Contains("Aperçu partiel", StringComparison.Ordinal));
        Assert.Equal(1, all.Split("Aperçu partiel").Length - 1);
        Assert.DoesNotContain("Comparaison incomplète", visible);
        Assert.Contains("Comparaison incomplète", all);
        Assert.DoesNotContain("Unclassified", visible);
        Assert.DoesNotContain("193", visible);
        Assert.Contains("193", all);
        Assert.Contains("Unclassified", all);
        for (var i = 1; i <= 8; i++)
        {
            Assert.DoesNotContain($"Old\n{i}", visible);
            Assert.Contains($"Old\n{i}", all);
            Assert.Contains($"New\n{i}", all);
        }

        if (applied)
        {
            Assert.Contains("non revérifiées", all);
            Assert.DoesNotContain(preview.RollbackLine, all);
        }
    }

    [Theory]
    [InlineData("Approval", false)]
    [InlineData("Assistant", false)]
    [InlineData("Approval", true)]
    [InlineData("Assistant", true)]
    public void Modified_parameter_with_type_suffix_leads_with_one_pair_and_collapses_tag_evidence(string surface, bool applied)
    {
        var tag = new ObservedWriteObject { Category = "Tags", IsTag = true };
        var change = new ElementEvidence(EvidenceState.Measured, false,
            [new(ImpactField.TagText, new ImpactValue.Text("Old label"), new ImpactValue.Text("New label"))]);
        var preview = GeneratedWritePreviewBuilder.Build([], [tag, tag], [],
            """{"details":{"Élément":"Sample","Type conservé":"Sample","Paramètre modifié":"Code (type)","Valeur précédente":"First","Valeur proposée":"Next"}}""",
            true, evidence: [change, change]);
        var (visible, all) = Render(surface, preview, applied);
        if (applied)
        {
            Assert.DoesNotContain("First", visible);
            Assert.DoesNotContain("Next", visible);
            Assert.Contains("First", all);
            Assert.Contains("Next", all);
            Assert.Contains("toutes les occurrences", visible);
        }
        else
        {
            Assert.Contains("Proposition du script · non vérifiée", visible);
            Assert.Contains("Sample · Paramètre de type · Code", visible);
            Assert.Contains("Avant First", visible);
            Assert.Contains("Après Next", visible);
        }
        Assert.DoesNotContain("Old label", visible);
        Assert.Contains("Différences mesurées dans l’aperçu (2)", all);
        Assert.Contains("Old label", all);
        Assert.Contains("New label", all);
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Shared_type_suffix_identifies_the_proposed_scope_without_claiming_a_total(string surface)
    {
        var preview = GeneratedWritePreviewBuilder.Build([], [new()], [],
            """{"details":{"Paramètre":"Code (paramètre de type; paramètre partagé)","Avant":"Alpha","Après":"Beta"}}""",
            true, evidence: [ElementEvidence.Unknown]);
        var (visible, all) = Render(surface, preview);
        Assert.Contains("Paramètre de type · Code", visible);
        Assert.Contains("toutes les occurrences du type", visible);
        Assert.Contains("sans effet confirmé", visible);
        Assert.DoesNotContain("paramètre partagé", visible);
        Assert.Contains("paramètre partagé", all);
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Measured_type_parameter_uses_the_host_scope_and_keeps_coordinates_in_details(string surface)
    {
        var item = new ObservedWriteObject { Category = "Luminaires", Name = "Sample" };
        var delta = new ElementEvidence(EvidenceState.Measured, false, [
            new(ImpactField.TypeMark, new ImpactValue.Text("Original"), new ImpactValue.Text("Replacement")),
            new(ImpactField.Position, new ImpactValue.Point(0, 0, 0), new ImpactValue.Point(11, 12, 13)),
        ]);
        var preview = GeneratedWritePreviewBuilder.Build([], [item], [],
            """{"details":{"Paramètre de type":"Code","Nouvelle valeur":"Script only"}}""", true, evidence: [delta]);
        var (visible, all) = Render(surface, preview);
        Assert.Contains("Luminaire « Sample » · Type · Identifiant du type", visible);
        Assert.Contains("Original", visible);
        Assert.Contains("Replacement", visible);
        Assert.Contains("déplacement mesuré", visible);
        Assert.Contains("Paramètre de type · Code", visible);
        Assert.Contains("Script only", visible);
        Assert.Contains("Proposition du script · non vérifiée", visible);
        Assert.Contains("Script only", all);
        Assert.DoesNotContain("(11, 12, 13)", visible);
        Assert.Contains("(11, 12, 13)", all);
    }

    [Theory]
    [InlineData("Approval", false)]
    [InlineData("Assistant", false)]
    [InlineData("Approval", true)]
    [InlineData("Assistant", true)]
    public void Instance_proposals_require_matching_property_and_values_to_fold(string surface, bool applied)
    {
        var delta = new ElementEvidence(EvidenceState.Measured, false, [
            new(ImpactField.Comments, new ImpactValue.Text("Old"), new ImpactValue.Text("New")),
        ]);
        (string Visible, string All) Card(string name, string value)
        {
            var preview = GeneratedWritePreviewBuilder.Build([], [new() { Category = "Objects", Name = "Sample" }], [],
                System.Text.Json.JsonSerializer.Serialize(new { details = new Dictionary<string, string>
                {
                    ["Élément"] = "Sample", ["Paramètre"] = name + " (occurrence)", ["Valeur proposée"] = value,
                } }), true, evidence: [delta]);
            return Render(surface, preview, applied);
        }

        var distinct = Card("Identifiant", "New");
        if (applied)
        {
            Assert.Contains("Mise à jour des commentaires", distinct.Visible);
            Assert.DoesNotContain("Identifiant", distinct.Visible);
            Assert.Contains("Identifiant", distinct.All);
            Assert.DoesNotContain("Other", Card("Commentaires", "Other").Visible);
            Assert.Contains("Other", Card("Commentaires", "Other").All);
            return;
        }
        Assert.Contains("Paramètre d’occurrence · Identifiant", distinct.Visible);
        Assert.Contains("Occurrence · Commentaires", distinct.Visible);
        Assert.Contains("Proposition du script", distinct.Visible);
        Assert.Contains("Other", Card("Commentaires", "Other").Visible);

        var duplicate = Card("Commentaires", "New");
        Assert.DoesNotContain("Proposition du script", duplicate.Visible);
        Assert.Contains("Occurrence · Commentaires", duplicate.Visible);
        Assert.Contains("Détails techniques Revit", duplicate.Visible);
        Assert.DoesNotContain("Aperçu partiel", duplicate.All);
    }

    [Theory]
    [InlineData("Approval", false)]
    [InlineData("Assistant", false)]
    [InlineData("Approval", true)]
    [InlineData("Assistant", true)]
    public void Sheet_operations_lead_with_unverified_scope_and_retain_host_totals(string surface, bool applied)
    {
        const string create = "Create five lighting sheets and place their views.";
        var sheets = Enumerable.Range(1, 75).Select(i => new ObservedWriteObject { Name = $"Item {i}",
            SheetObject = i <= 5 ? SheetObjectKind.Sheet : SheetObjectKind.Viewport }).ToArray();
        var preview = GeneratedWritePreviewBuilder.Build(sheets, [], [],
            System.Text.Json.JsonSerializer.Serialize(new { title = create }), true);
        var card = Render(surface, preview, applied);
        Assert.Contains(applied ? "Création de feuilles et placement de vues." :
            "Proposition du script · non vérifiée Create 5 lighting sheets and place their views.", card.Visible);
        Assert.DoesNotContain("75", card.Visible);
        Assert.Contains(create, card.All);
        Assert.Contains("Aperçu partiel", card.All);
        Assert.Contains("8 sur 75 créations", card.All);
        Assert.Contains("Item 8", card.All);
        Assert.DoesNotContain("Item 9", card.All);
        Assert.Contains("créations 75 · notifications de modification 0 · suppressions 0", card.All);
        Assert.DoesNotContain(create, preview.Summary);

        // All IDs fit in the census. Deleted objects can no longer be resolved.
        var deleted = Enumerable.Repeat(new ObservedWriteObject(), 2234).ToArray();
        var removal = GeneratedWritePreviewBuilder.Build([], [], deleted,
            """{"title":"Supprimer 95 feuilles.","warnings":["Check dependent views"]}""", true);
        var result = Render(surface, removal, applied);
        Assert.Contains(applied ? "Suppression dans le modèle." :
            "Proposition du script · non vérifiée Supprimer 95 feuilles.", result.Visible);
        Assert.Contains("Supprimer 95 feuilles.", result.All);
        Assert.DoesNotContain("2234", result.Visible);
        Assert.DoesNotContain("éléments associés", result.Visible);
        Assert.Contains(applied ? "portée exacte des suppressions est inconnue" : "Portée des suppressions à confirmer", result.Visible);
        Assert.Contains(removal.ToLines(), line => line.StartsWith("Aperçu partiel · identification incomplète", StringComparison.Ordinal));
        Assert.Contains("Check dependent views", result.Visible);
        Assert.Contains("Aperçu partiel", result.All);
        Assert.Contains("Suppressions de catégorie inconnue · 2234", result.All);
        Assert.Contains("2234 éléments supprimés", result.All);
        if (applied)
        {
            Assert.Contains("Décompte vérifié · créations 0 · suppressions 2234", result.All);
            Assert.Contains("Résultat fonctionnel non vérifié", result.All);
            Assert.Contains("Détails proposés par le script · non vérifiés", result.All);
            Assert.DoesNotContain(removal.RollbackLine, result.All);
        }
    }

    [Theory]
    [InlineData("Approval", false)]
    [InlineData("Assistant", false)]
    [InlineData("Approval", true)]
    [InlineData("Assistant", true)]
    public void Live_sheet_scope_uses_claimed_quantity_and_explicit_placement_only(string surface, bool applied)
    {
        var created = Enumerable.Repeat(new ObservedWriteObject { Category = "Fenêtres" }, 125).ToArray();
        var preview = GeneratedWritePreviewBuilder.Build(created, [new()], [],
            """{"title":"Créer cinq feuilles de test d’éclairage","details":{"Placement":"Une vue par feuille, centrée sur la feuille."}}""", true);
        var card = Render(surface, preview, applied);
        Assert.Contains("Créer 5 feuilles de test d’éclairage et placer leurs vues", applied ? card.All : card.Visible);
        Assert.DoesNotContain("125", card.Visible);
        Assert.Contains("Créations · Fenêtres · 125", card.All);
        Assert.Contains("Aperçu partiel", applied ? card.All : card.Visible);
        Assert.Contains("Notifications de modification · élément · 1", card.All);

        var other = GeneratedWritePreviewBuilder.Build(created, [], [],
            """{"title":"Créer cinq feuilles","details":{"Placement":"Une vue par feuille impossible"}}""", true);
        Assert.Equal("Créer 5 feuilles", other.ProposedOperation);
        var fallback = Render(surface, GeneratedWritePreviewBuilder.Build(created, [], [], null, true), applied);
        Assert.DoesNotContain("125", fallback.Visible);
        Assert.Contains("Créations détectées", fallback.Visible);
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Placement_uses_bounded_top_level_claims_and_conflicts_fall_back_to_host_risk(string surface)
    {
        var item = new ObservedWriteObject { Name = "Sample", Category = "Graphismes de la nomenclature" };
        foreach (var claim in new[] { "Place a view on E301.", "Add general notes and room schedules to E300." })
        {
            var preview = GeneratedWritePreviewBuilder.Build([item], [], [],
                System.Text.Json.JsonSerializer.Serialize(new { title = "Operation", summary = claim }), true);
            var card = Render(surface, preview);
            Assert.Contains("Proposition du script · non vérifiée " + claim, card.Visible);
            Assert.DoesNotContain("Créations", card.Visible);
            Assert.Contains("Créations · Graphismes de la nomenclature · 1", card.All);
            Assert.DoesNotContain("Aperçu partiel", card.Visible);
            Assert.DoesNotContain(claim, string.Join("\n", preview.ToLines()));
        }

        foreach (var json in new string?[] { null, "invalid", """{"title":"Verified by Revit"}""",
                     """{"title":"Place a view on E301.","details":{"Opération":"Delete 1 sheet"}}""",
                     """{"title":"Delete <button>"}""", """{"title":"Delete \u202Euntrusted"}""" })
        {
            var preview = GeneratedWritePreviewBuilder.Build([item], [], [item], json, true, totalDeleted: 2234);
            foreach (var applied in new[] { false, true })
            {
                var card = Render(surface, preview, applied);
                Assert.DoesNotContain("Proposition du script", card.Visible);
                Assert.DoesNotContain("2234", card.Visible);
                Assert.Contains(applied ? "Suppressions constatées" : "Suppressions détectées", card.Visible);
                Assert.Contains("suppressions 2234", card.All);
                Assert.Contains("Aperçu partiel", applied ? card.All : card.Visible);
                Assert.Contains("Liste tronquée", card.All);
            }
        }
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Deletion_categories_are_preview_evidence_even_when_other_objects_are_unknown(string surface)
    {
        ObservedWriteObject[] deleted = [new() { Kind = ObservedWriteKind.View, Category = "Feuilles" },
            new() { Kind = ObservedWriteKind.ViewTemplate }, new() { Category = "Murs" }];
        foreach (var total in new[] { 3, 2234 })
        {
            var preview = GeneratedWritePreviewBuilder.Build([], [new() { Category = "Portes" }], deleted,
                """{"title":"Supprimer 1 feuille"}""", true, totalDeleted: total);
            Assert.Contains(preview.ToLines(), line => line.Contains("Feuilles, gabarit de vue, Murs", StringComparison.Ordinal));
            foreach (var applied in new[] { false, true })
            {
                var card = Render(surface, preview, applied);
                Assert.Contains("Catégories identifiées dans l’aperçu · Feuilles, gabarit de vue, Murs", card.Visible);
                Assert.DoesNotContain("Portes", card.Visible);
                Assert.DoesNotContain("2234", card.Visible);
                Assert.Equal(total > 3, card.Visible.Contains("portée exacte", StringComparison.Ordinal));
            }
        }
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Live_comments_result_keeps_values_and_claims_only_in_details(string surface)
    {
        const string proposal = """
            {"title":"Modifier le paramètre Commentaires du luminaire sélectionné","details":{
            "Élément ciblé":"L10C","Paramètre":"Commentaires d'instance (intégré)","Valeur proposée":"BIM-IT-166-TEST-05"}}
            """;
        var delta = new ElementEvidence(EvidenceState.Measured, false, [
            new(ImpactField.Comments, new ImpactValue.Text(null), new ImpactValue.Text("BIM-IT-166-TEST-05"))]);
        GeneratedWritePreview Build(string json) => GeneratedWritePreviewBuilder.Build([],
            [new() { Category = "Luminaires", Name = "L10C" }, new()], [], json, true,
            evidence: [delta, ElementEvidence.Unknown]);
        var preview = Build(proposal);
        var card = Render(surface, preview);
        Assert.Equal(1, card.Visible.Split("Proposition du script").Length - 1);
        Assert.Contains("Aperçu partiel", card.Visible);
        var result = Render(surface, preview, true);
        Assert.Equal("Résultat Revit Modification appliquée Mise à jour des commentaires · Luminaire « L10C » Détails techniques Revit", result.Visible);
        Assert.Contains("Avant Sans valeur Après « BIM-IT-166-TEST-05 »", result.All);
        Assert.DoesNotContain("Proposition du script", result.Visible);
        Assert.DoesNotContain("non vérifié", result.Visible);
        Assert.DoesNotContain("Aperçu partiel", result.Visible);
        Assert.Contains("Aperçu partiel", result.All);
        Assert.Contains("non revérifiées", result.All);
        Assert.Contains("Valeur proposée", result.All);
        var conflict = Build(proposal.Replace("L10C", "Autre", StringComparison.Ordinal));
        Assert.Contains("Autre", Render(surface, conflict, true).All);
        Assert.Equal(result.Visible, Render(surface, conflict, true).Visible);
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void No_action_disables_approval_but_unknown_modification_is_not_a_no_op(string surface)
    {
        var empty = GeneratedWritePreviewBuilder.Build([], [], [], null, true);
        var failed = GeneratedWritePreviewBuilder.Build([], [new()], [],
            """{"summary":"Aucun placement proposé.","warnings":["Espace insuffisant"]}""", true);
        Assert.True(empty.NoAction);
        Assert.True(failed.NoAction);
        Assert.Contains("Aucune modification à approuver.", empty.ToLines());
        var emptyCard = Render(surface, empty);
        Assert.Contains("Aucun élément créé, modifié ou supprimé", emptyCard.Visible);
        Assert.Contains("Espace insuffisant", Render(surface, failed).Visible);
        Assert.False(GeneratedWritePreviewBuilder.Build([], [new()], [], null, true).NoAction);
        Assert.False(GeneratedWritePreviewBuilder.Build([], [], [new()], null, true).NoAction);
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Completion_uses_observed_placement_kind_instead_of_a_misleading_title(string surface)
    {
        foreach (var (kind, description) in new[]
        {
            (SheetObjectKind.Viewport, "Placement de vue sur feuille."),
            (SheetObjectKind.SchedulePlacement, "Placement de nomenclature sur feuille."),
        })
        {
            var preview = GeneratedWritePreviewBuilder.Build([new() { SheetObject = kind }], [], [],
                """{"title":"Créer 999 feuilles","warnings":["Vérifier le chevauchement"]}""", true);
            var result = Render(surface, preview, true);
            Assert.Contains(description, result.Visible);
            Assert.Contains("Vérifier le chevauchement", result.Visible);
            Assert.DoesNotContain("999", result.Visible);
            Assert.Contains("Créer 999 feuilles", result.All);
        }
    }

    [Theory]
    [InlineData("Approval")]
    [InlineData("Assistant")]
    public void Failed_or_uncertain_apply_never_renders_success(string surface)
    {
        var preview = GeneratedWritePreviewBuilder.Build([new() { SheetObject = SheetObjectKind.Sheet }], [], [],
            """{"title":"Créer 5 feuilles"}""", true);
        foreach (var presentation in new[] { GeneratedWriteFailurePresentation.NotApplied,
                     GeneratedWriteFailurePresentation.CommittedUnverified, GeneratedWriteFailurePresentation.Indeterminate })
        {
            var outcome = GeneratedCSharpWriteApproveApplyResult.Fail("failure", "Contrôle impossible", presentation);
            var failure = ApprovalUiDispatchResult.ApplyFailed(outcome.Title, outcome.Message, outcome.SummaryLines);
            var result = Render(surface, preview, failure: failure);
            Assert.Contains("Contrôle impossible", result.Visible);
            Assert.DoesNotContain("Modification appliquée", result.Visible);
            Assert.DoesNotContain("Création de feuilles", result.All);
            Assert.DoesNotContain("Créer 5 feuilles", result.All);
        }
    }

    private static (string Visible, string All) Render(string surface, GeneratedWritePreview preview, bool applied = false,
        ApprovalUiDispatchResult? failure = null)
    {
        var engine = new Engine(options => options.MaxStatements(100_000));
        var terminal = applied || failure != null;
        var payload = terminal
            ? ApprovalReviewJson.SerializeDispatch(failure ?? ApprovalUiDispatchResult.Applied("Applied", preview.AppliedSummaryLines()), preview)
            : WriteImpactEvidenceTests.Render(preview);
        if (terminal)
        {
            Assert.DoesNotContain("sessionRef", payload);
        }

        engine.SetValue("payload", payload);
        engine.Execute("""
            const data = JSON.parse(payload);
            const cache = {};
            function node(tag) {
              return {tag, style:{}, childNodes:[], textContent:"",
                get childElementCount() { return this.childNodes.length; },
                appendChild(n) { this.childNodes.push(n); }, addEventListener() {},
                set innerHTML(s) { throw Error("No HTML injection"); }};
            }
            function content(n, levels) {
              if (n.tag === "details" && levels-- === 0) return n.childNodes.find(x => x.tag === "summary")?.textContent || "";
              return [n.textContent, ...n.childNodes.map(x => content(x, levels))].filter(Boolean).join(" ");
            }
            const document = {
              getElementById(id) { return cache[id] || (cache[id] = node(id)); },
              createElement: node, createTextNode(s) { return {...node("text"), textContent:s}; }
            };
            let receive;
            const window = {chrome:{webview:{addEventListener(t, cb) {receive = cb;}}}};
            const main = document.getElementById("items");
            """);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BimIt.Revit.sln")))
        {
            root = root.Parent;
        }

        string Asset(string area, string file) =>
            File.ReadAllText(Path.Combine(root!.FullName, "src", "BimIt.Revit.Addin", area, "Ui", file));
        var html = Asset(surface, "index.html");
        var revision = surface == "Approval" ? ApprovalContent.AssetRevision : AssistantContent.AssetRevision;
        Assert.Contains("write-impact.js?rev=" + revision, html);
        Assert.Contains("write-impact.css?rev=" + revision, html);
        engine.Execute(Asset("Approval", "write-impact.js"));
        var app = Asset(surface, "app.js");
        if (surface == "Approval")
        {
            engine.Execute(app);
            engine.Execute("receive({data});");
            if (!terminal) Assert.Equal(preview.NoAction, engine.Evaluate("cache.approve.disabled").AsBoolean());
        }
        else if (terminal)
        {
            if (failure != null)
            {
                engine.Execute("""
                    function escapeHtml(text) { return text; }
                    Object.defineProperty(main, "innerHTML", {set(html) { this.textContent = html; }});
                    """);
            }
            engine.Execute(app[app.IndexOf("function renderGeneratedCSharpWritePhase(", StringComparison.Ordinal)..
                app.IndexOf("function setApprovalActionsEnabled(", StringComparison.Ordinal)]);
            engine.Execute(app[app.IndexOf("function addPreviewBullets(", StringComparison.Ordinal)..
                app.IndexOf("function addPreviewBlock(", StringComparison.Ordinal)]);
            engine.Execute("let approvalExpanded, approvalSession; renderGeneratedCSharpWritePhase(main, data);");
        }
        else
        {
            engine.Execute(app[app.IndexOf("function renderApproval(", StringComparison.Ordinal)..
                app.IndexOf("function formatApprovalValue(", StringComparison.Ordinal)]);
            engine.Execute("""
                let approvalExpanded, approvalSession;
                function escapeHtml(text) { return text; }
                cache.approval = {};
                cache['approval-preview'] = main;
                const extra = cache['approval-details'] = node('details');
                renderApproval(data);
                main.appendChild(document.getElementById('approval-details-toggle'));
                main.appendChild(extra);
                """);
            Assert.Equal(preview.NoAction, engine.Evaluate("cache['approval-approve'].disabled").AsBoolean());
        }

        var visible = engine.Evaluate("content(main, 0)").AsString();
        if (applied)
        {
            Assert.Contains("Modification appliquée", visible);
            foreach (var hidden in new[] { "Avant ", "Après ", "Proposition du script", "Aperçu partiel", "Décompte vérifié", "Résultat fonctionnel" })
                Assert.DoesNotContain(hidden, visible);
        }
        var firstDisclosure = engine.Evaluate("content(main, 1)").AsString();
        Assert.DoesNotContain("Old label", firstDisclosure);
        Assert.DoesNotContain("Old\n1", firstDisclosure);
        var all = engine.Evaluate("content(main, Infinity)").AsString();
        return (visible, all);
    }
}
