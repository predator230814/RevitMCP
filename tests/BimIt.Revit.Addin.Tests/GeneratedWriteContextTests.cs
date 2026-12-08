using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Autodesk.Revit.DB;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Compiler;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

/// <summary>ADR-0030 trusted Revit execution context: snapshot, capture rules, resolution, binding.</summary>
public sealed class GeneratedWriteContextTests
{
    static GeneratedWriteContextTests()
    {
        RevitApiStubResolver.Ensure();
    }

    [Fact]
    public void Snapshot_orders_selection_ordinally_and_removes_duplicates()
    {
        var snapshot = GeneratedWriteContextFixtures.Snapshot(selected: ["c", "A", "b", "a", "c"]);

        Assert.Equal(["A", "a", "b", "c"], snapshot.SelectedElementRefs.ToArray());
        Assert.Equal(4, snapshot.SelectedCount);
        Assert.Equal("doc-a", snapshot.DocumentId);
        Assert.Equal(GeneratedWriteContextFixtures.ViewRef, snapshot.ActiveViewRef);
    }

    [Fact]
    public void Snapshot_digest_is_deterministic_and_ignores_selection_order_and_view_name()
    {
        var first = GeneratedWriteContextFixtures.Snapshot(activeViewName: "Level 1", selected: ["e2", "e1", "e3"]);
        var second = GeneratedWriteContextFixtures.Snapshot(activeViewName: "Renamed", selected: ["e3", "e1", "e2", "e1"]);

        Assert.Equal(first.Digest, second.Digest);
        Assert.Matches("^[0-9a-f]{64}$", first.Digest);
    }

    [Fact]
    public void Snapshot_digest_changes_with_any_context_identity()
    {
        var baseline = GeneratedWriteContextFixtures.Snapshot(selected: ["e1", "e2"]);

        Assert.NotEqual(baseline.Digest, GeneratedWriteContextFixtures.Snapshot(selected: ["e1"]).Digest);
        Assert.NotEqual(baseline.Digest, GeneratedWriteContextFixtures.Snapshot(selected: ["e1", "e3"]).Digest);
        Assert.NotEqual(baseline.Digest, GeneratedWriteContextFixtures.Snapshot(activeViewRef: "view-2", selected: ["e1", "e2"]).Digest);
        Assert.NotEqual(baseline.Digest, GeneratedWriteContextFixtures.Snapshot(documentId: "doc-b", selected: ["e1", "e2"]).Digest);
        Assert.NotEqual(baseline.Digest, GeneratedWriteContextFixtures.Snapshot().Digest);
    }

    [Fact]
    public void Snapshot_selection_is_immutable()
    {
        var source = new List<string> { "e2", "e1" };
        var snapshot = GeneratedWriteContextSnapshot.Create("doc-a", "view", "View", source);
        source.Add("e3");
        source[0] = "zz";

        Assert.Equal(["e1", "e2"], snapshot.SelectedElementRefs.ToArray());
        Assert.DoesNotContain(typeof(GeneratedWriteContextSnapshot).GetProperties(), property => property.CanWrite);
    }

    [Fact]
    public void Capture_accepts_an_empty_selection_without_a_document_fallback()
    {
        Assert.True(Capture([], [], out var snapshot, out _));

        Assert.NotNull(snapshot);
        Assert.Equal(0, snapshot!.SelectedCount);
        Assert.Empty(snapshot.SelectedElementRefs);
    }

    [Fact]
    public void Capture_keeps_selections_larger_than_the_cap0010_transport_limit()
    {
        var selected = Enumerable.Range(0, 2_500).Select(index => "element-" + index.ToString("D5")).Reverse().ToArray();

        Assert.True(Capture(selected, [], out var snapshot, out _));

        Assert.Equal(2_500, snapshot!.SelectedCount);
        Assert.Equal(selected.OrderBy(item => item, StringComparer.Ordinal).ToArray(), snapshot.SelectedElementRefs.ToArray());
    }

    [Fact]
    public void Capture_fails_closed_when_a_linked_reference_has_no_facts()
    {
        Assert.False(Capture(["link-instance"], [new SelectionReferenceObservation(Linked: true, Subelement: false)], out var snapshot, out var failure));

        Assert.Null(snapshot);
        Assert.Equal(GeneratedWriteContextCodes.Unavailable, failure.Code);
        Assert.Equal(1, failure.UnsupportedReasons![GeneratedWriteContextReasons.ReferenceUnavailable]);
    }

