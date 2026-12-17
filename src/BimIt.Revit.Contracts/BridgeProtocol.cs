namespace BimIt.Revit.Contracts;

public static class BridgeProtocol
{
    public const int HandshakeVersion = 1;

    public const int GetContextVersion = 2;

    public const int QueryElementsVersion = 3;

    public const int GetElementsVersion = 4;

    public const int DescribeParametersVersion = 5;

    public const int GetParameterValuesVersion = 6;

    public const int GetMepTopologyVersion = 7;

    public const int PreviewParameterUpdatesVersion = 8;

    public const int RequestParameterUpdateReviewVersion = 9;

    public const int ApplyParameterUpdatesVersion = 10;

    public const int GetWarningsVersion = 11;

    public const int ContextDocumentIdentityVersion = 12;

    public const int GetSelectionVersion = 13;

    public const int PreviewMepDevicePlacementsVersion = 14;

    public const int RequestMepDevicePlacementReviewVersion = 15;

    public const int ApplyMepDevicePlacementsVersion = 16;

    public const int GetRoomLayoutsVersion = 17;

    public const int GetMepDeviceTypesVersion = 18;

    public const int PreviewRoomPatternPlacementsVersion = 19;

    public const int ReadSpatialRoomsVersion = 20;

    public const int LinkedRoomPatternPreviewVersion = 21;

    public const int QueryFamilyTypesVersion = 22;

    public const int QueryParameterBindingsVersion = 23;

    public const int ReadOperationsVersion = 24;

    public const int QueryElementPredicatesVersion = 25;

    public const int RunCSharpQueryVersion = 26;

    public const int RunCSharpQueryPolicyV2Version = 27;

    public const int GeneratedCSharpWriteVersion = 28;

    /// <summary>
    /// Generated C# policy revision (PR #144, BRIDGE-0025): CAP-0020 read policy 3 and CAP-0021 write policy 4,
    /// reviewed RevitAPI 26.5.0.0 and 26.5.10.0, ParameterUtils Download* denied, Server output schema that accepts both
    /// identities. 27 and 28 promised the earlier policies and are no longer advertised.
    /// </summary>
    public const int CSharpPolicyV3Version = 29;

    /// <summary>
    /// CAP-0021 with the trusted Revit execution context (ADR-0030, BRIDGE-0026): write policy 5, entry
    /// <c>doc, elementRef, selectedElements, activeView</c>, context frozen at preview. Read policy 3 is unchanged.
    /// </summary>
    public const int GeneratedCSharpWriteContextVersion = 30;

    /// <summary>
    /// CAP-0022 transient Revit UI interaction (ADR-0031, BRIDGE-0027): <c>revit.ui_interact</c> with select,
    /// clear_selection, and focus. Every protocol-30 guarantee, including read policy 3 and write policy 5, is preserved
    /// by explicit membership.
    /// </summary>
    public const int UiInteractVersion = 31;

    /// <summary>
    /// Block C1 linked-model READ and INTERACT (ADR-0032, BRIDGE-0028): optional linked selection fields on
    /// <c>revit.get_selection</c> and <c>revit.ui_interact</c>, and read policy 6 (generated C# <c>linkedElementRef</c>).
    /// Every protocol-31 guarantee is preserved by explicit membership. Read policy 3 stays the policy of 29, 30 and 31.
    /// </summary>
    public const int LinkedSelectionVersion = 32;

    /// <summary>
    /// Block C2 linked execution context (ADR-0033, BRIDGE-0029): generated write policy 7, entry
    /// <c>doc, elementRef, selectedElements, activeView, linkedSelection</c>. Every protocol-32 guarantee except write
    /// policy 5 is preserved by explicit membership. Generated write is offered on 33 only.
    /// </summary>
    public const int LinkedExecutionContextVersion = 33;

    /// <summary>
    /// D.1.0b.1 temporary working sets (ADR-0038): <c>revit.capture_working_set</c> and
    /// <c>revit.release_working_sets</c>. Every protocol-33 capability, including generated write on policy 7, is
    /// preserved by explicit membership. <c>revit.run_csharp_query</c> stays read policy 6. Unknown 35 is rejected.
    /// </summary>
    public const int WorkingSetsVersion = 34;

    public const int WorkingSetDropVersion = 35;

    public const int WorkingSetSelectVersion = 36;

    public const int CurrentVersion = WorkingSetSelectVersion;

    public static IReadOnlyList<int> HandshakeOnlyVersions { get; } = [HandshakeVersion];

    public static IReadOnlyList<int> GetContextVersions { get; } = [GetContextVersion, HandshakeVersion];

