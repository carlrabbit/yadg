using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace Yadg.ExampleGenerator;

// Creates the independent report.docx proof in real desktop Word through late-bound COM on this STA thread. Every field is a
// genuine Word field whose result is produced by Word; no cached result is typed. Only the owned document and the owned Word
// instance are touched, and both are closed in finally. Operations follow the proven M0022 native seed (outline numbering,
// SEQ captions with bookmarks, REF fields, list templates with bullet NumberFormat before NumberStyle, cell text assignment).
[SupportedOSPlatform("windows")]
public sealed class WordProofBuilder
{
    private const int StyleNormal = -1;
    private const int StyleHeading1 = -2;
    private const int StyleTitle = -63;
    private const int StyleSubtitle = -75;
    private const int StyleCaption = -35;
    private const int PageBreak = 7;
    private const int FieldEmpty = -1;
    private const int FieldPage = 33;
    private const int CollapseEnd = 0;
    private const int FormatXmlDocument = 16;
    private const int ExportFormatPdf = 17;
    private const int BorderLeft = -2;
    private const int BorderBottom = -3;
    private const int PrimaryHeaderFooter = 1;
    private const double Mm = 72.0 / 25.4;
    private const string CodeInlineStyle = "Yadg Code Inline";
    private const string CodeBlockStyle = "Yadg Code Block";
    private const string QuoteStyle = "Yadg Quote";
    private const string GeneratedTableStyle = "Yadg Native Table";

    private readonly WordPlan _plan;
    private readonly IReadOnlyDictionary<string, string> _svgFiles;
    private readonly string _imageRoot;
    private readonly HashSet<string> _overrides;
    private readonly Dictionary<string, string> _sectionBookmarks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _figureBookmarks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tableBookmarks = new(StringComparer.Ordinal);
    private dynamic? _word;
    private dynamic? _doc;

    private WordProofBuilder(
        WordPlan plan,
        IReadOnlyDictionary<string, string> svgFiles,
        string imageRoot
    )
    {
        _plan = plan;
        _svgFiles = svgFiles;
        _imageRoot = imageRoot;
        _overrides = new HashSet<string>(plan.Overrides, StringComparer.Ordinal);
    }

    // svgFiles maps each diagram figure identifier to its rendered SVG file; raster paths resolve under imageRoot.
    public static (string WordVersion, int Pages) Build(
        WordPlan plan,
        IReadOnlyDictionary<string, string> svgFiles,
        string imageRoot,
        string docxPath,
        string pdfPath
    ) =>
        new WordProofBuilder(plan, svgFiles, imageRoot).Run(docxPath, pdfPath);

