using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Autodesk.Revit.DB;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.CompilerHost;
using Xunit;

namespace BimIt.Revit.Compiler.Tests;

/// <summary>
/// ADR-0030: the write wrapper, write policy 5, and the Addin execution kernel agree on the
/// trusted execution context contract. CAP-0020 read is unchanged.
/// </summary>
public sealed class GeneratedWriteContextCompilerTests
{
    private const string ContextProbe =
        "var refs = new List<string>();\n"
        + "foreach (var element in selectedElements)\n"
        + "{\n"
        + "    refs.Add(elementRef(element));\n"
        + "}\n"
        + "return new { count = selectedElements.Count, view = elementRef(activeView), refs = refs };";

    private static readonly string ReferenceApi = Path.Combine(AppContext.BaseDirectory, "revit-ref", "RevitAPI.dll");

    private static int _resolver;

    static GeneratedWriteContextCompilerTests()
    {
        if (Interlocked.Exchange(ref _resolver, 1) == 0)
        {
            AssemblyLoadContext.Default.Resolving += (_, name) =>
            {
                if (!string.Equals(name.Name, "RevitAPI", StringComparison.Ordinal))
                {
                    return null;
                }

                var path = Path.Combine(AppContext.BaseDirectory, "revit-load", "RevitAPI.dll");
                return File.Exists(path) ? Assembly.LoadFrom(path) : null;
            };
        }
    }

    [Fact]
    public void Write_wrapper_injects_the_context_and_read_wrapper_is_unchanged()
    {
        var write = CSharpCompilationPipeline.WrapForTests("return 0;", generatedCSharpWrite: true);
        var read = CSharpCompilationPipeline.WrapForTests("return 0;", generatedCSharpWrite: false);

        Assert.Contains(
            "Execute(Document doc, System.Func<Element, string> elementRef, System.Collections.Generic.IReadOnlyList<Element> selectedElements, View activeView, System.Collections.Generic.IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> linkedSelection, System.Action __bimit_charge)",
            write,
            StringComparison.Ordinal);
        Assert.Contains(
            "Execute(Document doc, System.Func<Element, string> elementRef, System.Action __bimit_charge)",
            read,
            StringComparison.Ordinal);
        Assert.DoesNotContain("selectedElements", read, StringComparison.Ordinal);
        Assert.DoesNotContain("activeView", read, StringComparison.Ordinal);
        Assert.DoesNotContain("linkedSelection", read, StringComparison.Ordinal);
    }

    [Fact]
    public void Compiled_write_executes_with_both_context_variables_in_snapshot_order()
    {
        var response = CompileWrite(ContextProbe);
        Assert.Equal(CompilerOutcomes.Success, response.Outcome);
        Assert.Equal(7, response.PolicyVersion);

        var (inputs, names) = Inputs("v", "a", "b", "c");
        var evidence = CSharpQueryExecutionKernel.ExecuteWrite(response.Pe!, null, element => names[element], inputs, GeneratedCSharpWriteLimits.LoopCharges);

        Assert.True(evidence.Result.Success, evidence.Result.Code);
        Assert.Equal("{\"count\":3,\"refs\":[\"a\",\"b\",\"c\"],\"view\":\"v\"}", evidence.Result.ResultJson);
    }

    [Fact]
    public void Compiled_write_accepts_an_empty_selection_and_a_selection_larger_than_one_hundred()
    {
        var response = CompileWrite("return selectedElements.Count;");
        Assert.Equal(CompilerOutcomes.Success, response.Outcome);

        var (empty, _) = Inputs("v");
        Assert.Equal("0", CSharpQueryExecutionKernel.ExecuteWrite(response.Pe!, null, _ => "x", empty, GeneratedCSharpWriteLimits.LoopCharges).Result.ResultJson);

        var (large, _) = Inputs("v", Enumerable.Range(0, 2_500).Select(index => "e" + index).ToArray());
        Assert.Equal("2500", CSharpQueryExecutionKernel.ExecuteWrite(response.Pe!, null, _ => "x", large, GeneratedCSharpWriteLimits.LoopCharges).Result.ResultJson);
    }

    [Fact]
    public void Kernel_rejects_crossed_read_and_write_entry_shapes()
    {
        var write = CompileWrite("return 1;");
        var read = CSharpCompilationPipeline.CompileForTestManifest(ReadRequest("return 1;"));
        Assert.Equal(CompilerOutcomes.Success, write.Outcome);
        Assert.Equal(CompilerOutcomes.Success, read.Outcome);
        var (inputs, _) = Inputs("v");

        Assert.False(CSharpQueryExecutionKernel.Execute(write.Pe!, null, _ => "x", CSharpQueryLimits.LoopCharges).Result.Success);
        Assert.False(CSharpQueryExecutionKernel.ExecuteWrite(read.Pe!, null, _ => "x", inputs, GeneratedCSharpWriteLimits.LoopCharges).Result.Success);
        Assert.True(CSharpQueryExecutionKernel.Execute(read.Pe!, null, _ => "x", CSharpQueryLimits.LoopCharges).Result.Success);
        Assert.True(CSharpQueryExecutionKernel.ExecuteWrite(write.Pe!, null, _ => "x", inputs, GeneratedCSharpWriteLimits.LoopCharges).Result.Success);
    }

