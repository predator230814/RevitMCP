using System.Text.Json;
using BimIt.Revit.Addin.UiInteraction;
using BimIt.Revit.Bridge;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class UiInteractRequestValidatorTests
{
    [Fact]
    public void Select_collapses_duplicates_sorts_targets_and_counts_them()
    {
        var validated = UiInteractRequestValidator.Validate(Request("select", "doc-1", "b", "a", "b", "b"));

        Assert.Equal(new[] { "a", "b" }, validated.Targets);
        Assert.Equal(4, validated.RequestedCount);
        Assert.Equal(2, validated.DuplicateCount);
        Assert.Equal("doc-1", validated.DocumentId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hide")]
    [InlineData("SELECT")]
    [InlineData("isolate")]
    public void Unknown_actions_are_invalid(string? action)
    {
        var error = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(new UiInteractRequest
        {
            Action = action,
            DocumentId = "doc-1",
            ElementRefs = ["a"],
        }));
        Assert.Equal(CapabilityErrorCodes.InvalidUiInteraction, error.ErrorCode);
    }

    [Fact]
    public void Clear_selection_takes_no_targets_and_document_is_optional()
    {
        var plain = UiInteractRequestValidator.Validate(new UiInteractRequest { Action = "clear_selection" });
        Assert.Empty(plain.Targets);
        Assert.Equal(0, plain.RequestedCount);
        Assert.Null(plain.DocumentId);

        var error = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(new UiInteractRequest
        {
            Action = "clear_selection",
            ElementRefs = [],
        }));
        Assert.Equal(CapabilityErrorCodes.InvalidUiInteraction, error.ErrorCode);
    }

    [Theory]
    [InlineData("select")]
    [InlineData("focus")]
    public void Targeted_actions_require_the_source_document_and_at_least_one_ref(string action)
    {
        var noDocument = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request(action, null, "a")));
        Assert.Equal(CapabilityErrorCodes.InvalidUiInteraction, noDocument.ErrorCode);

        var noRefs = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request(action, "doc-1")));
        Assert.Equal(CapabilityErrorCodes.InvalidUiInteraction, noRefs.ErrorCode);

        var nullRefs = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(new UiInteractRequest
        {
            Action = action,
            DocumentId = "doc-1",
        }));
        Assert.Equal(CapabilityErrorCodes.InvalidUiInteraction, nullRefs.ErrorCode);
    }

    [Fact]
    public void Malformed_refs_are_invalid()
    {
        foreach (var bad in new string?[] { null, "", new string('x', UiInteractBounds.MaxElementRefLength + 1) })
        {
            var error = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(new UiInteractRequest
            {
                Action = "select",
                DocumentId = "doc-1",
                ElementRefs = ["ok", bad],
            }));
            Assert.Equal(CapabilityErrorCodes.InvalidUiInteraction, error.ErrorCode);
        }

        var longest = UiInteractRequestValidator.Validate(Request("select", "doc-1", new string('x', UiInteractBounds.MaxElementRefLength)));
        Assert.Single(longest.Targets);
    }

    [Fact]
    public void The_bound_is_inclusive_and_an_oversized_request_is_rejected_whole()
    {
        var atBound = Enumerable.Range(0, UiInteractBounds.MaxElementRefs).Select(index => "ref-" + index).ToArray();
        Assert.Equal(UiInteractBounds.MaxElementRefs, UiInteractRequestValidator.Validate(Request("select", "doc-1", atBound)).Targets.Count);

        var over = atBound.Append("one-more").ToArray();
        var error = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("select", "doc-1", over)));
        Assert.Equal(CapabilityErrorCodes.UiInteractionTooManyTargets, error.ErrorCode);
        Assert.Equal(UiInteractBounds.MaxElementRefs + 1, error.Details!.Value.GetProperty("requested_count").GetInt32());
        Assert.Equal(UiInteractBounds.MaxElementRefs, error.Details!.Value.GetProperty("max_element_refs").GetInt32());
    }

    [Fact]
    public void Duplicates_count_against_the_bound_because_the_request_is_never_truncated()
    {
        var duplicates = Enumerable.Repeat("same", UiInteractBounds.MaxElementRefs + 1).ToArray();
        var error = Assert.Throws<BridgeException>(() => UiInteractRequestValidator.Validate(Request("focus", "doc-1", duplicates)));
        Assert.Equal(CapabilityErrorCodes.UiInteractionTooManyTargets, error.ErrorCode);
    }

    [Fact]
    public void The_bound_fits_one_read_result_budget()
    {
        Assert.Equal(2_000, UiInteractBounds.MaxElementRefs);
        Assert.Equal(256, UiInteractBounds.MaxElementRefLength);
        Assert.Equal(50, UiInteractBounds.MaxReportedTargets);
    }

    internal static UiInteractRequest Request(string action, string? documentId, params string[] refs)
    {
        return new UiInteractRequest { Action = action, DocumentId = documentId, ElementRefs = refs };
    }
}

