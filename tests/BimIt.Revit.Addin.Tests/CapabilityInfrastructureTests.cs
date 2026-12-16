using BimIt.Revit.Addin.Lifecycle;
using BimIt.Revit.Bridge;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class CapabilityInfrastructureTests
{
    [Fact]
    public void Capability_sources_do_not_create_transactions_or_read_revit_on_construction()
    {
        var directory = Path.Combine(FindRepoRoot(), "src", "BimIt.Revit.Addin", "Capabilities");
        var sources = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(sources);

        foreach (var source in sources)
        {
            var text = File.ReadAllText(source);
            var name = Path.GetFileName(source);
            if (name == "RevitApplyParameterMutation.cs")
            {
                Assert.Contains("new Transaction", text, StringComparison.Ordinal);
                Assert.Contains("RevitMCP Apply Parameter Updates", text, StringComparison.Ordinal);
            }
            else if (name == "RevitMepDevicePlacementMutation.cs")
            {
                Assert.Contains("new Transaction", text, StringComparison.Ordinal);
                Assert.Contains("BIM-IT Create MEP Device Placements", text, StringComparison.Ordinal);
            }
            else if (name == "RevitPatternMepPlacementMutation.cs")
            {
                Assert.DoesNotContain("new Transaction", text, StringComparison.Ordinal);
                Assert.Contains("BIM-IT Apply Room Pattern", text, StringComparison.Ordinal);
            }
            else if (name == "RevitPatternPlacementSession.cs")
            {
                Assert.Equal(1, text.Split("new Transaction").Length - 1);
                Assert.Contains("RevitPatternMepPlacementMutation.TransactionName", text, StringComparison.Ordinal);
            }
            else
            {
                Assert.DoesNotContain("new Transaction", text, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("new SubTransaction", text, StringComparison.Ordinal);
            Assert.DoesNotContain("new TransactionGroup", text, StringComparison.Ordinal);
            if (name.EndsWith("Service.cs", StringComparison.Ordinal))
            {
                Assert.Contains("EnqueueAsync", text, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("GetElementIds().Select", text, StringComparison.Ordinal);
            Assert.DoesNotContain("PathName", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Username", text, StringComparison.Ordinal);
            Assert.DoesNotContain("CloudPath", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Compatibility_element_id_helper_formats_without_arithmetic()
    {
        var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "BimIt.Revit.Addin", "Compatibility", "RevitElementIds.cs"));
        Assert.Contains("InvariantCulture", text, StringComparison.Ordinal);
        Assert.Contains(".Value", text, StringComparison.Ordinal);
        Assert.DoesNotContain("IntegerValue", text, StringComparison.Ordinal);
        Assert.DoesNotContain(" + ", text, StringComparison.Ordinal);
        Assert.DoesNotContain(" - ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Lifecycle_adapters_wire_dispatcher_backed_capability_into_bridge_start()
    {
        var adapters = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "BimIt.Revit.Addin", "Lifecycle", "RevitLifecycleAdapters.cs"));
        var coordinator = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "BimIt.Revit.Addin", "Lifecycle", "AddinLifecycleCoordinator.cs"));

        Assert.Contains("new RevitGetContextService(_dispatcher, metadata, _identity)", adapters, StringComparison.Ordinal);
        var context = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "BimIt.Revit.Addin", "Capabilities", "RevitGetContextService.cs"));
        Assert.Contains("_identity.GetId(document)", context, StringComparison.Ordinal);
        Assert.DoesNotContain("PathName", context, StringComparison.Ordinal);
        Assert.DoesNotContain("GetCloudModelPath", context, StringComparison.Ordinal);
        Assert.DoesNotContain("Username", context, StringComparison.Ordinal);
        Assert.Contains("new RevitQueryElementsService(_dispatcher, metadata, _identity, _parameterRefs)", adapters, StringComparison.Ordinal);
        Assert.Contains("new RevitGetElementsService(_dispatcher, metadata, _identity)", adapters, StringComparison.Ordinal);
        Assert.Contains("new RevitDescribeParametersService(_dispatcher, metadata, _identity, _parameterRefs)", adapters, StringComparison.Ordinal);
        Assert.Contains("new RevitGetParameterValuesService(_dispatcher, metadata, _identity, _parameterRefs)", adapters, StringComparison.Ordinal);
        Assert.Contains("new RevitGetMepTopologyService(_dispatcher, metadata, _identity)", adapters, StringComparison.Ordinal);
        Assert.Contains("new RevitPreviewParameterUpdatesService(_dispatcher, metadata, _identity, _parameterRefs, _intentStore)", adapters, StringComparison.Ordinal);
        Assert.Contains("StartAsync(metadata, _store, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates, getWarnings, getSelection, previewMepDevicePlacements, requestMepDevicePlacementReview, applyMepDevicePlacements, getRoomLayouts, getMepDeviceTypes, previewRoomPatternPlacements, readSpatialRooms, queryFamilyTypes, queryParameterBindings, readOperations, runCSharpQuery, generatedCSharpWrite, uiInteract, captureWorkingSet, cancellationToken)", adapters, StringComparison.Ordinal);
        Assert.Contains("new RevitGetSelectionService(_dispatcher, metadata, _identity)", adapters, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateCapability(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateQuery(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateGetElements(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateDescribeParameters(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateGetParameterValues(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateGetMepTopology(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreatePreviewParameterUpdates(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateRequestParameterUpdateReview(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateApplyParameterUpdates(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateGetWarnings(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("dispatcher.CreateGetSelection(metadata)", coordinator, StringComparison.Ordinal);
        Assert.Contains("_bridges.Start(metadata, capability, query, getElements, describeParameters, getParameterValues, getMepTopology, previewParameterUpdates, requestParameterUpdateReview, applyParameterUpdates, getWarnings, getSelection, previewMepDevicePlacements, requestMepDevicePlacementReview, applyMepDevicePlacements, getRoomLayouts, getMepDeviceTypes, previewRoomPatternPlacements, readSpatialRooms, queryFamilyTypes, queryParameterBindings, readOperations, runCSharpQuery, generatedCSharpWrite, uiInteract, captureWorkingSet, startup.Token)", coordinator, StringComparison.Ordinal);
        Assert.DoesNotContain("GetContextRequest", adapters, StringComparison.Ordinal);
        Assert.DoesNotContain("GetContextResult", adapters, StringComparison.Ordinal);
        Assert.DoesNotContain("GetContextRequest", coordinator, StringComparison.Ordinal);
        Assert.DoesNotContain("UIApplication", coordinator, StringComparison.Ordinal);
    }

    [Fact]
    public void Handshake_only_capability_is_still_created_before_bridge_start()
    {
        var events = new List<string>();
        var dispatchers = new NullCapabilityDispatcherFactory(events);
        var bridges = new RecordingBridgeFactory(events);
        var coordinator = new AddinLifecycleCoordinator(
            dispatchers,
            bridges,
            new FixedMetadataSource(),
            startupTimeout: TimeSpan.FromSeconds(2),
            shutdownTimeout: TimeSpan.FromSeconds(2));
        coordinator.Prepare(new RecordingBootstrapSubscription());

        coordinator.TryBootstrap(new LifecycleRevitRuntime("2026", "26.5.0.0"));

        Assert.Equal(AddinLifecycleState.Ready, coordinator.State);
        Assert.Null(bridges.LastCapability);
        Assert.Null(bridges.LastQuery);
        Assert.Null(bridges.LastGetElements);
        Assert.Null(bridges.LastDescribeParameters);
        Assert.Null(bridges.LastGetParameterValues);
        Assert.Null(bridges.LastPreviewParameterUpdates);
        Assert.Null(bridges.LastRequestParameterUpdateReview);
        Assert.Equal(new[] { "dispatcher.create", "capability.create", "query.create", "getelements.create", "describe.create", "getparametervalues.create", "getmep.create", "preview.create", "review.create", "apply.create", "warnings.create", "selection.create", "meppreview.create", "mepreview.create", "mepapply.create", "roomlayouts.create", "meptypes.create", "patternpreview.create", "spatialrooms.create", "familytypes.create", "parameterbindings.create", "readoperations.create", "csharpquery.create", "generatedcsharpwrite.create", "uiinteract.create", "workingset.create", "bridge.start", "registration.publish" }, events);
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate BimIt.Revit.sln from the test output directory.");
    }
}

internal sealed class NullCapabilityDispatcherFactory : ILifecycleDispatcherFactory
{
    private readonly List<string> _events;

    public NullCapabilityDispatcherFactory(List<string> events)
    {
        _events = events;
    }

    public ILifecycleDispatcher Create()
    {
        _events.Add("dispatcher.create");
        return new NullCapabilityDispatcher(_events);
    }
}

internal sealed class NullCapabilityDispatcher : ILifecycleDispatcher
{
    private readonly List<string> _events;

    public NullCapabilityDispatcher(List<string> events)
    {
        _events = events;
    }

    public void Stop() => _events.Add("dispatcher.stop");

    public void Dispose() => _events.Add("dispatcher.dispose");

    public IRevitCapabilityService? CreateCapability(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("capability.create");
        return null;
    }

    public IRevitQueryElementsService? CreateQuery(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("query.create");
        return null;
    }

    public IRevitGetElementsService? CreateGetElements(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("getelements.create");
        return null;
    }

    public IRevitDescribeParametersService? CreateDescribeParameters(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("describe.create");
        return null;
    }

    public IRevitGetParameterValuesService? CreateGetParameterValues(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("getparametervalues.create");
        return null;
    }

    public IRevitGetMepTopologyService? CreateGetMepTopology(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("getmep.create");
        return null;
    }

    public IRevitPreviewParameterUpdatesService? CreatePreviewParameterUpdates(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("preview.create");
        return null;
    }

    public IRevitRequestParameterUpdateReviewService? CreateRequestParameterUpdateReview(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("review.create");
        return null;
    }

    public IRevitApplyParameterUpdatesService? CreateApplyParameterUpdates(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("apply.create");
        return null;
    }

    public IRevitGetWarningsService? CreateGetWarnings(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("warnings.create");
        return null;
    }

    public IRevitGetSelectionService? CreateGetSelection(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("selection.create");
        return null;
    }

    public IRevitPreviewMepDevicePlacementsService? CreatePreviewMepDevicePlacements(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("meppreview.create");
        return null;
    }

    public IRevitRequestMepDevicePlacementReviewService? CreateRequestMepDevicePlacementReview(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("mepreview.create");
        return null;
    }

    public IRevitApplyMepDevicePlacementsService? CreateApplyMepDevicePlacements(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("mepapply.create");
        return null;
    }

    public IRevitGetRoomLayoutsService? CreateGetRoomLayouts(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("roomlayouts.create");
        return null;
    }

    public IRevitGetMepDeviceTypesService? CreateGetMepDeviceTypes(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("meptypes.create");
        return null;
    }

    public IRevitPreviewRoomPatternPlacementsService? CreatePreviewRoomPatternPlacements(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("patternpreview.create");
        return null;
    }

    public IRevitReadSpatialRoomsService? CreateReadSpatialRooms(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("spatialrooms.create");
        return null;
    }

    public IRevitQueryFamilyTypesService? CreateQueryFamilyTypes(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("familytypes.create");
        return null;
    }

    public IRevitQueryParameterBindingsService? CreateQueryParameterBindings(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("parameterbindings.create");
        return null;
    }

    public IRevitReadOperationsService? CreateReadOperations(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("readoperations.create");
        return null;
    }

    public IRevitRunCSharpQueryService? CreateRunCSharpQuery(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("csharpquery.create");
        return null;
    }

    public IRevitGeneratedCSharpWriteService? CreateGeneratedCSharpWrite(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("generatedcsharpwrite.create");
        return null;
    }

    public IRevitUiInteractService? CreateUiInteract(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("uiinteract.create");
        return null;
    }

    public IRevitCaptureWorkingSetService? CreateCaptureWorkingSet(BridgeInstanceMetadata metadata)
    {
        _ = metadata;
        _events.Add("workingset.create");
        return null;
    }
}
