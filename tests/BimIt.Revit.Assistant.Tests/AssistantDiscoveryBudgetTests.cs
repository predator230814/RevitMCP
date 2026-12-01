using System.Text.Json;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantDiscoveryBudgetTests
{
    [Fact]
    public async Task Symbol_reads_are_rejected_before_the_first_preview()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession();
        var facade = Facade(session, budget);

        var blocked = await facade.InvokeAsync("revit_read", Args("revit_api.symbols"), CancellationToken.None);
        Assert.Equal(AssistantDiscoveryBudget.SymbolExhausted, Code(blocked));
        Assert.Contains("before the first generated-write preview", Message(blocked), StringComparison.Ordinal);
        Assert.Equal(0, session.Count("revit_read"));
        Assert.Equal(0, budget.SymbolReads);
        Assert.Equal(1, budget.Rejections);
    }

    [Fact]
    public async Task Ordinary_reads_are_not_counted_as_symbol_discovery()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession();
        var facade = Facade(session, budget);
        var ordinary = Args("revit_get_elements");

        for (var i = 0; i < 4; i++)
        {
            Assert.True(Ok(await facade.InvokeAsync("revit_read", ordinary, CancellationToken.None)));
        }

        Assert.Equal(4, session.Count("revit_read"));
        Assert.Equal(0, budget.SymbolReads);
    }

    [Fact]
    public void Lookup_symbols_share_the_read_symbol_budget()
    {
        var budget = new AssistantDiscoveryBudget();
        Assert.False(budget.TryAdmit("revit_lookup", Args("revit_api.symbols"), out var code, out _));
        Assert.Equal(AssistantDiscoveryBudget.SymbolExhausted, code);
        Assert.Equal(0, budget.SymbolReads);
    }

    [Fact]
    public async Task One_csharp_query_is_allowed_and_the_second_does_not_call_mcp()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession();
        var facade = Facade(session, budget);
        var query = new Dictionary<string, object?> { ["source"] = "return 1;" };

        Assert.True(Ok(await facade.InvokeAsync("revit_run_csharp_query", query, CancellationToken.None)));

        var blocked = await facade.InvokeAsync("revit_run_csharp_query", query, CancellationToken.None);
        Assert.Equal(AssistantDiscoveryBudget.ReadExhausted, Code(blocked));
        Assert.Contains("inside the generated source", Message(blocked), StringComparison.Ordinal);
        Assert.Equal(1, session.Count("revit_run_csharp_query"));
        Assert.Equal(1, budget.CSharpQueryCalls);
    }

    [Fact]
    public async Task Total_pre_preview_budget_stops_the_thirteenth_call()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession();
        var facade = Facade(session, budget);
        var lookup = Args("registered_operations");

        for (var i = 0; i < 12; i++)
        {
            Assert.True(Ok(await facade.InvokeAsync("revit_lookup", lookup, CancellationToken.None)));
        }

        var blocked = await facade.InvokeAsync("revit_lookup", lookup, CancellationToken.None);
        Assert.Equal(AssistantDiscoveryBudget.TurnExhausted, Code(blocked));
        Assert.Equal(12, session.Count("revit_lookup"));
        Assert.Equal(12, budget.AdmittedCalls);
    }

    [Fact]
    public void Budgets_reset_on_the_next_turn()
    {
        var budget = new AssistantDiscoveryBudget();
        var query = new Dictionary<string, object?> { ["source"] = "return 1;" };
        Assert.True(budget.TryAdmit("revit_run_csharp_query", query, out _, out _));
        Assert.False(budget.TryAdmit("revit_run_csharp_query", query, out _, out _));
        budget.BeginTurn();
        Assert.Equal(0, budget.CSharpQueryCalls);
        Assert.Equal(0, budget.Rejections);
        Assert.False(budget.PreviewPhase);
        Assert.True(budget.TryAdmit("revit_run_csharp_query", query, out _, out _));
    }

    [Fact]
    public void Preview_call_leaves_the_pre_preview_phase()
    {
        var budget = new AssistantDiscoveryBudget();
        var symbols = Args("revit_api.symbols");
        Assert.False(budget.TryAdmit("revit_read", symbols, out _, out _));
        Assert.True(budget.TryAdmit(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "x" }, out _, out _));
        Assert.True(budget.PreviewPhase);
        Assert.Equal(1, budget.PreviewCalls);
        Assert.True(budget.TryAdmit("revit_read", symbols, out var code, out _));
        Assert.Equal("", code);
        for (var i = 0; i < 7; i++)
        {
            Assert.True(budget.TryAdmit("revit_read", symbols, out _, out _));
        }

        Assert.False(budget.TryAdmit("revit_read", symbols, out code, out var message));
        Assert.Equal(AssistantDiscoveryBudget.SymbolExhausted, code);
        Assert.Contains("Eight symbol reads", message, StringComparison.Ordinal);
        Assert.Equal(8, budget.SymbolReads);
    }

    [Fact]
    public async Task Compile_failure_allows_a_targeted_symbol_read_and_another_preview()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession { PreviewJson = CompileFailed };
        var writes = Writes(session, budget);
        var reads = Facade(session, budget);

        var failed = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "bad" }, CancellationToken.None);
        Assert.True(Ok(failed));
        Assert.Equal(AssistantGeneratedCSharpWriteFacade.NextRepair, failed["next"]);
        Assert.True(budget.PreviewPhase);

        Assert.True(Ok(await reads.InvokeAsync("revit_read", Args("revit_api.symbols"), CancellationToken.None)));
        var query = await reads.InvokeAsync("revit_run_csharp_query", new Dictionary<string, object?> { ["source"] = "again" }, CancellationToken.None);
        Assert.Equal(AssistantDiscoveryBudget.ReadExhausted, Code(query));
        Assert.Contains("not a reason to repeat model-fact discovery", Message(query), StringComparison.Ordinal);
        Assert.Equal(0, session.Count("revit_run_csharp_query"));

        session.PreviewJson = null;
        Assert.True(Ok(await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "fixed" }, CancellationToken.None)));
        Assert.Equal(2, session.Count(AssistantGeneratedCSharpWritePolicy.Preview));
    }

    [Fact]
    public async Task A_transport_error_from_the_preview_stops_the_turn()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession { PreviewFails = true };
        var writes = Writes(session, budget);

        var failed = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "bad" }, CancellationToken.None);
        Assert.False(Ok(failed));
        Assert.Equal(AssistantGeneratedCSharpWriteFacade.NextStop, failed["next"]);

        var again = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "retry" }, CancellationToken.None);
        Assert.StartsWith(AssistantDiscoveryBudget.TerminalStopMessage, Message(again), StringComparison.Ordinal);
        Assert.Equal(1, session.Count(AssistantGeneratedCSharpWritePolicy.Preview));
    }

    [Fact]
    public async Task Successful_preview_stops_more_discovery()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession();
        var writes = Writes(session, budget);
        var reads = Facade(session, budget);

        Assert.True(Ok(await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "ok" }, CancellationToken.None)));
        var readsBefore = session.Count("revit_read");
        var blocked = await reads.InvokeAsync("revit_read", Args("revit_api.symbols"), CancellationToken.None);
        Assert.Equal(AssistantDiscoveryBudget.PreviewComplete, Code(blocked));
        Assert.Equal(readsBefore, session.Count("revit_read"));
        var second = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "other" }, CancellationToken.None);
        Assert.Equal(AssistantDiscoveryBudget.PreviewComplete, Code(second));
        Assert.Equal(1, session.Count(AssistantGeneratedCSharpWritePolicy.Preview));
    }

    [Fact]
    public async Task Structured_compile_failure_reaches_the_facade_and_can_be_repaired()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession { PreviewJson = CompileFailed };
        var writes = Writes(session, budget);
        var reads = Facade(session, budget);

        var failed = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "bad" }, CancellationToken.None);
        Assert.True(Ok(failed));
        var returned = failed["result"]!.ToString()!;
        Assert.Contains("compile_failed", returned, StringComparison.Ordinal);
        Assert.Contains("CS1061", returned, StringComparison.Ordinal);
        Assert.Contains("NotAMember", returned, StringComparison.Ordinal);
        Assert.True(budget.PreviewPhase);
        Assert.True(Ok(await reads.InvokeAsync("revit_read", Args("revit_api.symbols"), CancellationToken.None)));

        for (var i = 0; i < 5; i++)
        {
            Assert.True(Ok(await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "bad" }, CancellationToken.None)));
        }

        var stopped = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "bad" }, CancellationToken.None);
        Assert.False(Ok(stopped));
        Assert.Contains("CS1061", Message(stopped), StringComparison.Ordinal);
        Assert.Equal(6, session.Count(AssistantGeneratedCSharpWritePolicy.Preview));
    }

    [Fact]
    public async Task A_rolled_back_runtime_failure_returns_its_diagnostic_and_allows_a_repair_preview()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession { PreviewJson = Runtime() };
        var writes = Writes(session, budget);
        var reads = Facade(session, budget);

        var failed = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "first" }, CancellationToken.None);
        Assert.True(Ok(failed));
        Assert.Equal(AssistantGeneratedCSharpWriteFacade.NextRepair, failed["next"]);
        var returned = failed["result"]!.ToString()!;
        Assert.Contains("System.ArgumentException", returned, StringComparison.Ordinal);
        Assert.Contains("Int64", returned, StringComparison.Ordinal);

        Assert.True(Ok(await reads.InvokeAsync("revit_read", Args("revit_api.symbols"), CancellationToken.None)));
        var query = await reads.InvokeAsync("revit_run_csharp_query", new Dictionary<string, object?> { ["source"] = "walls" }, CancellationToken.None);
        Assert.Equal(AssistantDiscoveryBudget.ReadExhausted, Code(query));
        Assert.Contains("facts already established stay valid", Message(query), StringComparison.Ordinal);
        Assert.Equal(0, session.Count("revit_run_csharp_query"));

        session.PreviewJson = null;
        Assert.True(Ok(await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "fixed" }, CancellationToken.None)));
        Assert.Equal(2, session.Count(AssistantGeneratedCSharpWritePolicy.Preview));
        Assert.Equal(AssistantDiscoveryBudget.PreviewComplete, Code(await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "more" }, CancellationToken.None)));
    }

    [Theory]
    [InlineData("rollback_failed", "\"rollback_succeeded\":false,")]
    [InlineData("rollback_unknown", "")]
    [InlineData("rollback_not_attempted", "\"rollback_attempted\":false,")]
    [InlineData("inner_committed", "\"inner_transaction_committed\":true,")]
    [InlineData("external_effect", "\"external_effect_observed\":true,")]
    [InlineData("external_effect_unknown", "\"external_effect_observed\":null,")]
    [InlineData("not_marked_repairable", "\"repair_allowed\":false,")]
    [InlineData("wrong_phase", "\"phase\":\"inner_commit\",")]
    public async Task Runtime_failures_without_a_confirmed_clean_rollback_stop_the_turn(string label, string change)
    {
        var json = label == "rollback_unknown" ? Runtime().Replace("\"rollback_succeeded\":true,", "", StringComparison.Ordinal) : Runtime(change);
        await AssertStops(json);
    }

    [Theory]
    [InlineData("preflight_failed", "preflight")]
    [InlineData("transaction_failed", "transaction_start")]
    [InlineData("load_failed", "load")]
    [InlineData("commit_failed", "inner_commit")]
    [InlineData("impact_capture_failed", "capture")]
    [InlineData("rollback_failed", "rollback_verify")]
    [InlineData("verify_failed", "verify")]
    [InlineData("linked_document_modified", "verify")]
    [InlineData("projection_failed", "projection")]
    [InlineData("intent_failed", "intent")]
    public async Task Infrastructure_and_uncertain_statuses_stop_even_when_marked_repairable(string status, string phase)
    {
        await AssertStops(Runtime("\"status\":\"" + status + "\",\"phase\":\"" + phase + "\","));
    }

    [Fact]
    public async Task A_policy_rejection_of_a_forbidden_effect_stops_and_an_implementation_rejection_is_repaired()
    {
        await AssertStops("""{"status":"policy_rejected","phase":"policy","source_sha256":"abc","repair_allowed":false,"violations":[{"rule":"Save","line":3,"column":1,"message":"Save is outside the read-only query policy."}]}""");

        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession { PreviewJson = """{"status":"policy_rejected","phase":"policy","source_sha256":"abc","repair_allowed":true,"violations":[{"rule":"System.Reflection","line":3,"column":1,"message":"System.Reflection is outside the read-only query policy."}]}""" };
        var writes = Writes(session, budget);
        var failed = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "bad" }, CancellationToken.None);
        Assert.Equal(AssistantGeneratedCSharpWriteFacade.NextRepair, failed["next"]);
        Assert.True(budget.CanRepair);
    }

    [Fact]
    public async Task Compile_policy_and_runtime_repairs_share_six_previews_and_report_the_last_real_diagnostic()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession();
        var writes = Writes(session, budget);
        var sequence = new[]
        {
            CompileFailed,
            """{"status":"policy_rejected","phase":"policy","source_sha256":"abc","repair_allowed":true,"violations":[{"rule":"dynamic","line":2,"column":1,"message":"dynamic is outside the read-only query policy."}]}""",
            Runtime(),
            Runtime("\"status\":\"loop_budget_exceeded\",\"message\":\"The generated code exceeded the generated C# write loop budget of 1000000 iterations.\","),
            CompileFailed,
            Runtime(),
        };

        foreach (var json in sequence)
        {
            session.PreviewJson = json;
            var failed = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "attempt" }, CancellationToken.None);
            Assert.True(Ok(failed));
        }

        var stopped = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "seventh" }, CancellationToken.None);
        Assert.False(Ok(stopped));
        Assert.Contains("failed six times", Message(stopped), StringComparison.Ordinal);
        Assert.Contains("execution_failed execute System.ArgumentException", Message(stopped), StringComparison.Ordinal);
        Assert.Equal(6, session.Count(AssistantGeneratedCSharpWritePolicy.Preview));
    }

    [Fact]
    public async Task The_sixth_repairable_failure_tells_the_model_to_stop()
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession { PreviewJson = Runtime() };
        var writes = Writes(session, budget);
        IReadOnlyDictionary<string, object?> last = new Dictionary<string, object?>();
        for (var i = 0; i < AssistantDiscoveryBudget.MaxPreviewAttempts; i++)
        {
            last = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "attempt" }, CancellationToken.None);
        }

        Assert.Equal(AssistantGeneratedCSharpWriteFacade.NextStop, last["next"]);
    }

    private const string CompileFailed = """{"status":"compile_failed","phase":"compile","source_sha256":"abc","repair_allowed":true,"diagnostics":[{"id":"CS1061","severity":"error","line":4,"column":12,"message":"'Document' does not contain a definition for 'NotAMember'"}]}""";

    private static string Runtime(string change = "")
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["status"] = "\"execution_failed\"",
            ["phase"] = "\"execute\"",
            ["source_sha256"] = "\"abc\"",
            ["exception_type"] = "\"System.ArgumentException\"",
            ["message"] = "\"Enum underlying type and the object must be same type or object must be a String. Type passed in was 'System.Int32'; the enum underlying type was 'System.Int64'.\"",
            ["loop_budget"] = "1000000",
            ["loop_charges"] = "522608",
            ["transaction_group_started"] = "true",
            ["transaction_started"] = "true",
            ["inner_transaction_committed"] = "false",
            ["impact_captured"] = "false",
            ["rollback_attempted"] = "true",
            ["rollback_succeeded"] = "true",
            ["external_effect_observed"] = "false",
            ["repair_allowed"] = "true",
        };
        if (change.Length > 0)
        {
            using var overrides = JsonDocument.Parse("{" + change.TrimEnd(',') + "}");
            foreach (var property in overrides.RootElement.EnumerateObject())
            {
                fields[property.Name] = property.Value.GetRawText();
            }
        }

        return "{" + string.Join(",", fields.Select(pair => "\"" + pair.Key + "\":" + pair.Value)) + "}";
    }

    private static async Task AssertStops(string json)
    {
        var budget = new AssistantDiscoveryBudget();
        var session = new CountingSession { PreviewJson = json };
        var writes = Writes(session, budget);
        var reads = Facade(session, budget);

        var failed = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "first" }, CancellationToken.None);
        Assert.Equal(AssistantGeneratedCSharpWriteFacade.NextStop, failed["next"]);
        Assert.False(budget.CanRepair);

        var again = await writes.InvokeAsync(AssistantGeneratedCSharpWritePolicy.Preview, new Dictionary<string, object?> { ["source"] = "retry" }, CancellationToken.None);
        Assert.False(Ok(again));
        Assert.StartsWith(AssistantDiscoveryBudget.TerminalStopMessage, Message(again), StringComparison.Ordinal);
        Assert.False(Ok(await reads.InvokeAsync("revit_read", Args("revit_api.symbols"), CancellationToken.None)));
        Assert.Equal(1, session.Count(AssistantGeneratedCSharpWritePolicy.Preview));
    }

    [Fact]
    public async Task Limits_live_only_in_the_assistant()
    {
        var session = new CountingSession();
        var unbounded = Facade(session, budget: null);
        var symbols = Args("revit_api.symbols");
        for (var i = 0; i < 4; i++)
        {
            Assert.True(Ok(await unbounded.InvokeAsync("revit_read", symbols, CancellationToken.None)));
        }

        Assert.Equal(4, session.Count("revit_read"));
        var server = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Server", "GeneratedCSharpWriteMcp.cs"));
        var query = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Server", "RunCSharpQueryApplicationService.cs"));
        Assert.DoesNotContain(AssistantDiscoveryBudget.SymbolExhausted, server, StringComparison.Ordinal);
        Assert.DoesNotContain(AssistantDiscoveryBudget.SymbolExhausted, query, StringComparison.Ordinal);
    }

    private static AssistantMcpReadFacade Facade(CountingSession session, AssistantDiscoveryBudget? budget)
        => new(session, "revit-instance-trusted", ServerToolMetadata.Descriptors, calls: null, budget: budget);

    private static AssistantGeneratedCSharpWriteFacade Writes(CountingSession session, AssistantDiscoveryBudget budget)
        => new(session, "revit-instance-trusted", ServerToolMetadata.Descriptors, calls: null, budget: budget);

    private static Dictionary<string, object?> Args(string operation)
        => new() { ["operation"] = operation };

    private static bool Ok(IReadOnlyDictionary<string, object?> result)
        => result.TryGetValue("ok", out var ok) && ok is true;

    private static string Code(IReadOnlyDictionary<string, object?> result)
        => result["code"] as string ?? "";

    private static string Message(IReadOnlyDictionary<string, object?> result)
        => result["message"] as string ?? "";

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }

    private sealed class CountingSession : IAssistantToolSession
    {
        public bool PreviewFails { get; set; }

        public string? PreviewJson { get; set; }

        public List<string> Tools { get; } = [];

        public int Count(string tool) => Tools.Count(name => name == tool);

        public Task<AssistantMcpReadiness> InitializeAsync(CancellationToken cancellationToken)
            => Task.FromResult(new AssistantMcpReadiness(true, 0, [], null));

        public Task<AssistantToolCall> CallAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
        {
            Tools.Add(toolName);
            if (toolName == "revit_get_context")
            {
                return Task.FromResult(new AssistantToolCall(false, null, null, Json("{\"document\":{\"title\":\"Doc\",\"document_id\":\"doc-1\"},\"active_view\":null}")));
            }

            if (toolName == AssistantGeneratedCSharpWritePolicy.Preview && PreviewJson is not null)
            {
                return Task.FromResult(new AssistantToolCall(false, null, null, Json(PreviewJson)));
            }

            if (toolName == AssistantGeneratedCSharpWritePolicy.Preview && PreviewFails)
            {
                return Task.FromResult(new AssistantToolCall(true, "CSHARP_QUERY_COMPILE_FAILED", "The generated C# did not compile. No Revit transaction was opened.\ncompile_outcome=compile_failed\nCS1061 4:12 missing member", null));
            }

            if (toolName == AssistantGeneratedCSharpWritePolicy.Preview)
            {
                return Task.FromResult(new AssistantToolCall(false, null, null, Json("{\"status\":\"previewed\",\"intent_ref\":\"intent-1\"}")));
            }

            return Task.FromResult(new AssistantToolCall(false, null, null, Json("{\"items\":[]}")));
        }

        private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;
    }
}
