using BimIt.Revit.Addin.Apply;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.Audit;
using BimIt.Revit.Addin.Intents;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

/// <summary>
/// ADR-0008 apply-attempt ownership, audit, and terminal replay for CAP-0021.
/// Post-write verification is specialized by ADR-0029: authoritative host DocumentChanged
/// impact coherence with the preview intent, not parameter re-reads.
/// </summary>
internal static class GeneratedCSharpWriteApplyGuard
{
    public static GeneratedCSharpWriteApproveApplyResult? TryReplay(
        ControlledApplyAttemptStore attempts,
        string intentRef,
        ApplyBinding binding)
    {
        var lookup = attempts.TryLookup(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite, binding);
        return lookup.Status switch
        {
            ApplyLookupStatus.Terminal when lookup.Terminal is { } terminal => FromTerminal(terminal),
            ApplyLookupStatus.InProgress => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_IN_PROGRESS",
                "Une application de cette intention est déjà en cours."),
            ApplyLookupStatus.BindingMismatch => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_STALE",
                "L'intention ne correspond plus à cette session Revit."),
            _ => null
        };
    }

    public static bool TryOwn(
        ControlledApplyAttemptStore attempts,
        string intentRef,
        ApplyBinding binding,
        out ApplyAttemptLease lease)
    {
        lease = ApplyAttemptLease.None;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var established = attempts.TryEstablishExclusive(intentRef, binding, out lease);
            if (established == ApplyEstablishStatus.Owner)
            {
                return true;
            }

            var lookup = attempts.TryLookup(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite, binding);
            if (lookup.Status != ApplyLookupStatus.Absent)
            {
                return false;
            }

            if (established is ApplyEstablishStatus.Exhausted or ApplyEstablishStatus.Rejected)
            {
                return false;
            }
        }

        return false;
    }

    public static string MintAttemptRef()
    {
        Span<byte> bytes = stackalloc byte[32];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static AuditCommonMetadata Metadata(
        string attemptRef,
        ControlledWriteIntentBinding binding,
        string revitVersion,
        string revitBuild,
        string addinVersion)
    {
        return new AuditCommonMetadata
        {
            AttemptRef = attemptRef,
            IntentRef = binding.IntentRef,
            IntentFingerprint = binding.IntentFingerprint,
            IntentFingerprintSchemaVersion = binding.FingerprintSchemaVersion,
            InstanceId = binding.InstanceId,
            DocumentId = binding.DocumentId,
            RevitVersion = revitVersion,
            RevitBuild = revitBuild,
            AddinVersion = addinVersion,
            ItemCount = binding.ItemCount
        };
    }

    public static bool SnapshotMatches(ApprovalSnapshot snapshot, ControlledWriteIntentBinding binding)
    {
        return snapshot.IntentKind == ControlledWriteIntentKind.GeneratedCSharpWrite
            && string.Equals(snapshot.IntentRef, binding.IntentRef, StringComparison.Ordinal)
            && string.Equals(snapshot.IntentFingerprint, binding.IntentFingerprint, StringComparison.Ordinal)
            && string.Equals(snapshot.InstanceId, binding.InstanceId, StringComparison.Ordinal)
            && string.Equals(snapshot.DocumentId, binding.DocumentId, StringComparison.Ordinal);
    }

    public static AuditEventDraft StartedDraft(AuditCommonMetadata metadata, ApprovalSnapshot snapshot)
    {
        return Draft(metadata, snapshot, null, null, null);
    }

    public static AuditEventDraft CompletedDraft(
        AuditCommonMetadata metadata,
        ApprovalSnapshot snapshot,
        AuditApplyStatus applyStatus,
        AuditTransactionStatus transactionStatus,
        AuditVerificationStatus verificationStatus)
    {
        return Draft(metadata, snapshot, applyStatus, transactionStatus, verificationStatus);
    }

    public static GeneratedCSharpWriteApproveApplyResult Finish(
        ControlledApplyAttemptStore attempts,
        ControlledWriteAuditWriter audit,
        ApplyAttemptLease lease,
        AuditCommonMetadata metadata,
        ApprovalSnapshot snapshot,
        ApplyTerminalStatus terminal,
        AuditApplyStatus applyStatus,
        AuditTransactionStatus transactionStatus,
        AuditVerificationStatus verificationStatus,
        GeneratedCSharpWriteApproveApplyResult result,
        bool emitCompletion = true)
    {
        attempts.Complete(lease, terminal);
        if (emitCompletion && transactionStatus != AuditTransactionStatus.Pending)
        {
            audit.TryAppendApplyCompleted(CompletedDraft(
                metadata,
                snapshot,
                applyStatus,
                transactionStatus,
                verificationStatus));
        }

        return result;
    }

    public static GeneratedCSharpWriteApproveApplyResult FromTerminal(ApplyTerminalStatus terminal)
    {
        return terminal switch
        {
            ApplyTerminalStatus.Applied => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_ALREADY_APPLIED",
                "Cette intention a déjà été appliquée. Aucun nouveau changement.",
                GeneratedWriteFailurePresentation.AlreadyApplied),
            ApplyTerminalStatus.Stale => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_STALE",
                "Le document Revit a changé après le preview."),
            ApplyTerminalStatus.TransactionFailed => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_EXECUTION_FAILED",
                "BIM-IT n'a pas pu appliquer la modification approuvée."),
            ApplyTerminalStatus.CommittedUnverified => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_UNVERIFIED",
                "La transaction a été validée, mais la vérification d'impact n'a pas confirmé le preview.",
                GeneratedWriteFailurePresentation.CommittedUnverified),
            ApplyTerminalStatus.AuditFailed => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_AUDIT_FAILED",
                "L'audit d'écriture n'a pas pu être enregistré."),
            _ => GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_INDETERMINATE",
                "Le résultat de l'application précédente est indéterminé. Aucun nouveau changement.",
                GeneratedWriteFailurePresentation.Indeterminate),
        };
    }

    private static AuditEventDraft Draft(
        AuditCommonMetadata metadata,
        ApprovalSnapshot snapshot,
        AuditApplyStatus? applyStatus,
        AuditTransactionStatus? transactionStatus,
        AuditVerificationStatus? verificationStatus)
    {
        return new AuditEventDraft
        {
            EventAtUtc = DateTimeOffset.UtcNow,
            AttemptRef = metadata.AttemptRef,
            IntentRef = metadata.IntentRef,
            IntentFingerprint = metadata.IntentFingerprint,
            IntentFingerprintSchemaVersion = metadata.IntentFingerprintSchemaVersion,
            InstanceId = metadata.InstanceId,
            DocumentId = metadata.DocumentId,
            RevitVersion = metadata.RevitVersion,
            RevitBuild = metadata.RevitBuild,
            AddinVersion = metadata.AddinVersion,
            ItemCount = metadata.ItemCount,
            ApprovalMethod = snapshot.ProviderMethod,
            ApprovalDecidedAtUtc = snapshot.DecisionTimestamp,
            ApprovalEffectiveExpiryUtc = snapshot.EffectiveExpiry,
            ApplyStatus = applyStatus,
            TransactionStatus = transactionStatus,
            VerificationStatus = verificationStatus
        };
    }
}
