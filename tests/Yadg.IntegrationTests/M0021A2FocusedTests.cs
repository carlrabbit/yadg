using Yadg.Core;
using Yadg.Presentation;
using Yadg.Renderer;

namespace Yadg.IntegrationTests;

/// <summary>M0021 A2 corrections: generated SVG validation, source-located native diagnostics and bounded cancellation seams.</summary>
public sealed class M0021A2FocusedTests
{
    private const string Semantic = "flowchart LR\n  A[Plan] --> B[Build]\n  B --> C{Review}\n  C -->|approve| D[Release]";

    private const string SvgOpen = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\" viewBox=\"";

    [Theory]
    [InlineData("invalid 0 0 100 100")]
    [InlineData("0 0 100")]
    [InlineData("0 0 100 100 200")]
    [InlineData("0 0 0 100")]
    [InlineData("0 0 -1 100")]
    [InlineData("0 0 NaN 100")]
    [InlineData("0 0 1e400 100")]
    [InlineData("0 0 100 100x")]
    [InlineData("0 0 100 100,")]
    public void Malformed_or_nonpositive_viewBox_is_rejected(string viewBox)
    {
        var result = DiagramForgeSvgValidator.Validate(
            SvgOpen + viewBox + "\"><rect width=\"10\" height=\"10\"/></svg>"
        );

        Assert.False(result.IsValid, viewBox);
        Assert.Null(result.Dimensions);
    }

    [Theory]
    [InlineData("0 0 100 100")]
    [InlineData("-10 -5 100.5 1e2")]
    [InlineData("0,0,100,100")]
    [InlineData("  0 , 0 100   100  ")]
    public void Valid_viewBox_forms_are_accepted_with_their_origins_preserved(string viewBox)
    {
        var result = DiagramForgeSvgValidator.Validate(
            SvgOpen + viewBox + "\"><rect width=\"10\" height=\"10\"/></svg>"
        );

        Assert.True(result.IsValid, result.Error);
        Assert.Equal(100, result.Dimensions!.Width);
        Assert.Equal(100, result.Dimensions.Height);
    }

    [Theory]
    [InlineData("<?xml-stylesheet href=\"https://example.invalid/site.css\" type=\"text/css\"?>")]
    [InlineData("<?xml-stylesheet href=\"local.css\" type=\"text/css\"?>")]
    public void Processing_instructions_are_rejected_before_or_inside_the_svg(string instruction)
    {
        var before = "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + instruction + SvgOpen + "0 0 100 100\"><rect width=\"10\" height=\"10\"/></svg>";
        var inside = "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + SvgOpen + "0 0 100 100\">" + instruction + "<rect width=\"10\" height=\"10\"/></svg>";

        Assert.False(DiagramForgeSvgValidator.Validate(before).IsValid);
        Assert.False(DiagramForgeSvgValidator.Validate(inside).IsValid);
    }

