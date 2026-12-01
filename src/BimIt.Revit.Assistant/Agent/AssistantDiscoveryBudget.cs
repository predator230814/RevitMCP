namespace BimIt.Revit.Assistant;

/// <summary>
/// Spike limits for one Assistant turn. They stop speculative discovery before the first generated-write preview.
/// They are not MCP server limits. External clients never see them.
/// </summary>
internal sealed class AssistantDiscoveryBudget
{
    public const int MaxSymbolReadsBeforePreview = 0;

    public const int MaxSymbolReadsAfterCompileFailure = 8;

    public const int MaxCSharpQueriesBeforePreview = 1;

    public const int MaxCallsBeforePreview = 12;

    public const int MaxPreviewAttempts = 6;

    public const string SymbolExhausted = "assistant_discovery_budget_exhausted";

    public const string ReadExhausted = "assistant_read_budget_exhausted";

    public const string TurnExhausted = "assistant_turn_budget_exhausted";

    public const string PreviewComplete = "assistant_preview_complete";

    public const string SymbolExhaustedMessage =
        "Do not look up Revit API symbols before the first generated-write preview. Generate one self-contained source and call the preview. Use a compiler diagnostic only after compilation fails.";

    public const string RepairSymbolExhaustedMessage =
        "Eight symbol reads are the limit after a compile failure. Repair the source from the diagnostics already returned and call the preview again.";

    public const string ReadExhaustedMessage =
        "One long-tail read is the limit before the first generated-write preview. Put the remaining inspection inside the generated source and call the preview.";

    public const string TurnExhaustedMessage =
        "The pre-preview discovery budget for this turn is exhausted. Generate one self-contained source and call the generated-write preview.";

    public const string PreviewCompleteMessage =
        "The generated-write preview already measured this change. Describe that result. Do not discover more and do not send another source unless the user changes the request.";

    public const string RepairFactMessage =
        "A failed preview is not a reason to repeat model-fact discovery. The facts already established stay valid. Repair the source from the returned diagnostic and call the preview again.";

    public const string TerminalStopMessage =
        "The generated-write preview failed in a state BIM-IT cannot repair automatically. Report the status, phase, exception type, and message to the person and stop. ";

    private bool _terminalStop;
    private int _calls;
    private int _symbols;
    private int _queries;
    private int _previews;
    private int _repairSymbols;
    private int _rejections;
    private string _lastFailure = "";
    private Phase _phase = Phase.Discover;

    public int AdmittedCalls => _calls;

    public int SymbolReads => _symbols;

    public int CSharpQueryCalls => _queries;

    public int PreviewCalls => _previews;

    public int Rejections => _rejections;

    public bool PreviewPhase => _phase != Phase.Discover;

    public void BeginTurn()
    {
        _terminalStop = false;
        _calls = 0;
        _symbols = 0;
        _queries = 0;
        _previews = 0;
        _repairSymbols = 0;
        _rejections = 0;
        _lastFailure = "";
        _phase = Phase.Discover;
    }

    public bool TryAdmit(string name, IReadOnlyDictionary<string, object?>? arguments, out string code, out string message)
    {
        code = "";
        message = "";
        if (name == AssistantGeneratedCSharpWritePolicy.Apply)
        {
            return true;
        }

        if (_phase == Phase.Exhausted)
        {
            return Reject(PreviewComplete, ExhaustedMessage(), out code, out message);
        }

        if (name == AssistantGeneratedCSharpWritePolicy.Preview)
        {
            if (_phase == Phase.Closed)
            {
                return Reject(PreviewComplete, PreviewCompleteMessage, out code, out message);
            }

            if (_previews >= MaxPreviewAttempts)
            {
                return Reject(PreviewComplete, ExhaustedMessage(), out code, out message);
            }

            _previews++;
            _phase = Phase.Repair;
            return true;
        }

        if (_phase == Phase.Closed)
        {
            return Reject(PreviewComplete, PreviewCompleteMessage, out code, out message);
        }

        if (_phase == Phase.Repair)
        {
            if (IsSymbolRead(name, arguments))
            {
                if (_repairSymbols >= MaxSymbolReadsAfterCompileFailure)
                {
                    return Reject(SymbolExhausted, RepairSymbolExhaustedMessage, out code, out message);
                }

                _repairSymbols++;
                _symbols++;
                return true;
            }

            return Reject(ReadExhausted, RepairFactMessage, out code, out message);
        }

        if (_calls >= MaxCallsBeforePreview)
        {
            return Reject(TurnExhausted, TurnExhaustedMessage, out code, out message);
        }

        if (IsSymbolRead(name, arguments) && _symbols >= MaxSymbolReadsBeforePreview)
        {
            return Reject(SymbolExhausted, SymbolExhaustedMessage, out code, out message);
        }

        if (name == AssistantTurnCallLog.CSharpQueryTool && _queries >= MaxCSharpQueriesBeforePreview)
        {
            return Reject(ReadExhausted, ReadExhaustedMessage, out code, out message);
        }

        _calls++;
        if (IsSymbolRead(name, arguments))
        {
            _symbols++;
        }

        if (name == AssistantTurnCallLog.CSharpQueryTool)
        {
            _queries++;
        }

        return true;
    }

    /// <summary>
    /// Compile failures, repairable policy rejections, and rolled-back runtime failures share
    /// the six-preview budget. Any other failure ends the preview phase of the turn.
    /// </summary>
    public void RecordPreviewOutcome(PreviewOutcome outcome, string? failure = null)
    {
        if (!string.IsNullOrWhiteSpace(failure))
        {
            _lastFailure = failure.Length <= 500 ? failure : failure[..500];
        }

        if (_previews == 0)
        {
            return;
        }

        if (outcome == PreviewOutcome.Terminal)
        {
            _terminalStop = true;
            _phase = Phase.Exhausted;
            return;
        }

        _phase = outcome == PreviewOutcome.Succeeded
            ? Phase.Closed
            : _previews >= MaxPreviewAttempts ? Phase.Exhausted : Phase.Repair;
    }

    public bool CanRepair => _phase == Phase.Repair;

    private string ExhaustedMessage()
    {
        var diagnostic = string.IsNullOrWhiteSpace(_lastFailure) ? "No further diagnostic is available." : _lastFailure;
        if (_terminalStop)
        {
            return TerminalStopMessage + diagnostic;
        }

        return "The generated-write preview failed six times. Report this last diagnostic to the person and stop. " + diagnostic;
    }

    public string Format()
    {
        return "budget admitted=" + _calls
            + " csharp=" + _queries
            + " symbols=" + _symbols
            + " preview=" + _previews
            + " rejected=" + _rejections
            + " phase=" + _phase.ToString().ToLowerInvariant();
    }

    public static bool IsSymbolRead(string name, IReadOnlyDictionary<string, object?>? arguments)
    {
        return AssistantTurnCallLog.IsApiSymbolCall(name, arguments);
    }

    private bool Reject(string errorCode, string errorMessage, out string code, out string message)
    {
        _rejections++;
        code = errorCode;
        message = errorMessage;
        return false;
    }

    private enum Phase
    {
        Discover,
        Repair,
        Closed,
        Exhausted
    }
}

internal enum PreviewOutcome
{
    Succeeded,
    Repairable,
    Terminal
}
