using System.Diagnostics;
using System.IO.Compression;
using Yadg.Cli;
using Yadg.Core;
using Yadg.Core.Graphics;

namespace Yadg.IntegrationTests;

/// <summary>M0022 AC-01 focused checks: real `yadg init` process behaviour for --example extraction, conflicts and the unchanged starter.</summary>
[Collection(CliProcessCollection.Name)]
public sealed class M0022FocusedTests
{
    [Fact]
    public void Example_init_extracts_the_embedded_workspace_and_the_result_checks_strictly()
    {
        using var root = TempRoot();
        var target = Path.Combine(root.Path, "workspace");

        var init = RunCli(root.Path, "init", "--example", "--workspace", target);

        Assert.Equal(0, init.ExitCode);
        Assert.Contains("Initialized all example workspace", init.Output, StringComparison.Ordinal);
        Assert.Contains("yadg check --list", init.Output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(target, "YADG.md")));
        Assert.True(File.Exists(Path.Combine(target, "YadgTemplates", "report.docx")));
        Assert.True(File.Exists(Path.Combine(target, "YadgTemplates", "overview.pptx")));
        Assert.True(File.Exists(Path.Combine(target, "images", "workspace-anatomy.png")));

        var config = File.ReadAllText(Path.Combine(target, "YADG.md"));

        Assert.Contains("\"graphics\"", config, StringComparison.Ordinal);
        Assert.Contains("\"theme\": \"light\"", config, StringComparison.Ordinal);

        var atlas = File.ReadAllText(Path.Combine(target, "chapters", "10-diagram-atlas.md"));

        Assert.Contains("#atlas-native-graphics", atlas, StringComparison.Ordinal);

        var slides = File.ReadAllText(Path.Combine(target, "slides", "overview.md"));

