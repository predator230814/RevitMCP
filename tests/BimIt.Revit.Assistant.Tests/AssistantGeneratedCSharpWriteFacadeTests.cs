using System.Text.Json;
using System.Text.Json.Nodes;
using BimIt.Revit.Assistant.Patterns;
using BimIt.Revit.Assistant.Providers.GitHubCopilot;
using Microsoft.Extensions.AI;
using Xunit;

namespace BimIt.Revit.Assistant.Tests;

public sealed class AssistantGeneratedCSharpWriteFacadeTests
{
    private const string InstanceId = "revit-instance-trusted";

    private static readonly string[] ProductionWrites =
    [
        "revit_preview_parameter_updates",
        "revit_request_parameter_update_review",
        "revit_apply_parameter_updates",
        "revit_preview_mep_device_placements",
        "revit_request_mep_device_placement_review",
        "revit_apply_mep_device_placements",
        "revit_preview_room_pattern_placements",
    ];

    private static readonly string[] Hidden =
    [
        "shell",
        "runPython",
        "runCSharp",
        "executeRevitApi",
    ];

    [Fact]
    public void The_provider_sees_only_the_preview_write_tool_and_the_csharp_read_stays_a_read()
    {
        var session = new ScriptedSession();
        var reads = new AssistantMcpReadFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var writes = new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var tools = GitHubCopilotSessionBlueprint.CreateTools(
            reads,
            writes,
            new MepDevicePlacementProposalTool(session, InstanceId, new MepDevicePlacementProposalStore(), static () => null),
            new RoomPatternProposalTool(session, InstanceId, new RoomPatternStore(), static () => null),
            new BimItSkillTool(() => null));

        Assert.Equal(AssistantAgentTests.ExpectedGeneratedCSharpWrites, writes.Tools.Select(tool => tool.Name).ToArray());
        Assert.Equal(AssistantAgentTests.ExpectedGeneratedCSharpWrites, tools.Where(tool => tool is CopilotGeneratedCSharpWriteFunction).Select(tool => tool.Name).ToArray());
        Assert.Contains(reads.Tools, tool => tool.Name == "revit_run_csharp_query");
        Assert.DoesNotContain(writes.Tools, tool => tool.Name == "revit_run_csharp_query");
        Assert.Contains(tools, tool => tool is CopilotMcpReadFunction && tool.Name == "revit_run_csharp_query");

        foreach (var name in ProductionWrites.Concat(Hidden).Append("revit_apply_csharp_write"))
        {
            Assert.False(writes.IsExposed(name));
            Assert.False(reads.IsExposed(name));
            Assert.DoesNotContain(tools, tool => tool.Name == name);
        }

        var preview = Assert.Single(writes.Tools);
        Assert.Equal("revit_preview_csharp_write", preview.Name);
        Assert.Equal(["source"], preview.Properties.Order(StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("instance_id", preview.ProviderSchema.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("document_id", preview.ProviderSchema.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_model_cannot_substitute_instance_id_or_document_id()
    {
        var session = new ScriptedSession();
        var writes = new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var substituted = new Dictionary<string, object?>
        {
            ["source"] = "return 0;",
            ["instance_id"] = "other-instance",
            ["document_id"] = "other-document",
        };

        var preview = await writes.InvokeAsync("revit_preview_csharp_write", substituted, CancellationToken.None);
        var apply = await writes.InvokeAsync(
            "revit_apply_csharp_write",
            new Dictionary<string, object?> { ["intent_ref"] = "intent-1", ["document_id"] = "other-document", ["source"] = "return 1;" },
            CancellationToken.None);

        Assert.Equal(false, preview["ok"]);
        Assert.Equal("argument_not_allowed", preview["code"]);
        Assert.Equal(false, apply["ok"]);
        Assert.Equal("tool_not_allowed", apply["code"]);
        Assert.Empty(session.Calls);

        var accepted = await writes.InvokeAsync(
            "revit_preview_csharp_write",
            new Dictionary<string, object?> { ["source"] = "return 0;" },
            CancellationToken.None);
        Assert.Equal(true, accepted["ok"]);
        var previewCall = Assert.Single(session.Calls, call => call.Tool == "revit_preview_csharp_write");
        Assert.Equal(InstanceId, previewCall.Arguments["instance_id"]);
        Assert.Equal("doc-live", previewCall.Arguments["document_id"]);
        Assert.Equal("return 0;", previewCall.Arguments["source"]);
    }

    [Fact]
    public void Preview_reply_guidance_prioritizes_scope_and_risk_over_technical_counts()
    {
        var prompt = GitHubCopilotSessionBlueprint.SystemPrompt;
        Assert.Contains("shared by all instances of that type", prompt);
        Assert.Contains("Omit unchanged properties, including the type name", prompt);
        Assert.Contains("Preserve material warnings, creations, deletions", prompt);
        Assert.Contains("API totals and raw notifications exclusively in expandable technical details", prompt);
        Assert.Contains("script warnings and partial preview limits", prompt);
        Assert.Contains("including incomplete identification", prompt);
        Assert.Contains("Omit unrelated inventory totals", prompt);
        Assert.Contains("A request timeout does not establish expiration", prompt);
        Assert.Contains("built-in category and parameter identifiers", prompt);
        Assert.Contains("unique delimited prefix", prompt);
        Assert.Contains("full-sheet bounds are not a solid obstacle", prompt);
        Assert.Contains("Never infer a total affected count from a sample", prompt);
        Assert.DoesNotContain("Describe the summary.", prompt);
        Assert.DoesNotContain("Describe the returned lines to the person.", prompt);
    }

    [Fact]
    public void Failed_placement_is_not_an_invitation_to_approve_even_with_notifications()
    {
        var node = new JsonObject
        {
            ["presentation_status"] = "Delivered", ["added_count"] = 0, ["modified_count"] = 8, ["deleted_count"] = 0,
            ["lines"] = new JsonArray("Modification proposée", "Aucune modification à approuver.",
                "Aperçu partiel · certains effets restent indéterminés.", "Avertissement du script · Espace insuffisant",
                "Impact observé · notifications Revit, effets non confirmés", "Notifications de modification · vues · 8"),
        };
        var input = new Dictionary<string, object?> { ["result"] = node };
        var result = Assert.IsType<JsonObject>(AssistantGeneratedCSharpWriteFacade.ProjectPreviewForAssistant(input)["result"]);
        Assert.False(result["approval_required"]!.GetValue<bool>());
        var summary = result["summary"]!.GetValue<string>();
        Assert.StartsWith("Aucune modification à approuver.", summary);
        Assert.Contains("Espace insuffisant", summary);
        Assert.Contains("Aperçu partiel", summary);
        Assert.DoesNotContain("8", summary);
    }

    [Fact]
    public void Structural_preview_keeps_risks_separate_from_untrusted_claims_and_technical_counts()
    {
        var node = new JsonObject
        {
            ["presentation_status"] = "Requested", ["added_count"] = 125,
            ["modified_count"] = 1097, ["deleted_count"] = 2234,
            ["lines"] = new JsonArray("Modification proposée", "Mesuré · Lampes · Commentaires",
                "Impact indéterminé · signal Revit « Modifier 322 vues »", "Créer 125 éléments", "Supprimer 2234 éléments",
                "Avertissement du script · Vérifier les dépendances", "Détails proposés par le script · non vérifiés",
                "Opération: Créer 5 feuilles", "Placement: Une vue par feuille",
                "Impact observé · notifications Revit, effets non confirmés",
                "Notifications Revit · créations 125, modifications 1097, suppressions 2234",
                "322 vues modifiées", "2234 éléments supprimés", "Élément: Nom technique"),
        };
        var input = new Dictionary<string, object?> { ["result"] = node };
        string Summary() => Assert.IsType<JsonObject>(
            AssistantGeneratedCSharpWriteFacade.ProjectPreviewForAssistant(input)["result"])["summary"]!.GetValue<string>();
        var before = node.ToJsonString();
        var summary = Summary();
        Assert.Equal(before, node.ToJsonString());
        foreach (var text in new[] { "suppression", "Créations observées", "Commentaires", "Aperçu partiel",
                     "Vérifier les dépendances", "non vérifiés", "Créer 5 feuilles", "Une vue par feuille" })
        {
            Assert.Contains(text, summary);
        }
        foreach (var text in new[] { "125", "322", "1097", "2234", "vues modifiées", "Nom technique" })
        {
            Assert.DoesNotContain(text, summary);
        }

        node["presentation_status"] = "Delivered";
        node["lines"] = new JsonArray("Modification proposée", "Impact observé · notifications Revit, effets non confirmés",
            "2234 éléments supprimés");
        Assert.Contains("suppression", Summary());
        node["added_count"] = 0;
        node["deleted_count"] = 0;
        node["lines"] = new JsonArray("Modification proposée", "Impact observé · notifications Revit, effets non confirmés",
            "Notifications de modification · vues · 1097");
        Assert.Contains("sans modification de propriété confirmée", Summary());
        Assert.DoesNotContain("1097", Summary());
    }

    [Fact]
    public void Delivered_preview_keeps_proposal_and_warnings_but_leaves_sampling_in_the_card()
    {
        var lines = new JsonArray("Modification proposée", "Mesuré · Tags · Texte de l’étiquette (×8)",
            "Mesuré · Objet · Identifiant", "Impact indéterminé · signal Revit « Modifier 12 objets »",
            "Comparaison incomplète. Au plus 32 éléments examinés sur 193.",
            "Avertissement du script · Vérifier la phase", "Détails proposés par le script · non vérifiés",
            "Type conservé: Sample", "Paramètre de type: Code", "Valeur proposée: B",
            "Impact observé · notifications Revit, effets non confirmés",
            "Notifications Revit · créations 0, modifications 193, suppressions 0",
            "12 objets modifiés", "0 élément supprimé", "Contexte figé au preview");
        var node = new JsonObject { ["lines"] = lines, ["presentation_status"] = "Started" };
        var input = new Dictionary<string, object?> { ["result"] = node };
        string Summary() => Assert.IsType<JsonObject>(
            AssistantGeneratedCSharpWriteFacade.ProjectPreviewForAssistant(input)["result"])["summary"]!.GetValue<string>();
        var original = node.ToJsonString();
        var summary = Summary();
        Assert.Equal(original, node.ToJsonString());
        foreach (var kept in new[] { "plusieurs étiquettes", "Identifiant", "Vérifier la phase", "non vérifiés",
                     "Paramètre de type: Code", "Valeur proposée: B", "Contexte figé" })
        {
            Assert.Contains(kept, summary);
        }
        foreach (var omitted in new[] { "×8", "193", "32 éléments", "12 objets", "Type conservé", "incomplète" })
        {
            Assert.DoesNotContain(omitted, summary);
        }

        node["presentation_status"] = "Busy";
        Assert.DoesNotContain("193", Summary());
        node["presentation_status"] = "Started";
        lines[11] = "Notifications Revit · créations 0, modifications 193, suppressions 1";
        lines[12] = "1 élément supprimé";
        lines.RemoveAt(13);
        Assert.Contains("Risque de suppression", Summary());
        Assert.DoesNotContain("suppressions 1", Summary());
    }

    [Theory]
    [InlineData("Requested")]
    [InlineData("Delivered")]
    [InlineData("Unavailable")]
    public void Identification_limits_and_script_warnings_survive_without_modification_signals(string status)
    {
        var node = new JsonObject
        {
            ["presentation_status"] = status, ["added_count"] = 0, ["modified_count"] = 0, ["deleted_count"] = 2234,
            ["lines"] = new JsonArray("Modification proposée",
                "Suppressions détectées dans l’aperçu. Catégories identifiées dans l’aperçu · Murs. La portée exacte des suppressions est inconnue.",
                "Aperçu partiel · identification incomplète des éléments.", "Supprimer 2233 éléments",
                "Avertissement du script · Vérifier les dépendances", "Détails proposés par le script · non vérifiés",
                "Opération: Supprimer 95 feuilles", "Impact observé · notifications Revit, effets non confirmés",
                "2233 éléments supprimés", "Suppressions · Murs · 1"),
        };
        var input = new Dictionary<string, object?> { ["result"] = node };
        var summary = Assert.IsType<JsonObject>(
            AssistantGeneratedCSharpWriteFacade.ProjectPreviewForAssistant(input)["result"])["summary"]!.GetValue<string>();
        Assert.Contains("Murs", summary);
        Assert.Contains("portée exacte des suppressions est inconnue", summary);
        Assert.Contains("Aperçu partiel · identification incomplète", summary);
        Assert.Contains("Avertissement du script · Vérifier les dépendances", summary);
        Assert.Contains("Supprimer 95 feuilles", summary);
        Assert.DoesNotContain("223", summary);
        Assert.DoesNotContain("éléments associés", summary);
    }

    [Fact]
    public async Task A_successful_preview_is_projected_without_rollback_language()
    {
        var session = new ScriptedSession
        {
            PreviewJson = """
                {"status":"previewed","rolled_back":true,"transaction_status":"RolledBack","lines":["Créer 1 filtre de vue","Modifier 45 gabarits de vue"],"intent_ref":"intent-1"}
                """
        };
        var writes = new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var result = await writes.InvokeAsync(
            "revit_preview_csharp_write",
            new Dictionary<string, object?> { ["source"] = "return 0;" },
            CancellationToken.None);

        var projected = Assert.IsType<JsonObject>(result["result"]);
        Assert.Equal("preview_ready", projected["status"]!.GetValue<string>());
        Assert.True(projected["approval_required"]!.GetValue<bool>());
        Assert.Contains("Créer 1 filtre de vue", projected["summary"]!.GetValue<string>(), StringComparison.Ordinal);
        var text = projected.ToJsonString();
        Assert.DoesNotContain("rolled_back", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RolledBack", text, StringComparison.Ordinal);
        Assert.DoesNotContain("annul", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Voici la modification proposée. Examinez-la dans le volet d'approbation BIM-IT avant de l'appliquer.", GitHubCopilotSessionBlueprint.SystemPrompt, StringComparison.Ordinal);
        Assert.Equal("delivered", projected["presentation"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("Requested", "preview_requested", true, "requested")]
    [InlineData("Busy", "preview_not_presented", false, "busy")]
    [InlineData("Unavailable", "preview_not_presented", false, "unavailable")]
    public async Task Presentation_status_is_not_reported_as_a_delivered_approval_card(string presentation, string status, bool approvalRequired, string name)
    {
        var session = new ScriptedSession
        {
            PreviewJson = "{\"status\":\"previewed\",\"presentation_status\":\"" + presentation + "\",\"lines\":[\"Modifier 1 luminaire\"],\"intent_ref\":\"intent-1\"}"
        };
        var writes = new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var result = await writes.InvokeAsync(
            "revit_preview_csharp_write",
            new Dictionary<string, object?> { ["source"] = "return 0;" },
            CancellationToken.None);
        var projected = Assert.IsType<JsonObject>(result["result"]);
        Assert.Equal(status, projected["status"]!.GetValue<string>());
        Assert.Equal(approvalRequired, projected["approval_required"]!.GetValue<bool>());
        Assert.Equal(name, projected["presentation"]!.GetValue<string>());
        Assert.Equal("intent-1", projected["intent_ref"]!.GetValue<string>());
    }

    /// <summary>
    /// UI-1 regression, Assistant side. The legacy projection must pass every observed-impact line
    /// through verbatim: it must never re-derive its own "nothing changed" headline from a subset
    /// of the Addin's lines, so an ordinary element change (not only a filter or a view template)
    /// reaches the person exactly as BIM-IT reported it.
    /// </summary>
    [Fact]
    public async Task An_ordinary_element_impact_line_reaches_the_assistant_summary_unaltered()
    {
        var session = new ScriptedSession
        {
            PreviewJson = """
                {"status":"previewed","rolled_back":true,"transaction_status":"RolledBack","lines":["Modifier 3 Luminaires","Impact observé","3 Luminaires modifiés"],"intent_ref":"intent-1"}
                """
        };
        var writes = new AssistantGeneratedCSharpWriteFacade(session, InstanceId, ServerToolMetadata.Descriptors);
        var result = await writes.InvokeAsync(
            "revit_preview_csharp_write",
            new Dictionary<string, object?> { ["source"] = "return 0;" },
            CancellationToken.None);

        var projected = Assert.IsType<JsonObject>(result["result"]);
        var summary = projected["summary"]!.GetValue<string>();
        Assert.Contains("Luminaires", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("Aucun élément créé", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void A_source_that_is_too_long_stays_repairable_for_the_assistant()
    {
        using var details = JsonDocument.Parse("""{"actual_characters":8208,"max_characters":32000}""");
        var failed = new Dictionary<string, object?>
        {
            ["ok"] = false,
            ["code"] = "CSHARP_WRITE_SOURCE_TOO_LARGE",
            ["message"] = "The generated C# write source has 8208 characters. The maximum is 32000.",
            ["actual_characters"] = 8208,
            ["max_characters"] = 32000,
        };
        var outcome = AssistantGeneratedCSharpWriteFacade.ClassifyPreview(failed, out var failure);
        Assert.Equal(PreviewOutcome.Repairable, outcome);
        Assert.Contains("CSHARP_WRITE_SOURCE_TOO_LARGE", failure, StringComparison.Ordinal);
        Assert.Equal(8208, details.RootElement.GetProperty("actual_characters").GetInt32());
    }

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed class ScriptedSession : IAssistantToolSession
    {
        public string PreviewJson { get; init; } = """{"ok":true}""";

        public List<(string Tool, IReadOnlyDictionary<string, object?> Arguments)> Calls { get; } = [];

        public Task<AssistantMcpReadiness> InitializeAsync(CancellationToken cancellationToken)
            => Task.FromResult(new AssistantMcpReadiness(true, 0, [], null));

        public Task<AssistantToolCall> CallAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
        {
            Calls.Add((toolName, new Dictionary<string, object?>(arguments, StringComparer.Ordinal)));
            if (toolName == "revit_get_context")
            {
                return Task.FromResult(new AssistantToolCall(false, null, null, Json("{\"document\":{\"title\":\"Doc\",\"document_id\":\"doc-live\"},\"active_view\":null}")));
            }

            return Task.FromResult(new AssistantToolCall(false, null, null, Json(PreviewJson)));
        }
    }
}
