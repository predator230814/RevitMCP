using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.LinkedModel;

/// <summary>Whether a link instance of the host document can be read now.</summary>
internal enum LinkedLinkStatus
{
    /// <summary>No link instance with that UniqueId exists in the host document.</summary>
    NotFound,

    /// <summary>The link instance exists, but its linked document is not loaded.</summary>
    NotLoaded,

    Loaded,
}

/// <summary>
/// What is known about one link instance right now. <see cref="SourceFingerprint"/> identifies the linked source
/// content (document lineage, version, save count, and link type). It is empty unless the status is Loaded.
/// </summary>
internal sealed record LinkedLinkFacts(LinkedLinkStatus Status, string SourceFingerprint)
{
    public static LinkedLinkFacts Missing { get; } = new(LinkedLinkStatus.NotFound, "");
}

/// <summary>Classification of a linked element, as a selectable whole element.</summary>
internal enum LinkedElementKind
{
    NotFound,

    /// <summary>A model or annotation instance that can be selected as a whole.</summary>
    Element,

    ElementType,

    /// <summary>A link instance of the linked model. Nested links are out of scope.</summary>
    NestedLink,

    /// <summary>Revit cannot create a reference for the element.</summary>
    ReferenceUnavailable,
}

/// <summary>
/// The Revit facts the linked identity rules need, free of Revit types so every rule is unit-testable. The production
/// implementation is <c>RevitLinkedModelProbe</c>. It must never create or select a reference.
/// </summary>
internal interface ILinkedModelProbe
{
    /// <summary>ADR-0006 identity of the host document this probe reads.</summary>
    string HostDocumentId { get; }

    LinkedLinkFacts GetLink(string linkInstanceUniqueId);

    /// <summary>Classify an element of the loaded linked document of that instance. Call only for a Loaded link.</summary>
    LinkedElementKind Classify(string linkInstanceUniqueId, string linkedElementUniqueId);
}

/// <summary>The exact link a handle names: host document, link instance, and linked source identity.</summary>
internal sealed record LinkedLinkKey(string HostDocumentId, string LinkInstanceUniqueId, string SourceFingerprint);

/// <summary>
/// Process-lifetime handle table (ADR-0032). A handle is issued for one (host document, link instance, source
/// fingerprint). The same triple always gets the same handle, so a reference is deterministic. A handle is never reused
/// for a different triple. It dies with the Revit process, like a <c>document_id</c>.
/// </summary>
internal sealed class LinkedHandleRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<LinkedLinkKey, string> _byKey = [];
    private readonly Dictionary<string, LinkedLinkKey> _byHandle = new(StringComparer.Ordinal);
    private readonly Func<string> _newHandle;

    /// <summary>The one registry of this Revit process. Handles are process-lifetime, like <c>document_id</c>.</summary>
    public static LinkedHandleRegistry Shared { get; } = new();

    public LinkedHandleRegistry()
        : this(static () => Guid.NewGuid().ToString("N")[..LinkedElementRefCodec.HandleLength])
    {
    }

    public LinkedHandleRegistry(Func<string> newHandle)
    {
        ArgumentNullException.ThrowIfNull(newHandle);
        _newHandle = newHandle;
    }

    public string GetOrIssue(LinkedLinkKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (_gate)
        {
            if (_byKey.TryGetValue(key, out var existing))
            {
                return existing;
            }

            string handle;
            do
            {
                handle = _newHandle();
            }
            while (!LinkedElementRefCodec.IsSafeHandle(handle) || _byHandle.ContainsKey(handle));

            _byKey[key] = handle;
            _byHandle[handle] = key;
            return handle;
        }
    }

    public bool TryGet(string handle, out LinkedLinkKey key)
    {
        lock (_gate)
        {
            return _byHandle.TryGetValue(handle, out key!);
        }
    }
}

internal enum LinkedResolveOutcome
{
    /// <summary>The reference names a loaded link whose source is unchanged and an existing whole element.</summary>
    Resolved,

    Malformed,
    LinkNotFound,
    LinkNotLoaded,
    LinkSourceChanged,
    ElementNotFound,
    ElementType,
    NestedLink,
    ReferenceUnavailable,
}

