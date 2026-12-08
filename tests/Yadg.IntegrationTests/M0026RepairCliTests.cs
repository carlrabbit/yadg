using System.Diagnostics;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Cli;
using Yadg.Core;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace Yadg.IntegrationTests;

[Collection(CliProcessCollection.Name)]
public sealed class M0026RepairCliTests
{
    [Fact]
    public void Repair_help_and_docx_transaction_preserve_input_support_dry_run_and_repair_idempotently()
    {
        using TemporaryDirectory root = new TemporaryDirectory();
        var help = RunCli(root.Path, "template", "repair", "--help");

        Assert.Equal(0, help.ExitCode);
        Assert.Contains("--dry-run", help.Stdout, StringComparison.Ordinal);
        Assert.Contains("--component", help.Stdout, StringComparison.Ordinal);
        Assert.Empty(help.Stderr);
        File.WriteAllText(Path.Combine(root.Path, "YADG.md"), "not: [valid workspace configuration");

        var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0010", "word-origin.docx");
        var input = Path.Combine(root.Path, "template.docx");

        File.Copy(fixture, input);

        using (var sourceTemplate = WordprocessingDocument.Open(input, true))
        {
            var styles = sourceTemplate.MainDocumentPart!.StyleDefinitionsPart!.Styles!;

            styles.Elements<Style>().Where(style => style.StyleId?.Value == "Heading9").ToList().ForEach(
                style => style.Remove()
            );

            styles.Save();
        }

        var originalBytes = File.ReadAllBytes(input);
        var output = Path.Combine(root.Path, "repaired.docx");
        var result = RunCli(root.Path, "template", "repair", input, "--component", "heading9", "--output", output);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("heading9: selector", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("YadgRepairHeading9", result.Stdout, StringComparison.Ordinal);
        Assert.Empty(result.Stderr);
        Assert.Equal(originalBytes, File.ReadAllBytes(input));

        using (var repaired = WordprocessingDocument.Open(output, false))
        {
            Assert.Contains(
                repaired.MainDocumentPart!.StyleDefinitionsPart!.Styles!.Elements<Style>(),
                style => style.StyleId?.Value == "YadgRepairHeading9"
            );
        }

        var noOp = Path.Combine(root.Path, "no-op.docx");
        var second = RunCli(root.Path, "template", "repair", output, "--component", "heading9", "--output", noOp);

        Assert.Equal(0, second.ExitCode);
        Assert.Contains("no changes required", second.Stdout, StringComparison.Ordinal);
        Assert.Equal(File.ReadAllBytes(output), File.ReadAllBytes(noOp));

        var dryRun = RunCli(root.Path, "template", "repair", input, "--component", "heading9", "--dry-run");

        Assert.Equal(0, dryRun.ExitCode);
        Assert.Contains("dry run", dryRun.Stdout, StringComparison.Ordinal);
        Assert.Equal(originalBytes, File.ReadAllBytes(input));

        Assert.Equal(
            new[] { "YADG.md", "no-op.docx", "repaired.docx", "template.docx" },
            Directory.GetFiles(root.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray()
        );

        var existingBytes = File.ReadAllBytes(noOp);
        var conflict = RunCli(root.Path, "template", "repair", input, "--output", noOp);

        Assert.Equal(2, conflict.ExitCode);
        Assert.Empty(conflict.Stdout);
        Assert.Contains("will not be overwritten", conflict.Stderr, StringComparison.Ordinal);
        Assert.Equal(existingBytes, File.ReadAllBytes(noOp));
    }

    [Fact]
    public void Repair_cancellation_at_precommit_cleans_the_stage_and_preserves_input_and_destination()
    {
        using TemporaryDirectory root = new TemporaryDirectory();
        var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0010", "word-origin.docx");
        var input = Path.Combine(root.Path, "template.docx");

        File.Copy(fixture, input);

        using (var document = WordprocessingDocument.Open(input, true))
        {
            var styles = document.MainDocumentPart!.StyleDefinitionsPart!.Styles!;

            styles.Elements<Style>().Where(style => style.StyleId?.Value == "Heading9").ToList().ForEach(
                style => style.Remove()
            );

            styles.Save();
        }

        var inputBytes = File.ReadAllBytes(input);
        var output = Path.Combine(root.Path, "cancelled.docx");
        int exitCode;
        StringWriter stdout = new StringWriter();
        StringWriter stderr = new StringWriter();
        var previousOut = Console.Out;
        var previousError = Console.Error;
        List<string> checkpoints = new();

        try
        {
            OperationCancellation.TestProbe = boundary =>
            {
                checkpoints.Add(boundary);
                return boundary == "template-repair-commit";
            };

            Console.SetOut(stdout);
            Console.SetError(stderr);
            exitCode = Program.Main(["template", "repair", input, "--component", "heading9", "--output", output]);
        }
        finally
        {
            Console.SetOut(previousOut);
            Console.SetError(previousError);
            OperationCancellation.TestProbe = null;
        }

        Assert.Equal(130, exitCode);
        Assert.Empty(stdout.ToString());
        Assert.Contains("template-repair-commit", stderr.ToString(), StringComparison.Ordinal);
        Assert.Equal(new[] { "template-repair-plan", "template-repair-commit" }, checkpoints);
        Assert.False(File.Exists(output));
        Assert.Equal(inputBytes, File.ReadAllBytes(input));
        Assert.Equal(new[] { "template.docx" }, Directory.GetFiles(root.Path).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Repair_rejects_duplicate_selected_frontmatter_keys_without_publishing_or_changing_input()
    {
        using TemporaryDirectory root = new TemporaryDirectory();
        var input = Path.Combine(root.Path, "duplicate.docx");

        CreateDuplicateSelectorTemplate(input);

        var before = File.ReadAllBytes(input);
        var output = Path.Combine(root.Path, "should-not-exist.docx");
        var result = RunCli(root.Path, "template", "repair", input, "--component", "heading9", "--output", output);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Duplicate style selector lines", result.Stderr, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(input));
        Assert.False(File.Exists(output));
        Assert.Single(Directory.GetFiles(root.Path));
    }

    [Fact]
    public void Repair_cli_creates_a_missing_pptx_prototype_on_a_disposable_application_fixture()
    {
        using TemporaryDirectory root = new TemporaryDirectory();
        var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "powerpoint-origin.pptx");
        var input = Path.Combine(root.Path, "template.pptx");
        var output = Path.Combine(root.Path, "repaired.pptx");

        File.Copy(fixture, input);

        using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(input, true))
        {
            foreach (var slide in document.PresentationPart!.SlideParts)
            {
                foreach (var shape in slide.Slide.Descendants<P.Shape>().Where(
                    candidate => candidate.TextBody?.InnerText.Contains("{{", StringComparison.Ordinal) == true
                ).ToArray())
                    shape.Remove();

                foreach (var frame in slide.Slide.Descendants<P.GraphicFrame>().Where(
                    candidate => candidate.Descendants<A.Text>().Any(
                        text => text.Text.Contains("{{", StringComparison.Ordinal)
                    )
                ).ToArray())
                    frame.Remove();

                slide.Slide.Save();
            }
        }

        var result = RunCli(
            root.Path,
            "template",
            "repair",
            input,
            "--component",
            "prototype",
            "--layout",
            "content",
            "--output",
            output
        );

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Stderr);
        Assert.Contains("native prototype slide added for content", result.Stdout, StringComparison.Ordinal);

        using var repaired = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(output, false);

        var created = Assert.Single(
            repaired.PresentationPart!.SlideParts,
            slide => slide.Slide.Descendants<P.Shape>().Any(shape => shape.TextBody?.InnerText == "{{slide:content}}")
        );

        Assert.Single(created.GetPartsOfType<SlideLayoutPart>());
        Assert.Empty(new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(created.Slide));
    }

    [Fact]
    public void Repair_rejects_an_occupied_missing_pptx_region_without_publishing_or_changing_input()
    {
        using TemporaryDirectory root = new TemporaryDirectory();
        var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "powerpoint-origin.pptx");
        var input = Path.Combine(root.Path, "template.pptx");
        var output = Path.Combine(root.Path, "repaired.pptx");

        File.Copy(fixture, input);

        using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(input, true))
        {
            var slide = document.PresentationPart!.SlideParts.Single(
                item =>
                    item.Slide.Descendants<P.Shape>().Any(shape => shape.TextBody?.InnerText == "{{slide:table}}")
            );

            var table = slide.Slide.Descendants<P.GraphicFrame>().Single(
                frame =>
                    frame.Descendants<A.Text>().Any(text => text.Text == "{{table}}")
            );

            table.Remove();
            slide.Slide.Save();
        }

