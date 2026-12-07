using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Autodesk.Revit.DB;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.CompilerHost;
using Xunit;

namespace BimIt.Revit.Compiler.Tests;

/// <summary>
/// ADR-0032: a policy 6 assembly compiled by the CompilerHost pipeline runs through the Addin kernel with the trusted
/// <c>linkedElementRef</c> delegate, and the kernel keeps the three entry shapes apart.
/// </summary>
public sealed class LinkedReadExecutionTests
{
    private static readonly string ReferenceApi = Path.Combine(AppContext.BaseDirectory, "revit-ref", "RevitAPI.dll");

    private static int _resolver;

    static LinkedReadExecutionTests()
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
    public void A_compiled_policy_6_source_receives_the_trusted_linked_delegate_and_the_host_delegate()
    {
        var response = CompileLinked(
            "var instance = (RevitLinkInstance)null;\n"
            + "return new { host = elementRef(null), linked = linkedElementRef(instance, null) };");
        Assert.Equal(CompilerOutcomes.Success, response.Outcome);
        Assert.Equal(CompilerProtocol.LinkedReadPolicyVersion, response.PolicyVersion);

        var evidence = Run(response.Pe!, (instance, element) => "le1.0123456789ab.wall-1");

        Assert.True(evidence.Result.Success, evidence.Result.Code);
        Assert.Equal("{\"host\":\"host-ref\",\"linked\":\"le1.0123456789ab.wall-1\"}", evidence.Result.ResultJson);
    }

    [Fact]
    public void The_linked_delegate_sees_the_exact_instance_and_element_the_source_passed()
    {
        var seen = new List<(object? Instance, object? Element)>();
        var response = CompileLinked("return linkedElementRef(null, null);");
        Assert.Equal(CompilerOutcomes.Success, response.Outcome);

        var evidence = Run(response.Pe!, (instance, element) =>
        {
            seen.Add((instance, element));
            return "linked-element-ref-unavailable";
        });

        Assert.True(evidence.Result.Success, evidence.Result.Code);
        Assert.Equal("\"linked-element-ref-unavailable\"", evidence.Result.ResultJson);
        Assert.Equal([(null, null)], seen);
    }

    [Fact]
    public void The_kernel_keeps_read_3_read_6_and_write_5_entry_shapes_apart()
    {
        var linked = CompileLinked("return 1;");
        var read = CSharpCompilationPipeline.CompileForTestManifest(Request("return 1;", CompilerProtocol.PolicyVersion));
        Assert.Equal(CompilerOutcomes.Success, linked.Outcome);
        Assert.Equal(CompilerOutcomes.Success, read.Outcome);

        Assert.True(Run(linked.Pe!, (_, _) => "x").Result.Success);
        Assert.True(CSharpQueryExecutionKernel.Execute(read.Pe!, null, _ => "host-ref", CSharpQueryLimits.LoopCharges).Result.Success);

        // A policy 3 assembly never runs as policy 6, and a policy 6 assembly never runs as policy 3.
        Assert.False(Run(read.Pe!, (_, _) => "x").Result.Success);
        Assert.False(CSharpQueryExecutionKernel.Execute(linked.Pe!, null, _ => "host-ref", CSharpQueryLimits.LoopCharges).Result.Success);
    }

    [Fact]
    public void A_policy_6_loop_is_charged_against_the_read_budget()
    {
        var response = CompileLinked("var n = 0;\nfor (var i = 0; i < 1000000; i++) { n++; }\nreturn n;");
        Assert.Equal(CompilerOutcomes.Success, response.Outcome);

        var evidence = Run(response.Pe!, (_, _) => "x");

        Assert.False(evidence.Result.Success);
        Assert.Equal(CSharpQueryCodes.BudgetExceeded, evidence.Result.Code);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CSharpQueryExecutionEvidence Run(byte[] assembly, Func<RevitLinkInstance, Element, string> linked)
    {
        return CSharpQueryExecutionKernel.ExecuteLinkedRead(assembly, null, _ => "host-ref", linked, CSharpQueryLimits.LoopCharges);
    }

    private static CompilerResponse CompileLinked(string source)
    {
        return CSharpCompilationPipeline.CompileLinkedReadForTestManifest(Request(source, CompilerProtocol.LinkedReadPolicyVersion));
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
