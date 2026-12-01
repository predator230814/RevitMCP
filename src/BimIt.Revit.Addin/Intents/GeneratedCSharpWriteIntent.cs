using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Compiler;

namespace BimIt.Revit.Addin.Intents;

internal sealed class GeneratedCSharpWriteIntent
{
    public required string Source { get; init; }

    public required string SourceSha256 { get; init; }

    public required byte[] AssemblyBytes { get; init; }

    public required int PolicyVersion { get; init; }

    public required RevitApiIdentity Api { get; init; }

    public required int ChangeGeneration { get; init; }

    public required string ScriptResult { get; init; }

    public required IReadOnlyList<string> Lines { get; init; }

    public required GeneratedWritePreview Preview { get; init; }
}
