namespace BimIt.Revit.Assistant;

/// <summary>
/// What remains usable after a turn deadline. GitHub Copilot SDK 1.0.21 documents that a successful
/// <c>AbortAsync</c> cancels only the current message and leaves the session valid for a later message.
/// </summary>
internal enum AssistantTurnTimeoutRecoveryKind
{
    SessionKept,
    SessionRecreated,
    ProviderUnavailable,
}

internal static class AssistantTurnTimeoutRecovery
{
    public static async Task<AssistantTurnTimeoutRecoveryKind> ApplyAsync(
        Func<Task> abortCurrentRequest,
        Func<Task> recreateSession)
    {
        try
        {
            await abortCurrentRequest().ConfigureAwait(false);
            return AssistantTurnTimeoutRecoveryKind.SessionKept;
        }
        catch (Exception)
        {
            try
            {
                await recreateSession().ConfigureAwait(false);
                return AssistantTurnTimeoutRecoveryKind.SessionRecreated;
            }
            catch (Exception)
            {
                return AssistantTurnTimeoutRecoveryKind.ProviderUnavailable;
            }
        }
    }
}
