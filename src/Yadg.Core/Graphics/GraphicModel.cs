namespace Yadg.Core.Graphics;

internal sealed record GraphicSource(
    string Body,
    string FigureId,
    string SourcePath,
    int OpeningLine
);

internal sealed class GraphicDocument
{
    public required GraphicNode Root
    {
        get; init;
    }

    public List<GraphicDeclaration> Declarations { get; } = [];
}

internal sealed class GraphicNode
{
    public required string Kind
    {
        get; init;
    }

    public required int Line
    {
        get; init;
    }

    public Dictionary<string, string> Attributes { get; } = new(StringComparer.Ordinal);

    public string? Id
    {
        get; set;
    }

    public List<GraphicContent> Content { get; } = [];
}

internal abstract record GraphicContent(int Line);

internal sealed record GraphicMarkdown(string Source, int Line) : GraphicContent(Line);

internal sealed record GraphicChild(GraphicNode Node) : GraphicContent(Node.Line);

internal abstract record GraphicDeclaration(
    int Line,
    string Id,
    Dictionary<string, string> Attributes
);

internal sealed record GraphicAnchor(
    int Line,
    string Id,
    Dictionary<string, string> Attributes,
    string Element,
    string Name
) : GraphicDeclaration(Line, Id, Attributes);

internal sealed record GraphicWaypoint(
    int Line,
    string Id,
    Dictionary<string, string> Attributes
) : GraphicDeclaration(Line, Id, Attributes);

internal sealed record GraphicJunction(
    int Line,
    string Id,
    Dictionary<string, string> Attributes
) : GraphicDeclaration(Line, Id, Attributes);

internal sealed record GraphicConnection(
    int Line,
    string Id,
    Dictionary<string, string> Attributes,
    string Source,
    string Target
) : GraphicDeclaration(Line, Id, Attributes);

internal sealed record GraphicParseResult(GraphicDocument? Document, IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsValid => Document is not null && Diagnostics.All(diagnostic => !diagnostic.IsError);
}

internal static class GraphicParser
{
    private static readonly HashSet<string> Containers = new(StringComparer.Ordinal) { "stack", "row", "grid", "card" };

    private static readonly HashSet<string> Kinds = new(StringComparer.Ordinal) {
        "stack",
        "row",
        "grid",
        "card",
        "text",
        "table",
        "spacer",
        "icon",
        "shape",
        "bar",
        "waterfall",
        "timeline"
    };

    private static readonly System.Text.RegularExpressions.Regex IdPattern = new(
        "^[A-Za-z][A-Za-z0-9_-]*$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant
    );

    public static GraphicParseResult Parse(GraphicSource source)
    {
        Parser parser = new(source);

        return parser.Parse();
    }

    private sealed class Parser(GraphicSource source)
    {
        private readonly string[] lines = source.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace(
            '\r',
            '\n'
        ).Split(
            '\n'
        );

        private readonly List<Diagnostic> diagnostics = [];
        private int index;

        public GraphicParseResult Parse()
        {
            while (index < lines.Length && string.IsNullOrWhiteSpace(lines[index]))
            {
                index++;
            }

            if (index >= lines.Length || lines[index] != "version: 1")
            {
                Error(index, "The first nonblank graphic body line must be exactly 'version: 1'.");
            }
            else
            {
                index++;
            }

            while (index < lines.Length && string.IsNullOrWhiteSpace(lines[index]))
            {
                index++;
            }

            if (index >= lines.Length || !TryOpen(lines[index], 0, out var kind, out var attrs))
            {
                Error(index, "A graphic must have exactly one top-level stack, row, grid, or card root.");
            }

            GraphicNode? root = null;

            if (index < lines.Length && TryOpen(lines[index], 0, out kind, out attrs))
            {
                if (!Containers.Contains(kind))
                {
                    Error(index, "The graphic root must be a stack, row, grid, or card.");
                }

                root = ParseNode(kind, attrs, 0);
            }

            var document = root is null ? null : new GraphicDocument { Root = root };

            while (index < lines.Length)
            {
                if (string.IsNullOrWhiteSpace(lines[index]))
                {
                    index++;
                    continue;
                }

                var line = lines[index];

                if (line.StartsWith("anchor ", StringComparison.Ordinal))
                {
                    ParseAnchor(document);
                }
                else if (line.StartsWith("waypoint ", StringComparison.Ordinal))
                {
                    ParsePoint(document, "waypoint");
                }
                else if (line.StartsWith("junction ", StringComparison.Ordinal))
                {
                    ParsePoint(document, "junction");
                }
                else if (line.StartsWith("connect ", StringComparison.Ordinal))
                {
                    ParseConnection(document);
                }
                else
                {
                    Error(index, "Only anchor, waypoint, junction, and connect declarations may follow the root.");
                    index++;
                }
            }

            if (diagnostics.Any(diagnostic => diagnostic.IsError))
            {
                document = null;
            }

            return new(document, diagnostics);
        }

