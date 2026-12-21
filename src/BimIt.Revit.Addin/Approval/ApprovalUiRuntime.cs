using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Addin.Intents;

namespace BimIt.Revit.Addin.Approval;

internal enum ApprovalPresentationRole
{
    None,
    Primary,
    Fallback,
}

internal interface IApprovalPaneSurface
{
    void BeginAfterShow();

    void Post(string json);

    void DisposeSurface();
}

/// <summary>
/// Process-owned approval presentation state. It is not a static singleton.
/// It coordinates the pane host and the current transient render model.
/// It does not own the intent store, provider, or interaction controller.
/// </summary>
internal sealed class ApprovalUiRuntime
{
    private RevitLocalApprovalPresentationAdapter? _adapter;
    private RevitLocalApprovalInteractionController? _controller;
    private IGeneratedCSharpWriteApproveApply? _generatedWriteApproveApply;
    private IApprovalPaneSurface? _surface;
    private IApprovalPresentationTarget? _primary;
    private IApprovalPresentationTarget? _fallback;
    private ApprovalReviewRenderModel? _current;
    private ApprovalPresentationRole _presentedOn;
    private ApprovalPresentationDelivery _delivery;
    private string? _presentedIntentRef;
    private string? _presentedDocumentId;
    private bool _presentedIsGeneratedWrite;
    private IControlledWriteOutcomePublisher? _outcomes;
    private bool _unavailable;
    private bool _stopped;
    private bool _showRequested;
    private int _actionInFlight;
    private int _generatedWriteApplyStarted;

    public bool IsUnavailable => _unavailable;

    public bool IsStopped => _stopped;

    public bool ShowRequested => _showRequested;

    public ApprovalPresentationDelivery Delivery => _delivery;

    public ApprovalReviewRenderModel? Current => _current;

    public string? CurrentRenderJson => _current is null || _stopped ? null : ApprovalReviewJson.SerializeRender(_current);

    public void MarkUnavailable() => _unavailable = true;

    public void RegisterPrimary(IApprovalPresentationTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _primary = target;
    }

    public void RegisterSurface(IApprovalPaneSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        _surface = surface;
        _fallback = new ApprovalPanePresentationTarget(surface);
    }

