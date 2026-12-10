using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Yadg.Core.Graphics;

namespace Yadg.Core;

public static class MarkdownDocumentParser
{
    public const string MermaidRetiredCode = "YADG-MIGRATE-MERMAID-001";
    public const string MermaidRetiredMessage = "Mermaid fences are retired and unsupported; replace the fence label with `diagramforge {#id caption=\"...\"}` keeping the ID and caption, then run yadg check. Adapt unsupported native Mermaid syntax manually; there is no automatic translation.";
    public const string DiagramForgeFenceCode = "YADG-DIAGRAMFORGE-001";
    public const string DiagramForgeEmptyCode = "YADG-DIAGRAMFORGE-002";

    private static readonly Regex StableId = new(
        @"^(?<text>.*?)\s*\{#(?<id>[A-Za-z][A-Za-z0-9_-]*)\}\s*$",
        RegexOptions.Compiled
    );

    private static readonly Regex TableId = new(
        "^\\s*" + AuthoredIdentity.AttributeBlockPattern + "\\s*$",
        RegexOptions.Compiled
    );

    // A paragraph that starts like attribute metadata but is not valid metadata is an error, never silent text.
    private static readonly Regex MetadataLike = new(
        "^\\{\\s*(?:#|caption\\s*=)",
        RegexOptions.Compiled
    );

    // Standalone local image block: optional trailing {#id}; no title, caption attribute, or inline content.
    private static readonly Regex FigureLine = new(
        "^\\s*!\\[(?<alt>.*?)\\]\\((?<path>[^\\s\\)]+)(?:\\s+\"(?<title>[^\"]*)\")?\\)(?:\\{#(?<id>" + AuthoredIdentity.IdPattern + ")\\})?\\s*$",
        RegexOptions.Compiled
    );

    private static readonly Regex DiagramForgeInfo = AuthoredIdentity.LabelInfo("diagramforge");

    private static readonly Regex DiagramInfo = AuthoredIdentity.LabelInfo("diagram");

    private static readonly Regex TextDiagramInfo = AuthoredIdentity.LabelInfo("text");

    private static readonly Regex SvgInfo = AuthoredIdentity.LabelInfo("svg");

