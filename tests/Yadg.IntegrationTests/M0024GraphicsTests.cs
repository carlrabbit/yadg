using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using Yadg.Core;
using Yadg.Core.Graphics;
using Yadg.Presentation;
using Yadg.Word;
using OpenXmlPresentationDocument = DocumentFormat.OpenXml.Packaging.PresentationDocument;
using P = DocumentFormat.OpenXml.Presentation;

namespace Yadg.IntegrationTests;

public sealed class M0024GraphicsTests
{
    [Fact]
    public void RendersDataBearingGraphicAsPassiveNativeSvg()
    {
        const string body = """
version: 1
::: stack {width=260}
  ::: card {#source}
    ## Source
    **800 BT** market valuation
  :::
  ::: bar {value=640 max=800}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "capacity");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains("<svg", result.Svg, StringComparison.Ordinal);
        Assert.Contains("800 BT", result.Svg, StringComparison.Ordinal);
        Assert.Contains("640", result.Svg, StringComparison.Ordinal);
        Assert.DoesNotContain("script", result.Svg, StringComparison.OrdinalIgnoreCase);
        Assert.True(double.IsFinite(result.Dimensions!.Width));
        Assert.True(double.IsFinite(result.Dimensions.Height));
        XDocument.Parse(result.Svg!);
    }

    [Fact]
    public void InvalidBarScaleKeepsValuesVisibleAndWarns()
    {
        const string body = """
version: 1
::: stack {width=240}
  ::: bar {value=2 max=1}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "overflow");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-005");
        Assert.Contains("2 / 1", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsExcessAuthoredTableCellsInsteadOfDroppingThem()
    {
        const string body = """
version: 1
::: stack {width=320}
  ::: table {#records}
    | Key | Value |
    | --- | --- |
    | K1 | preserved | excess |
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "table");

        Assert.False(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.IsError && diagnostic.Message.Contains("excess authored cells", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownInlineIconUsesVisibleWarningFallback()
    {
        const string body = """
version: 1
::: stack {width=240}
  Unknown :icon[not-a-real-icon] icon.
:::
""";

        var result = GraphicsRenderer.Render(body, "icon");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-003");
        Assert.Contains(">?</text>", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void InsertsSameNativeSvgIntoRealDocxAndPptxPackages()
    {
        var root = FindRepositoryRoot();
        var artifacts = Path.Combine(root, "artifacts", "M0024");
        Directory.CreateDirectory(artifacts);
        const string body = """
version: 1
::: stack {width=260}
  ::: card {#source}
    ## Source
    Integration artifact 800 BT
  :::
:::
""";
        var svg = GraphicsRenderer.Render(body, "review-graphic");
        Assert.True(svg.IsValid, string.Join(Environment.NewLine, svg.Diagnostics));

        var markdown = "# Diagram {#text-image}\n\n## Notes {#text}\n\nGraphic follows.\n\n## Picture {#image}\n\n```graphic {#review-graphic caption=\"Review graphic\"}\n" + body + "\n```\n";
        var parsed = MarkdownDocumentParser.Parse(markdown, Path.Combine(artifacts, "review.md"));
        Assert.NotNull(parsed.Document);
        Assert.Equal(body, parsed.Document!.FindFigure("review-graphic")?.GeneratedSource);
        var dispatchDiagnostics = new List<Diagnostic>();
        var resolvedDocument = DiagramForgeAdapter.RenderFigures(parsed.Document!, null, dispatchDiagnostics, GraphicTheme.BuiltIn("light"));
        Assert.DoesNotContain(dispatchDiagnostics, diagnostic => diagnostic.IsError);
        var templateDocx = Path.Combine(artifacts, "template.docx");
        CreateDocxTemplate(templateDocx);
        var outputDocx = Path.Combine(artifacts, "representative.docx");
        var analysis = WordAuthoring.Analyze(templateDocx, resolvedDocument);
        Assert.True(analysis.IsValid, string.Join(Environment.NewLine, analysis.Diagnostics));
        WordAuthoring.Author(templateDocx, outputDocx, resolvedDocument);
        using (var docx = WordprocessingDocument.Open(outputDocx, false))
        {
            var svgPart = Assert.Single(docx.MainDocumentPart!.ImageParts, part => part.ContentType == "image/svg+xml");
            using var stream = svgPart.GetStream();
            using var reader = new StreamReader(stream);
            Assert.Equal(svg.Svg, reader.ReadToEnd());
        }

        var pptxTemplate = Path.Combine(root, "tests", "fixtures", "m0018", "impress-origin.pptx");
        var outputPptx = Path.Combine(artifacts, "representative.pptx");
        var pptxDiagnostics = PresentationAuthoring.Build(pptxTemplate,
            [new PresentationSource(Path.Combine(artifacts, "review-slides.md"), markdown)], artifacts, outputPptx);
        Assert.DoesNotContain(pptxDiagnostics, diagnostic => diagnostic.IsError);
        using var pptx = OpenXmlPresentationDocument.Open(outputPptx, false);
        var slide = pptx.PresentationPart!.SlideParts.Single();
        var picture = Assert.Single(slide.Slide.Descendants<P.Picture>());
        Assert.Contains("Review graphic", picture.NonVisualPictureProperties!.NonVisualDrawingProperties!.Description!.Value, StringComparison.Ordinal);
        var pptxSvg = Assert.Single(slide.ImageParts, part => part.ContentType == "image/svg+xml");
        using var pptxStream = pptxSvg.GetStream();
        using var pptxReader = new StreamReader(pptxStream);
        Assert.Equal(svg.Svg, pptxReader.ReadToEnd());
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Yadg.slnx"))) return directory.FullName;
        throw new DirectoryNotFoundException("Repository root containing Yadg.sln was not found.");
    }

    private static void CreateDocxTemplate(string path)
    {
        using var document = WordprocessingDocument.Create(path, DocumentFormat.OpenXml.WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        var stylesPart = main.AddNewPart<StyleDefinitionsPart>();
        var styles = new DocumentFormat.OpenXml.Wordprocessing.Styles(
            new DocumentFormat.OpenXml.Wordprocessing.Style { Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph, StyleId = "BodyText" },
            new DocumentFormat.OpenXml.Wordprocessing.Style { Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph, StyleId = "Caption" },
            new DocumentFormat.OpenXml.Wordprocessing.Style { Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Table, StyleId = "TableGrid" });
        styles.Append(Enumerable.Range(1, 6).Select(index => new DocumentFormat.OpenXml.Wordprocessing.Style
        {
            Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph,
            StyleId = $"Heading{index}"
        }));
        stylesPart.Styles = styles;
        stylesPart.Styles.Save();
        main.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(new DocumentFormat.OpenXml.Wordprocessing.Body(
            new DocumentFormat.OpenXml.Wordprocessing.Paragraph(new DocumentFormat.OpenXml.Wordprocessing.Run(new DocumentFormat.OpenXml.Wordprocessing.Text("{{figure:review-graphic}}"))),
            new DocumentFormat.OpenXml.Wordprocessing.SectionProperties(new DocumentFormat.OpenXml.Wordprocessing.PageSize { Width = 12240, Height = 15840 })));
        main.Document.Save();
    }
}
