using System.Globalization;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.Apply;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.Audit;
using BimIt.Revit.Addin.Capabilities;
using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.Execution;
using BimIt.Revit.Addin.Identity;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Bridge;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

internal sealed class GeneratedCSharpWriteService : IRevitGeneratedCSharpWriteService, IGeneratedCSharpWriteApproveApply
{
    public const string PreviewTransactionName = "BIM-IT Generated C# Preview";

    public const string ApplyTransactionName = "BIM-IT Generated C# Action";

    private readonly BridgeInstanceMetadata _metadata;
    private readonly GeneratedCSharpWriteEnablementStore _enablement;
    private readonly CSharpQueryCompilationService _compiler;
    private readonly RevitExecutionDispatcher _dispatcher;
    private readonly OpenDocumentIdentityService _identity;
    private readonly EphemeralWriteIntentStore _intents;
    private readonly RevitLocalApprovalProviderStateMachine _approval;
    private readonly ApprovalUiRuntime? _approvalUi;
    private readonly ControlledApplyAttemptStore _attempts;
    private readonly ControlledWriteAuditWriter _audit;

    public GeneratedCSharpWriteService(
        BridgeInstanceMetadata metadata,
        GeneratedCSharpWriteEnablementStore enablement,
        CSharpQueryCompilationService compiler,
        RevitExecutionDispatcher dispatcher,
        OpenDocumentIdentityService identity,
        EphemeralWriteIntentStore intents,
        RevitLocalApprovalProviderStateMachine approval,
        ApprovalUiRuntime? approvalUi,
        ControlledApplyAttemptStore attempts,
        ControlledWriteAuditWriter audit)
    {
        _metadata = metadata;
        _enablement = enablement;
        _compiler = compiler;
        _dispatcher = dispatcher;
        _identity = identity;
        _intents = intents;
        _approval = approval;
        _approvalUi = approvalUi;
        _attempts = attempts;
        _audit = audit;
    }

    internal bool IsExecutionEnabled() => _enablement.IsEnabled();

    public async Task<PreviewGeneratedCSharpWriteResult> PreviewAsync(
        PreviewGeneratedCSharpWriteRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsExecutionEnabled())
        {
            throw new BridgeException("CSHARP_WRITE_DISABLED", "The C# generated C# write is off.");
        }

        if (request?.Source is { } tooLong && tooLong.Length > CompilerProtocol.MaxGeneratedWriteSourceCharacters)
        {
            throw new BridgeException(
                "CSHARP_WRITE_SOURCE_TOO_LARGE",
                "The generated C# write source has "
                    + tooLong.Length.ToString(CultureInfo.InvariantCulture)
                    + " characters. The maximum is "
                    + CompilerProtocol.MaxGeneratedWriteSourceCharacters.ToString(CultureInfo.InvariantCulture)
                    + ". Condense the implementation and call the preview again.",
                JsonSerializer.SerializeToElement(new Dictionary<string, int>
                {
                    ["actual_characters"] = tooLong.Length,
                    ["max_characters"] = CompilerProtocol.MaxGeneratedWriteSourceCharacters
                }));
        }

        if (!TrySource(request?.DocumentId, request?.Source, out var documentId, out var source))
        {
            throw new BridgeException("CSHARP_WRITE_INVALID", "The C# generated C# write request is invalid.");
        }

        // Wall-clock for the successful preview attempt: compile + Revit preview session.
        // This is not LLM discovery time and not prior failed repair attempts.
        var analysisStarted = System.Diagnostics.Stopwatch.GetTimestamp();
        var compilation = _compiler.CompileGeneratedCSharpWrite(source);
        if (!compilation.Success || compilation.Pe is null || compilation.Api is null)
        {
            var rejected = GeneratedCSharpWriteCompileReport.ToResult(source, compilation);
            GeneratedCSharpWriteAttemptTrace.Write(source, rejected, CompileDeveloperText(compilation));
            return rejected;
        }

        var preview = await _dispatcher.EnqueueAsync(
            application => PreviewNow(application, documentId, source, compilation, analysisStarted),
            cancellationToken).ConfigureAwait(false);
        if (!preview.Accepted || preview.IntentRef is null || preview.Lines is null)
        {
            var failure = preview.Failure
                ?? new GeneratedCSharpWriteRuntimeFailure("intent_failed", "intent", "BIM-IT did not return a preview intent.", null, null);
            var failed = GeneratedCSharpWriteRuntimeReport.ToResult(compilation.SourceSha256, failure);
            GeneratedCSharpWriteAttemptTrace.Write(source, failed, GeneratedCSharpWriteRuntimeReport.DeveloperText(failure));
            return failed;
        }