    public void Attach(RevitLocalApprovalPresentationAdapter adapter, RevitLocalApprovalInteractionController controller)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(controller);
        _adapter = adapter;
        _controller = controller;
    }

    /// <summary>
    /// Generated-write hook: Approve on a C# write preview applies the same intent locally.
    /// </summary>
    public void BindGeneratedCSharpWriteApproveApply(IGeneratedCSharpWriteApproveApply apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        _generatedWriteApproveApply = apply;
    }

    public void BindOutcomePublisher(IControlledWriteOutcomePublisher publisher)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        _outcomes = publisher;
    }

    public void RememberPresentedIntent(string? intentRef, string? documentId, bool generatedWrite)
    {
        _presentedIntentRef = intentRef;
        _presentedDocumentId = documentId;
        _presentedIsGeneratedWrite = generatedWrite;
    }

    /// <summary>
    /// Drops a review that was never delivered and still cannot be delivered.
    /// A delivered review stays so the person can decide it.
    /// </summary>
    public bool ReleaseUndelivered()
    {
        if (_stopped || _current is null || _delivery != ApprovalPresentationDelivery.Requested)
        {
            return false;
        }

        if (_primary is not IApprovalDeliveryTarget target || target.IsDeliverable)
        {
            // A page that can receive messages has not accepted this session.
            return false;
        }

        EndPending("presentation_unavailable");
        return true;
    }

    public void ConfirmDelivery(string? sessionRef)
    {
        if (_stopped || _current is null || _presentedOn != ApprovalPresentationRole.Primary)
        {
            return;
        }

        if (string.IsNullOrEmpty(sessionRef)
            || !string.Equals(_current.SessionRef, sessionRef, StringComparison.Ordinal))
        {
            return;
        }

        if (_delivery == ApprovalPresentationDelivery.Delivered)
        {
            return;
        }

        _delivery = ApprovalPresentationDelivery.Delivered;
        PublishOutcome("awaiting_approval", null);
    }

    /// <summary>
    /// Drops a card whose session the provider no longer holds.
    /// An apply already in flight stays with that apply.
    /// </summary>
    public void ReconcileAuthoritativeSession()
    {
        if (_stopped || _current is null || _controller is null)
        {
            return;
        }

        if (Volatile.Read(ref _actionInFlight) != 0 || Volatile.Read(ref _generatedWriteApplyStarted) != 0)
        {
            return;
        }

        if (_controller.SessionIsActive(_current.SessionRef))
        {
            return;
        }

        EndPending(_controller.IntentIsLive(_presentedIntentRef) ? "stale" : "expired");
    }

    public void FailDelivery()
    {
        if (_stopped || _current is null || _presentedOn != ApprovalPresentationRole.Primary)
        {
            return;
        }

        EndPending("presentation_unavailable");
    }

    public void ReportPreviewPresentation(ApprovalPresentationResult presented, string intentRef, string documentId)
    {
        var outcome = presented.Status switch
        {
            ApprovalReviewStatus.Busy => "presentation_busy",
            ApprovalReviewStatus.Unavailable => "presentation_unavailable",
            ApprovalReviewStatus.Terminal => "stale",
            ApprovalReviewStatus.Started or ApprovalReviewStatus.AlreadyActive
                when presented.Delivery == ApprovalPresentationDelivery.Requested => "presentation_requested",
            ApprovalReviewStatus.Started or ApprovalReviewStatus.AlreadyActive => "awaiting_approval",
            _ => null,
        };
        if (outcome is null)
        {
            return;
        }

        var summary = outcome switch
        {
            "presentation_busy" => "Un autre aperçu attend déjà une décision. Celui-ci n'est pas affiché.",
            "presentation_unavailable" => "L'aperçu n'a pas pu être présenté.",
            "presentation_requested" => "La demande d'affichage est en cours. L'aperçu n'est pas encore confirmé à l'écran.",
            "awaiting_approval" => "L'aperçu est affiché et attend l'approbation de la personne.",
            "stale" => "Cet aperçu n'est plus actionnable.",
            _ => null,
        };
        _outcomes?.Publish(outcome, intentRef, documentId, summary);
    }

    public void Detach()
    {
        _stopped = true;
        _current = null;
        _showRequested = false;
        _adapter = null;
        _controller = null;
        _generatedWriteApproveApply = null;
        Interlocked.Exchange(ref _generatedWriteApplyStarted, 0);
    }

    public void Shutdown()
    {
        Detach();
        var surface = _surface;
        _surface = null;
        surface?.DisposeSurface();
    }

    public Task<ApprovalPresentationResult> PresentReviewAsync(string? intentRef, CancellationToken cancellationToken)
    {
        return PresentReviewAsync(intentRef, ControlledWriteIntentKind.ParameterUpdates, cancellationToken);
    }

    public Task<ApprovalPresentationResult> PresentReviewAsync(
        string? intentRef,
        ControlledWriteIntentKind expectedKind,
        CancellationToken cancellationToken)
    {
        var adapter = _adapter;
        if (_stopped || adapter is null)
        {
            return Task.FromResult(new ApprovalPresentationResult(ApprovalReviewStatus.Unavailable, null));
        }

        return adapter.PresentReviewAsync(intentRef, expectedKind, cancellationToken);
    }

    public void ReceivePageMessage(string? json)
    {
        var adapter = _adapter;
        if (_stopped || adapter is null)
        {
            return;
        }

        var task = adapter.DispatchCurrentAsync(json, CancellationToken.None);
        _ = task.ContinueWith(
            static (completed, state) =>
            {
                if (completed.IsFaulted && state is ApprovalUiRuntime runtime)
                {
                    runtime._surface?.Post(ApprovalReviewJson.SerializeDispatch(ApprovalUiDispatchResult.Unavailable(reviewRemains: false)));
                }
            },
            this,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    public void BeginAfterShow() => _surface?.BeginAfterShow();

    /// <summary>
    /// Closes a pending generated-write review without a decision when that preference is off.
    /// An apply already in flight stays with the apply path, which re-reads enablement.
    /// Reviews for other capabilities are left unchanged.
    /// </summary>
    public bool DismissPendingGeneratedWrite()
    {
        if (_stopped || _current?.GeneratedCSharpWrite is null)
        {
            return false;
        }

        if (Volatile.Read(ref _actionInFlight) != 0 || Volatile.Read(ref _generatedWriteApplyStarted) != 0)
        {
            return false;
        }

        EndPending("dismissed");
        return true;
    }

    public bool TryPresent(ApprovalReviewRenderModel model, Func<bool> showPrimary, Func<bool> showFallback)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(showPrimary);
        ArgumentNullException.ThrowIfNull(showFallback);
        if (_stopped || _unavailable)
        {
            return false;
        }

        if (_current is not null && !string.Equals(_current.SessionRef, model.SessionRef, StringComparison.Ordinal))
        {
            return false;
        }

        var previous = _current;
        var previousRole = _presentedOn;
        var previousDelivery = _delivery;
        _current = model;
        _showRequested = true;
        Interlocked.Exchange(ref _generatedWriteApplyStarted, 0);
        var json = ApprovalReviewJson.SerializeRender(model);
        if (TryOne(_primary, showPrimary, model, json, ApprovalPresentationRole.Primary))
        {
            _fallback?.Clear();
            return true;
        }

        if (TryOne(_fallback, showFallback, model, json, ApprovalPresentationRole.Fallback))
        {
            _primary?.Clear();
            _delivery = ApprovalPresentationDelivery.Delivered;
            return true;
        }

        _current = previous;
        _presentedOn = previousRole;
        _delivery = previousDelivery;
        _showRequested = previous is not null;
        return false;
    }

    public void ClearReview()
    {
        _current = null;
        _showRequested = false;
        _presentedOn = ApprovalPresentationRole.None;
        _delivery = ApprovalPresentationDelivery.None;
        _presentedIntentRef = null;
        _presentedDocumentId = null;
        _presentedIsGeneratedWrite = false;
        _primary?.Clear();
        _fallback?.Clear();
    }

    public void NotifyInitializationFailed()
    {
        if (_presentedOn != ApprovalPresentationRole.Primary)
        {
            EndPending("presentation_unavailable");
        }
    }

    public void NotifyHostDisposed()
    {
        _surface = null;
        _fallback = null;
        if (_presentedOn == ApprovalPresentationRole.Fallback)
        {
            EndPending("presentation_unavailable");
        }
    }

    public ApprovalUiDispatchResult Dispatch(string? json, string? activeDocumentId)
    {
        return Dispatch(revitApplication: null, json, activeDocumentId);
    }

    public ApprovalUiDispatchResult Dispatch(object? revitApplication, string? json, string? activeDocumentId)
    {
        if (_stopped || _controller is null)
        {
            return ApprovalUiDispatchResult.Unavailable(reviewRemains: false);
        }

        if (Volatile.Read(ref _actionInFlight) != 0)
        {
            return Post(ApprovalUiDispatchResult.Rejected());
        }

        var parsed = ApprovalMessageParser.Parse(json);
        if (!parsed.Accepted || parsed.SessionRef is null)
        {
            return Post(ApprovalUiDispatchResult.Rejected());
        }

        if (_current is null || !string.Equals(parsed.SessionRef, _current.SessionRef, StringComparison.Ordinal))
        {
            return Post(ApprovalUiDispatchResult.Rejected());
        }

        if (Interlocked.Exchange(ref _actionInFlight, 1) != 0)
        {
            return Post(ApprovalUiDispatchResult.Rejected());
        }

        try
        {
            var preview = _current.GeneratedCSharpWrite?.Preview;
            var result = parsed.Kind switch
            {
                ApprovalInboundKind.ApproveCurrent => Approve(revitApplication, parsed.SessionRef, activeDocumentId),
                ApprovalInboundKind.RejectCurrent => Map(_controller.RejectCurrent(parsed.SessionRef, activeDocumentId)),
                ApprovalInboundKind.DismissCurrent => MapDismiss(_controller.DismissCurrent(parsed.SessionRef)),
                _ => ApprovalUiDispatchResult.Rejected(),
            };

            var presentedOn = _presentedOn;
            if (!result.ReviewRemains && result.Kind is not (ApprovalUiDispatchKind.Applied or ApprovalUiDispatchKind.ApplyFailed))
            {
                if (result.Kind == ApprovalUiDispatchKind.Dismissed)
                {
                    PublishOutcome("dismissed", null);
                }
                else if (result.Kind == ApprovalUiDispatchKind.Recorded)
                {
                    PublishOutcome("rejected", null);
                }
                else if (result.Kind == ApprovalUiDispatchKind.Unavailable)
                {
                    PublishOutcome(_controller?.IntentIsLive(_presentedIntentRef) == true ? "stale" : "expired", null);
                }

                ClearReview();
                // Clear already wiped the Assistant card. Keep actionResult on the fallback pane only.
                if (presentedOn == ApprovalPresentationRole.Fallback)
                {
                    _fallback?.Publish(ApprovalReviewJson.SerializeDispatch(result));
                }

                return result;
            }

            if (result.Kind is ApprovalUiDispatchKind.Applied or ApprovalUiDispatchKind.ApplyFailed)
            {
                // Drop review authority, but keep the terminal phase visible on the presented surface.
                _current = null;
                _showRequested = false;
                _delivery = ApprovalPresentationDelivery.None;
                PublishDispatch(presentedOn, result, preview);
                _presentedOn = ApprovalPresentationRole.None;
                _presentedIntentRef = null;
                _presentedIsGeneratedWrite = false;
                return result;
            }

            return PublishDispatch(presentedOn, result);
        }
        finally
        {
            Interlocked.Exchange(ref _actionInFlight, 0);
        }
    }

    private ApprovalUiDispatchResult Approve(object? revitApplication, string sessionRef, string? activeDocumentId)
    {
        var controller = _controller;
        var writeApply = _generatedWriteApproveApply;
        if (controller is null)
        {
            return ApprovalUiDispatchResult.Unavailable(reviewRemains: false);
        }

        var writePreview = _current?.GeneratedCSharpWrite?.Preview;
        var decided = controller.ApproveCurrent(sessionRef, activeDocumentId);
        if (decided.Status != ApprovalCommandStatus.Recorded
            || decided.Kind != ControlledWriteIntentKind.GeneratedCSharpWrite
            || decided.IntentRef is null
            || writePreview is null
            || writeApply is null)
        {
            return Map(decided);
        }

        if (Interlocked.Exchange(ref _generatedWriteApplyStarted, 1) != 0)
        {
            PublishOutcome("failed", "Une application est déjà en cours ou a déjà été tentée pour ce preview.");
            return ApprovalUiDispatchResult.ApplyFailed(
                "La modification n'a pas été appliquée",
                "Une application est déjà en cours ou a déjà été tentée pour ce preview.",
                ["Une application est déjà en cours ou a déjà été tentée pour ce preview."]);
        }

        PublishOutcome("applying", "BIM-IT applique exactement le preview approuvé.");
        Post(ApprovalUiDispatchResult.Applying());
        GeneratedCSharpWriteApproveApplyResult outcome;
        try
        {
            outcome = writeApply.ApplyApprovedLocally(
                activeDocumentId ?? "",
                decided.IntentRef,
                revitApplication ?? new object());
        }
        catch (Exception)
        {
            var unknown = GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_INDETERMINATE",
                "BIM-IT n'a pas pu confirmer le résultat de l'application.",
                GeneratedWriteFailurePresentation.Indeterminate);
            PublishOutcome(unknown.OutcomeToken ?? "indeterminate", unknown.Message);
            return ApprovalUiDispatchResult.ApplyFailed(unknown.Title, unknown.Message, unknown.SummaryLines);
        }

        if (outcome.Applied)
        {
            PublishOutcome(outcome.OutcomeToken ?? "applied_verified", outcome.Message);
            return ApprovalUiDispatchResult.Applied(outcome.Title, outcome.SummaryLines);
        }

        PublishOutcome(outcome.OutcomeToken ?? "failed", string.IsNullOrWhiteSpace(outcome.Message) ? null : outcome.Message);
        return ApprovalUiDispatchResult.ApplyFailed(outcome.Title, outcome.Message, outcome.SummaryLines);
    }

    private bool TryOne(
        IApprovalPresentationTarget? target,
        Func<bool> show,
        ApprovalReviewRenderModel model,
        string json,
        ApprovalPresentationRole role)
    {
        if (target is null)
        {
            return false;
        }

        var shown = false;
        try
        {
            shown = show();
        }
        catch (Exception)
        {
            shown = false;
        }

        if (!shown || _stopped || _current is null || !string.Equals(_current.SessionRef, model.SessionRef, StringComparison.Ordinal))
        {
            return false;
        }

        _presentedOn = role;
        _delivery = role == ApprovalPresentationRole.Primary && target is IApprovalDeliveryTarget
            ? ApprovalPresentationDelivery.Requested
            : ApprovalPresentationDelivery.Delivered;
        target.Publish(json);
        return true;
    }

    private void EndPending(string outcome)
    {
        PublishOutcome(outcome, null);
        var session = _current?.SessionRef;
        _current = null;
        _showRequested = false;
        _presentedOn = ApprovalPresentationRole.None;
        _delivery = ApprovalPresentationDelivery.None;
        _presentedIntentRef = null;
        _presentedIsGeneratedWrite = false;
        if (_stopped || _controller is null || session is null)
        {
            return;
        }

        _controller.DismissCurrent(session);
        _primary?.Clear();
        _fallback?.Clear();
    }

    private void PublishOutcome(string outcome, string? summary)
    {
        if (!_presentedIsGeneratedWrite || string.IsNullOrWhiteSpace(_presentedIntentRef))
        {
            return;
        }

        _outcomes?.Publish(outcome, _presentedIntentRef, _presentedDocumentId, summary);
    }

    private sealed class ApprovalPanePresentationTarget : IApprovalPresentationTarget
    {
        private readonly IApprovalPaneSurface _surface;

        public ApprovalPanePresentationTarget(IApprovalPaneSurface surface)
        {
            _surface = surface;
        }

        public void Publish(string json) => _surface.Post(json);

        public void Clear() => _surface.Post(ApprovalReviewJson.SerializeClear());
    }

    private ApprovalUiDispatchResult Post(ApprovalUiDispatchResult result)
        => PublishDispatch(_presentedOn, result);

    private ApprovalUiDispatchResult PublishDispatch(ApprovalPresentationRole role, ApprovalUiDispatchResult result,
        GeneratedWritePreview? appliedPreview = null)
    {
        var json = ApprovalReviewJson.SerializeDispatch(result, appliedPreview);
        switch (role)
        {
            case ApprovalPresentationRole.Primary:
                _primary?.Publish(json);
                break;
            case ApprovalPresentationRole.Fallback:
                _fallback?.Publish(json);
                break;
            default:
                // Fail closed on presentation: never leave Approve visible if a terminal dispatch was produced.
                _primary?.Publish(json);
                _fallback?.Publish(json);
                break;
        }

        return result;
    }

    private static ApprovalUiDispatchResult Map(ApprovalCommandResult result)
    {
        return result.Status switch
        {
            ApprovalCommandStatus.Recorded => ApprovalUiDispatchResult.Recorded(),
            ApprovalCommandStatus.InvalidSession => ApprovalUiDispatchResult.InvalidSession(),
            _ => ApprovalUiDispatchResult.Unavailable(reviewRemains: false),
        };
    }

    private static ApprovalUiDispatchResult MapDismiss(ApprovalDismissResult result)
    {
        return result.Status == ApprovalDismissStatus.Dismissed
            ? ApprovalUiDispatchResult.Dismissed()
            : ApprovalUiDispatchResult.InvalidSession();
    }
}
