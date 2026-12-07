using DocumentFormat.OpenXml.Packaging;
using Yadg.Core;
using Yadg.Presentation;

namespace Yadg.IntegrationTests;

public sealed class M0019FocusedTests
{
    [Fact]
    public void Presentation_thematic_break_error_and_ignore_are_explicit_and_preserve_adjacent_content()
    {
        PresentationSource source = new PresentationSource("slides.md", "# Slide\n\nBefore.\n\n---\n\nAfter.");

        var strict = PresentationMarkdownParser.Parse(new[] { source }, thematicBreakPolicy: "error");

        Assert.Contains(strict.Diagnostics, diagnostic => diagnostic.Code == "YADG-PPT-MD-019" && diagnostic.IsError);

        var ignored = PresentationMarkdownParser.Parse(new[] { source }, thematicBreakPolicy: "ignore");

        Assert.DoesNotContain(ignored.Diagnostics, diagnostic => diagnostic.IsError);

        var paragraphs = Assert.IsType<PresentationRegion>(Assert.Single(Assert.Single(ignored.Slides).Regions)).Blocks
            .OfType<PresentationParagraph>().Select(
                paragraph => string.Concat(paragraph.Inlines.OfType<PresentationText>().Select(text => text.Value))
            ).ToArray();

        Assert.Equal(new[] { "Before.", "After." }, paragraphs);

        var recovered = PresentationMarkdownParser.Parse(new[] { source }, thematicBreakPolicy: "error", yolo: true);

        Assert.DoesNotContain(recovered.Diagnostics, diagnostic => diagnostic.IsError);

        Assert.Contains(
            recovered.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-YOLO-MD-001" && diagnostic.IsDegradation
        );
    }

    [Fact]
    public void Presentation_inline_parser_retains_composed_emphasis_strike_and_supported_links()
    {
        PresentationSource source = new PresentationSource(
            "slides.md",
            "# Slide\n\n**bold *italic* ~~removed~~ [link](https://example.test/path)**"
        );

        var parsed = PresentationMarkdownParser.Parse(new[] { source });

        Assert.DoesNotContain(parsed.Diagnostics, diagnostic => diagnostic.IsError);

        var paragraph = Assert.IsType<PresentationParagraph>(
            Assert.Single(Assert.Single(parsed.Slides).Regions).Blocks.Single()
        );

        var bold = Assert.IsType<PresentationEmphasis>(paragraph.Inlines.Single());

        Assert.True(bold.Strong);
        Assert.Contains(bold.Children, inline => inline is PresentationEmphasis { Italic: true });
        Assert.Contains(bold.Children, inline => inline is PresentationStrike);

        Assert.Contains(
            bold.Children,
            inline => inline is PresentationLink { Destination: "https://example.test/path" }
        );
    }

    [Fact]
    public void Presentation_inline_code_obeys_error_ignore_and_style_policies()
    {
        PresentationSource source = new PresentationSource("slides.md", "# Slide\n\nA `literal` span.");
        var strict = PresentationMarkdownParser.Parse(new[] { source }, inlineCodePolicy: "error");

        Assert.Contains(strict.Diagnostics, diagnostic => diagnostic.Code == "YADG-PPT-MD-020" && diagnostic.IsError);

        var ignored = PresentationMarkdownParser.Parse(new[] { source }, inlineCodePolicy: "ignore");

        Assert.DoesNotContain(ignored.Diagnostics, diagnostic => diagnostic.IsError);

        var ignoredParagraph = Assert.IsType<PresentationParagraph>(
            Assert.Single(Assert.Single(ignored.Slides).Regions).Blocks.Single()
        );

        Assert.Contains(ignoredParagraph.Inlines, inline => inline is PresentationText { Value: "literal" });

        var styled = PresentationMarkdownParser.Parse(new[] { source }, inlineCodePolicy: "style");

        var styledParagraph = Assert.IsType<PresentationParagraph>(
            Assert.Single(Assert.Single(styled.Slides).Regions).Blocks.Single()
        );

        Assert.Contains(styledParagraph.Inlines, inline => inline is PresentationCode { Value: "literal" });
    }

