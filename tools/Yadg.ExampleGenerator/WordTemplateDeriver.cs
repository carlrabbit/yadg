using System.Runtime.Versioning;

namespace Yadg.ExampleGenerator;

// Derives YadgTemplates/report.docx from a copy of the independent native Word proof (A4 design, seed steps 5-6).
// The proof is opened read-only and is never saved; only the copy is edited through real Word. Ranges are collected
// from the untouched copy first and applied from the end of the document backwards, so earlier positions stay valid.
[SupportedOSPlatform("windows")]
public sealed class WordTemplateDeriver
{
    private const int StyleNormal = -1;
    private const int WdCharacter = 1;

    private static readonly string[] FrontMatter =
    {
        "{{yadg:frontmatter}}",
        "version: 1",
        "styles:",
        "  headings:",
        "    1: Heading1",
        "    2: Heading2",
        "    3: Heading3",
        "    4: Heading4",
        "    5: Heading5",
        "    6: Heading6",
        "    7: Heading7",
        "    8: Heading8",
        "    9: Heading9",
        "  generatedTable: \"Yadg Native Table\"",
        "  caption: Caption",
        "  codeInline: \"Yadg Code Inline\"",
        "  blockquote: \"Yadg Quote\"",
        "  codeBlock: \"Yadg Code Block\"",
        "prototypes:",
        "  figureCaption: figure-caption",
        "  tableCaption: table-caption",
        "  unorderedListItem: bullet-item",
        "  orderedListItem: number-item",
        "{{/yadg:frontmatter}}",
    };

    private readonly WordPlan _plan;
    private readonly List<(int Start, Action Apply)> _edits = new();
    private dynamic? _word;
    private dynamic _proof = null!;
    private dynamic _doc = null!;

    private WordTemplateDeriver(WordPlan plan) => _plan = plan;

