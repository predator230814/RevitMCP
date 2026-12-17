using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using BimIt.Revit.Server;
using Xunit;

namespace BimIt.Revit.Server.Tests;

public sealed class StdioServerProcessTests
{
    [Fact]
    public async Task Built_server_exposes_revit_get_context_over_stdio()
    {
        var command = ResolveServerCommand();
        if (command is null)
        {
            Assert.Fail("BimIt.Revit.Server executable was not copied next to the test output.");
            return;
        }

        await using var client = await McpClient.CreateAsync(
            new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = "RevitMCP.Server.Tests",
                Command = command.Value.FileName,
                Arguments = command.Value.Arguments,
                WorkingDirectory = AppContext.BaseDirectory,
                ShutdownTimeout = TimeSpan.FromSeconds(10)
            }));

        var tools = await client.ListToolsAsync();
        Assert.Equal(29, tools.Count);
        Assert.Equal(
            new[]
            {
                GeneratedCSharpWriteToolMetadata.ApplyName,
                ApplyMepDevicePlacementsToolMetadata.Name,
                ApplyParameterUpdatesToolMetadata.Name,
                CaptureWorkingSetToolMetadata.Name,
                DescribeParametersToolMetadata.Name,
                "revit_drop_working_set",
                GetContextToolMetadata.Name,
                GetElementsToolMetadata.Name,
                GetMepDeviceTypesToolMetadata.Name,
                GetMepTopologyToolMetadata.Name,
                GetParameterValuesToolMetadata.Name,
                GetRoomLayoutsToolMetadata.Name,
                GetSelectionToolMetadata.Name,
                GetWarningsToolMetadata.Name,
                LookupReadOperationsToolMetadata.Name,
                GeneratedCSharpWriteToolMetadata.PreviewName,
                PreviewMepDevicePlacementsToolMetadata.Name,
                PreviewParameterUpdatesToolMetadata.Name,
                PreviewRoomPatternPlacementsToolMetadata.Name,
                QueryElementsToolMetadata.Name,
                QueryFamilyTypesToolMetadata.Name,
                QueryParameterBindingsToolMetadata.Name,
                ReadOperationToolMetadata.Name,
                ReadSpatialRoomsToolMetadata.Name,
                RequestMepDevicePlacementReviewToolMetadata.Name,
                RequestParameterUpdateReviewToolMetadata.Name,
                RunCSharpQueryToolMetadata.Name,
                "revit_select_working_set",
                UiInteractToolMetadata.Name
            },
            tools.Select(tool => tool.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.Equal(
            new[]
            {
                "revit_apply_csharp_write",
                "revit_apply_mep_device_placements",
                "revit_apply_parameter_updates",
                "revit_capture_working_set",
                "revit_describe_parameters",
                "revit_drop_working_set",
                "revit_get_context",
                "revit_get_elements",
                "revit_get_mep_device_types",
                "revit_get_mep_topology",
                "revit_get_parameter_values",
                "revit_get_room_layouts",
                "revit_get_selection",
                "revit_get_warnings",
                "revit_lookup",
                "revit_preview_csharp_write",
                "revit_preview_mep_device_placements",
                "revit_preview_parameter_updates",
                "revit_preview_room_pattern_placements",
                "revit_query_elements",
                "revit_query_family_types",
                "revit_query_parameter_bindings",
                "revit_read",
                "revit_read_spatial_rooms",
                "revit_request_mep_device_placement_review",
                "revit_request_parameter_update_review",
                "revit_run_csharp_query",
                "revit_select_working_set",
                "revit_ui_interact"
            },
            tools.Select(tool => tool.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("handshake", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("revit.get_", StringComparison.Ordinal));
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("revit.query_", StringComparison.Ordinal));
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("revit.describe_", StringComparison.Ordinal));
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("revit.preview_", StringComparison.Ordinal));
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("revit.request_", StringComparison.Ordinal));
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("revit.apply_", StringComparison.Ordinal));
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("revit.run_", StringComparison.Ordinal));
        var csharp = Assert.Single(tools, tool => tool.Name == RunCSharpQueryToolMetadata.Name);
        Assert.Equal(RunCSharpQueryToolMetadata.Title, csharp.Title);
        Assert.True(csharp.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(csharp.ProtocolTool.Annotations?.OpenWorldHint);

        var capture = Assert.Single(tools, tool => tool.Name == CaptureWorkingSetToolMetadata.Name);
        Assert.Equal(CaptureWorkingSetToolMetadata.Title, capture.Title);
        Assert.False(capture.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(capture.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(capture.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(capture.ProtocolTool.Annotations?.OpenWorldHint);
        Assert.Contains("stores identities", capture.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("selection", capture.Description, StringComparison.OrdinalIgnoreCase);

        var uiInteract = Assert.Single(tools, tool => tool.Name == UiInteractToolMetadata.Name);
        Assert.False(uiInteract.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(uiInteract.ProtocolTool.Annotations?.DestructiveHint);
        Assert.True(uiInteract.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(uiInteract.ProtocolTool.Annotations?.OpenWorldHint);

        var getContext = Assert.Single(tools, tool => tool.Name == GetContextToolMetadata.Name);
        Assert.Equal(GetContextToolMetadata.Title, getContext.Title);
        Assert.True(getContext.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(getContext.ProtocolTool.Annotations?.OpenWorldHint);

        var query = Assert.Single(tools, tool => tool.Name == QueryElementsToolMetadata.Name);
        Assert.Equal(QueryElementsToolMetadata.Title, query.Title);
        Assert.Equal(QueryElementsToolMetadata.Description, query.Description);
        Assert.True(query.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(query.ProtocolTool.Annotations?.OpenWorldHint);

        var getElements = Assert.Single(tools, tool => tool.Name == GetElementsToolMetadata.Name);
        Assert.Equal(GetElementsToolMetadata.Title, getElements.Title);
        Assert.Equal(GetElementsToolMetadata.Description, getElements.Description);
        Assert.True(getElements.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(getElements.ProtocolTool.Annotations?.OpenWorldHint);

        var describe = Assert.Single(tools, tool => tool.Name == DescribeParametersToolMetadata.Name);
        Assert.Equal(DescribeParametersToolMetadata.Title, describe.Title);
        Assert.Equal(DescribeParametersToolMetadata.Description, describe.Description);
        Assert.True(describe.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(describe.ProtocolTool.Annotations?.OpenWorldHint);

        var getParameterValues = Assert.Single(tools, tool => tool.Name == GetParameterValuesToolMetadata.Name);
        Assert.Equal(GetParameterValuesToolMetadata.Title, getParameterValues.Title);
        Assert.Equal(GetParameterValuesToolMetadata.Description, getParameterValues.Description);
        Assert.True(getParameterValues.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(getParameterValues.ProtocolTool.Annotations?.OpenWorldHint);

        var getSelection = Assert.Single(tools, tool => tool.Name == GetSelectionToolMetadata.Name);
        Assert.Equal(GetSelectionToolMetadata.Title, getSelection.Title);
        Assert.Equal(GetSelectionToolMetadata.Description, getSelection.Description);
        Assert.True(getSelection.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(getSelection.ProtocolTool.Annotations?.OpenWorldHint);

        var getRoomLayouts = Assert.Single(tools, tool => tool.Name == GetRoomLayoutsToolMetadata.Name);
        Assert.True(getRoomLayouts.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(getRoomLayouts.ProtocolTool.Annotations?.OpenWorldHint);

        var lookup = Assert.Single(tools, tool => tool.Name == LookupReadOperationsToolMetadata.Name);
        Assert.Equal(LookupReadOperationsToolMetadata.Title, lookup.Title);
        Assert.Equal(LookupReadOperationsToolMetadata.Description, lookup.Description);
        Assert.Contains("does not describe the Revit API", lookup.Description, StringComparison.Ordinal);
        Assert.True(lookup.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(lookup.ProtocolTool.Annotations?.OpenWorldHint);
        Assert.Null(lookup.ProtocolTool.Annotations?.DestructiveHint);

        var read = Assert.Single(tools, tool => tool.Name == ReadOperationToolMetadata.Name);
        Assert.Equal(ReadOperationToolMetadata.Title, read.Title);
        Assert.Equal(ReadOperationToolMetadata.Description, read.Description);
        Assert.True(read.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(read.ProtocolTool.Annotations?.OpenWorldHint);
        Assert.Null(read.ProtocolTool.Annotations?.DestructiveHint);

        var getMepTopology = Assert.Single(tools, tool => tool.Name == GetMepTopologyToolMetadata.Name);
        Assert.Equal(GetMepTopologyToolMetadata.Title, getMepTopology.Title);
        Assert.Equal(GetMepTopologyToolMetadata.Description, getMepTopology.Description);
        Assert.True(getMepTopology.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(getMepTopology.ProtocolTool.Annotations?.OpenWorldHint);

        var preview = Assert.Single(tools, tool => tool.Name == PreviewParameterUpdatesToolMetadata.Name);
        Assert.Equal(PreviewParameterUpdatesToolMetadata.Title, preview.Title);
        Assert.Equal(PreviewParameterUpdatesToolMetadata.Description, preview.Description);
        Assert.False(preview.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(preview.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(preview.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(preview.ProtocolTool.Annotations?.OpenWorldHint);

        var review = Assert.Single(tools, tool => tool.Name == RequestParameterUpdateReviewToolMetadata.Name);
        Assert.Equal(RequestParameterUpdateReviewToolMetadata.Title, review.Title);
        Assert.Equal(RequestParameterUpdateReviewToolMetadata.Description, review.Description);
        Assert.False(review.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(review.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(review.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(review.ProtocolTool.Annotations?.OpenWorldHint);

        var mepPreview = Assert.Single(tools, tool => tool.Name == PreviewMepDevicePlacementsToolMetadata.Name);
        Assert.False(mepPreview.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(mepPreview.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(mepPreview.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(mepPreview.ProtocolTool.Annotations?.OpenWorldHint);

        var mepReview = Assert.Single(tools, tool => tool.Name == RequestMepDevicePlacementReviewToolMetadata.Name);
        Assert.False(mepReview.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(mepReview.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(mepReview.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(mepReview.ProtocolTool.Annotations?.OpenWorldHint);

        var mepApply = Assert.Single(tools, tool => tool.Name == ApplyMepDevicePlacementsToolMetadata.Name);
        Assert.False(mepApply.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.True(mepApply.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(mepApply.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(mepApply.ProtocolTool.Annotations?.OpenWorldHint);

        var csharpPreview = Assert.Single(tools, tool => tool.Name == GeneratedCSharpWriteToolMetadata.PreviewName);
        Assert.False(csharpPreview.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.False(csharpPreview.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(csharpPreview.ProtocolTool.Annotations?.OpenWorldHint);

        var csharpApply = Assert.Single(tools, tool => tool.Name == GeneratedCSharpWriteToolMetadata.ApplyName);
        Assert.False(csharpApply.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.True(csharpApply.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(csharpApply.ProtocolTool.Annotations?.OpenWorldHint);
        Assert.DoesNotContain(tools, tool => tool.Name is "create_family_instance" or "run_revit_api" or "run_csharp");

        var rejected = await client.CallToolAsync(
            GetElementsToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["document_id"] = "doc-1",
                ["element_refs"] = new[] { "ref-1" },
                ["projection"] = new Dictionary<string, object?> { ["fields"] = new[] { "name" } },
                ["unexpected"] = true
            });
        Assert.True(rejected.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(rejected.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, text, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", text, StringComparison.Ordinal);

        var missingRequired = await client.CallToolAsync(
            GetElementsToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["element_refs"] = new[] { "ref-1" },
                ["projection"] = new Dictionary<string, object?> { ["fields"] = new[] { "name" } }
            });
        Assert.True(missingRequired.IsError);
        var missingText = Assert.IsType<TextContentBlock>(Assert.Single(missingRequired.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, missingText, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", missingText, StringComparison.Ordinal);
        Assert.DoesNotContain("INVALID_INSPECTION", missingText, StringComparison.Ordinal);

        var malformedDescribe = await client.CallToolAsync(
            DescribeParametersToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["document_id"] = "doc-1",
                ["element_refs"] = new[] { "ref-1" },
                ["unexpected"] = true
            });
        Assert.True(malformedDescribe.IsError);
        var describeText = Assert.IsType<TextContentBlock>(Assert.Single(malformedDescribe.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, describeText, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", describeText, StringComparison.Ordinal);
        Assert.DoesNotContain("INVALID_PARAMETER_DISCOVERY", describeText, StringComparison.Ordinal);

        var malformedValues = await client.CallToolAsync(
            GetParameterValuesToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["document_id"] = "doc-1",
                ["reads"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["element_ref"] = "ref-1",
                        ["parameter_ref"] = "pref-1"
                    }
                },
                ["unexpected"] = true
            });
        Assert.True(malformedValues.IsError);
        var valuesText = Assert.IsType<TextContentBlock>(Assert.Single(malformedValues.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, valuesText, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", valuesText, StringComparison.Ordinal);
        Assert.DoesNotContain("INVALID_PARAMETER_READ", valuesText, StringComparison.Ordinal);

        var duplicatePairs = await client.CallToolAsync(
            GetParameterValuesToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["document_id"] = "doc-1",
                ["reads"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["element_ref"] = "e1",
                        ["parameter_ref"] = "p1"
                    },
                    new Dictionary<string, object?>
                    {
                        ["parameter_ref"] = "p1",
                        ["element_ref"] = "e1"
                    }
                }
            });
        Assert.True(duplicatePairs.IsError);
        var duplicateText = Assert.IsType<TextContentBlock>(Assert.Single(duplicatePairs.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, duplicateText, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", duplicateText, StringComparison.Ordinal);
        Assert.DoesNotContain("INVALID_PARAMETER_READ", duplicateText, StringComparison.Ordinal);

        var malformedTopology = await client.CallToolAsync(
            GetMepTopologyToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["document_id"] = "doc-1",
                ["seed_element_refs"] = new[] { "ref-1" },
                ["unexpected"] = true
            });
        Assert.True(malformedTopology.IsError);
        var topologyText = Assert.IsType<TextContentBlock>(Assert.Single(malformedTopology.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, topologyText, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", topologyText, StringComparison.Ordinal);
        Assert.DoesNotContain("INVALID_MEP_TOPOLOGY", topologyText, StringComparison.Ordinal);

        var malformedPreview = await client.CallToolAsync(
            PreviewParameterUpdatesToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["document_id"] = "doc-1",
                ["updates"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["element_ref"] = "ref-1",
                        ["parameter_ref"] = "pref-1",
                        ["value"] = new Dictionary<string, object?>
                        {
                            ["kind"] = "string",
                            ["value"] = new string('a', 513)
                        }
                    }
                }
            });
        Assert.True(malformedPreview.IsError);
        var previewText = Assert.IsType<TextContentBlock>(Assert.Single(malformedPreview.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, previewText, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", previewText, StringComparison.Ordinal);
        Assert.DoesNotContain("INVALID_PARAMETER_UPDATE_PREVIEW", previewText, StringComparison.Ordinal);
        Assert.DoesNotContain("revit.preview_parameter_updates", previewText, StringComparison.Ordinal);

        var malformedSelection = await client.CallToolAsync(
            GetSelectionToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["limit"] = 0
            });
        Assert.True(malformedSelection.IsError);
        var selectionText = Assert.IsType<TextContentBlock>(Assert.Single(malformedSelection.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, selectionText, StringComparison.Ordinal);
        Assert.DoesNotContain("NO_REVIT_INSTANCE", selectionText, StringComparison.Ordinal);
        Assert.DoesNotContain("INVALID_SELECTION", selectionText, StringComparison.Ordinal);
        Assert.DoesNotContain("revit.get_selection", selectionText, StringComparison.Ordinal);

        var malformedReview = await client.CallToolAsync(
            RequestParameterUpdateReviewToolMetadata.Name,
            new Dictionary<string, object?>
            {
                ["instance_id"] = "only",
                ["intent_ref"] = "intent-ref",
                ["confirm"] = true
            });
        Assert.True(malformedReview.IsError);
        var reviewText = Assert.IsType<TextContentBlock>(Assert.Single(malformedReview.Content)).Text;
        Assert.Contains(McpToolErrorCodes.InvalidRequest, reviewText, StringComparison.Ordinal);
        Assert.DoesNotContain("revit.request_parameter_update_review", reviewText, StringComparison.Ordinal);
    }

    private static (string FileName, IList<string> Arguments)? ResolveServerCommand()
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "BimIt.Revit.Server.exe");
        if (File.Exists(exe))
        {
            return (exe, []);
        }

        var dll = Path.Combine(AppContext.BaseDirectory, "BimIt.Revit.Server.dll");
        if (File.Exists(dll))
        {
            return ("dotnet", [dll]);
        }

        return null;
    }
}
