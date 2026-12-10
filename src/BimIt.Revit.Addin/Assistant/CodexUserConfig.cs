using System.IO;
using System.Text;
using Tomlyn;
using Tomlyn.Model;
using Tomlyn.Parsing;
using Tomlyn.Syntax;

namespace BimIt.Revit.Addin.Assistant;

/// <summary>
/// Edits only <c>[mcp_servers.bim-it_revit]</c> in a Codex user config.
/// Tomlyn parses and validates the document. Unrelated text is preserved by
/// splicing source spans or appending a table, never by reserializing the file.
/// </summary>
internal static class CodexUserConfig
{
    public const string ServerId = "bim-it_revit";
    public const string ServerTable = "mcp_servers." + ServerId;
    public const string ExecutableFileName = "BimIt.Revit.Server.exe";
    public const int MaxBytes = 256 * 1024;

    private static readonly string[] CommandPath = ["mcp_servers", ServerId, "command"];
    private static readonly string[] CwdPath = ["mcp_servers", ServerId, "cwd"];

    public static bool IsSafeLiteral(string path) =>
        path.IndexOf('\'') < 0 && path.IndexOf('\r') < 0 && path.IndexOf('\n') < 0;

    public static string NewDocument(string serverPath)
    {
        TryAppend("", serverPath, null, out var text, out _);
        return text;
    }

    public static bool TryInspect(
        string text,
        McpExecutableResolution executable,
        out McpRegistrationFacts facts,
        out string detail)
    {
        facts = new McpRegistrationFacts();
        if (!TryLoad(text, out var syntax, out var model, out detail) || syntax is null || model is null)
        {
            facts.Registration = "failed";
            facts.Detail = detail;
            return false;
        }

        facts = Describe(model, syntax, executable);
        detail = "";
        return true;
    }

    public static bool TryAppend(string text, string serverPath, string? newCwd, out string updated, out string detail)
    {
        updated = text;
        if (!IsSafeLiteral(serverPath) || (newCwd is not null && !IsSafeLiteral(newCwd)))
        {
            detail = "executable_rejected";
            return false;
        }

        if (!TryLoad(text, out _, out var model, out detail) || model is null)
        {
            return false;
        }

        if (OwnsServer(model) || DuplicateServer(model))
        {
            detail = "duplicate_definition";
            return false;
        }

        var newline = text.Contains("\r\n", StringComparison.Ordinal) || text.Length == 0 ? "\r\n" : "\n";
        var separator = text.Length == 0 || text.EndsWith('\n') ? "" : newline;
        var block = separator
            + newline
            + "[mcp_servers." + ServerId + "]" + newline
            + "command = '" + serverPath + "'" + newline
            + "args = []" + newline
            + "enabled = true" + newline;
        updated = text + block;
        return CandidateMatches(updated, serverPath, newCwd, out detail);
    }

    public static bool TryUpdate(string text, string serverPath, string? newCwd, out string updated, out string detail)
    {
        updated = text;
        if (!IsSafeLiteral(serverPath) || (newCwd is not null && !IsSafeLiteral(newCwd)))
        {
            detail = "executable_rejected";
            return false;
        }

        if (!TryLoad(text, out var syntax, out var model, out detail) || syntax is null || model is null)
        {
            return false;
        }

        if (!TryServer(model, out var server) || server is null || DuplicateServer(model))
        {
            detail = "ambiguous";
            return false;
        }

        var commands = FindStrings(syntax, CommandPath);
        if (commands.Count != 1 || server["command"] is not string)
        {
            detail = "ambiguous";
            return false;
        }

        List<StringSite> directories = [];
        if (newCwd is not null)
        {
            directories = FindStrings(syntax, CwdPath);
            if (directories.Count != 1 || server["cwd"] is not string)
            {
                detail = "ambiguous";
                return false;
            }
        }

        var command = "'" + serverPath + "'";
        if (!TrySplice(text, commands[0].Offset, commands[0].Length, command, out updated))
        {
            detail = "ambiguous";
            return false;
        }

        if (newCwd is not null)
        {
            var cwdOffset = directories[0].Offset;
            if (commands[0].Offset < cwdOffset)
            {
                cwdOffset += command.Length - commands[0].Length;
            }

            if (!TrySplice(updated, cwdOffset, directories[0].Length, "'" + newCwd + "'", out updated))
            {
                detail = "ambiguous";
                return false;
            }
        }

        return CandidateMatches(updated, serverPath, newCwd, out detail);
    }