    [Fact]
    public void Ordinary_xml_declaration_and_native_local_features_remain_accepted()
    {
        var native = DiagramForgeAdapter.Render(Semantic, null, "figures.md:1", "flow").Svg!;

        Assert.StartsWith("<svg", native, StringComparison.Ordinal);
        Assert.Contains("marker", native, StringComparison.OrdinalIgnoreCase);
        Assert.True(DiagramForgeSvgValidator.Validate("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + native).IsValid);

        var local = "<?xml version=\"1.0\"?>" + SvgOpen + "0 0 10 10\"><defs><marker id=\"arrow\"><path d=\"M0 0\"/></marker></defs><path d=\"M0 0 L5 5\" marker-end=\"url(#arrow)\" fill=\"url(#arrow)\"/><use href=\"#arrow\"/></svg>";

        Assert.True(DiagramForgeSvgValidator.Validate(local).IsValid);
    }

    [Fact]
    public void Docx_native_failure_names_the_real_file_and_opening_fence_line()
    {
        string markdown = "# Architecture {#architecture}\n\nIntro paragraph.\n\n```diagramforge {#flow}\nnot native DiagramForge source\n```\n";
        var fenceLine = FenceLine(markdown);
        var parsed = MarkdownDocumentParser.Parse(markdown, "content.md");
        List<Diagnostic> diagnostics = new List<Diagnostic>();
        var document = MarkdownDocumentParser.Merge(new[] { ("content.md", parsed) }, diagnostics);
        var rendered = DiagramForgeAdapter.RenderFigures(document, null, diagnostics);

        var failure = Assert.Single(diagnostics, d => d.Code == DiagramForgeAdapter.RenderFailureCode);

        Assert.True(failure.IsError);
        Assert.Equal($"content.md:{fenceLine}", failure.Location);
        Assert.Contains("'flow'", failure.Message, StringComparison.Ordinal);
        Assert.Equal(fenceLine, document.Figures["flow"].SourceLine);
        Assert.Equal("content.md", document.Figures["flow"].SourcePath);
        Assert.Null(rendered.Figures["flow"].GeneratedSvg);
    }

    [Fact]
    public void Docx_native_warning_names_the_real_file_and_opening_fence_line_and_keeps_the_figure()
    {
        string markdown = "# Architecture {#architecture}\n\nIntro paragraph.\n\n```diagramforge {#icons}\nflowchart LR\n  A[icon:heroicons:server-stack Server] --> B\n```\n";
        var fenceLine = FenceLine(markdown);
        List<Diagnostic> diagnostics = new List<Diagnostic>();

        var document = MarkdownDocumentParser.Merge(
            new[] { ("content.md", MarkdownDocumentParser.Parse(markdown, "content.md")) },
            diagnostics
        );

        var rendered = DiagramForgeAdapter.RenderFigures(document, null, diagnostics);

        var warning = Assert.Single(diagnostics, d => d.Code == DiagramForgeAdapter.WarningCode);

        Assert.False(warning.IsError);
        Assert.Equal($"content.md:{fenceLine}", warning.Location);
        Assert.Contains("'icons'", warning.Message, StringComparison.Ordinal);
        Assert.NotNull(rendered.Figures["icons"].GeneratedSvg);
        Assert.DoesNotContain(diagnostics, d => d.IsError);
    }

    [Fact]
    public void Pptx_native_failure_names_the_real_file_and_opening_fence_line()
    {
        string text = "# Release flow {#text-image}\n\n## Notes {#text}\n\nSemantic flow.\n\n## Picture {#image}\n\n```diagramforge {#flow}\nnot native DiagramForge source\n```\n";
        var fenceLine = FenceLine(text);
        using TemporaryDirectory directory = new TemporaryDirectory();

        var analysis = PresentationAuthoring.Analyze(
            FixturePath("m0018", "powerpoint-origin.pptx"),
            new[] { new PresentationSource("deck.md", text) },
            directory.Path
        );

        var failure = Assert.Single(analysis.Diagnostics, d => d.Code == DiagramForgeAdapter.RenderFailureCode);

        Assert.True(failure.IsError);
        Assert.Equal($"deck.md:{fenceLine}", failure.Location);
        Assert.Contains("'flow'", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Pptx_valid_native_source_on_a_later_line_still_resolves_to_a_contained_picture()
    {
        var text = "# Release flow {#text-image}\n\n## Notes {#text}\n\nSemantic flow.\n\n## Picture {#image}\n\n```diagramforge {#flow}\n" + Semantic + "\n```\n";
        using TemporaryDirectory directory = new TemporaryDirectory();

        var analysis = PresentationAuthoring.Analyze(
            FixturePath("m0018", "powerpoint-origin.pptx"),
            new[] { new PresentationSource("deck.md", text) },
            directory.Path
        );

        Assert.DoesNotContain(analysis.Diagnostics, d => d.IsError);
    }

    [Fact]
    public void Pptx_native_warning_names_the_real_file_and_opening_fence_line_and_keeps_the_picture()
    {
        string text = "# Release flow {#text-image}\n\n## Notes {#text}\n\nSemantic flow.\n\n## Picture {#image}\n\n```diagramforge {#icons}\nflowchart LR\n  A[icon:heroicons:server-stack Server] --> B\n```\n";
        var fenceLine = FenceLine(text);
        using TemporaryDirectory directory = new TemporaryDirectory();

        var analysis = PresentationAuthoring.Analyze(
            FixturePath("m0018", "powerpoint-origin.pptx"),
            new[] { new PresentationSource("deck.md", text) },
            directory.Path
        );

        var warning = Assert.Single(analysis.Diagnostics, d => d.Code == DiagramForgeAdapter.WarningCode);

        Assert.False(warning.IsError);
        Assert.Equal($"deck.md:{fenceLine}", warning.Location);
        Assert.Contains("'icons'", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(analysis.Diagnostics, d => d.IsError);
    }

    [Fact]
    public void Result_set_commit_with_pdfs_cancelled_before_replacement_keeps_previous_docx_and_pdf_bytes()
    {
        using TemporaryDirectory workspace = new TemporaryDirectory();
        var words = Path.Combine(workspace.Path, "YadgWords");
        var pdfs = Path.Combine(workspace.Path, "YadgPdfs");
        var stagedWords = Path.Combine(workspace.Path, "staged-words");
        var stagedPdfs = Path.Combine(workspace.Path, "staged-pdfs");

        foreach (var directory in new[] { words, pdfs, stagedWords, stagedPdfs })
            Directory.CreateDirectory(directory);

        File.WriteAllText(Path.Combine(words, "previous.docx"), "previous-docx");
        File.WriteAllText(Path.Combine(pdfs, "previous.pdf"), "previous-pdf");
        File.WriteAllText(Path.Combine(stagedWords, "next.docx"), "next-docx");
        File.WriteAllText(Path.Combine(stagedPdfs, "next.pdf"), "next-pdf");

        var previous = OperationCancellation.TestProbe;

        try
        {
            OperationCancellation.TestProbe = boundary => boundary == "result-set-commit";

            Assert.Throws<OperationCancelledException>(
                () => FinalizedOutputCommit.Commit(workspace.Path, stagedWords, stagedPdfs)
            );
        }
        finally
        {
            OperationCancellation.TestProbe = previous;
        }

        Assert.Equal("previous-docx", File.ReadAllText(Path.Combine(words, "previous.docx")));
        Assert.Equal("previous-pdf", File.ReadAllText(Path.Combine(pdfs, "previous.pdf")));
        Assert.False(File.Exists(Path.Combine(words, "next.docx")));
        Assert.False(File.Exists(Path.Combine(pdfs, "next.pdf")));
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Path, ".yadg-render-commit-*"));
    }

    private static int FenceLine(string text)
    {
        var lines = text.Split('\n');
        var index = Array.FindIndex(lines, line => line.StartsWith("```diagramforge", StringComparison.Ordinal));

        Assert.True(index >= 0, "fixture markdown has no diagramforge fence");
        return index + 1;
    }

    private static string FixturePath(params string[] parts) =>
        Path.Combine(FindRepositoryRoot(), "tests", "fixtures", Path.Combine(parts));

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null && !File.Exists(Path.Combine(current.FullName, "Yadg.slnx")))
            current = current.Parent;

        return current?.FullName ?? throw new InvalidOperationException("Cannot locate repository root.");
    }

    [Fact]
    public void Result_set_commit_cancelled_before_replacement_keeps_the_previous_outputs()
    {
        using TemporaryDirectory workspace = new TemporaryDirectory();
        var words = Path.Combine(workspace.Path, "YadgWords");
        var stagedWords = Path.Combine(workspace.Path, "staged-words");

        Directory.CreateDirectory(words);
        Directory.CreateDirectory(stagedWords);
        File.WriteAllText(Path.Combine(words, "previous.docx"), "previous");
        File.WriteAllText(Path.Combine(stagedWords, "next.docx"), "next");

        var previous = OperationCancellation.TestProbe;

        try
        {
            OperationCancellation.TestProbe = boundary => boundary == "result-set-commit";

            Assert.Throws<OperationCancelledException>(
                () => FinalizedOutputCommit.Commit(workspace.Path, stagedWords, null)
            );
        }
        finally
        {
            OperationCancellation.TestProbe = previous;
        }

        Assert.Equal("previous", File.ReadAllText(Path.Combine(words, "previous.docx")));
        Assert.False(File.Exists(Path.Combine(words, "next.docx")));
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Path, ".yadg-render-commit-*"));
    }

    [Fact]
    public void Publication_cancelled_after_staging_and_before_replacement_keeps_destination_and_leaves_no_temp()
    {
        using TemporaryDirectory workspace = new TemporaryDirectory();
        var words = Path.Combine(workspace.Path, "YadgWords");

        Directory.CreateDirectory(words);
        File.WriteAllText(Path.Combine(words, "a.docx"), "new-a");
        File.WriteAllText(Path.Combine(words, "b.docx"), "new-b");

        var destination = Path.Combine(workspace.Path, "Out");

        Directory.CreateDirectory(destination);
        File.WriteAllText(Path.Combine(destination, "b.docx"), "previous-b");

        var previous = OperationCancellation.TestProbe;
        int seen = 0;

        try
        {
            // Boundary order is per file: copy of a.docx replaces it, then b.docx is staged and the request is acknowledged before b's replacement.
            OperationCancellation.TestProbe = boundary => boundary == "publish-replace" && ++seen == 2;
            Assert.Throws<OperationCancelledException>(() => Publisher.Publish(workspace.Path, destination, null));
        }
        finally
        {
            OperationCancellation.TestProbe = previous;
        }

        Assert.Equal("new-a", File.ReadAllText(Path.Combine(destination, "a.docx")));
        Assert.Equal("previous-b", File.ReadAllText(Path.Combine(destination, "b.docx")));
        Assert.Empty(Directory.EnumerateFiles(destination, ".yadg-publish-*"));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yadg-m0021-a2-" + Guid.NewGuid().ToString("N"));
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