        Assert.Contains("#slide-native-graphics", slides, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(target, "content.md")));
        Assert.Equal(11, Directory.GetFiles(Path.Combine(target, "chapters"), "*.md").Length);

        var check = RunCli(target, "check");

        Assert.Equal(0, check.ExitCode);
        Assert.Contains("check: valid", check.Output, StringComparison.Ordinal);

        var atlasFile = Path.Combine(target, "chapters", "10-diagram-atlas.md");
        var atlasLines = File.ReadAllLines(atlasFile);

        var atlasOpening = Array.FindIndex(
            atlasLines,
            line => line.StartsWith("```graphic {#atlas-native-graphics", StringComparison.Ordinal)
        );

        Assert.True(atlasOpening >= 0);

        var atlasClosing = Array.FindIndex(atlasLines, atlasOpening + 1, line => line.Trim() == "```");

        Assert.True(atlasClosing > atlasOpening);

        var atlasBody = string.Join('\n', atlasLines.Skip(atlasOpening + 1).Take(atlasClosing - atlasOpening - 1));
        var parsedWorkspace = WorkspaceLoader.Load(target);
        var workspaceFigure = parsedWorkspace.Document.Figures["atlas-native-graphics"];

        Assert.Equal(atlasBody, workspaceFigure.GeneratedSource);

        var atlasTheme = parsedWorkspace.Values.ResolvedGraphicsTheme ?? GraphicTheme.BuiltIn("light");

        var atlasPreview = GraphicsRenderer.RenderResolved(
            atlasBody,
            "atlas-native-graphics",
            atlasFile,
            atlasOpening + 2,
            atlasTheme
        );

        Assert.NotNull(atlasPreview.Svg);
        Assert.Equal(atlasPreview.Svg, workspaceFigure.GeneratedSvg);

        var build = RunCli(target, "build");

        Assert.Equal(0, build.ExitCode);

        var docx = Path.Combine(target, "YadgPreWords", "report.docx");
        var pptx = Path.Combine(target, "YadgPresentations", "overview.pptx");

        Assert.Equal(atlasPreview.Svg, ReadEmbeddedSvg(docx, "atlas-native-graphics"));

        var slideFile = Path.Combine(target, "slides", "overview.md");
        var slideLines = File.ReadAllLines(slideFile);

        var slideOpening = Array.FindIndex(
            slideLines,
            line => line.StartsWith("```graphic {#slide-native-graphics", StringComparison.Ordinal)
        );

        Assert.True(slideOpening >= 0);

        var slideClosing = Array.FindIndex(slideLines, slideOpening + 1, line => line.Trim() == "```");

        Assert.True(slideClosing > slideOpening);

        var slidePreview = GraphicsRenderer.RenderResolved(
            string.Join('\n', slideLines.Skip(slideOpening + 1).Take(slideClosing - slideOpening - 1)),
            "slide-native-graphics",
            slideFile,
            slideOpening + 2,
            atlasTheme
        );

        Assert.NotNull(slidePreview.Svg);
        Assert.Equal(slidePreview.Svg, ReadEmbeddedSvg(pptx, "slide-native-graphics"));
    }

    [Fact]
    public void Example_init_refuses_an_existing_owned_entry_before_any_mutation_and_preserves_sentinels()
    {
        using var root = TempRoot();
        var target = Path.Combine(root.Path, "workspace");

        Directory.CreateDirectory(Path.Combine(target, "chapters"));

        var sentinel = Path.Combine(target, "chapters", "mine.md");
        var unrelated = Path.Combine(target, "notes.txt");
        byte[] sentinelBytes = [0x53, 0x65, 0x6E, 0x74, 0x00, 0xFF, 0x0A];

        File.WriteAllBytes(sentinel, sentinelBytes);
        File.WriteAllText(unrelated, "keep");

        var before = Directory.GetFileSystemEntries(target, "*", SearchOption.AllDirectories).OrderBy(
            p => p,
            StringComparer.Ordinal
        ).ToArray();

        var result = RunCli(root.Path, "init", "--example", "--workspace", target);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("YADG-INIT-001", result.Output, StringComparison.Ordinal);

        Assert.Equal(
            before,
            Directory.GetFileSystemEntries(target, "*", SearchOption.AllDirectories).OrderBy(
                p => p,
                StringComparer.Ordinal
            ).ToArray()
        );

        Assert.Equal(sentinelBytes, File.ReadAllBytes(sentinel));
        Assert.Equal("keep", File.ReadAllText(unrelated));
        Assert.False(File.Exists(Path.Combine(target, "YADG.md")));
    }

    [Fact]
    public void Example_init_treats_a_broken_symbolic_link_as_a_conflict_without_following_it()
    {
        using var root = TempRoot();
        var target = Path.Combine(root.Path, "workspace");

        Directory.CreateDirectory(target);

        var link = Path.Combine(target, "images");

        try
        {
            File.CreateSymbolicLink(link, Path.Combine(root.Path, "missing-target"));
        }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException
            or PlatformNotSupportedException)
        {
            // Creating symbolic links needs a privilege on some hosts; the conflict is then not exercised here.
            return;
        }

        var result = RunCli(root.Path, "init", "--example", "--workspace", target);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("YADG-INIT-001", result.Output, StringComparison.Ordinal);
        Assert.NotNull(new FileInfo(link).LinkTarget);
        Assert.False(Directory.Exists(Path.Combine(root.Path, "missing-target")));
        Assert.False(File.Exists(Path.Combine(target, "YADG.md")));
    }

    [Fact]
    public void Example_init_extraction_failure_rolls_back_only_files_this_command_created()
    {
        using var root = TempRoot();
        var target = Path.Combine(root.Path, "workspace");

        Directory.CreateDirectory(target);

        var unrelated = Path.Combine(target, "notes.txt");

        File.WriteAllText(unrelated, "keep");

        StringWriter error = new();
        var previousError = Console.Error;
        int failures = 0;

        // Deterministic seam: the failure happens on a later owned file, after earlier files and directories were created.
        ExampleWorkspace.BeforeFileCreated = relative =>
        {
            if (relative == "themes/corporate.json")
            {
                throw new IOException("Injected extraction failure for the AC-01 rollback test.");
            }
        };

        try
        {
            Console.SetError(error);
            ExampleWorkspace.Initialize(target, () => failures++);
        }
        finally
        {
            Console.SetError(previousError);
            ExampleWorkspace.BeforeFileCreated = null;
        }

        Assert.Equal(1, failures);
        Assert.Contains("YADG-INIT-002", error.ToString(), StringComparison.Ordinal);

        Assert.Equal(
            ["notes.txt"],
            Directory.GetFileSystemEntries(target).Select(path => Path.GetFileName(path)!).ToArray()
        );

        Assert.Equal("keep", File.ReadAllText(unrelated));
    }

    [Fact]
    public void Default_init_keeps_the_minimal_starter_outputs()
    {
        using var root = TempRoot();
        var target = Path.Combine(root.Path, "starter");

        var result = RunCli(root.Path, "init", "--workspace", target);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Initialized document workspace", result.Output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(target, "YADG.md")));
        Assert.True(File.Exists(Path.Combine(target, "content.md")));
        Assert.True(Directory.Exists(Path.Combine(target, "YadgTemplates")));
        Assert.False(Directory.Exists(Path.Combine(target, "chapters")));
        Assert.False(Directory.Exists(Path.Combine(target, "images")));
    }

    private static TempRootDirectory TempRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "yadg-m0022-" + Guid.NewGuid().ToString("N"));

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

    private static string ReadEmbeddedSvg(string packagePath, string figureId)
    {
        using var archive = ZipFile.OpenRead(packagePath);

        var matching = archive.Entries.Where(
            entry => entry.FullName.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
        )
            .Select(
                entry =>
                {
                    using var stream = entry.Open();
                    using StreamReader reader = new(stream);

                    return reader.ReadToEnd();
                }
            )
            .Where(
                svg => svg.Contains($"<title id=\"graphic-title\">{figureId}</title>", StringComparison.Ordinal)
            )
            .ToArray();

        return Assert.Single(matching);
    }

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
