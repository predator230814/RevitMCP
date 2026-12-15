using BimIt.Revit.Contracts;

namespace BimIt.Revit.Compiler;

public static class CompilerProtocol
{
    public const int ContractVersion = 1;

    /// <summary>
    /// CAP-0020 read policy. Version 3 (2026-12-03, PR #144) adds the ParameterUtils Download* denials and the reviewed
    /// RevitAPI identity set. Version 2 was the policy through protocol 27 and 28.
    /// </summary>
    public const int PolicyVersion = 3;

    /// <summary>
    /// CAP-0020 read policy 6 (ADR-0032, BRIDGE-0028, protocol 32). Every policy 3 rule, plus the trusted entry parameter
    /// <see cref="LinkedElementRefIdentifier"/>: <c>doc, elementRef, linkedElementRef, charge</c>. Policy 3 stays the
    /// read policy of connections negotiated at protocol 29 to 31. The CompilerHost dispatches on the number alone.
    /// </summary>
    public const int LinkedReadPolicyVersion = 6;

    /// <summary>
    /// Working-set capture policy (ADR-0038). The CompilerHost dispatches on this number alone. It is not a CAP-0020
    /// policy: <see cref="IsReadPolicy"/> stays false, so <c>revit_run_csharp_query</c> does not compile it.
    /// </summary>
    public const int WorkingSetReadPolicyVersion = 8;

    /// <summary>Injected read input (policy 6): <c>Func&lt;RevitLinkInstance, Element, string&gt;</c> that issues an ADR-0032 linked reference.</summary>
    public const string LinkedElementRefIdentifier = "linkedElementRef";

    /// <summary>Policy 8 entry: host elements resolved from a bound working set. Empty when the call has no source set.</summary>
    public const string CapturedHostIdentifier = "capturedHost";

    /// <summary>Policy 8 entry: linked pairs resolved from a bound working set. Empty when the call has no source set.</summary>
    public const string CapturedLinkedIdentifier = "capturedLinked";

    /// <summary>Policy 8 entry: the trusted staging delegate. A second call in the same invocation fails the capture.</summary>
    public const string CaptureMembersIdentifier = "captureMembers";

    /// <summary>True for the two CAP-0020 read policy numbers that current binaries compile. Policy 8 is not one of them.</summary>
    public static bool IsReadPolicy(int policyVersion)
    {
        return policyVersion is PolicyVersion or LinkedReadPolicyVersion;
    }

    /// <summary>True only for working-set read policy 8.</summary>
    public static bool IsWorkingSetPolicy(int policyVersion)
    {
        return policyVersion == WorkingSetReadPolicyVersion;
    }

    /// <summary>Historical CAP-0020 policy (BRIDGE-0023, protocol 27). Current binaries do not compile it.</summary>
    public const int HistoricalReadPolicyVersion2 = 2;

    /// <summary>
    /// Production generated C# write policy. Must not be accepted by the read-only CAP-0020 compiler path.
    /// Version 7 (ADR-0033, BRIDGE-0029) keeps every version 5 rule, adds the trusted linked execution context entry
    /// (<see cref="LinkedSelectionIdentifier"/>) and denies <c>Reference.CreateLinkReference</c> and
    /// <c>Reference.ParseFromStableRepresentation</c>. Policy numbers 1, 2, 4 and 5 belong to earlier policies and are
    /// reserved: the CompilerHost dispatches on the number alone, so a historical request must fail closed rather than
    /// match a current mode.
    /// </summary>
    public const int GeneratedCSharpWritePolicyVersion = 7;

    /// <summary>
    /// Historical CAP-0021 write policy 5 (ADR-0030, BRIDGE-0026, protocols 30 to 32). Entry
    /// <c>doc, elementRef, selectedElements, activeView</c>. Current binaries do not compile it.
    /// </summary>
    public const int HistoricalWritePolicyVersion5 = 5;

    /// <summary>Historical CAP-0021 write policy 4 (PR #144, BRIDGE-0025, protocol 29). Entry <c>doc, elementRef</c>.</summary>
    public const int HistoricalWritePolicyVersion4 = 4;

    /// <summary>Historical CAP-0021 write policy (ADR-0029, protocol 28). Current binaries do not compile it.</summary>
    public const int HistoricalWritePolicyVersion1 = 1;