    [Fact]
    public void Capture_fails_closed_on_subelement_selection()
    {
        Assert.False(Capture(["host"], [new SelectionReferenceObservation(Linked: false, Subelement: true)], out _, out var failure));

        Assert.Equal(GeneratedWriteContextCodes.Unavailable, failure.Code);
        Assert.Contains("subelement", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Capture_accepts_whole_host_element_references()
    {
        Assert.True(Capture(
            ["e1", "e2"],
            [new SelectionReferenceObservation(false, false), new SelectionReferenceObservation(false, false)],
            out var snapshot,
            out _));

        Assert.Equal(2, snapshot!.SelectedCount);
    }

    [Fact]
    public void Capture_fails_closed_when_a_selected_id_does_not_resolve()
    {
        Assert.False(Capture(["e1", null], [], out _, out var failure));

        Assert.Equal(GeneratedWriteContextCodes.Unavailable, failure.Code);
    }

    [Fact]
    public void Capture_fails_closed_without_an_active_view()
    {
        Assert.False(GeneratedWriteContextRules.TryCapture("doc-a", null, null, [], [], out var snapshot, out var failure));

        Assert.Null(snapshot);
        Assert.Equal(GeneratedWriteContextCodes.Unavailable, failure.Code);
        Assert.Contains("active view", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_returns_fresh_objects_in_snapshot_order_from_frozen_identities_only()
    {
        var model = new FakeHostModel();
        var view = model.AddView(GeneratedWriteContextFixtures.ViewRef);
        var a = model.AddElement("a");
        var b = model.AddElement("b");
        var c = model.AddElement("c");
        var snapshot = GeneratedWriteContextFixtures.Snapshot(selected: ["c", "a", "b"]);

        Assert.True(GeneratedWriteContextRules.TryResolve(snapshot, "doc-a", model.Lookup, out var inputs, out _));

        Assert.Same(view, inputs!.ActiveView);
        Assert.Equal(new[] { a, b, c }, inputs.SelectedElements);
        Assert.Equal(["view-ref-level-1", "a", "b", "c"], model.Requested);
        Assert.IsNotType<List<Element>>(inputs.SelectedElements);
        Assert.Throws<NotSupportedException>(() => ((IList<Element>)inputs.SelectedElements).Add(a));
    }

    [Fact]
    public void Resolve_ignores_a_selection_change_after_preview()
    {
        var model = new FakeHostModel();
        model.AddView(GeneratedWriteContextFixtures.ViewRef);
        var captured = model.AddElement("captured");
        model.AddElement("selected-after-preview");
        var snapshot = GeneratedWriteContextFixtures.Snapshot(selected: ["captured"]);

        Assert.True(GeneratedWriteContextRules.TryResolve(snapshot, "doc-a", model.Lookup, out var inputs, out _));

        Assert.Equal(new[] { captured }, inputs!.SelectedElements);
        Assert.DoesNotContain("selected-after-preview", model.Requested);
    }

    [Fact]
    public void Resolve_ignores_an_active_view_change_after_preview()
    {
        var model = new FakeHostModel();
        var captured = model.AddView(GeneratedWriteContextFixtures.ViewRef);
        model.AddView("view-opened-after-preview");
        var snapshot = GeneratedWriteContextFixtures.Snapshot();

        Assert.True(GeneratedWriteContextRules.TryResolve(snapshot, "doc-a", model.Lookup, out var inputs, out _));

        Assert.Same(captured, inputs!.ActiveView);
        Assert.Empty(inputs.SelectedElements);
        Assert.DoesNotContain("view-opened-after-preview", model.Requested);
    }

    [Fact]
    public void Resolve_fails_closed_when_a_selected_element_is_missing()
    {
        var model = new FakeHostModel();
        model.AddView(GeneratedWriteContextFixtures.ViewRef);
        model.AddElement("a");
        var snapshot = GeneratedWriteContextFixtures.Snapshot(selected: ["a", "deleted"]);

        Assert.False(GeneratedWriteContextRules.TryResolve(snapshot, "doc-a", model.Lookup, out var inputs, out var failure));

        Assert.Null(inputs);
        Assert.Equal(GeneratedWriteContextCodes.Stale, failure.Code);
    }

    [Fact]
    public void Resolve_fails_closed_when_the_captured_view_is_missing_or_not_a_view()
    {
        var missing = new FakeHostModel();
        Assert.False(GeneratedWriteContextRules.TryResolve(GeneratedWriteContextFixtures.Snapshot(), "doc-a", missing.Lookup, out _, out var gone));
        Assert.Equal(GeneratedWriteContextCodes.Stale, gone.Code);

        var reused = new FakeHostModel();
        reused.AddElement(GeneratedWriteContextFixtures.ViewRef);
        Assert.False(GeneratedWriteContextRules.TryResolve(GeneratedWriteContextFixtures.Snapshot(), "doc-a", reused.Lookup, out _, out var notView));
        Assert.Equal(GeneratedWriteContextCodes.Stale, notView.Code);
    }

    [Fact]
    public void Resolve_fails_closed_on_document_mismatch_before_any_lookup()
    {
        var model = new FakeHostModel();
        model.AddView(GeneratedWriteContextFixtures.ViewRef);

        Assert.False(GeneratedWriteContextRules.TryResolve(GeneratedWriteContextFixtures.Snapshot(), "doc-b", model.Lookup, out _, out var failure));

        Assert.Equal(GeneratedWriteContextCodes.Stale, failure.Code);
        Assert.Empty(model.Requested);
    }

    [Fact]
    public void Intent_fingerprint_binds_the_execution_context()
    {
        var store = new EphemeralWriteIntentStore();
        var first = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent(GeneratedWriteContextFixtures.Snapshot(selected: ["e1"])));
        var sameContext = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent(GeneratedWriteContextFixtures.Snapshot(selected: ["e1"])));
        var otherSelection = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent(GeneratedWriteContextFixtures.Snapshot(selected: ["e2"])));
        var otherView = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent(GeneratedWriteContextFixtures.Snapshot(activeViewRef: "view-2", selected: ["e1"])));

        Assert.All(new[] { first, sameContext, otherSelection, otherView }, created => Assert.Equal(IntentStoreCreateStatus.Created, created.Status));
        Assert.Equal(first.IntentFingerprint, sameContext.IntentFingerprint);
        Assert.NotEqual(first.IntentFingerprint, otherSelection.IntentFingerprint);
        Assert.NotEqual(first.IntentFingerprint, otherView.IntentFingerprint);
        Assert.True(store.TryGetControlled(first.IntentRef!, out var stored));
        Assert.Equal(EphemeralWriteIntentStore.GeneratedCSharpWriteFingerprintSchemaVersion, stored!.Binding.FingerprintSchemaVersion);
        Assert.Equal(3, stored.Binding.FingerprintSchemaVersion);
        Assert.Same(stored.GeneratedCSharpWrite!.Context, stored.GeneratedCSharpWrite.Context);
        Assert.Equal(["e1"], stored.GeneratedCSharpWrite.Context.SelectedElementRefs.ToArray());
    }

