using System.IO;
using System.Text;

namespace BimIt.Revit.Addin.Assistant;

internal readonly record struct McpExecutableResolution(string Kind, string? Path)
{
    public bool IsResolved => Kind == "resolved" && !string.IsNullOrWhiteSpace(Path);

    public string Detail => Kind switch
    {
        "rejected" => "executable_rejected",
        "resolved" => "",
        _ => "executable_missing",
    };

    public static McpExecutableResolution Resolved(string path) => new("resolved", path);

    public static McpExecutableResolution Missing() => new("missing", null);

    public static McpExecutableResolution Rejected() => new("rejected", null);
}

internal static class McpServerExecutable
{
    public static McpExecutableResolution FromLocatedPath(string? located)
    {
        if (string.IsNullOrWhiteSpace(located))
        {
            return McpExecutableResolution.Missing();
        }

        if (!string.Equals(Path.GetFileName(located), CodexUserConfig.ExecutableFileName, StringComparison.OrdinalIgnoreCase))
        {
            return McpExecutableResolution.Rejected();
        }

        if (!File.Exists(located))
        {
            return McpExecutableResolution.Missing();
        }

        try
        {
            var full = Path.GetFullPath(located);
            return CodexUserConfig.IsSafeLiteral(full)
                ? McpExecutableResolution.Resolved(full)
                : McpExecutableResolution.Rejected();
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return McpExecutableResolution.Rejected();
        }
    }

    public static McpExecutableResolution Resolve(string? addinAssemblyPath)
    {
        var assistant = AssistantDeployment.FindAssistant(addinAssemblyPath);
        if (assistant is null)
        {
            return McpExecutableResolution.Missing();
        }

        return FromLocatedPath(AssistantDeployment.FindServer(assistant));
    }
}

internal readonly record struct CodexHome(bool IsValid, string? ConfigPath, bool MayCreateDirectory, string Detail)
{
    public static CodexHome Resolve(string? variable, string userProfile)
    {
        if (variable is not null)
        {
            if (!IsExistingDirectory(variable))
            {
                return new CodexHome(false, null, false, "codex_home_invalid");
            }

            return new CodexHome(true, Path.Combine(Path.GetFullPath(variable), "config.toml"), false, "");
        }

        if (string.IsNullOrWhiteSpace(userProfile)
            || userProfile.IndexOfAny(['\r', '\n']) >= 0
            || !Path.IsPathRooted(userProfile))
        {
            return new CodexHome(false, null, false, "codex_home_invalid");
        }

        return new CodexHome(true, Path.Combine(userProfile, ".codex", "config.toml"), true, "");
    }

    private static bool IsExistingDirectory(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['\r', '\n']) >= 0 || !Path.IsPathRooted(value))
        {
            return false;
        }

        var root = Path.GetPathRoot(value);
        if (string.IsNullOrEmpty(root))
        {
            return false;
        }

        if (value.Length > root.Length && value[root.Length..].Contains(':'))
        {
            return false;
        }

        try
        {
            return Directory.Exists(Path.GetFullPath(value));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }
}

internal static class McpClientPresence
{
    public static (bool ChatGpt, bool Codex) Probe()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var windowsApps = Path.Combine(local, "Microsoft", "WindowsApps");
        var chatGpt = File.Exists(Path.Combine(windowsApps, "chatgpt-desktop.exe"));
        var codex = File.Exists(Path.Combine(roaming, "npm", "codex.cmd"))
            || File.Exists(Path.Combine(roaming, "npm", "codex.ps1"))
            || File.Exists(Path.Combine(windowsApps, "codex.exe"));
        return (chatGpt, codex);
    }
}