public sealed class UiInteractExecutorTests
{
    [Fact]
    public void Select_replaces_the_selection_and_reports_read_back_counts()
    {
        var host = new FakeUiHost("doc-1", "a", "b", "c") { Selection = ["c"] };
        var result = Execute(host, "select", "doc-1", "a", "b", "a");

        Assert.Equal(UiInteractOutcomes.Selected, result.Outcome);
        Assert.Equal("select", result.Action);
        Assert.Equal(3, result.RequestedCount);
        Assert.Equal(2, result.UniqueCount);
        Assert.Equal(1, result.DuplicateCount);
        Assert.Equal(1, result.PreviousSelectedCount);
        Assert.Equal(2, result.SelectedCount);
        Assert.Equal(new[] { "a", "b" }, host.Selection.Order(StringComparer.Ordinal));
        Assert.Equal("doc-1", result.Context.DocumentId);
        Assert.Equal("instance-1", result.Context.InstanceId);
        Assert.False(result.DocumentChanged);
        Assert.Null(result.FocusedCount);
        Assert.Null(result.NotVisibleCount);
        Assert.Null(result.ActiveViewRef);
    }

    [Fact]
    public void Clear_selection_empties_it_and_reports_the_previous_count()
    {
        var host = new FakeUiHost("doc-1", "a", "b") { Selection = ["a", "b"] };
        var result = Execute(host, "clear_selection", null);

        Assert.Equal(UiInteractOutcomes.Cleared, result.Outcome);
        Assert.Equal(2, result.PreviousSelectedCount);
        Assert.Equal(0, result.SelectedCount);
        Assert.Empty(host.Selection);
        Assert.Equal(0, result.RequestedCount);
    }

    [Fact]
    public void A_document_mismatch_changes_nothing()
    {
        var host = new FakeUiHost("doc-active", "a") { Selection = ["a"] };
        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", "doc-source", "a"));

        Assert.Equal(CapabilityErrorCodes.DocumentContextChanged, error.ErrorCode);
        Assert.Equal(0, host.ReplaceCalls);
        Assert.Equal(0, host.ResolveCalls);
        Assert.Equal(new[] { "a" }, host.Selection);
    }

    [Fact]
    public void Clear_selection_with_a_stale_document_guard_changes_nothing()
    {
        var host = new FakeUiHost("doc-active", "a") { Selection = ["a"] };
        var error = Assert.Throws<BridgeException>(() => Execute(host, "clear_selection", "doc-other"));

        Assert.Equal(CapabilityErrorCodes.DocumentContextChanged, error.ErrorCode);
        Assert.Equal(new[] { "a" }, host.Selection);
    }

