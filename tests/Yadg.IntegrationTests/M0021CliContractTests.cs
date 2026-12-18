using System.Diagnostics;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;

namespace Yadg.IntegrationTests;

/// <summary>M0021 A1 CLI contract: real process streams, exit classes, configuration isolation, help/version and cooperative cancellation.</summary>
[Collection(CliProcessCollection.Name)]
public sealed class M0021CliContractTests
{
    private const string Semantic = "flowchart LR\n  A[Plan] --> B[Build]";

    [Fact]
    public void Version_is_the_only_stdout_result_and_succeeds()
    {
        var result = RunCli(Path.GetTempPath(), "--version");

        Assert.Equal(0, result.ExitCode);
        Assert.False(string.IsNullOrWhiteSpace(result.Stdout));
        Assert.Equal(string.Empty, result.Stderr);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("check --help")]
    [InlineData("presentation build --help")]
    public void Help_is_a_successful_stdout_surface_that_loads_no_workspace(string arguments)
    {
        using TemporaryDirectory empty = new();
        var result = RunCli(empty.Path, arguments.Split(' '));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Description", result.Stdout, StringComparison.Ordinal);
        Assert.Equal(string.Empty, result.Stderr);
        Assert.Empty(Directory.EnumerateFileSystemEntries(empty.Path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("bogus")]
    [InlineData("check --nope")]
    public void Invalid_invocations_exit_one_and_keep_help_off_stdout(string arguments)
    {
        using TemporaryDirectory empty = new();
        var result = RunCli(empty.Path, arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(string.Empty, result.Stdout);
        Assert.Contains("YADG-CLI-002", result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Operation_failure_reports_on_stderr_without_a_success_or_invalid_summary_on_stdout()
    {
        using TemporaryDirectory workspace = new();

        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg: [broken\n---\n");

        var result = RunCli(workspace.Path, "check", "--workspace", workspace.Path);

        Assert.Equal(2, result.ExitCode);
        Assert.Equal(string.Empty, result.Stdout);
        Assert.Contains("check: invalid", result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Successful_yolo_recovery_exits_zero_and_reports_its_degradation_on_stderr()
    {
        using TemporaryDirectory workspace = new();

        File.WriteAllText(
            Path.Combine(workspace.Path, "content.md"),
            "# Intro {#intro}\n\n![Missing](images/missing.png){#missing}\n"
        );

        CreateDocxTemplate(Path.Combine(workspace.Path, "YadgTemplates", "report.docx"), "{{content:intro}}", null);
        WriteConfig(workspace.Path, ("report", "YadgTemplates/report.docx", "content.md", "report.docx"));
        Assert.Equal(2, RunCli(workspace.Path, "check", "--workspace", workspace.Path).ExitCode);

        var yolo = RunCli(workspace.Path, "check", "--yolo", "--workspace", workspace.Path);

        Assert.Equal(0, yolo.ExitCode);
        Assert.Contains("YADG-YOLO-FIGURE-001", yolo.Stderr, StringComparison.Ordinal);
        Assert.Contains("check: valid", yolo.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void Fatal_explicit_diagramforge_failure_in_yolo_exits_two_without_a_placeholder()
    {
        using TemporaryDirectory workspace = new();

        File.WriteAllText(
            Path.Combine(workspace.Path, "YADG.md"),
            "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"report\",\"template\":\"YadgTemplates/report.docx\",\"sources\":[\"content.md\"],\"output\":\"report.docx\"}]}}\n---\n"
        );

        CreateDocxTemplate(Path.Combine(workspace.Path, "YadgTemplates", "report.docx"), "{{content:intro}}", null);

        File.WriteAllText(
            Path.Combine(workspace.Path, "content.md"),
            "# Intro {#intro}\n\n```diagramforge {#bad}\nnot native DiagramForge\n```\n"
        );

        var result = RunCli(workspace.Path, "check", "--yolo", "--workspace", workspace.Path);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("YADG-DIAGRAMFORGE-003", result.Stderr, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("presentation check --id deck --all")]
    [InlineData("presentation check --workspace . --config authoring.json")]
    [InlineData("presentation check --template t.pptx --source s.md --output result.pptx")]
    [InlineData("render --renderer word --renderer-path soffice.exe")]
    public void Forbidden_option_combinations_are_invalid_invocations(string arguments)
    {
        using TemporaryDirectory workspace = new();
        var result = RunCli(workspace.Path, arguments.Split(' '));

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(string.Empty, result.Stdout);
        Assert.Contains("YADG-", result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Direct_config_is_the_only_configuration_beside_a_malformed_ambient_workspace_marker()
    {
        using TemporaryDirectory workspace = new();

        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg: [broken\n---\n");
        File.WriteAllText(Path.Combine(workspace.Path, "authoring.json"), "{\"version\":2}");
        File.WriteAllText(Path.Combine(workspace.Path, "deck.md"), "# Title {#content}\n\nHello.");

        var template = FixturePath("m0018", "impress-origin.pptx");

        var check = RunCli(
            workspace.Path,
            "presentation",
            "check",
            "--template",
            template,
            "--source",
            "deck.md",
            "--config",
            "authoring.json"
        );

        Assert.Equal(0, check.ExitCode);

        var build = RunCli(
            workspace.Path,
            "presentation",
            "build",
            "--template",
            template,
            "--source",
            "deck.md",
            "--output",
            "direct.pptx",
            "--config",
            "authoring.json"
        );

        Assert.Equal(0, build.ExitCode);
        Assert.True(File.Exists(Path.Combine(workspace.Path, "direct.pptx")));
    }

    [Fact]
    public void Explicit_publish_destination_overrides_configuration_without_reading_authoring_inputs()
    {
        using TemporaryDirectory workspace = new();

        WriteConfig(workspace.Path, [("final", "missing.docx", "unread.md", "final.docx")], "./Configured");

        var words = Path.Combine(workspace.Path, "YadgWords");

        Directory.CreateDirectory(words);
        File.WriteAllText(Path.Combine(words, "final.docx"), "finalized");

        var delivery = Path.Combine(workspace.Path, "Delivery");

        Directory.CreateDirectory(delivery);
        File.WriteAllText(Path.Combine(delivery, "unrelated.txt"), "keep");

        var result = RunCli(workspace.Path, "publish", "--workspace", workspace.Path, "--publish-path", "Delivery");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("finalized", File.ReadAllText(Path.Combine(delivery, "final.docx")));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(delivery, "unrelated.txt")));
        Assert.False(Directory.Exists(Path.Combine(workspace.Path, "Configured")));
    }

    [Fact]
    public void Cancellation_at_a_docx_commit_boundary_exits_130_and_preserves_previous_outputs()
    {
        using TemporaryDirectory workspace = new();

        WriteConfig(workspace.Path, ("report", "YadgTemplates/report.docx", "content.md", "report.docx"));

        File.WriteAllText(
            Path.Combine(workspace.Path, "content.md"),
            "# Architecture {#architecture}\n\n```diagramforge {#flow}\n" + Semantic + "\n```\n"
        );

        CreateDocxTemplate(
            Path.Combine(workspace.Path, "YadgTemplates", "report.docx"),
            "{{content:architecture}}",
            "{{figure:flow}}"
        );

        Assert.Equal(0, RunInProcess(null, "build", "--workspace", workspace.Path));

        var output = Path.Combine(workspace.Path, "YadgPreWords", "report.docx");
        var previous = File.ReadAllBytes(output);

        File.WriteAllText(
            Path.Combine(workspace.Path, "content.md"),
            "# Architecture {#architecture}\n\nChanged prose.\n\n```diagramforge {#flow}\n" + Semantic + "\n```\n"
        );

        var exit = RunInProcess(name => name == "docx-commit", "build", "--workspace", workspace.Path);

        Assert.Equal(130, exit);
        Assert.Equal(previous, File.ReadAllBytes(output));
    }

    [Fact]
    public void Cancellation_stops_before_later_units_and_keeps_committed_publish_siblings()
    {
        using TemporaryDirectory workspace = new();

        File.WriteAllText(
            Path.Combine(workspace.Path, "YADG.md"),
            "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"a\",\"template\":\"a.docx\",\"sources\":[\"a.md\"],\"output\":\"a.docx\"},{\"id\":\"b\",\"template\":\"b.docx\",\"sources\":[\"b.md\"],\"output\":\"b.docx\"}]}}\n---\n"
        );

        var words = Path.Combine(workspace.Path, "YadgWords");

        Directory.CreateDirectory(words);
        File.WriteAllText(Path.Combine(words, "a.docx"), "a");
        File.WriteAllText(Path.Combine(words, "b.docx"), "b");

        var destination = Path.Combine(workspace.Path, "Out");

        int seen = 0;

        var exit = RunInProcess(
            name =>
            {
                if (name != "publish-unit")
                {
                    return false;
                }

                seen++;
                return seen == 2;
            },
            "publish",
            "--workspace",
            workspace.Path,
            "--publish-path",
            destination
        );

        Assert.Equal(130, exit);
        Assert.Equal(2, seen);
        Assert.True(File.Exists(Path.Combine(destination, "a.docx")));
        Assert.False(File.Exists(Path.Combine(destination, "b.docx")));
    }

    [Fact]
    public void Cancellation_before_a_selected_deck_commit_keeps_the_previous_deck_bytes()
    {
        using TemporaryDirectory workspace = new();
        var templateDirectory = Path.Combine(workspace.Path, "YadgTemplates");

        Directory.CreateDirectory(templateDirectory);
        File.Copy(FixturePath("m0018", "impress-origin.pptx"), Path.Combine(templateDirectory, "template.pptx"));
        File.WriteAllText(Path.Combine(workspace.Path, "deck.md"), "# Title {#content}\n\nHello.");

        File.WriteAllText(
            Path.Combine(workspace.Path, "YADG.md"),
            "---\n{\"version\":2,\"presentation\":{\"artifacts\":[{\"id\":\"deck\",\"template\":\"YadgTemplates/template.pptx\",\"sources\":[\"deck.md\"],\"output\":\"deck.pptx\"}]}}\n---\n"
        );

        Assert.Equal(0, RunInProcess(null, "presentation", "build", "--id", "deck", "--workspace", workspace.Path));

        var output = Path.Combine(workspace.Path, "YadgPresentations", "deck.pptx");
        var previous = File.ReadAllBytes(output);

        var exit = RunInProcess(
            name => name == "presentation-commit",
            "presentation",
            "build",
            "--id",
            "deck",
            "--workspace",
            workspace.Path
        );

        Assert.Equal(130, exit);
        Assert.Equal(previous, File.ReadAllBytes(output));
    }

    [Fact]
    public void Workspace_check_cancellation_exits_130_and_a_later_in_process_invocation_is_not_cancelled()
    {
        using TemporaryDirectory workspace = new();

        File.WriteAllText(Path.Combine(workspace.Path, "content.md"), "# Architecture {#architecture}\n\nHello.");
        CreateDocxTemplate(Path.Combine(workspace.Path, "YadgTemplates", "a.docx"), "{{content:architecture}}", null);
        CreateDocxTemplate(Path.Combine(workspace.Path, "YadgTemplates", "b.docx"), "{{content:architecture}}", null);

        WriteConfig(
            workspace.Path,
            ("a", "YadgTemplates/a.docx", "content.md", "a.docx"),
            ("b", "YadgTemplates/b.docx", "content.md", "b.docx")
        );

        File.WriteAllText(Path.Combine(workspace.Path, "a.md"), "# A {#architecture}\n\nHello.");
        File.WriteAllText(Path.Combine(workspace.Path, "b.md"), "# B {#architecture}\n\nHello.");

        File.WriteAllText(
            Path.Combine(workspace.Path, "YADG.md"),
            "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"a\",\"template\":\"YadgTemplates/a.docx\",\"sources\":[\"a.md\"],\"output\":\"a.docx\"},{\"id\":\"b\",\"template\":\"YadgTemplates/b.docx\",\"sources\":[\"b.md\"],\"output\":\"b.docx\"}]}}\n---\n"
        );

        try
        {
            // The first invocation acknowledges a production request at the first template boundary; the next template is never checked.
            int checks = 0;

            var first = RunInProcess(
                name =>
                {
                    if (name != "check-template")
                    {
                        return false;
                    }

                    checks++;

                    if (checks == 1)
                    {
                        OperationCancellation.Request();
                    }

                    return false;
                },
                "check",
                "--workspace",
                workspace.Path
            );

            Assert.Equal(130, first);
            Assert.Equal(1, checks);

            // A successive invocation in the same process resets the production request and runs to completion.
            Assert.Equal(0, RunInProcess(null, "check", "--workspace", workspace.Path));
        }
        finally
        {
            OperationCancellation.Reset();
        }
    }

    [Theory]
    [InlineData("libreoffice", "renderer-document")]
    [InlineData("libreoffice", "result-set-commit")]
    [InlineData("word", "renderer-document")]
    [InlineData("word", "result-set-commit")]
    public void Strict_render_cancellation_at_a_safe_boundary_exits_130_and_keeps_previous_outputs(string renderer, string boundary)
    {
        using TemporaryDirectory workspace = new();
        var words = Path.Combine(workspace.Path, "YadgWords");
        var pdfs = Path.Combine(workspace.Path, "YadgPdfs");

        Directory.CreateDirectory(words);
        Directory.CreateDirectory(pdfs);
        File.WriteAllText(Path.Combine(words, "previous.docx"), "previous-docx");
        File.WriteAllText(Path.Combine(pdfs, "previous.pdf"), "previous-pdf");
        CopyRenderInputs(workspace.Path);

        var arguments = renderer == "word"
            ? new[] { "render", "--renderer", renderer, "--workspace", workspace.Path }
            : new[] {
                "render",
                "--renderer",
                renderer,
                "--renderer-path",
                LibreOfficePath(),
                "--workspace",
                workspace.Path
            };

        var exit = RunInProcessCaptured(name => name == boundary, out var output, arguments);

        // The actual CLI output is part of the failure message, so an unexpected exit names its renderer diagnostic.
        Assert.True(
            exit == 130,
            $"Expected exit 130 at boundary '{boundary}', got {exit}. CLI output:{Environment.NewLine}{output}"
        );

        // Previous DOCX and PDF result sets are byte-identical and no new result set was committed.
        Assert.Equal(new[] { "previous.docx" }, Directory.GetFiles(words).Select(Path.GetFileName));
        Assert.Equal("previous-docx", File.ReadAllText(Path.Combine(words, "previous.docx")));
        Assert.Equal(new[] { "previous.pdf" }, Directory.GetFiles(pdfs).Select(Path.GetFileName));
        Assert.Equal("previous-pdf", File.ReadAllText(Path.Combine(pdfs, "previous.pdf")));
    }

    [Theory]
    [InlineData("renderer-document")]
    [InlineData("result-set-commit")]
    public void Yolo_render_cancellation_exits_130_without_fallback_and_keeps_previous_outputs(string boundary)
    {
        using TemporaryDirectory workspace = new();
        var words = Path.Combine(workspace.Path, "YadgWords");
        var pdfs = Path.Combine(workspace.Path, "YadgPdfs");

        Directory.CreateDirectory(words);
        Directory.CreateDirectory(pdfs);
        File.WriteAllText(Path.Combine(words, "previous.docx"), "previous-docx");
        File.WriteAllText(Path.Combine(pdfs, "previous.pdf"), "previous-pdf");
        CopyRenderInputs(workspace.Path);

        int seen = 0;
        List<string> boundaries = new();

        var exit = RunInProcess(name =>
        {
            boundaries.Add(name);

            if (name != boundary)
            {
                return false;
            }

            // Acknowledge at the second occurrence: the second document, or the second commit (the isolated staging commit is first, the real-workspace replacement second).
            seen++;
            return seen == 2;
        }, "render", "--yolo", "--renderer-path", LibreOfficePath(), "--workspace", workspace.Path);

        Assert.Equal(130, exit);
        // The acknowledged request stops the first renderer: no fallback boundary and no alternate renderer's documents are reached.
        Assert.DoesNotContain("renderer-fallback", boundaries);

        // Both LibreOffice documents, the isolated staging commit and then the real-workspace commit are reached in that order.
        var expected = boundary == "renderer-document"
            ? new[] {
                "document-render-input",
                "document-render-input",
                "document-render",
                "renderer-document",
                "renderer-document"
            }
            : new[] {
                "document-render-input",
                "document-render-input",
                "document-render",
                "renderer-document",
                "renderer-document",
                "result-set-commit",
                "document-render-commit",
                "result-set-commit"
            };

        Assert.Equal(expected, boundaries);
        // The real-workspace commit (or its checkpoint) is the only boundary that could replace results: previous DOCX and PDF bytes remain.
        Assert.Equal(new[] { "previous.docx" }, Directory.GetFiles(words).Select(Path.GetFileName));
        Assert.Equal("previous-docx", File.ReadAllText(Path.Combine(words, "previous.docx")));
        Assert.Equal(new[] { "previous.pdf" }, Directory.GetFiles(pdfs).Select(Path.GetFileName));
        Assert.Equal("previous-pdf", File.ReadAllText(Path.Combine(pdfs, "previous.pdf")));
        // Owned YOLO staging is removed on acknowledgement.
        Assert.Empty(Directory.EnumerateDirectories(workspace.Path, ".yadg-yolo-stage-*"));
    }

    [Fact]
    public void Debug_cancellation_help_is_a_successful_stdout_surface_that_waits_for_nothing()
    {
        using TemporaryDirectory empty = new();
        var root = RunCli(empty.Path, "debug", "--help");
        var leaf = RunCli(empty.Path, "debug", "cancellation", "--help");

        Assert.Equal(0, root.ExitCode);
        Assert.Equal(0, leaf.ExitCode);
        Assert.Contains("cancellation", root.Stdout, StringComparison.Ordinal);
        Assert.Contains("130", leaf.Stdout + leaf.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("READY_FOR_CANCELLATION", root.Stderr + leaf.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Debug_cancellation_acknowledged_at_its_checkpoint_exits_130_without_waiting()
=> Assert.Equal(130, RunInProcess(name => name == "debug-cancellation", "debug", "cancellation"));

    private static string LibreOfficePath() => Environment.GetEnvironmentVariable("YADG_LIBREOFFICE_PATH") ?? @"C:\Program Files\LibreOffice\program\soffice.com";

    /// <summary>Authors two real DOCX inputs through the CLI, as the product does, so renderers receive authored PreWords.</summary>
    private static void CopyRenderInputs(string workspaceRoot)
    {
        File.WriteAllText(
            Path.Combine(workspaceRoot, "YADG.md"),
            "---\n{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"a\",\"template\":\"YadgTemplates/a.docx\",\"sources\":[\"content.md\"],\"output\":\"a.docx\"},{\"id\":\"b\",\"template\":\"YadgTemplates/b.docx\",\"sources\":[\"content.md\"],\"output\":\"b.docx\"}]}}\n---\n"
        );

        File.WriteAllText(Path.Combine(workspaceRoot, "content.md"), "# Architecture {#architecture}\n\nHello.");
        CreateDocxTemplate(Path.Combine(workspaceRoot, "YadgTemplates", "a.docx"), "{{content:architecture}}", null);
        CreateDocxTemplate(Path.Combine(workspaceRoot, "YadgTemplates", "b.docx"), "{{content:architecture}}", null);
        Assert.Equal(0, RunInProcess(null, "build", "--workspace", workspaceRoot));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(workspaceRoot, "YadgPreWords"), "*.docx").Length);
    }

    private static void WriteConfig(string root, params (string Id, string Template, string Source, string Output)[] artifacts) =>
        WriteConfig(root, artifacts, null);

    private static void WriteConfig(
        string root,
        (string Id, string Template, string Source, string Output)[] artifacts,
        string? publishPath
    )
    {
        Dictionary<string, object?> document = new Dictionary<string, object?>
        {
            ["artifacts"] = artifacts.Select(
                item => new { id = item.Id, template = item.Template, sources = new[] { item.Source }, output = item.Output }
            ).ToArray()
        };

        if (publishPath is not null)
            document["publish"] = new
            {
                path = publishPath
            };

        var json = JsonSerializer.Serialize(
            new
            {
                version = 2,
                document
            }
        );

        File.WriteAllText(Path.Combine(root, "YADG.md"), "---\n" + json + "\n---\n");
    }

    /// <summary>
    /// Runs the CLI in this process. The probe is scoped to the current execution context, so other tests are not affected.
    /// No working directory is changed; every in-process invocation passes an absolute workspace.
    /// </summary>
    // Captures the console output of an in-process run and restores the previous writers. Used where the output is evidence.
    private static int RunInProcessCaptured(
        Func<string, bool>? probe,
        out string output,
        params string[] args
    )
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using StringWriter captured = new();

        try
        {
            Console.SetOut(captured);
            Console.SetError(captured);

            var exit = RunInProcess(probe, args);

            output = captured.ToString();
            return exit;
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    private static int RunInProcess(Func<string, bool>? probe, params string[] args)
    {
        var previousProbe = OperationCancellation.TestProbe;

        try
        {
            OperationCancellation.TestProbe = probe;
            return Yadg.Cli.Program.Main(args);
        }
        finally
        {
            OperationCancellation.TestProbe = previousProbe;
        }
    }

    private static CliResult RunCli(string workingDirectory, params string[] args)
    {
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
        return new(exitCode, output, error);
    }

    private static string FixturePath(params string[] parts) =>
        Path.Combine(FindRepositoryRoot(), "tests", "fixtures", Path.Combine(parts));

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null && !File.Exists(Path.Combine(current.FullName, "Yadg.slnx")))
        {
            current = current.Parent;
        }

        return current?.FullName ?? throw new InvalidOperationException("Cannot locate repository root.");
    }

    private static void CreateDocxTemplate(
        string path,
        string contentTag,
        string? figureTag
    )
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
                    new Run(new Text(contentTag))
                ),
                new Paragraph(new Run(new Text(figureTag ?? "Figure-free template"))),
                new Paragraph(new Run(new Text("Unrelated template content"))),
                new SectionProperties(
                    new PageSize { Width = 12240, Height = 15840 },
                    new PageMargin { Top = 1440, Bottom = 1440, Left = 1440, Right = 1440 }
                )
            )
        );

        main.Document.Save();
    }

    private sealed record CliResult(
        int ExitCode,
        string Stdout,
        string Stderr
    );

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "yadg-m0021-cli-" + Guid.NewGuid().ToString("N")
            );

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
