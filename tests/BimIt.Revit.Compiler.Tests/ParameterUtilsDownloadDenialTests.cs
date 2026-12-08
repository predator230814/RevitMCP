using BimIt.Revit.CompilerHost;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace BimIt.Revit.Compiler.Tests;

/// <summary>
/// ParameterUtils.DownloadParameter / DownloadParameterOptions / DownloadCompanyName reach a cloud service and can
/// create a shared parameter. They are denied on the resolved member symbol for every overload, for CAP-0020 read
/// and CAP-0021 write, whether called directly or reached through a method group or delegate.
/// The stand-in RevitAPI below has the overload set of the 26.5.10.0 assembly (the shorter overloads exist in the
/// 26.4.10 reference; 26.5.10.0 adds the region-code overloads and IsValidRegionCode).
/// </summary>
public sealed class ParameterUtilsDownloadDenialTests
{
    private const string StandInSource = """
        namespace Autodesk.Revit.DB
        {
            public class Document { }
            public class Element { }
            public class ElementId { }
            public class ForgeTypeId { }
            public class SharedParameterElement : Element { }
            public class ParameterDownloadOptions { }
            public class View : Element { }
            public class RevitLinkInstance : Element { }
            public class FilteredElementCollector
            {
                public FilteredElementCollector(Document document) { }
                public int GetElementCount() => 0;
            }

            public static class ParameterUtils
            {
                public static ParameterDownloadOptions DownloadParameterOptions(ForgeTypeId id) => null;
                public static ParameterDownloadOptions DownloadParameterOptions(ForgeTypeId id, string region) => null;
                public static SharedParameterElement DownloadParameter(Document doc, ParameterDownloadOptions options, ForgeTypeId id) => null;
                public static SharedParameterElement DownloadParameter(Document doc, ParameterDownloadOptions options, ForgeTypeId id, string region) => null;
                public static string DownloadCompanyName(Document doc, ForgeTypeId id) => "";
                public static string DownloadCompanyName(Document doc, ForgeTypeId id, string region) => "";
                public static bool IsValidRegionCode(string code) => true;
                public static bool IsBuiltInParameter(ForgeTypeId id) => true;
            }

            // Same member names on an unrelated type must not be affected.
            public static class OtherUtils
            {
                public static string DownloadCompanyName(Document doc, ForgeTypeId id) => "";
            }
        }
        """;

    private static readonly Lazy<string> StandIn = new(BuildStandIn);

    public static TheoryData<string, string> Denied() => new()
    {
        { "direct DownloadParameterOptions(id)", "return ParameterUtils.DownloadParameterOptions(null) == null ? 0 : 1;" },
        { "direct DownloadParameterOptions(id, region)", "return ParameterUtils.DownloadParameterOptions(null, \"FR\") == null ? 0 : 1;" },
        { "direct DownloadParameter(3)", "return ParameterUtils.DownloadParameter(doc, null, null) == null ? 0 : 1;" },
        { "direct DownloadParameter(4)", "return ParameterUtils.DownloadParameter(doc, null, null, \"FR\") == null ? 0 : 1;" },
        { "direct DownloadCompanyName(2)", "return ParameterUtils.DownloadCompanyName(doc, null);" },
        { "direct DownloadCompanyName(3)", "return ParameterUtils.DownloadCompanyName(doc, null, \"FR\");" },
        { "fully qualified", "return Autodesk.Revit.DB.ParameterUtils.DownloadCompanyName(doc, null);" },
        { "delegate variable DownloadCompanyName", "Func<Document, ForgeTypeId, string> f = ParameterUtils.DownloadCompanyName;\nreturn f(doc, null);" },
        { "delegate variable DownloadCompanyName(3)", "Func<Document, ForgeTypeId, string, string> f = ParameterUtils.DownloadCompanyName;\nreturn f(doc, null, \"FR\");" },
        { "delegate variable DownloadParameter", "Func<Document, ParameterDownloadOptions, ForgeTypeId, SharedParameterElement> f = ParameterUtils.DownloadParameter;\nreturn f(doc, null, null) == null ? 0 : 1;" },
        { "delegate variable DownloadParameter(4)", "Func<Document, ParameterDownloadOptions, ForgeTypeId, string, SharedParameterElement> f = ParameterUtils.DownloadParameter;\nreturn f(doc, null, null, \"FR\") == null ? 0 : 1;" },
        { "delegate variable DownloadParameterOptions", "Func<ForgeTypeId, ParameterDownloadOptions> f = ParameterUtils.DownloadParameterOptions;\nreturn f(null) == null ? 0 : 1;" },
        { "delegate variable DownloadParameterOptions(2)", "Func<ForgeTypeId, string, ParameterDownloadOptions> f = ParameterUtils.DownloadParameterOptions;\nreturn f(null, \"FR\") == null ? 0 : 1;" },
        { "new Func conversion", "var f = new Func<Document, ForgeTypeId, string>(ParameterUtils.DownloadCompanyName);\nreturn f(doc, null);" },
        { "cast conversion", "var f = (Func<ForgeTypeId, ParameterDownloadOptions>)ParameterUtils.DownloadParameterOptions;\nreturn f(null) == null ? 0 : 1;" },
        { "natural-type delegate", "var f = ParameterUtils.DownloadParameterOptions;\nreturn f(null, \"FR\") == null ? 0 : 1;" },
        { "method group passed as argument", "return Run(ParameterUtils.DownloadCompanyName, doc);\nstatic string Run(Func<Document, ForgeTypeId, string> g, Document d) { return g(d, null); }" },
        { "lambda wrapper", "Func<string> f = () => ParameterUtils.DownloadCompanyName(doc, null);\nreturn f();" },
        { "delegate stored in a list", "var list = new List<Func<Document, ForgeTypeId, string>> { ParameterUtils.DownloadCompanyName };\nreturn list[0](doc, null);" },
    };

