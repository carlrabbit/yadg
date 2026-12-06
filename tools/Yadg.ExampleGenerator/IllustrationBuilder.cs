using System.Runtime.Versioning;

namespace Yadg.ExampleGenerator;

// Creates the fixed illustrative raster (images/workspace-anatomy.png) in a native PowerPoint one-slide 960x540 presentation,
// exported as a 1440x810 PNG. The content is the reviewed illustrative resource map, not a screenshot of a product.
[SupportedOSPlatform("windows")]
public static class IllustrationBuilder
{
    private const int MsoTrue = -1;
    private const int MsoFalse = 0;
    private const int MsoRectangle = 1;
    private const int PpSlideSizeCustom = 7;
    private const int BlankLayoutIndex = 7;

    private static readonly int Navy = Rgb("#142C46");
    private static readonly int Teal = Rgb("#147D85");
    private static readonly int Slate = Rgb("#526477");
    private static readonly int Mist = Rgb("#E7EEF4");
    private static readonly int PaleTeal = Rgb("#EFF7F6");
    private static readonly int Body = Rgb("#25374A");
    private static readonly int White = Rgb("#FFFFFF");

    public static void Build(string outputPath)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            throw new InvalidOperationException("PowerPoint automation requires an STA thread.");
        }

        if (File.Exists(outputPath) || Directory.Exists(outputPath))
        {
            throw new IOException("Refusing to overwrite the illustration.");
        }

        OfficeOwnership.RequireNoPreexistingInstance("POWERPNT", "PowerPoint");

        var appType = Type.GetTypeFromProgID("PowerPoint.Application", throwOnError: true)!;
        dynamic app = Activator.CreateInstance(appType)!;
        dynamic? presentation = null;

        try
        {
            app.Visible = MsoTrue;
            presentation = app.Presentations.Add(MsoTrue);
            presentation.PageSetup.SlideSize = PpSlideSizeCustom;
            presentation.PageSetup.SlideWidth = 960f;
            presentation.PageSetup.SlideHeight = 540f;

            dynamic layouts = presentation.Designs.Item(1).SlideMaster.CustomLayouts;
            dynamic slide = presentation.Slides.AddSlide(1, layouts.Item(BlankLayoutIndex));

            slide.FollowMasterBackground = MsoFalse;
            slide.Background.Fill.Solid();
            slide.Background.Fill.ForeColor.RGB = White;

            Text(slide, 32, 22, 900, 48, "WORKSPACE ANATOMY", 32, Navy, true);
            Text(slide, 35, 75, 885, 32, "Authoring inputs", 20, Teal, true);
            Panel(slide, 40, 122, 540, 330, Mist);
            Text(slide, 61, 138, 490, 40, "YADG.md", 29, Navy, true);
            Text(slide, 62, 191, 510, 45, "chapters/     slides/", 24, Body, false);
            Text(slide, 62, 246, 510, 45, "YadgTemplates/", 24, Body, false);
            Text(slide, 62, 301, 510, 45, "images/       themes/", 24, Body, false);
            Text(slide, 62, 382, 510, 44, "Maintain these together.", 19, Slate, false);
            Text(slide, 618, 75, 315, 32, "Derived results", 20, Teal, true);
            Panel(slide, 610, 122, 310, 330, PaleTeal);
            Text(slide, 623, 148, 285, 260, "YadgPreWords\rYadgPresentations\rYadgWords\rYadgPdfs", 23, Navy, false);
            Text(slide, 37, 472, 890, 45, "Illustrative resource map — not a filesystem screenshot.", 17, Slate, false);

            slide.Export(Path.GetFullPath(outputPath), "PNG", 1440, 810);
            presentation.Saved = MsoTrue;
        }
        finally
        {
            presentation?.Close();
            OfficeOwnership.QuitOwned((object)app, () => (int)app.Presentations.Count, "PowerPoint");
        }
    }

    private static void Text(
        dynamic slide,
        float x,
        float y,
        float w,
        float h,
        string text,
        float size,
        int color,
        bool bold
    )
    {
        dynamic box = slide.Shapes.AddTextbox(1, x, y, w, h);

        box.TextFrame.AutoSize = 0;
        box.TextFrame.TextRange.Text = text;
        box.TextFrame.TextRange.Font.Name = "Calibri";
        box.TextFrame.TextRange.Font.Size = size;
        box.TextFrame.TextRange.Font.Color.RGB = color;
        box.TextFrame.TextRange.Font.Bold = bold ? MsoTrue : MsoFalse;
        box.Fill.Visible = MsoFalse;
        box.Line.Visible = MsoFalse;
    }

    private static void Panel(
        dynamic slide,
        float x,
        float y,
        float w,
        float h,
        int color
    )
    {
        dynamic shape = slide.Shapes.AddShape(MsoRectangle, x, y, w, h);

        shape.Fill.Solid();
        shape.Fill.ForeColor.RGB = color;
        shape.Line.Visible = MsoFalse;
    }

    private static int Rgb(string hex)
    {
        var h = hex.TrimStart('#');

        return Convert.ToInt32(h[..2], 16) + 256 * Convert.ToInt32(h[2..4], 16) + 65536 * Convert.ToInt32(h[4..6], 16);
    }
}
