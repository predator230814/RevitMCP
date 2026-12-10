using System.IO;
using System.Text;

namespace BimIt.Revit.Addin.Assistant;

/// <summary>
/// Bounded reader and surgical editor for the user Codex <c>config.toml</c>.
/// A dotted table header such as <c>[mcp_servers.bim-it_revit]</c> is supported.
/// Quoted keys, dotted assignments, inline tables, multiline strings, duplicate
/// definitions, and nested tables are rejected and nothing is written.
/// </summary>
internal static class CodexUserConfig
{
    public const string ServerId = "bim-it_revit";
    public const string ServerTable = "mcp_servers.bim-it_revit";
    public const string ExecutableFileName = "BimIt.Revit.Server.exe";
    public const int MaxBytes = 256 * 1024;

    public static bool IsSafeLiteral(string path)
        => path.Length > 0 && path.IndexOf('\'') < 0 && path.IndexOf('\r') < 0 && path.IndexOf('\n') < 0;

    public static string NewDocument(string serverPath)
    {
        if (!TryAppend("", serverPath, out var text, out _))
        {
            throw new InvalidOperationException("The server path cannot be written as a TOML literal.");
        }

        return text;
    }

    public static bool TryInspect(string text, McpExecutableResolution executable, out McpRegistrationFacts facts, out string detail)
    {
        facts = new McpRegistrationFacts();
        if (!TryParse(text, out var model, out detail))
        {
            facts.Registration = "failed";
            facts.Detail = detail;
            return false;
        }

        facts = Describe(model, executable);
        detail = "";
        return true;
    }

    public static bool TryAppend(string text, string serverPath, out string updated, out string detail)
    {
        updated = text;
        if (!IsSafeLiteral(serverPath))
        {
            detail = "executable_rejected";
            return false;
        }

        var nl = NewlineOf(text);
        var separator = text.Length == 0 || text.EndsWith('\n') ? "" : nl;
        updated = text
            + separator
            + "[mcp_servers.bim-it_revit]" + nl
            + "command = '" + serverPath + "'" + nl
            + "args = []" + nl
            + "enabled = true" + nl;
        detail = "";
        return true;
    }

    public static bool TryUpdate(string text, string serverPath, out string updated, out string detail)
    {
        updated = text;
        if (!IsSafeLiteral(serverPath))
        {
            detail = "executable_rejected";
            return false;
        }

        if (!TryParse(text, out var model, out detail))
        {
            return false;
        }

        var ours = model.Find(ServerTable);
        var command = ours?.Find("command");
        if (ours is null || command is null || !TryDecodeString(command.Core, out var current) || !IsServerFile(current))
        {
            detail = "foreign_command";
            return false;
        }

        string serverFull;
        string? newDirectory;
        try
        {
            serverFull = Path.GetFullPath(serverPath);
            newDirectory = Path.GetDirectoryName(serverFull);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            detail = "executable_rejected";
            return false;
        }

        if (newDirectory is null || !IsSafeLiteral(newDirectory))
        {
            detail = "executable_rejected";
            return false;
        }

        ReplaceValue(model.Lines[command.LineIndex], "command", serverFull);

        var cwd = ours.Find("cwd");
        if (cwd is not null
            && TryDecodeString(cwd.Core, out var cwdPath)
            && TryDirectory(current, out var oldDirectory)
            && SamePath(cwdPath, oldDirectory)
            && !SamePath(cwdPath, newDirectory))
        {
            ReplaceValue(model.Lines[cwd.LineIndex], "cwd", newDirectory);
        }

        updated = Join(model.Lines);
        detail = "";
        return true;
    }

