using System.Diagnostics;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;
using Yadg.Presentation;

namespace Yadg.IntegrationTests;

/// <summary>M0015 A1 focused coverage: native chained flowchart edges are rejected explicitly and separate edges keep rendering their semantic labels.</summary>
public sealed class M0015A1FocusedTests
{
    private const string Chained = "flowchart LR\n  A[Plan] --> B[Build] --> C[Release]";
    private const string ChainedGraph = "graph LR\n  A[Plan] --> B[Build] --> C[Release]";
    private const string Separate = "flowchart LR\n  A[Plan] --> B[Build]\n  B --> C[Release]";

    [Theory]
    [InlineData(Chained)]
    [InlineData(ChainedGraph)]
    public void Adapter_rejects_chained_edges_with_figure_location_and_one_edge_per_line_guidance(string source)
    {
        var result = DiagramForgeAdapter.Render(source, null, "content.md:3:1", "chain");

        Assert.Null(result.Svg);

        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == DiagramForgeAdapter.RenderFailureCode);

        Assert.True(diagnostic.IsError);
        Assert.Equal("content.md:3:1", diagnostic.Location);
        Assert.Contains("'chain'", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("one edge per line", diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Separate)]
    [InlineData("graph LR\n  A[Plan] --> B[Build]\n  B --> C[Release]")]
    public void Adapter_renders_separate_edges_with_all_semantic_labels(string source)
    {
        var result = DiagramForgeAdapter.Render(source, null, "content.md:3:1", "separate");

        Assert.DoesNotContain(result.Diagnostics, d => d.IsError);
        Assert.NotNull(result.Svg);

        foreach (var label in new[] { "Plan", "Build", "Release" })
        {
            Assert.Contains(label, result.Svg, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Docx_build_rejects_chained_edges_in_strict_and_yolo_and_preserves_previous_output()
    {
        using Workspace workspace = new();
        var content = Path.Combine(workspace.Root, "content.md");

        File.WriteAllText(content, Section(Separate));

        var output = Path.Combine(workspace.Root, "YadgPreWords", "report.docx");

        Assert.Equal(0, Run(workspace.Root, "build", "--workspace", workspace.Root).ExitCode);

        var before = File.ReadAllBytes(output);

        File.WriteAllText(content, Section(Chained));

        var strict = Run(workspace.Root, "build", "--workspace", workspace.Root);
        var yolo = Run(workspace.Root, "build", "--yolo", "--workspace", workspace.Root);

        Assert.Equal(2, strict.ExitCode);
        Assert.Equal(2, yolo.ExitCode);
        Assert.Contains("YADG-DIAGRAMFORGE-003", strict.Output, StringComparison.Ordinal);
        Assert.Contains("content.md", strict.Output, StringComparison.Ordinal);
        Assert.Contains("'chain'", strict.Output, StringComparison.Ordinal);
        Assert.Contains("one edge per line", yolo.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("YADG-YOLO-", yolo.Output, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(output));
    }

    [Fact]
    public void Docx_build_with_separate_edges_embeds_svg_with_all_semantic_labels()
    {
        using Workspace workspace = new();

        File.WriteAllText(Path.Combine(workspace.Root, "content.md"), Section(Separate));

        var build = Run(workspace.Root, "build", "--workspace", workspace.Root);

        Assert.Equal(0, build.ExitCode);

        using var document = WordprocessingDocument.Open(
            Path.Combine(workspace.Root, "YadgPreWords", "report.docx"),
            false
        );

        var svg = document.MainDocumentPart!.ImageParts.Where(part => part.ContentType == "image/svg+xml").ToArray();

        Assert.Single(svg);

        using StreamReader reader = new(svg[0].GetStream());
        var text = reader.ReadToEnd();

        foreach (var label in new[] { "Plan", "Build", "Release" })
        {
            Assert.Contains(label, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Presentation_rejects_chained_edges_in_strict_and_yolo_without_output()
    {
        using DeckTemplate template = new();

        PresentationSource source = new(
            "slides.md",
            "# Flow {#text-image}\n\n## Notes {#text}\n\nChained follows.\n\n## Picture {#image}\n\n```diagramforge {#chain}\n" + Chained + "\n```"
        );

        var output = Path.Combine(template.Root, "chained.pptx");

        var strict = PresentationAuthoring.Build(template.Path, new[] { source }, template.Root, output, yolo: false);
        var yolo = PresentationAuthoring.Build(template.Path, new[] { source }, template.Root, output, yolo: true);

        foreach (var diagnostics in new[] { strict, yolo })
        {
            var error = Assert.Single(diagnostics, d => d.Code == DiagramForgeAdapter.RenderFailureCode && d.IsError);

            Assert.Contains("one edge per line", error.Message, StringComparison.Ordinal);
            Assert.Contains("slides.md", error.Location ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain(diagnostics, d => d.Code.StartsWith("YADG-YOLO-", StringComparison.Ordinal));
        }

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Presentation_renders_separate_edges_with_all_semantic_labels()
    {
        using DeckTemplate template = new();

        PresentationSource source = new(
            "slides.md",
            "# Flow {#text-image}\n\n## Notes {#text}\n\nSeparate follows.\n\n## Picture {#image}\n\n```diagramforge {#flow}\n" + Separate + "\n```"
        );

        var output = Path.Combine(template.Root, "separate.pptx");

        var diagnostics = PresentationAuthoring.Build(
            template.Path,
            new[] { source },
            template.Root,
            output,
            yolo: false
        );

        Assert.DoesNotContain(diagnostics, d => d.IsError);

        using var deck = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(output, false);

        var svgPart = Assert.Single(
            deck.PresentationPart!.SlideParts.Single().ImageParts,
            part => part.ContentType == "image/svg+xml"
        );

        using StreamReader reader = new(svgPart.GetStream());
        var text = reader.ReadToEnd();

        foreach (var label in new[] { "Plan", "Build", "Release" })
        {
            Assert.Contains(label, text, StringComparison.Ordinal);
        }
    }

    private static string Section(string diagramforge) =>
        "# Architecture {#architecture}\n\nIntro paragraph.\n\n```diagramforge {#chain}\n" + diagramforge + "\n```\n";

    private static void CreateDocxTemplate(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        var stylesPart = main.AddNewPart<StyleDefinitionsPart>();

        Styles styles = new(
            new Style { Type = StyleValues.Paragraph, StyleId = "BodyText" },
            new Style { Type = StyleValues.Paragraph, StyleId = "Caption" },
            new Style { Type = StyleValues.Table, StyleId = "TableGrid" }
        );

        styles.Append(
            Enumerable.Range(1, 6).Select(i => new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{i}" })
        );

        stylesPart.Styles = styles;
        stylesPart.Styles.Save();

        main.Document = new Document(
            new Body(
                new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
                    new Run(new Text("Prepared template"))
                ),
                new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "BodyText" }),
                    new Run(new Text("{{content:architecture}}"))
                ),
                new SectionProperties(
                    new PageSize { Width = 12240, Height = 15840 },
                    new PageMargin { Top = 1440, Bottom = 1440, Left = 1440, Right = 1440 }
                )
            )
        );

        main.Document.Save();
    }

    private static CliResult Run(string workingDirectory, params string[] args)
    {
        // A child process keeps console redirection out of the shared test host.
        ProcessStartInfo info = new(Path.Combine(AppContext.BaseDirectory, "yadg.exe"))
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        foreach (var argument in args)
        {
            info.ArgumentList.Add(argument);
        }

        var (exitCode, output, error) = BoundedProcess.Run(info);
        return new(exitCode, output + error);
    }

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null && !File.Exists(Path.Combine(current.FullName, "Yadg.slnx")))
        {
            current = current.Parent;
        }

        return current?.FullName ?? throw new InvalidOperationException("Cannot locate repository root.");
    }

    private sealed record CliResult(int ExitCode, string Output);

    private sealed class Workspace : IDisposable
    {
        public Workspace()
        {
            Root = Path.Combine(Path.GetTempPath(), "yadg-m0015a1-ws-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);

            File.WriteAllText(
                Path.Combine(Root, "YADG.md"),
                "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"report\",\"template\":\"YadgTemplates/report.docx\",\"sources\":[\"content.md\"],\"output\":\"report.docx\"}]}}\n---\n"
            );

            CreateDocxTemplate(Path.Combine(Root, "YadgTemplates", "report.docx"));
        }

        public string Root
        {
            get;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, true);
            }
            catch
            {
            }
        }
    }

    private sealed class DeckTemplate : IDisposable
    {
        public DeckTemplate()
        {
            Root = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "yadg-m0015a1-ppt-" + Guid.NewGuid().ToString("N")
            );

            Directory.CreateDirectory(Root);
            Path = System.IO.Path.Combine(Root, "template.pptx");

            File.Copy(
                System.IO.Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "impress-origin.pptx"),
                Path
            );
        }

        public string Root
        {
            get;
        }

        public string Path
        {
            get;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, true);
            }
            catch
            {
            }
        }
    }
}
