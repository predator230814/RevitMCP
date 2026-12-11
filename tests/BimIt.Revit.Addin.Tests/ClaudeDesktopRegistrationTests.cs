using System.Text;
using System.Text.Json;
using BimIt.Revit.Addin.Assistant;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class ClaudeDesktopRegistrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bimit-p2b2-" + Guid.NewGuid().ToString("N"));
    private readonly string _local;
    private readonly string _roaming;
    private readonly string _server;

    public ClaudeDesktopRegistrationTests()
    {
        _local = Path.Combine(_root, "local");
        _roaming = Path.Combine(_root, "roaming");
        Directory.CreateDirectory(_local);
        Directory.CreateDirectory(_roaming);
        _server = Path.Combine(_root, "bin", CodexUserConfig.ExecutableFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(_server)!);
        File.WriteAllBytes(_server, []);
        _server = Path.GetFullPath(_server);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Register_inserts_only_the_server_and_a_second_register_does_not_write()
    {
        Directory.CreateDirectory(DataDir());
        var original = DesktopDocument();
        Write(DataFile(), original);

        var first = Open().Register();
        var written = File.ReadAllText(DataFile());
        var second = Open().Register();

        Assert.Equal("configured", first.Registration);
        Assert.Equal("unknown", first.Connection);
        Assert.Equal("", first.Detail);
        Assert.True(PreservesOutsideRootEnd(original, written));
        using (var document = JsonDocument.Parse(written))
        {
            var server = document.RootElement.GetProperty("mcpServers").GetProperty(CodexUserConfig.ServerId);
            Assert.Equal(_server, server.GetProperty("command").GetString());
            Assert.Equal(JsonValueKind.Array, server.GetProperty("args").ValueKind);
            Assert.Equal(0, server.GetProperty("args").GetArrayLength());
            Assert.False(server.TryGetProperty("type", out _));
            Assert.False(server.TryGetProperty("env", out _));
            Assert.False(server.TryGetProperty("cwd", out _));
            Assert.False(server.TryGetProperty("enabled", out _));
            Assert.Equal("light", document.RootElement.GetProperty("preferences").GetProperty("theme").GetString());
        }

        Assert.Equal(written, File.ReadAllText(DataFile()));
        Assert.Equal("configured", second.Registration);
        Assert.False(second.CanRegister);
        Assert.False(second.CanUpdate);
    }

    [Fact]
    public void An_existing_server_and_preferences_stay_byte_for_byte()
    {
        Directory.CreateDirectory(DataDir());
        var original = "{\n  \"coworkUserFilesPath\": \"C:\\\\Users\\\\example\\\\Files\",\n  \"preferences\": {\n    \"theme\": \"light\"\n  },\n  \"mcpServers\": {\n    \"other\": {\n      \"command\": \"C:\\\\Tools\\\\other.exe\",\n      \"args\": [\"--stay\"]\n    }\n  }\n}\n";
        Write(DataFile(), original);

        var view = Open().Register();
        var written = File.ReadAllText(DataFile());

        Assert.Equal("configured", view.Registration);
        Assert.Contains("\"other\"", written, StringComparison.Ordinal);
        Assert.Contains("\"--stay\"", written, StringComparison.Ordinal);
        Assert.Contains("\"theme\": \"light\"", written, StringComparison.Ordinal);
        Assert.Contains("\"coworkUserFilesPath\": \"C:\\\\Users\\\\example\\\\Files\"", written, StringComparison.Ordinal);
        Assert.DoesNotContain("\"enabled\"", written, StringComparison.Ordinal);
    }

    [Fact]
    public void A_matching_command_is_not_rewritten()
    {
        Directory.CreateDirectory(DataDir());
        var forward = _server.Replace('\\', '/');
        var original = ServerDocument(forward, "\"args\": []");
        Write(DataFile(), original);

        var view = Open().Register();

        Assert.Equal("configured", view.Registration);
        Assert.Equal(original, File.ReadAllText(DataFile()));
    }

    [Fact]
    public void Update_replaces_only_the_command_string()
    {
        Directory.CreateDirectory(DataDir());
        var previous = Path.Combine(_root, "previous", CodexUserConfig.ExecutableFileName);
        var original = "{\n  \"preferences\": {\"keep\": true},\n  \"mcpServers\": {\n    \"" + CodexUserConfig.ServerId + "\": {\n      \"command\": " + JsonSerializer.Serialize(previous) + ",\n      \"args\": []\n    }\n  }\n}\n";
        Write(DataFile(), original);

        var service = Open();
        var shown = service.Inspect();
        var updated = service.Update(shown);
        var written = File.ReadAllText(DataFile());

        Assert.Equal("outdated", shown.Registration);
        Assert.True(shown.CanUpdate);
        Assert.Equal("configured", updated.Registration);
        Assert.Equal(original.Replace(JsonSerializer.Serialize(previous), JsonSerializer.Serialize(_server), StringComparison.Ordinal), written);
        Assert.Contains("\"keep\": true", written, StringComparison.Ordinal);
    }

    [Fact]
    public void Update_writes_nothing_when_the_shown_command_no_longer_matches()
    {
        Directory.CreateDirectory(DataDir());
        var previous = Path.Combine(_root, "previous", CodexUserConfig.ExecutableFileName);
        var other = Path.Combine(_root, "other", CodexUserConfig.ExecutableFileName);
        Write(DataFile(), ServerDocument(previous, "\"args\": []"));
        var service = Open();
        var shown = service.Inspect();
        var mutated = ServerDocument(other, "\"args\": []");
        Write(DataFile(), mutated);

        var updated = service.Update(shown);

        Assert.Equal("outdated", updated.Registration);
        Assert.Equal(mutated, File.ReadAllText(DataFile()));
    }

    [Fact]
    public void Register_does_not_change_an_outdated_command()
    {
        Directory.CreateDirectory(DataDir());
        var previous = Path.Combine(_root, "previous", CodexUserConfig.ExecutableFileName);
        var original = ServerDocument(previous, "\"args\": []");
        Write(DataFile(), original);

        var view = Open().Register();

        Assert.Equal("outdated", view.Registration);
        Assert.True(view.CanUpdate);
        Assert.False(view.CanRegister);
        Assert.Equal(original, File.ReadAllText(DataFile()));
    }

    [Theory]
    [InlineData("\"enabled\": false", "disabled", "disabled")]
    [InlineData("\"disabled\": true", "disabled", "disabled")]
    [InlineData("\"enabled\": true, \"disabled\": true", "conflict", "ambiguous")]
    [InlineData("\"env\": {\"PATH\": \"C:\\\\Windows\"}", "conflict", "env")]
    [InlineData("\"cwd\": \"C:\\\\Tools\"", "conflict", "cwd")]
    [InlineData("\"args\": [\"--extra\"]", "conflict", "arguments")]
    [InlineData("\"url\": \"http://127.0.0.1\"", "conflict", "transport")]
    [InlineData("\"type\": \"sse\"", "conflict", "transport")]
    [InlineData("\"note\": \"leave me\"", "conflict", "ambiguous")]
    public void A_conflicting_entry_is_left_untouched(string extra, string registration, string detail)
    {
        Directory.CreateDirectory(DataDir());
        var previous = Path.Combine(_root, "previous", CodexUserConfig.ExecutableFileName);
        var original = ServerDocument(previous, extra);
        Write(DataFile(), original);

        var view = Open().Register();

        Assert.Equal(registration, view.Registration);
        Assert.Equal(detail, view.Detail);
        Assert.False(view.CanRegister);
        Assert.False(view.CanUpdate);
        Assert.Equal(original, File.ReadAllText(DataFile()));
    }

    [Fact]
    public void A_foreign_command_is_left_untouched()
    {
        Directory.CreateDirectory(DataDir());
        var original = ServerDocument(@"C:\Tools\other.exe", "\"args\": []");
        Write(DataFile(), original);

        var view = Open().Register();

        Assert.Equal("conflict", view.Registration);
        Assert.Equal("foreign_command", view.Detail);
        Assert.Equal(original, File.ReadAllText(DataFile()));
    }

    [Fact]
    public void Another_server_that_launches_the_executable_hides_the_button()
    {
        Directory.CreateDirectory(DataDir());
        var original = "{\n  \"mcpServers\": {\n    \"other\": {\n      \"command\": " + JsonSerializer.Serialize(_server) + "\n    }\n  }\n}\n";
        Write(DataFile(), original);

        var view = Open().Inspect();

        Assert.Equal("conflict", view.Registration);
        Assert.Equal("duplicate_server", view.Detail);
        Assert.False(view.CanRegister);
        Assert.Equal(original, File.ReadAllText(DataFile()));
    }

    [Fact]
    public void A_duplicate_key_is_left_untouched()
    {
        Directory.CreateDirectory(DataDir());
        var original = "{\"preferences\": {\"a\": 1}, \"preferences\": {\"a\": 2}}\n";
        Write(DataFile(), original);

        var view = Open().Register();

        Assert.Equal("failed", view.Registration);
        Assert.Equal("duplicate_definition", view.Detail);
        Assert.Equal(original, File.ReadAllText(DataFile()));
    }

    [Theory]
    [InlineData("{\n  \"preferences\": {}\n}\n// note\n")]
    [InlineData("{\n  \"preferences\": {},\n}\n")]
    [InlineData("{")]
    public void Unsupported_syntax_is_left_untouched(string original)
    {
        Directory.CreateDirectory(DataDir());
        Write(DataFile(), original);

        var view = Open().Register();

        Assert.Equal("failed", view.Registration);
        Assert.Equal("unsupported_syntax", view.Detail);
        Assert.Equal(original, File.ReadAllText(DataFile()));
    }

    [Fact]
    public void A_whitespace_file_can_be_replaced_and_keeps_its_bom()
    {
        Directory.CreateDirectory(DataDir());
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF, (byte)' ', (byte)'\r', (byte)'\n' };
        File.WriteAllBytes(DataFile(), bytes);

        var view = Open().Register();
        var written = File.ReadAllBytes(DataFile());

        Assert.Equal("configured", view.Registration);
        Assert.Equal(0xEF, written[0]);
        Assert.Equal(0xBB, written[1]);
        Assert.Equal(0xBF, written[2]);
        Assert.Contains(CodexUserConfig.ServerId, Encoding.UTF8.GetString(written), StringComparison.Ordinal);
    }

    [Fact]
    public void An_existing_bom_is_preserved_when_the_server_is_inserted()
    {
        Directory.CreateDirectory(DataDir());
        var body = Encoding.UTF8.GetBytes(DesktopDocument());
        var bytes = new byte[body.Length + 3];
        bytes[0] = 0xEF;
        bytes[1] = 0xBB;
        bytes[2] = 0xBF;
        body.CopyTo(bytes, 3);
        File.WriteAllBytes(DataFile(), bytes);

        var view = Open().Register();
        var written = File.ReadAllBytes(DataFile());

        Assert.Equal("configured", view.Registration);
        Assert.Equal(0xEF, written[0]);
        Assert.Equal(0xBB, written[1]);
        Assert.Equal(0xBF, written[2]);
        Assert.Contains("\"theme\": \"light\"", Encoding.UTF8.GetString(written), StringComparison.Ordinal);
    }

    [Fact]
    public void A_quote_or_apostrophe_in_the_executable_path_is_rejected()
    {
        Directory.CreateDirectory(DataDir());
        var quoted = Path.Combine(_root, "quote\"dir", CodexUserConfig.ExecutableFileName);
        var apostrophe = Path.Combine(_root, "O'Brien", CodexUserConfig.ExecutableFileName);

        var quote = new ClaudeDesktopRegistration(() => _local, () => _roaming, () => McpExecutableResolution.Resolved(quoted), () => true).Register();
        var mark = new ClaudeDesktopRegistration(() => _local, () => _roaming, () => McpExecutableResolution.Resolved(apostrophe), () => true).Register();

        Assert.Equal("executable_rejected", quote.Detail);
        Assert.Equal("executable_rejected", mark.Detail);
        Assert.False(File.Exists(DataFile()));
    }

    [Fact]
    public void A_stale_roaming_file_is_ignored_when_the_migrated_directory_exists()
    {
        Directory.CreateDirectory(DataDir());
        Directory.CreateDirectory(RoamingDir());
        var stale = "{\"preferences\":{\"stale\":true}}\n";
        Write(RoamingFile(), stale);
        Write(DataFile(), DesktopDocument());

        var view = Open().Register();

        Assert.Equal("configured", view.Registration);
        Assert.Equal(stale, File.ReadAllText(RoamingFile()));
        Assert.Contains(CodexUserConfig.ServerId, File.ReadAllText(DataFile()), StringComparison.Ordinal);
        Assert.DoesNotContain("claude_config_ambiguous", view.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void A_lowercase_migrated_directory_is_the_active_file()
    {
        var directory = Path.Combine(_local, "Claude-Data", "claude_pzs8sxrjxfjjc");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, ClaudeDesktopLocation.ConfigFileName);
        Write(file, DesktopDocument());

        var view = Open().Inspect();

        Assert.Equal("not_configured", view.Registration);
        Assert.True(view.CanRegister);
        Assert.False(string.IsNullOrWhiteSpace(view.ConfigPath));
    }

    [Fact]
    public void Package_cache_and_roaming_files_together_are_not_written()
    {
        Directory.CreateDirectory(CacheDir());
        Directory.CreateDirectory(RoamingDir());
        var cache = "{\"preferences\":{\"where\":\"cache\"}}\n";
        var roaming = "{\"preferences\":{\"where\":\"roaming\"}}\n";
        Write(CacheFile(), cache);
        Write(RoamingFile(), roaming);

        var view = Open().Register();

        Assert.Equal("failed", view.Registration);
        Assert.Equal("claude_config_ambiguous", view.Detail);
        Assert.Null(view.ConfigPath);
        Assert.Equal(cache, File.ReadAllText(CacheFile()));
        Assert.Equal(roaming, File.ReadAllText(RoamingFile()));
        Assert.False(Directory.Exists(DataDir()));
    }

    [Fact]
    public void A_package_install_does_not_adopt_a_pre_migration_file()
    {
        Directory.CreateDirectory(PackageDir());
        Directory.CreateDirectory(RoamingDir());
        var roaming = "{\"preferences\":{\"where\":\"roaming\"}}\n";
        Write(RoamingFile(), roaming);

        var view = Open().Register();

        Assert.Equal("claude_config_ambiguous", view.Detail);
        Assert.Equal(roaming, File.ReadAllText(RoamingFile()));
        Assert.False(Directory.Exists(CacheDir()));
        Assert.False(File.Exists(DataFile()));
    }

    [Fact]
    public void A_package_cache_directory_is_used_when_no_roaming_file_exists()
    {
        Directory.CreateDirectory(CacheDir());

        var view = Open().Register();

        Assert.Equal("configured", view.Registration);
        Assert.True(File.Exists(CacheFile()));
        Assert.False(Directory.Exists(DataDir()));
        Assert.False(File.Exists(RoamingFile()));
    }

    [Fact]
    public void A_classic_install_writes_only_the_roaming_file()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DesktopExe())!);
        File.WriteAllBytes(DesktopExe(), []);
        Directory.CreateDirectory(RoamingDir());

        var view = Open().Register();

        Assert.Equal("configured", view.Registration);
        Assert.True(File.Exists(RoamingFile()));
        Assert.False(Directory.Exists(DataDir()));
        Assert.False(Directory.Exists(PackageDir()));
    }

    [Fact]
    public void A_roaming_file_without_install_evidence_is_not_written()
    {
        Directory.CreateDirectory(RoamingDir());
        var roaming = "{\"preferences\":{\"where\":\"leftover\"}}\n";
        Write(RoamingFile(), roaming);

        var view = Open().Register();

        Assert.Equal("claude_config_ambiguous", view.Detail);
        Assert.Equal(roaming, File.ReadAllText(RoamingFile()));
    }

    [Fact]
    public void A_missing_data_directory_is_not_created()
    {
        var view = Open().Register();

        Assert.Equal("claude_home_missing", view.Detail);
        Assert.False(Directory.Exists(Path.Combine(_local, "Claude-Data")));
        Assert.False(Directory.Exists(Path.Combine(_roaming, "Claude")));
        Assert.False(Directory.Exists(PackageDir()));
    }

    [Fact]
    public void An_invalid_root_fails_closed()
    {
        var location = ClaudeDesktopLocation.Resolve("relative", "also-relative");

        Assert.False(location.IsValid);
        Assert.Equal("claude_config_ambiguous", location.Detail);
        Assert.Null(location.ConfigPath);
    }

    [Fact]
    public void A_locked_file_is_not_changed()
    {
        Directory.CreateDirectory(DataDir());
        var original = DesktopDocument();
        Write(DataFile(), original);
        using var held = new FileStream(DataFile(), FileMode.Open, FileAccess.Read, FileShare.None);

        var view = Open().Register();

        Assert.Equal("file_locked", view.Detail);
        held.Dispose();
        Assert.Equal(original, File.ReadAllText(DataFile()));
        Assert.Empty(Directory.GetFiles(DataDir(), "*.tmp"));
    }

    [Fact]
    public void Replacement_refuses_bytes_that_changed_before_the_lock_check()
    {
        var path = Path.Combine(_root, "race.json");
        var expected = Encoding.UTF8.GetBytes("{\"a\":1}\n");
        File.WriteAllBytes(path, "{\"a\":2}\n"u8.ToArray());

        var replaced = McpConfigFile.TryReplace(path, expected, "{\"a\":3}\n"u8.ToArray(), out var detail);

        Assert.False(replaced);
        Assert.Equal("concurrent_modification", detail);
        Assert.Equal("{\"a\":2}\n", File.ReadAllText(path));
    }

    [Fact]
    public void Creating_a_file_does_not_overwrite_an_existing_one()
    {
        var path = Path.Combine(_root, "create.json");
        File.WriteAllBytes(path, "{\"keep\":true}\n"u8.ToArray());

        var created = McpConfigFile.TryCreateNew(path, "{\"mcpServers\":{}}\n"u8.ToArray(), out var detail);

        Assert.False(created);
        Assert.Equal("concurrent_modification", detail);
        Assert.Equal("{\"keep\":true}\n", File.ReadAllText(path));
    }

    [Fact]
    public void A_file_over_the_size_ceiling_is_not_parsed()
    {
        Directory.CreateDirectory(DataDir());
        File.WriteAllBytes(DataFile(), new byte[JsonUserConfig.MaxBytes + 1]);

        var view = Open().Register();

        Assert.Equal("too_large", view.Detail);
        Assert.Equal(JsonUserConfig.MaxBytes + 1, new FileInfo(DataFile()).Length);
    }

    [Fact]
    public void Page_messages_accept_only_the_three_claude_actions()
    {
        Assert.Equal(AssistantPageIntent.ClaudeDesktop, AssistantPageMessages.Parse("""{"type":"claudeDesktop","action":"refresh"}""").Intent);
        Assert.Equal("register", AssistantPageMessages.Parse("""{"type":"claudeDesktop","action":"register"}""").Action);
        Assert.Equal("update", AssistantPageMessages.Parse("""{"type":"claudeDesktop","action":"update"}""").Action);

        var path = AssistantPageMessages.Parse("""{"type":"claudeDesktop","action":"register","path":"C:\\\\server.exe"}""");
        var command = AssistantPageMessages.Parse("""{"type":"claudeDesktop","action":"register","command":"server.exe"}""");
        var text = AssistantPageMessages.Parse("""{"type":"claudeDesktop","action":"register","text":"add"}""");
        var enabled = AssistantPageMessages.Parse("""{"type":"claudeDesktop","action":"register","enabled":true}""");
        var client = AssistantPageMessages.Parse("""{"type":"mcpClients","action":"register","client":"claude"}""");
        Assert.False(path.Accepted);
        Assert.Equal("malformed", path.Reason);
        Assert.False(command.Accepted);
        Assert.Equal("malformed", command.Reason);
        Assert.Equal("claude-desktop", text.Reason);
        Assert.False(enabled.Accepted);
        Assert.False(client.Accepted);
        Assert.Equal("malformed", client.Reason);
    }

    [Fact]
    public void The_claude_card_reuses_the_action_style_and_tells_the_user_to_quit()
    {
        var root = RepoRoot();
        var html = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var page = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var registration = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "ClaudeDesktopRegistration.cs"));
        var card = html[html.IndexOf("id=\"claude-card\"", StringComparison.Ordinal)..html.IndexOf("</article>", html.IndexOf("id=\"claude-card\"", StringComparison.Ordinal), StringComparison.Ordinal)];

        Assert.Contains("id=\"mcp-action\"", html, StringComparison.Ordinal);
        Assert.Contains("class=\"mcp-action\" id=\"claude-action\"", html, StringComparison.Ordinal);
        Assert.Contains("m4.7144", card, StringComparison.Ordinal);
        Assert.True(html.Split("m4.7144").Length - 1 >= 2);
        Assert.Contains("data-copy=\"connections.claude.quit\"", card, StringComparison.Ordinal);
        Assert.Contains("Quit Claude Desktop completely before you add or update this server. BIM-IT will not close it.", card, StringComparison.Ordinal);
        Assert.True(card.IndexOf("connections.claude.quit", StringComparison.Ordinal) < card.IndexOf("<details", StringComparison.Ordinal));
        Assert.DoesNotContain("Claude is connected", html, StringComparison.Ordinal);
        Assert.Contains("does not show ChatGPT, Codex, or Claude as connected.", html, StringComparison.Ordinal);
        Assert.Contains("type: \"claudeDesktop\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Process.Kill", registration, StringComparison.Ordinal);
        Assert.DoesNotContain("taskkill", registration, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(".claude.json", registration, StringComparison.Ordinal);
        Assert.DoesNotContain("managed-mcp", registration, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.CreateDirectory", registration, StringComparison.Ordinal);
        Assert.Contains("McpConfigFile.TryReplace", registration, StringComparison.Ordinal);
        Assert.Contains("McpConfigFile.TryCreateNew", registration, StringComparison.Ordinal);
    }

    private static bool PreservesOutsideRootEnd(string original, string written)
    {
        var end = original.LastIndexOf('}');
        return end > 0
            && written.StartsWith(original[..end], StringComparison.Ordinal)
            && written.EndsWith(original[end..], StringComparison.Ordinal);
    }

    private ClaudeDesktopRegistration Open()
        => new(() => _local, () => _roaming, () => McpExecutableResolution.Resolved(_server), () => true);

    private string DataDir() => Path.Combine(_local, "Claude-Data", ClaudeDesktopLocation.PackageFamily);

    private string DataFile() => Path.Combine(DataDir(), ClaudeDesktopLocation.ConfigFileName);

    private string PackageDir() => Path.Combine(_local, "Packages", ClaudeDesktopLocation.PackageFamily);

    private string CacheDir() => Path.Combine(PackageDir(), "LocalCache", "Roaming", "Claude");

    private string CacheFile() => Path.Combine(CacheDir(), ClaudeDesktopLocation.ConfigFileName);

    private string RoamingDir() => Path.Combine(_roaming, "Claude");

    private string RoamingFile() => Path.Combine(RoamingDir(), ClaudeDesktopLocation.ConfigFileName);

    private string DesktopExe() => Path.Combine(_local, "Microsoft", "WindowsApps", "claude-desktop.exe");

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string DesktopDocument() =>
        "{\n  \"coworkUserFilesPath\": \"C:\\\\Users\\\\example\\\\Files\",\n  \"preferences\": {\n    \"theme\": \"light\",\n    \"locale\": \"en-US\"\n  }\n}\n";

    private static string ServerDocument(string command, string extra) =>
        "{\n  \"mcpServers\": {\n    \"" + CodexUserConfig.ServerId + "\": {\n      \"command\": " + JsonSerializer.Serialize(command) + ",\n      " + extra + "\n    }\n  }\n}\n";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BimIt.Revit.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }
}
