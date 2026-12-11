using System.Text;
using System.Text.Json;

namespace BimIt.Revit.Addin.Assistant;

/// <summary>
/// Splices one JSON object member. The original bytes outside that edit stay.
/// The document is not reserialized. A later JSON client can pass a different
/// parent name and server id. Key policy stays with the caller.
/// </summary>
internal static class JsonUserConfig
{
    public const int MaxBytes = 256 * 1024;

    internal readonly record struct EditSite(
        bool RootIsObject,
        bool SawParent,
        bool ParentIsObject,
        bool SawServer,
        bool ServerIsObject,
        int CommandStart,
        int CommandLength,
        int CommandCount,
        int RootEnd,
        bool RootNeedsComma,
        int ParentEnd,
        bool ParentNeedsComma);

    public static string Quote(string value) => JsonSerializer.Serialize(value);

    public static bool IsSafeCommand(string path)
    {
        if (!CodexUserConfig.IsSafeLiteral(path))
        {
            return false;
        }

        foreach (var ch in path)
        {
            if (ch == '"' || char.IsControl(ch))
            {
                return false;
            }
        }

        return true;
    }

    public static bool TryLocate(string text, string parentName, string serverId, out EditSite site, out string detail)
    {
        site = default;
        var utf8 = Encoding.UTF8.GetBytes(text);
        try
        {
            if (HasDuplicateProperty(utf8))
            {
                detail = "duplicate_definition";
                return false;
            }
        }
        catch (JsonException)
        {
            detail = "unsupported_syntax";
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                site = new EditSite(false, false, false, false, false, -1, 0, 0, -1, false, -1, false);
                detail = "";
                return true;
            }
        }
        catch (JsonException)
        {
            detail = "unsupported_syntax";
            return false;
        }

        try
        {
            site = Locate(utf8, parentName, serverId);
        }
        catch (JsonException)
        {
            detail = "unsupported_syntax";
            return false;
        }

