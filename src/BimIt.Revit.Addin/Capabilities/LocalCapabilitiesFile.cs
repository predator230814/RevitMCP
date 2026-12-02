using System.IO;
using System.Text.Json;

namespace BimIt.Revit.Addin.Capabilities;

/// <summary>
/// Shared read of <c>%LOCALAPPDATA%\RevitMCP\capabilities.json</c>.
/// CAP-0020 and CAP-0021 keep their own enablement rules on top of this parse.
/// </summary>
internal static class LocalCapabilitiesFile
{
    public const int SchemaVersion = 1;

    public const string FileName = "capabilities.json";

    public const string QueryPropertyName = "csharp_query_enabled";

    public const string WritePropertyName = "csharp_write_enabled";

    internal readonly record struct ReadResult(
        bool Exists,
        bool WellFormed,
        int? SchemaVersion,
        bool? QueryEnabled,
        bool? WriteEnabled);

    public static string Combine(string? root)
    {
        var directory = string.IsNullOrWhiteSpace(root)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RevitMCP")
            : root;
        return Path.Combine(directory, FileName);
    }

    public static ReadResult Read(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new ReadResult(false, false, null, null, null);
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new ReadResult(true, false, null, null, null);
            }

            int? schema = null;
            bool? query = null;
            bool? write = null;
            var sawQuery = false;
            var sawWrite = false;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.NameEquals("schema_version"))
                {
                    if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out var version))
                    {
                        return Invalid(exists: true);
                    }

                    schema = version;
                    continue;
                }

                if (property.NameEquals(QueryPropertyName))
                {
                    if (!TryBoolean(property.Value, out var value))
                    {
                        return Invalid(exists: true);
                    }

                    query = value;
                    sawQuery = true;
                    continue;
                }

                if (property.NameEquals(WritePropertyName))
                {
                    if (!TryBoolean(property.Value, out var value))
                    {
                        return Invalid(exists: true);
                    }

                    write = value;
                    sawWrite = true;
                    continue;
                }

                return Invalid(exists: true);
            }

            return new ReadResult(true, true, schema, sawQuery ? query : null, sawWrite ? write : null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            var exists = true;
            try
            {
                exists = File.Exists(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return Invalid(exists);
        }
    }

    private static ReadResult Invalid(bool exists) => new(exists, false, null, null, null);

    private static bool TryBoolean(JsonElement value, out bool result)
    {
        if (value.ValueKind == JsonValueKind.True)
        {
            result = true;
            return true;
        }

        if (value.ValueKind == JsonValueKind.False)
        {
            result = false;
            return true;
        }

        result = false;
        return false;
    }
}
