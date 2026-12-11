using System.IO;
using System.Text;
using System.Text.Json;

namespace BimIt.Revit.Addin.Assistant;

/// <summary>
/// Resolves the one Claude Desktop user file. A stale pre-migration file is not
/// the active file when the current install's data root is present. An
/// uncorrelated file is not written.
/// </summary>
internal static class ClaudeDesktopLocation
{
    public const string PackageFamily = "Claude_pzs8sxrjxfjjc";

    public const string ConfigFileName = "claude_desktop_config.json";

    public static (bool IsValid, string? ConfigPath, bool MayCreateFile, string Detail) Resolve(string? localAppData, string? roamingAppData)
    {
        if (!IsRoot(localAppData) || !IsRoot(roamingAppData))
        {
            return (false, null, false, "claude_config_ambiguous");
        }

        var local = Path.GetFullPath(localAppData!);
        var roaming = Path.GetFullPath(roamingAppData!);
        var dataDirectory = Path.Combine(local, "Claude-Data", PackageFamily);
        var dataFile = Path.Combine(dataDirectory, ConfigFileName);
        var packageDirectory = Path.Combine(local, "Packages", PackageFamily);
        var cacheDirectory = Path.Combine(packageDirectory, "LocalCache", "Roaming", "Claude");
        var cacheFile = Path.Combine(cacheDirectory, ConfigFileName);
        var roamingDirectory = Path.Combine(roaming, "Claude");
        var roamingFile = Path.Combine(roamingDirectory, ConfigFileName);
        var executable = Path.Combine(local, "Microsoft", "WindowsApps", "claude-desktop.exe");

        if (Directory.Exists(dataDirectory))
        {
            var exists = File.Exists(dataFile);
            return (true, dataFile, !exists, "");
        }

        var packageInstalled = Directory.Exists(packageDirectory);
        var roamingConfig = File.Exists(roamingFile);
        var cacheDirectoryExists = Directory.Exists(cacheDirectory);
        if (packageInstalled)
        {
            if (roamingConfig)
            {
                return (false, null, false, "claude_config_ambiguous");
            }

            if (cacheDirectoryExists)
            {
                var exists = File.Exists(cacheFile);
                return (true, cacheFile, !exists, "");
            }

            return (false, null, false, "claude_home_missing");
        }

        if (File.Exists(executable) && Directory.Exists(roamingDirectory))
        {
            var exists = File.Exists(roamingFile);
            return (true, roamingFile, !exists, "");
        }

        if (roamingConfig || File.Exists(cacheFile) || Directory.Exists(roamingDirectory) || cacheDirectoryExists)
        {
            return (false, null, false, "claude_config_ambiguous");
        }

        return (false, null, false, "claude_home_missing");
    }

    private static bool IsRoot(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['\r', '\n']) >= 0 || !Path.IsPathRooted(value))
        {
            return false;
        }

        try
        {
            Path.GetFullPath(value);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}

internal static class ClaudeDesktopPresence
{
    public static bool Probe()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
        {
            return false;
        }

        return File.Exists(Path.Combine(local, "Microsoft", "WindowsApps", "claude-desktop.exe"))
            || Directory.Exists(Path.Combine(local, "Packages", ClaudeDesktopLocation.PackageFamily));
    }
}

internal static class ClaudeDesktopConfig
{
    public const string ParentName = "mcpServers";

    private static readonly HashSet<string> AllowedKeys = new(StringComparer.Ordinal)
    {
        "command",
        "args",
        "type",
        "enabled",
        "disabled",
    };

    public static bool TryInspect(string text, McpExecutableResolution executable, out McpRegistrationFacts facts, out string detail)
    {
        facts = new McpRegistrationFacts();
        if (!JsonUserConfig.TryLocate(text, ParentName, CodexUserConfig.ServerId, out var site, out detail))
        {
            facts.Registration = "failed";
            facts.Detail = detail;
            return false;
        }

        if (!site.RootIsObject)
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            detail = "";
            return true;
        }

