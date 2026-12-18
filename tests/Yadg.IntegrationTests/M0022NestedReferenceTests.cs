using System.Diagnostics;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Yadg.IntegrationTests;

/// <summary>M0022 AC-09: heading-number REF fields use full-context paragraph numbers (\w \h) for nested targets, forward and backward.</summary>
[Collection(CliProcessCollection.Name)]
public sealed class M0022NestedReferenceTests
{
    [Fact]
    public void Nested_heading_references_resolve_forward_and_backward_with_full_context_numbers()
    {
        using var root = TempRoot();
        var workspace = root.Path;

        Directory.CreateDirectory(Path.Combine(workspace, "YadgTemplates"));

        File.WriteAllText(
            Path.Combine(workspace, "YADG.md"),
            "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"report\",\"template\":\"YadgTemplates/report.docx\",\"sources\":[\"content.md\"],\"output\":\"report.docx\"}]}}\n---\nSynthetic AC-09 nested reference workspace."
        );

        File.WriteAllText(
            Path.Combine(workspace, "content.md"),
            "# Overview {#overview}\n\nForward to nested [@nested] before its heading.\n\n## Middle {#middle}\n\n### Nested Target {#nested}\n\nBackward to [@overview] and to [@middle] from inside the nested section, and back to [@nested] itself.\n"
        );

        CreateTemplate(Path.Combine(workspace, "YadgTemplates", "report.docx"));

        var check = RunCli(workspace, "check");

        Assert.True(check.ExitCode == 0, check.Output);

        var build = RunCli(workspace, "build");

        Assert.True(build.ExitCode == 0, build.Output);

        using var output = WordprocessingDocument.Open(Path.Combine(workspace, "YadgPreWords", "report.docx"), false);
        var body = output.MainDocumentPart!.Document.Body!;
        var paragraphs = body.Descendants<Paragraph>().ToArray();

        var nestedHeading = IndexOfParagraph(paragraphs, "Nested Target");
        var overviewHeading = IndexOfParagraph(paragraphs, "Overview");
        var forwardParagraph = IndexOfParagraph(paragraphs, "Forward to nested");
        var backwardParagraph = IndexOfParagraph(paragraphs, "Backward to");

        Assert.True(forwardParagraph < nestedHeading, "The forward reference must precede the nested heading.");
        Assert.True(backwardParagraph > nestedHeading, "The backward reference must follow the nested heading.");
        Assert.True(overviewHeading < nestedHeading);

        // Forward: a nested (level-3) target resolves through the full heading context, not only its last level.
        var forward = ReferenceFieldIn(paragraphs[forwardParagraph]);

        Assert.Equal(" \\w \\h ", forward.Switches);
        AssertBookmarkOnHeading(body, forward.Bookmark, "Nested Target");

        // Backward: references from inside the nested section to a top-level and a middle-level heading.
        var toOverview = ReferenceFieldIn(paragraphs[backwardParagraph], "overview");

        Assert.Equal(" \\w \\h ", toOverview.Switches);
        AssertBookmarkOnHeading(body, toOverview.Bookmark, "Overview");

        var toMiddle = ReferenceFieldIn(paragraphs[backwardParagraph], "middle");

        Assert.Equal(" \\w \\h ", toMiddle.Switches);
        AssertBookmarkOnHeading(body, toMiddle.Bookmark, "Middle");

        // The same nested target is referenced forward (before the heading) and backward (from inside its section).
        var backToNested = ReferenceFieldIn(paragraphs[backwardParagraph], "nested");

        Assert.Equal(" \\w \\h ", backToNested.Switches);
        Assert.Equal(forward.Bookmark, backToNested.Bookmark);
        AssertBookmarkOnHeading(body, backToNested.Bookmark, "Nested Target");

        Assert.DoesNotContain(
            body.Descendants<FieldCode>(),
            field => field.Text?.Contains("\\p", StringComparison.Ordinal) == true
        );
    }

    private static void AssertBookmarkOnHeading(
        Body body,
        string bookmark,
        string headingText
    )
    {
        var start = Assert.Single(body.Descendants<BookmarkStart>(), item => item.Name?.Value == bookmark);
        var paragraph = start.Ancestors<Paragraph>().First();

        Assert.Equal(headingText, ParagraphText(paragraph));
    }

