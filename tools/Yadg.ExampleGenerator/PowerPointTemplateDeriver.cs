using System.Runtime.Versioning;

namespace Yadg.ExampleGenerator;

// Derives YadgTemplates/overview.pptx from a copy of the independent native PowerPoint proof (A4 design, seed steps 5-6,
// AC-10 level exemplars). The proof is never opened for writing: only the copy is edited through real PowerPoint, and every
// slide keeps its native layout, title placeholder, master relationships and static shapes.
[SupportedOSPlatform("windows")]
public sealed class PowerPointTemplateDeriver
{
    private const int MsoTrue = -1;
    private const int MsoFalse = 0;
    private const int PpAutoSizeNone = 0;
    private const int MsoAutoSizeNone = 0;
    private const int MsoTextOrientationHorizontal = 1;
    private const int BulletCharacter = 8226;
    private const string BodyFont = "Calibri";
    private const string CodeFont = "Courier New";

    private readonly PowerPointPlan _plan;
    private dynamic _app = null!;
    private dynamic _pres = null!;

    private PowerPointTemplateDeriver(PowerPointPlan plan) => _plan = plan;

    public static string Derive(
        PowerPointPlan plan,
        string proofPptx,
        string templatePptx
    )
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            throw new InvalidOperationException("PowerPoint automation requires an STA thread.");
        }

        if (File.Exists(templatePptx) || Directory.Exists(templatePptx))
        {
            throw new IOException("Refusing to overwrite the derived PowerPoint template.");
        }

        return new PowerPointTemplateDeriver(plan).Run(Path.GetFullPath(proofPptx), Path.GetFullPath(templatePptx));
    }

    private string Run(string proofPptx, string templatePptx)
    {
        OfficeOwnership.RequireNoPreexistingInstance("POWERPNT", "PowerPoint");

        var appType = Type.GetTypeFromProgID("PowerPoint.Application", throwOnError: true)!;

        _app = Activator.CreateInstance(appType)!;

        try
        {
            _app.Visible = MsoTrue;
            File.Copy(proofPptx, templatePptx, overwrite: false);
            _pres = _app.Presentations.Open(templatePptx, MsoFalse, MsoFalse, MsoFalse);

            if ((int)_pres.Slides.Count != _plan.Slides.Count)
            {
                throw new InvalidDataException("Proof slide count differs from the recipe.");
            }

            for (var i = 0; i < _plan.Slides.Count; i++)
            {
                DeriveSlide(_pres.Slides.Item(i + 1), _plan.Slides[i]);
            }

            // Verified before the save: every image region is at its recipe rectangle and does not autosize.
            for (var i = 0; i < _plan.Slides.Count; i++)
            {
                VerifyImageRegions(_pres.Slides.Item(i + 1), _plan.Slides[i]);
            }

            _pres.Save();
            return (string)_app.Version;
        }
        finally
        {
            if (_pres is not null)
            {
                _pres.Close();
            }

            OfficeOwnership.QuitOwned((object)_app, () => (int)_app.Presentations.Count, "PowerPoint");
        }
    }

    private void DeriveSlide(dynamic slide, SlidePlan plan)
    {
        dynamic title = FindShape(slide, "YADG title");

        title.TextFrame.TextRange.Text = "{{title}}";

        foreach (var (name, region) in plan.Geometry.Regions)
        {
            dynamic shape = FindShape(slide, "region:" + name);

            switch (region.Type)
            {
                case "text":
                    DeriveText(shape, name, region);
                    break;
                case "image":
                    DeriveImage(slide, shape, name, region);
                    break;
                case "table":
                    var rows = plan.Regions.GetValueOrDefault(name)?.OfType<TableBlock>().FirstOrDefault()?.Rows.Count
                        ?? throw new InvalidDataException($"Table region '{name}' has no prototype rows in the recipe.");

                    DeriveTable(shape, region, rows);
                    break;
                default:
                    throw new InvalidDataException($"Unknown region type '{region.Type}' for '{name}'.");
            }
        }

        // The layout marker is a dedicated shape, not hidden metadata; the product removes it from generated slides.
        dynamic marker = slide.Shapes.AddTextbox(MsoTextOrientationHorizontal, 820, 8, 132, 16);

        marker.Name = "YADG prototype " + plan.Layout;
        marker.TextFrame.TextRange.Text = "{{slide:" + plan.Layout + "}}";
        marker.TextFrame.TextRange.Font.Size = 6;
        marker.Fill.Visible = MsoFalse;
        marker.Line.Visible = MsoFalse;
    }

    // Six paragraphs: plain marker, ordinary sample, distinct heading sample, level-0 and level-1 bullet samples (AC-10
    // per-level exemplars), and a sole-run code sample. Explicit native margins follow the proof's 36/58 pt hanging layout.
    private static void DeriveText(
        dynamic shape,
        string name,
        RegionGeometry region
    )
    {
        dynamic range = shape.TextFrame.TextRange;
        var color = (int)range.Font.Color.RGB;
        var body = (float)(region.Body ?? 22);
        var heading = (float)(region.Heading ?? body + 6);

        range.Text = string.Join(
            "\r",
            "{{" + name + "}}",
            "ordinary paragraph example",
            "content heading example",
            "list formatting example",
            "nested list formatting example",
            "{{codeInline}}"
        );

        SetRole(shape, 1, body, color, bold: false, bullet: false, level: 1, left: 0, first: 0);
        SetRole(shape, 2, body, color, bold: false, bullet: false, level: 1, left: 0, first: 0);
        SetRole(shape, 3, heading, color, bold: true, bullet: false, level: 1, left: 0, first: 0);
        SetRole(shape, 4, body, color, bold: false, bullet: true, level: 1, left: 36, first: -18);
        SetRole(shape, 5, body, color, bold: false, bullet: true, level: 2, left: 58, first: -18);
        SetRole(shape, 6, body, color, bold: false, bullet: false, level: 1, left: 0, first: 0);

        dynamic code = shape.TextFrame.TextRange.Paragraphs(6);

        code.Font.Name = CodeFont;
    }

    private static void SetRole(
        dynamic shape,
        int paragraph,
        float size,
        int color,
        bool bold,
        bool bullet,
        int level,
        float left,
        float first
    )
    {
        dynamic para = shape.TextFrame.TextRange.Paragraphs(paragraph);

        para.Font.Name = BodyFont;
        para.Font.Size = size;
        para.Font.Color.RGB = color;
        para.Font.Bold = bold ? MsoTrue : MsoFalse;
        para.ParagraphFormat.SpaceBefore = 0;
        para.ParagraphFormat.SpaceAfter = 6;
        para.IndentLevel = level;
        para.ParagraphFormat.Bullet.Visible = bullet ? MsoTrue : MsoFalse;

        if (bullet)
        {
            para.ParagraphFormat.Bullet.Character = BulletCharacter;
        }

        dynamic format = shape.TextFrame2.TextRange.Paragraphs(paragraph).ParagraphFormat;

        format.LeftIndent = left;
        format.FirstLineIndent = first;
    }

    // Image regions are bounded text shapes carrying {{image}}; the picture is replaced at the full region rectangle.
    // A textbox defaults to shape-to-fit autosize, which shrinks the frame to its marker text. Autosize is therefore turned
    // off first, and the recipe rectangle is restored after the text is set.
    private static void DeriveImage(
        dynamic slide,
        dynamic picture,
        string name,
        RegionGeometry region
    )
    {
        var (x, y, w, h) = (region.Rect[0], region.Rect[1], region.Rect[2], region.Rect[3]);
        picture.Delete();

        dynamic box = slide.Shapes.AddTextbox(MsoTextOrientationHorizontal, (float)x, (float)y, (float)w, (float)h);

        box.Name = "region:" + name;
        box.Fill.Visible = MsoFalse;
        box.Line.Visible = MsoFalse;
        box.TextFrame.AutoSize = PpAutoSizeNone;
        box.TextFrame2.AutoSize = MsoAutoSizeNone;
        box.TextFrame.TextRange.Text = "{{image}}";
        box.TextFrame.TextRange.Font.Name = BodyFont;
        box.TextFrame.TextRange.Font.Size = 14;

        box.Left = (float)x;
        box.Top = (float)y;
        box.Width = (float)w;
        box.Height = (float)h;
    }

    // Each image region must keep its recipe rectangle and must not autosize. Tolerance covers single-precision COM values.
    private static void VerifyImageRegions(dynamic slide, SlidePlan plan)
    {
        foreach (var (name, region) in plan.Geometry.Regions)
        {
            if (region.Type != "image")
            {
                continue;
            }

            dynamic box = FindShape(slide, "region:" + name);
            var expected = new[] { region.Rect[0], region.Rect[1], region.Rect[2], region.Rect[3] };
            double[] actual = [(float)box.Left, (float)box.Top, (float)box.Width, (float)box.Height];

            for (var i = 0; i < 4; i++)
            {
                if (Math.Abs(actual[i] - Convert.ToDouble(expected[i])) > 0.05)
                {
                    throw new InvalidDataException(
                        $"Image region '{name}' on layout '{plan.Layout}' is not at its recipe rectangle (component {i}: {actual[i]:F2} pt, expected {Convert.ToDouble(
                            expected[i]
                        ):F2} pt)."
                    );
                }
            }

            if ((int)box.TextFrame.AutoSize != PpAutoSizeNone || (int)box.TextFrame2.AutoSize != MsoAutoSizeNone)
            {
                throw new InvalidDataException(
                    $"Image region '{name}' on layout '{plan.Layout}' still autosizes to its text."
                );
            }
        }
    }

    // Two prototype rows: header with the sole {{table}} marker and one body example. Row heights are sized for the
    // planned body row count; column proportions come from the recipe.
    private static void DeriveTable(
        dynamic shape,
        RegionGeometry region,
        int bodyRows
    )
    {
        dynamic table = shape.Table;

        for (var r = (int)table.Rows.Count; r >= 3; r--)
        {
            table.Rows.Item(r).Delete();
        }

        table.Cell(1, 1).Shape.TextFrame.TextRange.Text = "{{table}}";

        var columns = region.Columns;

        if (columns is not null)
        {
            for (var c = 1; c <= (int)table.Columns.Count; c++)
            {
                table.Columns.Item(c).Width = (float)(region.Rect[2] * columns[c - 1]);
            }
        }

        var rowHeight = (float)(Math.Floor(region.Rect[3] / (bodyRows + 1)) - 2);

        table.Rows.Item(1).Height = rowHeight;
        table.Rows.Item(2).Height = rowHeight;
    }

    private static dynamic FindShape(dynamic slide, string name)
    {
        var count = (int)slide.Shapes.Count;

        for (var i = 1; i <= count; i++)
        {
            dynamic shape = slide.Shapes.Item(i);

            if ((string)shape.Name == name)
            {
                return shape;
            }
        }

        throw new InvalidDataException($"Proof shape '{name}' not found on slide.");
    }
}
