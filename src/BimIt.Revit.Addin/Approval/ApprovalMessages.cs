using System.Text.Json;
using System.Text.Json.Serialization;
using BimIt.Revit.Addin.GeneratedCSharpWrite;

namespace BimIt.Revit.Addin.Approval;

internal enum ApprovalInboundKind
{
    ApproveCurrent,
    RejectCurrent,
    DismissCurrent,
}

internal readonly record struct ApprovalInboundParse(bool Accepted, ApprovalInboundKind Kind, string? SessionRef, string Reason)
{
    public static ApprovalInboundParse Accept(ApprovalInboundKind kind, string sessionRef) => new(true, kind, sessionRef, "");

    public static ApprovalInboundParse Reject(string reason) => new(false, default, null, reason);
}

internal static class ApprovalMessageParser
{
    public const int MaxSessionRefLength = 128;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static ApprovalInboundParse Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return ApprovalInboundParse.Reject("empty");
        }

        try
        {
            var message = JsonSerializer.Deserialize<ApprovalInboundMessage>(json, Options);
            if (message is null || string.IsNullOrWhiteSpace(message.Type))
            {
                return ApprovalInboundParse.Reject("missing-type");
            }

            if (!TryKind(message.Type, out var kind))
            {
                return ApprovalInboundParse.Reject("unknown");
            }

            if (!IsBoundedSessionRef(message.SessionRef))
            {
                return ApprovalInboundParse.Reject("session");
            }

            return ApprovalInboundParse.Accept(kind, message.SessionRef!);
        }
        catch (JsonException)
        {
            return ApprovalInboundParse.Reject("malformed");
        }
    }

    private static bool TryKind(string type, out ApprovalInboundKind kind)
    {
        switch (type)
        {
            case "approveCurrent":
                kind = ApprovalInboundKind.ApproveCurrent;
                return true;
            case "rejectCurrent":
                kind = ApprovalInboundKind.RejectCurrent;
                return true;
            case "dismissCurrent":
                kind = ApprovalInboundKind.DismissCurrent;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    private static bool IsBoundedSessionRef(string? sessionRef)
    {
        if (string.IsNullOrWhiteSpace(sessionRef) || sessionRef.Length > MaxSessionRefLength)
        {
            return false;
        }

        foreach (var character in sessionRef)
        {
            if (char.IsWhiteSpace(character))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class ApprovalInboundMessage
    {
        public string? Type { get; set; }

        public string? SessionRef { get; set; }
    }
}

internal enum ApprovalUiDispatchKind
{
    Recorded,
    Rejected,
    Dismissed,
    Unavailable,
    InvalidSession,
    Applying,
    Applied,
    ApplyFailed,
}

internal readonly record struct ApprovalUiDispatchResult(
    ApprovalUiDispatchKind Kind,
    bool ReviewRemains,
    string? Title = null,
    string? Message = null,
    IReadOnlyList<string>? Lines = null)
{
    public static ApprovalUiDispatchResult Recorded() => new(ApprovalUiDispatchKind.Recorded, false);

    public static ApprovalUiDispatchResult Rejected() => new(ApprovalUiDispatchKind.Rejected, true);

    public static ApprovalUiDispatchResult Dismissed() => new(ApprovalUiDispatchKind.Dismissed, false);

    public static ApprovalUiDispatchResult Unavailable(bool reviewRemains) => new(ApprovalUiDispatchKind.Unavailable, reviewRemains);

    public static ApprovalUiDispatchResult InvalidSession() => new(ApprovalUiDispatchKind.InvalidSession, false);

    public static ApprovalUiDispatchResult Applying()
        => new(
            ApprovalUiDispatchKind.Applying,
            true,
            "Application en cours",
            "BIM-IT applique exactement le preview approuvé.",
            [
                "Validation de l'approbation",
                "Application au modèle Revit",
            ]);

    public static ApprovalUiDispatchResult Applied(string title, IReadOnlyList<string> lines)
        => new(ApprovalUiDispatchKind.Applied, false, title, Message: null, lines);

    public static ApprovalUiDispatchResult ApplyFailed(string title, string message, IReadOnlyList<string> lines)
        => new(ApprovalUiDispatchKind.ApplyFailed, false, title, message, lines);
}

internal enum ApprovalPresentationDelivery
{
    None,
    Delivered,
    Requested,
}

internal readonly record struct ApprovalPresentationResult(
    ApprovalReviewStatus Status,
    string? SessionRef,
    ApprovalPresentationDelivery Delivery = ApprovalPresentationDelivery.None);

/// <summary>
/// Serializes the authoritative render model for the local page.
/// The payload is presentation only. It does not carry approval authority.
/// </summary>
internal static class ApprovalReviewJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = null,
    };

    public static string SerializeRender(ApprovalReviewRenderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var items = new Dictionary<string, object?>[model.Items.Count];
        for (var index = 0; index < model.Items.Count; index++)
        {
            var item = model.Items[index];
            items[index] = new Dictionary<string, object?>
            {
                ["requestPosition"] = item.RequestPosition,
                ["elementName"] = item.ElementName,
                ["elementNameTruncated"] = item.ElementNameTruncated,
                ["categoryName"] = item.CategoryName,
                ["categoryNameTruncated"] = item.CategoryNameTruncated,
                ["parameterName"] = item.ParameterName,
                ["parameterNameTruncated"] = item.ParameterNameTruncated,
                ["dataType"] = new Dictionary<string, object?>
                {
                    ["kind"] = item.DataType.Kind.ToString(),
                    ["forgeTypeId"] = item.DataType.ForgeTypeId,
                },
                ["before"] = new Dictionary<string, object?>
                {
                    ["hasValue"] = item.Before.HasValue,
                    ["value"] = item.Before.Value is null ? null : WriteValue(item.Before.Value),
                },
                ["proposed"] = WriteValue(item.Proposed),
            };
        }

        if (model.GeneratedCSharpWrite is { } write)
        {
            var card = LocalImpact(write.Preview);
            card["type"] = "renderReview";
            card["reviewKind"] = "csharp_write";
            card["sessionRef"] = model.SessionRef;
            card["createdAt"] = model.CreatedAt;
            card["expiresAt"] = model.ExpiresAt;
            card["title"] = write.Preview.Title;
            card["rollbackLine"] = write.Preview.RollbackLine;
            card["rolledBack"] = write.Preview.RolledBack;
            return JsonSerializer.Serialize(card, Options);
        }

        if (model.PatternPlacements is { } pattern)
        {
            return JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["type"] = "renderReview",
                ["reviewKind"] = "pattern_mep_placements",
                ["sessionRef"] = model.SessionRef,
                ["createdAt"] = model.CreatedAt,
                ["expiresAt"] = model.ExpiresAt,
                ["title"] = "Pattern placement",
                ["roomCount"] = pattern.RoomCount,
                ["deviceCount"] = pattern.DeviceCount,
                ["roomLabels"] = pattern.RoomLabels,
                ["linkedRoomCount"] = pattern.LinkedRoomCount,
                ["placementLabels"] = pattern.PlacementLabels,
                ["linkLabels"] = pattern.LinkLabels,
                ["lines"] = pattern.Lines,
            }, Options);
        }

        if (model.MepDevices is { } mep)
        {
            return JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["type"] = "renderReview",
                ["reviewKind"] = "mep_device_placements",
                ["sessionRef"] = model.SessionRef,
                ["createdAt"] = model.CreatedAt,
                ["expiresAt"] = model.ExpiresAt,
                ["title"] = "Create MEP devices",
                ["placementLabel"] = mep.PlacementLabel,
                ["categoryName"] = mep.CategoryName,
                ["familyName"] = mep.FamilyName,
                ["typeName"] = mep.TypeName,
                ["hostName"] = mep.HostName,
                ["levelName"] = mep.LevelName,
                ["placementLines"] = mep.PlacementLines,
            }, Options);
        }

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["type"] = "renderReview",
            ["sessionRef"] = model.SessionRef,
            ["createdAt"] = model.CreatedAt,
            ["expiresAt"] = model.ExpiresAt,
            ["items"] = items,
        }, Options);
    }

    private static Dictionary<string, object?>[] Rows(IReadOnlyList<GeneratedWriteRow> rows)
    {
        var copy = new Dictionary<string, object?>[rows.Count];
        for (var index = 0; index < rows.Count; index++)
        {
            copy[index] = new Dictionary<string, object?>
            {
                ["label"] = rows[index].Label,
                ["value"] = rows[index].Value,
            };
        }

        return copy;
    }

    // Local display data only. Never include a session or action in a terminal result.
    private static Dictionary<string, object?> LocalImpact(GeneratedWritePreview preview)
        => new()
        {
            ["createdCount"] = preview.CreatedCount,
            ["modifiedCount"] = preview.ModifiedCount,
            ["deletedCount"] = preview.DeletedCount,
            ["deletionScope"] = preview.DeletionScope,
            ["unidentifiedDeletionsOnly"] = preview.UnidentifiedDeletionsOnly,
            ["noAction"] = preview.NoAction,
            ["proposedOperation"] = preview.ProposedOperation,
            ["creationProposed"] = preview.CreationProposed,
            ["incomplete"] = preview.Incomplete,
            ["summary"] = preview.Summary,
            ["primaryLines"] = preview.CardActions,
            ["technicalLines"] = preview.PrimaryLines.Skip(preview.MeasuredHeadlineCount)
                .Take(preview.ComparisonLineCount - preview.MeasuredHeadlineCount),
            ["measuredRows"] = preview.MeasuredRows.Select(row => new
            {
                label = row.Label,
                before = row.Before,
                after = row.After,
                technical = row.Technical,
                movement = row.Movement,
                field = row.Field.ToString(),
                category = row.Category,
                subject = row.Subject,
                property = row.Property,
            }),
            ["coverage"] = preview.Coverage.Concat(preview.DisplayLimits),
            ["impactLines"] = preview.ImpactLines,
            ["proposedRows"] = Rows(preview.ProposedRows),
            ["verifiedRows"] = Rows(preview.VerifiedRows),
            ["targets"] = preview.Targets,
            ["targetsLabel"] = preview.TargetsLabel,
            ["warnings"] = preview.Warnings,
            ["linkedLine"] = preview.LinkedLine,
            ["contextLine"] = preview.ContextLine,
        };

    public static string SerializeClear() => "{\"type\":\"clearReview\"}";

    public static string SerializeDispatch(ApprovalUiDispatchResult result, GeneratedWritePreview? appliedPreview = null)
    {
        if (result.Kind is ApprovalUiDispatchKind.Applying or ApprovalUiDispatchKind.Applied or ApprovalUiDispatchKind.ApplyFailed)
        {
            return JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["type"] = "generatedCSharpWritePhase",
                ["creationTopic"] = result.Kind == ApprovalUiDispatchKind.Applied ? appliedPreview?.CreationTopic : null,
                ["preview"] = result.Kind == ApprovalUiDispatchKind.Applied && appliedPreview != null
                    ? LocalImpact(appliedPreview) : null,
                ["phase"] = result.Kind switch
                {
                    ApprovalUiDispatchKind.Applying => "applying",
                    ApprovalUiDispatchKind.Applied => "applied",
                    _ => "failed",
                },
                ["outcome"] = result.Kind.ToString(),
                ["reviewRemains"] = result.ReviewRemains,
                ["title"] = result.Title,
                ["message"] = result.Message,
                ["lines"] = result.Lines ?? Array.Empty<string>(),
            }, Options);
        }

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["type"] = result.Kind == ApprovalUiDispatchKind.Unavailable && !result.ReviewRemains
                ? "unavailable"
                : "actionResult",
            ["outcome"] = result.Kind.ToString(),
            ["reviewRemains"] = result.ReviewRemains,
        }, Options);
    }

    private static Dictionary<string, object?> WriteValue(ApprovalReviewValueModel value)
    {
        return value switch
        {
            ApprovalReviewValueModel.StringValue text => new Dictionary<string, object?>
            {
                ["kind"] = "string",
                ["value"] = text.Value,
            },
            ApprovalReviewValueModel.IntegerValue integer => new Dictionary<string, object?>
            {
                ["kind"] = "integer",
                ["value"] = integer.Value,
            },
            ApprovalReviewValueModel.QuantityValue quantity => new Dictionary<string, object?>
            {
                ["kind"] = "quantity",
                ["value"] = quantity.Value,
                ["unitTypeId"] = quantity.UnitTypeId,
            },
            _ => new Dictionary<string, object?>
            {
                ["kind"] = "unsupported",
            },
        };
    }
}
