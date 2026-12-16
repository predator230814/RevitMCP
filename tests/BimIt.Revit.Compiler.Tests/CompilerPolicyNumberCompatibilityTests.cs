using System.Reflection;
using BimIt.Revit.CompilerHost;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Compiler.Tests;

/// <summary>
/// The CompilerHost dispatches on the policy number alone. READ is 3, WRITE is 4, and 1 (historical write) and
/// 2 (historical read) are reserved. A historical request, or a peer built with the old numbers, fails closed.
/// </summary>
public sealed class CompilerPolicyNumberCompatibilityTests
{
    private static readonly string ReferenceApi = Path.Combine(AppContext.BaseDirectory, "revit-ref", "RevitAPI.dll");

    [Fact]
    public void Current_numbers_are_read_3_and_6_and_write_5_and_historical_1_2_and_4_are_reserved()
    {
        Assert.Equal(3, CompilerProtocol.PolicyVersion);
        Assert.Equal(6, CompilerProtocol.LinkedReadPolicyVersion);
        Assert.DoesNotContain(CompilerProtocol.LinkedReadPolicyVersion, CompilerProtocol.ReservedPolicyVersions);
        Assert.True(CompilerProtocol.IsReadPolicy(3));
        Assert.True(CompilerProtocol.IsReadPolicy(6));
        Assert.False(CompilerProtocol.IsReadPolicy(5));
        Assert.False(CompilerProtocol.IsReadPolicy(7));
        Assert.False(CompilerProtocol.IsReadPolicy(CompilerProtocol.WorkingSetReadPolicyVersion));
        Assert.True(CompilerProtocol.IsWorkingSetPolicy(CompilerProtocol.WorkingSetReadPolicyVersion));
        Assert.False(CompilerProtocol.IsWorkingSetPolicy(CompilerProtocol.LinkedReadPolicyVersion));
        Assert.Equal(8, CompilerProtocol.WorkingSetReadPolicyVersion);
        Assert.Equal(6, BridgeProtocol.ReadPolicyFor(34));
        Assert.Equal(6, BridgeProtocol.ReadPolicyFor(33));
        Assert.Equal(6, BridgeProtocol.ReadPolicyFor(32));
        Assert.Equal(3, BridgeProtocol.ReadPolicyFor(31));
        Assert.Equal(7, CompilerProtocol.GeneratedCSharpWritePolicyVersion);
        Assert.Equal(5, CompilerProtocol.HistoricalWritePolicyVersion5);
        Assert.Equal(new[] { 1, 2, 4, 5 }, CompilerProtocol.ReservedPolicyVersions.ToArray());
        Assert.Equal(4, CompilerProtocol.HistoricalWritePolicyVersion4);
        Assert.Equal(1, CompilerProtocol.HistoricalWritePolicyVersion1);
        Assert.Equal(2, CompilerProtocol.HistoricalReadPolicyVersion2);
        Assert.DoesNotContain(CompilerProtocol.PolicyVersion, CompilerProtocol.ReservedPolicyVersions);
        Assert.DoesNotContain(CompilerProtocol.GeneratedCSharpWritePolicyVersion, CompilerProtocol.ReservedPolicyVersions);
        Assert.NotEqual(CompilerProtocol.PolicyVersion, CompilerProtocol.GeneratedCSharpWritePolicyVersion);
        Assert.Equal(
            8,
            new[] { 1, 2, 4, 5, CompilerProtocol.PolicyVersion, CompilerProtocol.GeneratedCSharpWritePolicyVersion, CompilerProtocol.LinkedReadPolicyVersion, CompilerProtocol.WorkingSetReadPolicyVersion }.Distinct().Count());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(5)]
    public void Pipeline_rejects_historical_policy_numbers_in_every_mode(int historical)
    {
        var read = CSharpCompilationPipeline.CompileForTestManifest(Request(historical));
        var write = CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(Request(historical));
        var linked = CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request(historical));
        var workingSet = CSharpCompilationPipeline.CompileWorkingSetForTestManifest(Request(historical));
        Assert.Equal(CompilerOutcomes.InvalidRequest, linked.Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, workingSet.Outcome);
        Assert.Null(linked.Pe);

