using Xunit;

namespace BimIt.Revit.Contracts.Tests;

public sealed class BridgeProtocolTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Get_context_support_is_an_explicit_set(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsGetContext(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Query_elements_support_is_an_explicit_set(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsQueryElements(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Get_elements_support_is_an_explicit_set(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsGetElements(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Describe_parameters_support_is_an_explicit_set(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsDescribeParameters(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Get_parameter_values_support_is_an_explicit_set(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsGetParameterValues(version));
    }

    [Fact]
    public void Current_supported_versions_are_explicit_and_ordered()
    {
        Assert.Equal(36, BridgeProtocol.CurrentVersion);
        Assert.Equal(new[] { 1 }, BridgeProtocol.HandshakeOnlyVersions);
        Assert.Equal(new[] { 2, 1 }, BridgeProtocol.GetContextVersions);
        Assert.Equal(new[] { 3, 2, 1 }, BridgeProtocol.QueryElementsVersions);
        Assert.Equal(new[] { 4, 3, 2, 1 }, BridgeProtocol.GetElementsVersions);
        Assert.Equal(new[] { 5, 4, 3, 2, 1 }, BridgeProtocol.DescribeParametersVersions);
        Assert.Equal(new[] { 6, 5, 4, 3, 2, 1 }, BridgeProtocol.GetParameterValuesVersions);
        Assert.Equal(new[] { 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.GetMepTopologyVersions);
        Assert.Equal(new[] { 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.PreviewParameterUpdatesVersions);
        Assert.Equal(new[] { 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.RequestParameterUpdateReviewVersions);
        Assert.Equal(new[] { 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.ApplyParameterUpdatesVersions);
        Assert.Equal(new[] { 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.ContextDocumentIdentityVersions);
        Assert.Equal(new[] { 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.GetSelectionVersions);
        Assert.Equal(new[] { 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.PreviewMepDevicePlacementsVersions);
        Assert.Equal(new[] { 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.RequestMepDevicePlacementReviewVersions);
        Assert.Equal(new[] { 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.ApplyMepDevicePlacementsVersions);
        Assert.Equal(new[] { 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.GetRoomLayoutsVersions);
        Assert.Equal(new[] { 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.GetMepDeviceTypesVersions);
        Assert.Equal(new[] { 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.PreviewRoomPatternPlacementsVersions);
        Assert.Equal(new[] { 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.ReadSpatialRoomsVersions);
        Assert.Equal(new[] { 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.LinkedRoomPatternPreviewVersions);
        Assert.Equal(new[] { 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.QueryFamilyTypesVersions);
        Assert.Equal(new[] { 23, 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.QueryParameterBindingsVersions);
        Assert.Equal(new[] { 24, 23, 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.ReadOperationsVersions);
        Assert.Equal(new[] { 25, 24, 23, 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.QueryElementPredicatesVersions);
        Assert.Equal(new[] { 26, 25, 24, 23, 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, BridgeProtocol.RunCSharpQueryVersions);
        Assert.Equal(34, BridgeProtocol.WorkingSetsVersion);
        Assert.Equal(new[] { 34, 33, 32, 31, 30, 29 }.Concat(BridgeProtocol.QueryElementPredicatesVersions), BridgeProtocol.WorkingSetsVersions);
        Assert.Equal(new[] { 36, 35 }.Concat(BridgeProtocol.WorkingSetsVersions), BridgeProtocol.SupportedVersions);
        Assert.Equal(new[] { 30, 29 }.Concat(BridgeProtocol.QueryElementPredicatesVersions), BridgeProtocol.GeneratedCSharpWriteContextVersions);
        Assert.Equal(31, BridgeProtocol.UiInteractVersion);
        Assert.Equal(32, BridgeProtocol.LinkedSelectionVersion);
        Assert.Equal(33, BridgeProtocol.LinkedExecutionContextVersion);
        Assert.Equal(new[] { 33, 32, 31, 30, 29 }.Concat(BridgeProtocol.QueryElementPredicatesVersions), BridgeProtocol.LinkedExecutionContextVersions);
        Assert.Equal(new[] { 32, 31, 30, 29 }.Concat(BridgeProtocol.QueryElementPredicatesVersions), BridgeProtocol.LinkedSelectionVersions);
        Assert.Equal(new[] { 29 }.Concat(BridgeProtocol.QueryElementPredicatesVersions), BridgeProtocol.CSharpPolicyV3Versions);
        Assert.Equal(30, BridgeProtocol.GeneratedCSharpWriteContextVersion);
        Assert.Equal(new[] { 28, 27 }.Concat(BridgeProtocol.QueryElementPredicatesVersions), BridgeProtocol.GeneratedCSharpWriteVersions);
        Assert.DoesNotContain(27, BridgeProtocol.SupportedVersions);
        Assert.DoesNotContain(28, BridgeProtocol.SupportedVersions);
        Assert.Equal(29, BridgeProtocol.CSharpPolicyV3Version);
        Assert.DoesNotContain(26, BridgeProtocol.SupportedVersions);
        Assert.Equal(26, BridgeProtocol.RunCSharpQueryVersion);
        Assert.Equal(27, BridgeProtocol.RunCSharpQueryPolicyV2Version);
        Assert.Equal(28, BridgeProtocol.GeneratedCSharpWriteVersion);
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(26));
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(25));
        Assert.False(BridgeProtocol.SupportsRunCSharpQuery(27)); Assert.False(BridgeProtocol.SupportsRunCSharpQuery(28)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(29)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(30)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(31)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(32)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(33)); Assert.True(BridgeProtocol.SupportsRunCSharpQuery(34)); Assert.False(BridgeProtocol.SupportsRunCSharpQuery(37));
        Assert.True(BridgeProtocol.SupportsQueryElementPredicates(26));
        Assert.True(BridgeProtocol.SupportsReadOperations(26));
        Assert.Equal(24, BridgeProtocol.ReadOperationsVersion);
        Assert.Equal(25, BridgeProtocol.QueryElementPredicatesVersion);
        Assert.True(BridgeProtocol.SupportsReadOperations(24));
        Assert.True(BridgeProtocol.SupportsReadOperations(25));
        Assert.False(BridgeProtocol.SupportsReadOperations(23));
        Assert.True(BridgeProtocol.SupportsReadOperations(27)); Assert.True(BridgeProtocol.SupportsReadOperations(28)); Assert.True(BridgeProtocol.SupportsReadOperations(29)); Assert.True(BridgeProtocol.SupportsReadOperations(30)); Assert.True(BridgeProtocol.SupportsReadOperations(31)); Assert.True(BridgeProtocol.SupportsReadOperations(32)); Assert.True(BridgeProtocol.SupportsReadOperations(33)); Assert.True(BridgeProtocol.SupportsReadOperations(34)); Assert.False(BridgeProtocol.SupportsReadOperations(37));
        Assert.True(BridgeProtocol.SupportsQueryElementPredicates(25));
        Assert.False(BridgeProtocol.SupportsQueryElementPredicates(24));
        Assert.True(BridgeProtocol.SupportsQueryElementPredicates(27)); Assert.True(BridgeProtocol.SupportsQueryElementPredicates(28)); Assert.True(BridgeProtocol.SupportsQueryElementPredicates(29)); Assert.True(BridgeProtocol.SupportsQueryElementPredicates(30)); Assert.True(BridgeProtocol.SupportsQueryElementPredicates(31)); Assert.True(BridgeProtocol.SupportsQueryElementPredicates(32)); Assert.True(BridgeProtocol.SupportsQueryElementPredicates(33)); Assert.True(BridgeProtocol.SupportsQueryElementPredicates(34)); Assert.False(BridgeProtocol.SupportsQueryElementPredicates(37));
        Assert.Equal(new[] { BridgeProtocol.ReadOperationsVersion }.Concat(BridgeProtocol.QueryParameterBindingsVersions), BridgeProtocol.ReadOperationsVersions);
        Assert.Equal(new[] { BridgeProtocol.QueryParameterBindingsVersion }.Concat(BridgeProtocol.QueryFamilyTypesVersions), BridgeProtocol.QueryParameterBindingsVersions);
        Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(22));
        Assert.False(BridgeProtocol.SupportsQueryFamilyTypes(21));
        Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(23)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(24)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(25)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(27)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(28)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(29)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(30)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(31)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(32)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(33)); Assert.True(BridgeProtocol.SupportsQueryFamilyTypes(34)); Assert.False(BridgeProtocol.SupportsQueryFamilyTypes(37));
        Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(21));
        Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(22));
        Assert.False(BridgeProtocol.SupportsLinkedRoomPatternPreview(20));
        Assert.False(BridgeProtocol.SupportsLinkedRoomPatternPreview(19));
        Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(23)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(24)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(25)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(27)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(28)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(29)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(30)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(31)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(32)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(33)); Assert.True(BridgeProtocol.SupportsLinkedRoomPatternPreview(34)); Assert.False(BridgeProtocol.SupportsLinkedRoomPatternPreview(37));
        Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(21));
        Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(22));
        Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(23)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(24)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(25)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(27)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(28)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(29)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(30)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(31)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(32)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(33)); Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(34)); Assert.False(BridgeProtocol.SupportsPreviewRoomPatternPlacements(37));
        Assert.True(BridgeProtocol.SupportsReadSpatialRooms(20));
        Assert.False(BridgeProtocol.SupportsReadSpatialRooms(19));
        Assert.True(BridgeProtocol.SupportsReadSpatialRooms(21));
        Assert.True(BridgeProtocol.SupportsReadSpatialRooms(22));
        Assert.True(BridgeProtocol.SupportsReadSpatialRooms(23)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(24)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(25)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(27)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(28)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(29)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(30)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(31)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(32)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(33)); Assert.True(BridgeProtocol.SupportsReadSpatialRooms(34)); Assert.False(BridgeProtocol.SupportsReadSpatialRooms(37));
        Assert.False(BridgeProtocol.SupportsPreviewMepDevicePlacements(13));
        Assert.True(BridgeProtocol.SupportsPreviewMepDevicePlacements(14));
        Assert.False(BridgeProtocol.SupportsRequestMepDevicePlacementReview(14));
        Assert.True(BridgeProtocol.SupportsRequestMepDevicePlacementReview(15));
        Assert.False(BridgeProtocol.SupportsApplyMepDevicePlacements(15));
        Assert.True(BridgeProtocol.SupportsApplyMepDevicePlacements(16));
        Assert.True(BridgeProtocol.SupportsApplyMepDevicePlacements(17));
        Assert.True(BridgeProtocol.SupportsGetContext(17));
        Assert.True(BridgeProtocol.SupportsGetRoomLayouts(17));
        Assert.True(BridgeProtocol.SupportsGetRoomLayouts(18));
        Assert.True(BridgeProtocol.SupportsGetRoomLayouts(19));
        Assert.False(BridgeProtocol.SupportsGetRoomLayouts(16));
        Assert.True(BridgeProtocol.SupportsGetRoomLayouts(20)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(21)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(22)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(23)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(24)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(25)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(27)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(28)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(29)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(30)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(31)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(32)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(33)); Assert.True(BridgeProtocol.SupportsGetRoomLayouts(34)); Assert.False(BridgeProtocol.SupportsGetRoomLayouts(37));
        Assert.False(BridgeProtocol.SupportsGetMepDeviceTypes(17));
        Assert.True(BridgeProtocol.SupportsGetMepDeviceTypes(18));
        Assert.True(BridgeProtocol.SupportsGetMepDeviceTypes(19));
        Assert.False(BridgeProtocol.SupportsPreviewRoomPatternPlacements(18));
        Assert.True(BridgeProtocol.SupportsPreviewRoomPatternPlacements(19));
        Assert.True(BridgeProtocol.SupportsGetContext(18));
        Assert.True(BridgeProtocol.SupportsGetContext(19));
        Assert.True(BridgeProtocol.SupportsGetContext(20)); Assert.True(BridgeProtocol.SupportsGetContext(21)); Assert.True(BridgeProtocol.SupportsGetContext(22)); Assert.True(BridgeProtocol.SupportsGetContext(23)); Assert.True(BridgeProtocol.SupportsGetContext(24)); Assert.True(BridgeProtocol.SupportsGetContext(25)); Assert.True(BridgeProtocol.SupportsGetContext(27)); Assert.True(BridgeProtocol.SupportsGetContext(28)); Assert.True(BridgeProtocol.SupportsGetContext(29)); Assert.True(BridgeProtocol.SupportsGetContext(30)); Assert.True(BridgeProtocol.SupportsGetContext(31)); Assert.True(BridgeProtocol.SupportsGetContext(32)); Assert.True(BridgeProtocol.SupportsGetContext(33)); Assert.True(BridgeProtocol.SupportsGetContext(34)); Assert.False(BridgeProtocol.SupportsGetContext(37));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Get_mep_topology_support_includes_v7_through_v11(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsGetMepTopology(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Preview_parameter_updates_support_includes_v8_through_v11(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsPreviewParameterUpdates(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    [InlineData(7, false)]
    [InlineData(8, false)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Request_parameter_update_review_support_is_protocol_v9_through_v11(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsRequestParameterUpdateReview(version));
    }

    [Theory]
    [InlineData(10, false)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Get_warnings_support_is_protocol_v11_and_v12(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsGetWarnings(version));
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Context_document_id_is_a_v12_guarantee(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsContextDocumentId(version));
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Active_view_unfiltered_query_is_a_v12_guarantee(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsActiveViewUnfilteredQuery(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(12, false)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    [InlineData(22, true)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    public void Get_selection_support_is_protocol_v13_only(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsGetSelection(version));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(21, false)]
    [InlineData(22, false)]
    [InlineData(23, true)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    [InlineData(26, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, true)]
    [InlineData(33, true)]
    [InlineData(34, true)]
    [InlineData(37, false)]
    [InlineData(int.MaxValue, false)]
    public void Query_parameter_bindings_support_is_v23_and_v24(int version, bool expected)
    {
        Assert.Equal(expected, BridgeProtocol.SupportsQueryParameterBindings(version));
    }

    [Fact]
    public void Protocol_25_preserves_every_v24_capability_and_unknown_26_supports_nothing()
    {
        var supports = typeof(BridgeProtocol)
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(method => method.Name.StartsWith("Supports", StringComparison.Ordinal)
                && method.ReturnType == typeof(bool)
                && method.GetParameters() is [{ ParameterType: var type }] && type == typeof(int))
            .ToArray();
        Assert.Contains(supports, method => method.Name == nameof(BridgeProtocol.SupportsReadOperations));
        Assert.Contains(supports, method => method.Name == nameof(BridgeProtocol.SupportsQueryElementPredicates));
        Assert.Contains(supports, method => method.Name == nameof(BridgeProtocol.SupportsQueryParameterBindings));

        foreach (var method in supports)
        {
            bool At(int version) => (bool)method.Invoke(null, [version])!;
            if (method.Name == nameof(BridgeProtocol.SupportsRunCSharpQuery))
            {
                Assert.False(At(25));
                Assert.False(At(26));
                Assert.False(At(27), method.Name + " must not claim the retired policy-2 contract");
                Assert.False(At(28), method.Name + " must not claim the retired policy-2 contract");
                Assert.True(At(29));
                Assert.True(At(30), method.Name + " must be preserved on 30");
                Assert.True(At(31), method.Name + " must be preserved on 31");
                Assert.True(At(32), method.Name + " must be preserved on 32"); Assert.True(At(33), method.Name + " must be preserved on 33"); Assert.True(At(34), method.Name + " must be preserved on 34"); Assert.True(At(35)); Assert.True(At(36)); Assert.False(At(37), method.Name + " must not support unknown 37");
                Assert.False(At(0), method.Name + " must not support 0");
                continue;
            }

            if (method.Name == nameof(BridgeProtocol.SupportsLinkedSelection))
            {
                for (var version = 0; version <= 31; version++)
                {
                    Assert.False(At(version), method.Name + " is carried only by protocol 32, not " + version);
                }

                Assert.True(At(32));
                Assert.True(At(33), method.Name + " must be preserved on 33"); Assert.True(At(34), method.Name + " must be preserved on 34"); Assert.True(At(35)); Assert.True(At(36)); Assert.False(At(37), method.Name + " must not support unknown 37");
                continue;
            }

            if (method.Name == nameof(BridgeProtocol.SupportsUiInteract))
            {
                for (var version = 1; version <= 30; version++)
                {
                    Assert.False(At(version), method.Name + " must not be offered under older protocol " + version);
                }

                Assert.True(At(31));
                Assert.True(At(32), method.Name + " must be preserved on 32"); Assert.True(At(33), method.Name + " must be preserved on 33"); Assert.True(At(34), method.Name + " must be preserved on 34"); Assert.True(At(35)); Assert.True(At(36)); Assert.False(At(37), method.Name + " must not support unknown 37");
                Assert.False(At(0), method.Name + " must not support 0");
                continue;
            }

            if (method.Name == nameof(BridgeProtocol.SupportsGeneratedCSharpWrite))
            {
                Assert.False(At(25));
                Assert.False(At(26));
                Assert.False(At(27));
                Assert.False(At(28), method.Name + " must not claim the retired write policy 1 contract");
                Assert.False(At(29), method.Name + " must not claim write policy 4 without the execution context");
                Assert.False(At(30), method.Name + " must not claim retired write policy 5");
                Assert.False(At(31), method.Name + " must not claim retired write policy 5");
                Assert.False(At(32), method.Name + " must not claim retired write policy 5");
                Assert.True(At(33), method.Name + " is write policy 7");
                Assert.True(At(34), method.Name + " must be preserved on 34");
                Assert.True(At(35)); Assert.True(At(36)); Assert.False(At(37), method.Name + " must not support unknown 37");
                Assert.False(At(0), method.Name + " must not support 0");
                continue;
            }

            if (method.Name == nameof(BridgeProtocol.SupportsWorkingSetSelect))
            {
                Assert.False(At(35));
                Assert.True(At(36));
                Assert.False(At(37));
                continue;
            }

            if (method.Name == nameof(BridgeProtocol.SupportsWorkingSetDrop))
            {
                Assert.False(At(34));
                Assert.True(At(35)); Assert.True(At(36));
                Assert.False(At(37));
                continue;
            }

            if (method.Name == nameof(BridgeProtocol.SupportsWorkingSets))
            {
                for (var version = 0; version <= 33; version++)
                {
                    Assert.False(At(version), method.Name + " is protocol 34 only, not " + version);
                }

                Assert.True(At(34));
                Assert.True(At(35)); Assert.True(At(36)); Assert.False(At(37), method.Name + " must not support unknown 37");
                continue;
            }

            if (method.Name == nameof(BridgeProtocol.SupportsQueryElementPredicates))
            {
                Assert.False(At(24));
                Assert.True(At(25));
            }
            else if (method.Name == nameof(BridgeProtocol.SupportsReadOperations))
            {
                Assert.False(At(23));
                Assert.True(At(24));
                Assert.True(At(25), method.Name + " must be preserved on 25");
            }
            else if (method.Name == nameof(BridgeProtocol.SupportsQueryParameterBindings))
            {
                Assert.False(At(22));
                Assert.True(At(23), method.Name + " must be preserved on 23");
                Assert.True(At(24), method.Name + " must be preserved on 24");
                Assert.True(At(25), method.Name + " must be preserved on 25");
            }
            else
            {
                Assert.True(At(23), method.Name + " must support 23");
                Assert.True(At(24), method.Name + " must be preserved on 24");
                Assert.True(At(25), method.Name + " must be preserved on 25");
            }

            Assert.True(At(26), method.Name + " must be preserved on 26");
            Assert.True(At(27), method.Name + " must be preserved on 27");
            Assert.True(At(28), method.Name + " must be preserved on 28");
            Assert.True(At(29), method.Name + " must be preserved on 29");
            Assert.True(At(30), method.Name + " must be preserved on 30");
            Assert.True(At(31), method.Name + " must be preserved on 31"); Assert.True(At(32), method.Name + " must be preserved on 32"); Assert.True(At(33), method.Name + " must be preserved on 33"); Assert.True(At(34), method.Name + " must be preserved on 34"); Assert.True(At(35)); Assert.True(At(36)); Assert.False(At(37), method.Name + " must not support unknown 37");
            Assert.False(At(0), method.Name + " must not support 0");
        }
    }
}