    [Fact]
    public void Any_unresolved_target_rejects_the_whole_request_with_reasons()
    {
        var host = new FakeUiHost("doc-1", "a") { Selection = ["a"] };
        host.Kinds["linked"] = UiTargetKind.LinkedElement;
        host.Kinds["type"] = UiTargetKind.ElementType;

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", "doc-1", "a", "stale", "linked", "type"));

        Assert.Equal(CapabilityErrorCodes.UiInteractionTargetsUnresolved, error.ErrorCode);
        Assert.Equal(0, host.ReplaceCalls);
        Assert.Equal(new[] { "a" }, host.Selection);
        var details = error.Details!.Value;
        Assert.Equal(4, details.GetProperty("requested_unique_count").GetInt32());
        Assert.Equal(3, details.GetProperty("unresolved_count").GetInt32());
        var reasons = details.GetProperty("reasons");
        Assert.Equal(1, reasons.GetProperty(UiInteractTargetReasons.NotFound).GetInt32());
        Assert.Equal(1, reasons.GetProperty(UiInteractTargetReasons.LinkedElement).GetInt32());
        Assert.Equal(1, reasons.GetProperty(UiInteractTargetReasons.ElementType).GetInt32());
        Assert.False(details.GetProperty("targets_truncated").GetBoolean());
        Assert.Equal(3, details.GetProperty("targets").GetArrayLength());
    }

    [Fact]
    public void Unresolved_details_are_capped_and_say_so()
    {
        var refs = Enumerable.Range(0, UiInteractBounds.MaxReportedTargets + 5).Select(index => "gone-" + index).ToArray();
        var host = new FakeUiHost("doc-1");

        var error = Assert.Throws<BridgeException>(() => Execute(host, "focus", "doc-1", refs));

        Assert.Equal(CapabilityErrorCodes.UiInteractionTargetsUnresolved, error.ErrorCode);
        Assert.Equal(refs.Length, error.Details!.Value.GetProperty("unresolved_count").GetInt32());
        Assert.Equal(UiInteractBounds.MaxReportedTargets, error.Details!.Value.GetProperty("targets").GetArrayLength());
        Assert.True(error.Details!.Value.GetProperty("targets_truncated").GetBoolean());
        Assert.Equal(0, host.ShowCalls);
    }

    [Fact]
    public void A_read_back_mismatch_restores_the_previous_selection_and_fails()
    {
        var host = new FakeUiHost("doc-1", "a", "b", "c") { Selection = ["c"], DropOnReplace = "b" };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", "doc-1", "a", "b"));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.Equal(new[] { "c" }, host.Selection);
        Assert.Equal(2, error.Details!.Value.GetProperty("expected_selected_count").GetInt32());
        Assert.Equal(1, error.Details!.Value.GetProperty("observed_selected_count").GetInt32());
        Assert.True(error.Details!.Value.GetProperty("previous_selection_restored").GetBoolean());
    }

    [Fact]
    public void Extra_elements_in_the_read_back_also_fail()
    {
        var host = new FakeUiHost("doc-1", "a", "b") { AddOnReplace = "b" };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", "doc-1", "a"));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.Empty(host.Selection);
    }

    [Fact]
    public void A_model_change_during_the_interaction_is_reported()
    {
        var host = new FakeUiHost("doc-1", "a") { ChangeGenerationOnReplace = true };
        var result = Execute(host, "select", "doc-1", "a");
        Assert.True(result.DocumentChanged);
    }

    [Fact]
    public void Focus_zooms_only_to_visible_targets_and_keeps_the_selection()
    {
        var host = new FakeUiHost("doc-1", "a", "b", "c") { Selection = ["c"] };
        host.Visible.UnionWith(["a", "b", "c"]);
        var result = Execute(host, "focus", "doc-1", "a", "b");

        Assert.Equal(UiInteractOutcomes.Focused, result.Outcome);
        Assert.Equal(2, result.FocusedCount);
        Assert.Equal(0, result.NotVisibleCount);
        Assert.Equal("view-1", result.ActiveViewRef);
        Assert.Equal(1, result.SelectedCount);
        Assert.Equal(new[] { "c" }, host.Selection);
        Assert.Equal(new[] { "a", "b" }, host.LastShown);
        Assert.Equal(0, host.ReplaceCalls);
    }

    [Fact]
    public void Focus_reports_targets_the_active_view_does_not_show_and_never_searches_other_views()
    {
        var host = new FakeUiHost("doc-1", "a", "b", "c");
        host.Visible.Add("a");
        var partial = Execute(host, "focus", "doc-1", "a", "b", "c");

        Assert.Equal(UiInteractOutcomes.PartiallyFocused, partial.Outcome);
        Assert.Equal(1, partial.FocusedCount);
        Assert.Equal(2, partial.NotVisibleCount);
        Assert.Equal(new[] { "a" }, host.LastShown);

        var hidden = new FakeUiHost("doc-1", "b");
        var none = Execute(hidden, "focus", "doc-1", "b");
        Assert.Equal(UiInteractOutcomes.NotVisibleInActiveView, none.Outcome);
        Assert.Equal(0, none.FocusedCount);
        Assert.Equal(1, none.NotVisibleCount);
        Assert.Equal(0, hidden.ShowCalls);
    }

