using System.Runtime.Versioning;
using System.Text;

namespace Yadg.ExampleGenerator;

// Creates the independent overview.pptx proof in real desktop PowerPoint through late-bound COM on this STA thread. The deck
// is a new 960x540 presentation with the sixteen documented layout IDs, native text, native tables, native list levels with
// explicit a:pPr margins and contained pictures. Only the owned presentation is saved, exported and closed.
[SupportedOSPlatform("windows")]
public sealed class PowerPointProofBuilder
{
    private const int MsoTrue = -1;
    private const int MsoFalse = 0;
    private const int PpSlideSizeCustom = 7;
    private const int PpSaveAsOpenXmlPresentation = 24;
    private const int MsoTextOrientationHorizontal = 1; // AddTextbox takes an MsoTextOrientation, not an MsoShapeType.
    private const int MsoPlaceholder = 14;
    private const int MsoTable = 19;
    private const int MsoAutoShape = 1;
    private const int MsoRectangle = 1;
    private const int MsoBulletCharacter = 1;
    private const string CodeFont = "Courier New";
    private const string BodyFont = "Calibri";

    private readonly PowerPointPlan _plan;
    private readonly IReadOnlyDictionary<string, string> _svgFiles;
    private readonly string _imageRoot;
    private readonly int _navy;
    private readonly int _white;
    private readonly int _mist;
    private readonly int _teal;
    private dynamic? _app;
    private dynamic? _pres;

    private PowerPointProofBuilder(
        PowerPointPlan plan,
        IReadOnlyDictionary<string, string> svgFiles,
        string imageRoot
    )
    {
        _plan = plan;
        _svgFiles = svgFiles;
        _imageRoot = imageRoot;
        _navy = Rgb(plan.Colors["navy"]);
        _white = Rgb(plan.Colors["white"]);
        _mist = Rgb(plan.Colors["mist"]);
        _teal = Rgb(plan.Colors["teal"]);
    }

    public static void Build(
        PowerPointPlan plan,
        IReadOnlyDictionary<string, string> svgFiles,
        string imageRoot,
        string pptxPath,
        string renderDirectory
    ) =>
        new PowerPointProofBuilder(plan, svgFiles, imageRoot).Run(pptxPath, renderDirectory);

