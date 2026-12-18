using System.Diagnostics;
using System.Text;
using DiagramForge.Models;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;
using Yadg.Presentation;
using OpenXmlPresentationDocument = DocumentFormat.OpenXml.Packaging.PresentationDocument;
using P = DocumentFormat.OpenXml.Presentation;

namespace Yadg.IntegrationTests;

/// <summary>M0021 focused coverage: embedded DiagramForge rendering, validation, configuration, Mermaid retirement and Office embedding.</summary>
public sealed class M0021FocusedTests
{
    private const string Semantic = "flowchart LR\n  A[Plan] --> B[Build]\n  B --> C{Review}\n  C -->|approve| D[Release]";
    private const string Sequence = "sequenceDiagram\n  participant Author\n  participant Reviewer\n  Author->>Reviewer: Submit\n  Reviewer-->>Author: Approve";
    private const string Conceptual = "diagram: pillars\npillars:\n  - title: Process\n    segments:\n      - Intake\n      - Delivery [icon:builtin:database]\n  - title: Review\n    segments:\n      - Check";
    private const string Wireframe = "wireframe: Settings Dialog\n::: HEADER :::\n  # Preferences\n--- END ---\n[ text: Display name ]\n[ IMG: Logo ]\n[v] Theme {Light, Dark, System}\n[x] Send notifications\n[ Save ](#save)\n[ Cancel ]";

    [Theory]
    [InlineData(nameof(Semantic))]
    [InlineData(nameof(Sequence))]
    [InlineData(nameof(Conceptual))]
    [InlineData(nameof(Wireframe))]
    public void Adapter_renders_each_native_family_to_passive_validated_svg(string family)
    {
        var source = family switch
        {
            nameof(Semantic) => Semantic,
            nameof(Sequence) => Sequence,
            nameof(Conceptual) => Conceptual,
            _ => Wireframe
        };

        var rendered = DiagramForgeAdapter.Render(source, null, "figures.md:1:1", family);

        Assert.DoesNotContain(rendered.Diagnostics, d => d.IsError);
        Assert.NotNull(rendered.Svg);

        var validation = DiagramForgeSvgValidator.Validate(rendered.Svg!);

        Assert.True(validation.IsValid, validation.Error);
        Assert.True(validation.Dimensions!.Width > 0 && validation.Dimensions.Height > 0);
    }

    [Fact]
    public void Adapter_output_matches_direct_library_render_and_is_deterministic()
    {
        var direct = new DiagramForge.DiagramRenderer().Render(Semantic, null);
        var first = DiagramForgeAdapter.Render(Semantic, null, "figures.md", "flow").Svg;
        var second = DiagramForgeAdapter.Render(Semantic, null, "figures.md", "flow").Svg;

        Assert.Equal(direct, first);
        Assert.Equal(first, second);
        Assert.Contains(">Build<", first, StringComparison.Ordinal);
    }

