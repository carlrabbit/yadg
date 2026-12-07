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

        Assert.True(
            result.Diagnostics.Any(
                diagnostic => diagnostic.IsError
                    && diagnostic.Message.Contains("excess authored cells", StringComparison.Ordinal)
            ),
            string.Join(Environment.NewLine, result.Diagnostics)
        );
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
    public void RootRejectsAutomaticWidthAndConnectionRejectsUnknownEndpoint()
    {
        const string autoRoot = "version: 1\n::: stack {width=auto}\n:::\n";
        var rootResult = GraphicsRenderer.Render(autoRoot, "bad-root");

        Assert.False(rootResult.IsValid);

        Assert.Contains(
            rootResult.Diagnostics,
            diagnostic => diagnostic.IsError && diagnostic.Message.Contains("Root width", StringComparison.Ordinal)
        );

        const string badEndpoint = """
version: 1
::: stack
:::
connect missing.right -> other.left
""";

        var endpointResult = GraphicsRenderer.Render(badEndpoint, "bad-edge");

        Assert.False(endpointResult.IsValid);

        Assert.Contains(
            endpointResult.Diagnostics,
            diagnostic => diagnostic.IsError
                && diagnostic.Message.Contains("unknown endpoint", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void TableKeyAnchorResolvesExactDisplayedRowText()
    {
        const string body = """
version: 1
::: stack {width=360 gap=12}
  ::: table {#records}
    | Key | Value |
    | --- | --- |
    | **K1** | 1,200 |
    | K2 | 900 |
  :::
  ::: card {#target}
    Target
  :::
:::
anchor records.k1 {key-column=1 key="K1" side=right}
connect records.k1 -> target.left {route=straight}
""";

        var result = GraphicsRenderer.Render(body, "table-key");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var document = XDocument.Parse(result.Svg!);

        var edge = document.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.Contains("M ", (string)edge.Attribute("d")!);
    }

    [Fact]
    public void SmallBarRatiosUseNormalizedFallbackInsteadOfSaturation()
    {
        const string body = """
version: 1
::: stack {width=240}
  ::: bar {value=0.000000000002 max=0.000000000001}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "tiny-ratio");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-005");
        Assert.Contains("0.000000000002 / 0.000000000001", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomThemePatchesPaletteDefaultsAndNamedStyleWithinItsDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-graphics-theme-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            File.WriteAllText(
                Path.Combine(directory, "theme.json"),
                """
{
  "version": 1,
  "base": "dark",
  "palette": { "accent": "#008877" },
  "typography": { "fontSize": 18, "headingScale": [2, 1.3, 1.1] },
  "defaults": { "card": { "padding": 20 } },
  "styles": { "source": { "card": { "fill": "$subtle", "stroke": "$accent" } } },
  "routing": { "stubLength": 10 }
}
"""
            );

            const string body = """
version: 1
::: stack {width=280}
  ::: card {style=source}
    ## Source
  :::
:::
""";

            var result = GraphicsRenderer.Render(body, "custom-theme", theme: "theme.json", themeDirectory: directory);

            Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
            Assert.Contains("fill=\"#243649\"", result.Svg, StringComparison.Ordinal);
            Assert.Contains("stroke=\"#008877\"", result.Svg, StringComparison.Ordinal);
            Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.IsError);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void GridFixedSingletonExpandsAndFrKeepsIntrinsicMinimum()
    {
        const string body = """
version: 1
::: grid {width=150 columns="80 1fr" gap=10}
  ::: spacer {width=100 height=10}
  :::
  ::: spacer {width=60 height=10}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "track-allocation");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(170, result.Dimensions!.Width, precision: 6);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-001");
    }

    [Fact]
    public void GrowSpacersSplitFixedStackSurplusByAuthoredWeights()
    {
        const string body = """
version: 1
::: stack {width=200 height=100 gap=0}
  ::: spacer {#short grow=1}
  :::
  ::: spacer {#long grow=3}
  :::
  ::: spacer {#target height=20}
  :::
:::
connect short.bottom -> target.top {route=straight end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "grow-allocation");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(100, result.Dimensions!.Height, precision: 6);

        var svg = XDocument.Parse(result.Svg!);

        var edge = svg.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.StartsWith("M 100 20", (string)edge.Attribute("d")!, StringComparison.Ordinal);
    }

    [Fact]
    public void AlignedPortsUseDirectRouteAndKeepEndpointGeometryStable()
    {
        const string body = """
version: 1
::: stack {width=260 gap=8}
  ::: card {#a width=100}
    A
  :::
  ::: card {#b width=100}
    B
  :::
:::
connect a.bottom -> b.top
""";

        const string withoutEdge = """
version: 1
::: stack {width=260 gap=8}
  ::: card {#a width=100}
    A
  :::
  ::: card {#b width=100}
    B
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "aligned");
        var baseline = GraphicsRenderer.Render(withoutEdge, "aligned");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(baseline.Dimensions, result.Dimensions);

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.Equal(1, ((string)path.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void WaypointsPortsLabelsAndMarkerKindsRemainVisible()
    {
        const string body = """
version: 1
::: row {width=400 gap=24}
  ::: card {#a width=140}
    Source
  :::
  ::: card {#b width=140}
    Target
  :::
:::
anchor a.output {side=right offset=30% mark=dot label="out"}
waypoint bend {x=a.right y=b.left dy=35}
connect a.output -> b.left {via=bend start-marker=circle end-marker=open-diamond label="route" label-side=right label-offset=8}
""";

        var result = GraphicsRenderer.Render(body, "route-features");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var svg = XDocument.Parse(result.Svg!);

        var edge = svg.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.Contains(
            "route",
            svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)
        );

        Assert.Contains(
            "out",
            svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)
        );

        Assert.Contains(
            "Z",
            string.Join(
                ' ',
                svg.Descendants().Where(element => element.Name.LocalName == "path").Select(
                    element => (string?)element.Attribute("d")
                )
            )
        );

        Assert.Contains("circle", svg.Descendants().Select(element => element.Name.LocalName));
        Assert.True(((string)edge.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length >= 3);
    }

    [Fact]
    public void ListMarkersHaveASeparateColumnAndWrappedLinesKeepTextOrigin()
    {
        const string body = """
version: 1
::: stack {width=150}
  ::: text {width=120}
    - Preserve this long wrapped list item in a stable marker column.
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "list-layout");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var text = XDocument.Parse(result.Svg!).Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        var marker = Assert.Single(text, element => element.Value.Trim() == "•");

        var content = text.Where(element => element.Value.Trim() is not ("•" or "")).OrderBy(
            element => double.Parse((string)element.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture)
        ).ToArray();

        Assert.True(content.Length > 1, "The narrow text wrapper should wrap the list item.");

        var markerX = double.Parse((string)marker.Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture);

        var contentXs = content.Select(
            element => double.Parse((string)element.Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture)
        ).Distinct().ToArray();

        Assert.Single(contentXs);
        Assert.True(contentXs[0] > markerX);
    }

    [Fact]
    public void NondegenerateAuthoredSelfLoopKeepsItsWaypointsWithoutRecoveryLoop()
    {
        const string body = """
version: 1
::: stack {width=220}
  ::: card {#node width=120}
    Node
  :::
:::
waypoint out {x=node.top dx=20 y=node.top}
waypoint back {x=node.top y=node.top dy=20}
connect node.top -> node.top {route=straight via="out back" end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "self-loop");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.DoesNotContain(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("square loop", StringComparison.Ordinal)
        );

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.True(((string)path.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length >= 3);
    }

    [Fact]
    public void CollinearOverlapBetweenDistinctConnectionsIsWarned()
    {
        const string body = """
version: 1
::: row {width=320 gap=20}
  ::: card {#source width=80}
    Source
  :::
  ::: card {#target width=80}
    Target
  :::
:::
connect source.right -> target.left {route=straight end-marker=none}
connect source.right -> target.left {route=straight end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "overlapping-edges");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("overlaps connection", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void DistinctEndpointsAtTheSameCoordinatesRemainDistinctAndWarn()
    {
        const string body = """
version: 1
::: stack
  ::: card {#base width=100}
    Base
  :::
:::
junction first {x=base.right y=base.right}
junction second {x=base.right y=base.right}
waypoint horizontal {x=base.right dx=20 y=base.right}
waypoint vertical {x=base.right dx=20 y=base.right dy=20}
connect first -> second {route=straight via="horizontal vertical" end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "coincident-identities");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("distinct endpoint identities", StringComparison.Ordinal)
        );

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.True(((string)path.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length >= 4);
    }

    [Fact]
    public void GraphicsPreviewSelectsFenceAndPreservesPreviousOutputOnFatalInput()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-graphics-preview-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            var source = Path.Combine(directory, "source.md");
            var output = Path.Combine(directory, "preview.svg");

            File.WriteAllText(
                source,
                """
```graphic {#selected}
version: 1
::: stack {width=180}
  Selected content
:::
```

```graphic {#unselected}
this intentionally is not a valid graphics body
```
"""
            );

            var success = RunPreviewCli(directory, "--source", source, "--id", "selected", "--output", output);

            Assert.Equal(0, success.ExitCode);
            Assert.Contains("selected", success.StandardOutput, StringComparison.Ordinal);
            Assert.Empty(success.StandardError);
            Assert.Contains("Selected content", File.ReadAllText(output), StringComparison.Ordinal);

            File.WriteAllText(output, "previous output bytes");

            File.WriteAllText(source, """
```graphic {#broken}
version: 1
::: stack
```
""");

            var failure = RunPreviewCli(directory, "--source", source, "--id", "broken", "--output", output);

            Assert.Equal(2, failure.ExitCode);
            Assert.Contains("error", failure.StandardError, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(failure.StandardOutput);
            Assert.Equal("previous output bytes", File.ReadAllText(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void GraphicsPreviewCannotOverwriteItsResolvedCustomTheme()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-graphics-preview-theme-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            var source = Path.Combine(directory, "source.md");
            var theme = Path.Combine(directory, "theme.svg");
            var config = Path.Combine(directory, "authoring.yml");

            File.WriteAllText(source, """
```graphic {#selected}
version: 1
::: stack
:::
```
""");

            const string themeBytes = "{ \"version\": 1 }";

            File.WriteAllText(theme, themeBytes);
            File.WriteAllText(config, "yadg:\n  version: 1\ngraphics:\n  theme: theme.svg\n");

            var result = RunPreviewCli(
                directory,
                "--source",
                source,
                "--id",
                "selected",
                "--config",
                config,
                "--output",
                theme
            );

            Assert.Equal(2, result.ExitCode);
            Assert.Contains("must not overwrite", result.StandardError, StringComparison.Ordinal);
            Assert.Equal(themeBytes, File.ReadAllText(theme));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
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

        Assert.Equal(
            body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'),
            parsed.Document!.FindFigure("review-graphic")?.GeneratedSource
        );

        List<Diagnostic> dispatchDiagnostics = new();

        var resolvedDocument = DiagramForgeAdapter.RenderFigures(
            parsed.Document!,
            null,
            dispatchDiagnostics,
            GraphicTheme.BuiltIn("light")
        );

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
            using StreamReader reader = new(stream);

            Assert.Equal(svg.Svg, reader.ReadToEnd());
        }

        var pptxTemplate = Path.Combine(root, "tests", "fixtures", "m0018", "impress-origin.pptx");
        var outputPptx = Path.Combine(artifacts, "representative.pptx");

        var pptxDiagnostics = PresentationAuthoring.Build(
            pptxTemplate,
            [new PresentationSource(Path.Combine(artifacts, "review-slides.md"), markdown)],
            artifacts,
            outputPptx
        );

        Assert.DoesNotContain(pptxDiagnostics, diagnostic => diagnostic.IsError);

        using var pptx = OpenXmlPresentationDocument.Open(outputPptx, false);
        var slide = pptx.PresentationPart!.SlideParts.Single();
        var picture = Assert.Single(slide.Slide.Descendants<P.Picture>());

        Assert.Contains(
            "Review graphic",
            picture.NonVisualPictureProperties!.NonVisualDrawingProperties!.Description!.Value,
            StringComparison.Ordinal
        );

        var pptxSvg = Assert.Single(slide.ImageParts, part => part.ContentType == "image/svg+xml");
        using var pptxStream = pptxSvg.GetStream();
        using StreamReader pptxReader = new(pptxStream);

        Assert.Equal(svg.Svg, pptxReader.ReadToEnd());
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Yadg.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Repository root containing Yadg.sln was not found.");
    }

    private static (int ExitCode, string StandardOutput, string StandardError) RunPreviewCli(
        string workingDirectory,
        params string[] arguments
    )
    {
        System.Diagnostics.ProcessStartInfo startInfo = new("dotnet")
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        startInfo.ArgumentList.Add(typeof(Yadg.Cli.Program).Assembly.Location);
        startInfo.ArgumentList.Add("graphics");
        startInfo.ArgumentList.Add("preview");

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = System.Diagnostics.Process.Start(startInfo)!;
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();

        process.WaitForExit();

        return (process.ExitCode, standardOutput.Result, standardError.Result);
    }

    private static void CreateDocxTemplate(string path)
    {
        using var document = WordprocessingDocument.Create(
            path,
            DocumentFormat.OpenXml.WordprocessingDocumentType.Document
        );

        var main = document.AddMainDocumentPart();
        var stylesPart = main.AddNewPart<StyleDefinitionsPart>();

        DocumentFormat.OpenXml.Wordprocessing.Styles styles = new(
            new DocumentFormat.OpenXml.Wordprocessing.Style
            {
                Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph,
                StyleId = "BodyText"
            },
            new DocumentFormat.OpenXml.Wordprocessing.Style
            {
                Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph,
                StyleId = "Caption"
            },
            new DocumentFormat.OpenXml.Wordprocessing.Style
            {
                Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Table,
                StyleId = "TableGrid"
            }
        );

        styles.Append(
            Enumerable.Range(1, 6).Select(
                index => new DocumentFormat.OpenXml.Wordprocessing.Style
                {
                    Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph,
                    StyleId = $"Heading{index}"
                }
            )
        );

        stylesPart.Styles = styles;
        stylesPart.Styles.Save();

        main.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(
            new DocumentFormat.OpenXml.Wordprocessing.Body(
                new DocumentFormat.OpenXml.Wordprocessing.Paragraph(
                    new DocumentFormat.OpenXml.Wordprocessing.Run(
                        new DocumentFormat.OpenXml.Wordprocessing.Text("{{figure:review-graphic}}")
                    )
                ),
                new DocumentFormat.OpenXml.Wordprocessing.SectionProperties(
                    new DocumentFormat.OpenXml.Wordprocessing.PageSize { Width = 12240, Height = 15840 }
                )
            )
        );

        main.Document.Save();
    }
}
