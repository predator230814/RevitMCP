using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.WorkingSets;

internal readonly record struct WorkingSetHostVisit(bool IsValid, string? UniqueId, bool OwnedByHost)
{
    public static WorkingSetHostVisit Null { get; } = new(false, null, false);
}

internal sealed class WorkingSetCaptureException : Exception
{
    public WorkingSetCaptureException(string code, string? reason, int failingCount)
        : base(code)
    {
        Code = code;
        Reason = reason;
        FailingCount = failingCount;
    }

    public string Code { get; }

    public string? Reason { get; }

    public int FailingCount { get; }
}

/// <summary>
/// Call-scoped staging for policy 8. Identity strings are copied here and are not inserted into the registry until
/// publication. A second invocation fails the call and stores nothing.
/// </summary>
internal sealed class WorkingSetCaptureStage
{
    private readonly List<string> _host = [];
    private readonly List<string> _linked = [];
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private bool _invoked;
    private string? _reason;
    private int _failing;

    public bool Invoked => _invoked;

    public bool Rejected => _failing > 0;

    public string? Reason => _reason;

    public int FailingCount => _failing;

    public IReadOnlyList<string> HostMembers => _host;

    public IReadOnlyList<string> LinkedMembers => _linked;

    public void Capture(
        IEnumerable<WorkingSetHostVisit>? host,
        IEnumerable<LinkedPairFacts>? linked,
        Action charge,
        LinkedElementResolver linkedResolver)
    {
        ArgumentNullException.ThrowIfNull(charge);
        ArgumentNullException.ThrowIfNull(linkedResolver);
        if (_invoked)
        {
            throw new WorkingSetCaptureException(WorkingSetCodes.CaptureRepeated, null, 0);
        }

        _invoked = true;
        if (host is null)
        {
            Note("host_element_not_found");
        }
        else
        {
            foreach (var visit in host)
            {
                charge();
                var decision = CSharpQueryElementRef.Decide(visit.IsValid, visit.UniqueId, visit.OwnedByHost);
                if (decision is CSharpQueryElementRef.NullElement or CSharpQueryElementRef.ForeignDocument)
                {
                    Note("host_element_not_found");
                    continue;
                }

                Add(_host, decision);
            }
        }

        if (linked is null)
        {
            Note("linked_reference_unavailable");
        }
        else
        {
            foreach (var facts in linked)
            {
                charge();
                var reason = LinkedReason(facts);
                if (reason is not null)
                {
                    Note(reason);
                    continue;
                }

                var issued = linkedResolver.Issue(facts.InstanceUniqueId!, facts.ElementUniqueId!);
                if (issued is null)
                {
                    Note("linked_reference_unavailable");
                    continue;
                }

                Add(_linked, issued);
            }
        }

        if (_failing > 0)
        {
            _host.Clear();
            _linked.Clear();
        }
    }

    internal static string? LinkedReason(LinkedPairFacts facts)
    {
        if (!facts.BothValid
            || string.IsNullOrEmpty(facts.InstanceUniqueId)
            || string.IsNullOrEmpty(facts.ElementUniqueId))
        {
            return "linked_reference_unavailable";
        }

        if (!facts.InstanceInHost)
        {
            return "link_not_found";
        }

        if (!facts.LinkLoaded)
        {
            return "link_not_loaded";
        }

        if (!facts.ElementInLinkedDocument)
        {
            return "linked_element_not_found";
        }

        return facts.Kind switch
        {
            LinkedElementKind.Element => null,
            LinkedElementKind.ElementType => "linked_element_type",
            LinkedElementKind.NestedLink => "linked_nested_link",
            LinkedElementKind.ReferenceUnavailable => "linked_reference_unavailable",
            _ => "linked_element_not_found",
        };
    }

    private void Add(List<string> target, string identity)
    {
        if (_seen.Add(identity))
        {
            target.Add(identity);
        }
    }

    private void Note(string reason)
    {
        _reason ??= reason;
        _failing++;
    }
}
