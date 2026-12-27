using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BimIt.Revit.Assistant.Ipc;

/// <summary>
/// Settings → Skills over the Assistant pipe. The WebView never sends a path. Only the add-in adds one, from a native
/// folder picker, for <c>previewLink</c> and <c>previewImport</c>. The view sent back carries Skill names, descriptions, source
/// badges, hashes, status, and bounded package text. Only a versioned ordinal selects a companion file.
/// </summary>
public static partial class AssistantSkillsIpc
{
    public const int MaxKeyLength = 160;

    public const int MaxViewCharacters = 230_000;

    public const int MaxSkills = 200;

    // Mirrors SkillLimits.MaxFiles without adding a registry dependency to the add-in.
    public const int MaxFiles = 128;

    public const int MaxSources = 12;

    public const int MaxDetailCharacters = 131_072;

    public const int MaxDescriptionCharacters = 1_024;

    public const int MaxDiagnosticCharacters = 400;

    public static readonly string[] Actions =
        ["list", "reload", "detail", "enable", "disable", "openCustomFolder", "previewLink", "removeSource", "previewImport",
            "confirmLink", "confirmImport", "cancelPreview", "resolve", "next"];

    public static readonly string[] Statuses = ["ready", "disabled", "invalid", "conflict", "unavailable"];

    public static readonly string[] Sources = ["built_in", "custom", "external"];

    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string SerializeRequest(Request request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return JsonSerializer.Serialize(request, Options);
    }