        detail = "";
        return true;
    }

    public static string NewDocument(string parentName, string serverId, string path)
    {
        var newline = "\r\n";
        var member = ServerMember(serverId, path, newline, "      ", "    ");
        return "{" + newline
            + "  " + Quote(parentName) + ": {" + newline
            + "    " + member + newline
            + "  }" + newline
            + "}" + newline;
    }

    public static bool TryInsert(string text, EditSite site, string parentName, string serverId, string path, out string updated, out string detail)
    {
        updated = text;
        if (!IsSafeCommand(path))
        {
            detail = "executable_rejected";
            return false;
        }

        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string block;
        int offset;
        if (!site.SawParent)
        {
            if (!site.RootIsObject || site.RootEnd < 0)
            {
                detail = "ambiguous";
                return false;
            }

            offset = site.RootEnd;
            var comma = site.RootNeedsComma ? "," : "";
            block = comma + newline
                + "  " + Quote(parentName) + ": {" + newline
                + "    " + ServerMember(serverId, path, newline, "      ", "    ") + newline
                + "  }";
        }
        else if (site.ParentIsObject && !site.SawServer)
        {
            if (site.ParentEnd < 0)
            {
                detail = "ambiguous";
                return false;
            }

            offset = site.ParentEnd;
            var comma = site.ParentNeedsComma ? "," : "";
            block = comma + newline
                + "    " + ServerMember(serverId, path, newline, "      ", "    ");
        }
        else
        {
            detail = "ambiguous";
            return false;
        }

        if (!TrySplice(text, offset, 0, block, out updated))
        {
            detail = "ambiguous";
            return false;
        }

        detail = "";
        return true;
    }

    public static bool TryReplaceCommand(string text, EditSite site, string path, out string updated, out string detail)
    {
        updated = text;
        if (!IsSafeCommand(path))
        {
            detail = "executable_rejected";
            return false;
        }

        if (site.CommandCount != 1 || site.CommandStart < 0 || site.CommandLength <= 0)
        {
            detail = "ambiguous";
            return false;
        }

        if (!TrySplice(text, site.CommandStart, site.CommandLength, Quote(path), out updated))
        {
            detail = "ambiguous";
            return false;
        }

        detail = "";
        return true;
    }

    public static bool TrySplice(string text, int offset, int length, string replacement, out string updated)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        var end = offset + length;
        if ((uint)offset > (uint)utf8.Length || (uint)end > (uint)utf8.Length || end < offset)
        {
            updated = text;
            return false;
        }

        var insert = Encoding.UTF8.GetBytes(replacement);
        var next = new byte[utf8.Length - length + insert.Length];
        Buffer.BlockCopy(utf8, 0, next, 0, offset);
        Buffer.BlockCopy(insert, 0, next, offset, insert.Length);
        Buffer.BlockCopy(utf8, end, next, offset + insert.Length, utf8.Length - end);
        updated = Encoding.UTF8.GetString(next);
        return true;
    }

    private static string ServerMember(string serverId, string path, string newline, string inner, string close)
    {
        return Quote(serverId) + ": {" + newline
            + inner + "\"command\": " + Quote(path) + "," + newline
            + inner + "\"args\": []" + newline
            + close + "}";
    }

    private static bool HasDuplicateProperty(byte[] utf8)
    {
        var reader = Reader(utf8);
        var names = new Stack<HashSet<string>>();
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    names.Push(new HashSet<string>(StringComparer.Ordinal));
                    break;
                case JsonTokenType.EndObject:
                    if (names.Count == 0)
                    {
                        return true;
                    }

                    names.Pop();
                    break;
                case JsonTokenType.PropertyName:
                    if (names.Count == 0 || !names.Peek().Add(reader.GetString() ?? ""))
                    {
                        return true;
                    }

                    break;
            }
        }

        return false;
    }

    private static EditSite Locate(byte[] utf8, string parentName, string serverId)
    {
        var reader = Reader(utf8);
        var depth = 0;
        var rootValues = 0;
        var rootIsObject = false;
        var rootEnd = -1;
        var rootProperties = 0;
        var sawParent = false;
        var parentIsObject = false;
        var parentEnd = -1;
        var parentProperties = 0;
        var parentDepth = -1;
        var insideParent = false;
        var sawServer = false;
        var serverIsObject = false;
        var serverDepth = -1;
        var insideServer = false;
        var expectParent = false;
        var expectServer = false;
        var expectCommand = false;
        var commandStart = -1;
        var commandLength = 0;
        var commandCount = 0;

        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    depth++;
                    if (depth == 1)
                    {
                        rootValues++;
                        rootIsObject = true;
                    }

                    if (expectParent)
                    {
                        sawParent = true;
                        parentIsObject = true;
                        insideParent = true;
                        parentDepth = depth;
                        expectParent = false;
                    }
                    else if (expectServer)
                    {
                        sawServer = true;
                        serverIsObject = true;
                        insideServer = true;
                        serverDepth = depth;
                        expectServer = false;
                    }

                    break;
                case JsonTokenType.StartArray:
                    depth++;
                    if (depth == 1)
                    {
                        rootValues++;
                    }

                    if (expectParent)
                    {
                        sawParent = true;
                        expectParent = false;
                    }
                    else if (expectServer)
                    {
                        sawServer = true;
                        expectServer = false;
                    }

                    break;
                case JsonTokenType.EndObject:
                    if (insideServer && depth == serverDepth)
                    {
                        insideServer = false;
                    }

                    if (insideParent && depth == parentDepth)
                    {
                        parentEnd = (int)reader.TokenStartIndex;
                        insideParent = false;
                    }

                    if (depth == 1 && rootIsObject)
                    {
                        rootEnd = (int)reader.TokenStartIndex;
                    }

                    depth--;
                    break;
                case JsonTokenType.EndArray:
                    depth--;
                    break;
                case JsonTokenType.PropertyName:
                    var name = reader.GetString() ?? "";
                    if (depth == 1)
                    {
                        rootProperties++;
                        if (!sawParent && string.Equals(name, parentName, StringComparison.Ordinal))
                        {
                            expectParent = true;
                        }
                    }

                    if (insideParent && depth == parentDepth)
                    {
                        parentProperties++;
                        if (!sawServer && string.Equals(name, serverId, StringComparison.Ordinal))
                        {
                            expectServer = true;
                        }
                    }

                    if (insideServer && depth == serverDepth && string.Equals(name, "command", StringComparison.Ordinal))
                    {
                        expectCommand = true;
                    }

                    break;
                case JsonTokenType.String when expectCommand:
                    commandCount++;
                    if (commandCount == 1)
                    {
                        commandStart = (int)reader.TokenStartIndex;
                        commandLength = QuotedLength(utf8, commandStart);
                    }

                    expectCommand = false;
                    break;
                default:
                    if (expectParent || expectServer)
                    {
                        if (expectParent)
                        {
                            sawParent = true;
                        }

                        if (expectServer)
                        {
                            sawServer = true;
                        }

                        expectParent = false;
                        expectServer = false;
                    }

                    if (expectCommand)
                    {
                        commandCount++;
                        expectCommand = false;
                    }

                    if (depth == 0 && reader.TokenType is not JsonTokenType.Comment)
                    {
                        rootValues++;
                    }

                    break;
            }
        }

        if (rootValues != 1)
        {
            throw new JsonException("trailing");
        }

        return new EditSite(
            rootIsObject,
            sawParent,
            parentIsObject,
            sawServer,
            serverIsObject,
            commandStart,
            commandLength,
            commandCount,
            rootEnd,
            rootProperties > 0,
            parentEnd,
            parentProperties > 0);
    }

    private static Utf8JsonReader Reader(byte[] utf8) => new(
        utf8,
        new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false,
        });

    private static int QuotedLength(byte[] utf8, int start)
    {
        if ((uint)start >= (uint)utf8.Length || utf8[start] != (byte)'"')
        {
            return -1;
        }

        var i = start + 1;
        while (i < utf8.Length)
        {
            if (utf8[i] == (byte)'\\')
            {
                if (i + 1 >= utf8.Length)
                {
                    return -1;
                }

                i += utf8[i + 1] == (byte)'u' ? 6 : 2;
                continue;
            }

            if (utf8[i] == (byte)'"')
            {
                return i - start + 1;
            }

            i++;
        }

        return -1;
    }
}