    /// <summary>Numbers that belonged to earlier policies. A current CompilerHost rejects them for both modes.</summary>
    public static readonly IReadOnlyList<int> ReservedPolicyVersions =
        [HistoricalWritePolicyVersion1, HistoricalReadPolicyVersion2, HistoricalWritePolicyVersion4, HistoricalWritePolicyVersion5];

    /// <summary>Injected write input: the host selection captured when the preview started.</summary>
    public const string SelectedElementsIdentifier = "selectedElements";

    /// <summary>Injected write input: the host active view captured when the preview started.</summary>
    public const string ActiveViewIdentifier = "activeView";

    /// <summary>
    /// Injected write input (policy 7, ADR-0033): the whole linked elements selected when the preview started, as
    /// <c>IReadOnlyList&lt;(RevitLinkInstance LinkInstance, Element Element)&gt;</c>.
    /// </summary>
    public const string LinkedSelectionIdentifier = "linkedSelection";

    public const string ContractName = "revit.run_csharp_query";

    public const string SupportedApiName = "RevitAPI";

    /// <summary>
    /// Reviewed RevitAPI assembly versions. A loaded API is accepted only when its name and exact version
    /// are listed here. The Addin and CompilerHost still require exact identity equality (name, version,
    /// public key token, length) between the loaded assembly and the compiler reference, so listing a
    /// version never lets a different build of it through.
    /// 26.5.10.0 (file version 26.5.10.38) was reviewed on 2026-12-03 against the 26.4.10 reference: four
    /// additive ParameterUtils members, the Download* ones are denied by policy as external-resource effects.
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedApiVersions = ["26.5.0.0", "26.5.10.0"];

    /// <summary>
    /// CAP-0020 read source ceiling. Generated write uses <see cref="MaxGeneratedWriteSourceCharacters"/>.
    /// </summary>
    public const int MaxReadSourceCharacters = 8_000;

    /// <summary>
    /// CAP-0021 generated-write source ceiling. The model cannot raise it.
    /// The literal lives in <see cref="GeneratedCSharpWriteSourceBounds.MaxCharacters"/>.
    /// </summary>
    public const int MaxGeneratedWriteSourceCharacters = GeneratedCSharpWriteSourceBounds.MaxCharacters;

    /// <summary>
    /// Read-source ceiling. Kept so existing CAP-0020 call sites stay on 8_000.
    /// Generated write must use <see cref="MaxGeneratedWriteSourceCharacters"/>.
    /// </summary>
    public const int MaxSourceCharacters = MaxReadSourceCharacters;

    public const int MaxDiagnostics = 8;

    public const int MaxDiagnosticMessageCharacters = 180;

    /// <summary>
    /// Hard bound on one compiler-process request. Raising it does not raise the read source ceiling.
    /// </summary>
    public const int MaxRequestBytes = 256 * 1024;

    public const int MaxResponseBytes = 262_144;

    public const int TimeoutMilliseconds = 30_000;

    public const string RelativeDirectory = "compiler";

    public const string ExecutableFileName = "BimIt.Revit.CompilerHost.exe";

    public const string GeneratedNamespace = "BimIt.Revit.GeneratedQuery";

    public const string GeneratedTypeName = "GeneratedQuery";

    public const string GeneratedMethodName = "Execute";

    public const string ChargeIdentifier = "__bimit_charge";

    public const string ReservedPrefix = "__bimit";

    public const string QueryPath = "query.cs";
}

public static class CompilerOutcomes
{
    public const string Success = "success";

    public const string PolicyRejected = "policy_rejected";

    public const string CompileFailed = "compile_failed";

    public const string ApiUnsupported = "api_unsupported";

    public const string IdentityRejected = "identity_rejected";

    public const string InvalidRequest = "invalid_request";
}

public static class CompilerResultCodes
{
    public const string ApiUnsupported = "CSHARP_QUERY_API_UNSUPPORTED";

    public const string InvalidSource = "INVALID_CSHARP_QUERY";

    public const string PolicyRejected = "CSHARP_QUERY_POLICY_REJECTED";

    public const string CompileFailed = "CSHARP_QUERY_COMPILE_FAILED";

    public const string CompilerFailed = "CSHARP_QUERY_COMPILER_FAILED";
}