    private (string WordVersion, int Pages) Run(string docxPath, string pdfPath)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            throw new InvalidOperationException("Word automation requires an STA thread.");
        }

        IndexBlocks();

        OfficeOwnership.RequireNoPreexistingInstance("WINWORD", "Word");

        var wordType = Type.GetTypeFromProgID("Word.Application", throwOnError: true)!;

        _word = Activator.CreateInstance(wordType)!;

        try
        {
            _word.Visible = false;
            _word.DisplayAlerts = 0;
            _doc = _word.Documents.Add();
            SetupPage();
            CreateOutlineTemplate();
            CreateStyles();
            WritePlacements();
            UpdateAll();
            _doc.SaveAs2(docxPath, FormatXmlDocument);
            _doc.ExportAsFixedFormat(pdfPath, ExportFormatPdf);

            var pages = (int)_doc.ComputeStatistics(2);

            return ((string)_word.Version, pages);
        }
        finally
        {
            if (_doc is not null)
            {
                _doc.Close(0);
                _doc = null;
            }

            if (_word is not null)
            {
                OfficeOwnership.QuitOwned((object)_word, () => (int)_word.Documents.Count, "Word");
                _word = null;
            }
        }
    }

    private void IndexBlocks()
    {
        foreach (var section in _plan.Sections)
        {
            foreach (var block in section.Blocks)
            {
                switch (block)
                {
                    case HeadingBlock heading when !string.IsNullOrEmpty(heading.Id):
                        if (_sectionBookmarks.ContainsKey(heading.Id))
                        {
                            throw new InvalidDataException($"Duplicate heading identifier '{heading.Id}'.");
                        }

                        _sectionBookmarks[heading.Id] = Bookmark("sec", heading.Id);
                        break;
                    case FigureBlock figure when !string.IsNullOrEmpty(figure.Caption):
                        _figureBookmarks[figure.Id] = Bookmark("fig", figure.Id);
                        break;
                    case TableBlock table:
                        _tableBookmarks[table.Id] = Bookmark("tab", table.Id);
                        break;
                    case GridTableBlock grid when !string.IsNullOrEmpty(grid.Caption):
                        _tableBookmarks[grid.Id] = Bookmark("tab", grid.Id);
                        break;
                }
            }
        }
    }

    internal static string Bookmark(string prefix, string id) => prefix + "_" + Regex.Replace(id, "[^A-Za-z0-9]", "_");

    private void SetupPage()
    {
        dynamic ps = _doc!.PageSetup;

        ps.PageWidth = (float)(210 * Mm);
        ps.PageHeight = (float)(297 * Mm);
        ps.LeftMargin = (float)(24 * Mm);
        ps.RightMargin = (float)(24 * Mm);
        ps.TopMargin = (float)(23 * Mm);
        ps.BottomMargin = (float)(22 * Mm);
        ps.HeaderDistance = (float)(10 * Mm);
        ps.FooterDistance = (float)(10 * Mm);

        dynamic section = _doc.Sections.Item(1);

        section.PageSetup.DifferentFirstPageHeaderFooter = -1;

        dynamic header = section.Headers.Item(PrimaryHeaderFooter).Range;

        header.Text = "YADG  /  ENGINEERING & AUTHORING";
        header.Font.Name = "Calibri";
        header.Font.Size = 9;
        header.Font.Color = Rgb("#526477");

        dynamic headerBorder = header.ParagraphFormat.Borders.Item(BorderBottom);

        headerBorder.LineStyle = 1;
        headerBorder.Color = Rgb("#B8CAD5");

        dynamic footer = section.Footers.Item(PrimaryHeaderFooter).Range;

        footer.Text = "YADG  /  ";
        footer.Font.Name = "Calibri";
        footer.Font.Size = 9;
        footer.Font.Color = Rgb("#526477");

        dynamic pageNumber = footer.Duplicate;

        pageNumber.End = pageNumber.End - 1;
        pageNumber.Collapse(CollapseEnd);
        _doc.Fields.Add(pageNumber, FieldPage);
    }

    // One outline list definition linked to Heading 1..9: real numbering that REF \w reads back as full context (for example 2.1).
    private void CreateOutlineTemplate()
    {
        dynamic lt = _doc!.ListTemplates.Add(true, "YadgOutline" + Guid.NewGuid().ToString("N")[..8]);

        for (var i = 1; i <= 9; i++)
        {
            dynamic level = lt.ListLevels.Item(i);
            dynamic style = _doc.Styles.Item(StyleHeading1 - (i - 1));

            level.NumberStyle = 0;
            level.NumberFormat = string.Join(".", Enumerable.Range(1, i).Select(n => "%" + n));
            level.TrailingCharacter = 0;
            level.NumberPosition = 0f;
            level.TextPosition = (float)(24 + 6 * i);
            level.TabPosition = level.TextPosition;
            level.ResetOnHigher = i - 1;
            level.LinkedStyle = (string)style.NameLocal;
            style.LinkToListTemplate(lt, i);
            style.Font.Name = "Calibri";
            style.Font.Color = i == 1 ? Rgb("#142C46") : Rgb("#147D85");

            style.Font.Size = i == 1
                ? 25f
                : i == 2
                    ? 15f
                    : 12f;

            style.Font.Bold = -1;
            style.ParagraphFormat.KeepWithNext = -1;
            style.ParagraphFormat.KeepTogether = -1;
            style.ParagraphFormat.SpaceBefore = i == 1 ? 14f : 10f;
            style.ParagraphFormat.SpaceAfter = 6f;
            style.ParagraphFormat.OutlineLevel = i;
        }
    }

    private void CreateStyles()
    {
        dynamic normal = _doc!.Styles.Item(StyleNormal);

        normal.Font.Name = "Calibri";
        normal.Font.Size = 11;
        normal.Font.Color = Rgb("#25374A");
        normal.ParagraphFormat.LineSpacingRule = 5;
        normal.ParagraphFormat.LineSpacing = 13.8f;
        normal.ParagraphFormat.SpaceAfter = 8f;
        normal.ParagraphFormat.WidowControl = -1;

        string normalName = normal.NameLocal;

        dynamic caption = _doc.Styles.Item(StyleCaption);

        caption.Font.Name = "Calibri";
        caption.Font.Size = 9;
        caption.Font.Color = Rgb("#526477");
        caption.Font.Italic = 0;
        caption.ParagraphFormat.SpaceBefore = 4f;
        caption.ParagraphFormat.SpaceAfter = 10f;

        dynamic codeInline = _doc.Styles.Add(CodeInlineStyle, 2);

        codeInline.Font.Name = "Courier New";
        codeInline.Font.Size = 10;
        codeInline.Font.Color = Rgb("#142C46");

        dynamic codeBlock = _doc.Styles.Add(CodeBlockStyle, 1);

        codeBlock.BaseStyle = normalName;
        codeBlock.Font.Name = "Courier New";
        codeBlock.Font.Size = 10;
        codeBlock.ParagraphFormat.LeftIndent = (float)(4 * Mm);
        codeBlock.ParagraphFormat.SpaceAfter = 0f;
        codeBlock.ParagraphFormat.Shading.BackgroundPatternColor = Rgb("#E7EEF4");

        dynamic quote = _doc.Styles.Add(QuoteStyle, 1);

        quote.BaseStyle = normalName;
        quote.Font.Italic = -1;
        quote.ParagraphFormat.LeftIndent = (float)(5 * Mm);

        dynamic quoteBorder = quote.ParagraphFormat.Borders.Item(BorderLeft);

        quoteBorder.LineStyle = 1;
        quoteBorder.Color = Rgb("#147D85");

        // The generated-table role is a concrete native table style with a first-row conditional look. The reviewed design
        // uses a light header with navy text (the white-on-navy variant was rejected in diagnostics as unreadable).
        dynamic tableStyle = _doc.Styles.Add(GeneratedTableStyle, 3);

        tableStyle.Font.Name = "Calibri";
        tableStyle.Font.Size = 10.5f;
        tableStyle.Font.Color = Rgb("#25374A");

        dynamic firstRow = tableStyle.Table.Condition(0);

        firstRow.Font.Bold = -1;
        firstRow.Font.Color = Rgb("#142C46");
        firstRow.Shading.BackgroundPatternColor = Rgb("#E7EEF4");

        dynamic title = _doc.Styles.Item(StyleTitle);

        title.Font.Name = "Calibri";
        title.Font.Size = 36;
        title.Font.Bold = -1;
        title.Font.Color = Rgb("#142C46");

        dynamic subtitle = _doc.Styles.Item(StyleSubtitle);

        subtitle.Font.Name = "Calibri";
        subtitle.Font.Size = 16;
        subtitle.Font.Color = Rgb("#147D85");
    }

    private void WritePlacements()
    {
        foreach (var placement in _plan.PhysicalOrder)
        {
            switch (placement)
            {
                case CoverPlacement cover:
                    WriteCover(cover);
                    break;
                case IndexesPlacement indexes:
                    WriteIndexes(indexes);
                    break;
                case SectionPlacement section:
                    WriteSection(section.Id, suppressHeading: false);
                    break;
                case FigurePlacement figure:
                    WriteFigure(FindFigure(figure.Id));
                    break;
                case PreparedTablePlacement table:
                    WriteTable(FindTable(table.Id));
                    break;
                default:
                    throw new InvalidDataException($"Unhandled placement {placement.GetType().Name}.");
            }
        }

        RemoveTrailingEmptyParagraph();
    }

    private void WriteCover(CoverPlacement cover)
    {
        AppendParagraph(StyleTitle, new Inline[] { new TextInline(cover.Title) });
        AppendParagraph(StyleSubtitle, new Inline[] { new TextInline(cover.Subtitle) });
        AppendParagraph(StyleNormal, new Inline[] { new BoldInline(cover.Edition) });
        WriteFigure(FindFigure(cover.Figure));
        WriteSection(cover.Section, suppressHeading: true);
        InsertPageBreak();
    }

    private void WriteIndexes(IndexesPlacement indexes)
    {
        AppendParagraph(StyleNormal, new Inline[] { new BoldInline("Contents") });
        AppendField($"TOC \\o \"{indexes.TocLevels.Min()}-{indexes.TocLevels.Max()}\" \\h \\z \\u");
        AppendParagraph(StyleNormal, new Inline[] { new BoldInline("Figures") });
        AppendField($"TOC \\h \\z \\c \"{indexes.FigureSequence}\"");
        AppendParagraph(StyleNormal, new Inline[] { new BoldInline("Tables") });
        AppendField($"TOC \\h \\z \\c \"{indexes.TableSequence}\"");
        InsertPageBreak();
    }

    private void WriteSection(string id, bool suppressHeading)
    {
        var section = _plan.Sections.SingleOrDefault(s => s.Id == id) ?? throw new InvalidDataException(
            $"Missing section '{id}'."
        );

        foreach (var block in section.Blocks)
        {
            if (block is HeadingBlock && suppressHeading)
            {
                continue;
            }

            if (block is FigureBlock figure && _overrides.Contains(figure.Id))
            {
                continue;
            }

            if (block is TableBlock table && _overrides.Contains(table.Id))
            {
                continue;
            }

            WriteBlock(block);
        }
    }

    private void WriteBlock(Block block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                WriteHeading(heading);
                break;
            case ParagraphBlock paragraph:
                AppendParagraph(StyleNormal, paragraph.Inlines);
                break;
            case ListBlock list:
                WriteList(list);
                break;
            case QuoteBlock quote:
                AppendParagraph(QuoteStyle, quote.Inlines);
                break;
            case CodeBlock code:
                foreach (var line in code.Lines.Count == 0 ? new[] { string.Empty } : code.Lines.ToArray())
                {
                    AppendParagraph(CodeBlockStyle, new Inline[] { new TextInline(line) });
                }

                break;
            case TableBlock table:
                WriteTable(table);
                break;
            case GridTableBlock grid:
                WriteGridTable(grid);
                break;
            case FigureBlock figure:
                WriteFigure(figure);
                break;
            default:
                throw new InvalidDataException($"Unhandled block {block.GetType().Name}.");
        }
    }

    private void WriteHeading(HeadingBlock heading)
    {
        if (heading.Level < 1 || heading.Level > 9)
        {
            throw new InvalidDataException($"Heading level {heading.Level} is outside 1..9.");
        }

        dynamic paragraph = _doc!.Paragraphs.Last;

        paragraph.Style = StyleHeading1 - (heading.Level - 1);

        var start = DocEnd();

        AppendInlines(heading.Inlines);

        if (!string.IsNullOrEmpty(heading.Id))
        {
            _doc.Bookmarks.Add(_sectionBookmarks[heading.Id], _doc.Range(start, DocEnd()));
        }

        EndParagraph();
    }

    private void WriteList(ListBlock list)
    {
        if (list.Items.Any(item => item.Ordered && item.Level != 0))
        {
            throw new InvalidDataException("Ordered list items are supported only at level 0 in this recipe.");
        }

        dynamic template = CreateListTemplate(list.Items.Any(item => item.Ordered));
        bool first = true;

        foreach (var item in list.Items)
        {
            if (item.Level < 0 || item.Level > 8)
            {
                throw new InvalidDataException("List level is outside 0..8.");
            }

            // Task markers follow the product rendering (WordAuthoring: "☒ " checked, "☐ " unchecked); null is an ordinary item.
            IReadOnlyList<Inline> inlines = item.Task is bool task
                ? new Inline[] {
                    new TextInline(
                        task
                            ? "☒ "
                            : "☐ "
                    )
                }.Concat(item.Inlines).ToArray()
                : item.Inlines;

            AppendParagraph(StyleNormal, inlines);

            dynamic paragraph = _doc!.Paragraphs.Item(_doc.Paragraphs.Count - 1);

            paragraph.Range.ListFormat.ApplyListTemplateWithLevel(template, !first, 2, 1, item.Level + 1);
            first = false;
        }
    }

    // Unique list template per list (C6). A first-level arabic number is used only when the list contains ordered items.
    private dynamic CreateListTemplate(bool orderedFirstLevel)
    {
        dynamic lt = _doc!.ListTemplates.Add(
            true,
            (orderedFirstLevel ? "YadgMixed" : "YadgBullet") + Guid.NewGuid().ToString("N")[..8]
        );

        for (var i = 1; i <= 9; i++)
        {
            dynamic level = lt.ListLevels.Item(i);
            var arabic = orderedFirstLevel && i == 1;

            // NumberFormat before NumberStyle: Word rejects a bullet NumberStyle that is set first (COM 0x800A1200).
            level.NumberFormat = arabic ? "%1." : "•";
            level.NumberStyle = arabic ? 0 : 23;
            level.Font.Name = "Calibri";
            level.TrailingCharacter = 0;
            level.NumberPosition = (float)(12 + (i - 1) * 15);
            level.TextPosition = (float)(27 + (i - 1) * 15);
            level.TabPosition = level.TextPosition;
            level.ResetOnHigher = i - 1;
        }

        return lt;
    }

    private void WriteTable(TableBlock table)
    {
        var grid = BuildCellTable(table.Header, table.Rows, table.Id, table.Caption);

        _ = grid;
    }

    private void WriteGridTable(GridTableBlock grid)
