using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;

namespace Yadg.Core.Graphics;

public sealed record GraphicFenceInfo(
    string Id,
    string? Caption,
    string Body,
    int OpeningLine
);

/// <summary>Shared recognition and literal extraction for explicit graphic fences.</summary>
public static class GraphicFence
{
    private static readonly Regex Metadata = new(
        "^graphic \\{#(?<id>[A-Za-z][A-Za-z0-9_-]*)(?: caption=\"(?<caption>[^\"]*)\")?\\}$",
        RegexOptions.CultureInvariant
    );

    public static bool IsGraphicLabel(string? info)
    {
        var first = (info ?? string.Empty).Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

        return string.Equals(first, "graphic", StringComparison.Ordinal);
    }

    public static bool TryRead(
        FencedCodeBlock block,
        string[] sourceLines,
        out GraphicFenceInfo? fence,
        out Diagnostic? diagnostic,
        string sourcePath
    )
    {
        fence = null;
        diagnostic = null;

        var info = block.Info?.Trim() ?? string.Empty;

        if (block.Line >= 0 && block.Line < sourceLines.Length)
        {
            var opening = Regex.Match(
                sourceLines[block.Line],
                @"^\s*(?:`{3,}|~{3,})(?<info>.*)$",
                RegexOptions.CultureInvariant
            );

            if (opening.Success)
            {
                info = opening.Groups["info"].Value.Trim();
            }
        }

        if (!IsGraphicLabel(info))
        {
            return false;
        }

        var match = Metadata.Match(info);

        if (!match.Success)
        {
            diagnostic = new(
                "YADG-GRAPHIC-001",
                "Graphic fence requires exactly a stable #id and optional caption=\"...\" attribute.",
                true,
                $"{sourcePath}:{block.Line + 1}"
            );

            return true;
        }

        var bodyEnd = FindClosingFence(sourceLines, block.Line);

        if (bodyEnd < 0)
        {
            diagnostic = new(
                "YADG-GRAPHIC-001",
                "Graphic fence has no matching closing fence.",
                true,
                $"{sourcePath}:{block.Line + 1}"
            );

            return true;
        }

        var body = string.Join('\n', sourceLines.Skip(block.Line + 1).Take(bodyEnd - block.Line - 1));

        fence = new(
            match.Groups["id"].Value,
            match.Groups["caption"].Success ? match.Groups["caption"].Value : null,
            body,
            block.Line + 1
        );

        return true;
    }

    private static int FindClosingFence(string[] lines, int openingLine)
    {
        if (openingLine < 0 || openingLine >= lines.Length)
        {
            return -1;
        }

        var opening = Regex.Match(lines[openingLine], @"^\s*(?<fence>`{3,}|~{3,})", RegexOptions.CultureInvariant);

        if (!opening.Success)
        {
            return -1;
        }

        var marker = opening.Groups["fence"].Value[0];
        var minimumLength = opening.Groups["fence"].Length;

        for (var line = openingLine + 1; line < lines.Length; line++)
        {
            var closing = Regex.Match(lines[line], @"^\s{0,3}(?<fence>`{3,}|~{3,})\s*$", RegexOptions.CultureInvariant);

            if (closing.Success
                && closing.Groups["fence"].Value[0] == marker
                && closing.Groups["fence"].Length >= minimumLength)
            {
                return line;
            }
        }

        return -1;
    }

    /// <summary>Returns zero-based source lines belonging to correctly identified graphic fences.</summary>
    public static HashSet<int> GraphicBodyLines(string markdown)
    {
        var source = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = source.Split('\n');
        HashSet<int> result = new();
        var ast = Markdown.Parse(source, new MarkdownPipelineBuilder().UsePipeTables().Build());

        foreach (var block in ast.Descendants().OfType<FencedCodeBlock>())
        {
            var info = block.Info?.Trim() ?? string.Empty;

            if (block.Line >= 0 && block.Line < lines.Length)
            {
                var opening = Regex.Match(
                    lines[block.Line],
                    @"^\s*(?:`{3,}|~{3,})(?<info>.*)$",
                    RegexOptions.CultureInvariant
                );

                if (opening.Success)
                {
                    info = opening.Groups["info"].Value.Trim();
                }
            }

            if (!IsGraphicLabel(info))
            {
                continue;
            }

            var start = Math.Max(0, block.Line);
            var end = LineAt(source, block.Span.End);

            for (var line = start; line <= end && line < lines.Length; line++)
            {
                result.Add(line);
            }
        }

        return result;
    }

    private static int LineAt(string source, int index)
    {
        if (source.Length == 0)
        {
            return 0;
        }

        var end = Math.Clamp(index, 0, source.Length - 1);
        int line = 0;

        for (var i = 0; i <= end; i++)
        {
            if (source[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }
}
