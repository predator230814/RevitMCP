using System.Text;
using BimIt.Revit.Addin.Assistant;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class McpClientRegistrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bimit-p2b1-" + Guid.NewGuid().ToString("N"));
    private readonly string _profile;
    private readonly string _server;

    public McpClientRegistrationTests()
    {
        _profile = Path.Combine(_root, "profile");
        Directory.CreateDirectory(_profile);
        _server = Path.Combine(_root, "bin", "BimIt.Revit.Server.exe");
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
    public void Register_appends_only_the_bim_it_table_and_a_second_register_does_not_write()
    {
        var original = "# keep me\r\n[mcp_servers.other]\r\ncommand = 'C:\\Tools\\other.exe'\r\nenabled = false\r\n";
        Write(original);
        var service = Open();

        var first = service.Register();
        var written = File.ReadAllText(ConfigPath());

        Assert.Equal("configured", first.Registration);
        Assert.Equal("unknown", first.Connection);
        Assert.False(first.CanRegister);
        Assert.StartsWith(original, written, StringComparison.Ordinal);
        Assert.Contains("[mcp_servers.bim-it_revit]\r\ncommand = '" + _server + "'\r\nargs = []\r\nenabled = true\r\n", written, StringComparison.Ordinal);
        Assert.Contains("command = 'C:\\Tools\\other.exe'", written, StringComparison.Ordinal);

        var bytes = File.ReadAllBytes(ConfigPath());
        var second = service.Register();
        Assert.Equal("configured", second.Registration);
        Assert.True(bytes.AsSpan().SequenceEqual(File.ReadAllBytes(ConfigPath())));
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public void Matching_basic_string_command_is_left_unchanged()
    {
        var escaped = _server.Replace("\\", "\\\\", StringComparison.Ordinal);
        var original = "[mcp_servers.bim-it_revit]\r\ncommand = \"" + escaped + "\"\r\n";
        Write(original);

        var view = Open().Register();

        Assert.Equal("configured", view.Registration);
        Assert.Equal(original, File.ReadAllText(ConfigPath()));
    }

    [Fact]
    public void Register_does_not_update_an_outdated_command()
    {
        var original = Table("C:\\Old\\BimIt.Revit.Server.exe", "startup_timeout_sec = 30\r\n");
        Write(original);

        var view = Open().Register();

        Assert.Equal("outdated", view.Registration);
        Assert.True(view.CanUpdate);
        Assert.False(view.CanRegister);
        Assert.Equal(@"C:\Old\BimIt.Revit.Server.exe", view.CurrentPath);
        Assert.Equal(_server, view.ResolvedPath);
        Assert.Equal(original, File.ReadAllText(ConfigPath()));
    }

    [Fact]
    public void Update_changes_the_command_and_preserves_user_settings()
    {
        var original = "# keep me\r\n[mcp_servers.bim-it_revit]\r\ncommand = 'C:\\Old\\BimIt.Revit.Server.exe' # user command\r\nstartup_timeout_sec = 30\r\n";
        Write(original);

        var view = ApplyShownUpdate();
        var written = File.ReadAllText(ConfigPath());

        Assert.Equal("configured", view.Registration);
        Assert.Contains("command = '" + _server + "' # user command", written, StringComparison.Ordinal);
        Assert.Contains("# keep me", written, StringComparison.Ordinal);
        Assert.Contains("startup_timeout_sec = 30", written, StringComparison.Ordinal);
        Assert.DoesNotContain(@"C:\Old\BimIt.Revit.Server.exe", written, StringComparison.Ordinal);
    }

    [Fact]
    public void Update_moves_cwd_only_when_it_is_the_previous_command_directory()
    {
        Write(Table(@"C:\Old\BimIt.Revit.Server.exe", "cwd = 'C:\\Old'\r\nstartup_timeout_sec = 30\r\n"));
        var shown = Open().Inspect();
        Assert.Equal(@"C:\Old", shown.CurrentCwd);
        Assert.Equal(Path.GetDirectoryName(_server), shown.ResolvedCwd);
        var moved = ApplyShownUpdate();
        var written = File.ReadAllText(ConfigPath());
        Assert.Equal("configured", moved.Registration);
        Assert.Contains("cwd = '" + Path.GetDirectoryName(_server) + "'", written, StringComparison.Ordinal);
        Assert.Contains("startup_timeout_sec = 30", written, StringComparison.Ordinal);

        Write(Table(@"C:\Old\BimIt.Revit.Server.exe", "cwd = 'C:\\Keep'\r\n"));
        var kept = Open().Inspect();
        Assert.Null(kept.CurrentCwd);
        Assert.Null(kept.ResolvedCwd);
        ApplyShownUpdate();
        Assert.Contains("cwd = 'C:\\Keep'", File.ReadAllText(ConfigPath()), StringComparison.Ordinal);
    }

    [Fact]
    public void Update_does_not_create_a_missing_file()
    {
        var view = Open().Update(McpClientView.NotRead());
        Assert.Equal("not_configured", view.Registration);
        Assert.False(File.Exists(ConfigPath()));
    }

    [Fact]
    public void Disabled_foreign_duplicate_args_and_env_do_not_write()
    {
        AssertRejected(Table(_server, "enabled = false\r\n"), "disabled", "disabled");
        AssertRejected(Table(@"C:\Windows\notepad.exe"), "conflict", "foreign_command");
        AssertRejected("[mcp_servers.custom]\r\ncommand = 'C:\\Build\\BimIt.Revit.Server.exe'\r\n", "conflict", "duplicate_server");
        AssertRejected(Table(_server, "args = ['--server']\r\n"), "conflict", "arguments");
        AssertRejected(Table(_server, "env = 'TOKEN'\r\n"), "conflict", "env");
        AssertRejected("[mcp_servers.bim-it_revit.env]\r\nPATH = 'C:\\Windows'\r\n", "conflict", "env");
        AssertRejected(Table(_server, "environment_id = \"remote\"\r\n"), "conflict", "environment");
    }

    [Theory]
    [InlineData("[mcp_servers.other]\r\n[mcp_servers.other]\r\n")]
    [InlineData("[mcp_servers.other]\r\ncommand = 'C:\\a.exe'\r\ncommand = 'C:\\b.exe'\r\n")]
    [InlineData("mcp_servers = \"busy\"\r\n[mcp_servers.other]\r\ncommand = 'node'\r\n")]
    public void Conflicting_toml_is_left_untouched(string original)
    {
        Write(original);
        var view = Open().Register();
        Assert.Equal("failed", view.Registration);
        Assert.Contains(view.Detail, new[] { "unsupported_syntax", "duplicate_definition" });
        Assert.Equal(original, File.ReadAllText(ConfigPath()));
        Assert.Empty(TemporaryFiles());
    }

    [Theory]
    [InlineData("[plugins.\"codex-app-tools@openai-bundled\"]\r\nenabled = true\r\n")]
    [InlineData("market.openai = 1\r\n")]
    [InlineData("tools = { a = 1 }\r\n")]
    [InlineData("note = \"\"\"\r\nkeep this\r\n\"\"\"\r\n")]
    [InlineData("[mcp_servers.node_repl.env]\r\nPATH = 'C:\\Windows'\r\n")]
    [InlineData("[[mcp_servers.other]]\r\ncommand = 'node'\r\n")]
    public void Realistic_syntax_outside_the_server_is_preserved(string original)
    {
        Write(original);
        var view = Open().Register();
        var written = File.ReadAllText(ConfigPath());
        Assert.Equal("configured", view.Registration);
        Assert.StartsWith(original, written, StringComparison.Ordinal);
        Assert.Contains("[mcp_servers.bim-it_revit]", written, StringComparison.Ordinal);
        Assert.Contains("command = '" + _server + "'", written, StringComparison.Ordinal);
        Assert.Empty(TemporaryFiles());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("codex")]
    public void Invalid_codex_home_does_not_write_the_default_home(string variable)
    {
        var marker = Path.Combine(_profile, ".codex", "config.toml");
        var view = Open(variable).Register();
        Assert.Equal("failed", view.Registration);
        Assert.Equal("codex_home_invalid", view.Detail);
        Assert.False(File.Exists(marker));
        Assert.False(Directory.Exists(Path.Combine(_root, "missing-home")));
    }

    [Fact]
    public void Missing_codex_home_directory_does_not_create_the_default_home()
    {
        var missing = Path.Combine(_root, "missing-home");
        var view = Open(missing).Register();
        Assert.Equal("codex_home_invalid", view.Detail);
        Assert.False(Directory.Exists(missing));
        Assert.False(Directory.Exists(Path.Combine(_profile, ".codex")));
    }

    [Fact]
    public void Valid_codex_home_is_the_only_file_written()
    {
        var home = Path.Combine(_root, "home");
        Directory.CreateDirectory(home);
        var view = Open(home).Register();
        Assert.Equal("configured", view.Registration);
        Assert.True(File.Exists(Path.Combine(home, "config.toml")));
        Assert.False(Directory.Exists(Path.Combine(_profile, ".codex")));
    }

    [Fact]
    public void Inspect_does_not_create_the_default_home()
    {
        var view = Open().Inspect();
        Assert.Equal("not_configured", view.Registration);
        Assert.True(view.CanRegister);
        Assert.False(Directory.Exists(Path.Combine(_profile, ".codex")));
    }

    [Fact]
    public void Quoted_server_path_is_rejected_without_creating_a_file()
    {
        var view = new McpClientRegistration(
            () => null,
            () => _profile,
            () => McpExecutableResolution.Resolved(@"C:\BIM\it's.exe"),
            () => (false, false)).Register();
        Assert.Equal("executable_rejected", view.Detail);
        Assert.False(Directory.Exists(Path.Combine(_profile, ".codex")));
    }

    [Fact]
    public void Wrong_executable_name_is_rejected_and_a_missing_server_is_not_resolved()
    {
        Assert.Equal("rejected", McpServerExecutable.FromLocatedPath(Path.Combine(_root, "notepad.exe")).Kind);
        Assert.Equal("missing", McpServerExecutable.FromLocatedPath(Path.Combine(_root, "missing", "BimIt.Revit.Server.exe")).Kind);
        var resolved = McpServerExecutable.FromLocatedPath(_server);
        Assert.Equal("resolved", resolved.Kind);
        Assert.Equal(_server, resolved.Path);
    }

    [Fact]
    public void Oversized_and_invalid_files_are_not_rewritten()
    {
        var huge = new string(' ', CodexUserConfig.MaxBytes + 1);
        Write(huge);
        var oversized = Open().Register();
        Assert.Equal("too_large", oversized.Detail);
        Assert.Equal(huge, File.ReadAllText(ConfigPath()));

        File.WriteAllBytes(ConfigPath(), [0xFF, 0xFE, 0x00]);
        var invalid = Open().Register();
        Assert.Equal("unsupported_syntax", invalid.Detail);
        Assert.True(new byte[] { 0xFF, 0xFE, 0x00 }.AsSpan().SequenceEqual(File.ReadAllBytes(ConfigPath())));
    }

    [Fact]
    public void A_locked_file_is_left_unchanged()
    {
        var original = "# stay\r\n";
        Write(original);
        using var held = new FileStream(ConfigPath(), FileMode.Open, FileAccess.Read, FileShare.None);
        var view = Open().Register();
        Assert.Equal("file_locked", view.Detail);
        held.Dispose();
        Assert.Equal(original, File.ReadAllText(ConfigPath()));
        Assert.Empty(TemporaryFiles());
    }

    [Fact]
    public void A_file_that_changed_before_replacement_is_left_unchanged()
    {
        var path = Path.Combine(_root, "race.toml");
        var expected = Encoding.UTF8.GetBytes("original\n");
        var updated = Encoding.UTF8.GetBytes("updated\n");
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes("mutated\n"));

        var replaced = McpConfigFile.TryReplace(path, expected, updated, out var detail);

        Assert.False(replaced);
        Assert.Equal("concurrent_modification", detail);
        Assert.Equal("mutated\n", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
    }

    [Fact]
    public void Replacement_is_atomic_for_a_matching_snapshot()
    {
        var path = Path.Combine(_root, "replace.toml");
        var expected = Encoding.UTF8.GetBytes("original\n");
        var updated = Encoding.UTF8.GetBytes("updated\n");
        File.WriteAllBytes(path, expected);

        var replaced = McpConfigFile.TryReplace(path, expected, updated, out var detail);

        Assert.True(replaced);
        Assert.Equal("", detail);
        Assert.Equal("updated\n", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
    }

    [Fact]
    public void An_exclusive_lock_blocks_replacement()
    {
        var path = Path.Combine(_root, "locked.toml");
        var expected = Encoding.UTF8.GetBytes("original\n");
        File.WriteAllBytes(path, expected);
        using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        var replaced = McpConfigFile.TryReplace(path, expected, Encoding.UTF8.GetBytes("updated\n"), out var detail);

        Assert.False(replaced);
        Assert.Equal("file_locked", detail);
        held.Dispose();
        Assert.Equal("original\n", File.ReadAllText(path));
    }

    [Fact]
    public void A_bom_is_preserved_when_a_table_is_appended()
    {
        var body = Encoding.UTF8.GetBytes("# keep\r\n");
        var bytes = new byte[body.Length + 3];
        bytes[0] = 0xEF;
        bytes[1] = 0xBB;
        bytes[2] = 0xBF;
        body.CopyTo(bytes, 3);
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath())!);
        File.WriteAllBytes(ConfigPath(), bytes);

        var view = Open().Register();
        var written = File.ReadAllBytes(ConfigPath());

        Assert.Equal("configured", view.Registration);
        Assert.Equal(0xEF, written[0]);
        Assert.Equal(0xBB, written[1]);
        Assert.Equal(0xBF, written[2]);
        Assert.Contains("# keep", Encoding.UTF8.GetString(written), StringComparison.Ordinal);
    }

    [Fact]
    public void Page_messages_accept_only_the_three_actions()
    {
        Assert.Equal(AssistantPageIntent.McpClients, AssistantPageMessages.Parse("""{"type":"mcpClients","action":"refresh"}""").Intent);
        Assert.Equal("register", AssistantPageMessages.Parse("""{"type":"mcpClients","action":"register"}""").Action);
        Assert.Equal("update", AssistantPageMessages.Parse("""{"type":"mcpClients","action":"update"}""").Action);

        var path = AssistantPageMessages.Parse("""{"type":"mcpClients","action":"register","path":"C:\\\\server.exe"}""");
        var command = AssistantPageMessages.Parse("""{"type":"mcpClients","action":"register","command":"server.exe"}""");
        var text = AssistantPageMessages.Parse("""{"type":"mcpClients","action":"register","text":"add"}""");
        var unknown = AssistantPageMessages.Parse("""{"type":"mcpClients","action":"enable"}""");
        Assert.False(path.Accepted);
        Assert.Equal("malformed", path.Reason);
        Assert.False(command.Accepted);
        Assert.Equal("malformed", command.Reason);
        Assert.Equal("mcp-clients", text.Reason);
        Assert.Equal("mcp-clients", unknown.Reason);
    }

    [Fact]
    public void The_clients_card_keeps_the_manual_fallback_and_does_not_claim_a_connection()
    {
        var root = RepoRoot();
        var html = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var page = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var css = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.css"));

        Assert.Contains("id=\"mcp-action\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"mcp-registration\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"mcp-change\"", html, StringComparison.Ordinal);
        Assert.Contains("data-copy=\"connections.chatgpt.step1\"", html, StringComparison.Ordinal);
        Assert.Contains("src/<wbr>BimIt.Revit.Server/<wbr>bin/<wbr>Release/<wbr>net10.0/<wbr>BimIt.Revit.Server.exe", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ChatGPT is connected", html, StringComparison.Ordinal);
        Assert.Contains("type: \"mcpClients\"", page, StringComparison.Ordinal);
        Assert.Contains("configured: \"Registered\"", page, StringComparison.Ordinal);
        Assert.Contains("Other settings on this server stay as they are.", page, StringComparison.Ordinal);
        Assert.Contains("data-state=\"registered\"]", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".connection-state[data-state=\"registered\"] { color: var(--ok);", css, StringComparison.Ordinal);
        Assert.Contains("app.css?rev=" + AssistantContent.AssetRevision, html, StringComparison.Ordinal);
        Assert.Contains("app.js?rev=" + AssistantContent.AssetRevision, html, StringComparison.Ordinal);
        Assert.Contains("assistant-markdown.js?rev=" + AssistantContent.AssetRevision, html, StringComparison.Ordinal);
        var actionStart = css.IndexOf(".mcp-action {", StringComparison.Ordinal);
        var actionEnd = css.IndexOf('}', actionStart);
        var action = css[actionStart..actionEnd];
        Assert.Contains("align-items: center", action, StringComparison.Ordinal);
        Assert.Contains("justify-content: center", action, StringComparison.Ordinal);
        Assert.Contains("line-height: 1", action, StringComparison.Ordinal);
    }

    private void AssertRejected(string original, string registration, string detail)
    {
        Write(original);
        var registered = Open().Register();
        var service = Open();
        var updated = service.Update(service.Inspect());
        Assert.Equal(registration, registered.Registration);
        Assert.Equal(detail, registered.Detail);
        Assert.False(registered.CanRegister);
        Assert.False(registered.CanUpdate);
        Assert.Equal(registration, updated.Registration);
        Assert.Equal(original, File.ReadAllText(ConfigPath()));
    }

    [Fact]
    public void A_sanitized_codex_fixture_keeps_unrelated_bytes()
    {
        var original = "# user note\r\napproval_policy = \"on-request\"\r\n\r\n[mcp_servers.node_repl]\r\ncommand = 'node'\r\nstartup_timeout_sec = 120\r\n\r\n[mcp_servers.node_repl.env]\r\nPATH = 'C:\\Windows'\r\n\r\n[mcp_servers.pyrevit]\r\ncommand = 'pyrevit.exe'\r\nenabled = false\r\n\r\n[plugins.\"codex-app-tools@openai-bundled\"]\r\nenabled = true\r\n";
        Write(original);

        var view = Open().Register();
        var written = File.ReadAllText(ConfigPath());

        Assert.Equal("configured", view.Registration);
        Assert.StartsWith(original, written, StringComparison.Ordinal);
        Assert.Contains("[plugins.\"codex-app-tools@openai-bundled\"]", written, StringComparison.Ordinal);
        Assert.Contains("[mcp_servers.node_repl.env]", written, StringComparison.Ordinal);
        Assert.Contains("enabled = false", written, StringComparison.Ordinal);
        Assert.Contains("approval_policy = \"on-request\"", written, StringComparison.Ordinal);
    }

    [Fact]
    public void Update_without_the_shown_change_does_not_write()
    {
        var original = Table(@"C:\Old\BimIt.Revit.Server.exe");
        Write(original);
        var view = Open().Update(McpClientView.NotRead());
        Assert.Equal("outdated", view.Registration);
        Assert.Equal(original, File.ReadAllText(ConfigPath()));
    }

    [Fact]
    public void Update_does_not_apply_a_stale_shown_command()
    {
        Write(Table(@"C:\Old\BimIt.Revit.Server.exe"));
        var service = Open();
        var shown = service.Inspect();
        var changed = Table(@"C:\Other\BimIt.Revit.Server.exe");
        Write(changed);

        var view = service.Update(shown);
        var written = File.ReadAllText(ConfigPath());

        Assert.Equal("outdated", view.Registration);
        Assert.Equal(@"C:\Other\BimIt.Revit.Server.exe", view.CurrentPath);
        Assert.Equal(changed, written);
        Assert.DoesNotContain(_server, written, StringComparison.Ordinal);
    }

    [Fact]
    public void Update_refuses_a_shown_view_that_omits_the_working_directory()
    {
        var original = Table(@"C:\Old\BimIt.Revit.Server.exe", "cwd = 'C:\\Old'\r\n");
        Write(original);
        var service = Open();
        var shown = service.Inspect();
        var omitted = new McpClientView
        {
            Registration = "outdated",
            CanUpdate = true,
            CurrentPath = shown.CurrentPath,
            ResolvedPath = shown.ResolvedPath,
        };

        var refused = service.Update(omitted);
        Assert.Equal("outdated", refused.Registration);
        Assert.Equal(@"C:\Old", refused.CurrentCwd);
        Assert.Equal(original, File.ReadAllText(ConfigPath()));

        var applied = service.Update(refused);
        Assert.Equal("configured", applied.Registration);
        Assert.Contains("cwd = '" + Path.GetDirectoryName(_server) + "'", File.ReadAllText(ConfigPath()), StringComparison.Ordinal);
        Assert.Contains("command = '" + _server + "'", File.ReadAllText(ConfigPath()), StringComparison.Ordinal);
    }

    [Fact]
    public void Creating_a_new_file_does_not_overwrite_an_existing_one()
    {
        Write("keep\r\n");
        var created = McpConfigFile.TryCreateNew(ConfigPath(), Encoding.UTF8.GetBytes("replaced\r\n"), out var detail);
        Assert.False(created);
        Assert.Equal("concurrent_modification", detail);
        Assert.Equal("keep\r\n", File.ReadAllText(ConfigPath()));
    }

    private McpClientView ApplyShownUpdate()
    {
        var service = Open();
        return service.Update(service.Inspect());
    }

    private McpClientRegistration Open(string? codexHome = null)
        => new(
            () => codexHome,
            () => _profile,
            () => McpExecutableResolution.Resolved(_server),
            () => (false, false));

    private string ConfigPath() => Path.Combine(_profile, ".codex", "config.toml");

    private void Write(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath())!);
        File.WriteAllText(ConfigPath(), text);
    }

    private static string Table(string command, string extra = "")
        => "[mcp_servers.bim-it_revit]\r\ncommand = '" + command + "'\r\n" + extra;

    private string[] TemporaryFiles()
        => Directory.Exists(Path.GetDirectoryName(ConfigPath()))
            ? Directory.GetFiles(Path.GetDirectoryName(ConfigPath())!, "*.tmp")
            : [];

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