/// <summary>The result of resolving one linked-element reference. Link fields are set for Resolved only.</summary>
internal readonly record struct LinkedResolution(
    LinkedResolveOutcome Outcome,
    string LinkInstanceUniqueId = "",
    string LinkedElementUniqueId = "")
{
    public bool IsResolved => Outcome == LinkedResolveOutcome.Resolved;
}

/// <summary>
/// ADR-0032 rules: issue a linked-element reference from a link instance and a linked element, and resolve one back.
/// A reference is never resolved against another host document, another link instance, or a linked source that is no
/// longer the one it was issued for. The resolver never creates or selects a Revit reference.
/// </summary>
internal sealed class LinkedElementResolver
{
    private readonly LinkedHandleRegistry _registry;
    private readonly ILinkedModelProbe _probe;

    public LinkedElementResolver(LinkedHandleRegistry registry, ILinkedModelProbe probe)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(probe);
        _registry = registry;
        _probe = probe;
    }

    /// <summary>
    /// Issue a reference for an element of a loaded link instance, or null when the link is not loaded or the ids are not
    /// representable. The caller has already proved the element belongs to that instance's linked document.
    /// </summary>
    public string? Issue(string linkInstanceUniqueId, string linkedElementUniqueId)
    {
        if (!LinkedElementRefCodec.IsSafeUniqueId(linkInstanceUniqueId)
            || !LinkedElementRefCodec.IsSafeUniqueId(linkedElementUniqueId))
        {
            return null;
        }

        var link = _probe.GetLink(linkInstanceUniqueId);
        if (link.Status != LinkedLinkStatus.Loaded || link.SourceFingerprint.Length == 0)
        {
            return null;
        }

        var handle = _registry.GetOrIssue(new LinkedLinkKey(_probe.HostDocumentId, linkInstanceUniqueId, link.SourceFingerprint));
        return LinkedElementRefCodec.Format(handle, linkedElementUniqueId);
    }

    public LinkedResolution Resolve(string? linkedElementRef)
    {
        if (!LinkedElementRefCodec.TryParse(linkedElementRef, out var handle, out var elementUniqueId))
        {
            return new LinkedResolution(LinkedResolveOutcome.Malformed);
        }

        // Unknown, or issued for another host document: the same answer, and nothing about the other document leaks.
        if (!_registry.TryGet(handle, out var key)
            || !string.Equals(key.HostDocumentId, _probe.HostDocumentId, StringComparison.Ordinal))
        {
            return new LinkedResolution(LinkedResolveOutcome.LinkNotFound);
        }

        var link = _probe.GetLink(key.LinkInstanceUniqueId);
        switch (link.Status)
        {
            case LinkedLinkStatus.NotFound:
                return new LinkedResolution(LinkedResolveOutcome.LinkNotFound);
            case LinkedLinkStatus.NotLoaded:
                return new LinkedResolution(LinkedResolveOutcome.LinkNotLoaded);
        }

        // Never silently resolve against a replaced or re-saved linked model.
        if (!string.Equals(link.SourceFingerprint, key.SourceFingerprint, StringComparison.Ordinal))
        {
            return new LinkedResolution(LinkedResolveOutcome.LinkSourceChanged);
        }

        var kind = _probe.Classify(key.LinkInstanceUniqueId, elementUniqueId);
        var outcome = kind switch
        {
            LinkedElementKind.Element => LinkedResolveOutcome.Resolved,
            LinkedElementKind.ElementType => LinkedResolveOutcome.ElementType,
            LinkedElementKind.NestedLink => LinkedResolveOutcome.NestedLink,
            LinkedElementKind.ReferenceUnavailable => LinkedResolveOutcome.ReferenceUnavailable,
            _ => LinkedResolveOutcome.ElementNotFound,
        };
        return outcome == LinkedResolveOutcome.Resolved
            ? new LinkedResolution(outcome, key.LinkInstanceUniqueId, elementUniqueId)
            : new LinkedResolution(outcome);
    }
}