    [Fact]
    public void Context_loops_still_charge_the_write_budget()
    {
        var rewritten = CSharpCompilationPipeline.WrapForTests("foreach (var e in selectedElements) { }\nreturn 0;", generatedCSharpWrite: true);
        Assert.Contains("foreach (var e in selectedElements)", rewritten, StringComparison.Ordinal);
        var response = CompileWrite("var n = 0;\nforeach (var e in selectedElements) { n++; }\nreturn n;");
        Assert.Equal(CompilerOutcomes.Success, response.Outcome);
        Assert.Contains(CompilerProtocol.ChargeIdentifier, System.Text.Encoding.UTF8.GetString(response.Pe!), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(
        "int count = 0;\n"
        + "foreach (var element in selectedElements)\n"
        + "{\n"
        + "    if (element.Pinned)\n"
        + "    {\n"
        + "        element.Pinned = false;\n"
        + "        count++;\n"
        + "    }\n"
        + "}\n"
        + "return new { unpinned = count };")]
    [InlineData(
        "int changed = 0;\n"
        + "foreach (var element in selectedElements)\n"
        + "{\n"
        + "    var comments = element.LookupParameter(\"Comments\");\n"
        + "    if (comments != null && !comments.IsReadOnly && comments.Set(\"Reviewed\")) { changed++; }\n"
        + "}\n"
        + "return new { changed };")]
    [InlineData(
        "int tagged = 0;\n"
        + "foreach (var element in selectedElements)\n"
        + "{\n"
        + "    if (element.Category == null || element.Category.BuiltInCategory != BuiltInCategory.OST_LightingFixtures) { continue; }\n"
        + "    var point = (element.Location as LocationPoint)?.Point;\n"
        + "    if (point == null) { continue; }\n"
        + "    IndependentTag.Create(doc, activeView.Id, new Reference(element), false, TagMode.TM_ADDBY_CATEGORY, TagOrientation.Horizontal, point);\n"
        + "    tagged++;\n"
        + "}\n"
        + "return new { tagged, view = activeView.Name };")]
    public void Representative_context_writes_compile_under_write_policy_5(string source)
    {
        var response = CompileWrite(source);

        Assert.True(
            response.Outcome == CompilerOutcomes.Success,
            string.Join(" | ", response.Diagnostics.Select(item => item.Code + " " + item.Message)));
        Assert.Equal(CompilerProtocol.GeneratedCSharpWritePolicyVersion, response.PolicyVersion);
    }

    [Theory]
    [InlineData("var view = doc.ActiveView;\nreturn view.Name;")]
    [InlineData("doc.ActiveView.Scale = 50;\nreturn 0;")]
    [InlineData("return new FilteredElementCollector(doc, doc.ActiveView.Id).GetElementCount();")]
    public void Write_policy_directs_live_active_view_reads_to_the_injected_variable(string source)
    {
        var response = CompileWrite(source);

        Assert.Equal(CompilerOutcomes.PolicyRejected, response.Outcome);
        Assert.Null(response.Pe);
        Assert.Contains(response.Diagnostics, item => item.Message.Contains("injected activeView variable", StringComparison.Ordinal));
    }

    [Fact]
    public void Cap0020_read_policy_still_allows_document_active_view()
    {
        var response = CSharpCompilationPipeline.CompileForTestManifest(ReadRequest("return doc.ActiveView.Name;"));

        Assert.Equal(CompilerOutcomes.Success, response.Outcome);
        Assert.Equal(CompilerProtocol.PolicyVersion, response.PolicyVersion);
    }

    [Fact]
    public void Read_source_cannot_see_the_write_context()
    {
        var response = CSharpCompilationPipeline.CompileForTestManifest(ReadRequest("return selectedElements.Count + (activeView == null ? 0 : 1);"));

        Assert.Equal(CompilerOutcomes.CompileFailed, response.Outcome);
        Assert.Contains(response.Diagnostics, item => item.Code == "CS0103");
    }

    [Fact]
    public void Write_policy_7_rejects_link_reference_construction_and_read_policy_does_not()
    {
        const string source = "Element element = null;\nvar reference = new Reference(element);\nreference.CreateLinkReference(null);\nReference.ParseFromStableRepresentation(doc, \"x\");\nreturn 0;";
        var write = CompileWrite(source);
        var read = CSharpCompilationPipeline.CompileForTestManifest(ReadRequest(source));

        Assert.Equal(CompilerOutcomes.PolicyRejected, write.Outcome);
        Assert.Contains(write.Diagnostics, item => item.Message.Contains("CreateLinkReference", StringComparison.Ordinal));
        Assert.Contains(write.Diagnostics, item => item.Message.Contains("ParseFromStableRepresentation", StringComparison.Ordinal));
        Assert.DoesNotContain(read.Diagnostics, item => item.Message.Contains(QueryPolicyAnalyzer.LinkReferenceMessageSuffix, StringComparison.Ordinal));
    }

    [Fact]
    public void Compiled_write_receives_the_linked_selection_in_snapshot_order()
    {
        var response = CompileWrite("return linkedSelection.Count;");
        Assert.Equal(CompilerOutcomes.Success, response.Outcome);
        var (inputs, _) = Inputs("v");
        var link = (RevitLinkInstance)RuntimeHelpers.GetUninitializedObject(typeof(RevitLinkInstance));
        var element = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
        var withLinked = new GeneratedWriteExecutionInputs(
            inputs.SelectedElements,
            inputs.ActiveView,
            Array.AsReadOnly(new[] { (LinkInstance: link, Element: element) }));

        var evidence = CSharpQueryExecutionKernel.ExecuteWrite(response.Pe!, null, static _ => "x", withLinked, GeneratedCSharpWriteLimits.LoopCharges);

        Assert.True(evidence.Result.Success, evidence.Result.Code + " " + evidence.Result.Reason);
        Assert.Equal("1", evidence.Result.ResultJson);
    }

    [Theory]
    [InlineData("Autodesk.Revit.UI.UIDocument ui = null;\nreturn 0;")]
    [InlineData("Autodesk.Revit.UI.Selection.Selection selection = null;\nreturn 0;")]
    [InlineData("Autodesk.Revit.UI.TaskDialog.Show(\"a\", \"b\");\nreturn 0;")]
    [InlineData("using (var t = new Transaction(doc, \"x\")) { }\nreturn 0;")]
    [InlineData("return new SubTransaction(doc);")]
    [InlineData("doc.Save();\nreturn 0;")]
    public void Write_policy_5_keeps_ui_transactions_and_effects_prohibited(string source)
    {
        var response = CompileWrite(source);

        Assert.NotEqual(CompilerOutcomes.Success, response.Outcome);
        Assert.Null(response.Pe);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(5)]
    public void Historical_policy_numbers_are_rejected_by_both_compiler_paths(int historical)
    {
        var request = new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = historical,
            Source = "return 0;",
            RevitApiPath = ReferenceApi,
            RevitApi = RevitApiIdentity.FromFile(ReferenceApi)
        };

        Assert.Equal(CompilerOutcomes.InvalidRequest, CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(request).Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, CSharpCompilationPipeline.CompileForTestManifest(request).Outcome);
    }