        private GraphicNode ParseNode(
            string kind,
            Dictionary<string, string> attrs,
            int indent
        )
        {
            var lineNumber = index;

            GraphicNode node = new()
            {
                Kind = kind,
                Line = lineNumber
            };

            foreach (var pair in attrs)
            {
                node.Attributes.Add(pair.Key, pair.Value);
            }

            if (node.Attributes.Remove("#id", out var id))
            {
                if (!IdPattern.IsMatch(id))
                {
                    Error(lineNumber, $"Invalid element ID '{id}'.");
                }
                else
                {
                    node.Id = id;
                }
            }

            List<string> pending = new();
            var pendingStart = index + 1;

            void Flush()
            {
                if (pending.Any(text => !string.IsNullOrWhiteSpace(text)))
                {
                    if (kind is "row" or "grid")
                    {
                        Error(pendingStart - 1, $"{kind} children must be directives; direct Markdown is not allowed.");
                    }

                    node.Content.Add(new GraphicMarkdown(string.Join('\n', pending), pendingStart));
                }

                pending.Clear();
            }

            index++;

            while (index < lines.Length)
            {
                var raw = lines[index];

                if (string.IsNullOrWhiteSpace(raw))
                {
                    pending.Add(string.Empty);
                    index++;
                    continue;
                }

                var requiredIndent = indent + 2;
                var leading = raw.Length - raw.TrimStart(' ').Length;
                var leadingWhitespace = raw.TakeWhile(character => character is ' ' or '\t');

                if (leadingWhitespace.Contains('\t'))
                {
                    Error(index, "Tabs are not supported in structural indentation.");
                }

                if (leading < requiredIndent)
                {
                    if (raw.Trim() == ":::")
                    {
                        if (leading == indent)
                        {
                            Flush();
                            index++;
                            return node;
                        }

                        Error(index, "A directive closer must match its opener indentation.");
                        index++;
                        continue;
                    }

                    Error(index, $"Nonblank directive body lines require at least {requiredIndent} leading spaces.");
                    index++;
                    continue;
                }

                var body = raw[requiredIndent..];

                if (body.StartsWith(":::", StringComparison.Ordinal))
                {
                    if (body == ":::")
                    {
                        if (leading == indent)
                        {
                            Flush();
                            index++;
                            return node;
                        }

                        pending.Add(body);
                        index++;
                        continue;
                    }

                    if (leading == requiredIndent && TryOpen(body, 0, out var childKind, out var childAttrs))
                    {
                        Flush();
                        pendingStart = index + 2;

                        if (!Containers.Contains(kind))
                        {
                            Error(index, $"Directive '{kind}' cannot contain child directives.");
                        }

                        var child = ParseNode(childKind, childAttrs, requiredIndent);

                        node.Content.Add(new GraphicChild(child));
                        pendingStart = index + 1;
                        continue;
                    }

                    if (leading == requiredIndent)
                    {
                        Error(
                            index,
                            "A line beginning with ::: at a directive boundary must be a complete known opener or matching closer."
                        );
                    }
                }

                pending.Add(body);
                index++;
            }

            Error(lineNumber, $"Directive '{kind}' is not closed.");
            Flush();
            return node;
        }

        private void ParseAnchor(GraphicDocument? document)
        {
            var line = index;
            var raw = lines[index++];
            var split = raw.IndexOf(' ');
            var brace = raw.IndexOf(" {", StringComparison.Ordinal);
            var error = "Malformed anchor declaration.";

            if (split < 0
                || brace < 0
                || !TryAttributes(raw[(brace + 1)..], out var attrs, out error))
            {
                Error(line, error ?? "Malformed anchor declaration.");
                return;
            }

            var target = raw[(split + 1)..brace].Trim();
            var dot = target?.IndexOf('.') ?? -1;

            if (dot <= 0 || dot == target!.Length - 1)
            {
                Error(line, "Anchor target must be element.name.");
                return;
            }

            if (!attrs.Remove("#id", out var id))
            {
                id = $"anchor-{line + 1}";
            }

            if (!IdPattern.IsMatch(id))
            {
                Error(line, "Anchor requires a valid identity.");
                return;
            }

            document?.Declarations.Add(new GraphicAnchor(line, id, attrs, target[..dot], target[(dot + 1)..]));
        }

        private void ParsePoint(GraphicDocument? document, string kind)
        {
            var line = index;
            var raw = lines[index++];
            var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var error = $"Malformed {kind} declaration.";

            if (parts.Length < 3
                || !IdPattern.IsMatch(parts[1])
                || !TryAttributes(string.Join(' ', parts.Skip(2)), out var attrs, out error))
            {
                Error(line, error ?? $"Malformed {kind} declaration.");
                return;
            }

            if (attrs.ContainsKey("#id"))
            {
                Error(line, $"{kind} identifier is positional and cannot repeat as an attribute.");
                return;
            }

            if (kind == "waypoint")
            {
                document?.Declarations.Add(new GraphicWaypoint(line, parts[1], attrs));
            }
            else
            {
                document?.Declarations.Add(new GraphicJunction(line, parts[1], attrs));
            }
        }