        using var document = JsonDocument.Parse(text);
        facts = Describe(document.RootElement, site, executable);
        detail = "";
        return true;
    }

    public static bool TryAppend(string text, string serverPath, out string updated, out string detail)
    {
        updated = text;
        if (!JsonUserConfig.IsSafeCommand(serverPath))
        {
            detail = "executable_rejected";
            return false;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            updated = JsonUserConfig.NewDocument(ParentName, CodexUserConfig.ServerId, serverPath);
            return CandidateMatches(updated, serverPath, out detail);
        }

        if (!JsonUserConfig.TryLocate(text, ParentName, CodexUserConfig.ServerId, out var site, out detail))
        {
            return false;
        }

        if (!JsonUserConfig.TryInsert(text, site, ParentName, CodexUserConfig.ServerId, serverPath, out updated, out detail))
        {
            return false;
        }

        return CandidateMatches(updated, serverPath, out detail);
    }

    public static bool TryUpdate(string text, string serverPath, out string updated, out string detail)
    {
        updated = text;
        if (!JsonUserConfig.TryLocate(text, ParentName, CodexUserConfig.ServerId, out var site, out detail))
        {
            return false;
        }

        if (!JsonUserConfig.TryReplaceCommand(text, site, serverPath, out updated, out detail))
        {
            return false;
        }

        return CandidateMatches(updated, serverPath, out detail);
    }

    private static bool CandidateMatches(string text, string serverPath, out string detail)
    {
        if (!TryInspect(text, McpExecutableResolution.Resolved(serverPath), out var facts, out detail) || facts.Registration != "configured")
        {
            detail = detail.Length == 0 ? "read_failed" : detail;
            return false;
        }

        detail = "";
        return true;
    }

    private static McpRegistrationFacts Describe(JsonElement root, JsonUserConfig.EditSite site, McpExecutableResolution executable)
    {
        var facts = new McpRegistrationFacts();
        if (!root.TryGetProperty(ParentName, out var parent))
        {
            return Missing(facts, executable);
        }

        if (parent.ValueKind != JsonValueKind.Object)
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        JsonElement? ours = null;
        foreach (var server in parent.EnumerateObject())
        {
            if (string.Equals(server.Name, CodexUserConfig.ServerId, StringComparison.Ordinal))
            {
                ours = server.Value;
                continue;
            }

            if (server.Value.ValueKind == JsonValueKind.Object && CommandIsOurs(server.Value))
            {
                facts.Registration = "conflict";
                facts.Detail = "duplicate_server";
                return facts;
            }
        }

        if (ours is null)
        {
            return Missing(facts, executable);
        }

        if (ours.Value.ValueKind != JsonValueKind.Object || !site.ServerIsObject)
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        var serverObject = ours.Value;
        foreach (var property in serverObject.EnumerateObject())
        {
            if (AllowedKeys.Contains(property.Name))
            {
                continue;
            }

            facts.Registration = "conflict";
            facts.Detail = property.Name switch
            {
                "env" => "env",
                "cwd" => "cwd",
                "url" or "headers" => "transport",
                _ => "ambiguous",
            };
            return facts;
        }

        if (serverObject.TryGetProperty("type", out var type)
            && (type.ValueKind != JsonValueKind.String || !string.Equals(type.GetString(), "stdio", StringComparison.Ordinal)))
        {
            facts.Registration = "conflict";
            facts.Detail = "transport";
            return facts;
        }

        if (!TryFlag(serverObject, "enabled", out var enabled, out var enabledOk)
            || !TryFlag(serverObject, "disabled", out var disabled, out var disabledOk)
            || !enabledOk
            || !disabledOk
            || (enabled == true && disabled == true))
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        if (enabled == false || disabled == true)
        {
            facts.Registration = "disabled";
            facts.Detail = "disabled";
            facts.CurrentPath = Command(serverObject);
            return facts;
        }

        if (serverObject.TryGetProperty("args", out var args) && !IsEmptyArray(args))
        {
            facts.Registration = "conflict";
            facts.Detail = "arguments";
            return facts;
        }

        var command = Command(serverObject);
        if (command is null || !IsOurExecutable(command))
        {
            facts.Registration = "conflict";
            facts.Detail = "foreign_command";
            return facts;
        }

        if (site.CommandCount != 1)
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        facts.CurrentPath = command;
        if (!executable.IsResolved || executable.Path is null || !JsonUserConfig.IsSafeCommand(executable.Path))
        {
            facts.Registration = "failed";
            facts.Detail = executable.Detail.Length == 0 ? "executable_rejected" : executable.Detail;
            return facts;
        }

        if (CodexUserConfig.SamePath(command, executable.Path))
        {
            facts.Registration = "configured";
            return facts;
        }

        facts.Registration = "outdated";
        facts.CanUpdate = true;
        return facts;
    }

    private static McpRegistrationFacts Missing(McpRegistrationFacts facts, McpExecutableResolution executable)
    {
        facts.Registration = "not_configured";
        facts.CanRegister = executable.IsResolved && executable.Path is not null && JsonUserConfig.IsSafeCommand(executable.Path);
        if (!executable.IsResolved || !facts.CanRegister)
        {
            facts.Registration = "failed";
            facts.Detail = executable.Detail.Length == 0 ? "executable_rejected" : executable.Detail;
            facts.CanRegister = false;
        }

        return facts;
    }

    private static bool TryFlag(JsonElement server, string name, out bool? value, out bool ok)
    {
        value = null;
        ok = true;
        if (!server.TryGetProperty(name, out var property))
        {
            return true;
        }

        if (property.ValueKind == JsonValueKind.True)
        {
            value = true;
            return true;
        }

        if (property.ValueKind == JsonValueKind.False)
        {
            value = false;
            return true;
        }

        ok = false;
        return false;
    }

    private static bool IsEmptyArray(JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 0;

    private static string? Command(JsonElement server) =>
        server.TryGetProperty("command", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool CommandIsOurs(JsonElement server)
    {
        var command = Command(server);
        return command is not null && IsOurExecutable(command);
    }

    private static bool IsOurExecutable(string command)
    {
        try
        {
            return string.Equals(Path.GetFileName(command.Trim()), CodexUserConfig.ExecutableFileName, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}

internal sealed class ClaudeDesktopView
{
    public string ServerId { get; init; } = CodexUserConfig.ServerId;

    public string Executable { get; init; } = "missing";

    public string Connection { get; init; } = "unknown";

    public string Registration { get; init; } = "not_configured";

    public string Detail { get; init; } = "";

    public string ClaudeDesktop { get; init; } = "not_detected";

    public bool CanRegister { get; init; }

    public bool CanUpdate { get; init; }

    public string? ResolvedPath { get; init; }

    public string? CurrentPath { get; init; }

    public string? ConfigPath { get; init; }

    public static ClaudeDesktopView NotRead() => new();

    public Dictionary<string, object?> ToSnapshot() => new()
    {
        ["serverId"] = ServerId,
        ["executable"] = Executable,
        ["connection"] = Connection,
        ["registration"] = Registration,
        ["detail"] = Detail,
        ["claudeDesktop"] = ClaudeDesktop,
        ["canRegister"] = CanRegister,
        ["canUpdate"] = CanUpdate,
        ["resolvedPath"] = ResolvedPath,
        ["currentPath"] = CurrentPath,
        ["configPath"] = ConfigPath,
    };
}

internal sealed class ClaudeDesktopRegistration
{
    private readonly Func<string?> _localAppData;
    private readonly Func<string?> _roamingAppData;
    private readonly Func<McpExecutableResolution> _executable;
    private readonly Func<bool> _presence;

    public ClaudeDesktopRegistration(
        Func<string?> localAppData,
        Func<string?> roamingAppData,
        Func<McpExecutableResolution> executable,
        Func<bool> presence)
    {
        _localAppData = localAppData;
        _roamingAppData = roamingAppData;
        _executable = executable;
        _presence = presence;
    }

    public static ClaudeDesktopRegistration ForHost(string? addinAssemblyPath) => new(
        () => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        () => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        () => McpServerExecutable.Resolve(addinAssemblyPath),
        ClaudeDesktopPresence.Probe);

    public ClaudeDesktopView Inspect() => Run("inspect", null);

    public ClaudeDesktopView Register() => Run("register", null);

    public ClaudeDesktopView Update(ClaudeDesktopView shown) => Run("update", shown);

    private ClaudeDesktopView Run(string action, ClaudeDesktopView? shown)
    {
        var present = _presence();
        var executable = _executable();
        var location = ClaudeDesktopLocation.Resolve(_localAppData(), _roamingAppData());
        if (!location.IsValid || location.ConfigPath is null)
        {
            return View("failed", location.Detail, false, false, null, null, executable, present);
        }

        var path = location.ConfigPath;
        if (!File.Exists(path))
        {
            if (!Ready(executable))
            {
                return View("failed", executable.Detail.Length == 0 ? "executable_rejected" : executable.Detail, false, false, path, null, executable, present);
            }

            if (action != "register")
            {
                return View("not_configured", "", true, false, path, null, executable, present);
            }

            return Create(path, location.MayCreateFile, executable, present);
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (IOException)
        {
            return View("failed", "file_locked", false, false, path, null, executable, present);
        }
        catch (UnauthorizedAccessException)
        {
            return View("failed", "file_locked", false, false, path, null, executable, present);
        }

        if (bytes.Length > JsonUserConfig.MaxBytes)
        {
            return View("failed", "too_large", false, false, path, null, executable, present);
        }

        if (!TryDecode(bytes, out var text, out var bom))
        {
            return View("failed", "unsupported_syntax", false, false, path, null, executable, present);
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            if (!Ready(executable))
            {
                return View("failed", executable.Detail.Length == 0 ? "executable_rejected" : executable.Detail, false, false, path, null, executable, present);
            }

            if (action != "register")
            {
                return View("not_configured", "", true, false, path, null, executable, present);
            }

            if (!ClaudeDesktopConfig.TryAppend("", executable.Path!, out var document, out var emptyEdit))
            {
                return View("failed", emptyEdit, false, false, path, null, executable, present);
            }

            var created = Encode(document, bom);
            if (!McpConfigFile.TryReplace(path, bytes, created, out var emptyDetail))
            {
                return View("failed", emptyDetail.Length == 0 ? "write_failed" : emptyDetail, false, false, path, null, executable, present);
            }

            return ReadBack(path, created, executable, present);
        }

        if (!ClaudeDesktopConfig.TryInspect(text, executable, out var facts, out var parseDetail))
        {
            return View("failed", parseDetail, false, false, path, null, executable, present);
        }

        var readOnly = action == "inspect"
            || (action == "register" && facts.Registration != "not_configured")
            || (action == "update" && facts.Registration != "outdated");
        if (readOnly)
        {
            return FromFacts(facts, path, executable, present);
        }

        if (action == "update" && (shown is null || !ShowsSameEdit(shown, facts, executable.Path, path)))
        {
            return FromFacts(facts, path, executable, present);
        }

        if (!executable.IsResolved || executable.Path is null)
        {
            return View("failed", executable.Detail, false, false, path, facts.CurrentPath, executable, present);
        }

        var edited = action == "register"
            ? ClaudeDesktopConfig.TryAppend(text, executable.Path, out var updated, out var editDetail)
            : ClaudeDesktopConfig.TryUpdate(text, executable.Path, out updated, out editDetail);
        if (!edited)
        {
            return View("failed", editDetail, false, false, path, facts.CurrentPath, executable, present);
        }

        var next = Encode(updated, bom);
        if (next.AsSpan().SequenceEqual(bytes))
        {
            return FromFacts(facts, path, executable, present);
        }

        if (next.Length > JsonUserConfig.MaxBytes)
        {
            return View("failed", "too_large", false, false, path, facts.CurrentPath, executable, present);
        }

        if (!McpConfigFile.TryReplace(path, bytes, next, out var replaceDetail))
        {
            return View("failed", replaceDetail, false, false, path, facts.CurrentPath, executable, present);
        }

        return ReadBack(path, next, executable, present);
    }

    private ClaudeDesktopView Create(string path, bool mayCreate, McpExecutableResolution executable, bool present)
    {
        if (!mayCreate || !executable.IsResolved || executable.Path is null || !JsonUserConfig.IsSafeCommand(executable.Path))
        {
            var reason = !mayCreate ? "claude_home_missing" : executable.Detail == "" ? "executable_rejected" : executable.Detail;
            return View("failed", reason, false, false, path, null, executable, present);
        }

        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return View("failed", "claude_home_missing", false, false, null, null, executable, present);
        }

        if (!ClaudeDesktopConfig.TryAppend("", executable.Path, out var document, out var detail))
        {
            return View("failed", detail, false, false, path, null, executable, present);
        }

        var created = Encode(document, bom: false);
        if (!McpConfigFile.TryCreateNew(path, created, out var createdDetail))
        {
            return View("failed", createdDetail, false, false, path, null, executable, present);
        }

        return ReadBack(path, created, executable, present);
    }

    private ClaudeDesktopView ReadBack(string path, byte[] expected, McpExecutableResolution executable, bool present)
    {
        byte[] after;
        try
        {
            after = File.ReadAllBytes(path);
        }
        catch (IOException)
        {
            return View("failed", "write_failed", false, false, path, null, executable, present);
        }
        catch (UnauthorizedAccessException)
        {
            return View("failed", "file_locked", false, false, path, null, executable, present);
        }

        if (!after.AsSpan().SequenceEqual(expected) || !TryDecode(after, out var text, out _))
        {
            return View("failed", "concurrent_modification", false, false, path, null, executable, present);
        }

        if (!ClaudeDesktopConfig.TryInspect(text, executable, out var facts, out var detail) || facts.Registration != "configured")
        {
            return View("failed", detail.Length == 0 ? "read_failed" : detail, false, false, path, facts.CurrentPath, executable, present);
        }

        return FromFacts(facts, path, executable, present);
    }

    private static bool Ready(McpExecutableResolution executable) =>
        executable.IsResolved && executable.Path is not null && JsonUserConfig.IsSafeCommand(executable.Path);

    private static bool ShowsSameEdit(ClaudeDesktopView shown, McpRegistrationFacts facts, string? resolvedPath, string configPath) =>
        shown.Registration == "outdated"
        && shown.CanUpdate
        && string.Equals(shown.ConfigPath, configPath, StringComparison.OrdinalIgnoreCase)
        && string.Equals(shown.CurrentPath, facts.CurrentPath, StringComparison.Ordinal)
        && string.Equals(shown.ResolvedPath, resolvedPath, StringComparison.Ordinal);

    private static ClaudeDesktopView FromFacts(McpRegistrationFacts facts, string configPath, McpExecutableResolution executable, bool present)
        => View(facts.Registration, facts.Detail, facts.CanRegister, facts.CanUpdate, configPath, facts.CurrentPath, executable, present);

    private static ClaudeDesktopView View(
        string registration,
        string detail,
        bool canRegister,
        bool canUpdate,
        string? configPath,
        string? currentPath,
        McpExecutableResolution executable,
        bool present)
        => new()
        {
            Executable = executable.Kind,
            Registration = registration,
            Detail = detail,
            CanRegister = canRegister,
            CanUpdate = canUpdate,
            ResolvedPath = executable.IsResolved ? executable.Path : null,
            CurrentPath = currentPath,
            ConfigPath = configPath,
            ClaudeDesktop = present ? "detected" : "not_detected",
            Connection = "unknown",
        };

    private static byte[] Encode(string text, bool bom)
    {
        var body = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);
        if (!bom)
        {
            return body;
        }

        var bytes = new byte[body.Length + 3];
        bytes[0] = 0xEF;
        bytes[1] = 0xBB;
        bytes[2] = 0xBF;
        body.CopyTo(bytes, 3);
        return bytes;
    }

    private static bool TryDecode(byte[] bytes, out string text, out bool bom)
    {
        bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var start = bom ? 3 : 0;
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes, start, bytes.Length - start);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = "";
            return false;
        }
    }
}
