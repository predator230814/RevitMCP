using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.WorkingSets;

/// <summary>
/// Fresh resolution of a stored working set. A miss does not rebind to another element, link instance, or fingerprint.
/// </summary>
internal static class WorkingSetReuseGuard
{
    public static WorkingSetReuseFailure? Reject(
        IReadOnlyList<string> hostMembers,
        IReadOnlyList<string> linkedMembers,
        Func<string, bool> hostExists,
        LinkedElementResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(hostExists);
        ArgumentNullException.ThrowIfNull(resolver);
        string? reason = null;
        var failing = 0;
        foreach (var member in hostMembers)
        {
            if (hostExists(member))
            {
                continue;
            }

            reason ??= "host_element_not_found";
            failing++;
        }

        foreach (var member in linkedMembers)
        {
            var outcome = resolver.Resolve(member).Outcome;
            if (outcome == LinkedResolveOutcome.Resolved)
            {
                continue;
            }

            reason ??= Reason(outcome);
            failing++;
        }

        return failing == 0 ? null : new WorkingSetReuseFailure(reason ?? "linked_element_not_found", failing);
    }

    public static string Reason(LinkedResolveOutcome outcome)
    {
        return outcome switch
        {
            LinkedResolveOutcome.LinkNotFound => "link_not_found",
            LinkedResolveOutcome.LinkNotLoaded => "link_not_loaded",
            LinkedResolveOutcome.LinkSourceChanged => "link_source_changed",
            LinkedResolveOutcome.ElementType => "linked_element_type",
            LinkedResolveOutcome.NestedLink => "linked_nested_link",
            LinkedResolveOutcome.ReferenceUnavailable => "linked_reference_unavailable",
            LinkedResolveOutcome.Malformed => "linked_reference_unavailable",
            _ => "linked_element_not_found",
        };
    }
}

internal readonly record struct WorkingSetReuseFailure(string Reason, int FailingCount);