internal static class McpConfigFile
{
    public static bool TryReplace(string path, byte[] expected, byte[] updated, out string detail)
    {
        detail = "write_failed";
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        FileStream? locked = null;
        try
        {
            try
            {
                locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            }
            catch (FileNotFoundException)
            {
                detail = "concurrent_modification";
                return false;
            }
            catch (IOException)
            {
                detail = "file_locked";
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                detail = "file_locked";
                return false;
            }

            using var memory = new MemoryStream();
            locked.CopyTo(memory);
            var current = memory.ToArray();
            if (!current.AsSpan().SequenceEqual(expected))
            {
                detail = "concurrent_modification";
                return false;
            }

            using (var temp = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                temp.Write(updated, 0, updated.Length);
                temp.Flush(flushToDisk: true);
            }

            locked.Dispose();
            locked = null;
            try
            {
                // The exclusive lock is already released. File.Replace is the next call.
                // NTFS readers see the old file or the new file. Another writer in that gap can lose.
                File.Replace(temporary, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            byte[] after;
            try
            {
                after = File.ReadAllBytes(path);
            }
            catch (IOException)
            {
                detail = "write_failed";
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                detail = "file_locked";
                return false;
            }

            if (after.AsSpan().SequenceEqual(updated))
            {
                detail = "";
                return true;
            }

            detail = after.AsSpan().SequenceEqual(expected) ? "write_failed" : "concurrent_modification";
            return false;
        }
        finally
        {
            locked?.Dispose();
            try
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    public static bool TryCreateNew(string path, byte[] content, out string detail)
    {
        detail = "write_failed";
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return false;
        }

        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var temp = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                temp.Write(content, 0, content.Length);
                temp.Flush(flushToDisk: true);
            }

            File.Move(temporary, path);
            var after = File.ReadAllBytes(path);
            if (!after.AsSpan().SequenceEqual(content))
            {
                detail = "concurrent_modification";
                return false;
            }

            detail = "";
            return true;
        }
        catch (IOException)
        {
            detail = File.Exists(path) ? "concurrent_modification" : "write_failed";
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            detail = "file_locked";
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}

internal sealed class McpClientView
{
    public string ServerId { get; init; } = CodexUserConfig.ServerId;

    public string Executable { get; init; } = "missing";

    public string Connection { get; init; } = "unknown";

    public string Registration { get; init; } = "not_configured";

    public string Detail { get; init; } = "";

    public string ChatGpt { get; init; } = "not_detected";

    public string Codex { get; init; } = "not_detected";

    public bool CanRegister { get; init; }

    public bool CanUpdate { get; init; }

    public string? ResolvedPath { get; init; }

    public string? CurrentPath { get; init; }

    public string? CurrentCwd { get; init; }

    public string? ResolvedCwd { get; init; }

    public static McpClientView NotRead() => new();

    public Dictionary<string, object?> ToSnapshot() => new()
    {
        ["serverId"] = ServerId,
        ["executable"] = Executable,
        ["connection"] = Connection,
        ["registration"] = Registration,
        ["detail"] = Detail,
        ["chatgptDesktop"] = ChatGpt,
        ["codex"] = Codex,
        ["canRegister"] = CanRegister,
        ["canUpdate"] = CanUpdate,
        ["resolvedPath"] = ResolvedPath,
        ["currentPath"] = CurrentPath,
        ["currentCwd"] = CurrentCwd,
        ["resolvedCwd"] = ResolvedCwd,
    };
}

internal sealed class McpClientRegistration
{
    private readonly Func<string?> _codexHome;
    private readonly Func<string> _userProfile;
    private readonly Func<McpExecutableResolution> _executable;
    private readonly Func<(bool ChatGpt, bool Codex)> _presence;

    public McpClientRegistration(
        Func<string?> codexHome,
        Func<string> userProfile,
        Func<McpExecutableResolution> executable,
        Func<(bool ChatGpt, bool Codex)> presence)
    {
        _codexHome = codexHome;
        _userProfile = userProfile;
        _executable = executable;
        _presence = presence;
    }

    public static McpClientRegistration ForHost(string? addinAssemblyPath) => new(
        () => Environment.GetEnvironmentVariable("CODEX_HOME"),
        () => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        () => McpServerExecutable.Resolve(addinAssemblyPath),
        McpClientPresence.Probe);

    public McpClientView Inspect() => Run("inspect", null);

    public McpClientView Register() => Run("register", null);

    public McpClientView Update(McpClientView shown) => Run("update", shown);

    private McpClientView Run(string action, McpClientView? shown)
    {
        var presence = _presence();
        var executable = _executable();
        var home = CodexHome.Resolve(_codexHome(), _userProfile());
        if (!home.IsValid || home.ConfigPath is null)
        {
            return View("failed", "codex_home_invalid", false, false, null, executable, presence);
        }

        var path = home.ConfigPath;
        if (!File.Exists(path))
        {
            if (action != "register")
            {
                return View("not_configured", "", executable.IsResolved && CodexUserConfig.IsSafeLiteral(executable.Path!), false, null, executable, presence);
            }

            if (!executable.IsResolved || !CodexUserConfig.IsSafeLiteral(executable.Path!))
            {
                return View("failed", executable.Detail == "" ? "executable_rejected" : executable.Detail, false, false, null, executable, presence);
            }

            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                if (!home.MayCreateDirectory || string.IsNullOrEmpty(directory))
                {
                    return View("failed", "codex_home_invalid", false, false, null, executable, presence);
                }

                Directory.CreateDirectory(directory);
            }

            var created = Encode(CodexUserConfig.NewDocument(executable.Path!), bom: false);
            if (!McpConfigFile.TryCreateNew(path, created, out var createdDetail))
            {
                return View("failed", createdDetail, false, false, null, executable, presence);
            }

            return ReadBack(path, created, executable, presence);
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (IOException)
        {
            return View("failed", "file_locked", false, false, null, executable, presence);
        }
        catch (UnauthorizedAccessException)
        {
            return View("failed", "file_locked", false, false, null, executable, presence);
        }

        if (bytes.Length > CodexUserConfig.MaxBytes)
        {
            return View("failed", "too_large", false, false, null, executable, presence);
        }

        if (!TryDecode(bytes, out var text, out var bom))
        {
            return View("failed", "unsupported_syntax", false, false, null, executable, presence);
        }

        if (!CodexUserConfig.TryInspect(text, executable, out var facts, out var parseDetail))
        {
            return View("failed", parseDetail, false, false, null, executable, presence);
        }

        var readOnly = action == "inspect"
            || (action == "register" && facts.Registration != "not_configured")
            || (action == "update" && facts.Registration != "outdated");
        if (readOnly)
        {
            return FromFacts(facts, executable, presence);
        }

        if (action == "update" && (shown is null || !ShowsSameEdit(shown, facts, executable.Path)))
        {
            return FromFacts(facts, executable, presence);
        }

        if (!executable.IsResolved || executable.Path is null)
        {
            return View("failed", executable.Detail, false, false, facts.CurrentPath, executable, presence);
        }

        string updated;
        string editDetail;
        var edited = action == "register"
            ? CodexUserConfig.TryAppend(text, executable.Path, null, out updated, out editDetail)
            : CodexUserConfig.TryUpdate(text, executable.Path, facts.ResolvedCwd, out updated, out editDetail);
        if (!edited)
        {
            return View("failed", editDetail, false, false, facts.CurrentPath, executable, presence);
        }

        var next = Encode(updated, bom);
        if (next.AsSpan().SequenceEqual(bytes))
        {
            return FromFacts(facts, executable, presence);
        }

        if (!McpConfigFile.TryReplace(path, bytes, next, out var replaceDetail))
        {
            return View("failed", replaceDetail, false, false, facts.CurrentPath, executable, presence);
        }

        return ReadBack(path, next, executable, presence);
    }

    private McpClientView ReadBack(string path, byte[] expected, McpExecutableResolution executable, (bool ChatGpt, bool Codex) presence)
    {
        byte[] after;
        try
        {
            after = File.ReadAllBytes(path);
        }
        catch (IOException)
        {
            return View("failed", "write_failed", false, false, null, executable, presence);
        }
        catch (UnauthorizedAccessException)
        {
            return View("failed", "file_locked", false, false, null, executable, presence);
        }

        if (!after.AsSpan().SequenceEqual(expected) || !TryDecode(after, out var text, out _))
        {
            return View("failed", "concurrent_modification", false, false, null, executable, presence);
        }

        if (!CodexUserConfig.TryInspect(text, executable, out var facts, out var detail) || facts.Registration != "configured")
        {
            return View("failed", detail.Length == 0 ? "read_failed" : detail, false, false, facts.CurrentPath, executable, presence);
        }

        return FromFacts(facts, executable, presence);
    }

    private static bool ShowsSameEdit(McpClientView shown, McpRegistrationFacts facts, string? resolvedPath) =>
        shown.Registration == "outdated"
        && shown.CanUpdate
        && string.Equals(shown.CurrentPath, facts.CurrentPath, StringComparison.Ordinal)
        && string.Equals(shown.ResolvedPath, resolvedPath, StringComparison.Ordinal)
        && string.Equals(shown.CurrentCwd, facts.CurrentCwd, StringComparison.Ordinal)
        && string.Equals(shown.ResolvedCwd, facts.ResolvedCwd, StringComparison.Ordinal);

    private static McpClientView FromFacts(McpRegistrationFacts facts, McpExecutableResolution executable, (bool ChatGpt, bool Codex) presence)
        => View(facts.Registration, facts.Detail, facts.CanRegister, facts.CanUpdate, facts.CurrentPath, executable, presence, facts.CurrentCwd, facts.ResolvedCwd);

    private static McpClientView View(
        string registration,
        string detail,
        bool canRegister,
        bool canUpdate,
        string? currentPath,
        McpExecutableResolution executable,
        (bool ChatGpt, bool Codex) presence,
        string? currentCwd = null,
        string? resolvedCwd = null)
        => new()
        {
            Executable = executable.Kind,
            Registration = registration,
            Detail = detail,
            CanRegister = canRegister,
            CanUpdate = canUpdate,
            ResolvedPath = executable.IsResolved ? executable.Path : null,
            CurrentPath = currentPath,
            CurrentCwd = currentCwd,
            ResolvedCwd = resolvedCwd,
            ChatGpt = presence.ChatGpt ? "detected" : "not_detected",
            Codex = presence.Codex ? "detected" : "not_detected",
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
