using System.Text.Json;
using System.Text.Json.Serialization;

namespace BimIt.Revit.Assistant.Ipc;

/// <summary>
/// Addin-to-Assistant notice that a generated-write review was presented or decided.
/// It is not approval authority and it does not authorize apply.
/// </summary>
public static class ControlledWriteOutcomeWire
{
    public const int MaxNotices = 16;

    public const int MaxSummaryChars = 500;

    public const int MaxIdChars = 128;

    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static int Rank(string? outcome)
    {
        return outcome switch
        {
            "presentation_requested" => 10,
            "awaiting_approval" => 20,
            "presentation_busy" or "presentation_unavailable" => 30,
            "applying" => 40,
            "rejected" or "dismissed" or "expired" or "stale" => 50,
            "applied_verified" or "committed_unverified" or "failed" or "indeterminate" => 60,
            _ => -1,
        };
    }

    public static bool TryParse(string? json, out bool snapshot, out IReadOnlyList<ControlledWriteOutcomeNotice> notices)
    {
        snapshot = false;
        notices = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            var body = JsonSerializer.Deserialize<Body>(json, Options);
            if (body?.Notices is null || body.Notices.Count == 0 || body.Notices.Count > MaxNotices)
            {
                return false;
            }

            var copy = new List<ControlledWriteOutcomeNotice>(body.Notices.Count);
            var seen = new HashSet<int>();
            foreach (var notice in body.Notices)
            {
                if (notice is null
                    || notice.Sequence < 1
                    || !seen.Add(notice.Sequence)
                    || Rank(notice.Outcome) < 0
                    || !IsId(notice.IntentRef)
                    || !IsId(notice.DocumentId)
                    || notice.Summary is { Length: > MaxSummaryChars })
                {
                    return false;
                }

                copy.Add(new ControlledWriteOutcomeNotice(
                    notice.Sequence,
                    notice.Outcome!,
                    notice.IntentRef!,
                    notice.DocumentId!,
                    string.IsNullOrWhiteSpace(notice.Summary) ? null : notice.Summary));
            }

            snapshot = body.Snapshot == true;
            notices = copy;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static string Serialize(IReadOnlyList<ControlledWriteOutcomeNotice> notices, bool snapshot)
    {
        ArgumentNullException.ThrowIfNull(notices);
        return JsonSerializer.Serialize(new Body
        {
            Snapshot = snapshot,
            Notices = notices.Select(notice => new Item
            {
                Sequence = notice.Sequence,
                Outcome = notice.Outcome,
                IntentRef = notice.IntentRef,
                DocumentId = notice.DocumentId,
                Summary = notice.Summary,
            }).ToList(),
        }, Options);
    }

    private static bool IsId(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && value.Length <= MaxIdChars && value.All(character => !char.IsWhiteSpace(character));
    }

    public sealed record ControlledWriteOutcomeNotice(
        int Sequence,
        string Outcome,
        string IntentRef,
        string DocumentId,
        string? Summary);

    private sealed class Body
    {
        public bool? Snapshot { get; set; }

        public List<Item>? Notices { get; set; }
    }

    private sealed class Item
    {
        public int Sequence { get; set; }

        public string? Outcome { get; set; }

        public string? IntentRef { get; set; }

        public string? DocumentId { get; set; }

        public string? Summary { get; set; }
    }
}
