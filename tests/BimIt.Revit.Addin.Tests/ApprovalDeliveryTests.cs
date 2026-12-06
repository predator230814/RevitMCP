using BimIt.Revit.Addin.Approval;
using Xunit;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.Tests;

public sealed class ApprovalDeliveryTests
{
    [Fact]
    public async Task An_undelivered_review_does_not_block_the_next_preview()
    {
        var harness = new Harness();
        var first = harness.CreateIntent();
        var second = harness.CreateIntent();
        harness.Surface.Deliverable = false;

        var requested = await harness.Present(first);
        Assert.Equal(ApprovalReviewStatus.Started, requested.Status);
        Assert.Equal(ApprovalPresentationDelivery.Requested, requested.Delivery);
        Assert.Empty(harness.Publisher.Outcomes);

        var replacement = await harness.Present(second);
        Assert.Equal(ApprovalReviewStatus.Started, replacement.Status);
        Assert.Equal(ApprovalPresentationDelivery.Requested, replacement.Delivery);
        Assert.Equal(("presentation_unavailable", first), harness.Publisher.Outcomes.Single());
        Assert.Equal(ApprovalReviewStatus.Busy, harness.Controller.BeginReview(first, "doc-a", ControlledWriteIntentKind.GeneratedCSharpWrite).Status);
    }

    [Fact]
    public async Task A_delivered_review_stays_and_a_different_intent_is_busy()
    {
        var harness = new Harness();
        var first = harness.CreateIntent();
        var second = harness.CreateIntent();
        harness.Surface.Deliverable = true;

        var delivered = await harness.Present(first);
        Assert.Equal(ApprovalPresentationDelivery.Requested, delivered.Delivery);
        harness.Ui.ConfirmDelivery(delivered.SessionRef);
        Assert.Equal(ApprovalPresentationDelivery.Delivered, harness.Ui.Delivery);
        var before = harness.Surface.LastJson;

        var busy = await harness.Present(second);
        Assert.Equal(ApprovalReviewStatus.Busy, busy.Status);
        Assert.Null(busy.SessionRef);
        Assert.Equal(before, harness.Surface.LastJson);
        harness.Ui.ReportPreviewPresentation(busy, second, "doc-a");
        Assert.Contains(("presentation_busy", second), harness.Publisher.Outcomes);
        Assert.Equal(ApprovalReviewStatus.AlreadyActive, harness.Controller.BeginReview(first, "doc-a", ControlledWriteIntentKind.GeneratedCSharpWrite).Status);
    }

    [Fact]
    public async Task A_failed_refresh_does_not_dismiss_the_current_review()
    {
        var harness = new Harness();
        var intent = harness.CreateIntent();
        var started = await harness.Present(intent);
        Assert.Equal(ApprovalReviewStatus.Started, started.Status);

        harness.Gate.PrimarySucceeds = false;
        var again = await harness.Present(intent);
        Assert.Equal(ApprovalReviewStatus.AlreadyActive, again.Status);
        Assert.NotNull(harness.Ui.Current);
        Assert.Equal(started.SessionRef, harness.Ui.Current!.SessionRef);
    }

    [Fact]
    public async Task Surface_failure_releases_a_generated_write_review_without_approving_it()
    {
        var harness = new Harness();
        var intent = harness.CreateIntent();
        harness.Surface.Deliverable = false;
        var started = await harness.Present(intent);
        harness.Surface.Deliverable = true;
        harness.Ui.ConfirmDelivery(started.SessionRef);
        Assert.Equal(ApprovalPresentationDelivery.Delivered, harness.Ui.Delivery);
        Assert.Equal(("awaiting_approval", intent), harness.Publisher.Outcomes.Single());

        harness.Ui.FailDelivery();
        Assert.Null(harness.Ui.Current);
        Assert.Contains(("presentation_unavailable", intent), harness.Publisher.Outcomes);
        var restarted = await harness.Present(intent);
        Assert.Equal(ApprovalReviewStatus.Started, restarted.Status);
    }