        var before = File.ReadAllBytes(input);

        var result = RunCli(
            root.Path,
            "template",
            "repair",
            input,
            "--component",
            "region",
            "--layout",
            "table",
            "--columns",
            "4",
            "--output",
            output
        );

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Cannot place missing table region", result.Stderr, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(input));
        Assert.False(File.Exists(output));
        Assert.Equal(new[] { "template.pptx" }, Directory.GetFiles(root.Path).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Unsafe_svg_is_fatal_in_workspace_docx_build_and_preserves_existing_result_in_strict_and_yolo()
    {
        using TemporaryDirectory root = new TemporaryDirectory();
        var initialized = RunCli(root.Path, "init", "--workspace", root.Path);

        Assert.Equal(0, initialized.ExitCode);

        var assetDirectory = Path.Combine(root.Path, "assets");

        Directory.CreateDirectory(assetDirectory);

        File.WriteAllText(
            Path.Combine(assetDirectory, "unsafe.svg"),
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"><script>alert(1)</script></svg>"
        );

        File.WriteAllText(Path.Combine(root.Path, "content.md"), "![Unsafe](assets/unsafe.svg){#local}");
        CreateFigureTemplate(Path.Combine(root.Path, "YadgTemplates", "template.docx"));

        var outputDirectory = Path.Combine(root.Path, "YadgPreWords");

        Directory.CreateDirectory(outputDirectory);

        var priorOutput = Path.Combine(outputDirectory, "template.docx");
        byte[] sentinel = [0x10, 0x20, 0x30, 0x40];

        File.WriteAllBytes(priorOutput, sentinel);

        foreach (var yolo in new[] { false, true })
        {
            List<string> args = ["build", "--workspace", root.Path];

            if (yolo)
                args.Add("--yolo");

            var result = RunCli(root.Path, args.ToArray());

            Assert.Equal(2, result.ExitCode);
            Assert.Contains("YADG-SVG-USER-", result.Stderr, StringComparison.Ordinal);
            Assert.Empty(result.Stdout);
            Assert.Equal(sentinel, File.ReadAllBytes(priorOutput));

            Assert.DoesNotContain(
                Directory.GetDirectories(root.Path),
                directory => Path.GetFileName(directory).StartsWith(".yadg-build-stage-", StringComparison.Ordinal)
            );
        }
    }

    private static void CreateFigureTemplate(string path)
    {
        using var document = WordprocessingDocument.Create(
            path,
            DocumentFormat.OpenXml.WordprocessingDocumentType.Document
        );

        var main = document.AddMainDocumentPart();
        var stylePart = main.AddNewPart<StyleDefinitionsPart>();

        Styles styles = new(
            new Style { Type = StyleValues.Paragraph, StyleId = "Caption" },
            new Style { Type = StyleValues.Table, StyleId = "TableGrid" }
        );

        for (var level = 1; level <= 6; level++)
            styles.AppendChild(new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{level}" });

        stylePart.Styles = styles;
        stylePart.Styles.Save();

        main.Document = new Document(
            new Body(
                new Paragraph(new Run(new Text("{{figure:local}}"))),
                new SectionProperties(new PageSize { Width = 12240, Height = 15840 })
            )
        );

        main.Document.Save();
    }

    private static void CreateDuplicateSelectorTemplate(string path)
    {
        using var document = WordprocessingDocument.Create(
            path,
            DocumentFormat.OpenXml.WordprocessingDocumentType.Document
        );

        var main = document.AddMainDocumentPart();
        var stylePart = main.AddNewPart<StyleDefinitionsPart>();
        Styles styles = new();

        for (var level = 1; level <= 8; level++)
            styles.AppendChild(new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{level}" });

        stylePart.Styles = styles;
        stylePart.Styles.Save();

        main.Document = new Document(
            new Body(
                new Paragraph(new Run(new Text("{{yadg:frontmatter}}"))),
                new Paragraph(new Run(new Text("version: 1"))),
                new Paragraph(new Run(new Text("styles:"))),
                new Paragraph(new Run(new Text("  headings:"))),
                new Paragraph(new Run(new Text("    9: MissingSelector"))),
                new Paragraph(new Run(new Text("    9: AnotherSelector"))),
                new Paragraph(new Run(new Text("{{/yadg:frontmatter}}"))),
                new SectionProperties(new PageSize { Width = 12240, Height = 15840 })
            )
        );

        main.Document.Save();
    }

    private static (int ExitCode, string Stdout, string Stderr) RunCli(string workingDirectory, params string[] args)
    {
        ProcessStartInfo info = new(Path.Combine(AppContext.BaseDirectory, "yadg.exe"))
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        foreach (var argument in args)
            info.ArgumentList.Add(argument);

        return BoundedProcess.Run(info);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Yadg.slnx")))
                return directory.FullName;

        throw new DirectoryNotFoundException("Repository root containing Yadg.slnx was not found.");
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("yadg-m0026-repair-cli-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
