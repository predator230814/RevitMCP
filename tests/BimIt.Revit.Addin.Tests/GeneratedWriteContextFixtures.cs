using System.Reflection;
using System.Runtime.Loader;
using BimIt.Revit.Addin.GeneratedCSharpWrite;

namespace BimIt.Revit.Addin.Tests;

internal static class GeneratedWriteContextFixtures
{
    public const string ViewRef = "view-ref-level-1";

    public static GeneratedWriteContextSnapshot Snapshot(
        string documentId = "doc-a",
        string activeViewRef = ViewRef,
        string activeViewName = "Level 1",
        params string[] selected)
    {
        return GeneratedWriteContextSnapshot.Create(documentId, activeViewRef, activeViewName, selected);
    }
}

/// <summary>Resolves <c>RevitAPI</c> to the loadable stub so Revit types can be instantiated uninitialized.</summary>
internal static class RevitApiStubResolver
{
    private static int _registered;

    public static void Ensure()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1)
        {
            return;
        }

        AssemblyLoadContext.Default.Resolving += (_, name) =>
        {
            if (!string.Equals(name.Name, "RevitAPI", StringComparison.Ordinal))
            {
                return null;
            }

            var path = Path.Combine(AppContext.BaseDirectory, "revit-load", "RevitAPI.dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
    }
}
