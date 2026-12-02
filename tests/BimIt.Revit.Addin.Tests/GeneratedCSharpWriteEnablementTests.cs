using System.Text.Json;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Bridge;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class GeneratedCSharpWriteEnablementTests
{
    [Fact]
    public void Missing_file_is_enabled()
    {
        var store = new GeneratedCSharpWriteEnablementStore(NewRoot());
        var state = store.GetState();
        Assert.True(store.IsEnabled());
        Assert.True(state.Enabled);
        Assert.True(state.Available);
        Assert.Null(state.Error);
    }

    [Fact]
    public void Schema_1_without_the_write_key_is_enabled()
    {
        var root = NewRoot();
        Write(root, """{"schema_version":1,"csharp_query_enabled":false}""");
        var store = new GeneratedCSharpWriteEnablementStore(root);
        Assert.True(store.IsEnabled());
        Assert.False(new CSharpQueryEnablementStore(root).IsEnabled());
    }

    [Fact]
    public void Explicit_true_is_enabled_and_explicit_false_is_disabled()
    {
        var root = NewRoot();
        var store = new GeneratedCSharpWriteEnablementStore(root);
        Write(root, """{"schema_version":1,"csharp_write_enabled":true}""");
        Assert.True(store.IsEnabled());
        Write(root, """{"schema_version":1,"csharp_write_enabled":false}""");
        Assert.False(store.IsEnabled());
        Assert.Null(store.GetState().Error);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"schema_version":2,"csharp_write_enabled":true}""")]
    [InlineData("""{"schema_version":1,"csharp_write_enabled":"true"}""")]
    [InlineData("""{"schema_version":1,"csharp_write_enabled":true,"extra":1}""")]
    public void Invalid_configuration_stays_fail_closed_and_is_not_overwritten(string json)
    {
        var root = NewRoot();
        var path = Write(root, json);
        var store = new GeneratedCSharpWriteEnablementStore(root);
        Assert.False(store.IsEnabled());
        var state = store.SetEnabled(true);
        Assert.False(state.Enabled);
        Assert.Equal(GeneratedCSharpWriteEnablementStore.InvalidConfigurationMessage, state.Error);
        Assert.Equal(json, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(root, "*.tmp"));
    }

    [Fact]
    public void SetEnabled_persists_only_the_write_flag_and_keeps_the_query_flag()
    {
        var root = NewRoot();
        var store = new GeneratedCSharpWriteEnablementStore(root);
        var query = new CSharpQueryEnablementStore(root);

        var off = store.SetEnabled(false);
        Assert.False(off.Enabled);
        Assert.False(store.IsEnabled());
        Assert.False(query.IsEnabled());
        using (var created = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, GeneratedCSharpWriteEnablementStore.FileName))))
        {
            Assert.Equal(1, created.RootElement.GetProperty("schema_version").GetInt32());
            Assert.False(created.RootElement.GetProperty("csharp_write_enabled").GetBoolean());
            Assert.False(created.RootElement.TryGetProperty("csharp_query_enabled", out _));
        }

        Write(root, """{"schema_version":1,"csharp_query_enabled":true,"csharp_write_enabled":true}""");
        Assert.True(query.IsEnabled());
        var saved = store.SetEnabled(false);
        Assert.False(saved.Enabled);
        Assert.True(query.IsEnabled());
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, GeneratedCSharpWriteEnablementStore.FileName)));
        Assert.Equal(1, document.RootElement.GetProperty("schema_version").GetInt32());
        Assert.True(document.RootElement.GetProperty("csharp_query_enabled").GetBoolean());
        Assert.False(document.RootElement.GetProperty("csharp_write_enabled").GetBoolean());
        Assert.Empty(Directory.GetFiles(root, "*.tmp"));

        Assert.True(store.SetEnabled(true).Enabled);
        Assert.True(store.IsEnabled());
        Assert.True(query.IsEnabled());
    }

    [Fact]
    public void A_failed_write_reports_the_value_still_on_disk()
    {
        var root = NewRoot();
        var path = Write(root, """{"schema_version":1,"csharp_write_enabled":false}""");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            var store = new GeneratedCSharpWriteEnablementStore(root);
            var state = store.SetEnabled(true);
            Assert.False(state.Enabled);
            Assert.True(state.Available);
            Assert.Equal(GeneratedCSharpWriteEnablementStore.SaveFailedMessage, state.Error);
            Assert.Contains("false", File.ReadAllText(path), StringComparison.Ordinal);
            Assert.Empty(Directory.GetFiles(root, "*.tmp"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Default_on_passes_the_preview_gate_and_explicit_off_blocks_preview_and_apply_without_a_restart()
    {
        var root = NewRoot();
        var store = new GeneratedCSharpWriteEnablementStore(root);
        var service = Service(store);

        Assert.True(service.IsExecutionEnabled());
        Assert.False(store.SetEnabled(false).Enabled);
        Assert.False(service.IsExecutionEnabled());
        Assert.True(store.SetEnabled(true).Enabled);
        Assert.True(service.IsExecutionEnabled());

        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs"));
        var preview = source.IndexOf("Task<PreviewGeneratedCSharpWriteResult> PreviewAsync", StringComparison.Ordinal);
        var apply = source.IndexOf("ApplyApprovedLocally(", preview, StringComparison.Ordinal);
        Assert.True(preview >= 0 && apply > preview);
        Assert.True(source.IndexOf("if (!IsExecutionEnabled())", preview, StringComparison.Ordinal) < source.IndexOf("_compiler.CompileGeneratedCSharpWrite", preview, StringComparison.Ordinal));
        Assert.True(source.IndexOf("if (!IsExecutionEnabled())", apply, StringComparison.Ordinal) < source.IndexOf("revitApplication is not UIApplication", apply, StringComparison.Ordinal));
    }

    private static string RepoRoot()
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

        throw new InvalidOperationException("Repository root was not found.");
    }

    private static GeneratedCSharpWriteService Service(GeneratedCSharpWriteEnablementStore store)
    {
        return new GeneratedCSharpWriteService(
            new BridgeInstanceMetadata
            {
                InstanceId = "test",
                ProcessId = 1,
                ProcessStartTimeUtc = DateTimeOffset.UnixEpoch,
                WindowsSessionId = 1,
                RevitVersion = "2026",
                RevitBuild = "26.5.0.55",
                AddinVersion = "1.0.0.0",
            },
            store,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!);
    }

    private static string NewRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "revitmcp-write-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static string Write(string root, string json)
    {
        var path = Path.Combine(root, GeneratedCSharpWriteEnablementStore.FileName);
        File.WriteAllText(path, json);
        return path;
    }
}