        private void ParseConnection(GraphicDocument? document)
        {
            var line = index;
            var raw = lines[index++].TrimEnd();
            var arrow = raw.IndexOf(" -> ", StringComparison.Ordinal);
            var brace = raw.IndexOf(" {", StringComparison.Ordinal);
            var endpoints = (brace < 0 ? raw : raw[..brace])["connect ".Length..];
            var error = "Malformed connect declaration.";

            if (arrow < 0 || !TryAttributes(brace < 0 ? "{}" : raw[(brace + 1)..], out var attrs, out error))
            {
                Error(line, error ?? "Malformed connect declaration.");
                return;
            }

            var sourceName = endpoints[..(arrow - "connect ".Length)].Trim();
            var targetName = endpoints[(arrow + 4 - "connect ".Length)..].Trim();
            var id = attrs.Remove("#id", out var explicitId) ? explicitId : $"edge-{line + 1}";

            if (!IdPattern.IsMatch(id)
                || sourceName.Length == 0
                || targetName.Length == 0)
            {
                Error(line, "Connection identity and endpoints must be valid.");
                return;
            }

            document?.Declarations.Add(new GraphicConnection(line, id, attrs, sourceName, targetName));
        }

        private static bool TryOpen(
            string line,
            int start,
            out string kind,
            out Dictionary<string, string> attributes
        )
        {
            kind = string.Empty;
            attributes = new(StringComparer.Ordinal);

            var text = line.TrimEnd();

            if (start > 0 && text.Length < start)
            {
                return false;
            }

            var trimmed = text[start..];

            if (!trimmed.StartsWith("::: ", StringComparison.Ordinal))
            {
                return false;
            }

            var content = trimmed[4..];
            var brace = content.IndexOf(" {", StringComparison.Ordinal);
            var candidate = brace < 0 ? content : content[..brace];

            if (!Kinds.Contains(candidate))
            {
                return false;
            }

            if (brace >= 0 && !TryAttributes(content[(brace + 1)..], out attributes, out _))
            {
                return false;
            }

            kind = candidate;
            return true;
        }

        private static bool TryAttributes(
            string text,
            out Dictionary<string, string> attrs,
            out string? error
        )
        {
            attrs = new(StringComparer.Ordinal);
            error = null;
            text = text.Trim();

            if (!text.StartsWith('{') || !text.EndsWith('}'))
            {
                error = "Attribute set must be enclosed in braces.";
                return false;
            }

            var inner = text[1..^1];
            int i = 0;

            while (i < inner.Length)
            {
                while (i < inner.Length && inner[i] is ' ' or '\t')
                {
                    i++;
                }

                if (i == inner.Length)
                {
                    break;
                }

                var start = i;
                bool quoted = false;
                bool escaped = false;

                while (i < inner.Length)
                {
                    var c = inner[i];

                    if (escaped)
                    {
                        if (c is not ('"' or '\\'))
                        {
                            error = "Only escaped quotes and escaped backslashes are valid quoted escapes.";
                            return false;
                        }

                        escaped = false;
                        i++;
                        continue;
                    }

                    if (quoted && c == '\\')
                    {
                        escaped = true;
                        i++;
                        continue;
                    }

                    if (c == '"')
                    {
                        quoted = !quoted;
                        i++;
                        continue;
                    }

                    if (!quoted && c is ' ' or '\t')
                    {
                        break;
                    }

                    if (char.IsControl(c) || c is '{' or '}')
                    {
                        error = "Attribute token contains an invalid character.";
                        return false;
                    }

                    i++;
                }

                if (quoted || escaped)
                {
                    error = "Attribute value has an unbalanced quote or escape.";
                    return false;
                }

                var token = inner[start..i];
                var keyValue = token.StartsWith('#') ? ("#id", token[1..]) : SplitKeyValue(token);
                var key = keyValue.Item1;
                var value = keyValue.Item2;

                if (key.Length == 0 || value.Length == 0)
                {
                    error = $"Malformed attribute token '{token}'.";
                    return false;
                }

                if (value.StartsWith('"')
                    && value.EndsWith('"')
                    && value.Length >= 2)
                {
                    value = value[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal).Replace(
                        "\\\\",
                        "\\",
                        StringComparison.Ordinal
                    );
                }

                if (!attrs.TryAdd(key, value))
                {
                    error = $"Duplicate attribute '{key}'.";
                    return false;
                }
            }

            return true;
        }

        private static (string, string) SplitKeyValue(string token)
        {
            var equals = token.IndexOf('=');

            return equals <= 0 ? (string.Empty, string.Empty) : (token[..equals], token[(equals + 1)..]);
        }

        private void Error(int line, string message) =>
            diagnostics.Add(new("YADG-GRAPHIC-002", message, true, $"{source.SourcePath}:{source.OpeningLine + line}"));
    }
}
