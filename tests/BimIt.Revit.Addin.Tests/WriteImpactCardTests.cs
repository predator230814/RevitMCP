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
        var engine = new Engine(options => options.MaxStatements(100_000));
        engine.SetValue("payload", WriteImpactEvidenceTests.Render(preview));
        engine.Execute("""
            const data = JSON.parse(payload);
            const cache = {};
            function node(tag) {
              return {tag, style:{}, childNodes:[], textContent:"",
                get childElementCount() { return this.childNodes.length; },
                appendChild(n) { this.childNodes.push(n); }, addEventListener() {},
                set innerHTML(s) { throw Error("No HTML injection"); }};
            }
            function content(n, expanded) {
              if (!expanded && n.tag === "details") return "";
              return n.textContent + " " + n.childNodes.map(x => content(x, expanded)).join(" ");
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
        }
        else
        {
            engine.Execute(app[app.IndexOf("function fillCSharpPreview(", StringComparison.Ordinal)..
                app.IndexOf("function formatApprovalValue(", StringComparison.Ordinal)]);
            engine.Execute("fillCSharpPreview(main, data); const extra = node('details'); fillApprovalDetails(extra, data); main.appendChild(extra);");
        }

        var visible = engine.Evaluate("content(main, false)").AsString();
        var all = engine.Evaluate("content(main, true)").AsString();
        foreach (var text in new[] { "Commentaires", "Avant", "Before C", "Après", "After C", "indéterminé",
                     "incomplète", "Créer", "Supprimer", "Warning A", "références", preview.RollbackLine })
        {
            Assert.Contains(text, visible);
        }

        Assert.DoesNotContain("Script claim", visible);
        Assert.Contains("A\n<em>B</em>", visible);
        Assert.Contains("C\r\nD", visible);
        Assert.Contains("100 mm vers le haut", visible);
        Assert.DoesNotContain("Extra\nB", visible);
        Assert.Contains("Extra\nB", all);
        Assert.DoesNotContain("100 mm vers le haut", string.Join("\n", preview.ToLines().Concat(preview.AppliedSummaryLines())));
        Assert.DoesNotContain("profondeur", visible);
        Assert.Contains("profondeur", all);
        Assert.DoesNotContain("7 pi", visible);
        Assert.Contains("7 pi", all);
        Assert.Contains("2 Objects modifiés", all);
        Assert.Contains("non vérifiés", all);
        Assert.Contains("Script claim", all);
    }
}
