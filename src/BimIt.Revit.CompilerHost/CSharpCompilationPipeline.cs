using System.Text;
using BimIt.Revit.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace BimIt.Revit.CompilerHost;

public static class CSharpCompilationPipeline
{
    public static CompilerResponse Compile(CompilerRequest request)
    {
        return CompileCore(request, testManifest: false);
    }

    internal static CompilerResponse CompileForTestManifest(CompilerRequest request)
    {
        return CompileCore(request, testManifest: true);
    }

    public static CompilerResponse CompileGeneratedCSharpWrite(CompilerRequest request)
    {
        return CompileCore(request, testManifest: false, generatedCSharpWrite: true);
    }

    internal static CompilerResponse CompileGeneratedCSharpWriteForTestManifest(CompilerRequest request)
    {
        return CompileCore(request, testManifest: true, generatedCSharpWrite: true);
    }

    /// <summary>CAP-0020 read policy 6 (ADR-0032): the policy 3 rules with the trusted <c>linkedElementRef</c> entry parameter.</summary>
    public static CompilerResponse CompileLinkedRead(CompilerRequest request)
    {
        return CompileCore(request, testManifest: false, generatedCSharpWrite: false, linkedRead: true);
    }

    internal static CompilerResponse CompileLinkedReadForTestManifest(CompilerRequest request)
    {
        return CompileCore(request, testManifest: true, generatedCSharpWrite: false, linkedRead: true);
    }

    /// <summary>Working-set read policy 8 (ADR-0038). Not a CAP-0020 policy and not compiled by <see cref="Compile"/>.</summary>
    public static CompilerResponse CompileWorkingSet(CompilerRequest request)
    {
        return CompileCore(request, testManifest: false, generatedCSharpWrite: false, linkedRead: false, workingSet: true);
    }

    internal static CompilerResponse CompileWorkingSetForTestManifest(CompilerRequest request)
    {
        return CompileCore(request, testManifest: true, generatedCSharpWrite: false, linkedRead: false, workingSet: true);
    }

    internal static string WrapWorkingSetForTests(string source)
    {
        return Wrap(source, generatedCSharpWrite: false, linkedRead: false, workingSet: true);
    }

    internal static string InstrumentForTests(string source)
    {
        var tree = LoopChargeRewriter.Rewrite(Parse(Wrap(source, generatedCSharpWrite: false)));
        return tree.ToString();
    }

    internal static string WrapForTests(string source, bool generatedCSharpWrite)
    {
        return Wrap(source, generatedCSharpWrite);
    }

    internal static string WrapLinkedReadForTests(string source)
    {
        return Wrap(source, generatedCSharpWrite: false, linkedRead: true);
    }

    [ThreadStatic]
    private static int _responsePolicyVersion;

    private static CompilerResponse CompileCore(
        CompilerRequest request,
        bool testManifest,
        bool generatedCSharpWrite = false,
        bool linkedRead = false,
        bool workingSet = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        var identity = request.RevitApi;
        var policyVersion = generatedCSharpWrite
            ? CompilerProtocol.GeneratedCSharpWritePolicyVersion
            : workingSet
                ? CompilerProtocol.WorkingSetReadPolicyVersion
                : linkedRead ? CompilerProtocol.LinkedReadPolicyVersion : CompilerProtocol.PolicyVersion;
        var previousPolicy = _responsePolicyVersion;
        _responsePolicyVersion = policyVersion;
        try
        {
            return CompileCore(request, testManifest, generatedCSharpWrite, linkedRead, workingSet, policyVersion);
        }
        finally
        {
            _responsePolicyVersion = previousPolicy;
        }
    }