    /// <param name="thematicBreakPolicy">Explicit "error" or "ignore"; null selects the DOCX default (native rule).</param>
    /// <param name="yolo">Best-effort recovery: explicit error breaks are omitted with one degradation each.</param>
    public static ParseResult Parse(
        string markdown,
        string location = "<input>",
        string? thematicBreakPolicy = null,
        string codeInlinePolicy = "style",
        bool diagramsAutoDetect = false,
        bool yolo = false
    )
    {
        var pipeline = new MarkdownPipelineBuilder().UsePipeTables().UseGridTables().UseGenericAttributes().UseEmphasisExtras(
            EmphasisExtraOptions.Strikethrough
        ).UseTaskLists().Build();

        List<Diagnostic> diagnostics = new();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var normalizedSource = string.Join('\n', lines);
        var initialAst = Markdown.ToHtml(normalizedSource, new StringWriter(), pipeline);

        var codeLineRanges = initialAst.OfType<CodeBlock>().Select(
            code => (Start: code.Line, End: LineAt(normalizedSource, code.Span.End))
        ).ToArray();

        Dictionary<int, Match> tableAttributeLines = new();
        var parseLines = (string[])lines.Clone();

        for (var i = 0; i < lines.Length; i++)
        {
            if (codeLineRanges.Any(range => i >= range.Start && i <= range.End))
            {
                continue;
            }

            var match = TableId.Match(lines[i]);

            if (match.Success)
            {
                tableAttributeLines[i] = match;
                parseLines[i] = string.Empty;
            }
            else if (i > 0
                && MetadataLike.IsMatch(lines[i])
                && (lines[i - 1].TrimStart().StartsWith('|') || lines[i - 1].TrimStart().StartsWith('+')))
            {
                // Markdig would read this line as another table row; malformed metadata must be an error, not cell text.
                diagnostics.Add(
                    new(
                        "YADG-META-001",
                        "Malformed table attribute metadata '" + lines[i].Trim() + "'; use {#id}, {caption=\"...\"} or {#id caption=\"...\"} with an unreserved ID.",
                        true,
                        $"{location}:{i + 1}:1"
                    )
                );

                parseLines[i] = string.Empty;
            }
        }

        var parseSource = string.Join('\n', parseLines);
        // Keep table metadata out of Markdig's row parser, then attach it to the table identified by the AST line span.
        var ast = Markdown.ToHtml(parseSource, new StringWriter(), pipeline);

        var headingMetadata = lines.Select(
            line => Regex.Match(line, @"^(?<marks>#{1,6})\s+(?<text>.+?)(?:\s*\{#(?<id>[A-Za-z][A-Za-z0-9_-]*)\})?\s*$")
        )
            .Where(
                m => m.Success
            ).Select(
                m => (Text: Regex.Replace(m.Groups["text"].Value.Trim(), @"\s*\{#[A-Za-z][A-Za-z0-9_-]*\}$", ""), Id: m.Groups["id"].Success
                    ? m.Groups["id"].Value
                    : null)
            ).ToArray();

        List<YadgBlock> blocks = new();
        int headingOrdinal = 0;
        var astBlocks = ast.ToArray();
        HashSet<int> attachedTableAttributeLines = new();

        for (var astIndex = 0; astIndex < astBlocks.Length; astIndex++)
        {
            var block = astBlocks[astIndex];

            if (block is Table table)
            {
                var tableEnd = table.OfType<TableRow>().SelectMany(row => row.OfType<TableCell>()).Select(
                    cell => cell.Span.End
                ).DefaultIfEmpty(
                    table.Span.End
                ).Max();

                tableEnd = Math.Max(tableEnd, table.Span.End);

                var lastCellLine = table.OfType<TableRow>().SelectMany(row => row.OfType<TableCell>()).Select(
                    cell => cell.Line
                ).DefaultIfEmpty(
                    LineAt(parseSource, tableEnd)
                ).Max();

                var tableEndLine = Math.Max(lastCellLine, LineAt(parseSource, tableEnd));

                var gridTable = table.OfType<TableRow>().SelectMany(row => row.OfType<TableCell>()).Any(
                    cell => cell.ColumnIndex >= 0
                );

                var attrLineIndex = tableEndLine + (gridTable ? 2 : 1); // GridTable spans omit its closing separator line.

                var attrMatch = tableAttributeLines.TryGetValue(attrLineIndex, out var matchedAttribute)
                    ? matchedAttribute
                    : Match.Empty;

                if (attrMatch.Success)
                {
                    attachedTableAttributeLines.Add(attrLineIndex);
                }

                var attrs = table.TryGetAttributes();
                var id = attrs?.Id;
                var caption = attrs?.Properties?.FirstOrDefault(p => p.Key == "caption").Value as string;

                if (attrMatch.Success)
                {
                    id ??= AuthoredIdentity.Group(attrMatch, "id");
                    caption ??= AuthoredIdentity.Group(attrMatch, "caption");
                }

                var convertedTable = ConvertTable(table, id, caption, diagnostics, location, codeInlinePolicy);

                if (convertedTable is not null)
                {
                    blocks.Add(convertedTable);
                }

                continue;
            }

            var converted = ConvertBlock(
                block,
                diagnostics,
                location,
                headingMetadata,
                ref headingOrdinal,
                thematicBreakPolicy,
                codeInlinePolicy,
                diagramsAutoDetect,
                lines,
                yolo
            );

            if (converted is not null)
            {
                blocks.Add(converted);
            }
        }

        foreach (var attributeLine in tableAttributeLines.Keys.Except(attachedTableAttributeLines))
        {
            diagnostics.Add(
                new(
                    "YADG-TABLE-005",
                    "Table attribute line must immediately follow exactly one parsed Markdig table.",
                    true,
                    $"{location}:{attributeLine + 1}:1"
                )
            );
        }

        Dictionary<string, YadgSection> sections = new(StringComparer.Ordinal);
        Dictionary<string, YadgTable> tables = new(StringComparer.Ordinal);
        Dictionary<string, YadgFigure> figures = new(StringComparer.Ordinal);

        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i] is YadgHeading { Id: not null } heading)
            {
                var end = blocks.Count;

                for (var j = i + 1; j < blocks.Count; j++)
                {
                    if (blocks[j] is YadgHeading next && next.Level <= heading.Level)
                    {
                        end = j;
                        break;
                    }
                }

                AddReference(
                    sections,
                    heading.Id!,
                    new YadgSection(heading.Id!, heading, blocks[(i + 1)..end]),
                    diagnostics,
                    location
                );
            }

            if (blocks[i] is YadgTable table)
            {
                AddReference(tables, table.Id, table, diagnostics, location);
            }

            if (blocks[i] is YadgFigure figure)
            {
                AddReference(figures, figure.Id, figure, diagnostics, location);
            }
        }

        return new(new YadgDocument(blocks, sections, tables, figures), diagnostics);
    }

    public static YadgDocument Merge(IEnumerable<(string Location, ParseResult Result)> sources, List<Diagnostic> diagnostics)
    {
        List<YadgBlock> allBlocks = new();
        Dictionary<string, YadgSection> sections = new(StringComparer.Ordinal);
        Dictionary<string, YadgTable> tables = new(StringComparer.Ordinal);
        Dictionary<string, YadgFigure> figures = new(StringComparer.Ordinal);

        foreach (var (location, result) in sources)
        {
            diagnostics.AddRange(result.Diagnostics);

            if (result.Document is null)
            {
                continue;
            }

            allBlocks.AddRange(result.Document.Blocks);

            foreach (var item in result.Document.References)
            {
                AddGlobal(item.Key, item.Value, sections, tables, figures, diagnostics, location);
            }

            foreach (var item in result.Document.Tables)
            {
                AddGlobal(item.Key, item.Value, sections, tables, figures, diagnostics, location);
            }

            foreach (var item in result.Document.Figures)
            {
                AddGlobal(item.Key, item.Value, sections, tables, figures, diagnostics, location);
            }
        }

        return new(allBlocks, sections, tables, figures);
    }

    private static void AddGlobal(
        string id,
        object value,
        Dictionary<string, YadgSection> sections,
        Dictionary<string, YadgTable> tables,
        Dictionary<string, YadgFigure> figures,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        if (sections.ContainsKey(id)
            || tables.ContainsKey(id)
            || figures.ContainsKey(id))
        {
            diagnostics.Add(
                new("YADG-REF-002", $"Duplicate stable ID '{id}' across workspace object types.", true, location)
            );

            return;
        }

        switch (value)
        {
            case YadgSection section:
                sections.Add(id, section);
                break;
            case YadgTable table:
                tables.Add(id, table);
                break;
            case YadgFigure figure:
                figures.Add(id, figure);
                break;
        }
    }

    private static void AddReference<T>(
        Dictionary<string, T> target,
        string id,
        T value,
        List<Diagnostic> diagnostics,
        string location
    ) where T : class
    {
        if (!target.TryAdd(id, value))
        {
            diagnostics.Add(new("YADG-REF-002", $"Duplicate stable ID '{id}'.", true, location));
        }
    }

    private static YadgBlock? ConvertBlock(
        Block block,
        List<Diagnostic> diagnostics,
        string location,
        IReadOnlyList<(string Text, string? Id)> headings,
        ref int headingOrdinal,
        string? thematicBreakPolicy,
        string codeInlinePolicy,
        bool diagramsAutoDetect,
        string[] sourceLines,
        bool yolo = false
    )
    {
        if (block is ThematicBreakBlock)
        {
            // The AST node is the oracle: literal markers, Setext underlines, list markers and fenced bodies never reach here.
            switch (thematicBreakPolicy ?? "render")
            {
                case "ignore":
                    return null;
                case "error" when yolo:
                    diagnostics.Add(
                        Positioned(
                            "YADG-YOLO-MD-001",
                            "Markdown thematic break omitted; fallback: no thematic-break output.",
                            block,
                            location
                        ) with
                        {
                            IsError = false,
                            IsDegradation = true
                        }
                    );

                    return null;
                case "error":
                    diagnostics.Add(
                        Positioned(
                            "YADG-MD-UNSUPPORTED",
                            "Unsupported Markdown construct 'thematic break'.",
                            block,
                            location
                        )
                    );

                    return null;
                default:
                    return new YadgThematicBreak();
            }
        }

        if (block is LinkReferenceDefinitionGroup)
        {
            return null;
        }

        if (block is HeadingBlock heading)
        {
            var text = InlineText(heading.Inline);
            var match = StableId.Match(text);
            var metadata = headingOrdinal < headings.Count ? headings[headingOrdinal] : (null, null);

            headingOrdinal++;

            return metadata.Item1 is not null
                ? new YadgHeading(heading.Level, metadata.Item1, metadata.Item2)
                : match.Success
                    ? new YadgHeading(heading.Level, match.Groups["text"].Value, match.Groups["id"].Value)
                    : new YadgHeading(heading.Level, text);
        }

        if (block is ListBlock list)
        {
            return ConvertList(list, diagnostics, location, codeInlinePolicy, 0);
        }

        if (block is QuoteBlock quote)
        {
            List<YadgBlock> children = new();
            int nestedHeadingOrdinal = 0;

            foreach (var child in quote)
            {
                if (child is not ParagraphBlock and not QuoteBlock)
                {
                    diagnostics.Add(
                        Positioned(
                            "YADG-QUOTE-001",
                            $"Blockquote content '{child.GetType().Name}' is unsupported; only paragraphs and nested blockquotes are supported.",
                            child,
                            location
                        )
                    );

                    continue;
                }

                var converted = ConvertBlock(
                    child,
                    diagnostics,
                    location,
                    Array.Empty<(string, string?)>(),
                    ref nestedHeadingOrdinal,
                    thematicBreakPolicy,
                    codeInlinePolicy,
                    diagramsAutoDetect,
                    sourceLines,
                    yolo
                );

                if (converted is not null)
                {
                    children.Add(converted);
                }
            }

            return new YadgBlockQuote(children);
        }

        if (block is CodeBlock codeBlock and not FencedCodeBlock)
        {
            var text = codeBlock.Lines.ToString();

            return new YadgCodeBlock(text, (codeBlock as FencedCodeBlock)?.Info?.Trim());
        }

        if (block is FencedCodeBlock fenced)
        {
            var openingLine = block.Line >= 0 && block.Line < sourceLines.Length
                ? sourceLines[block.Line]
                : string.Empty;

            var opening = Regex.Match(openingLine, @"^\s*(?:`{3,}|~{3,})(?<info>.*)$");
            var info = opening.Success ? opening.Groups["info"].Value.Trim() : fenced.Info?.Trim() ?? string.Empty;
            var token = Regex.Match(info, @"^(?<language>[^\s]+)(?:\s+(?<arguments>.*))?$");
            var language = token.Success ? token.Groups["language"].Value : string.Empty;

            var arguments = token.Success && token.Groups["arguments"].Success
                ? token.Groups["arguments"].Value.Trim()
                : string.Empty;

            var isExplicitDiagram = string.Equals(language, "diagram", StringComparison.OrdinalIgnoreCase);

            if (isExplicitDiagram)
            {
                var diagramMetadata = DiagramInfo.Match(info);

                if (!diagramMetadata.Success)
                {
                    diagnostics.Add(
                        Positioned(
                            "YADG-DIAGRAM-001",
                            "Diagram fence metadata must be omitted or use {#id}, {caption=\"...\"} or {#id caption=\"...\"}.",
                            block,
                            location
                        )
                    );

                    return null;
                }

                var parsed = TextDiagramParser.Parse(fenced.Lines.ToString());

                if (!parsed.Success)
                {
                    diagnostics.Add(
                        Positioned("YADG-DIAGRAM-002", parsed.Error ?? "Diagram geometry is invalid.", block, location)
                    );

                    return null;
                }

                if (parsed.Model!.HasInvalidOcclusion)
                {
                    diagnostics.Add(
                        Positioned(
                            "YADG-DIAGRAM-003",
                            "Diagram contains an uncovered or ambiguous missing rectangle edge.",
                            block,
                            location
                        )
                    );

                    return null;
                }

                if (parsed.Model.Cells.Count == 0)
                {
                    diagnostics.Add(
                        Positioned(
                            "YADG-DIAGRAM-002",
                            "Diagram source contains no connected drawing geometry.",
                            block,
                            location
                        )
                    );

                    return null;
                }

                return new YadgFigure(
                    AuthoredIdentity.ForObject(AuthoredIdentity.Group(diagramMetadata, "id")),
                    AuthoredIdentity.Group(diagramMetadata, "caption") ?? string.Empty,
                    "<generated-diagram.svg>",
                    location
                )
                {
                    GeneratedSvg = parsed.Model.Svg,
                    SourceLine = block.Line + 1
                };
            }

            if (diagramsAutoDetect
                && (language.Length == 0 || language == "text")
                && (language.Length == 0
                    ? arguments.Length == 0
                    : arguments.Length == 0 || TextDiagramInfo.IsMatch(info)))
            {
                string? id = null;
                string? caption = null;
                bool hasMetadata = false;

                if (language == "text" && arguments.Length > 0)
                {
                    var candidateMetadata = TextDiagramInfo.Match(info);

                    if (candidateMetadata.Success)
                    {
                        hasMetadata = true;
                        id = AuthoredIdentity.Group(candidateMetadata, "id");
                        caption = AuthoredIdentity.Group(candidateMetadata, "caption");
                    }
                    else
                    {
                        goto NotDiagramCandidate;
                    }
                }

                var parsed = TextDiagramParser.Parse(fenced.Lines.ToString());

                if (parsed.Success && parsed.Model!.HasStrongGeometry)
                {
                    if (hasMetadata)
                    {
                        return new YadgFigure(
                            AuthoredIdentity.ForObject(id),
                            caption ?? string.Empty,
                            "<generated-diagram.svg>",
                            location
                        )
                        {
                            GeneratedSvg = parsed.Model.Svg,
                            SourceLine = block.Line + 1
                        };
                    }

                    return new YadgDiagram(parsed.Model.Svg, location);
                }
            }

        NotDiagramCandidate:
            if (string.Equals(language, "mermaid", StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(Positioned(MermaidRetiredCode, MermaidRetiredMessage, block, location));
                return null;
            }

            if (string.Equals(language, "graphic", StringComparison.Ordinal))
            {
                if (!GraphicFence.TryRead(fenced, sourceLines, out var graphic, out var graphicError, location))
                {
                    return new YadgCodeBlock(fenced.Lines.ToString(), info);
                }

                if (graphicError is not null)
                {
                    diagnostics.Add(graphicError);
                    return null;
                }

                return new YadgFigure(
                    graphic!.Id,
                    graphic.Caption ?? string.Empty,
                    "<generated-graphic.svg>",
                    location,
                    null,
                    graphic.Body
                )
                {
                    SourceLine = graphic.OpeningLine,
                    GeneratedSourceType = GeneratedSourceType.Graphics,
                };
            }

            if (string.Equals(language, "svg", StringComparison.Ordinal))
            {
                var match = SvgInfo.Match(info);

                var body = fenced.Lines.ToString();
                var validation = GeneratedSvgValidator.Validate(body);

                if (!match.Success || !validation.IsValid)
                {
                    diagnostics.Add(
                        Positioned(
                            "YADG-SVG-USER-001",
                            match.Success
                                ? validation.Error ?? "SVG is invalid."
                                : "SVG fence metadata must be omitted or use {#id}, {caption=\"...\"} or {#id caption=\"...\"}. Example: svg {caption=\"Caption\"}.",
                            block,
                            location
                        )
                    );

                    return null;
                }

                return new YadgFigure(
                    AuthoredIdentity.ForObject(AuthoredIdentity.Group(match, "id")),
                    AuthoredIdentity.Group(match, "caption") ?? string.Empty,
                    "<user-svg>",
                    location
                )
                {
                    GeneratedSvg = body,
                    SourceLine = block.Line + 1
                };
            }

            if (!string.Equals(language, "diagramforge", StringComparison.Ordinal))
            {
                return new YadgCodeBlock(fenced.Lines.ToString(), fenced.Info?.Trim());
            }

            var forgeMetadata = DiagramForgeInfo.Match(info);

            if (!forgeMetadata.Success)
            {
                diagnostics.Add(
                    Positioned(
                        DiagramForgeFenceCode,
                        "DiagramForge fence metadata must be omitted or use {#id}, {caption=\"...\"} or {#id caption=\"...\"}.",
                        block,
                        location
                    )
                );

                return null;
            }

            // Native source is kept verbatim (front matter, indentation, line breaks); it is rendered after value resolution.
            var forgeSource = fenced.Lines.ToString();

            if (string.IsNullOrWhiteSpace(forgeSource))
            {
                diagnostics.Add(
                    Positioned(DiagramForgeEmptyCode, "DiagramForge source must not be empty.", block, location)
                );

                return null;
            }

            // The opening fence line is kept separately from the real file path so native diagnostics can name the exact fence.
            return new YadgFigure(
                AuthoredIdentity.ForObject(AuthoredIdentity.Group(forgeMetadata, "id")),
                AuthoredIdentity.Group(forgeMetadata, "caption") ?? string.Empty,
                "<generated-diagramforge.svg>",
                location,
                null,
                forgeSource
            )
            {
                SourceLine = block.Line + 1,
                GeneratedSourceType = GeneratedSourceType.DiagramForge
            };
        }

        if (block is ParagraphBlock paragraph)
        {
            if (TableId.IsMatch(InlineText(paragraph.Inline)))
            {
                return null;
            }

            var paragraphText = InlineText(paragraph.Inline).Trim();

            if (MetadataLike.IsMatch(paragraphText))
            {
                diagnostics.Add(
                    Positioned(
                        "YADG-META-001",
                        "Malformed attribute metadata '" + paragraphText + "'; use {#id}, {caption=\"...\"} or {#id caption=\"...\"} with an unreserved ID.",
                        block,
                        location
                    )
                );

                return null;
            }

            var image = paragraph.Inline?.OfType<LinkInline>().FirstOrDefault(link => link.IsImage);

            if (image is not null)
            {
                // Block figure syntax is matched against this paragraph's own source line, never a global ordinal.
                var imageLine = block.Line >= 0 && block.Line < sourceLines.Length
                    ? sourceLines[block.Line]
                    : string.Empty;

                var figureMatch = FigureLine.Match(imageLine);

                // A continuation line (soft or hard break) makes the paragraph mixed content, which is not a block figure.
                var multiLine = paragraph.Inline?.OfType<LineBreakInline>().Any() == true;

                if (!figureMatch.Success || multiLine)
                {
                    diagnostics.Add(
                        Positioned(
                            "YADG-FIGURE-002",
                            "Images must be standalone block paragraphs: write ![alt](path) or ![alt](path){#id}.",
                            block,
                            location
                        )
                    );

                    return null;
                }

                if (figureMatch.Groups["title"].Success)
                {
                    diagnostics.Add(
                        Positioned(
                            "YADG-FIGURE-001",
                            "Markdown image titles are unsupported for M0003 figures.",
                            block,
                            location
                        )
                    );
                }

                return new YadgFigure(
                    AuthoredIdentity.ForObject(figureMatch.Groups["id"].Success ? figureMatch.Groups["id"].Value : null),
                    figureMatch.Groups["alt"].Value,
                    figureMatch.Groups["path"].Value,
                    location
                )
                {
                    SourceLine = block.Line + 1
                };
            }

            return new YadgParagraph(ConvertInlines(paragraph.Inline, diagnostics, location, codeInlinePolicy));
        }

        diagnostics.Add(
            Positioned(
                "YADG-MD-UNSUPPORTED",
                $"Unsupported Markdown construct '{block.GetType().Name}'.",
                block,
                location
            )
        );

        return null;
    }

    internal static YadgTable? ConvertTable(
        Table table,
        string? authoredId,
        string? caption,
        List<Diagnostic> diagnostics,
        string location,
        string codeInlinePolicy
    )
    {
        // An omitted ID is a private processing key; only an explicit ID is public.
        var id = AuthoredIdentity.ForObject(string.IsNullOrWhiteSpace(authoredId) ? null : authoredId);

        var rows = table.OfType<TableRow>().ToArray();

        if (rows.Length == 0)
        {
            diagnostics.Add(Positioned("YADG-TABLE-002", "Markdown table has no rows.", table, location));
            return null;
        }

        var headerRow = rows.FirstOrDefault(r => r.IsHeader) ?? rows[0];

        var gridHeader = headerRow.OfType<TableCell>().Select(
            c => ConvertTableCell(c, diagnostics, location, codeInlinePolicy)
        ).ToArray();

        var dataRows = rows.Where(r => r != headerRow).Select(
            r => (IReadOnlyList<YadgTableCell>)r.OfType<TableCell>().Select(
                c => ConvertTableCell(c, diagnostics, location, codeInlinePolicy)
            ).ToArray()
        ).ToArray();

        var isGridTable = rows.SelectMany(row => row.OfType<TableCell>()).Any(cell => cell.ColumnIndex >= 0);
        var headerWidth = gridHeader.Select(c => c.StartColumn + c.ColumnSpan).DefaultIfEmpty().Max();

        var width = isGridTable
            ? (table.ColumnDefinitions.Count > 0
                ? table.ColumnDefinitions.Count
                : headerWidth)
            : gridHeader.Length;

        if (isGridTable && !HasCompleteGridCoverage(rows, width))
        {
            diagnostics.Add(
                Positioned(
                    "YADG-TABLE-003",
                    "Grid table cells do not provide complete, non-overlapping rectangular coverage across all rows and merged spans. Correct the grid borders/cell spans so every logical position is represented exactly once.",
                    table,
                    location
                )
            );

            return null;
        }

        var legacyHeader = gridHeader.Select(c => c.Paragraphs.FirstOrDefault() ?? Array.Empty<YadgInline>()).ToArray();

        var legacyRows = dataRows.Select(
            row => (IReadOnlyList<IReadOnlyList<YadgInline>>)row.Select(
                c => c.Paragraphs.FirstOrDefault() ?? Array.Empty<YadgInline>()
            ).ToArray()
        ).ToArray();

        return new YadgTable(id, legacyHeader, legacyRows, caption)
        {
            GridHeader = isGridTable ? gridHeader : null,
            GridRows = isGridTable ? dataRows : null,
            IsGridTable = isGridTable
        };
    }

    internal static bool HasCompleteGridCoverage(IReadOnlyList<TableRow> rows, int width)
    {
        if (width <= 0 || rows.Count == 0)
        {
            return false;
        }

        bool[,] covered = new bool[rows.Count, width];

        foreach (var (row, rowIndex) in rows.Select((value, index) => (value, index)))
        {
            foreach (var cell in row.OfType<TableCell>())
            {
                var startColumn = cell.ColumnIndex;
                var columnSpan = cell.ColumnSpan;
                var rowSpan = cell.RowSpan;

                if (startColumn < 0
                    || columnSpan < 1
                    || rowSpan < 1
                    || startColumn + columnSpan > width
                    || rowIndex + rowSpan > rows.Count)
                {
                    return false;
                }

                for (var r = rowIndex; r < rowIndex + rowSpan; r++)
                {
                    for (var c = startColumn; c < startColumn + columnSpan; c++)
                    {
                        if (covered[r, c])
                        {
                            return false;
                        }

                        covered[r, c] = true;
                    }
                }
            }
        }

        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < width; c++)
            {
                if (!covered[r, c])
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static int LineAt(string source, int offset)
    {
        if (source.Length == 0 || offset < 0)
        {
            return 0;
        }

        var end = Math.Min(offset, source.Length - 1);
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

    private static YadgTableCell ConvertTableCell(
        TableCell cell,
        List<Diagnostic> diagnostics,
        string location,
        string codeInlinePolicy
    )
    {
        List<IReadOnlyList<YadgInline>> paragraphs = new();

        foreach (var block in cell)
        {
            if (block is ParagraphBlock paragraph)
            {
                paragraphs.Add(ConvertInlines(paragraph.Inline, diagnostics, location, codeInlinePolicy));
            }
            else
            {
                diagnostics.Add(
                    Positioned(
                        "YADG-TABLE-004",
                        $"Grid table cell contains unsupported block '{block.GetType().Name}'. Lists, headings, nested tables and code blocks are not supported in table cells.",
                        block,
                        location
                    )
                );
            }
        }

        if (paragraphs.Count == 0)
        {
            paragraphs.Add(Array.Empty<YadgInline>());
        }

        return new YadgTableCell(paragraphs, Math.Max(1, cell.ColumnSpan), Math.Max(1, cell.RowSpan), cell.ColumnIndex);
    }

    private static YadgList ConvertList(
        ListBlock list,
        List<Diagnostic> diagnostics,
        string location,
        string codeInlinePolicy,
        int level
    )
    {
        List<YadgListItem> items = new();

        foreach (var item in list.OfType<ListItemBlock>())
        {
            var paragraphs = item.OfType<ParagraphBlock>().ToArray();
            var nested = item.OfType<ListBlock>().ToArray();

            if (paragraphs.Length != 1 || item.Any(child => child is not ParagraphBlock && child is not ListBlock))
            {
                diagnostics.Add(
                    Positioned(
                        "YADG-LIST-001",
                        "List items support one paragraph and nested lists; other multi-paragraph or block content is unsupported.",
                        item,
                        location
                    )
                );

                continue;
            }

            var rawInlines = paragraphs[0].Inline;
            bool? checkedValue = null;

            if (rawInlines is not null)
            {
                var task = rawInlines.OfType<TaskList>().FirstOrDefault();

                if (task is not null)
                {
                    var prop = task.GetType().GetProperty("Checked") ?? task.GetType().GetProperty("IsChecked");

                    checkedValue = prop?.GetValue(task) as bool? ?? false;
                    task.Remove();
                }
            }

            if (level > 8)
            {
                diagnostics.Add(
                    Positioned(
                        "YADG-LIST-002",
                        "List nesting exceeds Word's supported nine effective levels.",
                        item,
                        location
                    )
                );
            }

            items.Add(
                new YadgListItem(
                    ConvertInlines(rawInlines, diagnostics, location, codeInlinePolicy),
                    nested.Select(n => ConvertList(n, diagnostics, location, codeInlinePolicy, level + 1)).ToArray(),
                    checkedValue
                )
            );
        }

        return new YadgList(list.IsOrdered, items, level);
    }

    private static IReadOnlyList<YadgInline> ConvertInlines(
        ContainerInline? container,
        List<Diagnostic> diagnostics,
        string location,
        string codeInlinePolicy = "error"
    )
    {
        List<YadgInline> result = new();

        if (container is null)
        {
            return result;
        }

        foreach (var inline in container)
        {
            if (inline.GetType().Name == "PipeTableDelimiterInline")
            {
                continue;
            }

            switch (inline)
            {
                case LiteralInline literal:
                    AppendLiteral(result, literal.Content.ToString());
                    break;
                case LineBreakInline lineBreak:
                    result.Add(lineBreak.IsHard ? new YadgHardBreak() : new YadgSoftBreak());
                    break;
                case EmphasisInline emphasis:
                    var children = ConvertInlines(emphasis, diagnostics, location, codeInlinePolicy);

                    result.Add(
                        emphasis.GetType().Name.Contains("Strikethrough", StringComparison.Ordinal)
                            || emphasis.DelimiterChar == '~'
                            ? new YadgStrike(children)
                            : emphasis.DelimiterCount >= 2
                                ? new YadgStrong(children)
                                : new YadgEmphasis(children)
                    );

                    break;
                case LinkInline link when !link.IsImage:
                    var destination = link.Url ?? string.Empty;
                    var internalTarget = destination.StartsWith('#') ? destination[1..] : null;

                    result.Add(
                        new YadgLink(
                            destination,
                            ConvertInlines(link, diagnostics, location, codeInlinePolicy),
                            internalTarget
                        )
                    );

                    break;
                case CodeInline code when codeInlinePolicy == "ignore":
                    result.Add(new YadgLiteralText(code.Content));
                    break;
                case CodeInline code when codeInlinePolicy == "style":
                    result.Add(new YadgCode(code.Content));
                    break;
                default:
                    diagnostics.Add(
                        Positioned(
                            "YADG-MD-UNSUPPORTED",
                            $"Unsupported Markdown inline '{inline.GetType().Name}'.",
                            inline,
                            location
                        )
                    );

                    break;
            }
        }

        for (var i = 0; i < result.Count; i++)
        {
            if (result[i] is not YadgText)
            {
                continue;
            }

            var combined = (YadgText)result[i];
            var j = i + 1;

            while (j < result.Count && result[j] is YadgText next)
            {
                combined = new YadgText(combined.Value + next.Value);
                result[i] = combined;
                result.RemoveAt(j);
            }

            List<YadgInline> pieces = new();
            int cursor = 0;

            foreach (Match match in Regex.Matches(combined.Value, @"\[@(?<id>[A-Za-z][A-Za-z0-9_-]*)\]"))
            {
                if (match.Index > cursor)
                {
                    pieces.Add(new YadgText(combined.Value[cursor..match.Index]));
                }

                pieces.Add(new YadgReference(match.Groups["id"].Value));
                cursor = match.Index + match.Length;
            }

            if (pieces.Count > 0)
            {
                if (cursor < combined.Value.Length)
                {
                    pieces.Add(new YadgText(combined.Value[cursor..]));
                }

                result.RemoveAt(i);
                result.InsertRange(i, pieces);
                i += pieces.Count - 1;
            }
        }

        return result;
    }

    private static Diagnostic Positioned(
        string code,
        string message,
        MarkdownObject node,
        string location
    )
    {
        if (node.Line < 0)
        {
            return new(code, message, true, location);
        }

        return new(code, message, true, $"{location}:{node.Line + 1}:{Math.Max(1, node.Column + 1)}");
    }

    private static void AppendLiteral(List<YadgInline> result, string value)
    {
        Regex reference = new(@"\[@(?<id>[A-Za-z][A-Za-z0-9_-]*)\]", RegexOptions.Compiled);
        int cursor = 0;

        foreach (Match match in reference.Matches(value))
        {
            if (match.Index > cursor)
            {
                AppendTextWithBreaks(result, value[cursor..match.Index]);
            }

            result.Add(new YadgReference(match.Groups["id"].Value));
            cursor = match.Index + match.Length;
        }

        if (cursor < value.Length)
        {
            AppendTextWithBreaks(result, value[cursor..]);
        }
    }

    private static void AppendTextWithBreaks(List<YadgInline> result, string value)
    {
        var parts = value.Split('\n');

        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
            {
                result.Add(new YadgText(parts[i]));
            }

            if (i < parts.Length - 1)
            {
                result.Add(new YadgSoftBreak());
            }
        }
    }

    private static string InlineText(ContainerInline? inline) =>
        inline is null
            ? string.Empty
            : string.Concat(
                inline.Select(
                    i => i switch
                    {
                        LiteralInline literal => literal.Content.ToString(),
                        EmphasisInline emphasis => InlineText(
                            emphasis
                        ),
                        LineBreakInline => " ",
                        _ => string.Empty
                    }
                )
            );

    public static (IReadOnlyList<YadgBlock>? Blocks, Diagnostic? Diagnostic) Resolve(
        YadgDocument document,
        SectionReference reference,
        string location = "<template>"
    )
    {
        var section = document.FindSection(reference.Id);

        return section is null
            ? (null, new("YADG-REF-001", $"Unresolved stable section ID '{reference.Id}'.", true, location))
            : (section.Select(reference.Selection), null);
    }
}
