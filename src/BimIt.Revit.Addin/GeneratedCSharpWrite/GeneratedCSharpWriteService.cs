using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimIt.Revit.Addin.Approval;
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

    public GeneratedCSharpWriteService(
        BridgeInstanceMetadata metadata,
        GeneratedCSharpWriteEnablementStore enablement,
        CSharpQueryCompilationService compiler,
        RevitExecutionDispatcher dispatcher,
        OpenDocumentIdentityService identity,
        EphemeralWriteIntentStore intents,
        RevitLocalApprovalProviderStateMachine approval,
        ApprovalUiRuntime? approvalUi)
    {
        _metadata = metadata;
        _enablement = enablement;
        _compiler = compiler;
        _dispatcher = dispatcher;
        _identity = identity;
        _intents = intents;
        _approval = approval;
        _approvalUi = approvalUi;
    }

    public async Task<PreviewGeneratedCSharpWriteResult> PreviewAsync(
        PreviewGeneratedCSharpWriteRequest request,
        CancellationToken cancellationToken)
    {
        if (!_enablement.IsEnabled())
        {
            throw new BridgeException("CSHARP_WRITE_DISABLED", "The C# generated C# write is off.");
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
            presentation = presented.Status.ToString();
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
        if (!_enablement.IsEnabled())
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

        var consumed = _approval.TryConsumeApproved(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite);
        if (consumed.Status != ApprovalConsumeStatus.Consumed)
        {
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_NOT_APPROVED",
                "L'approbation n'est pas disponible ou a déjà été utilisée.");
        }

        var applyWatch = System.Diagnostics.Stopwatch.StartNew();
        var applied = ApplyNow(application, documentId, intent);
        applyWatch.Stop();
        if (!applied.Committed)
        {
            GeneratedCSharpWriteTrace.Write(
                "approve_apply failed code=" + (applied.Code ?? "none")
                + " message=" + (applied.Message ?? "")
                + " sha=" + intent.SourceSha256
                + " apply_ms=" + applyWatch.ElapsedMilliseconds);
            return GeneratedCSharpWriteApproveApplyResult.Fail(
                applied.Code ?? "CSHARP_WRITE_EXECUTION_FAILED",
                HumanApplyFailure(applied.Code, applied.Message));
        }

        GeneratedCSharpWriteTrace.Write(
            "approve_apply committed transaction=" + ApplyTransactionName
            + " status=Committed sha=" + intent.SourceSha256
            + " apply_ms=" + applyWatch.ElapsedMilliseconds);
        var summary = intent.Preview?.AppliedSummaryLines(applyWatch.ElapsedMilliseconds)
            ?? (IReadOnlyList<string>)
            [
                "La modification approuvée a été appliquée.",
                "Application au modèle : " + GeneratedWritePreview.FormatDuration(applyWatch.ElapsedMilliseconds),
                "Annuler disponible via l'Undo Revit.",
            ];
        return GeneratedCSharpWriteApproveApplyResult.Ok(
            summary,
            ApplyTransactionName,
            TransactionStatus.Committed.ToString(),
            intent.SourceSha256,
            applied.ScriptResult);
    }

    private static string HumanApplyFailure(string? code, string? message)
    {
        return code switch
        {
            "CSHARP_WRITE_STALE" => "Le document Revit a changé après le preview.",
            "CSHARP_WRITE_LINKED_DOCUMENT_MODIFIED" => "Un document autre que l'hôte a été modifié pendant l'application.",
            "CSHARP_WRITE_NOT_APPROVED" => "L'approbation n'est pas disponible ou a déjà été utilisée.",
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

            hostDocument = application.ActiveUIDocument!.Document;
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
                execution = CSharpQueryExecutionKernel.Execute(
                    compilation.Pe!,
                    hostDocument,
                    CSharpQueryElementRef.Reference,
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
            var analysisMilliseconds = (long)System.Diagnostics.Stopwatch
                .GetElapsedTime(analysisStartedTimestamp)
                .TotalMilliseconds;
            preview = GeneratedWritePreviewBuilder.Build(
                host.Created,
                host.Modified,
                host.Deleted,
                execution.ResultJson,
                otherDocumentsUnchanged: outcome.Scope.OtherDocumentEvents == 0,
                analysisMilliseconds: analysisMilliseconds);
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
            host.Created.Count,
            host.Modified.Count,
            host.Deleted.Count,
            outcome.Generation,
            lines,
            GeneratedCSharpWriteRuntimeReport.DeveloperText(life));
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
            return ApplyWork.Fail("CSHARP_WRITE_STALE", "The Revit document changed after the C# generated C# write preview.");
        }

        var host = application.ActiveUIDocument!.Document;
        Transaction? transaction = null;
        DocumentChangeProbe.WatchHost(host);
        try
        {
            transaction = new Transaction(host, ApplyTransactionName);
            if (transaction.Start() != TransactionStatus.Started)
            {
                return ApplyWork.Fail("CSHARP_WRITE_EXECUTION_FAILED", "BIM-IT could not open the apply transaction.");
            }

            var evidence = CSharpQueryExecutionKernel.Execute(
                GeneratedCSharpWriteApplySelection.Assembly(intent),
                host,
                CSharpQueryElementRef.Reference,
                GeneratedCSharpWriteLimits.LoopCharges);
            var execution = evidence.Result;
            if (!execution.Success || transaction.GetStatus() != TransactionStatus.Started)
            {
                if (transaction.GetStatus() == TransactionStatus.Started)
                {
                    transaction.RollBack();
                }

                return ApplyWork.Fail(string.IsNullOrWhiteSpace(execution.Code) ? "CSHARP_QUERY_EXECUTION_FAILED" : execution.Code, "The approved C# source failed.");
            }

            if (DocumentChangeProbe.OtherDocumentEvents > 0)
            {
                transaction.RollBack();
                return ApplyWork.Fail("CSHARP_WRITE_LINKED_DOCUMENT_MODIFIED", "A document other than the host changed during apply.");
            }

            var committed = transaction.Commit();
            if (committed != TransactionStatus.Committed)
            {
                return ApplyWork.Fail("CSHARP_WRITE_EXECUTION_FAILED", "BIM-IT did not commit the C# generated C# write transaction.");
            }

            return new ApplyWork(true, null, null, execution.ResultJson);
        }
        catch (Exception)
        {
            if (transaction?.GetStatus() == TransactionStatus.Started)
            {
                transaction.RollBack();
            }

            return ApplyWork.Fail("CSHARP_WRITE_EXECUTION_FAILED", "The C# generated C# write apply failed.");
        }
        finally
        {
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
            && body.Length <= CompilerProtocol.MaxSourceCharacters;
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
        string? Developer)
    {
        public static PreviewWork Fail(GeneratedCSharpWriteRuntimeFailure failure)
        {
            return new PreviewWork(false, failure, null, null, 0, 0, 0, 0, null, null);
        }
    }

    private readonly record struct ApplyWork(bool Committed, string? Code, string? Message, string? ScriptResult)
    {
        public static ApplyWork Fail(string code, string message)
        {
            return new ApplyWork(false, code, message, null);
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
