using BimIt.Revit.Contracts;

namespace BimIt.Revit.Server;

internal static class InstanceTargetResolver
{
    public static TargetResolution Resolve(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return ResolveForGetContext(discovered, instanceId);
    }

    public static TargetResolution ResolveForGetContext(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsGetContextEligible);
    }

    public static TargetResolution ResolveForQueryElements(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsQueryElementsEligible);
    }

    public static TargetResolution ResolveForQueryElementPredicates(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsQueryElementPredicatesEligible);
    }

    public static TargetResolution ResolveForGetElements(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsGetElementsEligible);
    }

    public static TargetResolution ResolveForDescribeParameters(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsDescribeParametersEligible);
    }

    public static TargetResolution ResolveForGetParameterValues(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsGetParameterValuesEligible);
    }

    public static TargetResolution ResolveForGetMepTopology(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsGetMepTopologyEligible);
    }

    public static TargetResolution ResolveForGetWarnings(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsGetWarningsEligible);
    }

    public static TargetResolution ResolveForGetSelection(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsGetSelectionEligible);
    }

    public static TargetResolution ResolveForGetRoomLayouts(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsGetRoomLayoutsEligible);
    }

    public static TargetResolution ResolveForPreviewParameterUpdates(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsPreviewParameterUpdatesEligible);
    }

    public static bool IsGetContextEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsGetContext);
    }

    public static bool IsQueryElementsEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsQueryElements);
    }

    public static bool IsQueryElementPredicatesEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsQueryElementPredicates);
    }

    public static bool IsGetElementsEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsGetElements);
    }

    public static bool IsDescribeParametersEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsDescribeParameters);
    }

    public static bool IsGetParameterValuesEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsGetParameterValues);
    }

    public static bool IsGetMepTopologyEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsGetMepTopology);
    }

    public static bool IsGetWarningsEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsGetWarnings);
    }

    public static bool IsGetSelectionEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsGetSelection);
    }

    public static bool IsGetRoomLayoutsEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsGetRoomLayouts);
    }

    public static TargetResolution ResolveForQueryFamilyTypes(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsQueryFamilyTypes));
        }

        // An explicit id still reaches handshake. A ready v21 host then returns BRIDGE_PROTOCOL_INCOMPATIBLE.
        return ResolveExplicit(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
    }

    public static TargetResolution ResolveForQueryParameterBindings(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsQueryParameterBindings));
        }

        // An explicit id still reaches handshake. A ready v22 host then returns BRIDGE_PROTOCOL_INCOMPATIBLE.
        return ResolveExplicit(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
    }

    public static TargetResolution ResolveForRunCSharpQuery(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsRunCSharpQuery));
        }

        // An explicit id still reaches handshake. A ready protocol 25 host then returns BRIDGE_PROTOCOL_INCOMPATIBLE.
        return ResolveExplicit(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
    }

    public static TargetResolution ResolveForDropWorkingSet(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return instanceId is null
            ? ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsWorkingSetDrop))
            : ResolveExplicit(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
    }

    public static TargetResolution ResolveForSelectWorkingSet(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return instanceId is null
            ? ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsWorkingSetSelect))
            : ResolveExplicit(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
    }

    public static TargetResolution ResolveForUiInteract(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            var preferred = ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsUiInteract));
            if (preferred.Target is null
                && string.Equals(preferred.ErrorCode, McpToolErrorCodes.NoRevitInstance, StringComparison.Ordinal))
            {
                // Only older add-ins are running. Address one so the caller gets BRIDGE_PROTOCOL_INCOMPATIBLE, not "no Revit".
                return ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
            }

            return preferred;
        }

        // An explicit id still reaches handshake. An older ready host then returns BRIDGE_PROTOCOL_INCOMPATIBLE.
        return ResolveExplicit(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
    }

    public static TargetResolution ResolveForReadOperations(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return ResolveUnspecified(discovered, instance => IsEligible(instance, BridgeProtocol.SupportsReadOperations));
        }

        // An explicit id still reaches handshake. A ready protocol 23 host then returns BRIDGE_PROTOCOL_INCOMPATIBLE.
        return ResolveExplicit(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetContext));
    }

    public static TargetResolution ResolveForGetMepDeviceTypes(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsGetMepDeviceTypes));
    }

    public static TargetResolution ResolveForReadSpatialRooms(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsReadSpatialRooms));
    }

    public static TargetResolution ResolveForPreviewRoomPatternPlacements(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, instance => IsEligible(instance, BridgeProtocol.SupportsPreviewRoomPatternPlacements));
    }

    public static bool IsPreviewParameterUpdatesEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsPreviewParameterUpdates);
    }

    public static TargetResolution ResolveForRequestParameterUpdateReview(
        IReadOnlyList<DiscoveredInstance> discovered,
        string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return TargetResolution.Failure(
                McpToolErrorCodes.InstanceNotFound,
                ToolErrorMessages.InstanceNotFound);
        }

        return ResolveExplicit(discovered, instanceId, IsRequestParameterUpdateReviewEligible);
    }

    public static bool IsRequestParameterUpdateReviewEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsRequestParameterUpdateReview);
    }

    public static TargetResolution ResolveForApplyParameterUpdates(
        IReadOnlyList<DiscoveredInstance> discovered,
        string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return TargetResolution.Failure(
                McpToolErrorCodes.InstanceNotFound,
                ToolErrorMessages.InstanceNotFound);
        }

        return ResolveExplicit(discovered, instanceId, IsApplyParameterUpdatesEligible);
    }

    public static bool IsApplyParameterUpdatesEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsApplyParameterUpdates);
    }

    public static TargetResolution ResolveForPreviewMepDevicePlacements(IReadOnlyList<DiscoveredInstance> discovered, string? instanceId)
    {
        return Resolve(discovered, instanceId, IsPreviewMepDevicePlacementsEligible);
    }

    public static bool IsPreviewMepDevicePlacementsEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsPreviewMepDevicePlacements);
    }

    public static TargetResolution ResolveForRequestMepDevicePlacementReview(
        IReadOnlyList<DiscoveredInstance> discovered,
        string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return TargetResolution.Failure(
                McpToolErrorCodes.InstanceNotFound,
                ToolErrorMessages.InstanceNotFound);
        }

        return ResolveExplicit(discovered, instanceId, IsRequestMepDevicePlacementReviewEligible);
    }

    public static bool IsRequestMepDevicePlacementReviewEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsRequestMepDevicePlacementReview);
    }

    public static TargetResolution ResolveForApplyMepDevicePlacements(
        IReadOnlyList<DiscoveredInstance> discovered,
        string? instanceId)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        if (instanceId is null)
        {
            return TargetResolution.Failure(
                McpToolErrorCodes.InstanceNotFound,
                ToolErrorMessages.InstanceNotFound);
        }

        return ResolveExplicit(discovered, instanceId, IsApplyMepDevicePlacementsEligible);
    }

    public static bool IsApplyMepDevicePlacementsEligible(DiscoveredInstance instance)
    {
        return IsEligible(instance, BridgeProtocol.SupportsApplyMepDevicePlacements);
    }

    private static bool IsEligible(DiscoveredInstance instance, Func<int, bool> supportsCapability)
    {
        return instance.State == DiscoveryState.Ready
            && instance.Registration is not null
            && instance.Handshake is { } handshake
            && supportsCapability(handshake.SelectedProtocolVersion);
    }

    private static TargetResolution Resolve(
        IReadOnlyList<DiscoveredInstance> discovered,
        string? instanceId,
        Func<DiscoveredInstance, bool> isEligible)
    {
        ArgumentNullException.ThrowIfNull(discovered);

        if (instanceId is null)
        {
            return ResolveUnspecified(discovered, isEligible);
        }

        return ResolveExplicit(discovered, instanceId, isEligible);
    }

    private static TargetResolution ResolveUnspecified(
        IReadOnlyList<DiscoveredInstance> discovered,
        Func<DiscoveredInstance, bool> isEligible)
    {
        var eligible = discovered
            .Where(isEligible)
            .OrderBy(instance => instance.Registration!.InstanceId, StringComparer.Ordinal)
            .ToArray();

        if (eligible.Length == 0)
        {
            return TargetResolution.Failure(
                McpToolErrorCodes.NoRevitInstance,
                ToolErrorMessages.NoRevitInstance);
        }

        if (eligible.Length == 1)
        {
            return TargetResolution.Selected(eligible[0]);
        }

        return TargetResolution.Failure(
            McpToolErrorCodes.InstanceRequired,
            ToolErrorMessages.InstanceRequired,
            eligible.Select(ToCandidate).ToArray());
    }

    private static TargetResolution ResolveExplicit(
        IReadOnlyList<DiscoveredInstance> discovered,
        string instanceId,
        Func<DiscoveredInstance, bool> isEligible)
    {
        var match = discovered.FirstOrDefault(instance =>
            instance.Registration is not null
            && string.Equals(instance.Registration.InstanceId, instanceId, StringComparison.Ordinal));

        if (match is null)
        {
            return TargetResolution.Failure(
                McpToolErrorCodes.InstanceNotFound,
                ToolErrorMessages.InstanceNotFound);
        }

        if (!isEligible(match))
        {
            return TargetResolution.Failure(
                McpToolErrorCodes.InstanceUnavailable,
                ToolErrorMessages.InstanceUnavailable);
        }

        return TargetResolution.Selected(match);
    }

    private static InstanceCandidate ToCandidate(DiscoveredInstance instance)
    {
        var registration = instance.Registration!;
        return new InstanceCandidate
        {
            InstanceId = registration.InstanceId,
            RevitVersion = registration.RevitVersion,
            RevitBuild = registration.RevitBuild
        };
    }
}

internal sealed class TargetResolution
{
    private TargetResolution()
    {
    }

    public DiscoveredInstance? Target { get; private init; }

    public string? ErrorCode { get; private init; }

    public string? ErrorMessage { get; private init; }

    public IReadOnlyList<InstanceCandidate>? Candidates { get; private init; }

    public static TargetResolution Selected(DiscoveredInstance target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new TargetResolution { Target = target };
    }

    public static TargetResolution Failure(
        string errorCode,
        string errorMessage,
        IReadOnlyList<InstanceCandidate>? candidates = null)
    {
        return new TargetResolution
        {
            ErrorCode = errorCode,
            ErrorMessage = errorMessage,
            Candidates = candidates
        };
    }
}
