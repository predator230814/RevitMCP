using System.Text.Json;
using System.Text.Json.Serialization;

namespace BimIt.Revit.Contracts;

public static class WorkingSetCodes
{
    public const string NotBound = "WORKING_SET_NOT_BOUND";

    public const string CaptureRepeated = "WORKING_SET_CAPTURE_REPEATED";

    public const string MemberRejected = "WORKING_SET_MEMBER_REJECTED";

    public const string Capacity = "WORKING_SET_CAPACITY";

    public const string NotFound = "WORKING_SET_NOT_FOUND";

    public const string Expired = "WORKING_SET_EXPIRED";

    public const string DocumentMismatch = "WORKING_SET_DOCUMENT_MISMATCH";

    public const string Stale = "WORKING_SET_STALE";

    public const string NotFoundMessage = "The working set was not found.";

    public const string ExpiredMessage = "The working set has expired.";

    public const string DocumentMismatchMessage = "The working set belongs to a different document.";

    public const string CapacityMessage = "The working set would exceed a fixed capacity. No set was removed.";

    public const string NotBoundMessage = "The call neither captured members nor bound a working set.";

    public const string CaptureRepeatedMessage = "captureMembers was invoked more than once. Nothing was stored.";

    public const string MemberRejectedMessage = "A visited element could not be stored. Nothing was stored.";

    public const string StaleMessage = "A stored member could not be resolved. The working set was left unchanged.";

    /// <summary>
    /// Internal bridge signal. The MCP boundary maps it to <see cref="NotFound"/>.
    /// The Addin uses it when a well-formed token is not a live lease.
    /// </summary>
    public const string SessionEnded = "WORKING_SET_SESSION_ENDED";
}

public sealed class OpenWorkingSetSessionRequest
{
    [JsonExtensionData]
    public IDictionary<string, JsonElement>? ExtensionData { get; init; }
}

public sealed class OpenWorkingSetSessionResult
{
    [JsonPropertyName("session_token")]
    public required string SessionToken { get; init; }
}

public sealed class CaptureWorkingSetRequest
{
    [JsonPropertyName("document_id")]
    public string? DocumentId { get; init; }

    [JsonPropertyName("source")]
    public string? Source { get; init; }

    [JsonPropertyName("source_set_id")]
    public string? SourceSetId { get; init; }

    /// <summary>Injected by the MCP Server. Not an MCP argument.</summary>
    [JsonPropertyName("session_token")]
    public string? SessionToken { get; init; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? ExtensionData { get; init; }
}

public sealed class ReleaseWorkingSetsRequest
{
    [JsonPropertyName("session_token")]
    public string? SessionToken { get; init; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? ExtensionData { get; init; }
}

public sealed class WorkingSetCaptureSummary
{
    [JsonPropertyName("set_id")]
    public required string SetId { get; init; }

    [JsonPropertyName("member_count")]
    public required int MemberCount { get; init; }

    [JsonPropertyName("host_count")]
    public required int HostCount { get; init; }

    [JsonPropertyName("linked_count")]
    public required int LinkedCount { get; init; }

    [JsonPropertyName("expires_at")]
    public required string ExpiresAt { get; init; }

    [JsonPropertyName("membership_sha256")]
    public required string MembershipSha256 { get; init; }
}

public sealed class WorkingSetSourceSummary
{
    [JsonPropertyName("member_count")]
    public required int MemberCount { get; init; }

    [JsonPropertyName("host_count")]
    public required int HostCount { get; init; }

    [JsonPropertyName("linked_count")]
    public required int LinkedCount { get; init; }

    [JsonPropertyName("membership_sha256")]
    public required string MembershipSha256 { get; init; }

    [JsonPropertyName("expires_at")]
    public required string ExpiresAt { get; init; }
}

public sealed class CaptureWorkingSetResult
{
    [JsonPropertyName("result")]
    public required JsonElement Result { get; init; }

    [JsonPropertyName("source_sha256")]
    public required string SourceSha256 { get; init; }

    [JsonPropertyName("cache_key")]
    public required string CacheKey { get; init; }

    [JsonPropertyName("policy_version")]
    public required int PolicyVersion { get; init; }

    [JsonPropertyName("revit_api")]
    public required RunCSharpQueryApiIdentity RevitApi { get; init; }

    [JsonPropertyName("compile_outcome")]
    public required string CompileOutcome { get; init; }

    [JsonPropertyName("duration_ms")]
    public required int DurationMs { get; init; }

    [JsonPropertyName("result_characters")]
    public required int ResultCharacters { get; init; }

    [JsonPropertyName("working_set")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorkingSetCaptureSummary? WorkingSet { get; init; }

    [JsonPropertyName("source_set")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorkingSetSourceSummary? SourceSet { get; init; }
}

public sealed class WorkingSetFailureDetails
{
    [JsonPropertyName("reason")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; init; }

    [JsonPropertyName("failing_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? FailingCount { get; init; }
}

public sealed class DropWorkingSetRequest
{
    [JsonPropertyName("document_id")]
    public required string DocumentId { get; init; }

    [JsonPropertyName("set_id")]
    public required string SetId { get; init; }

    [JsonPropertyName("session_token")]
    public required string SessionToken { get; init; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? ExtensionData { get; init; }
}

public sealed class SelectWorkingSetRequest
{
    [JsonPropertyName("document_id")]
    public required string DocumentId { get; init; }

    [JsonPropertyName("set_id")]
    public required string SetId { get; init; }

    [JsonPropertyName("session_token")]
    public required string SessionToken { get; init; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? ExtensionData { get; init; }
}

public sealed class DropWorkingSetResult
{
    [JsonPropertyName("dropped")]
    public required bool Dropped { get; init; }
}