    private void Run(string pptxPath, string renderDirectory)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            throw new InvalidOperationException("PowerPoint automation requires an STA thread.");
        }

        OfficeOwnership.RequireNoPreexistingInstance("POWERPNT", "PowerPoint");

        var appType = Type.GetTypeFromProgID("PowerPoint.Application", throwOnError: true)!;

        _app = Activator.CreateInstance(appType)!;

        try
        {
            _app.Visible = MsoTrue;
            _pres = _app.Presentations.Add(MsoTrue);

            dynamic pres = _pres!;

            pres.PageSetup.SlideSize = PpSlideSizeCustom;
            pres.PageSetup.SlideWidth = 960f;
            pres.PageSetup.SlideHeight = 540f;

            dynamic layouts = pres.Designs.Item(1).SlideMaster.CustomLayouts;
            int index = 1;

            foreach (var plan in _plan.Slides)
            {
                dynamic slide = pres.Slides.AddSlide(index++, layouts.Item(LayoutIndex(plan.Layout)));

                BuildSlide(slide, plan);
            }

            pres.SaveAs(pptxPath, PpSaveAsOpenXmlPresentation);
            Directory.CreateDirectory(renderDirectory);

            int n = 1;

            foreach (var slide in Enumerable.Range(1, (int)pres.Slides.Count))
            {
                dynamic s = pres.Slides.Item(slide);

                s.Export(Path.Combine(renderDirectory, $"slide-{n:00}.png"), "PNG", 1440, 810);
                n++;
            }
        }
        finally
        {
            if (_pres is not null)
            {
                _pres.Close();
                _pres = null;
            }

            if (_app is not null)
            {
                OfficeOwnership.QuitOwned((object)_app, () => (int)_app.Presentations.Count, "PowerPoint");
                _app = null;
            }
        }
    }

    // Layout IDs select native custom layouts of the default master: Title Slide, Title and Content, Section Header, Title Only.
    private static int LayoutIndex(string layout) => layout switch
    {
        "title" => 1,
        "content" => 2,
        "section" => 3,
        "two-columns"
            or "three-columns"
            or "image-above-text"
            or "two-rows"
            or "three-rows"
            or "grid-2x2"
            or "text-image"
            or "image-text"
            or "image"
            or "text-above-image"
            or "table"
            or "text-table"
            or "table-text" => 6,
        _ => throw new InvalidDataException($"Unknown slide layout '{layout}'."),
    };

    private void BuildSlide(dynamic slide, SlidePlan plan)
    {
        var geometry = plan.Geometry;

        if (geometry.Dark)
        {
            slide.FollowMasterBackground = 0;
            slide.Background.Fill.Solid();
            slide.Background.Fill.ForeColor.RGB = _navy;
        }

        // Keep the first (title) placeholder; every other placeholder of the native layout is removed.
        for (var i = (int)slide.Shapes.Placeholders.Count; i >= 2; i--)
        {
            slide.Shapes.Placeholders.Item(i).Delete();
        }

        dynamic title = slide.Shapes.Placeholders.Item(1);

        title.Name = "YADG title";
        title.Left = (float)geometry.Title[0];
        title.Top = (float)geometry.Title[1];
        title.Width = (float)geometry.Title[2];
        title.Height = (float)geometry.Title[3];

        var titleText = PlainText(plan.Title);

        title.TextFrame.TextRange.Text = titleText;
        title.TextFrame.TextRange.Font.Name = BodyFont;
        title.TextFrame.TextRange.Font.Size = (float)geometry.TitleSize;
        title.TextFrame.TextRange.Font.Bold = MsoTrue;
        title.TextFrame.TextRange.Font.Color.RGB = geometry.Dark ? _white : _navy;

        foreach (var (name, region) in geometry.Regions)
        {
            var blocks = plan.Regions.GetValueOrDefault(name) ?? Array.Empty<Block>();

            switch (region.Type)
            {
                case "text":
                    WriteTextRegion(slide, name, region, blocks, geometry.Dark);
                    break;
                case "image":
                    WriteImageRegion(slide, name, region, blocks);
                    break;
                case "table":
                    WriteTableRegion(slide, name, region, blocks);
                    break;
                default:
                    throw new InvalidDataException($"Unknown region type '{region.Type}' in slide '{titleText}'.");
            }
        }
    }

    private void WriteTextRegion(
        dynamic slide,
        string name,
        RegionGeometry region,
        IReadOnlyList<Block> blocks,
        bool dark
    )
    {
        var (x, y, w, h) = (region.Rect[0], region.Rect[1], region.Rect[2], region.Rect[3]);

        var pad = region.Pad ?? 0;

        if (w - 2 * pad <= 0 || h - 2 * pad <= 0)
        {
            throw new InvalidDataException(
                $"Text region '{name}' has no positive inner extent: rect=[{x},{y},{w},{h}] pad={pad}."
            );
        }

        if (!dark && pad > 0)
        {
            dynamic panel = slide.Shapes.AddShape(MsoRectangle, (float)x, (float)y, (float)w, (float)h);

            panel.Name = "panel:" + name;
            panel.Fill.Solid();
            panel.Fill.ForeColor.RGB = _mist;
            panel.Line.Visible = MsoFalse;

            dynamic rule = slide.Shapes.AddShape(MsoRectangle, (float)x, (float)y, (float)w, 4f);

            rule.Name = "rule:" + name;
            rule.Fill.Solid();
            rule.Fill.ForeColor.RGB = _teal;
            rule.Line.Visible = MsoFalse;
        }

        dynamic box = slide.Shapes.AddTextbox(
            MsoTextOrientationHorizontal,
            (float)(x + pad),
            (float)(y + pad),
            (float)(w - 2 * pad),
            (float)(h - 2 * pad)
        );

        box.Name = "region:" + name;
        box.Fill.Visible = MsoFalse;
        box.Line.Visible = MsoFalse;

        dynamic frame = box.TextFrame;

        frame.AutoSize = 0;
        frame.WordWrap = MsoTrue;
        frame.MarginLeft = 0f;
        frame.MarginRight = 0f;
        frame.MarginTop = 0f;
        frame.MarginBottom = 0f;

        StringBuilder text = new();
        List<ParagraphSpec> paragraphs = new();

        foreach (var block in blocks)
        {
            AddParagraphs(block, paragraphs, text, region, dark);
        }

        if (paragraphs.Count == 0)
        {
            throw new InvalidDataException($"Text region '{name}' has no content.");
        }

        frame.TextRange.Text = text.ToString();
        ApplySpecs(box, paragraphs);
    }

    private sealed record ParagraphSpec(
        int Start,
        int Length,
        double Size,
        bool Bold,
        int Color,
        int IndentLevel,
        bool Bullet,
        List<(int Start, int Length, Inline Inline)> Runs
    );

    private void AddParagraphs(
        Block block,
        List<ParagraphSpec> output,
        StringBuilder text,
        RegionGeometry region,
        bool dark
    )
    {
        var color = dark ? _white : _navy;

        switch (block)
        {
            case HeadingBlock heading:
                AddParagraph(output, text, heading.Inlines, region.Heading ?? 20, true, color, 0, false);
                break;
            case ParagraphBlock paragraph:
                AddParagraph(output, text, paragraph.Inlines, region.Body ?? 18, false, color, 0, false);
                break;
            case ListBlock list:
                foreach (var item in list.Items)
                {
                    if (item.Task is not null || item.Ordered)
                    {
                        throw new InvalidDataException("Presentation lists support unordered items only.");
                    }

                    if (item.Level > 8)
                    {
                        throw new InvalidDataException("Presentation list level exceeds 8.");
                    }

                    AddParagraph(output, text, item.Inlines, region.Body ?? 18, false, color, item.Level, true);
                }

                break;
            default:
                throw new InvalidDataException($"Presentation regions do not support {block.GetType().Name}.");
        }
    }

    private void AddParagraph(
        List<ParagraphSpec> output,
        StringBuilder text,
        IReadOnlyList<Inline> inlines,
        double size,
        bool bold,
        int color,
        int level,
        bool bullet
    )
    {
        if (output.Count > 0)
        {
            text.Append('\r');
        }

        var start = text.Length;
        List<(int Start, int Length, Inline Inline)> runs = new();

        foreach (var inline in inlines)
        {
            var value = inline switch
            {
                TextInline t => t.Text,
                BoldInline b => b.Text,
                CodeInline c => c.Text,
                LinkInline l => l.Text,
                _ => throw new InvalidDataException($"Presentation text does not support {inline.GetType().Name}."),
            };

            runs.Add((text.Length, value.Length, inline));
            text.Append(value);
        }

        output.Add(new ParagraphSpec(start, text.Length - start, size, bold, color, level, bullet, runs));
    }

    private void ApplySpecs(dynamic box, List<ParagraphSpec> specs)
    {
        dynamic range = box.TextFrame.TextRange;
        dynamic range2 = box.TextFrame2.TextRange;

        for (var i = 0; i < specs.Count; i++)
        {
            var spec = specs[i];
            dynamic paragraph = range.Paragraphs(i + 1);

            paragraph.Font.Name = BodyFont;
            paragraph.Font.Size = (float)spec.Size;
            paragraph.Font.Bold = spec.Bold ? MsoTrue : MsoFalse;
            paragraph.Font.Color.RGB = spec.Color;
            paragraph.ParagraphFormat.SpaceBefore = 0f;
            paragraph.ParagraphFormat.SpaceAfter = 6f;

            dynamic paragraph2 = range2.Paragraphs(i + 1);

            paragraph2.ParagraphFormat.IndentLevel = spec.IndentLevel + 1;

            if (spec.Bullet)
            {
                // Explicit native margins per level (a:pPr marL/indent): level 1 text at 36 pt with an 18 pt hanging bullet,
                // level 2 text at 58 pt with the bullet at 40 pt.
                dynamic bullet = paragraph.ParagraphFormat.Bullet;

                bullet.Visible = MsoTrue;
                bullet.Type = MsoBulletCharacter;
                bullet.Character = 8226;
                paragraph2.ParagraphFormat.LeftIndent = spec.IndentLevel == 0 ? 36f : 58f;
                paragraph2.ParagraphFormat.FirstLineIndent = -18f;
            }
            else
            {
                paragraph.ParagraphFormat.Bullet.Visible = MsoFalse;
                paragraph2.ParagraphFormat.LeftIndent = 0f;
                paragraph2.ParagraphFormat.FirstLineIndent = 0f;
            }

            foreach (var (start, length, inline) in spec.Runs)
            {
                if (length == 0)
                {
                    continue;
                }

                dynamic characters = range.Characters(start + 1, length);

                switch (inline)
                {
                    case BoldInline:
                        characters.Font.Bold = MsoTrue;
                        break;
                    case CodeInline:
                        characters.Font.Name = CodeFont;
                        break;
                    case LinkInline link:
                        if (link.Target.StartsWith('#'))
                        {
                            throw new InvalidDataException("PowerPoint proofs use external links only.");
                        }

                        characters.ActionSettings.Item(1).Hyperlink.Address = link.Target;
                        break;
                }
            }
        }
    }

    private void WriteImageRegion(
        dynamic slide,
        string name,
        RegionGeometry region,
        IReadOnlyList<Block> blocks
    )
    {
        if (blocks.Count != 1 || blocks[0] is not FigureBlock figure)
        {
            throw new InvalidDataException($"Image region '{name}' needs exactly one figure.");
        }

        string path;

        path = figure.Producer == "raster"
            ? Path.Combine(
                _imageRoot,
                figure.Path ?? figure.Source ?? throw new InvalidDataException(
                    $"Raster region '{name}' has no image path."
                )
            )
            : _svgFiles.GetValueOrDefault(figure.Id) ?? throw new InvalidDataException(
                $"Figure '{figure.Id}' has no rendered SVG."
            );

        path = Path.GetFullPath(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Figure asset is missing.", path);
        }

        var (x, y, w, h) = (region.Rect[0], region.Rect[1], region.Rect[2], region.Rect[3]);

        dynamic picture = slide.Shapes.AddPicture(path, MsoFalse, MsoTrue, (float)x, (float)y, -1f, -1f);

        picture.LockAspectRatio = MsoTrue;

        var factor = Math.Min(w / (double)picture.Width, h / (double)picture.Height);

        picture.Width = (float)((double)picture.Width * factor);
        picture.Left = (float)(x + (w - (double)picture.Width) / 2);
        picture.Top = (float)(y + (h - (double)picture.Height) / 2);
        picture.Name = "region:" + name;
        picture.AlternativeText = figure.Caption ?? string.Empty;
    }

    private void WriteTableRegion(
        dynamic slide,
        string name,
        RegionGeometry region,
        IReadOnlyList<Block> blocks
    )
    {
        if (blocks.Count != 1 || blocks[0] is not TableBlock table)
        {
            throw new InvalidDataException($"Table region '{name}' needs exactly one table.");
        }

        if (table.Header.Count != 2 || table.Rows.Any(row => row.Count != 2))
        {
            throw new InvalidDataException("Presentation tables are two-column.");
        }

        var columns = region.Columns ?? throw new InvalidDataException($"Table region '{name}' has no columns.");

        var (x, y, w, h) = (region.Rect[0], region.Rect[1], region.Rect[2], region.Rect[3]);

        var rowCount = table.Rows.Count + 1;
        dynamic frame = slide.Shapes.AddTable(rowCount, 2, (float)x, (float)y, (float)w, (float)h);

        frame.Name = "region:" + name;
        frame.Table.Columns.Item(1).Width = (float)(w * columns[0]);
        frame.Table.Columns.Item(2).Width = (float)(w * columns[1]);

        var rowHeight = (float)(Math.Floor(h / rowCount) - 2);
        List<IReadOnlyList<Inline>[]> cells = [table.Header.ToArray()];

        cells.AddRange(table.Rows.Select(row => row.ToArray()));

        for (var r = 1; r <= rowCount; r++)
        {
            frame.Table.Rows.Item(r).Height = rowHeight;

            for (var c = 1; c <= 2; c++)
            {
                dynamic cell = frame.Table.Cell(r, c).Shape;

                cell.TextFrame.TextRange.Text = PlainText(cells[r - 1][c - 1]);

                var font = cell.TextFrame.TextRange.Font;

                font.Name = BodyFont;
                font.Size = (float)(r == 1 ? 20 : region.Body ?? 20);
                font.Bold = r == 1 ? MsoTrue : MsoFalse;
                font.Color.RGB = r == 1 ? _white : _navy;
                cell.Fill.Solid();
                cell.Fill.ForeColor.RGB = r == 1 ? _navy : _white;
            }
        }
    }

    private static string PlainText(IReadOnlyList<Inline> inlines) =>
        string.Concat(
            inlines.Select(
                inline => inline switch
                {
                    TextInline t => t.Text,
                    BoldInline b => b.Text,
                    CodeInline c => c.Text,
                    LinkInline l => l.Text,
                    _ => throw new InvalidDataException(
                        $"Title or table text does not support {inline.GetType().Name}."
                    ),
                }
            )
        );

    private static int Rgb(string hex)
    {
        var h = hex.TrimStart('#');

        return Convert.ToInt32(h[..2], 16) + 256 * Convert.ToInt32(h[2..4], 16) + 65536 * Convert.ToInt32(h[4..6], 16);
    }
}
