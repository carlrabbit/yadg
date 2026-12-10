using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;
using Yadg.Word;

namespace Yadg.IntegrationTests;

public sealed class M0029FocusedTests
{
    [Fact]
    public void Thematic_breaks_author_as_native_bordered_paragraphs_without_heading_or_list_semantics()
    {
        using var fixture = M0016FocusedTests.Fixture.Create();

        File.WriteAllText(
            Path.Combine(fixture.Root, "content.md"),
            "# Intro {#intro}\n\nFirst paragraph.\n\n---\n\n---\n\nSecond paragraph.\n"
        );

        var workspace = WorkspaceLoader.Load(fixture.Root);

        Assert.True(workspace.IsValid, string.Join(Environment.NewLine, workspace.Diagnostics));
        Assert.Equal(2, workspace.Document!.Blocks.OfType<YadgThematicBreak>().Count());

        var analysis = WordAuthoring.Analyze(fixture.Template, workspace.Document, workspace.Values.Values);

        Assert.True(analysis.IsValid, string.Join(Environment.NewLine, analysis.Diagnostics));

        var output = Path.Combine(fixture.Root, "breaks.docx");

        WordAuthoring.Author(fixture.Template, output, workspace.Document, workspace.Values.Values);

        using var document = WordprocessingDocument.Open(output, false);

        var breaks = document.MainDocumentPart!.Document.Body!
            .Elements<Paragraph>()
            .Where(
                paragraph => paragraph.ParagraphProperties?.ParagraphBorders?.BottomBorder is not null
            )
            .ToList();

        Assert.Equal(2, breaks.Count);

        foreach (var paragraph in breaks)
        {
            var properties = paragraph.ParagraphProperties!;
            var border = properties.ParagraphBorders!.BottomBorder!;

            Assert.Equal(BorderValues.Single, border.Val!.Value);
            Assert.Equal(6u, border.Size!.Value);
            Assert.Equal(1u, border.Space!.Value);
            Assert.Null(properties.ParagraphStyleId);
            Assert.Equal(0, properties.NumberingProperties?.NumberingId?.Val?.Value ?? 0);
            Assert.True(properties.OutlineLevel is null || properties.OutlineLevel.Val?.Value == 9);
        }
    }

    [Fact]
    public void Explicit_thematic_break_error_policy_reports_unsupported_break_at_its_source_line()
    {
        var parsed = MarkdownDocumentParser.Parse("Intro\n\n---\n", "content.md", "error");

        Assert.Contains(
            parsed.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-MD-UNSUPPORTED" && diagnostic.IsError
        );

        Assert.DoesNotContain(parsed.Document?.Blocks ?? [], block => block is YadgThematicBreak);
    }

    [Fact]
    public void Standalone_image_with_title_is_reported_as_figure_001_error()
    {
        var parsed = MarkdownDocumentParser.Parse(
            "![Flow](images/flow.png \"Title\"){#flow}\n",
            "content.md"
        );

        Assert.Contains(parsed.Diagnostics, diagnostic => diagnostic.Code == "YADG-FIGURE-001" && diagnostic.IsError);
    }

    [Fact]
    public void Image_mixed_into_a_paragraph_is_reported_as_figure_002_error()
    {
        var parsed = MarkdownDocumentParser.Parse(
            "See ![Flow](images/flow.png) inline.\n",
            "content.md"
        );

        Assert.Contains(parsed.Diagnostics, diagnostic => diagnostic.Code == "YADG-FIGURE-002" && diagnostic.IsError);
    }

    [Fact]
    public void Authored_identity_reserves_private_prefix_and_rejects_malformed_metadata()
    {
        Assert.True(AuthoredIdentity.IsAuthoredIdSyntax("flow-1"));
        Assert.False(AuthoredIdentity.IsAuthoredIdSyntax("_auto-flow"));
        Assert.False(AuthoredIdentity.IsAuthoredIdSyntax("1flow"));

        var generated = AuthoredIdentity.ForObject(null);

        Assert.True(AuthoredIdentity.IsPrivate(generated));
        Assert.StartsWith("_auto-", generated, StringComparison.Ordinal);
        Assert.NotEqual(generated, AuthoredIdentity.ForObject(null));
    }
}