    [Fact]
    public void Adapter_applies_configured_theme_and_native_source_frontmatter_wins()
    {
        var configured = Theme.Default;

        configured.NodeFillColor = "#123456";
        configured.NodePalette = null;

        var themeJson = configured.ToJson();
        var defaultThemed = DiagramForgeAdapter.Render(Semantic, themeJson, "figures.md", "flow").Svg!;

        Assert.Contains("#123456", defaultThemed, StringComparison.OrdinalIgnoreCase);

        var forest = Theme.GetByName("forest")!;

        var overridden = DiagramForgeAdapter.Render(
            "---\ntheme: forest\n---\n" + Semantic,
            themeJson,
            "figures.md",
            "flow"
        ).Svg!;

        Assert.DoesNotContain("#123456", overridden, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(forest.NodeFillColor, overridden, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Adapter_keeps_warnings_contextual_and_non_fatal()
    {
        var rendered = DiagramForgeAdapter.Render(
            "flowchart LR\n  A[icon:heroicons:server-stack Server] --> B",
            null,
            "figures.md:3:1",
            "icons"
        );

        Assert.NotNull(rendered.Svg);

        var warning = Assert.Single(rendered.Diagnostics, d => d.Code == DiagramForgeAdapter.WarningCode);

        Assert.False(warning.IsError);
        Assert.Contains("icons", warning.Message, StringComparison.Ordinal);
        Assert.Equal("figures.md:3:1", warning.Location);
    }

    [Fact]
    public void Adapter_rejects_unparseable_source_with_contextual_fatal_diagnostic()
    {
        var rendered = DiagramForgeAdapter.Render(
            "this is not native DiagramForge source",
            null,
            "figures.md:4:1",
            "broken"
        );

        Assert.Null(rendered.Svg);

        var error = Assert.Single(rendered.Diagnostics, d => d.IsError);

        Assert.Equal(DiagramForgeAdapter.RenderFailureCode, error.Code);
        Assert.Contains("broken", error.Message, StringComparison.Ordinal);
        Assert.Equal("figures.md:4:1", error.Location);
    }

    [Fact]
    public void Validator_accepts_legitimate_local_defs_markers_gradients_and_fragments()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="120" height="60" viewBox="0 0 120 60">
              <defs>
                <linearGradient id="g"><stop offset="0" stop-color="#fff"/><stop offset="1" stop-color="#000"/></linearGradient>
                <marker id="arrow" markerWidth="4" markerHeight="4"><path d="M0,0 L4,2 L0,4 z"/></marker>
              </defs>
              <rect width="50" height="20" fill="url(#g)"/>
              <line x1="0" y1="30" x2="50" y2="30" stroke="#000" marker-end="url(#arrow)"/>
              <a href="#g"><text x="2" y="50">Link</text></a>
            </svg>
            """;

        var result = DiagramForgeSvgValidator.Validate(svg);

        Assert.True(result.IsValid, result.Error);
        Assert.Equal(120, result.Dimensions!.Width);
        Assert.Equal(60, result.Dimensions.Height);
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\" viewBox=\"0 0 10 10\"><script>alert(1)</script></svg>", "script")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\" viewBox=\"0 0 10 10\"><rect onload=\"x()\" width=\"1\" height=\"1\"/></svg>", "event handler")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\" viewBox=\"0 0 10 10\"><foreignObject><div/></foreignObject></svg>", "foreignObject")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\" viewBox=\"0 0 10 10\"><image href=\"https://example.invalid/x.png\" width=\"1\" height=\"1\"/></svg>", "non-local")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\" viewBox=\"0 0 10 10\"><rect fill=\"url(https://example.invalid/g.svg#g)\" width=\"1\" height=\"1\"/></svg>", "external")]
    [InlineData("<!DOCTYPE svg [<!ENTITY x SYSTEM \"file:///secret\">]><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\" viewBox=\"0 0 10 10\">&x;</svg>", "not well-formed passive XML")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"0\" height=\"10\" viewBox=\"0 0 10 10\"/>", "intrinsic")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100%\" height=\"10\" viewBox=\"0 0 10 10\"/>", "intrinsic")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"/>", "intrinsic")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\" viewBox=\"0 0 -1 10\"/>", "intrinsic")]
    public void Validator_rejects_unsafe_or_invalid_generated_svg(string svg, string reason)
    {
        var result = DiagramForgeSvgValidator.Validate(svg);

        Assert.False(result.IsValid);
        Assert.Contains(reason, result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Theme_configuration_is_validated_eagerly_and_resolved_under_the_config_directory()
    {
        using TemporaryDirectory directory = new();

        File.WriteAllText(Path.Combine(directory.Path, "brand.json"), Theme.Default.ToJson());
        File.WriteAllText(Path.Combine(directory.Path, "broken.json"), "{ not json");

        var yadg = Path.Combine(directory.Path, "YADG.md");

        File.WriteAllText(yadg, "---\n{\"version\":2,\"diagrams\":{\"diagramforgeTheme\":\"brand.json\"}}\n---\n");

        List<Diagnostic> ok = new();
        var valid = WorkspaceValuesParser.Parse(yadg, ok);

        Assert.DoesNotContain(ok, d => d.IsError);
        Assert.NotNull(valid.DiagramForgeThemeJson);

        foreach (var (path, code) in new[]
        {
            ("/etc/brand.json", DiagramForgeThemeConfiguration.PathCode),
            ("../outside.json", DiagramForgeThemeConfiguration.PathCode),
            ("missing.json", DiagramForgeThemeConfiguration.PathCode),
            ("broken.json", DiagramForgeThemeConfiguration.JsonCode),
        })
        {
            File.WriteAllText(
                yadg,
                $"---\n{{\"version\":2,\"diagrams\":{{\"diagramforgeTheme\":\"{path}\"}}}}\n---\nNo diagram uses the theme."
            );

            List<Diagnostic> diagnostics = new();
            var values = WorkspaceValuesParser.Parse(yadg, diagnostics);

            Assert.Null(values.DiagramForgeThemeJson);
            Assert.Contains(diagnostics, d => d.Code == code && d.IsError);
        }
    }

    [Fact]
    public void Theme_files_with_misspelled_or_wrongly_cased_properties_are_fatal_not_silently_defaulted()
    {
        using TemporaryDirectory directory = new();
        var yadg = Path.Combine(directory.Path, "YADG.md");

        File.WriteAllText(Path.Combine(directory.Path, "pascal.json"), "{ \"NodeFillColor\": \"#123456\" }");
        File.WriteAllText(Path.Combine(directory.Path, "typo.json"), "{ \"nodeFillColour\": \"#123456\" }");
        File.WriteAllText(Path.Combine(directory.Path, "camel.json"), "{ \"nodeFillColor\": \"#123456\" }");

        foreach (var name in new[] { "pascal.json", "typo.json" })
        {
            File.WriteAllText(yadg, $"---\n{{\"version\":2,\"diagrams\":{{\"diagramforgeTheme\":\"{name}\"}}}}\n---\n");

            List<Diagnostic> diagnostics = new();
            var values = WorkspaceValuesParser.Parse(yadg, diagnostics);

            Assert.Null(values.DiagramForgeThemeJson);

            Assert.Contains(
                diagnostics,
                d => d.Code == DiagramForgeThemeConfiguration.JsonCode
                    && d.IsError
                    && d.Message.Contains("unknown theme property", StringComparison.Ordinal)
            );
        }

        File.WriteAllText(yadg, "---\n{\"version\":2,\"diagrams\":{\"diagramforgeTheme\":\"camel.json\"}}\n---\n");

        List<Diagnostic> valid = new();

        Assert.NotNull(WorkspaceValuesParser.Parse(yadg, valid).DiagramForgeThemeJson);
        Assert.DoesNotContain(valid, d => d.IsError);
    }

    [Fact]
    public void Legacy_workspace_yaml_and_mermaid_fences_produce_explicit_migration_errors()
    {
        List<Diagnostic> diagnostics = new();

        WorkspaceValuesParser.Parse(
            "---\n{\"version\":1,\"producers\":{\"mermaid\":{\"executable\":\"mmdc\",\"arguments\":[]}}}\n---\n",
            "YADG.md",
            diagnostics
        );

        Assert.Contains(diagnostics, d => d.Code == "YADG-JSON-004" && d.IsError);

        var parsed = MarkdownDocumentParser.Parse(
            "# Intro {#intro}\n\n```mermaid {#flow caption=\"Flow\"}\nflowchart LR\nA-->B\n```",
            "content.md"
        );

        Assert.Contains(parsed.Diagnostics, d => d.Code == MarkdownDocumentParser.MermaidRetiredCode && d.IsError);
        Assert.DoesNotContain(parsed.Document!.Figures.Values, figure => figure.Id == "flow");
    }

    [Fact]
    public void Markdown_diagramforge_fence_preserves_native_source_and_rejects_malformed_or_empty_input()
    {
        const string body = "---\ntheme: dracula\n---\nflowchart LR\n  A --> B\n";

        var parsed = MarkdownDocumentParser.Parse(
            "# Intro {#intro}\n\n```diagramforge {#flow caption=\"Flow\"}\n" + body + "```",
            "content.md"
        );

        Assert.DoesNotContain(parsed.Diagnostics, d => d.IsError);

        var figure = Assert.IsType<YadgFigure>(parsed.Document!.FindFigure("flow"));

        Assert.Equal("Flow", figure.AltText);
        Assert.Equal(body.TrimEnd('\n'), figure.GeneratedSource);

        var malformed = MarkdownDocumentParser.Parse(
            "```diagramforge {#flow width=\"5\"}\nflowchart LR\n  A --> B\n```",
            "content.md"
        );

        Assert.Contains(malformed.Diagnostics, d => d.Code == MarkdownDocumentParser.DiagramForgeFenceCode && d.IsError);

        var empty = MarkdownDocumentParser.Parse("```diagramforge {#flow}\n\n```", "content.md");

        Assert.Contains(empty.Diagnostics, d => d.Code == MarkdownDocumentParser.DiagramForgeEmptyCode && d.IsError);

        var duplicate = MarkdownDocumentParser.Parse(
            "# A {#a}\n\n```diagramforge {#same}\nflowchart LR\n  A --> B\n```\n\n```diagramforge {#same}\nflowchart LR\n  C --> D\n```",
            "content.md"
        );

        Assert.Contains(duplicate.Diagnostics, d => d.Code == "YADG-REF-002" && d.IsError);
    }

    [Fact]
    public void Docx_workspace_embeds_identified_vector_figure_and_check_leaves_outputs_untouched()
    {
        using WorkspaceFixture workspace = new();

        File.WriteAllText(
            Path.Combine(workspace.Root, "content.md"),
            $"# Architecture {{#architecture}}\n\n```diagramforge {{#flow caption=\"Release flow\"}}\n{Semantic}\n```\n"
        );

        CreateDocxTemplate(Path.Combine(workspace.Root, "YadgTemplates", "report.docx"));

        File.WriteAllText(
            Path.Combine(workspace.Root, "YADG.md"),
            "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"report\",\"template\":\"YadgTemplates/report.docx\",\"sources\":[\"content.md\"],\"output\":\"report.docx\"}]}}\n---\n"
        );

        var check = Run(workspace.Root, "check", "--workspace", workspace.Root);

        Assert.True(check.ExitCode == 0, check.Output);
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "YadgPreWords")), check.Output);

        var build = Run(workspace.Root, "build", "--workspace", workspace.Root);

        Assert.True(build.ExitCode == 0, build.Output);

        using var output = WordprocessingDocument.Open(
            Path.Combine(workspace.Root, "YadgPreWords", "report.docx"),
            false
        );

        var svgParts = output.MainDocumentPart!.ImageParts.Where(part => part.ContentType == "image/svg+xml").ToArray();

        Assert.Single(svgParts);

        var text = string.Concat(output.MainDocumentPart.Document.Body!.Descendants<Text>().Select(t => t.Text));

        Assert.Contains("Release flow", text, StringComparison.Ordinal);
        Assert.DoesNotContain("flowchart", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("diagramforge", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Failed_diagramforge_build_preserves_previous_output_in_strict_and_yolo()
    {
        using WorkspaceFixture workspace = new();
        var content = Path.Combine(workspace.Root, "content.md");

        File.WriteAllText(content, "# Architecture {#architecture}\n\n```diagramforge {#flow}\n" + Semantic + "\n```\n");
        CreateDocxTemplate(Path.Combine(workspace.Root, "YadgTemplates", "report.docx"));

        File.WriteAllText(
            Path.Combine(workspace.Root, "YADG.md"),
            "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"report\",\"template\":\"YadgTemplates/report.docx\",\"sources\":[\"content.md\"],\"output\":\"report.docx\"}]}}\n---\n"
        );

        Assert.Equal(0, Run(workspace.Root, "build", "--workspace", workspace.Root).ExitCode);

        var output = Path.Combine(workspace.Root, "YadgPreWords", "report.docx");
        var before = File.ReadAllBytes(output);

        File.WriteAllText(
            content,
            "# Architecture {#architecture}\n\n```diagramforge {#flow}\nnot native DiagramForge source\n```\n"
        );

        var strict = Run(workspace.Root, "build", "--workspace", workspace.Root);
        var yolo = Run(workspace.Root, "build", "--yolo", "--workspace", workspace.Root);

        Assert.NotEqual(0, strict.ExitCode);
        Assert.NotEqual(0, yolo.ExitCode);
        Assert.Contains("YADG-DIAGRAMFORGE-003", strict.Output + yolo.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("YADG-YOLO-", yolo.Output, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(output));
    }

    [Fact]
    public void Presentation_diagramforge_region_packages_native_svg_with_accessible_label_and_deck_identity()
    {
        using PresentationTemplate template = new();

        PresentationSource source = new(
            "slides.md",
            "# Diagram {#text-image}\n\n## Notes {#text}\n\nDiagram follows.\n\n## Picture {#image}\n\n```diagramforge {#architecture}\n" + Semantic + "\n```"
        );

        var output = Path.Combine(template.Root, "deck.pptx");

        var diagnostics = PresentationAuthoring.Build(
            template.Path,
            new[] { source },
            template.Root,
            output,
            yolo: false
        );

        Assert.DoesNotContain(diagnostics, d => d.IsError);

        using var deck = OpenXmlPresentationDocument.Open(output, false);
        var slide = deck.PresentationPart!.SlideParts.Single();
        var picture = Assert.Single(slide.Slide.Descendants<P.Picture>());
        var description = picture.NonVisualPictureProperties!.NonVisualDrawingProperties!.Description?.Value;

        Assert.False(string.IsNullOrWhiteSpace(description));
        Assert.Contains("Build", description, StringComparison.Ordinal);
        Assert.Single(slide.ImageParts, part => part.ContentType == "image/svg+xml");

        var duplicate = PresentationAuthoring.Build(
            template.Path,
            new[]
            {
                source,
                new PresentationSource(
                    "second.md",
                    "# Another {#image}\n\n```diagramforge {#architecture}\n" + Sequence + "\n```"
                )
            },
            template.Root,
            Path.Combine(template.Root, "duplicate.pptx")
        );

        Assert.Contains(duplicate, d => d.Code == "YADG-PPT-DIAGRAM-003" && d.IsError);
    }

    [Fact]
    public void Presentation_invalid_diagramforge_source_is_fatal_in_strict_and_yolo_without_output()
    {
        using PresentationTemplate template = new();

        PresentationSource source = new(
            "slides.md",
            "# Diagram {#text-image}\n\n## Notes {#text}\n\nBroken follows.\n\n## Picture {#image}\n\n```diagramforge {#broken}\nnot native DiagramForge source\n```"
        );

        var output = Path.Combine(template.Root, "broken.pptx");
        var strict = PresentationAuthoring.Build(template.Path, new[] { source }, template.Root, output, yolo: false);
        var yolo = PresentationAuthoring.Build(template.Path, new[] { source }, template.Root, output, yolo: true);

        Assert.Contains(strict, d => d.Code == DiagramForgeAdapter.RenderFailureCode && d.IsError);
        Assert.Contains(yolo, d => d.Code == DiagramForgeAdapter.RenderFailureCode && d.IsError);
        Assert.DoesNotContain(yolo, d => d.Code.StartsWith("YADG-YOLO-", StringComparison.Ordinal));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Source_tree_and_packaging_no_longer_reference_an_external_mermaid_executable()
    {
        var repository = FindRepositoryRoot();

        Assert.False(File.Exists(Path.Combine(repository, "src", "Yadg.Core", "ExternalContentProducers.cs")));
        Assert.False(File.Exists(Path.Combine(repository, "eng", "test-tools.json")));

        foreach (var file in Directory.EnumerateFiles(
            Path.Combine(repository, "src"),
            "*.cs",
            SearchOption.AllDirectories
        ).Where(
            f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)
        ))
        {
            var text = File.ReadAllText(file);

            Assert.DoesNotContain("MermaidProducer", text, StringComparison.Ordinal);
            Assert.DoesNotContain("TemporaryProducer", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Selected_and_direct_presentation_paths_apply_the_same_diagramforge_theme_rules()
    {
        using WorkspaceFixture workspace = new();
        var templateDirectory = Path.Combine(workspace.Root, "YadgTemplates");

        Directory.CreateDirectory(templateDirectory);

        var template = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "impress-origin.pptx");

        File.Copy(template, Path.Combine(templateDirectory, "template.pptx"));

        File.WriteAllText(
            Path.Combine(workspace.Root, "deck.md"),
            "# Diagram {#text-image}\n\n## Notes {#text}\n\nNative diagram follows.\n\n## Picture {#image}\n\n```diagramforge {#architecture caption=\"Architecture\"}\n" + Semantic + "\n```\n"
        );

        var branded = Theme.Default;

        branded.NodeFillColor = "#123456";
        branded.NodePalette = null;
        File.WriteAllText(Path.Combine(workspace.Root, "theme.json"), branded.ToJson());

        File.WriteAllText(
            Path.Combine(workspace.Root, "YADG.md"),
            "---\n{\"version\":2,\"diagrams\":{\"diagramforgeTheme\":\"theme.json\"},\"presentation\":{\"artifacts\":[{\"id\":\"deck\",\"template\":\"YadgTemplates/template.pptx\",\"sources\":[\"deck.md\"],\"output\":\"deck.pptx\"}]}}\n---\n"
        );

        var selected = Run(workspace.Root, "presentation", "build", "--id", "deck", "--workspace", workspace.Root);

        Assert.True(selected.ExitCode == 0, selected.Output);

        var selectedOutput = Path.Combine(workspace.Root, "YadgPresentations", "deck.pptx");

        Assert.Contains("#123456", ReadSvgParts(selectedOutput), StringComparison.OrdinalIgnoreCase);

        File.WriteAllText(
            Path.Combine(workspace.Root, "authoring.json"),
            "{\"version\":2,\"diagrams\":{\"diagramforgeTheme\":\"theme.json\"}}"
        );

        var direct = Path.Combine(workspace.Root, "direct.pptx");

        var directBuild = Run(
            workspace.Root,
            "presentation",
            "build",
            "--template",
            Path.Combine(templateDirectory, "template.pptx"),
            "--source",
            "deck.md",
            "--output",
            direct,
            "--config",
            "authoring.json"
        );

        Assert.True(directBuild.ExitCode == 0, directBuild.Output);
        Assert.Contains("#123456", ReadSvgParts(direct), StringComparison.OrdinalIgnoreCase);

        // A configured but missing theme is fatal for the selected deck and leaves its previous output untouched.
        var previous = File.ReadAllBytes(selectedOutput);

        File.WriteAllText(
            Path.Combine(workspace.Root, "YADG.md"),
            "---\n{\"version\":2,\"diagrams\":{\"diagramforgeTheme\":\"missing-theme.json\"},\"presentation\":{\"artifacts\":[{\"id\":\"deck\",\"template\":\"YadgTemplates/template.pptx\",\"sources\":[\"deck.md\"],\"output\":\"deck.pptx\"}]}}\n---\n"
        );

        var broken = Run(workspace.Root, "presentation", "build", "--id", "deck", "--workspace", workspace.Root);

        Assert.NotEqual(0, broken.ExitCode);
        Assert.Contains("YADG-DIAGRAMFORGE-THEME-001", broken.Output, StringComparison.Ordinal);
        Assert.Equal(previous, File.ReadAllBytes(selectedOutput));
    }

    private static string ReadSvgParts(string pptxPath)
    {
        using var archive = System.IO.Compression.ZipFile.OpenRead(pptxPath);
        StringBuilder builder = new();

        foreach (var entry in archive.Entries.Where(
            entry => entry.FullName.StartsWith("ppt/media/", StringComparison.Ordinal)
                && entry.FullName.EndsWith(".svg", StringComparison.Ordinal)
        ))
        {
            using StreamReader reader = new(entry.Open());

            builder.Append(reader.ReadToEnd());
        }

        return builder.ToString();
    }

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
                new Paragraph(new Run(new Text("{{figure:flow}}"))),
                new Paragraph(new Run(new Text("Unrelated template content"))),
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
        // A child process keeps console redirection out of the shared test host, which runs other CLI tests in parallel.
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

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yadg-m0021-" + Guid.NewGuid().ToString("N"));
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

    private sealed class WorkspaceFixture : IDisposable
    {
        public WorkspaceFixture()
        {
            Root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yadg-m0021-ws-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            File.WriteAllText(System.IO.Path.Combine(Root, "YADG.md"), "---\n{\"version\":2}\n---\n");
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

    private sealed class PresentationTemplate : IDisposable
    {
        public PresentationTemplate()
        {
            Root = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "yadg-m0021-ppt-" + Guid.NewGuid().ToString("N")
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