    [Fact]
    public void Compiler_host_dispatches_write_only_on_the_current_write_policy()
    {
        var program = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.CompilerHost", "Program.cs"));

        Assert.Contains("CompilerProtocol.GeneratedCSharpWritePolicyVersion => CSharpCompilationPipeline.CompileGeneratedCSharpWrite(request)", program, StringComparison.Ordinal);
        Assert.NotEqual(CompilerHashes.CacheKey("return 0;", RevitApiIdentity.FromFile(ReferenceApi), 1), CompilerHashes.CacheKey("return 0;", RevitApiIdentity.FromFile(ReferenceApi), 3));
    }

    private static CompilerResponse CompileWrite(string source)
    {
        return CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            Source = source,
            RevitApiPath = ReferenceApi,
            RevitApi = RevitApiIdentity.FromFile(ReferenceApi)
        });
    }

    private static CompilerRequest ReadRequest(string source)
    {
        return new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = CompilerProtocol.PolicyVersion,
            Source = source,
            RevitApiPath = ReferenceApi,
            RevitApi = RevitApiIdentity.FromFile(ReferenceApi)
        };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (GeneratedWriteExecutionInputs Inputs, Dictionary<object, string> Names) Inputs(string viewName, params string[] selected)
    {
        var names = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        var view = (View)RuntimeHelpers.GetUninitializedObject(typeof(View));
        names[view] = viewName;
        var elements = new Element[selected.Length];
        for (var index = 0; index < selected.Length; index++)
        {
            elements[index] = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
            names[elements[index]] = selected[index];
        }

        return (new GeneratedWriteExecutionInputs(Array.AsReadOnly(elements), view, Array.AsReadOnly(Array.Empty<(RevitLinkInstance LinkInstance, Element Element)>())), names);
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }
}
