using System.Globalization;
using System.IO;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// Developer trace for the generated C# write preview. It is not shown in the approval pane.
/// </summary>
internal static class GeneratedCSharpWriteTrace
{
    public static void Write(string line)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RevitMCP");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "generated-csharp-write-preview.log"),
                DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                + " "
                + line
                + Environment.NewLine);
        }
        catch
        {
        }
    }
}