    private static McpRegistrationFacts Describe(CodexModel model, McpExecutableResolution executable)
    {
        var facts = new McpRegistrationFacts();
        if (AnotherServerLaunchesOurs(model))
        {
            facts.Registration = "conflict";
            facts.Detail = "duplicate_server";
            return facts;
        }

        var ours = model.Find(ServerTable);
        if (ours is null)
        {
            facts.Registration = "not_configured";
            facts.CanRegister = executable.IsResolved && IsSafeLiteral(executable.Path!);
            return facts;
        }

        var enabled = ours.Find("enabled");
        if (enabled is not null)
        {
            if (enabled.Core == "false")
            {
                facts.Registration = "disabled";
                facts.Detail = "disabled";
                return facts;
            }

            if (enabled.Core != "true")
            {
                facts.Registration = "conflict";
                facts.Detail = "foreign_command";
                return facts;
            }
        }

        var command = ours.Find("command");
        if (command is null || !TryDecodeString(command.Core, out var current) || !IsServerFile(current))
        {
            facts.Registration = "conflict";
            facts.Detail = "foreign_command";
            return facts;
        }

        var args = ours.Find("args");
        if (args is not null && !ArgsAreEmpty(args.Core))
        {
            facts.Registration = "conflict";
            facts.Detail = "arguments";
            return facts;
        }

        if (ours.Find("env") is not null)
        {
            facts.Registration = "conflict";
            facts.Detail = "env";
            return facts;
        }

        var environment = ours.Find("environment_id");
        if (environment is not null && !IsLocalEnvironment(environment.Core))
        {
            facts.Registration = "conflict";
            facts.Detail = "environment";
            return facts;
        }

        facts.CurrentPath = current;
        if (!executable.IsResolved || !IsSafeLiteral(executable.Path!))
        {
            facts.Registration = "failed";
            facts.Detail = executable.Kind == "rejected" || (executable.IsResolved && !IsSafeLiteral(executable.Path!))
                ? "executable_rejected"
                : executable.Detail;
            return facts;
        }

        if (SamePath(current, executable.Path!))
        {
            facts.Registration = "configured";
            return facts;
        }

        facts.Registration = "outdated";
        facts.CanUpdate = true;
        return facts;
    }

    private static bool AnotherServerLaunchesOurs(CodexModel model)
    {
        foreach (var table in model.Tables)
        {
            if (table.Name == ServerTable || !table.Name.StartsWith("mcp_servers.", StringComparison.Ordinal))
            {
                continue;
            }

            if (table.Name.Count(character => character == '.') != 1)
            {
                continue;
            }

            var command = table.Find("command");
            if (command is not null && TryDecodeString(command.Core, out var path) && IsServerFile(path))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryParse(string text, out CodexModel model, out string detail)
    {
        model = new CodexModel();
        detail = "unsupported_syntax";
        if (text.Contains('\0') || text.Contains("\"\"\"", StringComparison.Ordinal) || text.Contains("'''", StringComparison.Ordinal))
        {
            return false;
        }

        var lines = Split(text);
        var root = new CodexTable("");
        var current = root;
        model.Tables.Add(root);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            model.Lines.Add(line);
            var trimmed = line.Content.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            if (trimmed.StartsWith('['))
            {
                if (!TryHeader(trimmed, out var name))
                {
                    return false;
                }

                if (!names.Add(name))
                {
                    detail = "duplicate_definition";
                    return false;
                }

                current = new CodexTable(name);
                model.Tables.Add(current);
                continue;
            }

            if (!TryAssignment(line.Content, out var key, out var core))
            {
                return false;
            }

            if (current.Find(key) is not null)
            {
                detail = "duplicate_definition";
                return false;
            }

            current.Assignments.Add(new CodexAssignment(key, core, model.Lines.Count - 1));
        }

        detail = "";
        return true;
    }

    private static bool TryHeader(string trimmed, out string name)
    {
        name = "";
        var body = StripComment(trimmed).Trim();
        if (body.Length < 3 || body[0] != '[' || body[^1] != ']' || body.StartsWith("[[", StringComparison.Ordinal))
        {
            return false;
        }

        var inner = body[1..^1].Trim();
        if (inner.Length == 0 || inner.Contains('"') || inner.Contains('\'') || inner.Contains('[') || inner.Contains(']'))
        {
            return false;
        }

        var parts = inner.Split('.');
        if (parts.Length is < 1 or > 2)
        {
            return false;
        }

        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = parts[i].Trim();
            if (!IsBare(parts[i]))
            {
                return false;
            }
        }

        name = string.Join('.', parts);
        return true;
    }

