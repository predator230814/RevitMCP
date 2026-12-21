using System.Text.Json;
using BimIt.Revit.Addin.Approval;
using BimIt.Revit.Addin.GeneratedCSharpWrite;
using BimIt.Revit.Addin.Intents;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class GeneratedCSharpWriteApproveApplyTests
{
    [Fact]
    public void Approve_calls_local_apply_automatically_for_generated_csharp_write()
    {
        var harness = Harness();
        var apply = new RecordingApply { Result = GeneratedCSharpWriteApproveApplyResult.Ok(["1 filtre de vue créé"], "BIM-IT Generated C# Action", "Committed", new string('a', 64)) };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);

        var phases = new List<string>();
        harness.Surface.OnPost = json =>
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("phase", out var phase))
            {
                phases.Add(phase.GetString() ?? "");
            }
        };

        Present(harness);
        var result = harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");

        Assert.Equal(ApprovalUiDispatchKind.Applied, result.Kind);
        Assert.Equal(1, apply.Calls);
        Assert.Equal(harness.IntentRef, apply.LastIntentRef);
        Assert.Equal("doc-a", apply.LastDocumentId);
        Assert.Equal(["applying", "applied"], phases);
        Assert.Equal(GeneratedCSharpWriteService.ApplyTransactionName, apply.Result.TransactionName);
    }

    [Fact]
    public void Reject_does_not_call_apply()
    {
        var harness = Harness();
        var apply = new RecordingApply();
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);

        var result = harness.Ui.Dispatch(RevItStub(), RejectJson(harness.SessionRef), "doc-a");

        Assert.Equal(ApprovalUiDispatchKind.Recorded, result.Kind);
        Assert.Equal(0, apply.Calls);
        Assert.Equal(
            ApprovalConsumeStatus.NotApproved,
            harness.Provider.TryConsumeApproved(harness.IntentRef, ControlledWriteIntentKind.GeneratedCSharpWrite).Status);
    }

    [Fact]
    public void Cancel_does_not_call_apply()
    {
        var harness = Harness();
        var apply = new RecordingApply();
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);

        var result = harness.Ui.Dispatch(RevItStub(), DismissJson(harness.SessionRef), "doc-a");

        Assert.Equal(ApprovalUiDispatchKind.Dismissed, result.Kind);
        Assert.Equal(0, apply.Calls);
    }

    [Fact]
    public void Turning_generated_write_off_closes_a_pending_review_before_approve()
    {
        var harness = Harness(primarySucceeds: true);
        var apply = new RecordingApply();
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);
        Assert.NotNull(harness.Ui.Current?.GeneratedCSharpWrite);

        Assert.True(harness.Ui.DismissPendingGeneratedWrite());
        Assert.Null(harness.Ui.Current);
        Assert.Equal("{\"type\":\"clearReview\"}", harness.Primary!.LastJson);

        var result = harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.Rejected, result.Kind);
        Assert.Equal(0, apply.Calls);
        Assert.False(new ApprovalUiRuntime().DismissPendingGeneratedWrite());
    }

    [Fact]
    public void An_apply_already_in_flight_is_not_dismissed_by_the_write_toggle()
    {
        var harness = Harness();
        var apply = new RecordingApply
        {
            Result = GeneratedCSharpWriteApproveApplyResult.Ok(
                ["ok"],
                GeneratedCSharpWriteService.ApplyTransactionName,
                "Committed",
                new string('a', 64)),
            OnCall = (_, _) =>
            {
                Assert.False(harness.Ui.DismissPendingGeneratedWrite());
                Assert.NotNull(harness.Ui.Current);
                return GeneratedCSharpWriteApproveApplyResult.Ok(
                    ["ok"],
                    GeneratedCSharpWriteService.ApplyTransactionName,
                    "Committed",
                    new string('a', 64));
            },
        };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);

        var result = harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.Applied, result.Kind);
        Assert.Equal(1, apply.Calls);
    }

    [Fact]
    public void Apply_receives_only_the_already_approved_intent_ref()
    {
        var harness = Harness();
        var apply = new RecordingApply
        {
            Result = GeneratedCSharpWriteApproveApplyResult.Ok(["ok"], GeneratedCSharpWriteService.ApplyTransactionName, "Committed", new string('a', 64)),
        };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);

        harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");

        Assert.Equal(harness.IntentRef, apply.LastIntentRef);
        Assert.DoesNotContain("Source", typeof(ApplyGeneratedCSharpWriteRequest).GetProperties().Select(p => p.Name));
    }

    [Fact]
    public void Preview_and_apply_use_the_same_stored_assembly_bytes()
    {
        var bytes = new byte[] { 4, 5, 6, 7 };
        var intent = Intent(bytes);
        Assert.Same(bytes, intent.AssemblyBytes);
        Assert.Equal(bytes, GeneratedCSharpWriteApplySelection.Assembly(intent));
        Assert.Equal(new string('a', 64), intent.SourceSha256);
    }

    [Fact]
    public void Stale_apply_failure_shows_failure_and_does_not_retry()
    {
        var harness = Harness();
        var apply = new RecordingApply
        {
            Result = GeneratedCSharpWriteApproveApplyResult.Fail(
                "CSHARP_WRITE_STALE",
                "Le document Revit a changé après le preview. Aucune modification n'a été appliquée."),
        };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);

        var first = harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.ApplyFailed, first.Kind);
        Assert.Equal(1, apply.Calls);

        var second = harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.Rejected, second.Kind);
        Assert.Equal(1, apply.Calls);
    }

    [Fact]
    public void Successful_apply_consumes_approval_so_it_cannot_replay()
    {
        var harness = Harness();
        var apply = new RecordingApply
        {
            OnCall = (documentId, intentRef) =>
            {
                var consumed = harness.Provider.TryConsumeApproved(intentRef, ControlledWriteIntentKind.GeneratedCSharpWrite);
                Assert.Equal(ApprovalConsumeStatus.Consumed, consumed.Status);
                return GeneratedCSharpWriteApproveApplyResult.Ok(
                    ["1 filtre de vue créé"],
                    GeneratedCSharpWriteService.ApplyTransactionName,
                    "Committed",
                    new string('a', 64));
            },
        };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);

        Assert.Equal(ApprovalUiDispatchKind.Applied, harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a").Kind);
        Assert.Equal(
            ApprovalConsumeStatus.NotApproved,
            harness.Provider.TryConsumeApproved(harness.IntentRef, ControlledWriteIntentKind.GeneratedCSharpWrite).Status);
        Assert.Equal(1, apply.Calls);
    }

    [Fact]
    public void Apply_failure_never_starts_a_second_automatic_apply()
    {
        var harness = Harness();
        var apply = new RecordingApply
        {
            Result = GeneratedCSharpWriteApproveApplyResult.Fail("CSHARP_WRITE_EXECUTION_FAILED", "échec"),
        };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        Present(harness);

        Assert.Equal(ApprovalUiDispatchKind.ApplyFailed, harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a").Kind);
        Assert.Equal(1, apply.Calls);
        Assert.Equal(ApprovalUiDispatchKind.Rejected, harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a").Kind);
        Assert.Equal(1, apply.Calls);
    }

    [Fact]
    public void Production_apply_path_keeps_one_real_transaction_name()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs"));
        Assert.Contains("public const string ApplyTransactionName = \"BIM-IT Generated C# Action\";", source, StringComparison.Ordinal);
        Assert.Contains("new Transaction(host, ApplyTransactionName)", source, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(source, "new Transaction(host, ApplyTransactionName)"));
        Assert.Contains("BindGeneratedCSharpWriteApproveApply", File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Lifecycle", "RevitLifecycleAdapters.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Ui_moves_from_preview_to_applying_to_applied()
    {
        var harness = Harness();
        var apply = new RecordingApply
        {
            Result = GeneratedCSharpWriteApproveApplyResult.Ok(
                ["1 filtre de vue créé", "45 gabarits de vue modifiés", "Annuler disponible via l'Undo Revit."],
                GeneratedCSharpWriteService.ApplyTransactionName,
                "Committed",
                new string('a', 64)),
        };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        var phases = new List<string>();
        harness.Surface.OnPost = json =>
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("type", out var type)
                && type.GetString() == "generatedCSharpWritePhase"
                && document.RootElement.TryGetProperty("phase", out var phase))
            {
                phases.Add(phase.GetString() ?? "");
            }
        };

        Present(harness);
        Assert.Contains("primaryLines", harness.Surface.LastJson!, StringComparison.Ordinal);
        Assert.Contains("filtre de vue", harness.Surface.LastJson!, StringComparison.Ordinal);
        Assert.Contains("gabarit de vue", harness.Surface.LastJson!, StringComparison.Ordinal);
        Assert.Contains("rollbackLine", harness.Surface.LastJson!, StringComparison.Ordinal);
        Assert.DoesNotContain("encore appliqu", harness.Surface.LastJson!, StringComparison.Ordinal);

        var result = harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.Applied, result.Kind);
        Assert.Equal(["applying", "applied"], phases);
        Assert.Equal("Modification appliquée", result.Title);
        Assert.Contains("Annuler disponible via l'Undo Revit.", result.Lines!, StringComparer.Ordinal);
        Assert.Contains("\"phase\":\"applied\"", harness.Surface.LastJson!, StringComparison.Ordinal);
        Assert.Contains("\"preview\":{", harness.Surface.LastJson!, StringComparison.Ordinal);
        Assert.DoesNotContain("sessionRef", harness.Surface.LastJson!, StringComparison.Ordinal);
        Assert.DoesNotContain("Trusted Revit preview", File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js")).Split("function renderGeneratedCSharpWritePhase")[1].Split("function setApprovalActionsEnabled")[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Applied_summary_includes_analysis_and_apply_durations()
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.ParameterFilter, Name = "Filtre" }],
            [new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit" }],
            [],
            """{"title":"Filtre"}""",
            otherDocumentsUnchanged: true,
            analysisMilliseconds: 45_200);
        var lines = preview.AppliedSummaryLines(840);
        Assert.Contains(lines, line => line.Contains("Analyse BIM-IT", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("45,2 s", StringComparison.Ordinal) || line.Contains("45.2 s", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Application au modèle", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("840 ms", StringComparison.Ordinal));
        Assert.Contains(
            "GetElapsedTime(analysisStartedTimestamp)",
            File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs")),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "analysisMilliseconds: life.EntryMilliseconds",
            File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs")),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Primary_assistant_surface_receives_applying_and_applied_phases()
    {
        var harness = Harness(primarySucceeds: true);
        var apply = new RecordingApply
        {
            Result = GeneratedCSharpWriteApproveApplyResult.Ok(
                ["1 filtre de vue créé", "Annuler disponible via l'Undo Revit."],
                GeneratedCSharpWriteService.ApplyTransactionName,
                "Committed",
                new string('a', 64)),
        };
        harness.Ui.BindGeneratedCSharpWriteApproveApply(apply);
        var phases = new List<string>();
        harness.Primary!.OnPublish = json =>
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("type", out var type)
                && type.GetString() == "generatedCSharpWritePhase"
                && document.RootElement.TryGetProperty("phase", out var phase))
            {
                phases.Add(phase.GetString() ?? "");
            }
        };

        Present(harness);
        Assert.Contains("renderReview", harness.Primary.LastJson!, StringComparison.Ordinal);
        Assert.Equal("{\"type\":\"clearReview\"}", harness.Surface.LastJson);

        var result = harness.Ui.Dispatch(RevItStub(), ApproveJson(harness.SessionRef), "doc-a");
        Assert.Equal(ApprovalUiDispatchKind.Applied, result.Kind);
        Assert.Equal(["applying", "applied"], phases);
        Assert.Contains("\"phase\":\"applied\"", harness.Primary.LastJson!, StringComparison.Ordinal);
        Assert.DoesNotContain("\"phase\":\"applied\"", harness.Surface.LastJson ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public void Primary_preview_reports_every_observed_element_including_ordinary_modifications()
    {
        // UI-1 regression: an ordinary modified element (here, a text note) must appear in the
        // primary summary exactly like a filter or a view template, not disappear from it.
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.ParameterFilter, Name = "Filtre" }],
            [
                new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit A" },
                new ObservedWriteObject { Kind = ObservedWriteKind.Element, Name = "Note 1", Category = "Notes textuelles" },
            ],
            [],
            """{"title":"Filtre","details":[{"label":"Murs correspondants","value":"18"},{"label":"Aspect","value":"rouge"}],"linked_source":"Architecture"}""",
            otherDocumentsUnchanged: true);

        Assert.Contains(preview.PrimaryLines, line => line.Contains("Créer 1 filtre", StringComparison.Ordinal));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Modifier 1 gabarit", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(preview.PrimaryLines, line => line.Contains("Notes textuelles", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("18", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("encore appliqué", StringComparison.Ordinal));
        Assert.DoesNotContain(preview.PrimaryLines, line => line.Contains("Aucun élément créé", StringComparison.Ordinal));
        Assert.Contains(preview.ImpactLines, line => line.Contains("Notes textuelles", StringComparison.Ordinal));
        Assert.Contains(preview.ProposedRows, row => row.Value.Contains("18", StringComparison.Ordinal));
    }

    private static HarnessState Harness(bool primarySucceeds = false)
    {
        var store = new EphemeralWriteIntentStore();
        var provider = new RevitLocalApprovalProviderStateMachine(store);
        var controller = new RevitLocalApprovalInteractionController(store, provider);
        var ui = new ApprovalUiRuntime();
        var gate = new ScriptedGate { PrimarySucceeds = primarySucceeds };
        var adapter = new RevitLocalApprovalPresentationAdapter(controller, ui, gate);
        ui.Attach(adapter, controller);
        var surface = new RecordingSurface();
        ui.RegisterSurface(surface);
        RecordingTarget? primary = null;
        if (primarySucceeds)
        {
            primary = new RecordingTarget();
            ui.RegisterPrimary(primary);
        }

        var created = store.TryCreateGeneratedCSharpWrite("instance-a", "doc-a", Intent([1, 2, 3, 4]));
        Assert.Equal(IntentStoreCreateStatus.Created, created.Status);
        return new HarnessState(store, provider, controller, ui, adapter, gate, surface, primary, created.IntentRef!, "");
    }

    private static void Present(HarnessState harness)
    {
        var presented = harness.Ui.PresentReviewAsync(harness.IntentRef, ControlledWriteIntentKind.GeneratedCSharpWrite, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        Assert.Equal(ApprovalReviewStatus.Started, presented.Status);
        harness.SessionRef = presented.SessionRef!;
    }

    private static object RevItStub() => new object();

    private static string ApproveJson(string sessionRef)
        => """{"type":"approveCurrent","sessionRef":""" + "\"" + sessionRef + "\"}";

    private static string RejectJson(string sessionRef)
        => """{"type":"rejectCurrent","sessionRef":""" + "\"" + sessionRef + "\"}";

    private static string DismissJson(string sessionRef)
        => """{"type":"dismissCurrent","sessionRef":""" + "\"" + sessionRef + "\"}";

    private static GeneratedCSharpWriteIntent Intent(byte[] assembly)
    {
        var preview = GeneratedWritePreviewBuilder.Build(
            [new ObservedWriteObject { Kind = ObservedWriteKind.ParameterFilter, Name = "Filtre" }],
            [new ObservedWriteObject { Kind = ObservedWriteKind.ViewTemplate, Name = "Gabarit" }],
            [],
            """{"title":"Filtre","details":[{"label":"Murs correspondants","value":"18"},{"label":"Aspect","value":"rouge"}],"linked_source":"Architecture"}""",
            otherDocumentsUnchanged: true);
        return new GeneratedCSharpWriteIntent
        {
            Source = "return 1;",
            SourceSha256 = new string('a', 64),
            AssemblyBytes = assembly,
            PolicyVersion = CompilerProtocol.GeneratedCSharpWritePolicyVersion,
            Api = new RevitApiIdentity("RevitAPI", "26.5.0.0", "none", 1),
            ChangeGeneration = 0,
            Context = GeneratedWriteContextFixtures.Snapshot(),
            ExpectedAdded = 1,
            ExpectedDeleted = 0,
            ScriptResult = "{}",
            Lines = preview.ToLines(),
            Preview = preview,
        };
    }

    private static int CountOccurrences(string source, string value)
    {
        var count = 0;
        for (var index = 0; (index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0; index += value.Length)
        {
            count++;
        }

        return count;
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

    private sealed class RecordingApply : IGeneratedCSharpWriteApproveApply
    {
        public int Calls { get; private set; }

        public string? LastDocumentId { get; private set; }

        public string? LastIntentRef { get; private set; }

        public GeneratedCSharpWriteApproveApplyResult Result { get; init; } =
            GeneratedCSharpWriteApproveApplyResult.Fail("none", "not configured");

        public Func<string, string, GeneratedCSharpWriteApproveApplyResult>? OnCall { get; init; }

        public GeneratedCSharpWriteApproveApplyResult ApplyApprovedLocally(string documentId, string intentRef, object revitApplication)
        {
            Calls++;
            LastDocumentId = documentId;
            LastIntentRef = intentRef;
            return OnCall?.Invoke(documentId, intentRef) ?? Result;
        }
    }

    private sealed class RecordingSurface : IApprovalPaneSurface
    {
        public string? LastJson { get; private set; }

        public Action<string>? OnPost { get; set; }

        public void BeginAfterShow()
        {
        }

        public void Post(string json)
        {
            LastJson = json;
            OnPost?.Invoke(json);
        }

        public void DisposeSurface()
        {
        }
    }

    private sealed class RecordingTarget : IApprovalPresentationTarget
    {
        public string? LastJson { get; private set; }

        public Action<string>? OnPublish { get; set; }

        public void Publish(string json)
        {
            LastJson = json;
            OnPublish?.Invoke(json);
        }

        public void Clear() => LastJson = "{\"type\":\"clearReview\"}";
    }

    private sealed class ScriptedGate : IApprovalRevitGate
    {
        public bool PrimarySucceeds { get; set; }

        public Task<ApprovalPresentationResult> InvokeAsync(
            CancellationToken cancellationToken,
            Func<string?, Func<bool>, Func<bool>, ApprovalPresentationResult> present)
        {
            return Task.FromResult(present(
                "doc-a",
                () => PrimarySucceeds,
                () => !PrimarySucceeds));
        }

        public Task<ApprovalUiDispatchResult> DispatchAsync(
            CancellationToken cancellationToken,
            Func<object?, string?, ApprovalUiDispatchResult> dispatch)
        {
            return Task.FromResult(dispatch(new object(), "doc-a"));
        }
    }

    private sealed class HarnessState(
        EphemeralWriteIntentStore store,
        RevitLocalApprovalProviderStateMachine provider,
        RevitLocalApprovalInteractionController controller,
        ApprovalUiRuntime ui,
        RevitLocalApprovalPresentationAdapter adapter,
        ScriptedGate gate,
        RecordingSurface surface,
        RecordingTarget? primary,
        string intentRef,
        string sessionRef)
    {
        public EphemeralWriteIntentStore Store { get; } = store;

        public RevitLocalApprovalProviderStateMachine Provider { get; } = provider;

        public RevitLocalApprovalInteractionController Controller { get; } = controller;

        public ApprovalUiRuntime Ui { get; } = ui;

        public RevitLocalApprovalPresentationAdapter Adapter { get; } = adapter;

        public ScriptedGate Gate { get; } = gate;

        public RecordingSurface Surface { get; } = surface;

        public RecordingTarget? Primary { get; } = primary;

        public string IntentRef { get; } = intentRef;

        public string SessionRef { get; set; } = sessionRef;
    }
}