    [Fact]
    public void Intent_store_rejects_a_context_from_another_document()
    {
        var store = new EphemeralWriteIntentStore();

        var created = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent(GeneratedWriteContextFixtures.Snapshot(documentId: "doc-b")));

        Assert.Equal(IntentStoreCreateStatus.Rejected, created.Status);
    }

    [Fact]
    public void Context_line_tells_the_approver_what_was_frozen()
    {
        Assert.Equal(
            "Contexte figé au preview : 12 éléments sélectionnés, vue active « Level 1 ».",
            GeneratedWritePreviewBuilder.ContextLine(12, "Level 1"));
        Assert.Equal(
            "Contexte figé au preview : aucun élément sélectionné, vue active « Plan ».",
            GeneratedWritePreviewBuilder.ContextLine(0, " Plan "));
        Assert.Equal(
            "Contexte figé au preview : 1 élément sélectionné, vue active capturée.",
            GeneratedWritePreviewBuilder.ContextLine(1, null));
        Assert.Equal(
            "Contexte figé au preview : 2 éléments sélectionnés, 3 éléments liés sélectionnés dans 2 instances de lien, vue active « Level 1 ».",
            GeneratedWritePreviewBuilder.ContextLine(2, "Level 1", 3, 2));
        Assert.Equal(
            "Contexte figé au preview : aucun élément sélectionné, 1 élément lié sélectionné dans 1 instance de lien, vue active « Plan ».",
            GeneratedWritePreviewBuilder.ContextLine(0, "Plan", 1, 1));

        var preview = GeneratedWritePreviewBuilder.Build([], [], [], null, otherDocumentsUnchanged: true, contextLine: "ctx");
        Assert.Equal("ctx", preview.ContextLine);
        Assert.Contains("ctx", preview.ToLines());
    }

    [Fact]
    public void Kernel_rejects_a_read_shaped_assembly_on_the_write_entry()
    {
        var inputs = new GeneratedWriteExecutionInputs(
            Array.AsReadOnly(Array.Empty<Element>()),
            (View)RuntimeHelpers.GetUninitializedObject(typeof(View)),
            Array.AsReadOnly(Array.Empty<(RevitLinkInstance, Element)>()));

        var evidence = CSharpQueryExecutionKernel.ExecuteWrite(
            Fixture("return-one.dll"),
            null,
            static _ => CSharpQueryElementRef.NullElement,
            inputs,
            GeneratedCSharpWriteLimits.LoopCharges);

        Assert.False(evidence.Result.Success);
        Assert.Equal(CSharpQueryCodes.ExecutionFailed, evidence.Result.Code);
    }

    [Fact]
    public void Write_policy_version_does_not_collide_with_the_read_policy_or_the_historical_write_policy()
    {
        Assert.Equal(7, CompilerProtocol.GeneratedCSharpWritePolicyVersion);
        Assert.NotEqual(CompilerProtocol.PolicyVersion, CompilerProtocol.GeneratedCSharpWritePolicyVersion);
        Assert.DoesNotContain(CompilerProtocol.GeneratedCSharpWritePolicyVersion, CompilerProtocol.ReservedPolicyVersions);
        Assert.Equal(new[] { 1, 2, 4, 5 }, CompilerProtocol.ReservedPolicyVersions.ToArray());
        Assert.Equal("selectedElements", CompilerProtocol.SelectedElementsIdentifier);
        Assert.Equal("activeView", CompilerProtocol.ActiveViewIdentifier);
        Assert.Equal("linkedSelection", CompilerProtocol.LinkedSelectionIdentifier);
    }

    [Fact]
    public void Service_captures_once_at_preview_and_apply_resolves_only_the_frozen_snapshot()
    {
        var service = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs"));
        var preview = Slice(service, "private PreviewWork PreviewNow(", "private static GeneratedCSharpWriteRuntimeFailure ContextFailure(");
        var approve = Slice(service, "public GeneratedCSharpWriteApproveApplyResult ApplyApprovedLocally(", "private GeneratedCSharpWriteApproveApplyResult FinishMutation(");
        var apply = Slice(service, "private ApplyWork ApplyNow(", "private CSharpQueryGateDecision Observe(");

        Assert.Equal(1, Count(service, "RevitGeneratedWriteContext.TryCapture("));
        Assert.Contains("RevitGeneratedWriteContext.TryCapture(", preview, StringComparison.Ordinal);
        Assert.Contains("CSharpQueryExecutionKernel.ExecuteWrite(", preview, StringComparison.Ordinal);
        Assert.Contains("Context = context", preview, StringComparison.Ordinal);
        foreach (var path in new[] { approve, apply })
        {
            Assert.DoesNotContain("TryCapture", path, StringComparison.Ordinal);
            Assert.DoesNotContain(".Selection", path, StringComparison.Ordinal);
            Assert.DoesNotContain(".ActiveView", path, StringComparison.Ordinal);
            Assert.Contains("intent.Context", path, StringComparison.Ordinal);
        }

        Assert.Contains("CSharpQueryExecutionKernel.ExecuteWrite(", apply, StringComparison.Ordinal);
        Assert.Contains("contextFailure.StaleReason", approve, StringComparison.Ordinal);
        Assert.Contains("contextFailure.StaleReason", apply, StringComparison.Ordinal);
        Assert.Contains("LinkedSelectedCount = preview.LinkedCount", service, StringComparison.Ordinal);
        Assert.DoesNotContain("CSharpQueryExecutionKernel.Execute(", service, StringComparison.Ordinal);

        // The context check runs before the approval is consumed, and freshness still runs first.
        Assert.True(approve.IndexOf("IsFresh(", StringComparison.Ordinal) < approve.IndexOf("RevitGeneratedWriteContext.TryResolve(", StringComparison.Ordinal));
        Assert.True(approve.IndexOf("RevitGeneratedWriteContext.TryResolve(", StringComparison.Ordinal) < approve.IndexOf("TryConsumeApproved(", StringComparison.Ordinal));
        Assert.True(apply.IndexOf("IsFresh(", StringComparison.Ordinal) < apply.IndexOf("RevitGeneratedWriteContext.TryResolve(", StringComparison.Ordinal));
        Assert.True(apply.IndexOf("RevitGeneratedWriteContext.TryResolve(", StringComparison.Ordinal) < apply.IndexOf("new Transaction(", StringComparison.Ordinal));
    }

    [Fact]
    public void Revit_adapter_reads_selection_and_view_only_inside_capture()
    {
        var adapter = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "RevitGeneratedWriteContext.cs"));
        var resolve = adapter[adapter.IndexOf("public static bool TryResolve(", StringComparison.Ordinal)..];

        Assert.Contains("selection.GetElementIds()", adapter, StringComparison.Ordinal);
        Assert.Contains("selection.GetReferences()", adapter, StringComparison.Ordinal);
        Assert.Contains("LinkedElementId != ElementId.InvalidElementId", adapter, StringComparison.Ordinal);
        Assert.Contains("ElementReferenceType.REFERENCE_TYPE_NONE", adapter, StringComparison.Ordinal);
        Assert.DoesNotContain("Selection", resolve, StringComparison.Ordinal);
        Assert.DoesNotContain("ActiveView", resolve, StringComparison.Ordinal);
        Assert.DoesNotContain("PickObject", adapter, StringComparison.Ordinal);
        Assert.DoesNotContain("SetElementIds", adapter, StringComparison.Ordinal);
        Assert.Contains("catch (Exception)", resolve, StringComparison.Ordinal);
        Assert.Contains("GeneratedWriteContextCodes.Stale", resolve, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_rules_propagate_a_lookup_exception_to_the_fail_closed_adapter()
    {
        var snapshot = GeneratedWriteContextFixtures.Snapshot(selected: ["a"]);

        Assert.Throws<InvalidOperationException>(() => GeneratedWriteContextRules.TryResolve(
            snapshot,
            "doc-a",
            _ => throw new InvalidOperationException("revit"),
            out _,
            out _));
    }

    [Fact]
    public void Capture_accepts_linked_pairs_and_orders_them_without_merging_host_elements()
    {
        var first = Facts("link-b", "elem-a");
        var second = Facts("link-a", "elem-b");
        var duplicate = Facts("link-a", "elem-b");

        Assert.True(Capture(
            ["host-b", "host-a"],
            [
                new SelectionReferenceObservation(false, false, "host-b"),
                new SelectionReferenceObservation(true, false, "link-b", first),
                new SelectionReferenceObservation(true, false, "link-a", second),
                new SelectionReferenceObservation(true, false, "link-a", duplicate),
            ],
            out var snapshot,
            out var failure));

        Assert.Null(failure.Code);
        Assert.Equal(["host-a", "host-b"], snapshot!.SelectedElementRefs.ToArray());
        Assert.Equal(["link-a", "link-b"], snapshot.LinkedSelection.Select(entry => entry.LinkInstanceUniqueId).ToArray());
        Assert.Equal("elem-b", snapshot.LinkedSelection[0].LinkedElementUniqueId);
        Assert.Equal(2, snapshot.LinkedCount);
        Assert.Equal(2, snapshot.LinkInstanceCount);
    }

    [Fact]
    public void Capture_counts_every_unsupported_reason_and_keeps_nothing()
    {
        Assert.False(Capture(
            ["host"],
            [
                new SelectionReferenceObservation(false, true, "host"),
                new SelectionReferenceObservation(true, true, "link"),
                new SelectionReferenceObservation(true, false, "missing", Facts("missing", "e", LinkedLinkStatus.NotFound)),
                new SelectionReferenceObservation(true, false, "unloaded", Facts("unloaded", "e", LinkedLinkStatus.NotLoaded)),
                new SelectionReferenceObservation(true, false, "typed", Facts("typed", "e", element: LinkedElementKind.ElementType)),
                new SelectionReferenceObservation(true, false, "nested", Facts("nested", "e", element: LinkedElementKind.NestedLink)),
                new SelectionReferenceObservation(true, false, "gone", Facts("gone", "e", element: LinkedElementKind.NotFound)),
                new SelectionReferenceObservation(true, false, "bad", Facts("bad id", "e")),
                new SelectionReferenceObservation(true, false, "moved", Facts("moved", "e", transform: new PatternLinkTransform(double.NaN, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1))),
            ],
            out var snapshot,
            out var failure));

        Assert.Null(snapshot);
        var reasons = failure.UnsupportedReasons!;
        Assert.Equal(2, reasons[GeneratedWriteContextReasons.Subelement]);
        Assert.Equal(1, reasons[GeneratedWriteContextReasons.LinkNotFound]);
        Assert.Equal(1, reasons[GeneratedWriteContextReasons.LinkNotLoaded]);
        Assert.Equal(1, reasons[GeneratedWriteContextReasons.ElementType]);
        Assert.Equal(1, reasons[GeneratedWriteContextReasons.NestedLink]);
        Assert.Equal(1, reasons[GeneratedWriteContextReasons.ElementNotFound]);
        Assert.Equal(1, reasons[GeneratedWriteContextReasons.ReferenceUnavailable]);
        Assert.Equal(1, reasons[GeneratedWriteContextReasons.TransformUnavailable]);
    }

    [Fact]
    public void Capture_rejects_a_link_instance_substituted_for_its_linked_child()
    {
        Assert.False(Capture(
            ["link-a"],
            [new SelectionReferenceObservation(true, false, "link-a", Facts("link-a", "elem"))],
            out _,
            out var failure));

        Assert.Equal(1, failure.UnsupportedReasons![GeneratedWriteContextReasons.SelectionInconsistent]);
    }

    [Fact]
    public void Snapshot_digest_covers_linked_identity_and_canonicalizes_negative_zero()
    {
        var negativeZero = new PatternLinkTransform(-0.0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1);
        var positive = GeneratedWriteContextSnapshot.Create("doc-a", "view", "Name", ["h"], [Entry("link-a", "fp", PatternLinkTransform.Identity, "elem")]);
        var signed = GeneratedWriteContextSnapshot.Create("doc-a", "view", "Other", ["h"], [Entry("link-a", "fp", negativeZero, "elem")]);
        var moved = GeneratedWriteContextSnapshot.Create("doc-a", "view", "Name", ["h"], [Entry("link-a", "fp", new PatternLinkTransform(1, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1), "elem")]);
        var otherElement = GeneratedWriteContextSnapshot.Create("doc-a", "view", "Name", ["h"], [Entry("link-a", "fp", PatternLinkTransform.Identity, "other")]);

        Assert.Equal(positive.Digest, signed.Digest);
        Assert.NotEqual(positive.Digest, moved.Digest);
        Assert.NotEqual(positive.Digest, otherElement.Digest);
        Assert.Equal(2, GeneratedWriteContextSnapshot.DigestSchemaVersion);
        var text = "bimit.generated_write_context.v2\ndocument\ndoc-a\nactive_view\nview\nselected\n1\nh\nlinked\n1\nlink-a\nfp\n"
            + LinkTransformCanonical.Format(PatternLinkTransform.Identity) + "\nelem\n";
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant(), positive.Digest);
    }

    [Fact]
    public void Resolve_returns_linked_pairs_in_snapshot_order_and_reuses_one_instance()
    {
        var model = new FakeHostModel();
        model.AddView(GeneratedWriteContextFixtures.ViewRef);
        var linked = new FakeLinkedLookup();
        var snapshot = GeneratedWriteContextSnapshot.Create(
            "doc-a",
            GeneratedWriteContextFixtures.ViewRef,
            "Level 1",
            [],
            [Entry("link-a", "fp", PatternLinkTransform.Identity, "elem-b"), Entry("link-a", "fp", PatternLinkTransform.Identity, "elem-a")]);

        Assert.True(GeneratedWriteContextRules.TryResolve(snapshot, "doc-a", model.Lookup, out var inputs, out _, linked));

        Assert.Equal(2, inputs!.LinkedSelection.Count);
        Assert.Same(linked.Instance, inputs.LinkedSelection[0].LinkInstance);
        Assert.Same(linked.Instance, inputs.LinkedSelection[1].LinkInstance);
        Assert.Equal(1, linked.InstanceReads);
        Assert.Empty(inputs.SelectedElements);
    }

    [Theory]
    [InlineData("NotFound", "fp", false, "Element", GeneratedWriteContextReasons.StaleLinkNotFound)]
    [InlineData("NotLoaded", "", false, "Element", GeneratedWriteContextReasons.StaleLinkNotLoaded)]
    [InlineData("Loaded", "other", false, "Element", GeneratedWriteContextReasons.LinkSourceChanged)]
    [InlineData("Loaded", "fp", true, "Element", GeneratedWriteContextReasons.LinkTransformChanged)]
    [InlineData("Loaded", "fp", false, "NotFound", GeneratedWriteContextReasons.LinkedElementNotFound)]
    [InlineData("Loaded", "fp", false, "ElementType", GeneratedWriteContextReasons.LinkedElementType)]
    [InlineData("Loaded", "fp", false, "NestedLink", GeneratedWriteContextReasons.LinkedNestedLink)]
    public void Resolve_reports_the_first_linked_stale_reason(
        string status,
        string fingerprint,
        bool moved,
        string kind,
        string reason)
    {
        var model = new FakeHostModel();
        model.AddView(GeneratedWriteContextFixtures.ViewRef);
        var linked = new FakeLinkedLookup
        {
            Status = Enum.Parse<LinkedLinkStatus>(status),
            Fingerprint = fingerprint,
            Transform = moved ? new PatternLinkTransform(2, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1) : PatternLinkTransform.Identity,
            Kind = Enum.Parse<LinkedElementKind>(kind),
        };
        var snapshot = GeneratedWriteContextSnapshot.Create(
            "doc-a",
            GeneratedWriteContextFixtures.ViewRef,
            "Level 1",
            [],
            [Entry("link-a", "fp", PatternLinkTransform.Identity, "elem")]);

        Assert.False(GeneratedWriteContextRules.TryResolve(snapshot, "doc-a", model.Lookup, out var inputs, out var failure, linked));

        Assert.Null(inputs);
        Assert.Equal(GeneratedWriteContextCodes.Stale, failure.Code);
        Assert.Equal(reason, failure.StaleReason);
    }

    [Fact]
    public void Resolve_names_document_view_and_host_element_failures()
    {
        var model = new FakeHostModel();
        Assert.Equal(GeneratedWriteContextReasons.DocumentMismatch, StaleReason(GeneratedWriteContextFixtures.Snapshot(), "doc-b", model));

        model.AddElement("not-a-view");
        Assert.Equal(
            GeneratedWriteContextReasons.ActiveViewNotFound,
            StaleReason(GeneratedWriteContextFixtures.Snapshot(activeViewRef: "not-a-view"), "doc-a", model));

        model.AddView(GeneratedWriteContextFixtures.ViewRef);
        Assert.Equal(
            GeneratedWriteContextReasons.HostElementNotFound,
            StaleReason(GeneratedWriteContextFixtures.Snapshot(selected: ["missing"]), "doc-a", model));
    }

    [Fact]
    public void Intent_fingerprint_changes_when_only_the_linked_context_changes()
    {
        var store = new EphemeralWriteIntentStore();
        var host = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent(GeneratedWriteContextFixtures.Snapshot()));
        var linked = store.TryCreateGeneratedCSharpWrite(
            "instance-a",
            "doc-a",
            Intent(GeneratedWriteContextSnapshot.Create("doc-a", GeneratedWriteContextFixtures.ViewRef, "Level 1", [], [Entry("link-a", "fp", PatternLinkTransform.Identity, "elem")])));

        Assert.NotEqual(host.IntentFingerprint, linked.IntentFingerprint);
    }

    private static string StaleReason(GeneratedWriteContextSnapshot snapshot, string documentId, FakeHostModel model)
    {
        Assert.False(GeneratedWriteContextRules.TryResolve(snapshot, documentId, model.Lookup, out _, out var failure));
        return failure.StaleReason!;
    }

    private static LinkedReferenceFacts Facts(
        string instanceId,
        string elementId,
        LinkedLinkStatus link = LinkedLinkStatus.Loaded,
        LinkedElementKind element = LinkedElementKind.Element,
        PatternLinkTransform? transform = null)
    {
        return new LinkedReferenceFacts(link, link == LinkedLinkStatus.Loaded ? "fp" : "", element, instanceId, elementId, transform ?? PatternLinkTransform.Identity);
    }

    private static LinkedContextEntry Entry(string instanceId, string fingerprint, PatternLinkTransform transform, string elementId)
    {
        return new LinkedContextEntry(instanceId, fingerprint, transform, elementId);
    }

    private static bool Capture(
        IReadOnlyList<string?> selected,
        IReadOnlyList<SelectionReferenceObservation> references,
        out GeneratedWriteContextSnapshot? snapshot,
        out GeneratedWriteContextFailure failure)
    {
        return GeneratedWriteContextRules.TryCapture(
            "doc-a",
            GeneratedWriteContextFixtures.ViewRef,
            "Level 1",
            selected,
            references,
            out snapshot,
            out failure);
    }

    private static GeneratedCSharpWriteIntent Intent(GeneratedWriteContextSnapshot context)
    {
        var preview = GeneratedWritePreviewBuilder.Build([], [], [], null, otherDocumentsUnchanged: true);
        return new GeneratedCSharpWriteIntent
        {
            Source = "return 0;",
            SourceSha256 = new string('a', 64),
            AssemblyBytes = [1, 2, 3, 4],
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            Api = new RevitApiIdentity("RevitAPI", "26.5.0.0", "none", 1),
            ChangeGeneration = 0,
            Context = context,
            ExpectedAdded = 0,
            ExpectedDeleted = 0,
            ScriptResult = "{}",
            Lines = preview.ToLines(),
            Preview = preview,
        };
    }

    private static byte[] Fixture(string name)
    {
        var resource = typeof(GeneratedWriteContextTests).Assembly.GetManifestResourceNames()
            .Single(item => item.EndsWith(name, StringComparison.Ordinal));
        using var stream = typeof(GeneratedWriteContextTests).Assembly.GetManifestResourceStream(resource)!;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        for (var index = 0; (index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0; index += value.Length)
        {
            count++;
        }

        return count;
    }

    private static string Slice(string source, string start, string end)
    {
        var startIndex = source.IndexOf(start, StringComparison.Ordinal);
        var endIndex = source.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
        Assert.True(startIndex >= 0 && endIndex > startIndex, start + " .. " + end);
        return source[startIndex..endIndex];
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }

    private sealed class FakeLinkedLookup : IGeneratedWriteLinkedLookup
    {
        public RevitLinkInstance Instance { get; } = (RevitLinkInstance)RuntimeHelpers.GetUninitializedObject(typeof(RevitLinkInstance));

        public Element Element { get; } = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));

        public LinkedLinkStatus Status { get; set; } = LinkedLinkStatus.Loaded;

        public string Fingerprint { get; set; } = "fp";

        public PatternLinkTransform Transform { get; set; } = PatternLinkTransform.Identity;

        public LinkedElementKind Kind { get; set; } = LinkedElementKind.Element;

        public int InstanceReads { get; private set; }

        public RevitLinkInstance? GetInstance(string linkInstanceUniqueId)
        {
            InstanceReads++;
            return Status == LinkedLinkStatus.NotFound ? null : Instance;
        }

        public LinkedLinkFacts GetLink(string linkInstanceUniqueId)
        {
            return new LinkedLinkFacts(Status, Status == LinkedLinkStatus.Loaded ? Fingerprint : "");
        }

        public PatternLinkTransform? GetTransform(string linkInstanceUniqueId)
        {
            return Transform;
        }

        public LinkedElementKind GetElement(string linkInstanceUniqueId, string linkedElementUniqueId, out Element? element)
        {
            element = Kind == LinkedElementKind.Element ? Element : null;
            return Kind;
        }
    }

    private sealed class FakeHostModel
    {
        private readonly Dictionary<string, Element> _elements = new(StringComparer.Ordinal);

        public List<string> Requested { get; } = [];

        public Element AddElement(string elementRef)
        {
            var element = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
            _elements.Add(elementRef, element);
            return element;
        }

        public View AddView(string elementRef)
        {
            var view = (View)RuntimeHelpers.GetUninitializedObject(typeof(View));
            _elements.Add(elementRef, view);
            return view;
        }

        public Element? Lookup(string elementRef)
        {
            Requested.Add(elementRef);
            return _elements.GetValueOrDefault(elementRef);
        }
    }
}
