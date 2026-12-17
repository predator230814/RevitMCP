using System.Text.Json;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Addin.UiInteraction;
using BimIt.Revit.Addin.WorkingSets;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class UiInteractLinkedValidatorTests
{
    private const string Linked1 = "le1.0123456789ab.wall-1";
    private const string Linked2 = "le1.ba9876543210.wall-1";

    private static UiInteractRequest Request(string action, string[]? hostRefs, string[]? linkedRefs, string? documentId = "doc")
        => new() { Action = action, DocumentId = documentId, ElementRefs = hostRefs, LinkedElementRefs = linkedRefs };

    [Fact]
    public void A_select_may_carry_only_linked_refs_which_are_collapsed_sorted_and_counted()
    {
        var validated = UiInteractRequestValidator.Validate(Request("select", null, [Linked2, Linked1, Linked2]));

        Assert.Empty(validated.Targets);
        Assert.Equal(new[] { Linked1, Linked2 }, validated.LinkedTargets);
        Assert.Equal(3, validated.LinkedRequestedCount);
        Assert.Equal(1, validated.LinkedDuplicateCount);
        Assert.True(validated.HasLinkedTargets);
    }

    [Fact]
    public void A_select_may_mix_host_and_linked_refs_without_merging_the_lists()
    {
        var validated = UiInteractRequestValidator.Validate(Request("select", ["h2", "h1"], [Linked1]));

        Assert.Equal(new[] { "h1", "h2" }, validated.Targets);
        Assert.Equal(new[] { Linked1 }, validated.LinkedTargets);
    }

    [Fact]
    public void A_host_only_request_has_no_linked_targets()
    {
        var validated = UiInteractRequestValidator.Validate(Request("select", ["h"], null));

        Assert.Empty(validated.LinkedTargets);
        Assert.False(validated.HasLinkedTargets);
    }

    [Theory]
    [InlineData("focus")]
    public void Focus_never_accepts_linked_refs(string action)
    {
        var error = Assert.Throws<BridgeException>(() =>
            UiInteractRequestValidator.Validate(Request(action, ["h"], [Linked1])));

        Assert.Equal(CapabilityErrorCodes.InvalidUiInteraction, error.ErrorCode);
    }

    [Fact]
    public void Clear_selection_takes_neither_list()
    {
        Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("clear_selection", null, [Linked1], null)));
        Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("clear_selection", ["h"], null, null)));
        Assert.NotNull(UiInteractRequestValidator.Validate(Request("clear_selection", null, null, null)));
    }

    [Fact]
    public void A_select_with_no_target_in_either_list_is_invalid()
    {
        Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("select", [], [])));
        Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("select", null, [])));
    }

    [Fact]
    public void Linked_selects_still_need_the_source_document()
    {
        Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("select", null, [Linked1], null)));
    }

    [Fact]
    public void The_bound_applies_to_both_lists_together_and_nothing_is_truncated()
    {
        var half = UiInteractBounds.MaxElementRefs / 2;
        var host = Enumerable.Range(0, half).Select(index => "h" + index).ToArray();
        var linked = Enumerable.Range(0, half).Select(index => "le1.0123456789ab.l" + index).ToArray();
        Assert.NotNull(UiInteractRequestValidator.Validate(Request("select", host, linked)));

        var error = Assert.Throws<BridgeException>(() =>
            UiInteractRequestValidator.Validate(Request("select", host, [.. linked, "le1.0123456789ab.extra"])));
        Assert.Equal(CapabilityErrorCodes.UiInteractionTooManyTargets, error.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void A_null_or_empty_linked_ref_is_invalid(string? value)
    {
        var request = new UiInteractRequest { Action = "select", DocumentId = "doc", LinkedElementRefs = new string?[] { value } };
        Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(request));
    }

    [Fact]
    public void An_over_long_linked_ref_is_invalid()
    {
        var tooLong = "le1.0123456789ab." + new string('a', UiInteractBounds.MaxElementRefLength);
        Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("select", null, [tooLong])));
    }
}

public sealed class UiInteractLinkedExecutorTests
{
    private const string Wall1 = "le1.0123456789ab.wall-1";
    private const string Wall2 = "le1.ba9876543210.wall-1";
    private const string Room1 = "le1.0123456789ab.room-1";