    public static bool SamePath(string left, string right)
    {
        try
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static bool CandidateMatches(string text, string serverPath, string? newCwd, out string detail)
    {
        if (!TryLoad(text, out _, out var model, out detail) || model is null || !TryServer(model, out var server) || server is null)
        {
            detail = detail.Length == 0 ? "read_failed" : detail;
            return false;
        }

        if (server["command"] is not string command || !string.Equals(command, serverPath, StringComparison.Ordinal))
        {
            detail = "read_failed";
            return false;
        }

        if (newCwd is not null && (server["cwd"] is not string cwd || !string.Equals(cwd, newCwd, StringComparison.Ordinal)))
        {
            detail = "read_failed";
            return false;
        }

        detail = "";
        return true;
    }

    private static bool TryLoad(string text, out DocumentSyntax? syntax, out TomlTable? model, out string detail)
    {
        syntax = null;
        model = null;
        if (text.Contains('\0', StringComparison.Ordinal))
        {
            detail = "unsupported_syntax";
            return false;
        }

        var document = SyntaxParser.Parse(text, "config.toml", validate: true);
        if (document.HasErrors)
        {
            syntax = null;
            detail = DiagnosticDetail(document);
            return false;
        }

        try
        {
            model = TomlSerializer.Deserialize<TomlTable>(text);
        }
        catch (TomlException ex)
        {
            detail = ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("already", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("conflict", StringComparison.OrdinalIgnoreCase)
                ? "duplicate_definition"
                : "unsupported_syntax";
            return false;
        }

        syntax = document;
        detail = "";
        return true;
    }

    private static string DiagnosticDetail(DocumentSyntax document)
    {
        foreach (var diagnostic in document.Diagnostics)
        {
            var message = diagnostic.Message ?? "";
            if (message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                || message.Contains("already", StringComparison.OrdinalIgnoreCase)
                || message.Contains("conflict", StringComparison.OrdinalIgnoreCase))
            {
                return "duplicate_definition";
            }
        }

        return "unsupported_syntax";
    }

    private static McpRegistrationFacts Describe(TomlTable model, DocumentSyntax syntax, McpExecutableResolution executable)
    {
        var facts = new McpRegistrationFacts();
        if (DuplicateServer(model))
        {
            facts.Registration = "conflict";
            facts.Detail = "duplicate_server";
            return facts;
        }

        if (!model.TryGetValue("mcp_servers", out var serversValue))
        {
            return Missing(facts, executable);
        }

        if (serversValue is not TomlTable servers)
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        if (!servers.TryGetValue(ServerId, out var ours))
        {
            return Missing(facts, executable);
        }

        if (ours is not TomlTable server)
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        if (server.ContainsKey("env"))
        {
            facts.Registration = "conflict";
            facts.Detail = "env";
            return facts;
        }

        if (HasNestedTable(syntax))
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        if (server.TryGetValue("enabled", out var enabled) && enabled is bool enabledFlag && !enabledFlag)
        {
            facts.Registration = "disabled";
            facts.Detail = "disabled";
            facts.CurrentPath = server.TryGetValue("command", out var disabledCommand) ? disabledCommand as string : null;
            return facts;
        }

        if (enabled is not null && enabled is not bool)
        {
            facts.Registration = "conflict";
            facts.Detail = "foreign_command";
            return facts;
        }

        if (server.TryGetValue("environment_id", out var environment) && !IsLocal(environment))
        {
            facts.Registration = "conflict";
            facts.Detail = "environment";
            return facts;
        }

        if (server.TryGetValue("args", out var args) && !IsEmptyArgs(args))
        {
            facts.Registration = "conflict";
            facts.Detail = "arguments";
            return facts;
        }

        if (!server.TryGetValue("command", out var commandValue) || commandValue is not string command || !IsOurExecutable(command))
        {
            facts.Registration = "conflict";
            facts.Detail = "foreign_command";
            return facts;
        }

        if (FindStrings(syntax, CommandPath).Count != 1)
        {
            facts.Registration = "conflict";
            facts.Detail = "ambiguous";
            return facts;
        }

        facts.CurrentPath = command;
        if (!executable.IsResolved || executable.Path is null)
        {
            facts.Registration = "failed";
            facts.Detail = executable.Detail.Length == 0 ? "executable_missing" : executable.Detail;
            return facts;
        }

        if (SamePath(command, executable.Path))
        {
            facts.Registration = "configured";
            return facts;
        }

        facts.Registration = "outdated";
        facts.CanUpdate = IsSafeLiteral(executable.Path);
        if (server.TryGetValue("cwd", out var cwd) && cwd is string directory && SamePath(directory, Path.GetDirectoryName(command) ?? ""))
        {
            var next = Path.GetDirectoryName(executable.Path);
            if (next is not null && !SamePath(directory, next) && IsSafeLiteral(next) && FindStrings(syntax, CwdPath).Count == 1)
            {
                facts.CurrentCwd = directory;
                facts.ResolvedCwd = next;
            }
        }

        return facts;
    }

    private static McpRegistrationFacts Missing(McpRegistrationFacts facts, McpExecutableResolution executable)
    {
        facts.Registration = "not_configured";
        facts.CanRegister = executable.IsResolved && executable.Path is not null && IsSafeLiteral(executable.Path);
        if (!executable.IsResolved)
        {
            facts.Registration = "failed";
            facts.Detail = executable.Detail.Length == 0 ? "executable_missing" : executable.Detail;
            facts.CanRegister = false;
        }

        return facts;
    }

    private static bool HasNestedTable(DocumentSyntax syntax)
    {
        foreach (var table in syntax.Tables)
        {
            if (table.Name is null)
            {
                continue;
            }

            var parts = KeyParts(table.Name);
            if (parts.Count > 2 && parts[0] == "mcp_servers" && parts[1] == ServerId)
            {
                return true;
            }
        }

        return false;
    }

    private static bool OwnsServer(TomlTable model) =>
        model.TryGetValue("mcp_servers", out var servers) && servers is TomlTable table && table.ContainsKey(ServerId);

    private static bool TryServer(TomlTable model, out TomlTable? server)
    {
        server = null;
        return model.TryGetValue("mcp_servers", out var servers)
            && servers is TomlTable table
            && table.TryGetValue(ServerId, out var ours)
            && (server = ours as TomlTable) is not null;
    }

    private static bool DuplicateServer(TomlTable model)
    {
        if (!model.TryGetValue("mcp_servers", out var serversValue) || serversValue is not TomlTable servers)
        {
            return false;
        }

        foreach (var pair in servers)
        {
            if (string.Equals(pair.Key, ServerId, StringComparison.Ordinal))
            {
                continue;
            }

            if (pair.Value is TomlTable table && CommandIsOurs(table))
            {
                return true;
            }

            if (pair.Value is TomlTableArray array)
            {
                foreach (var item in array)
                {
                    if (item is TomlTable element && CommandIsOurs(element))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool CommandIsOurs(TomlTable table) =>
        table.TryGetValue("command", out var value) && value is string command && IsOurExecutable(command);

    private static bool IsOurExecutable(string command)
    {
        try
        {
            return string.Equals(Path.GetFileName(command.Trim()), ExecutableFileName, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsLocal(object value) => value is string text && string.Equals(text, "local", StringComparison.Ordinal);

    private static bool IsEmptyArgs(object value) => value is TomlArray { Count: 0 };

    private static List<StringSite> FindStrings(DocumentSyntax syntax, IReadOnlyList<string> path)
    {
        var found = new List<StringSite>();
        foreach (var pair in syntax.KeyValues)
        {
            Consider(pair, [], path, found);
        }

        foreach (var table in syntax.Tables)
        {
            if (table.Name is null)
            {
                continue;
            }

            var prefix = KeyParts(table.Name);
            foreach (var pair in table.Items)
            {
                Consider(pair, prefix, path, found);
            }
        }

        return found;
    }

    private static void Consider(KeyValueSyntax pair, List<string> prefix, IReadOnlyList<string> path, List<StringSite> found)
    {
        if (pair.Key is null || pair.Value is not StringValueSyntax text || text.Token is null || text.Value is null)
        {
            return;
        }

        var parts = new List<string>(prefix);
        parts.AddRange(KeyParts(pair.Key));
        if (parts.Count != path.Count)
        {
            return;
        }

        for (var i = 0; i < path.Count; i++)
        {
            if (!string.Equals(parts[i], path[i], StringComparison.Ordinal))
            {
                return;
            }
        }

        var span = text.Token.Span;
        if (span.Length > 0)
        {
            found.Add(new StringSite(span.Offset, span.Length, text.Value));
        }
    }

    private static List<string> KeyParts(KeySyntax key)
    {
        var parts = new List<string>();
        AddPart(parts, key.Key);
        foreach (var dotted in key.DotKeys)
        {
            AddPart(parts, dotted.Key);
        }

        return parts;
    }

    private static void AddPart(List<string> parts, BareKeyOrStringValueSyntax? part)
    {
        switch (part)
        {
            case BareKeySyntax bare when bare.Key?.Text is { Length: > 0 } text:
                parts.Add(text);
                break;
            case StringValueSyntax text when text.Value is not null:
                parts.Add(text.Value);
                break;
        }
    }

    private static bool TrySplice(string text, int offset, int length, string replacement, out string updated)
    {
        var end = offset + length;
        if ((uint)offset > (uint)text.Length || (uint)end > (uint)text.Length || end < offset)
        {
            updated = text;
            return false;
        }

        updated = text[..offset] + replacement + text[end..];
        return true;
    }

    private readonly record struct StringSite(int Offset, int Length, string Value);
}

internal sealed class McpRegistrationFacts
{
    public string Registration { get; set; } = "";

    public string Detail { get; set; } = "";

    public bool CanRegister { get; set; }

    public bool CanUpdate { get; set; }

    public string? CurrentPath { get; set; }

    public string? CurrentCwd { get; set; }

    public string? ResolvedCwd { get; set; }
}
