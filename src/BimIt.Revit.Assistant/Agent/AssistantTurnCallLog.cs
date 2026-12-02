using System.Globalization;
using System.Text;

namespace BimIt.Revit.Assistant;

/// <summary>
/// Records every tool call of one Assistant turn. It detects identical repeats. It does not cache or skip a call.
/// </summary>
internal sealed class AssistantTurnCallLog
{
    public const string CSharpQueryTool = "revit_run_csharp_query";

    public const string PreviewTool = "revit_preview_csharp_write";

    public const string ParameterBindingsTool = "revit_query_parameter_bindings";

    public const string ApiSymbolsOperation = "revit_api.symbols";

    private readonly object _gate = new();
    private readonly List<AssistantTurnCall> _calls = [];
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);
    private long _started;

    public void BeginTurn()
    {
        lock (_gate)
        {
            _calls.Clear();
            _counts.Clear();
            _started = System.Diagnostics.Stopwatch.GetTimestamp();
        }
    }

    public void Record(string name, IReadOnlyDictionary<string, object?>? arguments, TimeSpan duration)
    {
        var fingerprint = Fingerprint(name, arguments);
        lock (_gate)
        {
            var count = _counts.TryGetValue(fingerprint, out var seen) ? seen + 1 : 1;
            _counts[fingerprint] = count;
            var startedAt = ElapsedLocked() - duration;
            if (startedAt < TimeSpan.Zero)
            {
                startedAt = TimeSpan.Zero;
            }

            _calls.Add(new AssistantTurnCall(
                name,
                fingerprint,
                count > 1,
                startedAt,
                duration,
                IsApiSymbolCall(name, arguments)));
        }
    }

    public AssistantTurnCallReport Finish()
    {
        lock (_gate)
        {
            var repeated = _counts.Where(pair => pair.Value > 1).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToArray();
            TimeSpan? preview = null;
            foreach (var call in _calls)
            {
                if (call.Name == PreviewTool)
                {
                    preview = call.StartedAt;
                    break;
                }
            }

            return new AssistantTurnCallReport(
                _calls.ToArray(),
                _calls.Count,
                _calls.Count(call => call.Name == CSharpQueryTool),
                _calls.Count(call => call.Name == ParameterBindingsTool),
                _calls.Count(call => call.ApiSymbols),
                repeated,
                preview,
                ElapsedLocked());
        }
    }

    public static string Fingerprint(string name, IReadOnlyDictionary<string, object?>? arguments)
    {
        var text = new StringBuilder(name);
        if (arguments is null)
        {
            return text.ToString();
        }

        foreach (var key in arguments.Keys.Order(StringComparer.Ordinal))
        {
            if (key is AssistantReadToolPolicy.InstanceArgument or AssistantReadToolPolicy.DocumentArgument)
            {
                continue;
            }

            text.Append('\n').Append(key).Append('=').Append(Value(arguments[key]));
        }

        return text.ToString();
    }

    public static bool IsApiSymbolCall(string name, IReadOnlyDictionary<string, object?>? arguments)
    {
        if (name is not ("revit_lookup" or "revit_read") || arguments is null)
        {
            return false;
        }

        foreach (var (key, value) in arguments)
        {
            if (key is not ("operation" or "query"))
            {
                continue;
            }

            if (Value(value).Contains(ApiSymbolsOperation, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static string Format(AssistantTurnCallReport report)
    {
        var preview = report.TimeToFirstPreview is null
            ? "none"
            : Milliseconds(report.TimeToFirstPreview.Value).ToString(CultureInfo.InvariantCulture);
        var lines = new StringBuilder();
        lines.Append("calls=").Append(report.TotalCalls.ToString(CultureInfo.InvariantCulture));
        lines.Append(" csharp=").Append(report.CSharpQueryCalls.ToString(CultureInfo.InvariantCulture));
        lines.Append(" bindings=").Append(report.ParameterBindingCalls.ToString(CultureInfo.InvariantCulture));
        lines.Append(" symbols=").Append(report.ApiSymbolCalls.ToString(CultureInfo.InvariantCulture));
        lines.Append(" preview=").Append(report.Calls.Count(call => call.Name == PreviewTool).ToString(CultureInfo.InvariantCulture));
        lines.Append(" preview_ms=").Append(preview);
        lines.Append(" elapsed_ms=").Append(Milliseconds(report.Elapsed).ToString(CultureInfo.InvariantCulture));
        lines.Append(" repeated=").Append(report.RepeatedFingerprints.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var call in report.Calls)
        {
            lines.Append('\n');
            lines.Append("call ").Append(call.Name);
            lines.Append(" start_ms=").Append(Milliseconds(call.StartedAt).ToString(CultureInfo.InvariantCulture));
            lines.Append(" duration_ms=").Append(Milliseconds(call.Duration).ToString(CultureInfo.InvariantCulture));
            lines.Append(" repeated=").Append(call.Repeated ? "yes" : "no");
            lines.Append(" symbols=").Append(call.ApiSymbols ? "yes" : "no");
        }

        return lines.ToString();
    }

    private TimeSpan ElapsedLocked()
    {
        return _started == 0 ? TimeSpan.Zero : System.Diagnostics.Stopwatch.GetElapsedTime(_started);
    }

    private static long Milliseconds(TimeSpan value) => (long)value.TotalMilliseconds;

    private static string Value(object? value)
    {
        return value switch
        {
            null => "",
            string text => text,
            System.Text.Json.JsonElement element => element.ValueKind == System.Text.Json.JsonValueKind.String
                ? element.GetString() ?? ""
                : element.GetRawText(),
            _ => value.ToString() ?? "",
        };
    }
}

internal sealed record AssistantTurnCall(
    string Name,
    string Fingerprint,
    bool Repeated,
    TimeSpan StartedAt,
    TimeSpan Duration,
    bool ApiSymbols);

internal sealed record AssistantTurnCallReport(
    IReadOnlyList<AssistantTurnCall> Calls,
    int TotalCalls,
    int CSharpQueryCalls,
    int ParameterBindingCalls,
    int ApiSymbolCalls,
    IReadOnlyList<string> RepeatedFingerprints,
    TimeSpan? TimeToFirstPreview,
    TimeSpan Elapsed);
