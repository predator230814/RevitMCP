namespace BimIt.Revit.Addin.Identity;

/// <summary>
/// Revit can hand out several .NET wrappers for one native document, so reference
/// equality is only a fast path. <c>Document.Equals</c> compares the native document.
/// </summary>
internal static class RevitDocumentIdentity
{
    public static bool Same(object? candidate, object? host)
    {
        if (ReferenceEquals(candidate, host))
        {
            return true;
        }

        return candidate is not null && host is not null && candidate.Equals(host);
    }
}