    [Fact]
    public void Failure_titles_follow_the_transaction_outcome_and_do_not_repeat_the_message_as_the_title()
    {
        var unverified = GeneratedCSharpWriteApproveApplyResult.Fail(
            "CSHARP_WRITE_UNVERIFIED",
            "La transaction a été validée, mais la vérification d'impact n'a pas confirmé le preview.",
            GeneratedWriteFailurePresentation.CommittedUnverified);
        Assert.DoesNotContain("n'a pas été appliquée", unverified.Title, StringComparison.Ordinal);
        Assert.Equal("committed_unverified", unverified.OutcomeToken);
        Assert.NotEqual(unverified.Title, unverified.Message);

        var unknown = GeneratedCSharpWriteApproveApplyResult.Fail(
            "CSHARP_WRITE_INDETERMINATE",
            "Le résultat de l'application précédente est indéterminé. Aucun nouveau changement.",
            GeneratedWriteFailurePresentation.Indeterminate);
        Assert.DoesNotContain("n'a pas été appliquée", unknown.Title, StringComparison.Ordinal);
        Assert.Equal("indeterminate", unknown.OutcomeToken);

        var notApplied = GeneratedCSharpWriteApproveApplyResult.Fail(
            "CSHARP_WRITE_STALE",
            "Le document Revit a changé après le preview. Aucune modification n'a été appliquée.");
        Assert.Equal("La modification n'a pas été appliquée", notApplied.Title);
        Assert.Equal("failed", notApplied.OutcomeToken);

        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var failure = page.Split("const headingText", 2)[1].Split("function setApprovalActionsEnabled", 2)[0];
        Assert.Contains("line !== headingText && line !== message", failure, StringComparison.Ordinal);
        Assert.Contains("${escapeHtml(headingText)}", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_ready_page_does_not_count_as_delivery_until_that_session_is_posted()
    {
        var harness = new Harness();
        var intent = harness.CreateIntent();
        harness.Surface.Deliverable = true;
        var started = await harness.Present(intent);
        Assert.Equal(ApprovalPresentationDelivery.Requested, started.Delivery);
        harness.Ui.ConfirmDelivery("other-session");
        Assert.Equal(ApprovalPresentationDelivery.Requested, harness.Ui.Delivery);
        Assert.Empty(harness.Publisher.Outcomes);
        harness.Ui.ConfirmDelivery(started.SessionRef);
        Assert.Equal(ApprovalPresentationDelivery.Delivered, harness.Ui.Delivery);
        Assert.Equal(("awaiting_approval", intent), harness.Publisher.Outcomes.Single());
    }

    [Fact]
    public async Task A_document_change_clears_the_card_and_the_next_preview_starts()
    {
        var harness = new Harness();
        var first = harness.CreateIntent();
        var started = await harness.Present(first);
        harness.Ui.ConfirmDelivery(started.SessionRef);

        Assert.Equal(ApprovalObservation.Ended, harness.Provider.ObserveActiveDocument("doc-b"));
        harness.Ui.ReconcileAuthoritativeSession();
        Assert.Null(harness.Ui.Current);
        Assert.Contains(("stale", first), harness.Publisher.Outcomes);

        harness.Gate.DocumentId = "doc-b";
        var second = harness.CreateIntent("doc-b");
        var replacement = await harness.Present(second);
        Assert.Equal(ApprovalReviewStatus.Started, replacement.Status);
        Assert.Equal(replacement.SessionRef, harness.Ui.Current!.SessionRef);
    }

    [Fact]
    public async Task An_expired_review_is_cleared_and_the_next_preview_starts()
    {
        var clock = new ManualTime();
        var harness = new Harness(clock);
        var first = harness.CreateIntent();
        var started = await harness.Present(first);
        harness.Ui.ConfirmDelivery(started.SessionRef);
        clock.Advance(TimeSpan.FromMinutes(11));

        var second = harness.CreateIntent();
        var replacement = await harness.Present(second);
        Assert.Equal(ApprovalReviewStatus.Started, replacement.Status);
        Assert.Contains(("expired", first), harness.Publisher.Outcomes);
        Assert.Equal(replacement.SessionRef, harness.Ui.Current!.SessionRef);
    }

    [Fact]
    public async Task Closing_the_document_expires_the_card_without_a_new_preview()
    {
        var harness = new Harness();
        var first = harness.CreateIntent();
        var started = await harness.Present(first);
        harness.Ui.ConfirmDelivery(started.SessionRef);
        harness.Provider.ForgetDocument("doc-a");
        harness.Store.ForgetDocument("doc-a");
        harness.Ui.ReconcileAuthoritativeSession();
        Assert.Null(harness.Ui.Current);
        Assert.Contains(("expired", first), harness.Publisher.Outcomes);

        harness.Gate.DocumentId = "doc-b";
        var second = harness.CreateIntent("doc-b");
        var replacement = await harness.Present(second);
        Assert.Equal(ApprovalReviewStatus.Started, replacement.Status);
    }

    [Fact]
    public async Task Reconciliation_during_apply_does_not_drop_the_recorded_decision()
    {
        var harness = new Harness();
        var intent = harness.CreateIntent();
        var started = await harness.Present(intent);
        harness.Ui.ConfirmDelivery(started.SessionRef);
        var calls = 0;
        harness.Ui.BindGeneratedCSharpWriteApproveApply(new CallbackApply(() =>
        {
            calls++;
            harness.Provider.ObserveActiveDocument(null);
            harness.Ui.ReconcileAuthoritativeSession();
            Assert.Equal(started.SessionRef, harness.Ui.Current?.SessionRef);
        }));

        var applied = harness.Ui.Dispatch(
            "{\"type\":\"approveCurrent\",\"sessionRef\":\"" + started.SessionRef + "\"}",
            "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.Applied, applied.Kind);
        Assert.Equal(1, calls);
        Assert.DoesNotContain(harness.Publisher.Outcomes, item => item.Outcome is "stale" or "expired");

        var again = harness.Ui.Dispatch(
            "{\"type\":\"approveCurrent\",\"sessionRef\":\"" + started.SessionRef + "\"}",
            "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.Rejected, again.Kind);
        Assert.Equal(1, calls);
    }

    private static string RepoRoot()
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

        throw new InvalidOperationException("Repository root was not found.");
    }

    private sealed class ManualTime : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _timestamp;

        public void Advance(TimeSpan by) => _timestamp += by.Ticks;
    }

    private sealed class CallbackApply : IGeneratedCSharpWriteApproveApply
    {
        private readonly Action _during;

        public CallbackApply(Action during)
        {
            _during = during;
        }

        public GeneratedCSharpWriteApproveApplyResult ApplyApprovedLocally(string documentId, string intentRef, object revitApplication)
        {
            _during();
            return GeneratedCSharpWriteApproveApplyResult.Ok(["ok"], "BIM-IT Generated C# Action", "Committed", new string('a', 64));
        }
    }

    private sealed class Harness
    {
        public Harness(TimeProvider? clock = null)
        {
            Store = new EphemeralWriteIntentStore(clock);
            Provider = new RevitLocalApprovalProviderStateMachine(Store, sessionRefFactory: () => "session-" + Guid.NewGuid().ToString("N"));
            Controller = new RevitLocalApprovalInteractionController(Store, Provider);
            Ui = new ApprovalUiRuntime();
            Surface = new DeliverySurface();
            Ui.RegisterPrimary(Surface);
            Publisher = new RecordingPublisher();
            Ui.BindOutcomePublisher(Publisher);
            Gate = new ScriptedGate();
            var adapter = new RevitLocalApprovalPresentationAdapter(Controller, Ui, Gate);
            Ui.Attach(adapter, Controller);
        }

        public EphemeralWriteIntentStore Store { get; }

        public RevitLocalApprovalProviderStateMachine Provider { get; }

        public RevitLocalApprovalInteractionController Controller { get; }

        public ApprovalUiRuntime Ui { get; }

        public DeliverySurface Surface { get; }

        public RecordingPublisher Publisher { get; }

        public ScriptedGate Gate { get; }

        public string CreateIntent(string documentId = "doc-a")
        {
            var preview = GeneratedWritePreviewBuilder.Build(
                [new ObservedWriteObject { Kind = ObservedWriteKind.Element, Category = "Luminaires" }],
                [],
                [],
                null,
                otherDocumentsUnchanged: true);
            var created = Store.TryCreateGeneratedCSharpWrite("instance-a", documentId, new GeneratedCSharpWriteIntent
            {
                Source = "return 1;",
                SourceSha256 = new string('a', 64),
                AssemblyBytes = [1],
                PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
                Api = new RevitApiIdentity("RevitAPI", "26.5.10.0", "none", 1),
                ChangeGeneration = 0,
                Context = GeneratedWriteContextFixtures.Snapshot(documentId),
                ExpectedAdded = 1,
                ExpectedDeleted = 0,
                ScriptResult = "{}",
                Lines = preview.ToLines(),
                Preview = preview,
            });
            Assert.Equal(IntentStoreCreateStatus.Created, created.Status);
            return created.IntentRef!;
        }

        public Task<ApprovalPresentationResult> Present(string intentRef)
        {
            return Ui.PresentReviewAsync(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite, CancellationToken.None);
        }
    }

    private sealed class DeliverySurface : IApprovalDeliveryTarget
    {
        public bool Deliverable { get; set; } = true;

        public string? LastJson { get; private set; }

        public bool IsDeliverable => Deliverable;

        public void Publish(string json) => LastJson = json;

        public void Clear() => LastJson = "{\"type\":\"clearReview\"}";
    }

    private sealed class RecordingPublisher : IControlledWriteOutcomePublisher
    {
        public List<(string Outcome, string? IntentRef)> Outcomes { get; } = [];

        public void Publish(string outcome, string? intentRef, string? documentId, string? summary)
        {
            Outcomes.Add((outcome, intentRef));
        }
    }

    private sealed class ScriptedGate : IApprovalRevitGate
    {
        public bool PrimarySucceeds { get; set; } = true;

        public string DocumentId { get; set; } = "doc-a";

        public Task<ApprovalPresentationResult> InvokeAsync(
            CancellationToken cancellationToken,
            Func<string?, Func<bool>, Func<bool>, ApprovalPresentationResult> present)
        {
            return Task.FromResult(present(DocumentId, () => PrimarySucceeds, () => false));
        }

        public Task<ApprovalUiDispatchResult> DispatchAsync(
            CancellationToken cancellationToken,
            Func<object?, string?, ApprovalUiDispatchResult> dispatch)
        {
            return Task.FromResult(dispatch(new object(), DocumentId));
        }
    }
}