    private static SelectWorkingSetRequest Store(WorkingSetRegistry registry, string[] hosts, string[] links)
    {
        var owner = registry.Issue().Token!;
        var set = registry.Finish(owner, "doc", null, true, hosts, links).WorkingSet!;
        return new SelectWorkingSetRequest { DocumentId = "doc", SessionToken = owner, SetId = set.SetId };
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Admitted_members_survive_drop_and_replace_the_entire_selection(bool hasHost, bool hasLinks)
    {
        var registry = new WorkingSetRegistry();
        string[] hosts = hasHost ? ["h1"] : [];
        string[] links = hasLinks ? [Wall1, Wall2] : [];
        var request = Store(registry, hosts, links);
        var admitted = WorkingSetSelection.Admit(registry, request);
        Assert.Equal(WorkingSetRegistry.Ok, registry.Drop(request.SessionToken, "doc", request.SetId));
        Assert.Equal(WorkingSetCodes.NotFound, Assert.Throws<BridgeException>(() => WorkingSetSelection.Admit(registry, request)).ErrorCode);

        var host = new LinkedFakeHost("doc", hosts, links) { HostSelection = ["old"] };
        var result = UiInteractExecutor.Execute(host, admitted, "instance", reportTargetIdentities: false);
        Assert.Equal(hosts.Length, result.SelectedCount);
        Assert.Equal(links.Length, result.LinkedSelectedCount ?? 0);
        Assert.Equal(hosts, host.HostSelection.Order(StringComparer.Ordinal));
        Assert.Equal(links, host.LinkedSelection.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Admission_validates_owner_document_release_and_original_expiry()
    {
        var now = TimeSpan.Zero;
        var registry = new WorkingSetRegistry(() => now, () => DateTimeOffset.UnixEpoch + now, () => "ws1." + new string('1', 64));
        var request = Store(registry, ["h1"], []);
        string Error(string token, string document) => Assert.Throws<BridgeException>(() =>
            WorkingSetSelection.Admit(registry, new SelectWorkingSetRequest
            {
                SetId = request.SetId, DocumentId = document, SessionToken = token
            })).ErrorCode;
        Assert.Equal(WorkingSetCodes.NotFound, Error(registry.Issue().Token!, "doc"));
        Assert.Equal(WorkingSetCodes.DocumentMismatch, Error(request.SessionToken, "other"));
        now = WorkingSetRegistry.IdleLifetime - TimeSpan.FromSeconds(1);
        Assert.Single(WorkingSetSelection.Admit(registry, request).Targets);
        now = WorkingSetRegistry.IdleLifetime;
        Assert.Equal(WorkingSetCodes.Expired, Error(request.SessionToken, "doc"));

        var another = Store(registry, ["h2"], []);
        registry.Release(another.SessionToken);
        Assert.Equal(WorkingSetCodes.NotFound, Assert.Throws<BridgeException>(() => WorkingSetSelection.Admit(registry, another)).ErrorCode);
    }

    [Theory]
    [InlineData(0, false, CapabilityErrorCodes.InvalidUiInteraction)]
    [InlineData(2000, true, CapabilityErrorCodes.UiInteractionTooManyTargets)]
    public void Admission_rejects_out_of_range_combined_count(int hostCount, bool linked, string code)
    {
        var registry = new WorkingSetRegistry();
        var request = Store(registry, Enumerable.Range(0, hostCount).Select(i => "h" + i).ToArray(), linked ? [Wall1] : []);
        Assert.Equal(code, Assert.Throws<BridgeException>(() => WorkingSetSelection.Admit(registry, request)).ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Set_errors_protect_identities_and_preserve_previous_selection(bool stale)
    {
        var registry = new WorkingSetRegistry();
        var request = Store(registry, [], [Wall1]);
        var host = new LinkedFakeHost("doc", ["old"], stale ? [] : [Wall1])
        {
            HostSelection = ["old"], DropLinkedOnReplace = Wall1
        };
        var error = Assert.Throws<BridgeException>(() => UiInteractExecutor.Execute(host,
            WorkingSetSelection.Admit(registry, request), "instance", reportTargetIdentities: false));
        Assert.Equal(stale ? CapabilityErrorCodes.UiInteractionTargetsUnresolved : CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.DoesNotContain(Wall1, error.Details!.Value.GetRawText(), StringComparison.Ordinal);
        if (stale)
        {
            Assert.Equal(0, host.ReplaceCalls);
        }
        else
        {
            Assert.True(error.Details.Value.GetProperty("previous_selection_restored").GetBoolean());
        }
        Assert.Equal(new[] { "old" }, host.HostSelection);
    }

    private static UiInteractResult Execute(LinkedFakeHost host, string action, string[]? hostRefs, string[]? linkedRefs, string? document = "doc")
    {
        var request = new UiInteractRequest { Action = action, DocumentId = document, ElementRefs = hostRefs, LinkedElementRefs = linkedRefs };
        return UiInteractExecutor.Execute(host, UiInteractRequestValidator.Validate(request), "instance-1");
    }

    [Fact]
    public void A_linked_only_select_replaces_the_selection_and_reports_exact_linked_counts()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1, Wall2]) { HostSelection = ["h1"] };

        var result = Execute(host, "select", null, [Wall1, Wall2, Wall1]);

        Assert.Equal(UiInteractOutcomes.Selected, result.Outcome);
        Assert.Equal(0, result.UniqueCount);
        Assert.Equal(2, result.LinkedUniqueCount);
        Assert.Equal(2, result.LinkedSelectedCount);
        Assert.Equal(0, result.PreviousLinkedSelectedCount);
        Assert.Equal(1, result.PreviousSelectedCount);
        Assert.Equal(0, result.SelectedCount);
        Assert.Empty(host.HostSelection);
        Assert.Equal(new[] { Wall1, Wall2 }, host.LinkedSelection.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_mixed_select_keeps_the_two_lists_apart()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1", "h2"], linkedElements: [Wall1]);

        var result = Execute(host, "select", ["h1", "h2"], [Wall1]);

        Assert.Equal(2, result.SelectedCount);
        Assert.Equal(1, result.LinkedSelectedCount);
        Assert.Equal(new[] { "h1", "h2" }, host.HostSelection.Order(StringComparer.Ordinal));
        Assert.Equal(new[] { Wall1 }, host.LinkedSelection);
    }

    [Fact]
    public void Two_instances_with_the_same_element_unique_id_are_two_distinct_targets()
    {
        var host = new LinkedFakeHost("doc", linkedElements: [Wall1, Wall2]);

        var result = Execute(host, "select", null, [Wall1, Wall2]);

        Assert.Equal(2, result.LinkedUniqueCount);
        Assert.Equal(2, result.LinkedSelectedCount);
    }

    [Theory]
    [InlineData("LinkNotFound", UiInteractTargetReasons.LinkNotFound)]
    [InlineData("LinkNotLoaded", UiInteractTargetReasons.LinkNotLoaded)]
    [InlineData("LinkSourceChanged", UiInteractTargetReasons.LinkSourceChanged)]
    [InlineData("ElementNotFound", UiInteractTargetReasons.LinkedElementNotFound)]
    [InlineData("ElementType", UiInteractTargetReasons.LinkedElementType)]
    [InlineData("NestedLink", UiInteractTargetReasons.LinkedNestedLink)]
    [InlineData("ReferenceUnavailable", UiInteractTargetReasons.LinkedReferenceUnavailable)]
    [InlineData("Malformed", UiInteractTargetReasons.LinkedRefMalformed)]
    public void An_unresolvable_linked_target_rejects_the_whole_request_with_its_exact_reason_and_changes_nothing(string outcomeName, string reason)
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1]) { HostSelection = ["h1"] };
        host.LinkedOutcomes[Room1] = Enum.Parse<LinkedResolveOutcome>(outcomeName);

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", ["h1"], [Wall1, Room1]));

        Assert.Equal(CapabilityErrorCodes.UiInteractionTargetsUnresolved, error.ErrorCode);
        Assert.Equal(1, error.Details!.Value.GetProperty("reasons").GetProperty(reason).GetInt32());
        var target = error.Details.Value.GetProperty("targets")[0];
        Assert.Equal(Room1, target.GetProperty("linked_element_ref").GetString());
        Assert.Equal(reason, target.GetProperty("reason").GetString());
        Assert.Equal(0, host.ReplaceCalls);
        Assert.Equal(new[] { "h1" }, host.HostSelection);
        Assert.Empty(host.LinkedSelection);
    }

    [Fact]
    public void A_linked_reference_in_element_refs_is_refused_and_never_treated_as_a_host_element()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1]);

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", [Wall1], null));

        Assert.Equal(CapabilityErrorCodes.UiInteractionTargetsUnresolved, error.ErrorCode);
        Assert.Equal(1, error.Details!.Value.GetProperty("reasons").GetProperty(UiInteractTargetReasons.LinkedRefInElementRefs).GetInt32());
        Assert.Equal(0, host.HostResolveCalls);
        Assert.Equal(0, host.ReplaceCalls);
    }

    [Fact]
    public void A_host_element_ref_in_linked_element_refs_is_malformed_and_never_resolved()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1]);

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", null, ["h1"]));

        Assert.Equal(1, error.Details!.Value.GetProperty("reasons").GetProperty(UiInteractTargetReasons.LinkedRefMalformed).GetInt32());
        Assert.Equal(0, host.LinkedResolveCalls);
        Assert.Equal(0, host.ReplaceCalls);
    }

    [Fact]
    public void Host_and_linked_failures_are_reported_together_with_exact_counts()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1]);
        host.LinkedOutcomes[Room1] = LinkedResolveOutcome.LinkSourceChanged;

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", ["h1", "stale"], [Wall1, Room1]));

        var details = error.Details!.Value;
        Assert.Equal(4, details.GetProperty("requested_unique_count").GetInt32());
        Assert.Equal(2, details.GetProperty("unresolved_count").GetInt32());
        Assert.Equal(1, details.GetProperty("reasons").GetProperty(UiInteractTargetReasons.NotFound).GetInt32());
        Assert.Equal(1, details.GetProperty("reasons").GetProperty(UiInteractTargetReasons.LinkSourceChanged).GetInt32());
    }

    [Fact]
    public void A_document_mismatch_changes_nothing_and_resolves_nothing_linked()
    {
        var host = new LinkedFakeHost("doc-active", linkedElements: [Wall1]);

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", null, [Wall1], "doc-source"));

        Assert.Equal(CapabilityErrorCodes.DocumentContextChanged, error.ErrorCode);
        Assert.Equal(0, host.LinkedResolveCalls);
        Assert.Equal(0, host.ReplaceCalls);
    }

    [Fact]
    public void A_read_back_that_lost_a_linked_element_restores_the_previous_selection_and_fails()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1, Wall2])
        {
            HostSelection = ["h1"],
            DropLinkedOnReplace = Wall2,
        };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", null, [Wall1, Wall2]));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.Equal(2, error.Details!.Value.GetProperty("expected_linked_selected_count").GetInt32());
        Assert.Equal(1, error.Details.Value.GetProperty("observed_linked_selected_count").GetInt32());
        Assert.True(error.Details.Value.GetProperty("previous_selection_restored").GetBoolean());
        Assert.Equal(new[] { "h1" }, host.HostSelection);
        Assert.Empty(host.LinkedSelection);
    }

    [Fact]
    public void Extra_unsupported_content_in_the_read_back_fails_even_when_every_requested_ref_is_present()
    {
        var host = new LinkedFakeHost("doc", linkedElements: [Wall1]) { ExtraUnsupportedOnReplace = 1 };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", null, [Wall1]));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.Equal(2, error.Details!.Value.GetProperty("observed_linked_selected_count").GetInt32());
    }

    [Fact]
    public void A_restoration_that_cannot_be_verified_is_never_reported_as_restored()
    {
        var host = new LinkedFakeHost("doc", linkedElements: [Wall1, Wall2])
        {
            DropLinkedOnReplace = Wall2,
            RestoreVerified = false,
        };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", null, [Wall1, Wall2]));

        Assert.False(error.Details!.Value.GetProperty("previous_selection_restored").GetBoolean());
        Assert.Contains("could not be restored", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_restore_that_throws_is_reported_as_not_restored()
    {
        var host = new LinkedFakeHost("doc", linkedElements: [Wall1, Wall2])
        {
            DropLinkedOnReplace = Wall2,
            RestoreThrows = true,
        };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", null, [Wall1, Wall2]));

        Assert.False(error.Details!.Value.GetProperty("previous_selection_restored").GetBoolean());
    }

    [Fact]
    public void A_host_only_select_over_a_linked_selection_replaces_it_and_reports_what_was_replaced()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1]) { LinkedSelection = [Wall1] };

        var result = Execute(host, "select", ["h1"], null);

        Assert.Equal(1, result.SelectedCount);
        Assert.Empty(host.LinkedSelection);
        Assert.Equal(0, result.LinkedUniqueCount);
        Assert.Equal(0, result.LinkedSelectedCount);
        Assert.Equal(1, result.PreviousLinkedSelectedCount);
    }

    [Fact]
    public void A_host_only_select_over_a_host_selection_returns_exactly_the_legacy_result()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1", "h2"]) { HostSelection = ["h2"] };

        var result = Execute(host, "select", ["h1"], null);
        var json = JsonSerializer.SerializeToElement(result, ContractJson.Options);

        Assert.False(json.TryGetProperty("linked_unique_count", out _));
        Assert.False(json.TryGetProperty("linked_selected_count", out _));
        Assert.False(json.TryGetProperty("previous_linked_selected_count", out _));
    }

    [Fact]
    public void Clear_selection_removes_linked_content_and_verifies_it()
    {
        var host = new LinkedFakeHost("doc", hostElements: ["h1"], linkedElements: [Wall1])
        {
            HostSelection = ["h1"],
            LinkedSelection = [Wall1],
            OtherUnsupportedSelected = 2,
        };

        var result = Execute(host, "clear_selection", null, null, null);

        Assert.Equal(UiInteractOutcomes.Cleared, result.Outcome);
        Assert.Equal(3, result.PreviousLinkedSelectedCount);
        Assert.Equal(0, result.LinkedSelectedCount);
        Assert.Empty(host.HostSelection);
        Assert.Empty(host.LinkedSelection);
        Assert.Equal(0, host.OtherUnsupportedSelected);
    }

    [Fact]
    public void A_clear_that_leaves_linked_content_fails()
    {
        var host = new LinkedFakeHost("doc", linkedElements: [Wall1]) { LinkedSelection = [Wall1], KeepLinkedOnReplace = true };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "clear_selection", null, null, null));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
    }

    [Fact]
    public void A_host_without_linked_support_resolves_no_linked_target_and_changes_nothing()
    {
        // The default interface members: a host that does not implement linked support never selects linked content.
        var host = new HostOnlyHost();

        var error = Assert.Throws<BridgeException>(() => UiInteractExecutor.Execute(
            host,
            UiInteractRequestValidator.Validate(new UiInteractRequest { Action = "select", DocumentId = "doc", LinkedElementRefs = [Wall1] }),
            "instance-1"));

        Assert.Equal(CapabilityErrorCodes.UiInteractionTargetsUnresolved, error.ErrorCode);
        Assert.Equal(0, host.ReplaceCalls);
    }

    [Fact]
    public void The_linked_result_fields_use_the_published_names()
    {
        var host = new LinkedFakeHost("doc", linkedElements: [Wall1]);

        var json = JsonSerializer.SerializeToElement(Execute(host, "select", null, [Wall1]), ContractJson.Options);

        Assert.Equal(1, json.GetProperty("linked_unique_count").GetInt32());
        Assert.Equal(1, json.GetProperty("linked_selected_count").GetInt32());
        Assert.Equal(0, json.GetProperty("previous_linked_selected_count").GetInt32());
    }

    /// <summary>A host with no linked support at all: only the pre-C1 members exist.</summary>
    private sealed class HostOnlyHost : IUiInteractHost
    {
        public int ReplaceCalls { get; private set; }

        public string DocumentId => "doc";

        public int DocumentGeneration => 1;

        public UiSelectionSnapshot CaptureSelection() => new(new object(), 0);

        public IReadOnlySet<string> ReadSelectionRefs() => new HashSet<string>();

        public UiTargetKind Resolve(string elementRef) => UiTargetKind.NotFound;

        public void ReplaceSelection(IReadOnlyList<string> resolvedRefs) => ReplaceCalls++;

        public bool RestoreSelection(UiSelectionSnapshot snapshot) => true;

        public UiActiveView? ActiveView => null;

        public IReadOnlyList<string> VisibleInActiveView(IReadOnlyList<string> resolvedRefs) => [];

        public IReadOnlyList<string> ZoomActiveView(IReadOnlyList<string> visibleRefs) => [];
    }

    private sealed class LinkedFakeHost(string documentId, string[]? hostElements = null, string[]? linkedElements = null) : IUiInteractHost
    {
        private readonly HashSet<string> _hostElements = new(hostElements ?? [], StringComparer.Ordinal);
        private readonly HashSet<string> _linkedElements = new(linkedElements ?? [], StringComparer.Ordinal);

        public string DocumentId { get; } = documentId;

        public int DocumentGeneration => 1;

        public List<string> HostSelection { get; set; } = [];

        public List<string> LinkedSelection { get; set; } = [];

        public int OtherUnsupportedSelected { get; set; }

        public Dictionary<string, LinkedResolveOutcome> LinkedOutcomes { get; } = new(StringComparer.Ordinal);

        public string? DropLinkedOnReplace { get; init; }

        public int ExtraUnsupportedOnReplace { get; init; }

        public bool KeepLinkedOnReplace { get; init; }

        public bool RestoreVerified { get; init; } = true;

        public bool RestoreThrows { get; init; }

        public int ReplaceCalls { get; private set; }

        public int HostResolveCalls { get; private set; }

        public int LinkedResolveCalls { get; private set; }

        public UiSelectionSnapshot CaptureSelection() =>
            new(new State([.. HostSelection], [.. LinkedSelection], OtherUnsupportedSelected), HostSelection.Count);

        public IReadOnlySet<string> ReadSelectionRefs() => new HashSet<string>(HostSelection, StringComparer.Ordinal);

        public UiTargetKind Resolve(string elementRef)
        {
            HostResolveCalls++;
            return _hostElements.Contains(elementRef) ? UiTargetKind.Element : UiTargetKind.NotFound;
        }

        public LinkedResolution ResolveLinked(string linkedElementRef)
        {
            LinkedResolveCalls++;
            if (LinkedOutcomes.TryGetValue(linkedElementRef, out var outcome))
            {
                return new LinkedResolution(outcome);
            }

            return _linkedElements.Contains(linkedElementRef)
                ? new LinkedResolution(LinkedResolveOutcome.Resolved, "instance", linkedElementRef)
                : new LinkedResolution(LinkedResolveOutcome.LinkNotFound);
        }

        public LinkedSelectionReadout ReadLinkedSelection()
        {
            var whole = LinkedSelection.Order(StringComparer.Ordinal).ToList();
            return new LinkedSelectionReadout(whole, OtherUnsupportedSelected, new Dictionary<string, int>(), 0);
        }

        public void ReplaceSelection(IReadOnlyList<string> resolvedRefs) => ReplaceSelection(resolvedRefs, []);

        public void ReplaceSelection(IReadOnlyList<string> resolvedRefs, IReadOnlyList<string> resolvedLinkedRefs)
        {
            ReplaceCalls++;
            HostSelection = [.. resolvedRefs];
            if (!KeepLinkedOnReplace)
            {
                LinkedSelection = resolvedLinkedRefs.Where(item => item != DropLinkedOnReplace).ToList();
                OtherUnsupportedSelected = ExtraUnsupportedOnReplace;
            }
        }

        public bool RestoreSelection(UiSelectionSnapshot snapshot)
        {
            if (RestoreThrows)
            {
                throw new InvalidOperationException("restore failed");
            }

            if (RestoreVerified)
            {
                var state = (State)snapshot.Token;
                HostSelection = [.. state.Host];
                LinkedSelection = [.. state.Linked];
                OtherUnsupportedSelected = state.Other;
            }

            return RestoreVerified;
        }

        public UiActiveView? ActiveView => null;

        public IReadOnlyList<string> VisibleInActiveView(IReadOnlyList<string> resolvedRefs) => [];

        public IReadOnlyList<string> ZoomActiveView(IReadOnlyList<string> visibleRefs) => [];

        private sealed record State(List<string> Host, List<string> Linked, int Other);
    }
}
