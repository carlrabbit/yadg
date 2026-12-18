using System.Text.Json.Nodes;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;

namespace Yadg.IntegrationTests;

public sealed class M0029JsonConfigTests
{
    [Fact]
    public void Workspace_front_matter_binds_v2_named_document_and_presentation_artifacts()
    {
        const string config = """
            ---
            {
              "version": 2,
              "document": {
                "artifacts": [
                  { "id": "report", "template": "templates/report.docx", "sources": ["chapters/a.md", "chapters/b.md"], "output": "report.docx" }
                ]
              },
              "presentation": {
                "artifacts": [
                  { "id": "briefing", "template": "templates/briefing.pptx", "sources": ["slides/a.md"], "output": "briefing.pptx" }
                ]
              },
              "values": { "edition": "Demo" }
            }
            ---
            Workspace notes.
            """;

        List<Diagnostic> diagnostics = new();

        var values = WorkspaceValuesParser.Parse(config, "C:/workspace/YADG.md", diagnostics);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.IsError);
        Assert.Single(values.Documents);
        Assert.Equal("report", values.Documents[0].Id);
        Assert.Equal(new[] { "chapters/a.md", "chapters/b.md" }, values.Documents[0].Sources);
        Assert.Single(values.Presentations);
        Assert.Equal("briefing", values.Presentations[0].Id);
        Assert.Equal("Demo", values.Values["edition"]);
    }

    [Theory]
    [InlineData("{\"version\":2,\"values\":{\"x\":\"a\",\"x\":\"b\"}}", "YADG-JSON-003")]
    [InlineData("{\"version\":1}", "YADG-JSON-004")]
    [InlineData("{\"version\":2,\"values\":{\"x\":true}}", "YADG-CONFIG-021")]
    [InlineData("{\"version\":2,\"document\":{\"build\":{\"id\":\"one\",\"all\":true}}}", "YADG-CONFIG-021")]
    [InlineData("{\"version\":2,\"document\":{\"artifacts\":[{\"id\":\"a\",\"template\":\"a.docx\",\"sources\":[\"s.md\"],\"output\":\"a.docx\"},{\"id\":\"b\",\"template\":\"b.docx\",\"sources\":[\"t.md\"],\"output\":\"A.DOCX\"}]}}", "YADG-CONFIG-016")]
    public void Workspace_json_rejects_malformed_or_conflicting_payloads(string payload, string code)
    {
        List<Diagnostic> diagnostics = new();

        using var json = WorkspaceJsonConfiguration.Parse(payload, "YADG.md", diagnostics);

        if (json is not null)
        {
            _ = WorkspaceValuesJsonParser.BindShared(json.RootElement, "YADG.md", diagnostics);
        }

        Assert.Contains(diagnostics, diagnostic => diagnostic.IsError && diagnostic.Code == code);
    }

    [Fact]
    public void Legacy_yaml_and_direct_config_envelopes_are_not_accepted()
    {
        List<Diagnostic> workspaceDiagnostics = new();

        _ = WorkspaceValuesParser.Parse("---\nyadg:\n  version: 1\n---\n", "YADG.md", workspaceDiagnostics);

        Assert.Contains(
            workspaceDiagnostics,
            diagnostic => diagnostic.IsError && diagnostic.Code.StartsWith("YADG-JSON-", StringComparison.Ordinal)
        );

        List<Diagnostic> directDiagnostics = new();
        using var direct = WorkspaceJsonConfiguration.Parse("---\nversion: 2\n---", "config.json", directDiagnostics);

        Assert.Null(direct);
        Assert.Contains(directDiagnostics, diagnostic => diagnostic.IsError && diagnostic.Code == "YADG-JSON-001");
    }

    [Fact]
    public void Direct_json_config_binds_operation_settings_and_default_precedence()
    {
        const string payload = """
            { "version": 2, "defaults": { "yolo": true, "verbose": true },
              "document": { "artifacts": [ { "id": "report", "template": "report.docx", "sources": ["chapter.md"], "output": "report.docx" } ],
                "render": { "id": "report", "all": false, "yolo": false, "renderer": "word" } } }
            """;

        var path = Path.Combine(Path.GetTempPath(), "yadg-m0029-config-" + Guid.NewGuid().ToString("N") + ".json");

        File.WriteAllText(path, payload);

        try
        {
            List<Diagnostic> diagnostics = new();
            var values = WorkspaceValuesParser.ParseDirectConfig(path, diagnostics, true, false);

            Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.IsError);
            Assert.True(values.DefaultYolo);
            Assert.True(values.DefaultVerbose);

            var render = values.Operation("document", "render");

            Assert.Equal("report", render?.GetProperty("id").GetString());
            Assert.False(render?.GetProperty("yolo").GetBoolean());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Mixed_workspace_build_produces_the_declared_docx_and_pptx_artifacts()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-build-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var source = Path.Combine(FindRepositoryRoot(), "examples", "showcase", "workspace");

            CopyTree(source, root);

            var marker = File.ReadAllText(Path.Combine(root, "YADG.md"));
            var markerLines = marker.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var closing = Array.FindIndex(markerLines, 1, line => line == "---");
            var configPath = Path.Combine(root, "workspace.json");

            File.WriteAllText(configPath, string.Join("\n", markerLines.Skip(1).Take(closing - 1)));
            File.WriteAllText(Path.Combine(root, "YADG.md"), "---\n{ broken ambient marker\n---\n");

            System.Diagnostics.ProcessStartInfo start = new System.Diagnostics.ProcessStartInfo("dotnet")
            {
                WorkingDirectory = root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            start.ArgumentList.Add(typeof(Yadg.Cli.Program).Assembly.Location);
            start.ArgumentList.Add("build");
            start.ArgumentList.Add("--config");
            start.ArgumentList.Add(configPath);

            using var process = System.Diagnostics.Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();

            Assert.True(process.WaitForExit(90000), "YADG build process timed out.");
            Assert.True(process.ExitCode == 0, $"Exit={process.ExitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}");

            var authoredDocx = Path.Combine(root, "YadgPreWords", "report.docx");
            var authoredPptx = Path.Combine(root, "YadgPresentations", "overview.pptx");

            Assert.True(File.Exists(authoredDocx));
            Assert.True(File.Exists(authoredPptx));
            File.WriteAllText(Path.Combine(root, "YADG.md"), marker);
            File.WriteAllBytes(Path.Combine(root, "YadgPresentations", "stale.pptx"), [99]);
            File.WriteAllText(Path.Combine(root, "YadgPresentations", "keep.txt"), "keep");

            var presentationBuild = RunCli(root, "presentation", "build", "--workspace", root, "--all");

            Assert.True(presentationBuild.ExitCode == 0, presentationBuild.Stderr);
            Assert.False(File.Exists(Path.Combine(root, "YadgPresentations", "stale.pptx")));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(root, "YadgPresentations", "keep.txt")));

            var selectedPresentationBuild = RunCli(
                root,
                "presentation",
                "build",
                "--workspace",
                root,
                "--id",
                "overview",
                "--template",
                Path.Combine(root, "YadgTemplates", "overview.pptx"),
                "--source",
                Path.Combine(root, "slides", "overview.md"),
                "--output",
                "chosen.pptx"
            );

            Assert.True(selectedPresentationBuild.ExitCode == 0, selectedPresentationBuild.Stderr);
            Assert.True(File.Exists(Path.Combine(root, "YadgPresentations", "chosen.pptx")));

            var presentationDelivery = Path.Combine(root, "presentation-delivery");

            var selectedPresentationPublish = RunCli(
                root,
                "presentation",
                "publish",
                "--workspace",
                root,
                "--id",
                "overview",
                "--output",
                "chosen.pptx",
                "--publish-path",
                presentationDelivery
            );

            Assert.True(selectedPresentationPublish.ExitCode == 0, selectedPresentationPublish.Stderr);

            Assert.Equal(
                File.ReadAllBytes(Path.Combine(root, "YadgPresentations", "chosen.pptx")),
                File.ReadAllBytes(Path.Combine(presentationDelivery, "chosen.pptx"))
            );

            Assert.True(
                File.Exists(Path.Combine(root, "YadgPresentations", "overview.pptx")),
                "The invocation-local output override must not rewrite the declaration."
            );

            using var document = WordprocessingDocument.Open(authoredDocx, false);

            var bodyText = string.Concat(
                document.MainDocumentPart!.Document.Body!.Descendants<Text>().Select(text => text.Text)
            );

            Assert.Contains("From Markdown to Publication", bodyText, StringComparison.Ordinal);
            Assert.DoesNotContain("{{yadg:frontmatter}}", bodyText, StringComparison.Ordinal);
            Assert.True(new FileInfo(authoredPptx).Length > 0);

            var selectedDocumentBuild = RunCli(
                root,
                "document",
                "build",
                "--config",
                Path.Combine(root, "workspace.json"),
                "--id",
                "report",
                "--output",
                "chosen.docx"
            );

            Assert.True(selectedDocumentBuild.ExitCode == 0, selectedDocumentBuild.Stderr);

            var render = RunCli(
                root,
                "document",
                "render",
                "--config",
                Path.Combine(root, "workspace.json"),
                "--id",
                "report",
                "--output",
                "chosen.docx",
                "--renderer",
                "word"
            );

            Assert.True(render.ExitCode == 0, render.Stderr);

            var finalized = Path.Combine(root, "YadgWords", "chosen.docx");

            Assert.True(File.Exists(finalized));

            using var finalizedPackage = WordprocessingDocument.Open(finalized, false);

            Assert.Contains(
                "From Markdown to Publication",
                string.Concat(
                    finalizedPackage.MainDocumentPart!.Document.Body!.Descendants<Text>().Select(text => text.Text)
                ),
                StringComparison.Ordinal
            );

            var documentDelivery = Path.Combine(root, "document-delivery");

            var documentPublish = RunCli(
                root,
                "document",
                "publish",
                "--config",
                Path.Combine(root, "workspace.json"),
                "--id",
                "report",
                "--output",
                "chosen.docx",
                "--publish-path",
                documentDelivery
            );

            Assert.True(documentPublish.ExitCode == 0, documentPublish.Stderr);
            Assert.True(File.Exists(Path.Combine(documentDelivery, "chosen.docx")));

            var declaredRender = RunCli(
                root,
                "document",
                "render",
                "--config",
                Path.Combine(root, "workspace.json"),
                "--renderer",
                "word"
            );

            Assert.True(declaredRender.ExitCode == 0, declaredRender.Stderr);

            var presentationPublish = RunCli(
                root,
                "presentation",
                "publish",
                "--config",
                Path.Combine(root, "workspace.json"),
                "--publish-path",
                presentationDelivery
            );

            Assert.True(presentationPublish.ExitCode == 0, presentationPublish.Stderr);
            Assert.True(File.Exists(Path.Combine(presentationDelivery, "overview.pptx")));

            var rootDelivery = Path.Combine(root, "root-delivery");

            var rootPublish = RunCli(
                root,
                "publish",
                "--config",
                Path.Combine(root, "workspace.json"),
                "--publish-path",
                rootDelivery
            );

            Assert.True(rootPublish.ExitCode == 0, rootPublish.Stderr);
            Assert.True(File.Exists(Path.Combine(rootDelivery, "report.docx")));
            Assert.True(File.Exists(Path.Combine(rootDelivery, "overview.pptx")));

            File.Delete(Path.Combine(root, "YadgPresentations", "overview.pptx"));

            var partialDelivery = Path.Combine(root, "root-partial-delivery");

            var failedRootPublish = RunCli(
                root,
                "publish",
                "--config",
                Path.Combine(root, "workspace.json"),
                "--publish-path",
                partialDelivery
            );

            Assert.NotEqual(0, failedRootPublish.ExitCode);
            Assert.True(File.Exists(Path.Combine(partialDelivery, "report.docx")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }

        static string FindRepositoryRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);

            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Yadg.slnx")))
                directory = directory.Parent;

            return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
        }

        static void CopyTree(string source, string destination)
        {
            foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
            }

            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(destination, Path.GetRelativePath(source, file));

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        }
    }

    [Fact]
    public void Publication_copies_only_declared_final_artifacts_and_preserves_unrelated_siblings()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-publish-" + Guid.NewGuid().ToString("N"));
        var destination = Path.Combine(root, "delivery");

        Directory.CreateDirectory(Path.Combine(root, "YadgWords"));
        Directory.CreateDirectory(Path.Combine(root, "YadgPdfs"));
        Directory.CreateDirectory(Path.Combine(root, "YadgPresentations"));
        Directory.CreateDirectory(destination);
        File.WriteAllBytes(Path.Combine(root, "YadgWords", "report.docx"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(root, "YadgPdfs", "report.pdf"), [4, 5]);
        File.WriteAllBytes(Path.Combine(root, "YadgPresentations", "briefing.pptx"), [6, 7]);
        File.WriteAllBytes(Path.Combine(root, "YadgWords", "stale.docx"), [8]);
        File.WriteAllText(Path.Combine(destination, "keep.txt"), "keep");

        var documents = new[] { new WorkspaceArtifact("report", "template.docx", ["source.md"], "report.docx") };

        var presentations = new[] {
            new PresentationDeclaration("briefing", "deck.pptx", ["slides.md"], "briefing.pptx")
        };

        try
        {
            var result = Publisher.PublishConfigured(root, destination, null, documents, presentations);

            Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
            Assert.Equal(3, result.PublishedCount);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(destination, "report.docx")));
            Assert.Equal(new byte[] { 4, 5 }, File.ReadAllBytes(Path.Combine(destination, "report.pdf")));
            Assert.Equal(new byte[] { 6, 7 }, File.ReadAllBytes(Path.Combine(destination, "briefing.pptx")));
            Assert.False(File.Exists(Path.Combine(destination, "stale.docx")));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(destination, "keep.txt")));

            var reserved = Publisher.PublishConfigured(
                root,
                Path.Combine(root, "YadgPresentations", "delivery"),
                null,
                documents,
                presentations
            );

            Assert.False(reserved.Success);
            Assert.Contains(reserved.Diagnostics, diagnostic => diagnostic.Code == "YADG-PUBLISH-002");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Root_build_commits_document_outputs_before_presentation_failure()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-root-order-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            CopyDirectoryTree(Path.Combine(FindRoot(), "examples", "showcase", "workspace"), root);

            var marker = Path.Combine(root, "YADG.md");

            File.WriteAllText(
                marker,
                File.ReadAllText(marker).Replace(
                    "YadgTemplates/overview.pptx",
                    "YadgTemplates/missing.pptx",
                    StringComparison.Ordinal
                )
            );

            var presentationOutput = Path.Combine(root, "YadgPresentations");

            Directory.CreateDirectory(presentationOutput);

            byte[] sentinel = [0x51, 0x52, 0x53];

            File.WriteAllBytes(Path.Combine(presentationOutput, "overview.pptx"), sentinel);

            var build = RunCli(root, "build", "--workspace", root);

            Assert.NotEqual(0, build.ExitCode);
            Assert.True(File.Exists(Path.Combine(root, "YadgPreWords", "report.docx")), build.Stderr);
            Assert.Equal(sentinel, File.ReadAllBytes(Path.Combine(presentationOutput, "overview.pptx")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Document_workspace_binding_ignores_presentation_semantics_and_unassigned_sources()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-isolation-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var sample = Path.Combine(FindRoot(), "examples", "showcase", "workspace");

            CopyDirectoryTree(sample, root);

            File.WriteAllText(
                Path.Combine(root, "unassigned.md"),
                "```unknown-extension\nthis is not assigned to an artifact\n```"
            );

            var markerPath = Path.Combine(root, "YADG.md");
            var marker = File.ReadAllText(markerPath);
            var markerLines = marker.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var close = Array.FindIndex(markerLines, 1, line => line == "---");
            var json = JsonNode.Parse(string.Join("\n", markerLines.Skip(1).Take(close - 1)))!;

            json["presentation"] = "broken inactive domain";
            File.WriteAllText(markerPath, "---\n" + json.ToJsonString() + "\n---\n");

            var workspace = WorkspaceLoader.LoadDocument(root);

            Assert.DoesNotContain(workspace.Diagnostics, diagnostic => diagnostic.IsError);
            Assert.Single(workspace.Documents);
            Assert.DoesNotContain(workspace.Sources, path => Path.GetFileName(path) == "unassigned.md");

            var check = RunCli(root, "document", "check", "--workspace", root);

            Assert.Equal(0, check.ExitCode);

            List<string> selectedCheckArgs = [
                "document",
                "check",
                "--workspace",
                root,
                "--id",
                "report",
                "--template",
                Path.Combine(root, workspace.Values.Documents[0].Template)
            ];

            foreach (var sourcePath in workspace.Values.Documents[0].Sources)
            {
                selectedCheckArgs.Add("--source");
                selectedCheckArgs.Add(Path.Combine(root, sourcePath));
            }

            var selectedCheck = RunCli(root, selectedCheckArgs.ToArray());

            Assert.True(selectedCheck.ExitCode == 0, selectedCheck.Stderr);

            var outputDirectory = Path.Combine(root, "YadgPreWords");

            Directory.CreateDirectory(outputDirectory);
            File.WriteAllBytes(Path.Combine(outputDirectory, "sibling.docx"), [90, 91]);

            var selected = RunCli(root, "document", "build", "--workspace", root, "--id", "report");

            Assert.Equal(0, selected.ExitCode);
            Assert.Equal(new byte[] { 90, 91 }, File.ReadAllBytes(Path.Combine(outputDirectory, "sibling.docx")));

            var all = RunCli(root, "document", "build", "--workspace", root, "--all");

            Assert.Equal(0, all.ExitCode);
            Assert.False(File.Exists(Path.Combine(outputDirectory, "sibling.docx")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Reused_declared_source_is_read_and_parsed_once_per_document_invocation()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-read-count-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            Directory.CreateDirectory(Path.Combine(root, "templates"));

            var sourceTemplate = Path.Combine(
                FindRoot(),
                "examples",
                "showcase",
                "workspace",
                "YadgTemplates",
                "report.docx"
            );

            File.Copy(sourceTemplate, Path.Combine(root, "templates", "report.docx"));
            File.WriteAllText(Path.Combine(root, "shared.md"), "# Shared {#shared}\n\nShared source.");

            File.WriteAllText(
                Path.Combine(root, "YADG.md"),
                """
                ---
                {"version":2,"document":{"artifacts":[
                  {"id":"one","template":"templates/report.docx","sources":["shared.md"],"output":"one.docx"},
                  {"id":"two","template":"templates/report.docx","sources":["shared.md"],"output":"two.docx"}
                ]}}
                ---
                """
            );

            List<string> parsed = new List<string>();
            var workspace = WorkspaceLoader.LoadDocument(root, sourceParsed: parsed.Add);

            Assert.DoesNotContain(workspace.Diagnostics, diagnostic => diagnostic.IsError);
            Assert.Equal(2, workspace.Documents.Count);
            Assert.Single(parsed);
            Assert.Equal(Path.GetFullPath(Path.Combine(root, "shared.md")), parsed[0]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("document")]
    [InlineData("presentation")]
    [InlineData("all")]
    public void Init_example_formats_emit_working_explicit_domain_configurations(string format)
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-init-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var init = RunCli(root, "init", "--example", "--format", format, "--workspace", root);

            Assert.True(init.ExitCode == 0, init.Stderr);

            if (format is "document" or "all")
            {
                var check = RunCli(root, "document", "check", "--workspace", root);

                Assert.True(check.ExitCode == 0, check.Stderr);
            }

            if (format is "presentation" or "all")
            {
                var check = RunCli(root, "presentation", "check", "--all", "--workspace", root);

                Assert.True(check.ExitCode == 0, check.Stderr);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Init_uses_an_explicit_config_without_reading_the_target_workspace_marker()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-init-config-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        var config = Path.Combine(
            Path.GetTempPath(),
            "yadg-m0029-init-config-" + Guid.NewGuid().ToString("N") + ".json"
        );

        try
        {
            File.WriteAllText(config, "{\"version\":2,\"init\":{\"format\":\"presentation\"}}");
            File.WriteAllText(Path.Combine(root, "YADG.md"), "broken stale target content");
            File.Delete(Path.Combine(root, "YADG.md"));

            var init = RunCli(root, "init", "--workspace", root, "--config", config);

            Assert.Equal(0, init.ExitCode);
            Assert.True(File.Exists(Path.Combine(root, "slides.md")));
            Assert.False(File.Exists(Path.Combine(root, "content.md")));
            Assert.Contains("\"version\": 2", File.ReadAllText(Path.Combine(root, "YADG.md")), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            File.Delete(config);
        }
    }

    [Fact]
    public void Template_repair_and_graphics_preview_accept_their_explicit_config_sections()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-utilities-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var sample = Path.Combine(FindRoot(), "examples", "showcase", "workspace");

            CopyDirectoryTree(sample, root);

            var repairConfig = Path.Combine(root, "repair.json");

            File.WriteAllText(
                repairConfig,
                "{\"version\":2,\"templateRepair\":{\"path\":\"YadgTemplates/report.docx\",\"output\":\"report.repaired.docx\",\"component\":\"heading1\"},\"graphicsPreview\":true}"
            );

            var repair = RunCli(root, "template", "repair", "--config", repairConfig);

            Assert.Equal(0, repair.ExitCode);
            Assert.True(File.Exists(Path.Combine(root, "report.repaired.docx")));
            Assert.True(File.Exists(Path.Combine(root, "YadgTemplates", "report.docx")));

            var previewConfig = Path.Combine(root, "preview.json");

            File.WriteAllText(
                previewConfig,
                "{\"version\":2,\"graphicsPreview\":{\"source\":\"chapters/07-diagrams.md\",\"output\":\"balance.svg\",\"id\":\"balance-bridge\"},\"templateRepair\":true}"
            );

            var preview = RunCli(root, "graphics", "preview", "--config", previewConfig);

            Assert.True(preview.ExitCode == 0, preview.Stderr);
            Assert.True(File.Exists(Path.Combine(root, "balance.svg")));
            Assert.Contains("<svg", File.ReadAllText(Path.Combine(root, "balance.svg")), StringComparison.Ordinal);

            var inspectTemplate = RunCli(root, "document", "inspect", "template", "--workspace", root);

            Assert.Equal(0, inspectTemplate.ExitCode);
            Assert.Contains("frontmatter:", inspectTemplate.Stdout, StringComparison.Ordinal);

            var inspectStyles = RunCli(root, "document", "inspect", "styles", "--workspace", root);

            Assert.Equal(0, inspectStyles.ExitCode);
            Assert.Contains("Heading1", inspectStyles.Stdout, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Direct_config_operation_inputs_support_standalone_document_and_presentation_check_build()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0029-direct-settings-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var sample = Path.Combine(FindRoot(), "examples", "showcase", "workspace");

            CopyDirectoryTree(sample, root);

            var config = Path.Combine(root, "direct.json");
            var marker = File.ReadAllText(Path.Combine(root, "YADG.md"));
            var markerLines = marker.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var close = Array.FindIndex(markerLines, 1, line => line == "---");

            using var workspaceConfig = System.Text.Json.JsonDocument.Parse(
                string.Join("\n", markerLines.Skip(1).Take(close - 1))
            );

            var documentArtifact = workspaceConfig.RootElement.GetProperty("document").GetProperty("artifacts")[0];
            var presentationArtifact = workspaceConfig.RootElement.GetProperty("presentation").GetProperty("artifacts")[0];
            var documentTemplate = documentArtifact.GetProperty("template").GetString()!;
            var documentSources = documentArtifact.GetProperty("sources").GetRawText();
            var presentationTemplate = presentationArtifact.GetProperty("template").GetString()!;
            var presentationSources = presentationArtifact.GetProperty("sources").GetRawText();

            var sharedProperties = string.Join(
                ",",
                new[] { "values", "markdown", "diagrams", "graphics", "references" }
                    .Where(
                        name => workspaceConfig.RootElement.TryGetProperty(name, out _)
                    )
                    .Select(
                        name => System.Text.Json.JsonSerializer.Serialize(name) + ":" + workspaceConfig.RootElement.GetProperty(
                            name
                        ).GetRawText()
                    )
            );

            var directPayload = $$"""
                {
                  "version": 2, {{sharedProperties}},
                  "document": {
                    "check": { "template": {{System.Text.Json.JsonSerializer.Serialize(
                documentTemplate
            )}}, "sources": {{documentSources}} },
                    "build": { "template": {{System.Text.Json.JsonSerializer.Serialize(
                documentTemplate
            )}}, "sources": {{documentSources}}, "output": "direct-report.docx" }
                  },
                  "presentation": {
                    "check": { "template": {{System.Text.Json.JsonSerializer.Serialize(
                presentationTemplate
            )}}, "sources": {{presentationSources}} },
                    "build": { "template": {{System.Text.Json.JsonSerializer.Serialize(
                presentationTemplate
            )}}, "sources": {{presentationSources}}, "output": "direct-overview.pptx" }
                  }
                }
                """;

            File.WriteAllText(config, directPayload);

            List<Diagnostic> directDiagnostics = new();
            var parsedDirect = WorkspaceValuesParser.ParseDirectConfig(config, directDiagnostics);

            Assert.Empty(directDiagnostics);
            Assert.Empty(parsedDirect.Presentations);

            var documentCheck = RunCli(root, "document", "check", "--config", config);

            Assert.True(documentCheck.ExitCode == 0, documentCheck.Stderr);

            var presentationCheck = RunCli(root, "presentation", "check", "--config", config);

            Assert.True(presentationCheck.ExitCode == 0, presentationCheck.Stderr);

            var documentBuild = RunCli(root, "document", "build", "--config", config);

            Assert.True(documentBuild.ExitCode == 0, documentBuild.Stderr);

            var presentationBuild = RunCli(root, "presentation", "build", "--config", config);

            Assert.True(presentationBuild.ExitCode == 0, presentationBuild.Stderr);
            Assert.True(File.Exists(Path.Combine(root, "direct-report.docx")));
            Assert.True(File.Exists(Path.Combine(root, "direct-overview.pptx")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Yadg.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    private static void CopyDirectoryTree(string source, string destination)
    {
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private static (int ExitCode, string Stdout, string Stderr) RunCli(string workingDirectory, params string[] args)
    {
        System.Diagnostics.ProcessStartInfo start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        start.ArgumentList.Add(typeof(Yadg.Cli.Program).Assembly.Location);

        foreach (var argument in args)
            start.ArgumentList.Add(argument);

        using var process = System.Diagnostics.Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();

        Assert.True(process.WaitForExit(90000), "YADG CLI process timed out.");
        return (process.ExitCode, stdout, stderr);
    }
}