=> BuildCellTable(grid.Header, grid.Rows, grid.Id, grid.Caption);

    private object? BuildCellTable(
        IReadOnlyList<IReadOnlyList<Inline>> header,
        IReadOnlyList<IReadOnlyList<IReadOnlyList<Inline>>> rows,
        string id,
        string? caption
    )
    {
        List<string[]> texts = [header.Select(Plain).ToArray()];

        texts.AddRange(rows.Select(row => row.Select(Plain).ToArray()));

        var columns = header.Count;

        if (texts.Any(row => row.Length != columns))
        {
            throw new InvalidDataException($"Table '{id}' has ragged rows.");
        }

        dynamic t = _doc!.Tables.Add(_doc.Range(DocEnd(), DocEnd()), texts.Count, columns);

        t.Style = GeneratedTableStyle;
        t.ApplyStyleHeadingRows = -1;
        t.ApplyStyleFirstColumn = 0;
        t.ApplyStyleRowBands = 0;
        t.Borders.Enable = -1;

        for (var r = 0; r < texts.Count; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                t.Cell(r + 1, c + 1).Range.Text = texts[r][c].Replace("\n", "\r");
            }
        }

        dynamic headerRow = t.Rows.Item(1);

        headerRow.HeadingFormat = -1;
        t.AutoFitBehavior(2);

        if (!string.IsNullOrEmpty(caption))
        {
            WriteCaption("Table", caption, _tableBookmarks[id]);
        }

        return null;
    }

    private void WriteFigure(FigureBlock figure)
    {
        string path;
        double width;

        if (figure.Producer == "raster")
        {
            path = Path.Combine(
                _imageRoot,
                figure.Path ?? throw new InvalidDataException($"Raster figure '{figure.Id}' needs a path.")
            );

            width = 300;
        }
        else
        {
            path = _svgFiles.GetValueOrDefault(figure.Id) ?? throw new InvalidDataException(
                $"Figure '{figure.Id}' has no rendered SVG."
            );

            width = 420;
        }

        path = Path.GetFullPath(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Figure asset is missing.", path);
        }

        dynamic shape = _doc!.InlineShapes.AddPicture(path, false, true, _doc.Range(DocEnd(), DocEnd()));

        shape.LockAspectRatio = -1;
        shape.Width = (float)width;
        EndParagraph();

        dynamic picture = _doc.Paragraphs.Last.Previous();

        picture.Alignment = 1;

        if (!string.IsNullOrEmpty(figure.Caption))
        {
            WriteCaption("Figure", figure.Caption, _figureBookmarks[figure.Id]);
        }
    }

    private void WriteCaption(
        string sequence,
        string text,
        string bookmark
    )
    {
        dynamic paragraph = _doc!.Paragraphs.Last;

        paragraph.Style = StyleCaption;

        var start = DocEnd();

        AppendRaw(sequence + " ");
        _doc.Fields.Add(_doc.Range(DocEnd(), DocEnd()), FieldEmpty, "SEQ " + sequence + " \\* ARABIC", false);
        _doc.Bookmarks.Add(bookmark, _doc.Range(start, DocEnd()));
        AppendRaw(": " + text);
        EndParagraph();
    }

    private FigureBlock FindFigure(string id)
    {
        foreach (var section in _plan.Sections)
        {
            foreach (var block in section.Blocks)
            {
                if (block is FigureBlock figure && figure.Id == id)
                {
                    return figure;
                }
            }
        }

        throw new InvalidDataException($"Missing figure '{id}'.");
    }

    private TableBlock FindTable(string id)
    {
        foreach (var section in _plan.Sections)
        {
            foreach (var block in section.Blocks)
            {
                if (block is TableBlock table && table.Id == id)
                {
                    return table;
                }
            }
        }

        throw new InvalidDataException($"Missing table '{id}'.");
    }

    private void InsertPageBreak()
    {
        _doc!.Range(DocEnd(), DocEnd()).InsertBreak(PageBreak);
        EnsureTrailingParagraph();
    }

    private void AppendField(string instruction)
    {
        _doc!.Fields.Add(_doc.Range(DocEnd(), DocEnd()), FieldEmpty, instruction, false);
        EndParagraph();
    }

    private void AppendParagraph(object style, IReadOnlyList<Inline> inlines)
    {
        dynamic paragraph = _doc!.Paragraphs.Last;

        paragraph.Style = style;
        AppendInlines(inlines);
        EndParagraph();
    }

    private void AppendInlines(IReadOnlyList<Inline> inlines)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case TextInline text:
                    AppendRaw(text.Text);
                    break;
                case BoldInline bold:
                    AppendFormatted(bold.Text, range => range.Font.Bold = -1);
                    break;
                case StrikeInline strike:
                    AppendFormatted(strike.Text, range => range.Font.StrikeThrough = -1);
                    break;
                case CodeInline code:
                    AppendFormatted(code.Text, range => range.Style = CodeInlineStyle);
                    break;
                case RefInline reference:
                    AppendReference(reference.Target);
                    break;
                case LinkInline link:
                    AppendLink(link);
                    break;
                default:
                    throw new InvalidDataException($"Unhandled inline {inline.GetType().Name}.");
            }
        }
    }

    private void AppendReference(string target)
    {
        if (_figureBookmarks.TryGetValue(target, out var figure))
        {
            _doc!.Fields.Add(_doc.Range(DocEnd(), DocEnd()), FieldEmpty, $" REF {figure} \\h ", false);
            return;
        }

        if (_tableBookmarks.TryGetValue(target, out var table))
        {
            _doc!.Fields.Add(_doc.Range(DocEnd(), DocEnd()), FieldEmpty, $" REF {table} \\h ", false);
            return;
        }

        // Heading numbers: full-context paragraph number (\w) with a hyperlink, as required by AC-09.
        if (_sectionBookmarks.TryGetValue(target, out var section))
        {
            _doc!.Fields.Add(_doc.Range(DocEnd(), DocEnd()), FieldEmpty, $" REF {section} \\w \\h ", false);
            return;
        }

        throw new InvalidDataException($"Unresolved reference target '{target}'.");
    }

    private void AppendLink(LinkInline link)
    {
        if (link.Target.StartsWith('#'))
        {
            var id = link.Target[1..];

            var bookmark = _sectionBookmarks.GetValueOrDefault(id) ?? _figureBookmarks.GetValueOrDefault(id) ?? _tableBookmarks.GetValueOrDefault(
                id
            )
                ?? throw new InvalidDataException($"Unresolved internal link '{link.Target}'.");

            _doc!.Hyperlinks.Add(_doc.Range(DocEnd(), DocEnd()), string.Empty, bookmark, string.Empty, link.Text);
        }
        else
        {
            _doc!.Hyperlinks.Add(_doc.Range(DocEnd(), DocEnd()), link.Target, string.Empty, string.Empty, link.Text);
        }
    }

    private void AppendFormatted(string text, Action<dynamic> format)
    {
        var start = DocEnd();

        AppendRaw(text);
        format(_doc!.Range(start, DocEnd()));
    }

    private void AppendRaw(string text)
    {
        dynamic range = _doc!.Range(DocEnd(), DocEnd());

        range.InsertAfter(text);
    }

    // Ends the paragraph under construction: a paragraph mark is inserted before the final mark, and the new trailing paragraph is Normal and unnumbered.
    private void EndParagraph()
    {
        dynamic range = _doc!.Range(DocEnd(), DocEnd());

        range.InsertParagraphAfter();

        dynamic trailing = _doc.Paragraphs.Last;

        trailing.Style = StyleNormal;
        trailing.Range.ListFormat.RemoveNumbers();
    }

    private void EnsureTrailingParagraph()
    {
        dynamic last = _doc!.Paragraphs.Last;

        if ((string)last.Range.Text != "\r")
        {
            EndParagraph();
        }
    }

    private void RemoveTrailingEmptyParagraph()
    {
        dynamic last = _doc!.Paragraphs.Last;

        if ((string)last.Range.Text == "\r" && _doc.Paragraphs.Count > 1)
        {
            dynamic previous = last.Previous();

            previous.Range.Characters.Last.Delete();
        }
    }

    private int DocEnd() => (int)_doc!.Content.End - 1;

    private static string Plain(IReadOnlyList<Inline> inlines) =>
        string.Concat(
            inlines.Select(
                inline => inline switch
                {
                    TextInline text => text.Text,
                    BoldInline bold => bold.Text,
                    StrikeInline strike => strike.Text,
                    CodeInline code => code.Text,
                    LinkInline link => link.Text,
                    _ => throw new InvalidDataException("Table cells support text, emphasis, code and link runs only."),
                }
            )
        );

    private static int Rgb(string hex)
    {
        var h = hex.TrimStart('#');

        if (!Regex.IsMatch(h, "^[0-9A-Fa-f]{6}$"))
        {
            throw new InvalidDataException($"Invalid colour '{hex}'.");
        }

        return Convert.ToInt32(h[..2], 16) + 256 * Convert.ToInt32(h[2..4], 16) + 65536 * Convert.ToInt32(h[4..6], 16);
    }

    private void UpdateAll()
    {
        _doc!.Repaginate();
        _doc.Fields.Update();

        dynamic contents = _doc.TablesOfContents;

        for (var i = 1; i <= (int)contents.Count; i++)
        {
            contents.Item(i).Update();
        }

        dynamic figures = _doc.TablesOfFigures;

        for (var i = 1; i <= (int)figures.Count; i++)
        {
            figures.Item(i).Update();
        }

        _doc.Repaginate();
    }
}
