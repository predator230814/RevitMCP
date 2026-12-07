using System.Text.Json.Serialization;

namespace BimIt.Revit.Contracts;

public sealed class GetSelectionRequest
{
    [JsonPropertyName("document_id")]
    public string? DocumentId { get; init; }

    [JsonPropertyName("limit")]
    public int? Limit { get; init; }

    /// <summary>ADR-0032. When true, the result also carries the <c>linked</c> block. Omitted or false: legacy host-only result.</summary>
    [JsonPropertyName("include_linked")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IncludeLinked { get; init; }
}
