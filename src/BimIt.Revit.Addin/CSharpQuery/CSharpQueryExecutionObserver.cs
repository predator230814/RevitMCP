namespace BimIt.Revit.Addin.CSharpQuery;

/// <summary>
/// Optional kernel lifecycle record. Only the generated C# write passes one. The CAP-0020
/// query result never carries the observed exception.
/// </summary>
internal sealed class CSharpQueryExecutionObserver
{
    public const string LoadPhase = "load";
    public const string ExecutePhase = "execute";
    public const string ResultPhase = "result";

    public bool Loaded { get; internal set; }

    public bool EntryInvoked { get; internal set; }

    public bool EntryReturned { get; internal set; }

    public int LoopBudget { get; internal set; }

    public int LoopCharges { get; internal set; }

    public bool LoopBudgetExceeded { get; internal set; }

    public long EntryMilliseconds { get; internal set; }

    public string? FailedPhase { get; private set; }

    public Exception? Exception { get; private set; }

    internal void Fail(string phase, Exception exception)
    {
        if (FailedPhase is not null)
        {
            return;
        }

        FailedPhase = phase;
        Exception = exception;
    }
}