    [Theory]
    [MemberData(nameof(Denied))]
    public void Read_policy_rejects_every_download_member_and_reference(string label, string source)
    {
        var response = Compile(source, write: false);

        Assert.True(response.Outcome == CompilerOutcomes.PolicyRejected, label + ": " + Describe(response));
        Assert.Null(response.Pe);
        Assert.Contains(response.Diagnostics, item => item.Message.Contains("ParameterUtils.Download", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Denied))]
    public void Write_policy_rejects_every_download_member_and_reference(string label, string source)
    {
        var response = Compile(source, write: true);

        Assert.True(response.Outcome == CompilerOutcomes.PolicyRejected, label + ": " + Describe(response));
        Assert.Null(response.Pe);
        Assert.Contains(response.Diagnostics, item => item.Message.Contains("generated C# write policy", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unrelated_members_with_the_same_name_and_pure_ParameterUtils_members_still_compile(bool write)
    {
        var other = Compile("return OtherUtils.DownloadCompanyName(doc, null);", write);
        var pure = Compile("return ParameterUtils.IsValidRegionCode(\"FR\") && ParameterUtils.IsBuiltInParameter(null) ? 1 : 0;", write);
        var delegatePure = Compile("Func<string, bool> f = ParameterUtils.IsValidRegionCode;\nreturn f(\"FR\") ? 1 : 0;", write);

        Assert.True(other.Outcome == CompilerOutcomes.Success, Describe(other));
        Assert.True(pure.Outcome == CompilerOutcomes.Success, Describe(pure));
        Assert.True(delegatePure.Outcome == CompilerOutcomes.Success, Describe(delegatePure));
    }

    [Fact]
    public void Network_denial_does_not_rely_on_the_member_name_list()
    {
        var analyzer = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.CompilerHost", "QueryPolicyAnalyzer.cs"));
        var effects = analyzer[analyzer.IndexOf("ForbiddenEffectMembers = new", StringComparison.Ordinal)..];
        effects = effects[..effects.IndexOf("};", StringComparison.Ordinal)];

        Assert.DoesNotContain("DownloadParameter", effects, StringComparison.Ordinal);
        Assert.DoesNotContain("DownloadCompanyName", effects, StringComparison.Ordinal);
        Assert.Contains("ForbiddenNetworkMembers", analyzer, StringComparison.Ordinal);
    }

    private static CompilerResponse Compile(string source, bool write)
    {
        var path = StandIn.Value;
        var request = new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = write ? CompilerProtocol.GeneratedCSharpWritePolicyVersion : CompilerProtocol.PolicyVersion,
            Source = source,
            RevitApiPath = path,
            RevitApi = RevitApiIdentity.FromFile(path)
        };

        return write
            ? CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(request)
            : CSharpCompilationPipeline.CompileForTestManifest(request);
    }

    private static string BuildStandIn()
    {
        var references = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "refs", "net10.0"), "*.dll")
            .Select(file => (MetadataReference)MetadataReference.CreateFromFile(file))
            .ToArray();
        var directory = Path.Combine(Path.GetTempPath(), "bimit-revitapi-standin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "RevitAPI.dll");
        var compilation = CSharpCompilation.Create(
            "RevitAPI",
            [CSharpSyntaxTree.ParseText(StandInSource)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));
        var emitted = compilation.Emit(path);
        Assert.True(emitted.Success, string.Join(" | ", emitted.Diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error)));
        return path;
    }

    private static string Describe(CompilerResponse response)
    {
        return response.Outcome + ": " + string.Join(" | ", response.Diagnostics.Select(item => item.Code + " " + item.Message));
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
