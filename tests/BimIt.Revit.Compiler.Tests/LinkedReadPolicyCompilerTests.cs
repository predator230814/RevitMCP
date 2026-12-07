using BimIt.Revit.CompilerHost;
using Xunit;

namespace BimIt.Revit.Compiler.Tests;

/// <summary>
/// ADR-0032 / BRIDGE-0028: read policy 6 is policy 3 plus the trusted <c>linkedElementRef</c> entry parameter. The two
/// read numbers never compile each other's entry shape, and write policy 5 never receives the helper.
/// </summary>
public sealed class LinkedReadPolicyCompilerTests
{
    private const string UsesHelper =
        "var count = 0;\n"
        + "foreach (var instance in new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>())\n"
        + "{\n"
        + "    var linked = instance.GetLinkDocument();\n"
        + "    if (linked == null) { continue; }\n"
        + "    foreach (var wall in new FilteredElementCollector(linked).OfClass(typeof(Wall)))\n"
        + "    {\n"
        + "        var reference = linkedElementRef(instance, wall);\n"
        + "        count += reference.Length;\n"
        + "    }\n"
        + "}\n"
        + "return count;";

    private static readonly string ReferenceApi = Path.Combine(AppContext.BaseDirectory, "revit-ref", "RevitAPI.dll");

    [Fact]
    public void Policy_6_wrapper_adds_exactly_the_linked_helper_between_elementRef_and_charge()
    {
        var linked = CSharpCompilationPipeline.WrapLinkedReadForTests("return 0;");
        var read = CSharpCompilationPipeline.WrapForTests("return 0;", generatedCSharpWrite: false);
        var write = CSharpCompilationPipeline.WrapForTests("return 0;", generatedCSharpWrite: true);

        Assert.Contains(
            "Execute(Document doc, System.Func<Element, string> elementRef, System.Func<RevitLinkInstance, Element, string> linkedElementRef, System.Action __bimit_charge)",
            linked,
            StringComparison.Ordinal);
        Assert.DoesNotContain("linkedElementRef", read, StringComparison.Ordinal);
        Assert.DoesNotContain("linkedElementRef", write, StringComparison.Ordinal);
    }

    [Fact]
    public void A_policy_6_request_compiles_a_source_that_uses_the_helper()
    {
        var response = CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request(UsesHelper, CompilerProtocol.LinkedReadPolicyVersion));

        Assert.Equal(CompilerOutcomes.Success, response.Outcome);
        Assert.Equal(CompilerProtocol.LinkedReadPolicyVersion, response.PolicyVersion);
        Assert.NotNull(response.Pe);
    }

    [Fact]
    public void Policy_3_does_not_know_the_helper_and_policy_6_still_compiles_a_policy_3_source()
    {
        var onThree = CSharpCompilationPipeline.CompileForTestManifest(Request(UsesHelper, CompilerProtocol.PolicyVersion));
        Assert.Equal(CompilerOutcomes.CompileFailed, onThree.Outcome);
        Assert.Null(onThree.Pe);
        Assert.Equal(CompilerProtocol.PolicyVersion, onThree.PolicyVersion);

        const string Legacy = "return doc.Title.Length + elementRef(null).Length;";
        Assert.Equal(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileForTestManifest(Request(Legacy, CompilerProtocol.PolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request(Legacy, CompilerProtocol.LinkedReadPolicyVersion)).Outcome);
    }

    [Fact]
    public void Write_policy_5_never_receives_the_helper()
    {
        var response = CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(Request(UsesHelper, CompilerProtocol.GeneratedCSharpWritePolicyVersion));

        Assert.Equal(CompilerOutcomes.CompileFailed, response.Outcome);
        Assert.Null(response.Pe);
    }

    [Fact]
    public void Each_mode_rejects_every_other_modes_number()
    {
        Assert.Equal(CompilerOutcomes.InvalidRequest, CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request("return 1;", CompilerProtocol.PolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request("return 1;", CompilerProtocol.GeneratedCSharpWritePolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, CSharpCompilationPipeline.CompileForTestManifest(Request("return 1;", CompilerProtocol.LinkedReadPolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(Request("return 1;", CompilerProtocol.LinkedReadPolicyVersion)).Outcome);
    }

    [Theory]
    [InlineData("doc.Save(); return 1;")]
    [InlineData("var x = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkType)).Cast<RevitLinkType>().First(); x.Unload(null); return 1;")]
    [InlineData("var x = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkType)).Cast<RevitLinkType>().First(); x.Reload(); return 1;")]
    [InlineData("var t = new Transaction(doc, \"x\"); t.Start(); return 1;")]
    [InlineData("return doc.ActiveView.Name.Length + linkedElementRef(null, null).Length;")]
    public void Policy_6_keeps_every_read_denial_and_adds_no_new_effect(string source)
    {
        var response = CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request(source, CompilerProtocol.LinkedReadPolicyVersion));

        if (source.Contains("doc.ActiveView", StringComparison.Ordinal))
        {
            // Policy 3 admits the live active view for reads, policy 6 does too: only the write policy denies it.
            Assert.Equal(CompilerOutcomes.Success, response.Outcome);
            return;
        }

        Assert.Equal(CompilerOutcomes.PolicyRejected, response.Outcome);
        Assert.Null(response.Pe);
    }

    [Fact]
    public void The_helper_name_is_not_a_reserved_identifier_but_the_internal_prefix_still_is()
    {
        Assert.False(CompilerProtocol.LinkedElementRefIdentifier.StartsWith(CompilerProtocol.ReservedPrefix, StringComparison.Ordinal));
        var response = CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request("return __bimit_charge == null;", CompilerProtocol.LinkedReadPolicyVersion));
        Assert.Equal(CompilerOutcomes.InvalidRequest, response.Outcome);
    }

    [Fact]
    public void Policy_6_cache_key_differs_from_policy_3_for_the_same_source()
    {
        var api = RevitApiIdentity.FromFile(ReferenceApi);
        Assert.NotEqual(
            CompilerHashes.CacheKey("return 1;", api, CompilerProtocol.PolicyVersion),
            CompilerHashes.CacheKey("return 1;", api, CompilerProtocol.LinkedReadPolicyVersion));
    }

    private static CompilerRequest Request(string source, int policy)
    {
        return new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = policy,
            Source = source,
            RevitApiPath = ReferenceApi,
            RevitApi = RevitApiIdentity.FromFile(ReferenceApi)
        };
    }
}