    [Fact]
    public void Source_value_substitution_is_literal_nonrecursive_and_missing_values_follow_mode()
    {
        List<Diagnostic> diagnostics = new List<Diagnostic>();

        Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["name"] = "{{value:missing}}"
        };

        var strict = ValueSubstitution.Resolve(
            "Hello {{value:name}} and {{value:missing}}",
            values,
            "source.md",
            false,
            diagnostics
        );

        Assert.Equal("Hello {{value:missing}} and {{value:missing}}", strict);
        Assert.Single(diagnostics, diagnostic => diagnostic.Code == "YADG-VALUE-004" && diagnostic.IsError);

        diagnostics.Clear();

        var yolo = ValueSubstitution.Resolve("{{value:missing}}", values, "source.md", true, diagnostics);

        Assert.Equal("{{value:missing}}", yolo);
        Assert.Single(diagnostics, diagnostic => diagnostic.Code == "YADG-YOLO-VALUE-001" && diagnostic.IsDegradation);

        diagnostics.Clear();
        ValueSubstitution.Resolve("{{value:bad id}}", values, "source.md", true, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == "YADG-VALUE-003" && diagnostic.IsError);
    }

    [Fact]
    public void Source_values_substitute_figure_captions_without_changing_figure_or_reference_identity()
    {
        const string forgeSource = "flowchart LR\n  A[\"{{value:caption}}\"] --> B";
        var markdown = "# Figures {#figures}\n\n![System {{value:caption}}](images/system.png){#system-figure}\n\nFigure [@system-figure].\n\n| Name | Value |\n|---|---|\n| A | B |\n{#system-table caption=\"Table {{value:caption}}\"}\n\n```diagramforge {#generated-figure caption=\"Generated {{value:caption}}\"}\n" + forgeSource + "\n```";
        var parsed = MarkdownDocumentParser.Parse(markdown, "source.md");

        Assert.DoesNotContain(parsed.Diagnostics, diagnostic => diagnostic.IsError);

        List<Diagnostic> diagnostics = new List<Diagnostic>();

        Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["caption"] = "Q4 {{value:later}}"
        };

        var document = ValueSubstitution.ApplyToDocument(parsed.Document!, values, false, diagnostics, "source.md");

        var fileFigure = Assert.IsType<YadgFigure>(document.FindFigure("system-figure"));

        Assert.Equal("System Q4 {{value:later}}", fileFigure.AltText);
        Assert.Equal("system-figure", fileFigure.Id);
        Assert.Equal("images/system.png", fileFigure.AssetPath);

        Assert.Same(
            fileFigure,
            Assert.IsType<YadgFigure>(document.Blocks.Single(block => block is YadgFigure { Id: "system-figure" }))
        );

        Assert.Equal("Table Q4 {{value:later}}", Assert.IsType<YadgTable>(document.FindTable("system-table")).Caption);

        Assert.Contains(
            document.Blocks.OfType<YadgParagraph>().SelectMany(paragraph => paragraph.Inlines),
            inline => inline is YadgReference { Id: "system-figure" }
        );

        var generatedFigure = Assert.IsType<YadgFigure>(document.FindFigure("generated-figure"));

        Assert.Equal("Generated Q4 {{value:later}}", generatedFigure.AltText);
        Assert.Equal(forgeSource, generatedFigure.GeneratedSource);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void Source_figure_caption_missing_values_are_fatal_or_visible_yolo_degradations()
    {
        var parsed = MarkdownDocumentParser.Parse("![Missing {{value:unknown}}](figure.png){#figure-id}", "figures.md");

        Assert.DoesNotContain(parsed.Diagnostics, diagnostic => diagnostic.IsError);

        List<Diagnostic> strictDiagnostics = new List<Diagnostic>();

        var strict = ValueSubstitution.ApplyToDocument(
            parsed.Document!,
            new Dictionary<string, string>(),
            false,
            strictDiagnostics,
            "figures.md"
        );

        Assert.Equal("Missing {{value:unknown}}", Assert.IsType<YadgFigure>(strict.FindFigure("figure-id")).AltText);

        Assert.Single(
            strictDiagnostics,
            diagnostic => diagnostic.Code == "YADG-VALUE-004"
                && diagnostic.IsError
                && diagnostic.Location!.Contains("figure caption", StringComparison.Ordinal)
        );

        List<Diagnostic> yoloDiagnostics = new List<Diagnostic>();

        var yolo = ValueSubstitution.ApplyToDocument(
            parsed.Document!,
            new Dictionary<string, string>(),
            true,
            yoloDiagnostics,
            "figures.md"
        );

        Assert.Equal("Missing {{value:unknown}}", Assert.IsType<YadgFigure>(yolo.FindFigure("figure-id")).AltText);

        Assert.Single(
            yoloDiagnostics,
            diagnostic => diagnostic.Code == "YADG-YOLO-VALUE-001"
                && diagnostic.IsDegradation
                && !diagnostic.IsError
        );
    }

    [Fact]
    public void Presentation_diagramforge_image_regions_require_stable_deck_unique_ids()
    {
        PresentationSource source = new PresentationSource(
            "slides.md",
            "# Diagram {#image}\n\n```diagramforge {#architecture caption=\"Architecture\"}\nflowchart LR\n  A --> B\n```"
        );

        var parsed = PresentationMarkdownParser.Parse(new[] { source });

        Assert.DoesNotContain(parsed.Diagnostics, diagnostic => diagnostic.IsError);

        var block = Assert.IsType<PresentationDiagramForgeSource>(
            Assert.Single(Assert.Single(parsed.Slides).Regions).Blocks.Single()
        );

        Assert.Equal("architecture", block.Id);
        Assert.Equal("Architecture", block.Caption);
        Assert.Contains("A --> B", block.Source, StringComparison.Ordinal);

        var duplicated = PresentationMarkdownParser.Parse(
            new[]
            {
                source,
                new("second.md", "# Another {#image}\n\n```diagramforge {#architecture}\ngraph TD\n  X --> Y\n```")
            }
        );

        Assert.Contains(
            duplicated.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-PPT-DIAGRAM-003" && diagnostic.IsError
        );
    }

    [Fact]
    public void Direct_config_accepts_only_the_shared_authoring_schema()
    {
        using TemporaryDirectory directory = new TemporaryDirectory();
        var valid = Path.Combine(directory.Path, "authoring.yaml");

        File.WriteAllText(
            valid,
            "yadg:\n  version: 1\nmarkdown:\n  thematicBreak: ignore\n  codeInline: style\nvalues:\n  greeting: \"hello\"\nreferences:\n  figures: number\n"
        );

        List<Diagnostic> diagnostics = new List<Diagnostic>();
        var parsed = WorkspaceValuesParser.ParseDirectConfig(valid, diagnostics);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.IsError);
        Assert.Equal("ignore", parsed.ThematicBreakPolicy);
        Assert.Equal("hello", parsed.Values["greeting"]);

        var forbidden = Path.Combine(directory.Path, "forbidden.yaml");

        File.WriteAllText(forbidden, "yadg:\n  version: 1\npresentations:\n  - id: deck\n");
        diagnostics.Clear();
        WorkspaceValuesParser.ParseDirectConfig(forbidden, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == "YADG-CONFIG-004" && diagnostic.IsError);
    }

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null && !File.Exists(Path.Combine(current.FullName, "Yadg.slnx")))
            current = current.Parent;

        return current?.FullName ?? throw new InvalidOperationException("Cannot locate repository root.");
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yadg-m0019-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path
        {
            get;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, true);
            }
            catch
            {
            }
        }
    }
}