    [Fact]
    public void Focus_restores_a_selection_that_revit_changed_while_zooming()
    {
        var host = new FakeUiHost("doc-1", "a", "b") { Selection = ["b"], SelectOnShow = true };
        host.Visible.Add("a");
        var result = Execute(host, "focus", "doc-1", "a");

        Assert.Equal(new[] { "b" }, host.Selection);
        Assert.Equal(1, result.SelectedCount);
        Assert.Equal(1, host.RestoreCalls);
    }

    [Fact]
    public void Focus_fails_closed_in_a_view_that_cannot_show_elements()
    {
        var host = new FakeUiHost("doc-1", "a") { View = new UiActiveView("schedule-1", false) };
        var error = Assert.Throws<BridgeException>(() => Execute(host, "focus", "doc-1", "a"));
        Assert.Equal(CapabilityErrorCodes.UiInteractionViewUnsupported, error.ErrorCode);
        Assert.Equal(0, host.ShowCalls);

        var noView = new FakeUiHost("doc-1", "a") { View = null };
        Assert.Equal(
            CapabilityErrorCodes.UiInteractionViewUnsupported,
            Assert.Throws<BridgeException>(() => Execute(noView, "focus", "doc-1", "a")).ErrorCode);
    }

    [Fact]
    public void Focus_fails_if_revit_switches_the_active_view()
    {
        var host = new FakeUiHost("doc-1", "a") { SwitchViewOnShow = true };
        host.Visible.Add("a");
        var error = Assert.Throws<BridgeException>(() => Execute(host, "focus", "doc-1", "a"));
        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
    }

    [Fact]
    public void Focus_counts_what_the_viewport_contains_not_what_the_view_shows()
    {
        var host = new FakeUiHost("doc-1", "a", "b", "c") { FramedOverride = ["a", "b"] };
        host.Visible.UnionWith(["a", "b", "c"]);
        var result = Execute(host, "focus", "doc-1", "a", "b", "c");

        Assert.Equal(UiInteractOutcomes.PartiallyFocused, result.Outcome);
        Assert.Equal(2, result.FocusedCount);
        Assert.Equal(1, result.NotVisibleCount);
    }

    [Fact]
    public void Focus_claims_nothing_when_shown_targets_are_not_observed_in_the_viewport()
    {
        var host = new FakeUiHost("doc-1", "a") { FramedOverride = [] };
        host.Visible.Add("a");

        var error = Assert.Throws<BridgeException>(() => Execute(host, "focus", "doc-1", "a"));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.Equal(1, error.Details!.Value.GetProperty("shown_count").GetInt32());
        Assert.Equal(0, error.Details!.Value.GetProperty("framed_count").GetInt32());
    }

    [Fact]
    public void Focus_does_not_report_success_when_the_selection_restoration_cannot_be_verified()
    {
        var host = new FakeUiHost("doc-1", "a", "b") { Selection = ["b"], SelectOnShow = true, RestoreVerified = false };
        host.Visible.Add("a");

        var error = Assert.Throws<BridgeException>(() => Execute(host, "focus", "doc-1", "a"));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.False(error.Details!.Value.GetProperty("previous_selection_restored").GetBoolean());
        Assert.Equal(1, host.RestoreCalls);
    }

