using System.IO;
using System.Text;
using System.Text.Json;
using BimIt.Revit.Addin.Capabilities;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Local preference for controlled generated C# write (CAP-0021).
/// Shares <c>capabilities.json</c> with CAP-0020. A missing file or a valid schema-1 file
/// that omits <c>csharp_write_enabled</c> is enabled. Explicit false wins. Invalid configuration
/// stays fail-closed and is not overwritten.
/// </summary>
internal sealed class GeneratedCSharpWriteEnablementStore
{
    public const int SchemaVersion = LocalCapabilitiesFile.SchemaVersion;

    public const string FileName = LocalCapabilitiesFile.FileName;

    public const string EnabledPropertyName = LocalCapabilitiesFile.WritePropertyName;

    public const string InvalidConfigurationMessage =
        "Model changes stay off because the saved setting is invalid. It was not changed.";

    public const string SaveFailedMessage = "The setting could not be saved.";

    private readonly string _path;

    public GeneratedCSharpWriteEnablementStore(string? root = null)
    {
        _path = LocalCapabilitiesFile.Combine(root);
    }

    public bool IsEnabled() => GetState().Enabled;

    public GeneratedCSharpWriteEnablementState GetState()
    {
        var read = LocalCapabilitiesFile.Read(_path);
        if (!read.Exists)
        {
            return GeneratedCSharpWriteEnablementState.Ready(enabled: true);
        }

        if (!read.WellFormed || read.SchemaVersion != SchemaVersion)
        {
            return GeneratedCSharpWriteEnablementState.Failed(InvalidConfigurationMessage);
        }

        return GeneratedCSharpWriteEnablementState.Ready(read.WriteEnabled ?? true);
    }

    public GeneratedCSharpWriteEnablementState SetEnabled(bool enabled)
    {
        var read = LocalCapabilitiesFile.Read(_path);
        if (read.Exists && (!read.WellFormed || read.SchemaVersion != SchemaVersion))
        {
            return GeneratedCSharpWriteEnablementState.Failed(InvalidConfigurationMessage);
        }

        try
        {
            WriteAtomic(read.QueryEnabled, enabled);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var current = GetState();
            return new GeneratedCSharpWriteEnablementState(current.Enabled, current.Available, SaveFailedMessage);
        }

        return GeneratedCSharpWriteEnablementState.Ready(enabled);
    }

    private void WriteAtomic(bool? queryEnabled, bool writeEnabled)
    {
        var directory = Path.GetDirectoryName(_path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new IOException("The capabilities directory is missing.");
        }

        Directory.CreateDirectory(directory);
        var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, Serialize(queryEnabled, writeEnabled));
            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    private static string Serialize(bool? queryEnabled, bool writeEnabled)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schema_version", SchemaVersion);
            if (queryEnabled is bool query)
            {
                writer.WriteBoolean(LocalCapabilitiesFile.QueryPropertyName, query);
            }

            writer.WriteBoolean(EnabledPropertyName, writeEnabled);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}

internal readonly record struct GeneratedCSharpWriteEnablementState(bool Enabled, bool Available, string? Error)
{
    public static GeneratedCSharpWriteEnablementState Ready(bool enabled) => new(enabled, true, null);

    public static GeneratedCSharpWriteEnablementState Failed(string error) => new(false, true, error);
}
