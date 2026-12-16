using BimIt.Revit.Compiler;

namespace BimIt.Revit.Addin.CSharpQuery;

internal sealed class CSharpQueryCompilation
{
    private CSharpQueryCompilation(
        bool success,
        string code,
        byte[]? pe,
        string sourceSha256,
        string cacheKey,
        RevitApiIdentity? api,
        IReadOnlyList<CompilerDiagnostic> diagnostics,
        string? compileOutcome,
        int policyVersion)
    {
        PolicyVersion = policyVersion;
        Success = success;
        Code = code;
        Pe = pe;
        SourceSha256 = sourceSha256;
        CacheKey = cacheKey;
        Api = api;
        Diagnostics = diagnostics;
        CompileOutcome = compileOutcome;
    }

    /// <summary>The CAP-0020 read policy (3 or 6) or the write policy this compilation was requested under.</summary>
    public int PolicyVersion { get; }

    public bool Success { get; }

    public string Code { get; }

    public byte[]? Pe { get; }

    public string SourceSha256 { get; }

    public string CacheKey { get; }

    public RevitApiIdentity? Api { get; }

    public IReadOnlyList<CompilerDiagnostic> Diagnostics { get; }

    public string? CompileOutcome { get; }

    public static CSharpQueryCompilation Failed(string code, string source, RevitApiIdentity? api, int policyVersion = CompilerProtocol.PolicyVersion)
    {
        var text = source ?? "";
        var identity = api ?? new RevitApiIdentity("", "", "", 0);
        return new CSharpQueryCompilation(
            false,
            code,
            null,
            text.Length == 0 ? "" : CompilerHashes.SourceSha256(text),
            text.Length == 0 ? "" : CompilerHashes.CacheKey(text, identity, policyVersion),
            api,
            [],
            null,
            policyVersion);
    }

    public static CSharpQueryCompilation From(CompilerCallResult result, int policyVersion = CompilerProtocol.PolicyVersion)
    {
        var response = result.Response;
        return new CSharpQueryCompilation(
            result.Accepted && response?.Outcome == CompilerOutcomes.Success,
            result.Code,
            result.Accepted && response?.Outcome == CompilerOutcomes.Success ? response.Pe : null,
            response?.SourceSha256 ?? "",
            response?.CacheKey ?? "",
            response?.RevitApi,
            response?.Diagnostics ?? [],
            string.IsNullOrWhiteSpace(response?.Outcome) ? null : response.Outcome,
            policyVersion);
    }
}

internal sealed class LoadedRevitApi
{
    public LoadedRevitApi(string path, RevitApiIdentity identity)
    {
        Path = path;
        Identity = identity;
    }

    public string Path { get; }

    public RevitApiIdentity Identity { get; }

    public static LoadedRevitApi FromCurrentProcess()
    {
        var assembly = typeof(Autodesk.Revit.DB.Document).Assembly;
        var location = assembly.Location;
        if (string.IsNullOrWhiteSpace(location))
        {
            throw new InvalidOperationException("The loaded Revit API assembly has no location.");
        }

        return new LoadedRevitApi(location, RevitApiIdentity.FromFile(location));
    }
}

internal sealed class CSharpQueryCompilationService : ICSharpQueryCompiler
{
    public CSharpQueryCompilation Compile(string source)
    {
        return Compile(source, CompilerProtocol.PolicyVersion);
    }

    /// <summary>Compile under read policy 3 or 6 (ADR-0032). Any other number fails closed.</summary>
    public CSharpQueryCompilation Compile(string source, int readPolicyVersion)
    {
        return Compile(
            source,
            LoadedRevitApi.FromCurrentProcess(),
            typeof(CSharpQueryCompilationService).Assembly.Location,
            timeoutMilliseconds: CompilerProtocol.TimeoutMilliseconds,
            readPolicyVersion: readPolicyVersion);
    }

    public CSharpQueryCompilation Compile(string source, LoadedRevitApi api, string productAssemblyLocation)
    {
        return Compile(source, api, productAssemblyLocation, CompilerProtocol.TimeoutMilliseconds);
    }

