using System.Text.Json;
using System.Text.Json.Nodes;
using BimIt.Revit.Assistant;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantWorkingSetAdmissionTests
{
    [Theory]
    [InlineData("revit_drop_working_set", true)]
    [InlineData("revit_select_working_set", false)]
    public void Existing_set_operations_require_exact_schema_and_hints(string name, bool destructive)
    {
        var published = ServerToolMetadata.Get(name);
        Assert.True(AssistantWorkingSetPolicy.TryCreate(published, out var tool, out var reason), reason);
        Assert.Equal(new[] { "set_id" }, tool!.Properties);
        Assert.False(AssistantWorkingSetPolicy.TryCreate(published with { DestructiveHint = !destructive }, out _, out _));
        Assert.False(AssistantWorkingSetPolicy.TryCreate(published with { IdempotentHint = null }, out _, out _));
        Assert.False(AssistantWorkingSetPolicy.TryCreate(published with { InputSchema = ServerToolMetadata.Get("revit_capture_working_set").InputSchema }, out _, out _));
        Assert.False(AssistantReadToolPolicy.TryCreate(published, out _, out _));
    }

    [Fact]
    public void Only_the_four_explicit_false_hints_and_the_exact_arguments_are_admitted()
    {
        var published = ServerToolMetadata.Get("revit_capture_working_set");
        Assert.True(AssistantWorkingSetPolicy.TryCreate(published, out var tool, out var reason), reason);
        Assert.Equal("revit_capture_working_set", tool!.Name);
        Assert.Equal(new[] { "source", "source_set_id" }, tool.Properties.Order(StringComparer.Ordinal));
        Assert.False(published.ReadOnlyHint);
        Assert.False(published.DestructiveHint);
        Assert.False(published.IdempotentHint);
        Assert.False(published.OpenWorldHint);

        foreach (var descriptor in new[]
        {
            published with { ReadOnlyHint = null },
            published with { DestructiveHint = null },
            published with { IdempotentHint = null },
            published with { OpenWorldHint = null },
            published with { IdempotentHint = true },
            published with { ReadOnlyHint = true },
            published with { Name = "revit_capture_working_set_v2" },
        })
        {
            Assert.False(AssistantWorkingSetPolicy.TryCreate(descriptor, out _, out _), descriptor.Name + " " + descriptor.IdempotentHint);
        }

        Assert.False(AssistantReadToolPolicy.TryCreate(published, out _, out _));
        Assert.False(AssistantUiInteractionPolicy.TryCreate(published, out _, out _));
        var interact = ServerToolMetadata.Get("revit_ui_interact");
        Assert.False(AssistantWorkingSetPolicy.TryCreate(interact, out _, out _));
    }

    [Fact]
    public void An_unknown_argument_is_rejected_and_the_source_only_shape_is_admitted()
    {
        var published = ServerToolMetadata.Get("revit_capture_working_set");
        var schema = JsonNode.Parse(published.InputSchema.GetRawText())!.AsObject();
        schema["properties"]!.AsObject().Remove("source_set_id");
        Assert.True(AssistantWorkingSetPolicy.TryCreate(
            published with { InputSchema = JsonSerializer.SerializeToElement(schema) },
            out var sourceOnly,
            out var reason), reason);
        Assert.Equal(new[] { "source" }, sourceOnly!.Properties.Order(StringComparer.Ordinal));

        schema["properties"]!.AsObject()["session_token"] = new JsonObject { ["type"] = "string" };
        Assert.False(AssistantWorkingSetPolicy.TryCreate(
            published with { InputSchema = JsonSerializer.SerializeToElement(schema) },
            out _,
            out _));
    }
}
