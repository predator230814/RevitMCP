using BimIt.Revit.Addin.Capabilities;

namespace BimIt.Revit.Addin.CSharpQuery;

internal sealed class CSharpQueryEnablementStore
{
    public const int SchemaVersion = LocalCapabilitiesFile.SchemaVersion;

    public const string FileName = LocalCapabilitiesFile.FileName;

    private readonly string _path;

    public CSharpQueryEnablementStore(string? root = null)
    {
        _path = LocalCapabilitiesFile.Combine(root);
    }

    public bool IsEnabled()
    {
        // CAP-0020 stays default-off. A shared csharp_write_enabled key does not enable the query.
        var read = LocalCapabilitiesFile.Read(_path);
        return read.WellFormed
            && read.SchemaVersion == SchemaVersion
            && read.QueryEnabled == true;
    }
}
