namespace BimIt.Revit.Contracts;

public static class CapabilityErrorCodes
{
    public const string ExecutionTimeout = "REVIT_EXECUTION_TIMEOUT";

    public const string ExecutionFailed = "REVIT_EXECUTION_FAILED";

    public const string NoActiveDocument = "NO_ACTIVE_DOCUMENT";

    public const string DocumentContextChanged = "DOCUMENT_CONTEXT_CHANGED";

    public const string NoActiveView = "NO_ACTIVE_VIEW";

    public const string InvalidQuery = "INVALID_QUERY";

    public const string QueryCandidateLimit = "QUERY_CANDIDATE_LIMIT";

    public const string InvalidInspection = "INVALID_INSPECTION";

    public const string InvalidParameterDiscovery = "INVALID_PARAMETER_DISCOVERY";

    public const string InvalidParameterRead = "INVALID_PARAMETER_READ";

    public const string InvalidMepTopology = "INVALID_MEP_TOPOLOGY";

    public const string UnsupportedDocumentKind = "UNSUPPORTED_DOCUMENT_KIND";

    public const string DocumentNotWritable = "DOCUMENT_NOT_WRITABLE";

    public const string InvalidParameterUpdatePreview = "INVALID_PARAMETER_UPDATE_PREVIEW";

    public const string IntentCapacityReached = "INTENT_CAPACITY_REACHED";

    public const string InvalidApprovalReviewRequest = "INVALID_APPROVAL_REVIEW_REQUEST";

    public const string InvalidApplyRequest = "INVALID_APPLY_REQUEST";

    public const string InvalidWarnings = "INVALID_WARNINGS";

    public const string InvalidSelection = "INVALID_SELECTION";

    public const string InvalidMepDevicePlacement = "INVALID_MEP_DEVICE_PLACEMENT";

    public const string InvalidRoomLayout = "INVALID_ROOM_LAYOUT";

    public const string InvalidMepDeviceTypeCatalog = "INVALID_MEP_DEVICE_TYPE_CATALOG";

    public const string InvalidRoomPatternPlacement = "INVALID_ROOM_PATTERN_PLACEMENT";

    public const string InvalidSpatialRooms = "INVALID_SPATIAL_ROOMS";

    public const string InvalidFamilyTypeQuery = "INVALID_FAMILY_TYPE_QUERY";

    public const string InvalidParameterBindingQuery = "INVALID_PARAMETER_BINDING_QUERY";

    public const string InvalidCursor = "INVALID_CURSOR";

    public const string StaleCursor = "STALE_CURSOR";

    public const string ResultTooLarge = "RESULT_TOO_LARGE";

    public const string UnknownReadOperation = "UNKNOWN_READ_OPERATION";

    public const string ReadOperationVersionUnsupported = "READ_OPERATION_VERSION_UNSUPPORTED";

    public const string InvalidReadOperationLookup = "INVALID_READ_OPERATION_LOOKUP";

    public const string InvalidReadOperationInput = "INVALID_READ_OPERATION_INPUT";

    public const string ReadOperationResultInvalid = "READ_OPERATION_RESULT_INVALID";

    public const string RevitApiTypeRejected = "REVIT_API_TYPE_REJECTED";

    public const string DocumentIsModifiable = "DOCUMENT_IS_MODIFIABLE";

    public const string DocumentBecameModifiable = "DOCUMENT_BECAME_MODIFIABLE";

    /// <summary>CAP-0022: the request shape is invalid (action, refs, or document_id).</summary>
    public const string InvalidUiInteraction = "INVALID_UI_INTERACTION";

    /// <summary>CAP-0022: more element_refs than <see cref="UiInteractBounds.MaxElementRefs"/>. Nothing is truncated or changed.</summary>
    public const string UiInteractionTooManyTargets = "UI_INTERACTION_TOO_MANY_TARGETS";

    /// <summary>CAP-0022: at least one target did not resolve to a supported host element. Nothing is changed.</summary>
    public const string UiInteractionTargetsUnresolved = "UI_INTERACTION_TARGETS_UNRESOLVED";

    /// <summary>CAP-0022: Revit did not report the requested selection after the call. The previous selection was restored.</summary>
    public const string UiInteractionUnverified = "UI_INTERACTION_UNVERIFIED";

    /// <summary>CAP-0022 focus: the active view cannot show model or annotation elements (schedule, browser, template).</summary>
    public const string UiInteractionViewUnsupported = "UI_INTERACTION_VIEW_UNSUPPORTED";
}