    private static ReferenceField ReferenceFieldIn(Paragraph paragraph, string? targetFragment = null)
    {
        var instruction = paragraph.Descendants<FieldCode>()
            .Select(field => field.Text ?? string.Empty)
            .Single(
                text => text.Contains(" REF yadg_", StringComparison.Ordinal)
                    && (
                        targetFragment is null
                        || text.Contains(" REF yadg_" + targetFragment + "_", StringComparison.Ordinal)
                    )
            );

        var tokens = instruction.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var bookmark = tokens[1];
        var switches = instruction[(instruction.IndexOf(bookmark, StringComparison.Ordinal) + bookmark.Length)..];

        return new(bookmark, switches);
    }

    private static int IndexOfParagraph(Paragraph[] paragraphs, string fragment)
    {
        var index = Array.FindIndex(paragraphs, p => ParagraphText(p).Contains(fragment, StringComparison.Ordinal));

        Assert.True(index >= 0, $"No paragraph contains '{fragment}'.");
        return index;
    }

    private static string ParagraphText(Paragraph paragraph) =>
        string.Concat(paragraph.Descendants<Text>().Select(text => text.Text)).Trim();

    private static void CreateTemplate(string path)
    {
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        var stylesPart = main.AddNewPart<StyleDefinitionsPart>();

        Styles styles = new(
            new Style { Type = StyleValues.Paragraph, StyleId = "BodyText" },
            new Style { Type = StyleValues.Paragraph, StyleId = "Caption" },
            new Style { Type = StyleValues.Table, StyleId = "TableGrid" }
        );

        styles.Append(Enumerable.Range(1, 6).Select(HeadingStyle));
        stylesPart.Styles = styles;
        stylesPart.Styles.Save();

        // Outline numbering "1", "1.1", "1.1.1" linked to Heading1-3, as in the real authored templates.
        var numberingPart = main.AddNewPart<NumberingDefinitionsPart>();

        numberingPart.Numbering = new Numbering(
            new AbstractNum(Level(0, "%1"), Level(1, "%1.%2"), Level(2, "%1.%2.%3")) { AbstractNumberId = 1 },
            new NumberingInstance(new AbstractNumId { Val = 1 }) { NumberID = 1 }
        );

        numberingPart.Numbering.Save();

        Body body = new();

        body.Append(
            P("{{yadg:frontmatter}}"),
            P("{\"version\":2}"),
            P("{{/yadg:frontmatter}}"),
            P("{{section:overview}}"),
            new Paragraph(
                new Run(new FieldChar { FieldCharType = FieldCharValues.Begin }),
                new Run(new FieldCode(" TOC \\o \"1-3\" ")),
                new Run(new FieldChar { FieldCharType = FieldCharValues.End })
            ),
            new SectionProperties(
                new PageSize { Width = 12240, Height = 15840 },
                new PageMargin { Top = 1440, Bottom = 1440, Left = 1440, Right = 1440 }
            )
        );

        main.Document = new Document(body);
        main.Document.Save();
    }

    private static Paragraph P(string text) => new(new Run(new Text(text)));

    private static Style HeadingStyle(int level) =>
        level <= 3
            ? new Style
            {
                Type = StyleValues.Paragraph,
                StyleId = $"Heading{level}",
                StyleParagraphProperties = new StyleParagraphProperties(
                    new NumberingProperties(
                        new NumberingLevelReference { Val = level - 1 },
                        new NumberingId { Val = 1 }
                    )
                )
            }
            : new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{level}" };

    private static Level Level(int index, string text) => new(
        new StartNumberingValue { Val = 1 },
        new NumberingFormat { Val = NumberFormatValues.Decimal },
        new LevelText { Val = text }
    )
    {
        LevelIndex = index
    };

    private static TempRootDirectory TempRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "yadg-m0022-ac09-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);
        return new TempRootDirectory(path);
    }

    private static CliResult RunCli(string workingDirectory, params string[] arguments)
    {
        var executable = Path.Combine(AppContext.BaseDirectory, "yadg.exe");

        ProcessStartInfo startInfo = new(executable)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var (exitCode, stdout, stderr) = BoundedProcess.Run(startInfo);
        return new CliResult(exitCode, stdout + stderr);
    }

    private sealed record ReferenceField(string Bookmark, string Switches);

    private sealed record CliResult(int ExitCode, string Output);

    private sealed class TempRootDirectory : IDisposable
    {
        public TempRootDirectory(string path) => Path = path;

        public string Path
        {
            get;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