    public static bool TryParseRequest(string? json, out Request request)
    {
        request = new Request();
        if (string.IsNullOrWhiteSpace(json) || json.Length > 2_000)
        {
            return false;
        }

        try
        {
            var body = JsonSerializer.Deserialize<Request>(json, Options);
            if (body is null || body.Action is null || !Actions.Contains(body.Action, StringComparer.Ordinal))
            {
                return false;
            }

            var needsKey = body.Action is "detail" or "enable" or "disable" or "confirmImport" or "resolve";
            var needsToken = body.Action is "confirmLink" or "confirmImport" or "cancelPreview" or "resolve" or "next";
            var needsSource = body.Action is "removeSource";
            var needsPath = body.Action is "previewLink" or "previewImport";
            if (needsToken != (body.Token is not null) || (body.Token is not null && !IsToken(body.Token))
                || needsKey != (body.Key is not null)
                || needsSource != (body.SourceId is not null)
                || needsPath != (body.Path is not null)
                || (body.Selector is not null && (body.Action != "detail" || !IsSelector(body.Selector))))
            {
                return false;
            }

            if (body.Key is not null && !IsKey(body.Key))
            {
                return false;
            }

            if (body.SourceId is not null && !ExternalSourceId().IsMatch(body.SourceId))
            {
                return false;
            }

            if (body.Path is not null
                && (body.Path.Length > AssistantIpc.MaxDocumentPathLength
                    || body.Path.Any(char.IsControl)
                    || !Path.IsPathFullyQualified(body.Path)))
            {
                return false;
            }

            request = body;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static string? SerializeView(View view)
    {
        ArgumentNullException.ThrowIfNull(view);
        var json = JsonSerializer.Serialize(view, Options);
        return TryParseView(json, out _) ? json : null;
    }

    public static bool TryParseView(string? json, out JsonElement view)
    {
        view = default;
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxViewCharacters)
        {
            return false;
        }

        try
        {
            var body = JsonSerializer.Deserialize<View>(json, Options);
            if (body is null
                || body.Skills is null
                || body.Sources is null
                || (body.Next is not null && !IsToken(body.Next))
                || (body.Preview is not null && !IsPreview(body.Preview))
                || body.Skills.Count > MaxSkills
                || body.Sources.Count > MaxSources
                || !IsSafeLine(body.Message, MaxDiagnosticCharacters)
                || !IsSafeLine(body.Diagnostic, MaxDiagnosticCharacters)
                || body.Skills.Any(skill => !IsSkill(skill))
                || body.Sources.Any(source => !IsSource(source))
                || body.Skills.Select(skill => skill.Key).Distinct(StringComparer.Ordinal).Count() != body.Skills.Count
                || (body.Detail is not null && !IsDetail(body.Detail)))
            {
                return false;
            }

            view = JsonSerializer.SerializeToElement(body, Options);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool IsKey(string? key)
    {
        return key is { Length: <= MaxKeyLength } && SkillKey().IsMatch(key);
    }

    /// <summary>A display line that cannot carry a drive or UNC path.</summary>
    public static bool IsSafeLine(string? text, int maxLength)
    {
        return text is null
            || (text.Length <= maxLength
                && !text.Any(char.IsControl)
                && !text.Contains(":\\", StringComparison.Ordinal)
                && !text.Contains("\\\\", StringComparison.Ordinal));
    }

    private static bool IsToken(string value) => value.Length == 64 && Sha256().IsMatch(value);

    private static bool IsPreview(PreviewView preview) =>
        (preview.Token is null ? !string.IsNullOrWhiteSpace(preview.Problem) : IsToken(preview.Token))
        && IsSafeLine(preview.Problem, MaxDiagnosticCharacters)
        && preview.Items is { Count: <= 64 }
        && (!preview.Single || preview.Items.Count == 1)
        && (preview.Token is null || (preview.Items.Count > 0 && preview.Problem is null))
        && preview.Items.All(item => item is not null && IsKey(item.Key)
            && !string.IsNullOrWhiteSpace(item.Name) && IsSafeLine(item.Name, 80)
            && IsSafeLine(item.Problem, MaxDiagnosticCharacters))
        && preview.Items.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count() == preview.Items.Count;

    private static bool IsSkill(SkillView skill)
    {
        return skill is not null && IsKey(skill.Key)
            && (skill.Status == "conflict" ? skill.GroupVersion is not null && IsToken(skill.GroupVersion) : skill.GroupVersion is null)
            && IsSafeLine(skill.Name, 80) && !string.IsNullOrWhiteSpace(skill.Name)
            && IsSafeLine(skill.Description, MaxDescriptionCharacters) && skill.Description is not null
            && Sources.Contains(skill.Source, StringComparer.Ordinal)
            && IsSafeLine(skill.SourceId, 40) && !string.IsNullOrWhiteSpace(skill.SourceId)
            && IsSafeLine(skill.SourceLabel, 120) && !string.IsNullOrWhiteSpace(skill.SourceLabel)
            && Statuses.Contains(skill.Status, StringComparer.Ordinal)
            && (skill.Sha256 is null || Sha256().IsMatch(skill.Sha256))
            && IsSafeLine(skill.Diagnostic, MaxDiagnosticCharacters)
            && IsFileList(skill.Files);
    }

    private static bool IsSource(SourceView source)
    {
        return source is not null && IsSafeLine(source.Id, 40) && !string.IsNullOrWhiteSpace(source.Id)
            && Sources.Contains(source.Kind, StringComparer.Ordinal)
            && IsSafeLine(source.Label, 120) && !string.IsNullOrWhiteSpace(source.Label)
            && Statuses.Contains(source.Status, StringComparer.Ordinal)
            && source.SkillCount is >= 0 and <= 64
            && IsSafeLine(source.Diagnostic, MaxDiagnosticCharacters)
            && (!source.Removable || source.Kind == "external");
    }

    private static bool IsDetail(DetailView detail)
    {
        return IsKey(detail.Key)
            && (detail.Selector is null || (IsSelector(detail.Selector)
                && (detail.Content is null || (detail.Selector.Sha256 == detail.Sha256 && detail.Selector.Index < detail.Files?.Count))))
            && IsSafeLine(detail.Name, 80)
            && (detail.Source is null || Sources.Contains(detail.Source, StringComparer.Ordinal))
            && (detail.Sha256 is null || Sha256().IsMatch(detail.Sha256))
            && (detail.Content is null || detail.Content.Length <= MaxDetailCharacters)
            && IsSafeLine(detail.Message, MaxDiagnosticCharacters)
            && IsFileList(detail.Files);
    }

    private static bool IsFileList(List<string>? files) =>
        files is not null && files.Count <= MaxFiles && files.All(file => IsSafeLine(file, 200));

    private static bool IsSelector(FileSelector selector) =>
        selector.Index is >= 0 and < MaxFiles && selector.Sha256 is { Length: 64 } && Sha256().IsMatch(selector.Sha256);

    [GeneratedRegex(@"^(?:built-in|custom|external-[0-9a-f]{12})/(?:[a-z0-9-]{1,64}|#[0-9a-f]{12})\z")]
    private static partial Regex SkillKey();

    [GeneratedRegex("^external-[0-9a-f]{12}$")]
    private static partial Regex ExternalSourceId();

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256();

    public sealed record FileSelector([property: JsonRequired] string Sha256, [property: JsonRequired] int Index);

    public sealed class Request
    {
        public string? Action { get; set; }

        public FileSelector? Selector { get; set; }

        public string? Key { get; set; }

        public string? SourceId { get; set; }

        public string? Path { get; set; }

        public string? Token { get; set; }
    }

    public sealed record Candidate(string Key, string Name, string? Problem, bool Conflict);
    public sealed record PreviewView(string? Token, bool Import, bool Single, List<Candidate> Items, string? Problem);

    public sealed class View
    {
        public bool Reloaded { get; set; }

        public string? Next { get; set; }

        public PreviewView? Preview { get; set; }

        public List<SkillView>? Skills { get; set; }

        public List<SourceView>? Sources { get; set; }

        public DetailView? Detail { get; set; }

        public string? Message { get; set; }

        public bool IsError { get; set; }

        public string? Diagnostic { get; set; }
    }

    public sealed class SkillView
    {
        public string? GroupVersion { get; set; }

        public string? Key { get; set; }

        public string? Name { get; set; }

        public string? Description { get; set; }

        public string? Source { get; set; }

        public string? SourceId { get; set; }

        public string? SourceLabel { get; set; }

        public bool Enabled { get; set; }

        public string? Status { get; set; }

        public string? Sha256 { get; set; }

        public string? Diagnostic { get; set; }

        public List<string>? Files { get; set; }
    }

    public sealed class SourceView
    {
        public string? Id { get; set; }

        public string? Kind { get; set; }

        public string? Label { get; set; }

        public string? Status { get; set; }

        public int SkillCount { get; set; }

        public string? Diagnostic { get; set; }

        public bool Single { get; set; }

        public bool Removable { get; set; }
    }

    public sealed class DetailView
    {
        public FileSelector? Selector { get; set; }

        public string? Key { get; set; }

        public string? Name { get; set; }

        public string? Source { get; set; }

        public string? Sha256 { get; set; }

        public string? Content { get; set; }

        public bool Truncated { get; set; }

        public string? Message { get; set; }

        public List<string>? Files { get; set; }
    }
}