        Assert.Equal(CompilerOutcomes.InvalidRequest, read.Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, write.Outcome);
        Assert.Null(read.Pe);
        Assert.Null(write.Pe);
    }

    [Fact]
    public void Pipeline_rejects_the_other_modes_current_number()
    {
        var readWithWriteNumber = CSharpCompilationPipeline.CompileForTestManifest(Request(CompilerProtocol.GeneratedCSharpWritePolicyVersion));
        var writeWithReadNumber = CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(Request(CompilerProtocol.PolicyVersion));

        Assert.Equal(CompilerOutcomes.InvalidRequest, readWithWriteNumber.Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, writeWithReadNumber.Outcome);
        Assert.Null(readWithWriteNumber.Pe);
        Assert.Null(writeWithReadNumber.Pe);
    }

    [Fact]
    public void Each_current_mode_still_compiles_under_its_own_number()
    {
        Assert.Equal(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileForTestManifest(Request(CompilerProtocol.PolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileGeneratedCSharpWriteForTestManifest(Request(CompilerProtocol.GeneratedCSharpWritePolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request(CompilerProtocol.LinkedReadPolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileWorkingSetForTestManifest(Request(CompilerProtocol.WorkingSetReadPolicyVersion)).Outcome);
        Assert.Equal(CompilerOutcomes.InvalidRequest, CSharpCompilationPipeline.CompileForTestManifest(Request(CompilerProtocol.WorkingSetReadPolicyVersion)).Outcome);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(5)]
    public void Production_compiler_executable_never_returns_a_compile_for_a_historical_number(int historical)
    {
        var configuration = typeof(CompilerPolicyNumberCompatibilityTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";
        var exe = Path.Combine(RepoRoot(), "src", "BimIt.Revit.CompilerHost", "bin", configuration, "net8.0", CompilerProtocol.ExecutableFileName);

        var result = CompilerHostClient.Run(exe, Request(historical), 15_000);

        Assert.Null(result.Response?.Pe);
        Assert.False(result.Accepted && result.Response?.Outcome == CompilerOutcomes.Success);
    }

    [Theory]
    [InlineData("historical-read-policy")]
    [InlineData("historical-write-policy")]
    [InlineData("historical-write4-policy")]
    public void Addin_rejects_a_compiler_host_that_answers_with_a_historical_policy(string stubMode)
    {
        foreach (var policy in new[] { CompilerProtocol.PolicyVersion, CompilerProtocol.GeneratedCSharpWritePolicyVersion })
        {
            var result = CompilerHostClient.Run(Stub(stubMode), Request(policy), 5_000);

            Assert.False(result.Accepted);
            Assert.Null(result.Response?.Pe);
            Assert.Equal("compiler response metadata does not match the request", result.Message);
        }
    }

    [Fact]
    public void Cache_keys_never_collide_across_historical_and_current_numbers()
    {
        var api = new RevitApiIdentity("RevitAPI", "26.5.10.0", "abc", 10);
        var keys = new[]
        {
            CompilerProtocol.HistoricalWritePolicyVersion1,
            CompilerProtocol.HistoricalReadPolicyVersion2,
            CompilerProtocol.HistoricalWritePolicyVersion4,
            CompilerProtocol.HistoricalWritePolicyVersion5,
            CompilerProtocol.PolicyVersion,
            CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            CompilerProtocol.LinkedReadPolicyVersion,
            CompilerProtocol.WorkingSetReadPolicyVersion
        }.Select(policy => CompilerHashes.CacheKey("return 1;", api, policy)).ToArray();

        Assert.Equal(8, keys.Distinct().Count());
    }

    [Fact]
    public void Compiler_host_dispatches_write_and_linked_read_only_on_their_current_numbers()
    {
        var program = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.CompilerHost", "Program.cs"));

        Assert.Contains("CompilerProtocol.GeneratedCSharpWritePolicyVersion => CSharpCompilationPipeline.CompileGeneratedCSharpWrite(request)", program, StringComparison.Ordinal);
        Assert.Contains("CompilerProtocol.LinkedReadPolicyVersion => CSharpCompilationPipeline.CompileLinkedRead(request)", program, StringComparison.Ordinal);
        Assert.Contains("CompilerProtocol.WorkingSetReadPolicyVersion => CSharpCompilationPipeline.CompileWorkingSet(request)", program, StringComparison.Ordinal);
        Assert.DoesNotContain("HistoricalReadPolicyVersion2", program, StringComparison.Ordinal);
        Assert.DoesNotContain("HistoricalWritePolicyVersion1", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Policy_8_accepts_capture_parameters_and_policies_3_6_and_7_do_not()
    {
        var captured = Request(CompilerProtocol.WorkingSetReadPolicyVersion, "return capturedHost.Count + capturedLinked.Count;");
        Assert.Equal(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileWorkingSetForTestManifest(captured).Outcome);

        var read = Request(CompilerProtocol.PolicyVersion, "captureMembers(null, null); return 1;");
        var linked = Request(CompilerProtocol.LinkedReadPolicyVersion, "captureMembers(null, null); return 1;");
        Assert.NotEqual(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileForTestManifest(read).Outcome);
        Assert.NotEqual(CompilerOutcomes.Success, CSharpCompilationPipeline.CompileLinkedReadForTestManifest(linked).Outcome);

        Assert.DoesNotContain("captureMembers", CSharpCompilationPipeline.WrapForTests("return 1;", generatedCSharpWrite: true), StringComparison.Ordinal);
        Assert.DoesNotContain("captureMembers", CSharpCompilationPipeline.WrapForTests("return 1;", generatedCSharpWrite: false), StringComparison.Ordinal);
        Assert.DoesNotContain("captureMembers", CSharpCompilationPipeline.WrapLinkedReadForTests("return 1;"), StringComparison.Ordinal);
        Assert.Contains("captureMembers", CSharpCompilationPipeline.WrapWorkingSetForTests("return 1;"), StringComparison.Ordinal);
        Assert.Contains("capturedHost", CSharpCompilationPipeline.WrapWorkingSetForTests("return 1;"), StringComparison.Ordinal);
        Assert.Contains("capturedLinked", CSharpCompilationPipeline.WrapWorkingSetForTests("return 1;"), StringComparison.Ordinal);
    }

    private static CompilerRequest Request(int policy, string source = "return 1;")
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