        var presentation = "unavailable";
        if (_approvalUi is not null)
        {
            var presented = await _approvalUi.PresentReviewAsync(
                preview.IntentRef,
                ControlledWriteIntentKind.GeneratedCSharpWrite,
                cancellationToken).ConfigureAwait(false);
            presentation = PresentationStatus(presented);
            _approvalUi.ReportPreviewPresentation(presented, preview.IntentRef, documentId);
        }

        var accepted = new PreviewGeneratedCSharpWriteResult
        {
            IntentRef = preview.IntentRef,
            RolledBack = true,
            TransactionStatus = TransactionStatus.RolledBack.ToString(),
            SourceSha256 = compilation.SourceSha256,
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            RevitApiName = compilation.Api.Name,
            RevitApiVersion = compilation.Api.Version,
            ScriptResult = preview.ScriptResult ?? "",
            AddedCount = preview.Added,
            ModifiedCount = preview.Modified,
            DeletedCount = preview.Deleted,
            Lines = preview.Lines,
            ChangeGeneration = preview.Generation,
            SelectedCount = preview.SelectedCount,
            ActiveViewRef = preview.ActiveViewRef,
            LinkedSelectedCount = preview.LinkedCount,
            PresentationStatus = presentation,
            Status = "previewed",
            Phase = "complete",
            TransactionStarted = true
        };
        GeneratedCSharpWriteAttemptTrace.Write(source, accepted, preview.Developer + "presentation=" + presentation);
        return accepted;
    }

    private static string CompileDeveloperText(CSharpQueryCompilation compilation)
    {
        var lines = new List<string>
        {
            "compile_outcome=" + compilation.CompileOutcome + " code=" + compilation.Code,
        };
        foreach (var diagnostic in compilation.Diagnostics)
        {
            lines.Add("  " + diagnostic.Code + " " + diagnostic.Line + ":" + diagnostic.Column + " " + diagnostic.Message);
        }

        return string.Join(Environment.NewLine, lines);
    }

    public async Task<ApplyGeneratedCSharpWriteResult> ApplyAsync(
        ApplyGeneratedCSharpWriteRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.DocumentId) || string.IsNullOrWhiteSpace(request.IntentRef))
        {
            throw new BridgeException("CSHARP_WRITE_INVALID", "The C# generated C# write request is invalid.");
        }

        var outcome = await _dispatcher.EnqueueAsync(
            application => ApplyApprovedLocally(request.DocumentId!, request.IntentRef!, application),
            cancellationToken).ConfigureAwait(false);
        if (!outcome.Applied)
        {
            if (outcome.Code == GeneratedWriteContextCodes.Stale && !string.IsNullOrEmpty(outcome.Reason))
            {
                throw new BridgeException(
                    outcome.Code,
                    outcome.Message,
                    JsonSerializer.SerializeToElement(new Dictionary<string, string> { ["reason"] = outcome.Reason }));
            }

            throw new BridgeException(outcome.Code ?? "CSHARP_WRITE_EXECUTION_FAILED", outcome.Message);
        }

        return new ApplyGeneratedCSharpWriteResult
        {
            Committed = true,
            TransactionName = outcome.TransactionName ?? ApplyTransactionName,
            TransactionStatus = outcome.TransactionStatus ?? TransactionStatus.Committed.ToString(),
            SourceSha256 = outcome.SourceSha256 ?? "",
            ScriptResult = outcome.ScriptResult ?? ""
        };
    }

    public GeneratedCSharpWriteApproveApplyResult ApplyApprovedLocally(
        string documentId,
        string intentRef,
        object revitApplication)
    {
        if (!IsExecutionEnabled())
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_DISABLED",
                "L'écriture C# générée est désactivée.");
        }

        if (revitApplication is not UIApplication application)
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_INVALID",
                "BIM-IT n'a pas pu atteindre le contexte Revit pour appliquer.");
        }

        if (string.IsNullOrWhiteSpace(documentId) || string.IsNullOrWhiteSpace(intentRef))
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_INVALID",
                "La demande d'application est invalide.");
        }

        if (!_intents.TryGetControlled(intentRef, out var stored)
            || stored is null
            || stored.GeneratedCSharpWrite is null
            || stored.Binding.Kind != ControlledWriteIntentKind.GeneratedCSharpWrite)
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_INTENT",
                "L'intention approuvée n'est plus disponible.");
        }

        var binding = new ApplyBinding(
            stored.Binding.IntentFingerprint,
            stored.Binding.InstanceId,
            stored.Binding.DocumentId,
            ControlledWriteIntentKind.GeneratedCSharpWrite);
        var replay = GeneratedCSharpWriteApplyGuard.TryReplay(_attempts, intentRef, binding);
        if (replay is not null)
        {
            return replay;
        }

        var intent = stored.GeneratedCSharpWrite;
        if (!string.Equals(stored.Binding.InstanceId, _metadata.InstanceId, StringComparison.Ordinal)
            || !string.Equals(stored.Binding.DocumentId, documentId, StringComparison.Ordinal)
            || intent.PolicyVersion != CompilerProtocol.GeneratedCSharpWritePolicyVersion)
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_STALE",
                "L'intention ne correspond plus à cette session Revit.");
        }

        if (!IsFresh(application, documentId, intent))
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_STALE",
                "Le document Revit a changé après le preview. Aucune modification n'a été appliquée.");
        }

        // ADR-0030: fail closed before consuming the approval when a frozen identity no longer resolves.
        if (!RevitGeneratedWriteContext.TryResolve(
                application.ActiveUIDocument!.Document,
                documentId,
                intent.Context,
                out _,
                out var contextFailure))
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                GeneratedWriteContextCodes.Stale,
                HumanApplyFailure(GeneratedWriteContextCodes.Stale, null),
                reason: contextFailure.StaleReason);
        }

        if (!GeneratedCSharpWriteApplyGuard.TryOwn(_attempts, intentRef, binding, out var lease))
        {
            return GeneratedCSharpWriteApplyGuard.TryReplay(_attempts, intentRef, binding)
                ?? GeneratedCSharpWriteApproveApplyResult.Fail(
                    "CSHARP_WRITE_IN_PROGRESS",
                    "Une application de cette intention est déjà en cours.");
        }

        var metadata = GeneratedCSharpWriteApplyGuard.Metadata(
            GeneratedCSharpWriteApplyGuard.MintAttemptRef(),
            stored.Binding,
            _metadata.RevitVersion,
            _metadata.RevitBuild,
            _metadata.AddinVersion);
        if (!_audit.Preflight(metadata).Succeeded)
        {
            _attempts.ReleasePreMutation(lease);
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_AUDIT_FAILED",
                "L'audit d'écriture n'a pas pu être préparé.");
        }

        var consumed = _approval.TryConsumeApproved(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite);
        if (consumed.Status != ApprovalConsumeStatus.Consumed || consumed.Snapshot is not { } snapshot)
        {
            _attempts.ReleasePreMutation(lease);
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_NOT_APPROVED",
                "L'approbation n'est pas disponible ou a déjà été utilisée.");
        }

        _attempts.MarkIrrevocable(lease);
        if (!GeneratedCSharpWriteApplyGuard.SnapshotMatches(snapshot, stored.Binding)
            || !ControlledWriteAuditWriter.TryMapApprovalMethod(snapshot.ProviderMethod, out _))
        {
            return GeneratedCSharpWriteApplyGuard.Finish(
                _attempts,
                _audit,
                lease,
                metadata,
                snapshot,
                ApplyTerminalStatus.AuditFailed,
                AuditApplyStatus.AuditFailed,
                AuditTransactionStatus.None,
                AuditVerificationStatus.NotRun,
                GeneratedCSharpWriteApproveApplyResult.Fail(
                    "CSHARP_WRITE_AUDIT_FAILED",
                    "L'audit d'écriture n'a pas pu être enregistré."));
        }

        if (_audit.TryAppendApplyStarted(GeneratedCSharpWriteApplyGuard.StartedDraft(metadata, snapshot))
            != AuditAppendStatus.Durable)
        {
            return GeneratedCSharpWriteApplyGuard.Finish(
                _attempts,
                _audit,
                lease,
                metadata,
                snapshot,
                ApplyTerminalStatus.AuditFailed,
                AuditApplyStatus.AuditFailed,
                AuditTransactionStatus.None,
                AuditVerificationStatus.NotRun,
                GeneratedCSharpWriteApproveApplyResult.Fail(
                    "CSHARP_WRITE_AUDIT_FAILED",
                    "L'audit d'écriture n'a pas pu être enregistré."));
        }

        var applyWatch = System.Diagnostics.Stopwatch.StartNew();
        var applied = ApplyNow(application, documentId, intent);
        applyWatch.Stop();
        return applied.Kind switch
        {
            ApplyMutationKind.Stale => FinishMutation(
                lease,
                metadata,
                snapshot,
                intent,
                applyWatch.ElapsedMilliseconds,
                applied,
                ApplyTerminalStatus.Stale,
                AuditApplyStatus.Stale,
                AuditTransactionStatus.None,
                AuditVerificationStatus.NotRun),
            ApplyMutationKind.TransactionFailed => FinishMutation(
                lease,
                metadata,
                snapshot,
                intent,
                applyWatch.ElapsedMilliseconds,
                applied,
                ApplyTerminalStatus.TransactionFailed,
                AuditApplyStatus.TransactionFailed,
                applied.TransactionStatus,
                AuditVerificationStatus.NotRun),
            ApplyMutationKind.Applied => FinishMutation(
                lease,
                metadata,
                snapshot,
                intent,
                applyWatch.ElapsedMilliseconds,
                applied,
                ApplyTerminalStatus.Applied,
                AuditApplyStatus.Applied,
                AuditTransactionStatus.Committed,
                AuditVerificationStatus.Passed),
            ApplyMutationKind.CommittedUnverified => FinishMutation(
                lease,
                metadata,
                snapshot,
                intent,
                applyWatch.ElapsedMilliseconds,
                applied,
                ApplyTerminalStatus.CommittedUnverified,
                AuditApplyStatus.CommittedUnverified,
                AuditTransactionStatus.Committed,
                AuditVerificationStatus.Failed),
            ApplyMutationKind.Pending => FinishMutation(
                lease,
                metadata,
                snapshot,
                intent,
                applyWatch.ElapsedMilliseconds,
                applied,
                ApplyTerminalStatus.Indeterminate,
                AuditApplyStatus.Indeterminate,
                AuditTransactionStatus.Pending,
                AuditVerificationStatus.NotRun,
                emitCompletion: false),
            _ => FinishMutation(
                lease,
                metadata,
                snapshot,
                intent,
                applyWatch.ElapsedMilliseconds,
                applied,
                ApplyTerminalStatus.Indeterminate,
                AuditApplyStatus.Indeterminate,
                AuditTransactionStatus.Unknown,
                AuditVerificationStatus.NotRun)
        };
    }

    private GeneratedCSharpWriteApproveApplyResult FinishMutation(
        ApplyAttemptLease lease,
        AuditCommonMetadata metadata,
        ApprovalSnapshot snapshot,
        GeneratedCSharpWriteIntent intent,
        long applyMilliseconds,
        ApplyWork applied,
        ApplyTerminalStatus terminal,
        AuditApplyStatus applyStatus,
        AuditTransactionStatus transactionStatus,
        AuditVerificationStatus verificationStatus,
        bool emitCompletion = true)
    {
        GeneratedCSharpWriteApproveApplyResult result;
        if (applied.Kind == ApplyMutationKind.Applied)
        {
            GeneratedCSharpWriteTrace.Write(
                "approve_apply committed transaction=" + ApplyTransactionName
                + " status=Committed verified=true sha=" + intent.SourceSha256
                + " apply_ms=" + applyMilliseconds);
            var summary = intent.Preview?.AppliedSummaryLines(
                applyMilliseconds,
                applied.ObservedAdded,
                applied.ObservedDeleted,
                applied.ObservedModified)
                ?? (IReadOnlyList<string>)
                [
                    "La modification approuvée a été appliquée.",
                    "Application au modèle : " + GeneratedWritePreview.FormatDuration(applyMilliseconds),
                    "Annuler disponible via l'Undo Revit.",
                ];
            result = GeneratedCSharpWriteApproveApplyResult.Ok(
                summary,
                ApplyTransactionName,
                TransactionStatus.Committed.ToString(),
                intent.SourceSha256,
                applied.ScriptResult);
        }
        else
        {
            GeneratedCSharpWriteTrace.Write(
                "approve_apply failed code=" + (applied.Code ?? "none")
                + " kind=" + applied.Kind
                + " message=" + (applied.Message ?? "")
                + " sha=" + intent.SourceSha256
                + " apply_ms=" + applyMilliseconds);
            result = GeneratedCSharpWriteApproveApplyResult.Fail(
                applied.Code ?? "CSHARP_WRITE_EXECUTION_FAILED",
                HumanApplyFailure(applied.Code, applied.Message),
                FailurePresentation(applied),
                applied.Reason);
        }

        return GeneratedCSharpWriteApplyGuard.Finish(
            _attempts,
            _audit,
            lease,
            metadata,
            snapshot,
            terminal,
            applyStatus,
            transactionStatus,
            verificationStatus,
            result,
            emitCompletion);
    }

    private static string PresentationStatus(ApprovalPresentationResult presented)
    {
        if (presented.Status is ApprovalReviewStatus.Started or ApprovalReviewStatus.AlreadyActive
            && presented.Delivery == ApprovalPresentationDelivery.Requested)
        {
            return "Requested";
        }

        return presented.Status.ToString();
    }

    private static GeneratedWriteFailurePresentation FailurePresentation(ApplyWork applied)
    {
        if (applied.Kind == ApplyMutationKind.CommittedUnverified)
        {
            return GeneratedWriteFailurePresentation.CommittedUnverified;
        }

        if (applied.TransactionStatus == AuditTransactionStatus.RolledBack)
        {
            return GeneratedWriteFailurePresentation.NotApplied;
        }

        if (applied.Kind is ApplyMutationKind.Indeterminate or ApplyMutationKind.Pending
            || applied.TransactionStatus is AuditTransactionStatus.Unknown or AuditTransactionStatus.Pending)
        {
            return GeneratedWriteFailurePresentation.Indeterminate;
        }

        return GeneratedWriteFailurePresentation.NotApplied;
    }

    private static string HumanApplyFailure(string? code, string? message)
    {
        return code switch
        {
            "CSHARP_WRITE_STALE" => "Le document Revit a changé après le preview.",
            GeneratedWriteContextCodes.Stale => "La sélection ou la vue capturée au preview n'existe plus dans le document. Aucune modification n'a été appliquée.",
            "CSHARP_WRITE_LINKED_DOCUMENT_MODIFIED" => "Un document autre que l'hôte a été modifié pendant l'application.",
            "CSHARP_WRITE_NOT_APPROVED" => "L'approbation n'est pas disponible ou a déjà été utilisée.",
            "CSHARP_WRITE_UNVERIFIED" => "La transaction a été validée, mais la vérification d'impact n'a pas confirmé le preview.",
            "CSHARP_WRITE_ALREADY_APPLIED" => "Cette intention a déjà été appliquée. Aucun nouveau changement.",
            "CSHARP_WRITE_AUDIT_FAILED" => "L'audit d'écriture n'a pas pu être enregistré.",
            _ => string.IsNullOrWhiteSpace(message)
                ? "BIM-IT n'a pas pu appliquer la modification approuvée."
                : message!,
        };
    }

    private PreviewWork PreviewNow(
        UIApplication application,
        string documentId,
        string source,
        CSharpQueryCompilation compilation,
        long analysisStartedTimestamp)
    {
        CSharpQueryGateDecision gate;
        Document hostDocument;
        RevitGeneratedWritePreviewHost host;
        GeneratedWriteContextSnapshot context;
        GeneratedWriteExecutionInputs inputs;
        try
        {
            gate = Observe(application, documentId, compilation);
            if (!gate.Accepted)
            {
                return PreviewWork.Fail(new GeneratedCSharpWriteRuntimeFailure(
                    "preflight_failed",
                    "preflight",
                    (gate.Code ?? "CSHARP_QUERY_DOCUMENT_NOT_READY") + ": " + (gate.Reason ?? "The document is not ready."),
                    null,
                    null));
            }

            var uiDocument = application.ActiveUIDocument!;
            hostDocument = uiDocument.Document;

            // ADR-0030: capture the trusted execution context here, inside the Revit execution
            // context, immediately before preview. Preview and apply both execute against objects
            // resolved from this frozen snapshot.
            if (!RevitGeneratedWriteContext.TryCapture(uiDocument, documentId, out var captured, out var captureFailure)
                || captured is null)
            {
                return PreviewWork.Fail(ContextFailure(captureFailure));
            }

            if (!RevitGeneratedWriteContext.TryResolve(hostDocument, documentId, captured, out var resolved, out var resolveFailure)
                || resolved is null)
            {
                return PreviewWork.Fail(ContextFailure(resolveFailure));
            }

            context = captured;
            inputs = resolved;
            host = new RevitGeneratedWritePreviewHost(application, hostDocument);
        }
        catch (Exception ex)
        {
            return PreviewWork.Fail(new GeneratedCSharpWriteRuntimeFailure("preflight_failed", "preflight", null, ex, null));
        }

        CSharpQueryExecution? execution = null;
        GeneratedWritePreviewSessionResult outcome;
        DocumentChangeProbe.WatchHost(hostDocument);
        try
        {
            outcome = GeneratedWritePreviewSession.Run(host, life =>
            {
                var observer = new CSharpQueryExecutionObserver();
                execution = CSharpQueryExecutionKernel.ExecuteWrite(
                    compilation.Pe!,
                    hostDocument,
                    CSharpQueryElementRef.ForHost(hostDocument),
                    inputs,
                    GeneratedCSharpWriteLimits.LoopCharges,
                    observer).Result;
                life.Observe(observer);
                if (!execution.Success)
                {
                    life.FailureMessage ??= "The generated code failed with " + execution.Code + ".";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(execution.ResultJson))
                {
                    life.FailureMessage = "The generated method returned no result.";
                    return false;
                }

                return true;
            });
        }
        finally
        {
            DocumentChangeProbe.EndWatch();
        }

        GeneratedCSharpWriteTrace.Write(
            "status=" + outcome.Status
            + " inner=" + outcome.InnerCommitted
            + " group=" + outcome.GroupRolledBack
            + " hostUnchanged=" + outcome.HostUnchanged
            + " added=" + outcome.Scope.Added.Total
            + " modified=" + outcome.Scope.Modified.Total
            + " deleted=" + outcome.Scope.Deleted.Total
            + " censusAdded=" + host.CensusAdded
            + " updaterAdded=" + host.UpdaterAdded
            + " updaterModified=" + host.UpdaterModified
            + " otherDocumentEvents=" + outcome.Scope.OtherDocumentEvents
            + " contextSelected=" + context.SelectedCount
            + " contextLinked=" + context.LinkedCount
            + " contextDigest=" + context.Digest
            + " generation=" + outcome.Generation
            + " phase=" + outcome.Lifecycle.Phase);

        var life = outcome.Lifecycle;
        if (outcome.Status != PreviewSessionStatus.Ready || execution is null)
        {
            return PreviewWork.Fail(GeneratedCSharpWriteRuntimeReport.FromSession(outcome));
        }

        GeneratedWritePreview preview;
        IReadOnlyList<string> lines;
        try
        {
            life.Phase = "projection";
            var evidence = host.CompareRestored();
            var analysisMilliseconds = (long)System.Diagnostics.Stopwatch
                .GetElapsedTime(analysisStartedTimestamp)
                .TotalMilliseconds;
            preview = GeneratedWritePreviewBuilder.Build(
                host.Created,
                host.Modified,
                host.Deleted,
                execution.ResultJson,
                otherDocumentsUnchanged: outcome.Scope.OtherDocumentEvents == 0,
                analysisMilliseconds: analysisMilliseconds,
                contextLine: GeneratedWritePreviewBuilder.ContextLine(
                    context.SelectedCount,
                    context.ActiveViewName,
                    context.LinkedCount,
                    context.LinkInstanceCount),
                totalCreated: outcome.Scope.Added.Total,
                totalModified: outcome.Scope.Modified.Total,
                totalDeleted: outcome.Scope.Deleted.Total,
                evidence: evidence);
            lines = preview.ToLines();
        }
        catch (Exception ex)
        {
            life.Exception = ex;
            return PreviewWork.Fail(new GeneratedCSharpWriteRuntimeFailure("projection_failed", life.Phase, null, ex, life));
        }

        life.Phase = "intent";
        var payload = new GeneratedCSharpWriteIntent
        {
            Source = source,
            SourceSha256 = compilation.SourceSha256,
            AssemblyBytes = compilation.Pe!,
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            Api = compilation.Api!,
            ChangeGeneration = outcome.Generation,
            Context = context,
            ExpectedAdded = outcome.Scope.Added.Total,
            ExpectedDeleted = outcome.Scope.Deleted.Total,
            ScriptResult = execution.ResultJson ?? "",
            Lines = lines,
            Preview = preview,
        };
        IntentCreateResult created;
        try
        {
            created = _intents.TryCreateGeneratedCSharpWrite(_metadata.InstanceId, documentId, payload);
        }
        catch (Exception ex)
        {
            life.Exception = ex;
            return PreviewWork.Fail(new GeneratedCSharpWriteRuntimeFailure("intent_failed", life.Phase, null, ex, life));
        }

        if (created.Status != IntentStoreCreateStatus.Created || created.IntentRef is null)
        {
            return PreviewWork.Fail(new GeneratedCSharpWriteRuntimeFailure(
                "intent_failed",
                life.Phase,
                "BIM-IT could not store the C# generated C# write intent: " + created.Status + ".",
                null,
                life));
        }

        life.Phase = "complete";
        life.Note("intent created");
        return new PreviewWork(
            true,
            null,
            created.IntentRef,
            execution.ResultJson,
            outcome.Scope.Added.Total,
            outcome.Scope.Modified.Total,
            outcome.Scope.Deleted.Total,
            outcome.Generation,
            lines,
            GeneratedCSharpWriteRuntimeReport.DeveloperText(life),
            context.SelectedCount,
            context.ActiveViewRef,
            context.LinkedCount,
            context.LinkInstanceCount);
    }

    private static GeneratedCSharpWriteRuntimeFailure ContextFailure(GeneratedWriteContextFailure failure)
    {
        return new GeneratedCSharpWriteRuntimeFailure(
            "context_unavailable",
            "context",
            (failure.Code ?? GeneratedWriteContextCodes.Unavailable) + ": " + (failure.Message ?? "The Revit execution context is not available."),
            null,
            null,
            failure.UnsupportedReasons is { Count: > 0 } ? failure.UnsupportedReasons : null);
    }

    private bool IsFresh(UIApplication application, string documentId, GeneratedCSharpWriteIntent intent)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document is null || document.IsFamilyDocument || document.IsModifiable)
        {
            return false;
        }

        try
        {
            if (!string.Equals(_identity.GetId(document), documentId, StringComparison.Ordinal))
            {
                return false;
            }
        }
        catch (Exception)
        {
            return false;
        }

        return DocumentChangeProbe.Generation == intent.ChangeGeneration
            && intent.Api.IsSupportedApiIdentity
            && intent.Api.Matches(LoadedApi());
    }

    private ApplyWork ApplyNow(UIApplication application, string documentId, GeneratedCSharpWriteIntent intent)
    {
        if (!IsFresh(application, documentId, intent))
        {
            return ApplyWork.Failed(
                ApplyMutationKind.Stale,
                "CSHARP_WRITE_STALE",
                "The Revit document changed after the C# generated C# write preview.");
        }

        var host = application.ActiveUIDocument!.Document;

        // ADR-0030: fresh native objects from the frozen identities. The live selection and the
        // live active view are never read as replacement inputs.
        if (!RevitGeneratedWriteContext.TryResolve(host, documentId, intent.Context, out var inputs, out var contextFailure)
            || inputs is null)
        {
            return ApplyWork.Failed(
                ApplyMutationKind.Stale,
                GeneratedWriteContextCodes.Stale,
                contextFailure.Message ?? "A captured execution context identity no longer resolves.",
                reason: contextFailure.StaleReason);
        }

        Transaction? transaction = null;
        DocumentChangeProbe.WatchHost(host);
        var scope = DocumentChangeProbe.BeginCapture();
        try
        {
            transaction = new Transaction(host, ApplyTransactionName);
            if (transaction.Start() != TransactionStatus.Started)
            {
                return ApplyWork.Failed(
                    ApplyMutationKind.TransactionFailed,
                    "CSHARP_WRITE_EXECUTION_FAILED",
                    "BIM-IT could not open the apply transaction.",
                    AuditTransactionStatus.None);
            }

            var evidence = CSharpQueryExecutionKernel.ExecuteWrite(
                GeneratedCSharpWriteApplySelection.Assembly(intent),
                host,
                CSharpQueryElementRef.ForHost(host),
                inputs,
                GeneratedCSharpWriteLimits.LoopCharges);
            var execution = evidence.Result;
            if (!execution.Success || transaction.GetStatus() != TransactionStatus.Started)
            {
                if (transaction.GetStatus() == TransactionStatus.Started)
                {
                    transaction.RollBack();
                }

                return ApplyWork.Failed(
                    ApplyMutationKind.TransactionFailed,
                    string.IsNullOrWhiteSpace(execution.Code) ? "CSHARP_QUERY_EXECUTION_FAILED" : execution.Code,
                    "The approved C# source failed.",
                    AuditTransactionStatus.RolledBack);
            }

            if (DocumentChangeProbe.OtherDocumentEvents > 0 || scope.OtherDocumentEvents > 0)
            {
                transaction.RollBack();
                return ApplyWork.Failed(
                    ApplyMutationKind.TransactionFailed,
                    "CSHARP_WRITE_LINKED_DOCUMENT_MODIFIED",
                    "A document other than the host changed during apply.",
                    AuditTransactionStatus.RolledBack);
            }

            var committed = transaction.Commit();
            if (committed != TransactionStatus.Committed)
            {
                var rolledBack = committed is TransactionStatus.RolledBack;
                return ApplyWork.Failed(
                    rolledBack ? ApplyMutationKind.TransactionFailed : ApplyMutationKind.Indeterminate,
                    "CSHARP_WRITE_EXECUTION_FAILED",
                    rolledBack
                        ? "BIM-IT did not commit the C# generated C# write transaction."
                        : "BIM-IT could not confirm whether the apply transaction committed.",
                    rolledBack ? AuditTransactionStatus.RolledBack : AuditTransactionStatus.Unknown);
            }

            DocumentChangeProbe.Freeze();
            if (!GeneratedCSharpWriteImpactVerification.Matches(
                    intent.ExpectedAdded,
                    intent.ExpectedDeleted,
                    scope.Added.Total,
                    scope.Deleted.Total,
                    DocumentChangeProbe.OtherDocumentEvents + scope.OtherDocumentEvents))
            {
                return new ApplyWork(
                    ApplyMutationKind.CommittedUnverified,
                    "CSHARP_WRITE_UNVERIFIED",
                    "Host DocumentChanged impact did not match the preview intent.",
                    execution.ResultJson,
                    AuditTransactionStatus.Committed,
                    scope.Added.Total,
                    scope.Deleted.Total,
                    scope.Modified.Total);
            }

            return new ApplyWork(
                ApplyMutationKind.Applied,
                null,
                null,
                execution.ResultJson,
                AuditTransactionStatus.Committed,
                scope.Added.Total,
                scope.Deleted.Total,
                scope.Modified.Total);
        }
        catch (Exception)
        {
            if (transaction?.GetStatus() == TransactionStatus.Started)
            {
                transaction.RollBack();
                return ApplyWork.Failed(
                    ApplyMutationKind.Indeterminate,
                    "CSHARP_WRITE_EXECUTION_FAILED",
                    "The C# generated C# write apply failed.",
                    AuditTransactionStatus.RolledBack);
            }

            return ApplyWork.Failed(
                ApplyMutationKind.Indeterminate,
                "CSHARP_WRITE_EXECUTION_FAILED",
                "The C# generated C# write apply failed.",
                AuditTransactionStatus.Unknown);
        }
        finally
        {
            DocumentChangeProbe.EndCapture();
            DocumentChangeProbe.EndWatch();
            transaction?.Dispose();
        }
    }

    private CSharpQueryGateDecision Observe(UIApplication application, string documentId, CSharpQueryCompilation compilation)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document is null)
        {
            return CSharpQueryDocumentGate.Decide(CSharpQueryDocumentObservation.None);
        }

        var matches = false;
        if (!document.IsFamilyDocument)
        {
            try
            {
                matches = string.Equals(_identity.GetId(document), documentId, StringComparison.Ordinal);
            }
            catch (Exception)
            {
                matches = false;
            }
        }

        var apiMatches = compilation.Api is not null && compilation.Api.IsSupportedApiIdentity && compilation.Api.Matches(LoadedApi());
        return CSharpQueryDocumentGate.Decide(new CSharpQueryDocumentObservation(
            true,
            document.IsFamilyDocument,
            matches,
            document.IsModifiable,
            apiMatches));
    }

    private static RevitApiIdentity LoadedApi()
    {
        return RevitApiIdentity.FromFile(typeof(Document).Assembly.Location);
    }

    private static bool TrySource(string? documentId, string? source, out string document, out string body)
    {
        document = documentId ?? "";
        body = source ?? "";
        return !string.IsNullOrWhiteSpace(document)
            && !string.IsNullOrWhiteSpace(body)
            && body.Length <= CompilerProtocol.MaxGeneratedWriteSourceCharacters;
    }

    private readonly record struct PreviewWork(
        bool Accepted,
        GeneratedCSharpWriteRuntimeFailure? Failure,
        string? IntentRef,
        string? ScriptResult,
        int Added,
        int Modified,
        int Deleted,
        int Generation,
        IReadOnlyList<string>? Lines,
        string? Developer,
        int SelectedCount = 0,
        string? ActiveViewRef = null,
        int LinkedCount = 0,
        int LinkInstanceCount = 0)
    {
        public static PreviewWork Fail(GeneratedCSharpWriteRuntimeFailure failure)
        {
            return new PreviewWork(false, failure, null, null, 0, 0, 0, 0, null, null);
        }
    }

    private readonly record struct ApplyWork(
        ApplyMutationKind Kind,
        string? Code,
        string? Message,
        string? ScriptResult,
        AuditTransactionStatus TransactionStatus = AuditTransactionStatus.None,
        int ObservedAdded = 0,
        int ObservedDeleted = 0,
        int ObservedModified = 0,
        string? Reason = null)
    {
        public static ApplyWork Failed(
            ApplyMutationKind kind,
            string code,
            string message,
            AuditTransactionStatus transactionStatus = AuditTransactionStatus.None,
            string? reason = null)
        {
            return new ApplyWork(kind, code, message, null, transactionStatus, Reason: reason);
        }
    }
}

internal static class GeneratedCSharpWriteApplySelection
{
    public static byte[] Assembly(GeneratedCSharpWriteIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        return intent.AssemblyBytes;
    }
}