    public static void Derive(
        WordPlan plan,
        string proofDocx,
        string templateDocx
    )
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            throw new InvalidOperationException("Word automation requires an STA thread.");
        }

        if (File.Exists(templateDocx) || Directory.Exists(templateDocx))
        {
            throw new IOException("Refusing to overwrite the derived Word template.");
        }

        new WordTemplateDeriver(plan).Run(Path.GetFullPath(proofDocx), Path.GetFullPath(templateDocx));
    }

    private void Run(string proofDocx, string templateDocx)
    {
        OfficeOwnership.RequireNoPreexistingInstance("WINWORD", "Word");

        var wordType = Type.GetTypeFromProgID("Word.Application", throwOnError: true)!;

        _word = Activator.CreateInstance(wordType)!;

        try
        {
            _word.Visible = false;
            _word.DisplayAlerts = 0;
            _proof = _word.Documents.Open(proofDocx, false, true);
            File.Copy(proofDocx, templateDocx, overwrite: false);
            _doc = _word.Documents.Open(templateDocx, false, false);
            _doc.Bookmarks.ShowHidden = true;

            CollectEdits();

            foreach (var (_, apply) in _edits.OrderByDescending(edit => edit.Start))
            {
                apply();
            }

            ReplaceCoverValues();
            InsertFrontMatterAndPrototypes();
            RemoveTrailingEmptyParagraph();
            _doc.Save();
        }
        finally
        {
            if (_doc is not null)
            {
                _doc.Close(0);
            }

            if (_proof is not null)
            {
                _proof.Close(0);
            }

            if (_word is not null)
            {
                OfficeOwnership.QuitOwned((object)_word, () => (int)_word.Documents.Count, "Word");
                _word = null;
            }
        }
    }

    // Collects all copy positions while the copy is still unedited, in physical document order.
    private void CollectEdits()
    {
        var coverFigure = _doc.InlineShapes.Item(1);
        dynamic picture = ParaAt(_doc, (int)coverFigure.Range.Start);
        var picStart = (int)picture.Range.Start;
        var picEnd = (int)picture.Range.End;

        _edits.Add((picStart, () => ReplaceWithMarker(picStart, picEnd, "{{figure:cover-visual}}")));

        var motivationStart = BookmarkStart(_doc, HeadingBookmark("motivation"));
        dynamic? contents = null;

        for (var pos = picEnd; pos < motivationStart && contents is null;)
        {
            dynamic para = ParaAt(_doc, pos);

            if (((string)para.Range.Text).TrimEnd('\r', '\a') == "Contents")
            {
                contents = para;
            }

            pos = (int)para.Range.End;
        }

        if (contents is null)
        {
            throw new InvalidDataException("Cover index heading 'Contents' not found in the proof copy.");
        }

        var breakStart = (int)contents.Previous(1).Range.Start;

        if (breakStart > picEnd)
        {
            _edits.Add((picEnd, () => ReplaceWithMarker(picEnd, breakStart, "{{content:cover-summary}}")));
        }

        var placements = _plan.PhysicalOrder;
        List<(string Kind, string Id, int Start, int End)> elements = new();

        foreach (var placement in placements)
        {
            switch (placement)
            {
                case SectionPlacement section:
                    elements.Add(
                        ("section", section.Id, (int)ParaAt(_doc, BookmarkStart(_doc, HeadingBookmark(section.Id))).Range.Start, 0)
                    );

                    break;
                case FigurePlacement figure:
                    var (figStart, figEnd) = FigureBlockRange(figure.Id);
                    elements.Add(("figure", figure.Id, figStart, figEnd));
                    break;
                case PreparedTablePlacement table:
                    var (tableStart, captionStart, captionEnd) = PreparedTableRange(table.Id);
                    elements.Add(("table", table.Id, tableStart, captionEnd));
                    _edits.Add((captionStart, () => DeleteRange(captionStart, captionEnd)));
                    break;
            }
        }

        for (var i = 1; i < elements.Count; i++)
        {
            if (elements[i].Start <= elements[i - 1].Start)
            {
                throw new InvalidDataException("Physical order is not in document order.");
            }
        }

        var docEnd = (int)_doc.Content.End - 1;

        for (var i = 0; i < elements.Count; i++)
        {
            var (kind, id, start, end) = elements[i];

            var next = i + 1 < elements.Count ? elements[i + 1].Start : docEnd;

            switch (kind)
            {
                case "section":
                    var sectionStart = start;
                    var sectionEnd = next;
                    var marker = "{{section:" + id + "}}";

                    _edits.Add((sectionStart, () => ReplaceWithMarker(sectionStart, sectionEnd, marker)));
                    break;
                case "figure":
                    var figureStart = start;
                    var figureEnd = end;

                    _edits.Add((figureStart, () => ReplaceWithMarker(figureStart, figureEnd, "{{figure:" + id + "}}")));
                    break;
                case "table":
                    var tableStartPos = start;

                    _edits.Add((tableStartPos, () => PrepareTable(id, tableStartPos)));
                    break;
            }
        }
    }

    private (int Start, int End) FigureBlockRange(string figureId)
    {
        var captionStart = BookmarkStart(_proof, WordProofBuilder.Bookmark("fig", figureId));
        dynamic caption = ParaAt(_doc, captionStart);
        var picture = caption.Previous(1);

        return ((int)picture.Range.Start, (int)caption.Range.End);
    }

    private (int TableStart, int CaptionStart, int CaptionEnd) PreparedTableRange(string tableId)
    {
        var captionStart = BookmarkStart(_doc, WordProofBuilder.Bookmark("tab", tableId));
        dynamic caption = ParaAt(_doc, captionStart);
        var tableStart = -1;
        var bestEnd = -1;
        var count = (int)_doc.Tables.Count;

        for (var i = 1; i <= count; i++)
        {
            dynamic table = _doc.Tables.Item(i);
            var end = (int)table.Range.End;

            if (end <= captionStart && end > bestEnd)
            {
                bestEnd = end;
                tableStart = (int)table.Range.Start;
            }
        }

        if (tableStart < 0)
        {
            throw new InvalidDataException($"Prepared table '{tableId}' has no table before its caption.");
        }

        return (tableStart, captionStart, (int)caption.Range.End);
    }

    private void PrepareTable(string tableId, int tableStart)
    {
        dynamic? table = null;
        var count = (int)_doc.Tables.Count;

        for (var i = 1; i <= count && table is null; i++)
        {
            dynamic candidate = _doc.Tables.Item(i);

            if ((int)candidate.Range.Start == tableStart)
            {
                table = candidate;
            }
        }

        if (table is null)
        {
            throw new InvalidDataException($"Prepared table '{tableId}' not found at its position.");
        }

        if ((int)table.Rows.Count < 2 || (int)table.Columns.Count != 2)
        {
            throw new InvalidDataException("Expected a two-column prepared table with a header and body row.");
        }

        for (var r = (int)table.Rows.Count; r >= 3; r--)
        {
            table.Rows.Item(r).Delete();
        }

        SetCellText(table.Cell(2, 1), "{{cell}}");
        SetCellText(table.Cell(2, 2), "{{cell}}");

        dynamic marker = table.Rows.Add(table.Rows.Item(2));

        SetCellText(marker.Cells.Item(1), "{{table-rows:" + tableId + "}}");
        SetCellText(marker.Cells.Item(2), string.Empty);
    }

    // Cover values are the first three paragraphs; the title, subtitle and edition formatting is preserved by replacing text only.
    private void ReplaceCoverValues()
    {
        var expected = new[] {
            ("publication-title", _plan.Values["publication-title"]),
            ("publication-subtitle", _plan.Values["publication-subtitle"]),
            ("edition", _plan.Values["edition"])
        };

        int pos = 0;

        foreach (var (key, value) in expected)
        {
            dynamic para = ParaAt(_doc, pos);
            dynamic text = para.Range;

            text.MoveEnd(WdCharacter, -1);

            if ((string)text.Text != value)
            {
                throw new InvalidDataException($"Cover value '{key}' does not match the proof copy.");
            }

            text.Text = "{{value:" + key + "}}";
            pos = (int)para.Range.End;
        }
    }

    private void InsertFrontMatterAndPrototypes()
    {
        var frontMatter = string.Join("\r", FrontMatter) + "\r";

        _doc.Range(0, 0).InsertBefore(frontMatter);

        int pos = 0;

        foreach (var _ in FrontMatter)
        {
            ResetMarkerParagraph(ParaAt(_doc, pos));
            pos = (int)ParaAt(_doc, pos).Range.End;
        }

        var captionFigure = _plan.Sections.SelectMany(s => s.Blocks).OfType<FigureBlock>().First(
            f => !string.IsNullOrEmpty(f.Caption)
        );

        var captionTable = _plan.Sections.SelectMany(s => s.Blocks).OfType<TableBlock>().First(
            t => !string.IsNullOrEmpty(t.Caption) && !_plan.Overrides.Contains(t.Id)
        );

        var bulletItem = FirstItem(ordered: false);
        var numberItem = FirstItem(ordered: true);

        var captionFigureStart = BookmarkStart(_proof, WordProofBuilder.Bookmark("fig", captionFigure.Id));
        var captionTableStart = BookmarkStart(_proof, WordProofBuilder.Bookmark("tab", captionTable.Id));
        var motivationStart = BookmarkStart(_proof, HeadingBookmark("motivation"));

        pos = AddPrototype(
            pos,
            "figure-caption",
            ParaAt(_proof, captionFigureStart),
            captionFigure.Caption!,
            "{{caption}}"
        );

        pos = AddPrototype(
            pos,
            "table-caption",
            ParaAt(_proof, captionTableStart),
            captionTable.Caption!,
            "{{caption}}"
        );

        pos = AddPrototype(pos, "bullet-item", FindProofParagraph(motivationStart, bulletItem), bulletItem, "{{item}}");
        AddPrototype(pos, "number-item", FindProofParagraph(motivationStart, numberItem), numberItem, "{{item}}");
    }

    private int AddPrototype(
        int at,
        string id,
        dynamic proofParagraph,
        string oldText,
        string newText
    )
    {
        var opening = "{{yadg:prototype:" + id + "}}\r";
        var closing = "{{/yadg:prototype:" + id + "}}\r";

        _doc.Range(at, at).InsertBefore(opening);
        ResetMarkerParagraph(ParaAt(_doc, at));

        var start = at + opening.Length;

        _doc.Range(start, start).FormattedText = proofParagraph.Range.FormattedText;

        // Word Find, not string offsets: a copied caption contains a SEQ field whose code characters shift positions.
        dynamic sample = ParaAt(_doc, start).Range;
        dynamic find = sample.Find;

        find.ClearFormatting();
        find.Text = oldText;
        find.MatchCase = true;
        find.Forward = true;
        find.Wrap = 0;

        if (!(bool)find.Execute())
        {
            throw new InvalidDataException($"Copied prototype text missing: {id}");
        }

        sample.Text = newText;

        dynamic copied = ParaAt(_doc, start);
        List<string> names = new();

        foreach (dynamic bookmark in copied.Range.Bookmarks)
        {
            names.Add((string)bookmark.Name);
        }

        foreach (var name in names)
        {
            _doc.Bookmarks.Item(name).Delete();
        }

        var end = (int)ParaAt(_doc, start).Range.End;

        _doc.Range(end, end).InsertBefore(closing);
        ResetMarkerParagraph(ParaAt(_doc, end));
        return end + closing.Length;
    }

    // Returns the exact rendered text of the first flat level-0 item of the requested kind. The plan has no plain unordered
    // level-0 item: its first level-0 bullet is a task item, which the proof renders with a leading "☐ " glyph. That whole
    // rendered paragraph is the bullet sample, so the item marker replaces the glyph as well.
    private string FirstItem(bool ordered)
    {
        var items = _plan.Sections.SelectMany(s => s.Blocks).OfType<ListBlock>().SelectMany(list => list.Items)
            .Where(
                i => i.Ordered == ordered
                    && i.Level == 0
                    && i.Inlines.Count == 1
                    && i.Inlines[0] is TextInline
            );

        var item = ordered
            ? items.First(i => i.Task is null)
            : items.First(i => i.Task is false);

        var text = ((TextInline)item.Inlines[0]).Text;

        return ordered ? text : "☐ " + text;
    }

    private dynamic FindProofParagraph(int from, string text)
    {
        dynamic range = _proof.Range(from, (int)_proof.Content.End);
        dynamic find = range.Find;

        find.ClearFormatting();
        find.Text = text;
        find.MatchCase = true;
        find.Forward = true;
        find.Wrap = 0;

        if (!(bool)find.Execute())
        {
            throw new InvalidDataException($"Proof list item not found: {text}");
        }

        return range.Paragraphs.Item(1);
    }

    private void ReplaceWithMarker(
        int start,
        int end,
        string marker
    )
    {
        _doc.Range(start, end).Delete();
        _doc.Range(start, start).InsertBefore(marker + "\r");
        ResetMarkerParagraph(ParaAt(_doc, start));
    }

    private void DeleteRange(int start, int end) => _doc.Range(start, end).Delete();

    // Marker paragraphs are Normal and unnumbered with no inherited direct formatting (C3/C4).
    private static void ResetMarkerParagraph(dynamic paragraph)
    {
        paragraph.Style = StyleNormal;

        dynamic range = paragraph.Range;

        range.ListFormat.RemoveNumbers();
        range.Font.Reset();
        range.ParagraphFormat.Reset();
    }

    private void RemoveTrailingEmptyParagraph()
    {
        dynamic last = _doc.Paragraphs.Last;

        if ((string)last.Range.Text != "\r")
        {
            return;
        }

        var start = (int)last.Range.Start;

        if (start > 0)
        {
            _doc.Range(start - 1, start).Delete();
        }
    }

    private static void SetCellText(dynamic cell, string text)
    {
        // Direct cell text assignment (annex C7): trimming end-of-cell markers fails on empty and new rows.
        cell.Range.Text = text;
    }

    private string HeadingBookmark(string sectionId)
    {
        var section = _plan.Sections.SingleOrDefault(s => s.Id == sectionId) ?? throw new InvalidDataException(
            $"Missing section '{sectionId}'."
        );

        var heading = section.Blocks.OfType<HeadingBlock>().FirstOrDefault() ?? throw new InvalidDataException(
            $"Section '{sectionId}' has no heading."
        );

        return WordProofBuilder.Bookmark(
            "sec",
            heading.Id ?? throw new InvalidDataException($"Section '{sectionId}' heading has no id.")
        );
    }

    private static int BookmarkStart(dynamic document, string name) => (int)document.Bookmarks.Item(name).Range.Start;

    private static dynamic ParaAt(dynamic document, int position) =>
        document.Range(position, position).Paragraphs.Item(1);
}
