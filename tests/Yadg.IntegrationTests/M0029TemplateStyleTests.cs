using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;
using Yadg.Word;

namespace Yadg.IntegrationTests;

public sealed class M0029TemplateStyleTests
{
    [Fact]
    public void Optional_thematic_break_style_is_applied_by_reference_and_inherits_its_template_border()
    {
        using var fixture = M0016FocusedTests.Fixture.Create();

        ConfigureThematicBreakStyle(fixture.Template, "YadgRule", "YadgRule");

        File.WriteAllText(Path.Combine(fixture.Root, "content.md"), "# Intro {#intro}\n\nFirst.\n\n---\n\nSecond.\n");

        var workspace = WorkspaceLoader.Load(fixture.Root);

        Assert.True(workspace.IsValid, string.Join(Environment.NewLine, workspace.Diagnostics));

        var analysis = WordAuthoring.Analyze(fixture.Template, workspace.Document, workspace.Values.Values);

        Assert.True(analysis.IsValid, string.Join(Environment.NewLine, analysis.Diagnostics));

        var output = Path.Combine(fixture.Root, "styled-break.docx");

        WordAuthoring.Author(fixture.Template, output, workspace.Document, workspace.Values.Values);

        using var document = WordprocessingDocument.Open(output, false);

        var rule = Assert.Single(
            document.MainDocumentPart!.Document.Body!.Elements<Paragraph>(),
            paragraph => paragraph.ParagraphProperties?.ParagraphStyleId?.Val == "YadgRule"
        );

        // The template style owns the visible rule; the paragraph must not restate it as direct formatting.
        Assert.Null(rule.ParagraphProperties!.ParagraphBorders?.BottomBorder);

        var styleRule = document.MainDocumentPart.StyleDefinitionsPart!.Styles!
            .Elements<Style>()
            .Single(
                style => style.StyleId?.Value == "YadgRule"
            );

        var border = styleRule.StyleParagraphProperties!.ParagraphBorders!.BottomBorder!;

        Assert.Equal(24u, border.Size!.Value);
        Assert.Equal("C00000", border.Color!.Value);
    }

    [Fact]
    public void Invalid_thematic_break_style_selector_is_strict_error_and_yolo_uses_visible_default()
    {
        using var fixture = M0016FocusedTests.Fixture.Create();

        ConfigureThematicBreakStyle(fixture.Template, "YadgRule", "NoSuchStyle");

        File.WriteAllText(Path.Combine(fixture.Root, "content.md"), "# Intro {#intro}\n\nFirst.\n\n---\n\nSecond.\n");

        var workspace = WorkspaceLoader.Load(fixture.Root);

        Assert.True(workspace.IsValid, string.Join(Environment.NewLine, workspace.Diagnostics));

        var strict = WordAuthoring.Analyze(fixture.Template, workspace.Document, workspace.Values.Values);

        Assert.False(
            strict.IsValid,
            string.Join(Environment.NewLine, strict.Diagnostics.Select(d => d.Code + " " + d.Message))
        );

        Assert.Contains(
            strict.Diagnostics,
            diagnostic => diagnostic.IsError && diagnostic.Message.Contains("thematicBreak", StringComparison.Ordinal)
        );

        var yolo = WordAuthoring.Analyze(fixture.Template, workspace.Document, workspace.Values.Values, yolo: true);

        Assert.True(yolo.IsValid, string.Join(Environment.NewLine, yolo.Diagnostics));
        Assert.Contains(yolo.Diagnostics, diagnostic => diagnostic.IsDegradation);

        var output = Path.Combine(fixture.Root, "fallback-break.docx");

        WordAuthoring.Author(fixture.Template, output, workspace.Document, workspace.Values.Values, yolo: true);

        using var document = WordprocessingDocument.Open(output, false);

        var breaks = document.MainDocumentPart!.Document.Body!
            .Elements<Paragraph>()
            .Where(
                paragraph => paragraph.ParagraphProperties?.ParagraphBorders?.BottomBorder is not null
            )
            .ToList();

        // The fallback is the native default rule, not a silently dropped break.
        Assert.Single(breaks);
    }

    [Fact]
    public void Thematic_break_outputs_with_and_without_template_style_pass_openxml_package_validation()
    {
        using var fixture = M0016FocusedTests.Fixture.Create();

        ConfigureThematicBreakStyle(fixture.Template, "YadgRule", "YadgRule");

        File.WriteAllText(
            Path.Combine(fixture.Root, "content.md"),
            "# Intro {#intro}\n\nFirst.\n\n---\n\n---\n\nSecond.\n"
        );

        var workspace = WorkspaceLoader.Load(fixture.Root);

        Assert.True(workspace.IsValid, string.Join(Environment.NewLine, workspace.Diagnostics));

        var analysis = WordAuthoring.Analyze(fixture.Template, workspace.Document, workspace.Values.Values);

        Assert.True(analysis.IsValid, string.Join(Environment.NewLine, analysis.Diagnostics));

        var output = Path.Combine(fixture.Root, "validated.docx");

        WordAuthoring.Author(fixture.Template, output, workspace.Document, workspace.Values.Values);

        using var document = WordprocessingDocument.Open(output, false);

        var errors = new OpenXmlValidator(FileFormatVersions.Office2019).Validate(document).ToList();

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors.Select(error => error.Description)));
    }

    private static void ConfigureThematicBreakStyle(
        string template,
        string styleId,
        string selector
    )
    {
        using var document = WordprocessingDocument.Open(template, true);
        var main = document.MainDocumentPart!;
        var styles = main.StyleDefinitionsPart!.Styles!;

        styles.Append(
            new Style
            {
                Type = StyleValues.Paragraph,
                StyleId = styleId,
                StyleName = new StyleName { Val = "Yadg Rule" },
                StyleParagraphProperties = new StyleParagraphProperties(
                    new ParagraphBorders(
                        new BottomBorder
                        {
                            Val = BorderValues.Single,
                            Size = 24,
                            Space = 4,
                            Color = "C00000",
                        }
                    ),
                    new SpacingBetweenLines { Before = "240", After = "240" }
                ),
            }
        );

        var body = main.Document.Body!;

        var closing = body.Elements<Paragraph>().Single(
            paragraph => string.Concat(paragraph.Descendants<Text>().Select(text => text.Text)).Trim() == "{{/yadg:frontmatter}}"
        );

        closing.InsertBeforeSelf(new Paragraph(new Run(new Text("styles:"))));
        closing.InsertBeforeSelf(new Paragraph(new Run(new Text("  thematicBreak: " + selector))));

        main.Document.Save();
    }
}