    private static CompilerResponse CompileCore(
        CompilerRequest request,
        bool testManifest,
        bool generatedCSharpWrite,
        bool linkedRead,
        bool workingSet,
        int policyVersion)
    {
        var identity = request.RevitApi;
        var hash = CompilerHashes.SourceSha256(request.Source ?? "");
        var cacheKey = CompilerHashes.CacheKey(request.Source ?? "", identity, policyVersion);
        if (request.ContractVersion != CompilerProtocol.ContractVersion
            || request.PolicyVersion != policyVersion)
        {
            return Reject(CompilerOutcomes.InvalidRequest, CompilerResultCodes.InvalidSource, hash, cacheKey, identity, "compiler contract is not supported");
        }

        var maxSource = generatedCSharpWrite
            ? CompilerProtocol.MaxGeneratedWriteSourceCharacters
            : CompilerProtocol.MaxReadSourceCharacters;
        if (string.IsNullOrWhiteSpace(request.Source) || request.Source.Length > maxSource)
        {
            return Reject(CompilerOutcomes.InvalidRequest, CompilerResultCodes.InvalidSource, hash, cacheKey, identity, "source is outside the size bound");
        }

        if (!testManifest && !identity.IsSupportedApiIdentity)
        {
            return Reject(CompilerOutcomes.ApiUnsupported, CompilerResultCodes.ApiUnsupported, hash, cacheKey, identity, "loaded Revit API identity is not supported");
        }

        if (!identity.Name.Equals(CompilerProtocol.SupportedApiName, StringComparison.Ordinal))
        {
            return Reject(CompilerOutcomes.ApiUnsupported, CompilerResultCodes.ApiUnsupported, hash, cacheKey, identity, "loaded Revit API identity is not supported");
        }

        RevitApiIdentity fileIdentity;
        try
        {
            fileIdentity = RevitApiIdentity.FromFile(request.RevitApiPath);
        }
        catch (Exception)
        {
            return Reject(CompilerOutcomes.IdentityRejected, CompilerResultCodes.CompilerFailed, hash, cacheKey, identity, "Revit API identity was rejected");
        }

        if (!fileIdentity.Matches(identity))
        {
            return Reject(CompilerOutcomes.IdentityRejected, CompilerResultCodes.CompilerFailed, hash, cacheKey, identity, "Revit API identity was rejected");
        }

        if (SourceRejected(request.Source, out var envelope))
        {
            return Reject(CompilerOutcomes.InvalidRequest, CompilerResultCodes.InvalidSource, hash, cacheKey, identity, envelope);
        }

        SyntaxTree tree;
        CSharpCompilation compilation;
        try
        {
            tree = LoopChargeRewriter.Rewrite(Parse(Wrap(request.Source, generatedCSharpWrite, linkedRead, workingSet)));
            if (!HasClosedShape(tree))
            {
                return Reject(CompilerOutcomes.InvalidRequest, CompilerResultCodes.InvalidSource, hash, cacheKey, identity, "source is not a method body");
            }

            var references = CompilationReferences.Create(request.RevitApiPath);
            compilation = CSharpCompilation.Create(
                "BimIt.Revit.GeneratedQuery",
                [tree],
                references,
                new CSharpCompilationOptions(
                    OutputKind.DynamicallyLinkedLibrary,
                    optimizationLevel: OptimizationLevel.Release,
                    deterministic: true,
                    allowUnsafe: false,
                    nullableContextOptions: NullableContextOptions.Disable));
        }
        catch (ReferencePackUnavailableException)
        {
            return Reject(CompilerOutcomes.CompileFailed, CompilerResultCodes.CompileFailed, hash, cacheKey, identity, "packaged reference assemblies are unavailable");
        }
        catch (Exception)
        {
            return Reject(CompilerOutcomes.CompileFailed, CompilerResultCodes.CompileFailed, hash, cacheKey, identity, "compilation failed");
        }

        var policy = generatedCSharpWrite
            ? QueryPolicyAnalyzer.AnalyzeGeneratedCSharpWrite(compilation, tree)
            : QueryPolicyAnalyzer.Analyze(compilation, tree);
        var errors = CompilerDiagnosticList.FromCompiler(compilation.GetDiagnostics());
        if (policy.Count > 0 || errors.Count > 0)
        {
            return Failed(
                policy.Count > 0 ? CompilerOutcomes.PolicyRejected : CompilerOutcomes.CompileFailed,
                hash,
                cacheKey,
                identity,
                CompilerDiagnosticList.Merge(policy, errors));
        }

        using var pe = new MemoryStream();
        var emitted = compilation.Emit(pe);
        if (!emitted.Success)
        {
            return Failed(
                CompilerOutcomes.CompileFailed,
                hash,
                cacheKey,
                identity,
                CompilerDiagnosticList.Merge(CompilerDiagnosticList.FromCompiler(emitted.Diagnostics)));
        }

        return new CompilerResponse
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            Outcome = CompilerOutcomes.Success,
            PolicyVersion = policyVersion,
            SourceSha256 = hash,
            CacheKey = cacheKey,
            RevitApi = identity,
            Diagnostics = [],
            Pe = pe.ToArray()
        };
    }

    private static bool SourceRejected(string source, out string message)
    {
        if (source.Contains(CompilerProtocol.ReservedPrefix, StringComparison.Ordinal))
        {
            message = "a reserved compiler identifier is outside the read-only query policy";
            return true;
        }

        foreach (var raw in source.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('#'))
            {
                message = "preprocessor directives are outside the read-only query policy";
                return true;
            }

            if (line.StartsWith("using ", StringComparison.Ordinal)
                && line.EndsWith(';')
                && !line.StartsWith("using var ", StringComparison.Ordinal)
                && !line.Contains('('))
            {
                message = "using directives are outside the read-only query policy";
                return true;
            }
        }

        message = "";
        return false;
    }

    private static bool HasClosedShape(SyntaxTree tree)
    {
        var types = tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>().ToList();
        if (types.Count != 1 || types[0].Identifier.ValueText != CompilerProtocol.GeneratedTypeName)
        {
            return false;
        }

        var methods = types[0].Members.OfType<MethodDeclarationSyntax>().ToList();
        return methods.Count == 1 && methods[0].Identifier.ValueText == CompilerProtocol.GeneratedMethodName;
    }

    private static SyntaxTree Parse(string source)
    {
        return CSharpSyntaxTree.ParseText(
            source,
            new CSharpParseOptions(LanguageVersion.Latest),
            path: "wrapper.cs",
            encoding: Encoding.UTF8);
    }

    /// <summary>
    /// CAP-0020 read keeps <c>(Document doc, Func&lt;Element, string&gt; elementRef, Action charge)</c>.
    /// Generated write (policy 7) adds the trusted execution context between elementRef and charge:
    /// <c>IReadOnlyList&lt;Element&gt; selectedElements</c>, <c>View activeView</c> and
    /// <c>IReadOnlyList&lt;(RevitLinkInstance LinkInstance, Element Element)&gt; linkedSelection</c>.
    /// Read policy 6 (ADR-0032) adds <c>Func&lt;RevitLinkInstance, Element, string&gt; linkedElementRef</c> in the same place.
    /// Policy 8 (ADR-0038) adds that parameter plus the captured lists and <c>captureMembers</c>.
    /// </summary>
    private static string Wrap(string source, bool generatedCSharpWrite, bool linkedRead = false, bool workingSet = false)
    {
        var builder = new StringBuilder();
        builder.AppendLine("using System;");
        builder.AppendLine("using System.Collections.Generic;");
        builder.AppendLine("using System.Linq;");
        builder.AppendLine("using Autodesk.Revit.DB;");
        builder.AppendLine();
        builder.Append("namespace ").AppendLine(CompilerProtocol.GeneratedNamespace);
        builder.AppendLine("{");
        builder.Append("    public static class ").AppendLine(CompilerProtocol.GeneratedTypeName);
        builder.AppendLine("    {");
        builder.Append("        public static object ").Append(CompilerProtocol.GeneratedMethodName).Append("(Document doc, System.Func<Element, string> elementRef, ");
        if (generatedCSharpWrite)
        {
            builder.Append("System.Collections.Generic.IReadOnlyList<Element> ").Append(CompilerProtocol.SelectedElementsIdentifier).Append(", ");
            builder.Append("View ").Append(CompilerProtocol.ActiveViewIdentifier).Append(", ");
            builder.Append("System.Collections.Generic.IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> ")
                .Append(CompilerProtocol.LinkedSelectionIdentifier).Append(", ");
        }

        if (linkedRead)
        {
            builder.Append("System.Func<RevitLinkInstance, Element, string> ").Append(CompilerProtocol.LinkedElementRefIdentifier).Append(", ");
        }

        if (workingSet)
        {
            builder.Append("System.Func<RevitLinkInstance, Element, string> ").Append(CompilerProtocol.LinkedElementRefIdentifier).Append(", ");
            builder.Append("System.Collections.Generic.IReadOnlyList<Element> ").Append(CompilerProtocol.CapturedHostIdentifier).Append(", ");
            builder.Append("System.Collections.Generic.IReadOnlyList<(RevitLinkInstance LinkInstance, Element Element)> ")
                .Append(CompilerProtocol.CapturedLinkedIdentifier).Append(", ");
            builder.Append("System.Action<System.Collections.Generic.IEnumerable<Element>, System.Collections.Generic.IEnumerable<(RevitLinkInstance, Element)>> ")
                .Append(CompilerProtocol.CaptureMembersIdentifier).Append(", ");
        }

        builder.Append("System.Action ").Append(CompilerProtocol.ChargeIdentifier).AppendLine(")");
        builder.AppendLine("        {");
        builder.Append("#line 1 \"").Append(CompilerProtocol.QueryPath).AppendLine("\"");
        builder.AppendLine(source);
        builder.AppendLine("#line default");
        builder.AppendLine("#line hidden");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static CompilerResponse Reject(
        string outcome,
        string code,
        string hash,
        string cacheKey,
        RevitApiIdentity identity,
        string message)
    {
        return Failed(outcome, hash, cacheKey, identity, [CompilerDiagnostic.Create(code, 1, 1, message)]);
    }

    private static CompilerResponse Failed(
        string outcome,
        string hash,
        string cacheKey,
        RevitApiIdentity identity,
        IReadOnlyList<CompilerDiagnostic> diagnostics)
    {
        return new CompilerResponse
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            Outcome = outcome,
            PolicyVersion = _responsePolicyVersion == 0 ? CompilerProtocol.PolicyVersion : _responsePolicyVersion,
            SourceSha256 = hash,
            CacheKey = cacheKey,
            RevitApi = identity,
            Diagnostics = diagnostics,
            Pe = null
        };
    }
}
