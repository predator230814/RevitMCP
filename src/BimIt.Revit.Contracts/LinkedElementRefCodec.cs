namespace BimIt.Revit.Contracts;

/// <summary>
/// ADR-0032 opaque reference to one whole element of a loaded top-level Revit link, as seen from one host document.
/// The form is <c>le1.&lt;link_handle&gt;.&lt;linked_element_unique_id&gt;</c>.
/// <para>
/// <c>link_handle</c> is a session-scoped handle owned by the Addin. It names the exact link instance of the host
/// document and the source identity (version fingerprint) of the linked document at the time the reference was issued.
/// The handle is what distinguishes two instances of one linked model, whose element UniqueIds are identical, and what
/// refuses a reference after the linked model was replaced or saved again.
/// </para>
/// <para>
/// A linked reference is never a host <c>element_ref</c> (ADR-0006) and must never be accepted where one is expected.
/// Clients treat the whole value as opaque. This type is for the Addin and for validation only. It carries no path.
/// </para>
/// </summary>
public static class LinkedElementRefCodec
{
    public const string Prefix = "le1.";

    /// <summary>Handle length is fixed so that a malformed value is rejected before any Revit access.</summary>
    public const int HandleLength = 12;

    public const int MaxUniqueIdLength = 60;

    public static string Format(string linkHandle, string linkedElementUniqueId)
    {
        if (!IsSafeHandle(linkHandle))
        {
            throw new ArgumentException("The link handle is not well formed.", nameof(linkHandle));
        }

        if (!IsSafeUniqueId(linkedElementUniqueId))
        {
            throw new ArgumentException("The linked element UniqueId is not well formed.", nameof(linkedElementUniqueId));
        }

        return Prefix + linkHandle + "." + linkedElementUniqueId;
    }

    public static bool IsLinkedElementRef(string? value)
    {
        return value is not null && value.StartsWith(Prefix, StringComparison.Ordinal);
    }

    public static bool TryParse(string? value, out string linkHandle, out string linkedElementUniqueId)
    {
        linkHandle = "";
        linkedElementUniqueId = "";
        if (!IsLinkedElementRef(value))
        {
            return false;
        }

        var body = value![Prefix.Length..];
        if (body.Length <= HandleLength + 1 || body[HandleLength] != '.')
        {
            return false;
        }

        var handle = body[..HandleLength];
        var uniqueId = body[(HandleLength + 1)..];
        if (!IsSafeHandle(handle) || !IsSafeUniqueId(uniqueId))
        {
            return false;
        }

        linkHandle = handle;
        linkedElementUniqueId = uniqueId;
        return true;
    }

    public static bool IsSafeHandle(string? value)
    {
        return value is not null
            && value.Length == HandleLength
            && value.All(static character => char.IsAsciiHexDigitLower(character));
    }

    public static bool IsSafeUniqueId(string? value)
    {
        return value is not null
            && value.Length is >= 1 and <= MaxUniqueIdLength
            && value.All(static character => char.IsAsciiLetterOrDigit(character) || character == '-');
    }
}
