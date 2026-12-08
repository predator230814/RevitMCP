using System.Reflection;
using System.Runtime.Loader;
using BimIt.Revit.Addin.CSharpQuery;
using Xunit;

namespace BimIt.Revit.Compiler.Tests;

/// <summary>
/// The production entry <c>Compile(source, readPolicyVersion)</c> must pass the policy as the policy.
/// Passing it as <c>timeoutMilliseconds</c> compiles policy 6 under policy 3 and gives the host 6 ms.
/// </summary>
public sealed class ReadPolicyCompilationEntryTests
{
    static ReadPolicyCompilationEntryTests()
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

    [Theory]
    [InlineData(CompilerProtocol.PolicyVersion)]
    [InlineData(CompilerProtocol.LinkedReadPolicyVersion)]
    public void Production_entry_keeps_the_requested_read_policy(int policy)
    {
        var api = LoadedRevitApi.FromCurrentProcess();
        Assert.False(api.Identity.IsSupportedApiIdentity);

        var result = new CSharpQueryCompilationService().Compile("return 1;", policy);

        Assert.Equal(policy, result.PolicyVersion);
        Assert.Equal(CompilerResultCodes.ApiUnsupported, result.Code);
        Assert.False(result.Success);
        Assert.Equal(CompilerHashes.CacheKey("return 1;", api.Identity, policy), result.CacheKey);
    }
}
