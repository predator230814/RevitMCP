namespace BimIt.Revit.Contracts;

/// <summary>
/// Single contractual source for the CAP-0021 generated-write source ceiling.
/// <c>CompilerProtocol.MaxGeneratedWriteSourceCharacters</c> and the MCP source limit both use this value.
/// The Server does not reference the Compiler assembly.
/// </summary>
#if COMPILER_LINKED_BOUNDS
internal
#else
public
#endif
static class GeneratedCSharpWriteSourceBounds
{
    public const int MaxCharacters = 32_000;
}
