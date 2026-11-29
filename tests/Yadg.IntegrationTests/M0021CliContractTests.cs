using System.Diagnostics;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;

namespace Yadg.IntegrationTests;

/// <summary>M0021 A1 CLI contract: real process streams, exit classes, configuration isolation, help/version and cooperative cancellation.</summary>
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
        using var empty = new TemporaryDirectory();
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
        using var empty = new TemporaryDirectory();
        var result = RunCli(empty.Path, arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(string.Empty, result.Stdout);
        Assert.Contains("YADG-CLI-002", result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Operation_failure_reports_on_stderr_without_a_success_or_invalid_summary_on_stdout()
    {
        using var workspace = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg: [broken\n---\n");
        var result = RunCli(workspace.Path, "check", "--workspace", workspace.Path);
        Assert.Equal(2, result.ExitCode);
        Assert.Equal(string.Empty, result.Stdout);
        Assert.Contains("check: invalid", result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Successful_yolo_recovery_exits_zero_and_reports_its_degradation_on_stderr()
    {
        using var workspace = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg:\n  version: 1\n---\n");
        File.WriteAllText(Path.Combine(workspace.Path, "content.md"), "# Intro {#intro}\n\n![Missing](images/missing.png){#missing}\n");
        CreateDocxTemplate(Path.Combine(workspace.Path, "YadgTemplates", "report.docx"), "{{content:intro}}", null);
        Assert.Equal(2, RunCli(workspace.Path, "check", "--workspace", workspace.Path).ExitCode);

        var yolo = RunCli(workspace.Path, "check", "--yolo", "--workspace", workspace.Path);
        Assert.Equal(0, yolo.ExitCode);
        Assert.Contains("YADG-YOLO-FIGURE-001", yolo.Stderr, StringComparison.Ordinal);
        Assert.Contains("check: valid", yolo.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void Fatal_explicit_diagramforge_failure_in_yolo_exits_two_without_a_placeholder()
    {
        using var workspace = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg:\n  version: 1\n---\n");
        File.WriteAllText(Path.Combine(workspace.Path, "content.md"), "# Intro {#intro}\n\n```diagramforge {#bad}\nnot native DiagramForge\n```\n");
        var result = RunCli(workspace.Path, "check", "--yolo", "--workspace", workspace.Path);
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("YADG-DIAGRAMFORGE-003", result.Stderr, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("presentation build --id deck --template t.pptx")]
    [InlineData("presentation check --id deck --config authoring.yaml")]
    [InlineData("presentation check --workspace . --template t.pptx")]
    [InlineData("render --renderer word --renderer-path soffice.exe")]
    public void Forbidden_option_combinations_are_invalid_invocations(string arguments)
    {
        using var workspace = new TemporaryDirectory();
        var result = RunCli(workspace.Path, arguments.Split(' '));
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(string.Empty, result.Stdout);
        Assert.Contains("YADG-", result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Direct_config_is_the_only_configuration_beside_a_malformed_ambient_workspace_marker()
    {
        using var workspace = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg: [broken\n---\n");
        File.WriteAllText(Path.Combine(workspace.Path, "authoring.yaml"), "yadg:\n  version: 1\n");
        File.WriteAllText(Path.Combine(workspace.Path, "deck.md"), "# Title {#content}\n\nHello.");
        var template = FixturePath("m0018", "impress-origin.pptx");
        var check = RunCli(workspace.Path, "presentation", "check", "--template", template, "--source", "deck.md", "--config", "authoring.yaml");
        Assert.Equal(0, check.ExitCode);
        var build = RunCli(workspace.Path, "presentation", "build", "--template", template, "--source", "deck.md", "--output", "direct.pptx", "--config", "authoring.yaml");
        Assert.Equal(0, build.ExitCode);
        Assert.True(File.Exists(Path.Combine(workspace.Path, "direct.pptx")));
    }

    [Fact]
    public void Explicit_publish_destination_overrides_configuration_and_stays_independent_of_malformed_authoring_config()
    {
        using var workspace = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg: [broken\npublish:\n  path: ./Configured\n---\n");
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
        using var workspace = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg:\n  version: 1\n---\n");
        File.WriteAllText(Path.Combine(workspace.Path, "content.md"), "# Architecture {#architecture}\n\n```diagramforge {#flow}\n" + Semantic + "\n```\n");
        CreateDocxTemplate(Path.Combine(workspace.Path, "YadgTemplates", "report.docx"), "{{content:architecture}}", "{{figure:flow}}");
        Assert.Equal(0, RunInProcess(null, "build", "--workspace", workspace.Path));
        var output = Path.Combine(workspace.Path, "YadgPreWords", "report.docx");
        var previous = File.ReadAllBytes(output);

        File.WriteAllText(Path.Combine(workspace.Path, "content.md"), "# Architecture {#architecture}\n\nChanged prose.\n\n```diagramforge {#flow}\n" + Semantic + "\n```\n");
        var exit = RunInProcess(name => name == "docx-commit", "build", "--workspace", workspace.Path);
        Assert.Equal(130, exit);
        Assert.Equal(previous, File.ReadAllBytes(output));
    }

    [Fact]
    public void Cancellation_stops_before_later_units_and_keeps_committed_publish_siblings()
    {
        using var workspace = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg:\n  version: 1\n---\n");
        var words = Path.Combine(workspace.Path, "YadgWords");
        Directory.CreateDirectory(words);
        File.WriteAllText(Path.Combine(words, "a.docx"), "a");
        File.WriteAllText(Path.Combine(words, "b.docx"), "b");
        var destination = Path.Combine(workspace.Path, "Out");

        var seen = 0;
        var exit = RunInProcess(name =>
        {
            if (name != "publish-unit") return false;
            seen++;
            return seen == 2;
        }, "publish", "--workspace", workspace.Path, "--publish-path", destination);
        Assert.Equal(130, exit);
        Assert.Equal(2, seen);
        Assert.True(File.Exists(Path.Combine(destination, "a.docx")));
        Assert.False(File.Exists(Path.Combine(destination, "b.docx")));
    }

    [Fact]
    public void Cancellation_before_a_selected_deck_commit_keeps_the_previous_deck_bytes()
    {
        using var workspace = new TemporaryDirectory();
        var templateDirectory = Path.Combine(workspace.Path, "YadgTemplates");
        Directory.CreateDirectory(templateDirectory);
        File.Copy(FixturePath("m0018", "impress-origin.pptx"), Path.Combine(templateDirectory, "template.pptx"));
        File.WriteAllText(Path.Combine(workspace.Path, "deck.md"), "# Title {#content}\n\nHello.");
        File.WriteAllText(Path.Combine(workspace.Path, "YADG.md"), "---\nyadg:\n  version: 1\npresentations:\n  - id: deck\n    template: YadgTemplates/template.pptx\n    sources:\n      - deck.md\n    output: deck.pptx\n---\n");
        Assert.Equal(0, RunInProcess(null, "presentation", "build", "--id", "deck", "--workspace", workspace.Path));
        var output = Path.Combine(workspace.Path, "YadgPresentations", "deck.pptx");
        var previous = File.ReadAllBytes(output);

        var exit = RunInProcess(name => name == "presentation-commit", "presentation", "build", "--id", "deck", "--workspace", workspace.Path);
        Assert.Equal(130, exit);
        Assert.Equal(previous, File.ReadAllBytes(output));
    }

    /// <summary>
    /// Runs the CLI in this process. The probe is scoped to the current execution context, so other tests are not affected.
    /// No working directory is changed; every in-process invocation passes an absolute workspace.
    /// </summary>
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
        var info = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "yadg.exe")) { WorkingDirectory = workingDirectory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in args) info.ArgumentList.Add(argument);
        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return new(process.ExitCode, output, error.Result);
    }

    private static string FixturePath(params string[] parts) => Path.Combine(FindRepositoryRoot(), "tests", "fixtures", Path.Combine(parts));

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "Yadg.slnx"))) current = current.Parent;
        return current?.FullName ?? throw new InvalidOperationException("Cannot locate repository root.");
    }

    private static void CreateDocxTemplate(string path, string contentTag, string? figureTag)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        var stylesPart = main.AddNewPart<StyleDefinitionsPart>();
        var styles = new Styles(new Style { Type = StyleValues.Paragraph, StyleId = "BodyText" }, new Style { Type = StyleValues.Paragraph, StyleId = "Caption" }, new Style { Type = StyleValues.Table, StyleId = "TableGrid" });
        styles.Append(Enumerable.Range(1, 6).Select(i => new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{i}" }));
        stylesPart.Styles = styles;
        stylesPart.Styles.Save();
        main.Document = new Document(new Body(
            new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }), new Run(new Text("Prepared template"))),
            new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "BodyText" }), new Run(new Text(contentTag))),
            new Paragraph(new Run(new Text(figureTag ?? "Figure-free template"))),
            new Paragraph(new Run(new Text("Unrelated template content"))),
            new SectionProperties(new PageSize { Width = 12240, Height = 15840 }, new PageMargin { Top = 1440, Bottom = 1440, Left = 1440, Right = 1440 })));
        main.Document.Save();
    }

    private sealed record CliResult(int ExitCode, string Stdout, string Stderr);

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory() { Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yadg-m0021-cli-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Path); }
        public string Path { get; }
        public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
    }
}