    [Fact]
    public void A_restore_that_throws_is_reported_as_not_restored()
    {
        var host = new FakeUiHost("doc-1", "a", "b", "c") { Selection = ["c"], DropOnReplace = "b", RestoreThrows = true };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", "doc-1", "a", "b"));

        Assert.Equal(CapabilityErrorCodes.UiInteractionUnverified, error.ErrorCode);
        Assert.False(error.Details!.Value.GetProperty("previous_selection_restored").GetBoolean());
        Assert.Contains("could not be restored", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unverified_restore_after_a_select_mismatch_is_not_reported_as_restored()
    {
        // The previous selection may hold linked or subelement references that ids cannot bring back.
        var host = new FakeUiHost("doc-1", "a", "b", "c") { Selection = ["c"], DropOnReplace = "b", RestoreVerified = false };

        var error = Assert.Throws<BridgeException>(() => Execute(host, "select", "doc-1", "a", "b"));

        Assert.False(error.Details!.Value.GetProperty("previous_selection_restored").GetBoolean());
        Assert.DoesNotContain("was restored", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Select_does_not_touch_the_view()
    {
        var host = new FakeUiHost("doc-1", "a");
        host.Visible.Add("a");
        Execute(host, "select", "doc-1", "a");
        Assert.Equal(0, host.ShowCalls);
    }

    [Fact]
    public void The_result_serializes_with_the_published_names_and_omits_focus_fields_for_select()
    {
        var host = new FakeUiHost("doc-1", "a");
        var json = JsonSerializer.SerializeToElement(Execute(host, "select", "doc-1", "a"), ContractJson.Options);
        foreach (var name in new[]
        {
            "context", "action", "outcome", "requested_count", "unique_count", "duplicate_count",
            "previous_selected_count", "selected_count", "document_changed",
        })
        {
            Assert.True(json.TryGetProperty(name, out _), name);
        }

        Assert.False(json.TryGetProperty("focused_count", out _));
        Assert.False(json.TryGetProperty("not_visible_count", out _));
        Assert.False(json.TryGetProperty("active_view_ref", out _));
    }

    private static UiInteractResult Execute(FakeUiHost host, string action, string? documentId, params string[] refs)
    {
        var request = action == "clear_selection"
            ? new UiInteractRequest { Action = action, DocumentId = documentId }
            : UiInteractRequestValidatorTests.Request(action, documentId, refs);
        return UiInteractExecutor.Execute(host, UiInteractRequestValidator.Validate(request), "instance-1");
    }

    private sealed class FakeUiHost : IUiInteractHost
    {
        private readonly HashSet<string> _elements;
        private int _generation = 7;

        public FakeUiHost(string documentId, params string[] elements)
        {
            DocumentId = documentId;
            _elements = new HashSet<string>(elements, StringComparer.Ordinal);
        }

        public string DocumentId { get; }

        public int DocumentGeneration => _generation;

        public List<string> Selection { get; set; } = [];

        public Dictionary<string, UiTargetKind> Kinds { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Visible { get; } = new(StringComparer.Ordinal);

        public UiActiveView? View { get; set; } = new("view-1", true);

        public string? DropOnReplace { get; init; }

        public string? AddOnReplace { get; init; }

        public bool ChangeGenerationOnReplace { get; init; }

        public bool SelectOnShow { get; init; }

        public bool SwitchViewOnShow { get; init; }

        public int ReplaceCalls { get; private set; }

        public int ResolveCalls { get; private set; }

        public bool RestoreVerified { get; init; } = true;

        public bool RestoreThrows { get; init; }

        /// <summary>What the viewport is observed to contain after the zoom. Null means every shown target.</summary>
        public IReadOnlyList<string>? FramedOverride { get; init; }

        public int ShowCalls { get; private set; }

        public int RestoreCalls { get; private set; }

        public IReadOnlyList<string> LastShown { get; private set; } = [];

        public UiActiveView? ActiveView => View;

        public UiSelectionSnapshot CaptureSelection() => new(Selection.ToArray(), Selection.Count);

        public IReadOnlySet<string> ReadSelectionRefs() => new HashSet<string>(Selection, StringComparer.Ordinal);

        public UiTargetKind Resolve(string elementRef)
        {
            ResolveCalls++;
            if (Kinds.TryGetValue(elementRef, out var kind))
            {
                return kind;
            }

            return _elements.Contains(elementRef) ? UiTargetKind.Element : UiTargetKind.NotFound;
        }

        public void ReplaceSelection(IReadOnlyList<string> resolvedRefs)
        {
            ReplaceCalls++;
            Selection = resolvedRefs.Where(item => item != DropOnReplace).ToList();
            if (AddOnReplace is not null)
            {
                Selection.Add(AddOnReplace);
            }

            if (ChangeGenerationOnReplace)
            {
                _generation++;
            }
        }

        public bool RestoreSelection(UiSelectionSnapshot snapshot)
        {
            RestoreCalls++;
            if (RestoreThrows)
            {
                throw new InvalidOperationException("restore failed");
            }

            if (RestoreVerified)
            {
                Selection = ((string[])snapshot.Token).ToList();
            }

            return RestoreVerified;
        }

        public IReadOnlyList<string> VisibleInActiveView(IReadOnlyList<string> resolvedRefs) =>
            resolvedRefs.Where(Visible.Contains).ToArray();

        public IReadOnlyList<string> ZoomActiveView(IReadOnlyList<string> visibleRefs)
        {
            ShowCalls++;
            LastShown = visibleRefs.ToArray();
            if (SelectOnShow)
            {
                Selection = visibleRefs.ToList();
            }

            if (SwitchViewOnShow)
            {
                View = new UiActiveView("view-other", true);
            }

            return FramedOverride ?? visibleRefs;
        }
    }
}

public sealed class UiInteractStructureTests
{
    [Fact]
    public void Ui_interaction_code_opens_no_transaction_and_has_no_write_or_ui_escape_hatch()
    {
        var root = FindRepoRoot();
        var files = Directory.GetFiles(Path.Combine(root, "src", "BimIt.Revit.Addin", "UiInteraction"), "*.cs");
        Assert.Equal(3, files.Length);
        // Code only: the doc comments name what the capability does not do.
        var combined = string.Join(
            "\n",
            files.SelectMany(File.ReadAllLines).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        foreach (var forbidden in new[]
        {
            "Transaction",
            "SubTransaction",
            "TransactionGroup",
            "PostCommand",
            "PickObject",
            "PickObjects",
            "IntentStore",
            "ActiveView =",
            "RequestViewChange",
            "OpenAndActivateDocument",
            "HideElements",
            "IsolateElements",
            "Regenerate",
        })
        {
            Assert.DoesNotContain(forbidden, combined, StringComparison.Ordinal);
        }

        var host = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "UiInteraction", "RevitUiInteractService.cs"));
        Assert.Contains("SetElementIds", host, StringComparison.Ordinal);
        Assert.Contains("new ElementIdSetFilter", host, StringComparison.Ordinal);
        // Focus is scoped to the active UIView. ShowElements may search for and open another view, so it is not used.
        Assert.Contains("ZoomAndCenterRectangle", host, StringComparison.Ordinal);
        Assert.Contains("GetOpenUIViews", host, StringComparison.Ordinal);
        Assert.Contains("GetZoomCorners", host, StringComparison.Ordinal);
        Assert.Contains("CropBoxActive", host, StringComparison.Ordinal);
        Assert.Contains("IsHidden(view)", host, StringComparison.Ordinal);
        Assert.Contains("SetReferences", host, StringComparison.Ordinal);
        Assert.Contains("GetReferences", host, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowElements", string.Join("\n", File.ReadAllLines(Path.Combine(root, "src", "BimIt.Revit.Addin", "UiInteraction", "RevitUiInteractService.cs")).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal))), StringComparison.Ordinal);
        Assert.Contains("DocumentChangeProbe.Generation", host, StringComparison.Ordinal);
        Assert.Contains("_dispatcher.EnqueueAsync", host, StringComparison.Ordinal);
    }

    [Fact]
    public void The_lifecycle_composes_ui_interact_after_generated_write()
    {
        var root = FindRepoRoot();
        var adapters = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Lifecycle", "RevitLifecycleAdapters.cs"));
        Assert.Contains("new RevitUiInteractService(_dispatcher, metadata, _identity)", adapters, StringComparison.Ordinal);
        var coordinator = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Lifecycle", "AddinLifecycleCoordinator.cs"));
        Assert.Contains("generatedCSharpWrite, uiInteract, captureWorkingSet, startup.Token", coordinator, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