    public static IReadOnlyList<int> QueryElementsVersions { get; } =
        [QueryElementsVersion, GetContextVersion, HandshakeVersion];

    public static IReadOnlyList<int> GetElementsVersions { get; } =
        [GetElementsVersion, QueryElementsVersion, GetContextVersion, HandshakeVersion];

    public static IReadOnlyList<int> DescribeParametersVersions { get; } =
        [DescribeParametersVersion, GetElementsVersion, QueryElementsVersion, GetContextVersion, HandshakeVersion];

    public static IReadOnlyList<int> GetParameterValuesVersions { get; } =
        [
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> GetMepTopologyVersions { get; } =
        [
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> PreviewParameterUpdatesVersions { get; } =
        [
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> RequestParameterUpdateReviewVersions { get; } =
        [
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> ApplyParameterUpdatesVersions { get; } =
        [
            ApplyParameterUpdatesVersion,
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> ContextDocumentIdentityVersions { get; } =
        [
            ContextDocumentIdentityVersion,
            GetWarningsVersion,
            ApplyParameterUpdatesVersion,
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> GetSelectionVersions { get; } =
        [
            GetSelectionVersion,
            ContextDocumentIdentityVersion,
            GetWarningsVersion,
            ApplyParameterUpdatesVersion,
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> PreviewMepDevicePlacementsVersions { get; } =
        [
            PreviewMepDevicePlacementsVersion,
            GetSelectionVersion,
            ContextDocumentIdentityVersion,
            GetWarningsVersion,
            ApplyParameterUpdatesVersion,
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> RequestMepDevicePlacementReviewVersions { get; } =
        [
            RequestMepDevicePlacementReviewVersion,
            PreviewMepDevicePlacementsVersion,
            GetSelectionVersion,
            ContextDocumentIdentityVersion,
            GetWarningsVersion,
            ApplyParameterUpdatesVersion,
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> ApplyMepDevicePlacementsVersions { get; } =
        [
            ApplyMepDevicePlacementsVersion,
            RequestMepDevicePlacementReviewVersion,
            PreviewMepDevicePlacementsVersion,
            GetSelectionVersion,
            ContextDocumentIdentityVersion,
            GetWarningsVersion,
            ApplyParameterUpdatesVersion,
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> GetRoomLayoutsVersions { get; } =
        [
            GetRoomLayoutsVersion,
            ApplyMepDevicePlacementsVersion,
            RequestMepDevicePlacementReviewVersion,
            PreviewMepDevicePlacementsVersion,
            GetSelectionVersion,
            ContextDocumentIdentityVersion,
            GetWarningsVersion,
            ApplyParameterUpdatesVersion,
            RequestParameterUpdateReviewVersion,
            PreviewParameterUpdatesVersion,
            GetMepTopologyVersion,
            GetParameterValuesVersion,
            DescribeParametersVersion,
            GetElementsVersion,
            QueryElementsVersion,
            GetContextVersion,
            HandshakeVersion
        ];

    public static IReadOnlyList<int> GetMepDeviceTypesVersions { get; } =
        [GetMepDeviceTypesVersion, .. GetRoomLayoutsVersions];

    public static IReadOnlyList<int> PreviewRoomPatternPlacementsVersions { get; } =
        [PreviewRoomPatternPlacementsVersion, .. GetMepDeviceTypesVersions];

    public static IReadOnlyList<int> ReadSpatialRoomsVersions { get; } =
        [ReadSpatialRoomsVersion, .. PreviewRoomPatternPlacementsVersions];

    public static IReadOnlyList<int> LinkedRoomPatternPreviewVersions { get; } =
        [LinkedRoomPatternPreviewVersion, .. ReadSpatialRoomsVersions];

    public static IReadOnlyList<int> QueryFamilyTypesVersions { get; } =
        [QueryFamilyTypesVersion, .. LinkedRoomPatternPreviewVersions];

    public static IReadOnlyList<int> QueryParameterBindingsVersions { get; } =
        [QueryParameterBindingsVersion, .. QueryFamilyTypesVersions];

    public static IReadOnlyList<int> ReadOperationsVersions { get; } =
        [ReadOperationsVersion, .. QueryParameterBindingsVersions];

    public static IReadOnlyList<int> QueryElementPredicatesVersions { get; } =
        [QueryElementPredicatesVersion, .. ReadOperationsVersions];

    public static IReadOnlyList<int> RunCSharpQueryVersions { get; } =
        [RunCSharpQueryVersion, .. QueryElementPredicatesVersions];

    public static IReadOnlyList<int> RunCSharpQueryPolicyV2Versions { get; } =
        [RunCSharpQueryPolicyV2Version, .. QueryElementPredicatesVersions];

    public static IReadOnlyList<int> GeneratedCSharpWriteVersions { get; } =
        [GeneratedCSharpWriteVersion, .. RunCSharpQueryPolicyV2Versions];

    /// <summary>Current advertisement. 29 replaces 27 and 28 the way 27 replaced 26.</summary>
    public static IReadOnlyList<int> CSharpPolicyV3Versions { get; } =
        [CSharpPolicyV3Version, .. QueryElementPredicatesVersions];

    /// <summary>
    /// Current advertisement. 30 adds the execution-context write contract. 29 stays advertised because read policy 3
    /// is identical on 29 and 30, so a protocol-29 peer keeps CAP-0020. Generated write is 30 only. 26 to 28 stay unadvertised.
    /// </summary>
    public static IReadOnlyList<int> GeneratedCSharpWriteContextVersions { get; } =
        [GeneratedCSharpWriteContextVersion, .. CSharpPolicyV3Versions];

    /// <summary>
    /// Current advertisement. 31 adds CAP-0022 transient UI interaction on top of every protocol-30 guarantee. 30 and 29
    /// stay advertised so a protocol-30 or protocol-29 peer keeps what it already had.
    /// </summary>
    public static IReadOnlyList<int> UiInteractVersions { get; } =
        [UiInteractVersion, .. GeneratedCSharpWriteContextVersions];

    /// <summary>
    /// Current advertisement. 32 adds linked-model READ and INTERACT (ADR-0032) on top of every protocol-31 guarantee.
    /// 31 and every older version stay advertised so a protocol-31 peer keeps what it already had.
    /// </summary>
    public static IReadOnlyList<int> LinkedSelectionVersions { get; } =
        [LinkedSelectionVersion, .. UiInteractVersions];

    /// <summary>
    /// Current advertisement. 33 replaces write policy 5 with write policy 7 (ADR-0033). 32 and every older version stay
    /// advertised for READ and INTERACT. Generated write is 33 only.
    /// </summary>
    public static IReadOnlyList<int> LinkedExecutionContextVersions { get; } =
        [LinkedExecutionContextVersion, .. LinkedSelectionVersions];

    /// <summary>
    /// Current advertisement. 34 adds working-set capture on top of every protocol-33 guarantee. 33 and every older
    /// version stay advertised. A host advertises 34 only when the working-set service is composed with that prefix.
    /// </summary>
    public static IReadOnlyList<int> WorkingSetsVersions { get; } =
        [WorkingSetsVersion, .. LinkedExecutionContextVersions];

    public static IReadOnlyList<int> WorkingSetDropVersions { get; } =
        [WorkingSetDropVersion, .. WorkingSetsVersions];

    public static IReadOnlyList<int> SupportedVersions { get; } =
        [WorkingSetSelectVersion, .. WorkingSetDropVersions];

    public static bool SupportsGetContext(int version) =>
        version is GetContextVersion
            or QueryElementsVersion
            or GetElementsVersion
            or DescribeParametersVersion
            or GetParameterValuesVersion
            or GetMepTopologyVersion
            or PreviewParameterUpdatesVersion
            or RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsQueryElements(int version) =>
        version is QueryElementsVersion
            or GetElementsVersion
            or DescribeParametersVersion
            or GetParameterValuesVersion
            or GetMepTopologyVersion
            or PreviewParameterUpdatesVersion
            or RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsGetElements(int version) =>
        version is GetElementsVersion
            or DescribeParametersVersion
            or GetParameterValuesVersion
            or GetMepTopologyVersion
            or PreviewParameterUpdatesVersion
            or RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsDescribeParameters(int version) =>
        version is DescribeParametersVersion
            or GetParameterValuesVersion
            or GetMepTopologyVersion
            or PreviewParameterUpdatesVersion
            or RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsGetParameterValues(int version) =>
        version is GetParameterValuesVersion
            or GetMepTopologyVersion
            or PreviewParameterUpdatesVersion
            or RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsGetMepTopology(int version) =>
        version is GetMepTopologyVersion
            or PreviewParameterUpdatesVersion
            or RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsPreviewParameterUpdates(int version) =>
        version is PreviewParameterUpdatesVersion
            or RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsRequestParameterUpdateReview(int version) =>
        version is RequestParameterUpdateReviewVersion
            or ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsApplyParameterUpdates(int version) =>
        version is ApplyParameterUpdatesVersion
            or GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsGetWarnings(int version) =>
        version is GetWarningsVersion
            or ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsContextDocumentId(int version) =>
        version is ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsActiveViewUnfilteredQuery(int version) =>
        version is ContextDocumentIdentityVersion
            or GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsGetSelection(int version) =>
        version is GetSelectionVersion
            or PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsPreviewMepDevicePlacements(int version) =>
        version is PreviewMepDevicePlacementsVersion
            or RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsRequestMepDevicePlacementReview(int version) =>
        version is RequestMepDevicePlacementReviewVersion
            or ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsApplyMepDevicePlacements(int version) =>
        version is ApplyMepDevicePlacementsVersion
            or GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsGetRoomLayouts(int version) =>
        version is GetRoomLayoutsVersion
            or GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsGetMepDeviceTypes(int version) =>
        version is GetMepDeviceTypesVersion
            or PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsPreviewRoomPatternPlacements(int version) =>
        version is PreviewRoomPatternPlacementsVersion
            or ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsReadSpatialRooms(int version) =>
        version is ReadSpatialRoomsVersion
            or LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsLinkedRoomPatternPreview(int version) =>
        version is LinkedRoomPatternPreviewVersion
            or QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsQueryFamilyTypes(int version) =>
        version is QueryFamilyTypesVersion
            or QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsQueryParameterBindings(int version) =>
        version is QueryParameterBindingsVersion
            or ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsReadOperations(int version) =>
        version is ReadOperationsVersion
            or QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsQueryElementPredicates(int version) =>
        version is QueryElementPredicatesVersion
            or RunCSharpQueryVersion
            or RunCSharpQueryPolicyV2Version
            or GeneratedCSharpWriteVersion
            or CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    /// <summary>
    /// 29 to 34 carry CAP-0020: read policy 3 on 29 to 31, read policy 6 on 32, 33 and 34. Protocols 27 and 28 promised
    /// policy 2, which current binaries no longer provide.
    /// </summary>
    public static bool SupportsRunCSharpQuery(int version) =>
        version is CSharpPolicyV3Version
            or GeneratedCSharpWriteContextVersion
            or UiInteractVersion
            or LinkedSelectionVersion
            or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    /// <summary>
    /// True for 33 and 34, which carry write policy 7 with the linked execution context (ADR-0033). 30, 31 and 32 promised
    /// write policy 5, 29 write policy 4 and 28 write policy 1. Current binaries provide none of them, so generated write is
    /// refused on those connections before any execution. Protocol 34 keeps this predicate by explicit membership.
    /// </summary>
    public static bool SupportsGeneratedCSharpWrite(int version) =>
        version is LinkedExecutionContextVersion or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    /// <summary>True for 31, 32, 33 and 34. CAP-0022 transient UI interaction is never offered under an older number.</summary>
    public static bool SupportsUiInteract(int version) =>
        version is UiInteractVersion or LinkedSelectionVersion or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    /// <summary>
    /// True for 32, 33 and 34. The optional linked selection fields of <c>revit.get_selection</c> and <c>revit.ui_interact</c>,
    /// and read policy 6, are never offered under an older number.
    /// </summary>
    public static bool SupportsLinkedSelection(int version) =>
        version is LinkedSelectionVersion or LinkedExecutionContextVersion
            or WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    /// <summary>True for 34 and 35. Working-set capture and release are never offered under an older number.</summary>
    public static bool SupportsWorkingSets(int version) =>
        version is WorkingSetsVersion or WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsWorkingSetDrop(int version) => version is WorkingSetDropVersion or WorkingSetSelectVersion;

    public static bool SupportsWorkingSetSelect(int version) => version == WorkingSetSelectVersion;

    /// <summary>CAP-0020 read policy of connections negotiated at 29 to 31 (and the default).</summary>
    public const int ReadPolicyVersion = 3;

    /// <summary>CAP-0020 read policy 6 (ADR-0032, BRIDGE-0028): policy 3 plus the trusted <c>linkedElementRef</c> entry parameter.</summary>
    public const int LinkedReadPolicyVersion = 6;

    /// <summary>
    /// The read policy <c>revit.run_csharp_query</c> runs under, decided from the negotiated protocol version alone.
    /// Protocols 32, 33 and 34 run policy 6. Policy 8 is selected only by <c>revit.capture_working_set</c>. Every older
    /// or unknown version keeps policy 3.
    /// </summary>
    public static int ReadPolicyFor(int negotiatedVersion) =>
        SupportsLinkedSelection(negotiatedVersion) ? LinkedReadPolicyVersion : ReadPolicyVersion;
}