    private static bool TryAssignment(string content, out string key, out string core)
    {
        key = "";
        core = "";
        var withoutComment = StripComment(content);
        var eq = withoutComment.IndexOf('=');
        if (eq <= 0)
        {
            return false;
        }

        key = withoutComment[..eq].Trim();
        if (!IsBare(key))
        {
            return false;
        }

        core = withoutComment[(eq + 1)..].Trim();
        return IsSupportedValue(core);
    }

    private static bool IsBare(string key)
    {
        if (key.Length == 0)
        {
            return false;
        }

        foreach (var character in key)
        {
            if (character is not ((>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSupportedValue(string core)
    {
        var index = 0;
        if (!TryConsumeValue(core, ref index))
        {
            return false;
        }

        SkipWs(core, ref index);
        return index == core.Length;
    }

    private static bool TryConsumeValue(string text, ref int index)
    {
        SkipWs(text, ref index);
        if (index >= text.Length)
        {
            return false;
        }

        var character = text[index];
        if (character == '\'')
        {
            return TryLiteral(text, ref index);
        }

        if (character == '"')
        {
            return TryBasic(text, ref index, out _);
        }

        if (character == '[')
        {
            return TryArray(text, ref index);
        }

        if (character == '{')
        {
            return false;
        }

        if (Match(text, index, "true"))
        {
            index += 4;
            return true;
        }

        if (Match(text, index, "false"))
        {
            index += 5;
            return true;
        }

        return TryNumber(text, ref index);
    }

    private static bool TryLiteral(string text, ref int index)
    {
        index++;
        while (index < text.Length)
        {
            if (text[index] == '\'')
            {
                index++;
                return true;
            }

            index++;
        }

        return false;
    }

    private static bool TryBasic(string text, ref int index, out string decoded)
    {
        decoded = "";
        index++;
        var buffer = new StringBuilder();
        while (index < text.Length)
        {
            var character = text[index++];
            if (character == '"')
            {
                decoded = buffer.ToString();
                return true;
            }

            if (character != '\\')
            {
                buffer.Append(character);
                continue;
            }

            if (index >= text.Length || !TryEscape(text[index++], out var escaped))
            {
                return false;
            }

            buffer.Append(escaped);
        }

        return false;
    }

    private static bool TryEscape(char character, out char escaped)
    {
        escaped = character switch
        {
            '\\' => '\\',
            '"' => '"',
            'n' => '\n',
            't' => '\t',
            'r' => '\r',
            'b' => '\b',
            'f' => '\f',
            _ => '\0',
        };
        return escaped != '\0' || character == '\0';
    }

    private static bool TryArray(string text, ref int index)
    {
        index++;
        SkipWs(text, ref index);
        if (index < text.Length && text[index] == ']')
        {
            index++;
            return true;
        }

        while (true)
        {
            if (!TryConsumeValue(text, ref index))
            {
                return false;
            }

            SkipWs(text, ref index);
            if (index >= text.Length)
            {
                return false;
            }

            if (text[index] == ']')
            {
                index++;
                return true;
            }

            if (text[index] != ',')
            {
                return false;
            }

            index++;
        }
    }

    private static bool TryNumber(string text, ref int index)
    {
        var start = index;
        if (text[index] is '+' or '-')
        {
            index++;
        }

        if (index >= text.Length || !char.IsDigit(text[index]))
        {
            index = start;
            return false;
        }

        while (index < text.Length && char.IsDigit(text[index]))
        {
            index++;
        }

        return true;
    }

    private static bool TryDecodeString(string core, out string content)
    {
        content = "";
        if (core.Length >= 2 && core[0] == '\'' && core[^1] == '\'')
        {
            content = core[1..^1];
            return !content.Contains('\'');
        }

        if (core.Length >= 2 && core[0] == '"')
        {
            var index = 0;
            return TryBasic(core, ref index, out content) && index == core.Length;
        }

        return false;
    }

    private static bool ArgsAreEmpty(string core)
    {
        var trimmed = core.Trim();
        return trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[^1] == ']' && trimmed[1..^1].Trim().Length == 0;
    }

    private static bool IsLocalEnvironment(string core)
        => core == "local" || core == "\"local\"" || core == "'local'";

    private static bool IsServerFile(string path)
    {
        try
        {
            return string.Equals(Path.GetFileName(path), ExecutableFileName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    internal static bool SamePath(string left, string right)
    {
        try
        {
            return string.Equals(Path.GetFullPath(left.Trim()), Path.GetFullPath(right.Trim()), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static bool TryDirectory(string path, out string directory)
    {
        directory = "";
        try
        {
            var full = Path.GetDirectoryName(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(full))
            {
                return false;
            }

            directory = full;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static void ReplaceValue(SourceLine line, string key, string value)
    {
        var comment = TrailingComment(line.Content);
        var suffix = comment.Length == 0 ? "" : " " + comment;
        line.Content = Indent(line.Content) + key + " = '" + value + "'" + suffix;
    }

    private static string Indent(string content)
    {
        var index = 0;
        while (index < content.Length && content[index] is ' ' or '\t')
        {
            index++;
        }

        return content[..index];
    }

    private static string TrailingComment(string content)
    {
        var stripped = StripComment(content);
        return content[stripped.Length..].TrimStart();
    }

    private static string StripComment(string content)
    {
        var single = false;
        var quote = false;
        for (var i = 0; i < content.Length; i++)
        {
            var character = content[i];
            if (quote && character == '\\')
            {
                i++;
                continue;
            }

            if (character == '\'' && !quote)
            {
                single = !single;
            }
            else if (character == '"' && !single)
            {
                quote = !quote;
            }
            else if (character == '#' && !single && !quote)
            {
                return content[..i];
            }
        }

        return content;
    }

    private static void SkipWs(string text, ref int index)
    {
        while (index < text.Length && text[index] is ' ' or '\t')
        {
            index++;
        }
    }

    private static bool Match(string text, int index, string token)
        => index + token.Length <= text.Length && text.AsSpan(index, token.Length).SequenceEqual(token);

    private static string NewlineOf(string text)
        => text.Contains("\r\n", StringComparison.Ordinal) || text.Length == 0 ? "\r\n" : "\n";

    private static List<SourceLine> Split(string text)
    {
        var lines = new List<SourceLine>();
        var index = 0;
        while (index < text.Length)
        {
            var start = index;
            while (index < text.Length && text[index] != '\n' && text[index] != '\r')
            {
                index++;
            }

            var content = text[start..index];
            var newline = "";
            if (index < text.Length && text[index] == '\r')
            {
                newline += "\r";
                index++;
            }

            if (index < text.Length && text[index] == '\n')
            {
                newline += "\n";
                index++;
            }

            lines.Add(new SourceLine(content, newline));
        }

        return lines;
    }

    private static string Join(List<SourceLine> lines)
    {
        var builder = new StringBuilder();
        foreach (var line in lines)
        {
            builder.Append(line.Content);
            builder.Append(line.Newline);
        }

        return builder.ToString();
    }

    private sealed class CodexModel
    {
        public List<SourceLine> Lines { get; } = [];

        public List<CodexTable> Tables { get; } = [];

        public CodexTable? Find(string name)
        {
            foreach (var table in Tables)
            {
                if (table.Name == name)
                {
                    return table;
                }
            }

            return null;
        }
    }

    private sealed class CodexTable(string name)
    {
        public string Name { get; } = name;

        public List<CodexAssignment> Assignments { get; } = [];

        public CodexAssignment? Find(string key)
        {
            foreach (var assignment in Assignments)
            {
                if (assignment.Key == key)
                {
                    return assignment;
                }
            }

            return null;
        }
    }

    private sealed class CodexAssignment(string key, string core, int lineIndex)
    {
        public string Key { get; } = key;

        public string Core { get; } = core;

        public int LineIndex { get; } = lineIndex;
    }

    private sealed class SourceLine(string content, string newline)
    {
        public string Content { get; set; } = content;

        public string Newline { get; } = newline;
    }
}

internal sealed class McpRegistrationFacts
{
    public string Registration { get; set; } = "failed";

    public string Detail { get; set; } = "";

    public bool CanRegister { get; set; }

    public bool CanUpdate { get; set; }

    public string? CurrentPath { get; set; }
}
