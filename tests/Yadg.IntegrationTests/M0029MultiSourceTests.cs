using System.IO.Compression;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;
using Yadg.Word;

namespace Yadg.IntegrationTests;

public sealed class M0029MultiSourceTests
{
    private const string Source =
        "# Intro {#intro}\n\n" +
        "| Name | Protocol |\n|---|---|\n| Alpha | HTTPS |\n{caption=\"Anonymous pipe table\"}\n\n" +
        "+-------+-------+\n| Grid  | Cell  |\n+-------+-------+\n{caption=\"Anonymous grid table\"}\n\n" +
        "| Solo | Plain |\n|---|---|\n| x | y |\n\n" +
        "![Anonymous picture](images/flow.png)\n\n" +
        "| Name | Protocol |\n|---|---|\n| Beta | SFTP |\n{#interfaces caption=\"Interfaces\"}\n\n" +
        "![Flow](images/flow.png){#flow}\n\n" +
        "See [@interfaces] and [@flow].\n";

    [Fact]
    public void Anonymous_and_identified_objects_keep_order_captions_and_private_identity_out_of_the_package()
    {
        using var fixture = M0016FocusedTests.Fixture.Create();

        File.WriteAllText(Path.Combine(fixture.Root, "content.md"), Source);

        var workspace = WorkspaceLoader.Load(fixture.Root);

        Assert.True(workspace.IsValid, string.Join(Environment.NewLine, workspace.Diagnostics));
        Assert.Equal(4, workspace.Document!.Tables.Count);

        var analysis = WordAuthoring.Analyze(fixture.Template, workspace.Document, workspace.Values.Values);

        Assert.True(analysis.IsValid, string.Join(Environment.NewLine, analysis.Diagnostics));

        var first = Path.Combine(fixture.Root, "first.docx");
        var second = Path.Combine(fixture.Root, "second.docx");

        WordAuthoring.Author(fixture.Template, first, workspace.Document, workspace.Values.Values);
        WordAuthoring.Author(fixture.Template, second, workspace.Document, workspace.Values.Values);

        var firstText = VisibleText(first);
        var secondText = VisibleText(second);

        // Determinism: the same sources produce the same visible content on every run.
        Assert.Equal(firstText, secondText);

        // Captions appear in source order and the uncaptioned table adds none.
        var pipe = firstText.IndexOf("Anonymous pipe table", StringComparison.Ordinal);
        var grid = firstText.IndexOf("Anonymous grid table", StringComparison.Ordinal);
        var interfaces = firstText.IndexOf("Interfaces", StringComparison.Ordinal);

        Assert.True(
            pipe >= 0
                && pipe < grid
                && grid < interfaces,
            firstText
        );

        // The uncaptioned anonymous table keeps its content but adds no caption text.
        Assert.Contains("Solo", firstText, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(firstText, "Anonymous pipe table"));
        Assert.Single(Regex.Matches(firstText, "Anonymous grid table"));
        Assert.Single(Regex.Matches(firstText, "Interfaces"));

        using var document = WordprocessingDocument.Open(first, false);

        var tables = document.MainDocumentPart!.Document.Body!.Elements<DocumentFormat.OpenXml.Wordprocessing.Table>().ToList();

        Assert.Equal(4, tables.Count);

        // Generated keys never appear in the package: not in bookmarks, names, or text.
        var package = PackageText(first);

        Assert.DoesNotContain("_auto-", package, StringComparison.Ordinal);

        var bookmarks = document.MainDocumentPart.Document.Descendants<BookmarkStart>()
            .Select(
                bookmark => bookmark.Name?.Value ?? string.Empty
            )
            .ToList();

        Assert.All(bookmarks, name => Assert.DoesNotContain("auto", name, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Duplicate_explicit_ID_across_table_and_figure_is_an_error()
    {
        // Duplicate identity is a workspace-wide rule, so the workspace loader is the oracle here.
        using var fixture = M0016FocusedTests.Fixture.Create();

        File.WriteAllText(
            Path.Combine(fixture.Root, "content.md"),
            "# Intro {#introduction}\n\n| A | B |\n|---|---|\n| 1 | 2 |\n{#dup}\n\n![Flow](images/flow.png){#dup}\n"
        );

        var workspace = WorkspaceLoader.Load(fixture.Root);

        Assert.False(workspace.IsValid);
        Assert.Contains(workspace.Diagnostics, diagnostic => diagnostic.IsError && diagnostic.Code == "YADG-REF-002");
    }

    [Fact]
    public void Reserved_private_prefix_as_authored_ID_is_rejected()
    {
        var parsed = MarkdownDocumentParser.Parse(
            "| A | B |\n|---|---|\n| 1 | 2 |\n{#_auto-forged}\n",
            "content.md"
        );

        Assert.Contains(parsed.Diagnostics, diagnostic => diagnostic.IsError);
    }

    [Fact]
    public void Orphan_caption_line_after_a_paragraph_is_an_error()
    {
        var parsed = MarkdownDocumentParser.Parse(
            "A plain paragraph.\n{caption=\"Orphan\"}\n",
            "content.md"
        );

        Assert.Contains(parsed.Diagnostics, diagnostic => diagnostic.IsError);
    }

    [Fact]
    public void Malformed_metadata_on_a_table_is_an_error()
    {
        var parsed = MarkdownDocumentParser.Parse(
            "| A | B |\n|---|---|\n| 1 | 2 |\n{#ok bogus=\"x\"}\n",
            "content.md"
        );

        Assert.Contains(parsed.Diagnostics, diagnostic => diagnostic.IsError);
    }

    [Fact]
    public void Literal_fenced_text_resembling_images_attributes_and_headings_creates_no_objects()
    {
        using var fixture = M0016FocusedTests.Fixture.Create();

        // A literal fence is presented with the template's preformatted paragraph style.
        using (var template = WordprocessingDocument.Open(fixture.Template, true))
        {
            template.MainDocumentPart!.StyleDefinitionsPart!.Styles!.Append(
                new Style
                {
                    Type = StyleValues.Paragraph,
                    StyleId = "HTMLPreformatted",
                    StyleName = new StyleName { Val = "HTML Preformatted" },
                }
            );

            template.MainDocumentPart.Document.Save();
        }

        File.WriteAllText(
            Path.Combine(fixture.Root, "content.md"),
            "# Intro {#intro}\n\n```text\n![Fake](images/flow.png)\n{#ghost}\n# Fake heading\n```\n\n" +
            "| A | B |\n|---|---|\n| 1 | 2 |\n{caption=\"Real table\"}\n"
        );

        var workspace = WorkspaceLoader.Load(fixture.Root);

        Assert.True(workspace.IsValid, string.Join(Environment.NewLine, workspace.Diagnostics));
        Assert.Single(workspace.Document!.Tables);
        Assert.Empty(workspace.Document.Blocks.OfType<YadgFigure>());
        Assert.DoesNotContain(workspace.Document.Tables.Keys, key => key.Contains("ghost", StringComparison.Ordinal));

        var analysis = WordAuthoring.Analyze(fixture.Template, workspace.Document, workspace.Values.Values);

        Assert.True(analysis.IsValid, string.Join(Environment.NewLine, analysis.Diagnostics));

        var output = Path.Combine(fixture.Root, "literal.docx");

        WordAuthoring.Author(fixture.Template, output, workspace.Document, workspace.Values.Values);

        var text = VisibleText(output);

        // The literal block is shown as text; its metadata and heading syntax stay inert.
        Assert.Contains("# Fake heading", text, StringComparison.Ordinal);
        Assert.Contains("Real table", text, StringComparison.Ordinal);
        Assert.DoesNotContain("_auto-", PackageText(output), StringComparison.Ordinal);
    }

    private static string VisibleText(string docx)
    {
        using var document = WordprocessingDocument.Open(docx, false);

        return string.Join(
            "\n",
            document.MainDocumentPart!.Document.Body!.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>()
                .Select(
                    text => text.Text
                )
        );
    }

    private static string PackageText(string docx)
    {
        using var archive = ZipFile.OpenRead(docx);

        return string.Concat(
            archive.Entries
                .Where(entry => entry.FullName.EndsWith(".xml", StringComparison.Ordinal))
                .Select(
                    entry =>
                    {
                        using StreamReader reader = new(entry.Open());

                        return reader.ReadToEnd();
                    }
                )
        );
    }
}
