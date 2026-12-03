using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.CompilerHost;
using Xunit;

namespace BimIt.Revit.Compiler.Tests;

/// <summary>
/// Reviewed RevitAPI identities for CAP-0020 and CAP-0021. 26.5.0.0 stays supported, 26.5.10.0 is added
/// (Revit 2026.5 update, file version 26.5.10.38), and identity equality is never relaxed.
/// </summary>
public sealed class RevitApiIdentityCompatibilityTests
{
    private static readonly string InstalledApi = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        "Autodesk",
        "Revit 2026",
        "RevitAPI.dll");

    private static readonly string ReferenceApi = Path.Combine(AppContext.BaseDirectory, "revit-ref", "RevitAPI.dll");

    [Fact]
    public void Reviewed_versions_are_exactly_26_5_0_0_and_26_5_10_0()
    {
        Assert.Equal(new[] { "26.5.0.0", "26.5.10.0" }, CompilerProtocol.SupportedApiVersions.ToArray());
    }

    [Theory]
    [InlineData("RevitAPI", "26.5.0.0", true)]
    [InlineData("RevitAPI", "26.5.10.0", true)]
    [InlineData("RevitAPI", "26.4.10.0", false)]
    [InlineData("RevitAPI", "26.5.10.1", false)]
    [InlineData("RevitAPI", "26.5.1.0", false)]
    [InlineData("RevitAPI", "26.5.10", false)]
    [InlineData("RevitAPI", "26.6.0.0", false)]
    [InlineData("RevitAPI", "", false)]
    [InlineData("RevitAPIUI", "26.5.10.0", false)]
    [InlineData("revitapi", "26.5.10.0", false)]
    public void Only_reviewed_name_and_version_pairs_are_supported(string name, string version, bool expected)
    {
        Assert.Equal(expected, new RevitApiIdentity(name, version, "none", 10).IsSupportedApiIdentity);
    }

    [Fact]
    public void Exact_identity_equality_still_covers_version_token_and_length()
    {
        var loaded = new RevitApiIdentity("RevitAPI", "26.5.10.0", "none", 1_000);

        Assert.True(loaded.Matches(new RevitApiIdentity("RevitAPI", "26.5.10.0", "none", 1_000)));
        Assert.False(loaded.Matches(loaded with { Version = "26.5.0.0" }));
        Assert.False(loaded.Matches(loaded with { Length = 1_001 }));
        Assert.False(loaded.Matches(loaded with { PublicKeyToken = "0123456789abcdef" }));
        Assert.False(loaded.Matches(loaded with { Name = "RevitAPIUI" }));
    }

    [Theory]
    [InlineData("26.5.0.0")]
    [InlineData("26.5.10.0")]
    public void Cache_key_is_per_reviewed_version(string version)
    {
        var api = new RevitApiIdentity("RevitAPI", version, "abc", 10);
        var other = new RevitApiIdentity("RevitAPI", version == "26.5.0.0" ? "26.5.10.0" : "26.5.0.0", "abc", 10);

        Assert.NotEqual(CompilerHashes.CacheKey("return 1;", api, 2), CompilerHashes.CacheKey("return 1;", other, 2));
    }

    [Theory]
    [InlineData("26.5.0.0")]
    [InlineData("26.5.10.0")]
    public void Production_pipeline_passes_the_support_gate_but_still_rejects_a_mismatched_file(string version)
    {
        // The reference assembly is 26.4.10.0. Claiming a reviewed version for it passes the support
        // gate and must then fail the exact file-identity gate. The gate is not bypassed.
        var claimed = RevitApiIdentity.FromFile(ReferenceApi) with { Version = version };
        var read = CSharpCompilationPipeline.Compile(Make(CompilerProtocol.PolicyVersion, claimed));
        var write = CSharpCompilationPipeline.CompileGeneratedCSharpWrite(Make(CompilerProtocol.GeneratedCSharpWritePolicyVersion, claimed));

        Assert.Equal(CompilerOutcomes.IdentityRejected, read.Outcome);
        Assert.Equal(CompilerOutcomes.IdentityRejected, write.Outcome);
        Assert.Null(read.Pe);
        Assert.Null(write.Pe);
    }

    [Fact]
    public void Production_pipeline_rejects_an_unreviewed_version()
    {
        var unreviewed = RevitApiIdentity.FromFile(ReferenceApi);
        Assert.Equal("26.4.10.0", unreviewed.Version);
        Assert.Equal(CompilerOutcomes.ApiUnsupported, CSharpCompilationPipeline.Compile(Make(CompilerProtocol.PolicyVersion, unreviewed)).Outcome);
        Assert.Equal(CompilerOutcomes.ApiUnsupported, CSharpCompilationPipeline.CompileGeneratedCSharpWrite(Make(CompilerProtocol.GeneratedCSharpWritePolicyVersion, unreviewed)).Outcome);
    }

    [Theory]
    [InlineData("26.5.0.0")]
    [InlineData("26.5.10.0")]
    public void Addin_compile_service_reaches_the_compiler_for_each_reviewed_version(string version)
    {
        var directory = Path.GetDirectoryName(Stub("success"))!;
        var product = Path.Combine(directory, "BimIt.Revit.Addin.dll");
        File.WriteAllBytes(product, []);
        var compilerDir = Path.Combine(directory, "compiler");
        Directory.CreateDirectory(compilerDir);
        foreach (var file in Directory.GetFiles(directory))
        {
            File.Copy(file, Path.Combine(compilerDir, Path.GetFileName(file)), overwrite: true);
        }

        File.Move(
            Path.Combine(compilerDir, "BimIt.Revit.Compiler.ProcessStub.exe"),
            Path.Combine(compilerDir, CompilerProtocol.ExecutableFileName),
            overwrite: true);

        var api = new LoadedRevitApi(@"C:\unique\RevitAPI.dll", new RevitApiIdentity("RevitAPI", version, "abc", 10));
        var result = new CSharpQueryCompilationService().Compile("return 1;", api, product, 5_000);

        Assert.True(result.Success, result.Code);
        Assert.Equal(version, result.Api!.Version);
    }

    [Fact]
    public void Installed_revit_2026_5_10_api_compiles_read_and_write_and_keeps_the_denials()
    {
        if (!File.Exists(InstalledApi))
        {
            return; // Not a Revit workstation. CI relies on the tests above.
        }

        var identity = RevitApiIdentity.FromFile(InstalledApi);
        if (!identity.IsSupportedApiIdentity)
        {
            return;
        }

        CompilerResponse Read(string source) => CSharpCompilationPipeline.Compile(Request(source, CompilerProtocol.PolicyVersion, identity));
        CompilerResponse Write(string source) => CSharpCompilationPipeline.CompileGeneratedCSharpWrite(
            Request(source, CompilerProtocol.GeneratedCSharpWritePolicyVersion, identity));

        var read = Read("return new FilteredElementCollector(doc).OfClass(typeof(Level)).GetElementCount();");
        Assert.True(read.Outcome == CompilerOutcomes.Success, Describe(read));
        Assert.Equal(identity, read.RevitApi);

        var write = Write("var level = new FilteredElementCollector(doc).OfClass(typeof(Level)).FirstElement();\nreturn level == null ? 0 : 1;");
        Assert.True(write.Outcome == CompilerOutcomes.Success, Describe(write));

        {
            // Every reviewed identity, not only 26.5.10.0: the shorter overloads exist from Revit 2024.
            // Members added after the 26.4.10 reference that reach a network service stay denied for both policies.
            foreach (var source in new[]
                     {
                         "var name = ParameterUtils.DownloadCompanyName(doc, SpecTypeId.String.Text, \"FR\");\nreturn name;",
                         "var shared = ParameterUtils.DownloadParameter(doc, null, SpecTypeId.String.Text, \"x\");\nreturn shared == null ? 0 : 1;",
                         "return ParameterUtils.DownloadCompanyName(doc, SpecTypeId.String.Text);",
                         "return ParameterUtils.DownloadParameterOptions(SpecTypeId.String.Text, \"FR\") == null ? 0 : 1;",
                         "Func<Document, ForgeTypeId, string> f = ParameterUtils.DownloadCompanyName;\nreturn f(doc, SpecTypeId.String.Text);",
                         "Func<Document, ForgeTypeId, string, string> f = ParameterUtils.DownloadCompanyName;\nreturn f(doc, SpecTypeId.String.Text, \"FR\");",
                         "var f = (Func<ForgeTypeId, string, ParameterDownloadOptions>)ParameterUtils.DownloadParameterOptions;\nreturn f(SpecTypeId.String.Text, \"FR\") == null ? 0 : 1;",
                         "var f = new Func<Document, ParameterDownloadOptions, ForgeTypeId, string, SharedParameterElement>(ParameterUtils.DownloadParameter);\nreturn f(doc, null, SpecTypeId.String.Text, \"FR\") == null ? 0 : 1;",
                     })
            {
                var deniedRead = Read(source);
                var deniedWrite = Write(source);
                Assert.Equal(CompilerOutcomes.PolicyRejected, deniedRead.Outcome);
                Assert.Equal(CompilerOutcomes.PolicyRejected, deniedWrite.Outcome);
                Assert.Contains(deniedWrite.Diagnostics, item => item.Message.Contains("ParameterUtils.Download", StringComparison.Ordinal));
            }
        }
    }

    private static CompilerRequest Make(int policy, RevitApiIdentity identity)
    {
        return new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = policy,
            Source = "return 1;",
            RevitApiPath = ReferenceApi,
            RevitApi = identity
        };
    }

    private static string Describe(CompilerResponse response)
    {
        return response.Outcome + ": " + string.Join(" | ", response.Diagnostics.Select(item => item.Code + " " + item.Message));
    }

    private static CompilerRequest Request(string source, int policy, RevitApiIdentity identity)
    {
        return new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = policy,
            Source = source,
            RevitApiPath = InstalledApi,
            RevitApi = identity
        };
    }

    private static string Stub(string mode)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "compiler-stub");
        var destination = Path.Combine(Path.GetTempPath(), "bimit-compiler-stub", Guid.NewGuid().ToString("N"));
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        File.WriteAllText(Path.Combine(destination, "compiler-host-mode.txt"), mode);
        return Path.Combine(destination, "BimIt.Revit.Compiler.ProcessStub.exe");
    }
}