    internal CSharpQueryCompilation Compile(string source, LoadedRevitApi api, string productAssemblyLocation, int timeoutMilliseconds)
    {
        return Compile(source, api, productAssemblyLocation, timeoutMilliseconds, CompilerProtocol.PolicyVersion);
    }

    internal CSharpQueryCompilation Compile(string source, LoadedRevitApi api, string productAssemblyLocation, int timeoutMilliseconds, int readPolicyVersion)
    {
        ArgumentNullException.ThrowIfNull(api);
        if (!CompilerProtocol.IsReadPolicy(readPolicyVersion)
            || string.IsNullOrWhiteSpace(source)
            || source.Length > CompilerProtocol.MaxReadSourceCharacters)
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.InvalidSource, source ?? "", api.Identity, readPolicyVersion);
        }

        if (!api.Identity.IsSupportedApiIdentity)
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.ApiUnsupported, source, api.Identity, readPolicyVersion);
        }

        if (!CompilerHostLocation.TryResolve(productAssemblyLocation, out var executable))
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.CompilerFailed, source, api.Identity, readPolicyVersion);
        }

        var request = new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = readPolicyVersion,
            Source = source,
            RevitApiPath = api.Path,
            RevitApi = api.Identity
        };
        var result = CompilerHostClient.Run(executable, request, timeoutMilliseconds);
        return CSharpQueryCompilation.From(result, readPolicyVersion);
    }

    public CSharpQueryCompilation CompileGeneratedCSharpWrite(string source)
    {
        return CompileGeneratedCSharpWrite(source, LoadedRevitApi.FromCurrentProcess(), typeof(CSharpQueryCompilationService).Assembly.Location);
    }

    internal CSharpQueryCompilation CompileGeneratedCSharpWrite(string source, LoadedRevitApi api, string productAssemblyLocation)
    {
        ArgumentNullException.ThrowIfNull(api);
        const int policy = CompilerProtocol.GeneratedCSharpWritePolicyVersion;
        if (string.IsNullOrWhiteSpace(source) || source.Length > CompilerProtocol.MaxGeneratedWriteSourceCharacters)
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.InvalidSource, source ?? "", api.Identity, policy);
        }

        if (!api.Identity.IsSupportedApiIdentity)
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.ApiUnsupported, source, api.Identity, policy);
        }

        if (!CompilerHostLocation.TryResolve(productAssemblyLocation, out var executable))
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.CompilerFailed, source, api.Identity, policy);
        }

        var request = new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = policy,
            Source = source,
            RevitApiPath = api.Path,
            RevitApi = api.Identity
        };
        var result = CompilerHostClient.Run(executable, request, CompilerProtocol.TimeoutMilliseconds);
        return CSharpQueryCompilation.From(result, policy);
    }

    /// <summary>Compile working-set read policy 8 only. Policy 3 and 6 stay on <see cref="Compile(string, int)"/>.</summary>
    public CSharpQueryCompilation CompileWorkingSet(string source)
    {
        return CompileWorkingSet(source, LoadedRevitApi.FromCurrentProcess(), typeof(CSharpQueryCompilationService).Assembly.Location);
    }

    internal CSharpQueryCompilation CompileWorkingSet(string source, LoadedRevitApi api, string productAssemblyLocation)
    {
        ArgumentNullException.ThrowIfNull(api);
        const int policy = CompilerProtocol.WorkingSetReadPolicyVersion;
        if (string.IsNullOrWhiteSpace(source) || source.Length > CompilerProtocol.MaxReadSourceCharacters)
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.InvalidSource, source ?? "", api.Identity, policy);
        }

        if (!api.Identity.IsSupportedApiIdentity)
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.ApiUnsupported, source, api.Identity, policy);
        }

        if (!CompilerHostLocation.TryResolve(productAssemblyLocation, out var executable))
        {
            return CSharpQueryCompilation.Failed(CompilerResultCodes.CompilerFailed, source, api.Identity, policy);
        }

        var request = new CompilerRequest
        {
            ContractVersion = CompilerProtocol.ContractVersion,
            PolicyVersion = policy,
            Source = source,
            RevitApiPath = api.Path,
            RevitApi = api.Identity
        };
        var result = CompilerHostClient.Run(executable, request, CompilerProtocol.TimeoutMilliseconds);
        return CSharpQueryCompilation.From(result, policy);
    }
}
