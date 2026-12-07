using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Yadg.ExampleGenerator;

// Explicit development-time maintenance command (AC-08). It creates a fresh staging tree from the fixed repository inputs:
// finished native Word and PowerPoint proofs, the illustration raster, the staged workspace sources and review evidence.
// It never writes into the repository, never promotes assets, and never runs from a build, test or package target.
public static class Program
{
    private const string PinFile = "eng/diagramforge-pin.json";
    private const string WorkspaceRelative = "examples/showcase/workspace";
    private const string Usage = "Usage: dotnet run --project tools/Yadg.ExampleGenerator -- --repository-root <absolute-checkout> --output <fresh-absolute-staging-directory> [--rederive-powerpoint-template <absolute-committed-proof.pptx>]";

    [STAThread]
    [SupportedOSPlatform("windows")]
    public static int Main(string[] args)
    {
        try
        {
            var (repository, output, proof) = ParseArguments(args);

            if (proof is null)
            {
                Generate(repository, output);
                Console.WriteLine($"Generated example assets in {output}.");
            }
            else
            {
                RederivePowerPointTemplate(repository, output, proof);
                Console.WriteLine($"Derived the PowerPoint template in {output}.");
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error YADG-EXAMPLE-GEN: {ex.Message}");
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private static (string Repository, string Output, string? Proof) ParseArguments(string[] args)
    {
        string? repository = null, output = null, proof = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--repository-root" when i + 1 < args.Length:
                    repository = args[++i];
                    break;
                case "--output" when i + 1 < args.Length:
                    output = args[++i];
                    break;
                case "--rederive-powerpoint-template" when i + 1 < args.Length:
                    proof = args[++i];
                    break;
                default:
                    throw new ArgumentException(Usage);
            }
        }

        if (repository is null || output is null)
        {
            throw new ArgumentException(Usage);
        }

        if (!Path.IsPathFullyQualified(repository)
            || !Path.IsPathFullyQualified(output)
            || (proof is not null && !Path.IsPathFullyQualified(proof)))
        {
            throw new ArgumentException("All paths must be absolute.");
        }

        return (Path.GetFullPath(repository), Path.GetFullPath(output), proof is null ? null : Path.GetFullPath(proof));
    }

    // Derives only the PowerPoint template from an existing native proof, without regenerating any proof. The proof must be
    // the committed one: its SHA-256 must equal the value recorded in the repository provenance, and it must be unchanged after.
    [SupportedOSPlatform("windows")]
    private static void RederivePowerPointTemplate(
        string repository,
        string output,
        string proofPptx
    )
    {
        ValidateRepository(repository);
        ValidateFreshOutput(repository, output);

        var pptRecipePath = Path.Combine(repository, "tools", "Yadg.ExampleGenerator", "Inputs", "powerpoint-plan.json");
        var ppt = RecipeLoader.ReadPowerPointPlan(pptRecipePath);
        var proofHash = Sha256(proofPptx);

        var provenancePath = Path.Combine(repository, "examples", "showcase", "proofs", "provenance", "provenance.json");
        using var committed = JsonDocument.Parse(File.ReadAllText(provenancePath));

        var recorded = committed.RootElement.GetProperty("derivations")
            .EnumerateArray()
            .Single(
                d => d.GetProperty("proof").GetString() == "proofs/overview.pptx"
            )
            .GetProperty(
                "proofSha256"
            ).GetString();

        if (!string.Equals(recorded, proofHash, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "The PowerPoint proof does not match its recorded SHA-256; refusing to derive from it."
            );
        }

        var templates = Directory.CreateDirectory(Path.Combine(output, "YadgTemplates"));
        var template = Path.Combine(templates.FullName, "overview.pptx");
        var version = PowerPointTemplateDeriver.Derive(ppt, proofPptx, template);

        if (Sha256(proofPptx) != proofHash)
        {
            throw new InvalidDataException("The PowerPoint proof changed while its template was derived.");
        }

        var provenance = Directory.CreateDirectory(Path.Combine(output, "provenance"));

        var record = new
        {
            schema = 1,
            mode = "rederive-powerpoint-template",
            generator = "tools/Yadg.ExampleGenerator",
            repositoryRevision = RunGit(repository, "rev-parse HEAD"),
            diagramForgePin = "cbb84ee62df8c9680a6d1b597d388b18c7b6e862",
            dotnetSdk = RunProcess("dotnet", "--version"),
            powerPointVersion = version,
            powerPointSlides = ppt.Slides.Count,
            proof = "proofs/overview.pptx",
            proofSha256 = proofHash,
            derived = "workspace/YadgTemplates/overview.pptx",
            derivedSha256 = Sha256(template),
            powerPointRecipeSha256 = Sha256(pptRecipePath),
            method = "PowerPoint COM: read-only copy of the committed proof edited; image regions autosize disabled and verified at their recipe rectangles before save.",
            generatedUtc = DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture),
        };

        File.WriteAllText(
            Path.Combine(provenance.FullName, "powerpoint-rederivation.json"),
            JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true }),
            new UTF8Encoding(false)
        );
    }

    [SupportedOSPlatform("windows")]
    private static void Generate(string repository, string output)
    {
        ValidateRepository(repository);
        ValidateFreshOutput(repository, output);

        var pin = JsonDocument.Parse(File.ReadAllText(Path.Combine(repository, PinFile))).RootElement.GetProperty(
            "revision"
        ).GetString();

        if (pin != "cbb84ee62df8c9680a6d1b597d388b18c7b6e862")
        {
            throw new InvalidDataException($"DiagramForge pin '{pin}' differs from the reviewed M0022 pin.");
        }

        var wordRecipePath = Path.Combine(repository, "tools", "Yadg.ExampleGenerator", "Inputs", "word-plan.json");
        var pptRecipePath = Path.Combine(repository, "tools", "Yadg.ExampleGenerator", "Inputs", "powerpoint-plan.json");
        var word = RecipeLoader.ReadWordPlan(wordRecipePath);
        var ppt = RecipeLoader.ReadPowerPointPlan(pptRecipePath);

        var workspaceSource = Path.Combine(repository, WorkspaceRelative);
        var theme = File.ReadAllText(Path.Combine(workspaceSource, "themes", "corporate.json"));
        var fences = FigureRenderer.ReadWorkspaceFences(workspaceSource);

        Directory.CreateDirectory(output);

        var proofs = Directory.CreateDirectory(Path.Combine(output, "proofs"));
        var review = Directory.CreateDirectory(Path.Combine(output, "review"));
        var figuresDirectory = Directory.CreateDirectory(Path.Combine(review.FullName, "figures"));
        var workspace = Directory.CreateDirectory(Path.Combine(output, "workspace"));
        var provenance = Directory.CreateDirectory(Path.Combine(output, "provenance"));

        Dictionary<string, string> svgFiles = new(StringComparer.Ordinal);
        List<string> figureRows = ["id\tproducer\tsource\tstatus\tdiagnostics"];
        Exception? figureFailure = null;

        foreach (var (id, producer, source, origin) in DiagramRequests(word, ppt, fences))
        {
            try
            {
                var figure = FigureRenderer.Render(producer, id, source, theme);
                var svgPath = Path.Combine(figuresDirectory.FullName, id + ".svg");

                File.WriteAllText(svgPath, figure.Svg, new UTF8Encoding(false));
                svgFiles[id] = svgPath;
                figureRows.Add($"{id}\t{producer}\t{origin}\tPASS\t");
            }
            catch (Exception ex)
            {
                figureRows.Add(
                    $"{id}\t{producer}\t{origin}\tFAIL\t{ex.Message.Replace('\t', ' ').Replace('\r', ' ').Replace(
                        '\n',
                        ' '
                    )}"
                );

                figureFailure ??= ex;
            }
        }

        File.WriteAllLines(Path.Combine(figuresDirectory.FullName, "manifest.tsv"), figureRows, new UTF8Encoding(false));

        if (figureFailure is not null)
        {
            throw new InvalidDataException(
                $"Diagram figure generation failed; see review/figures/manifest.tsv in the staging directory. {figureFailure.Message}",
                figureFailure
            );
        }

        var stagedWorkspace = workspace.FullName;

        CopyWorkspaceSources(workspaceSource, stagedWorkspace);

        var imagesDirectory = Directory.CreateDirectory(Path.Combine(stagedWorkspace, "images")).FullName;

        IllustrationBuilder.Build(Path.Combine(imagesDirectory, "workspace-anatomy.png"));

        var wordDocx = Path.Combine(proofs.FullName, "report.docx");
        var wordPdf = Path.Combine(review.FullName, "word-proof.pdf");
        var wordResult = WordProofBuilder.Build(word, svgFiles, stagedWorkspace, wordDocx, wordPdf);
        var wordProofHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(wordDocx)));

        Directory.CreateDirectory(Path.Combine(stagedWorkspace, "YadgTemplates"));
        WordTemplateDeriver.Derive(word, wordDocx, Path.Combine(stagedWorkspace, "YadgTemplates", "report.docx"));

        if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(wordDocx))) != wordProofHash)
        {
            throw new InvalidDataException("The Word proof changed while its template was derived.");
        }

        var pptPptx = Path.Combine(proofs.FullName, "overview.pptx");
        var pptRenders = Path.Combine(review.FullName, "powerpoint");

        PowerPointProofBuilder.Build(ppt, svgFiles, stagedWorkspace, pptPptx, pptRenders);

        var pptProofHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pptPptx)));

        var pptVersion = PowerPointTemplateDeriver.Derive(
            ppt,
            pptPptx,
            Path.Combine(stagedWorkspace, "YadgTemplates", "overview.pptx")
        );

        if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pptPptx))) != pptProofHash)
        {
            throw new InvalidDataException("The PowerPoint proof changed while its template was derived.");
        }

        WriteProvenance(
            repository,
            output,
            provenance.FullName,
            wordRecipePath,
            pptRecipePath,
            wordResult.WordVersion,
            wordResult.Pages,
            pptVersion,
            ppt.Slides.Count
        );

        WriteManifest(output);
    }

    private static IEnumerable<(string Id, string Producer, string Source, string Origin)> DiagramRequests(
        WordPlan word,
        PowerPointPlan ppt,
        IReadOnlyDictionary<string, WorkspaceFence> fences
    )
    {
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (var section in word.Sections)
        {
            foreach (var block in section.Blocks)
            {
                if (block is FigureBlock figure && figure.Producer != "raster")
                {
                    if (!fences.TryGetValue(figure.Id, out var fence))
                    {
                        throw new InvalidDataException($"Word figure '{figure.Id}' has no workspace fence.");
                    }

                    if (!ProducerMatches(figure.Producer, fence.Producer))
                    {
                        throw new InvalidDataException(
                            $"Word figure '{figure.Id}' producer '{figure.Producer}' does not match its fence '{fence.Producer}'."
                        );
                    }

                    if (seen.Add(figure.Id))
                    {
                        yield return (figure.Id, figure.Producer, fence.Body, "workspace:" + fence.File);
                    }
                }
            }
        }

        foreach (var slide in ppt.Slides)
        {
            foreach (var region in slide.Regions.Values)
            {
                foreach (var block in region)
                {
                    if (block is FigureBlock figure && figure.Producer != "raster")
                    {
                        var source = figure.Source ?? throw new InvalidDataException(
                            $"Deck figure '{figure.Id}' has no inline source."
                        );

                        if (seen.Add(figure.Id))
                        {
                            yield return (figure.Id, figure.Producer, source, "recipe:powerpoint");
                        }
                    }
                }
            }
        }
    }

    private static bool ProducerMatches(string recipeProducer, string fenceKind) => recipeProducer switch
    {
        "diagramforge" => fenceKind == "diagramforge",
        "text-grid" => fenceKind is "diagram" or "text",
        _ => false,
    };

    private static void CopyWorkspaceSources(string source, string destination)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);

            if (relative.StartsWith("YadgTemplates" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || relative.StartsWith("images" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                continue;
            }

            var target = Path.Combine(destination, relative);

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: false);
        }
    }

    private static void WriteProvenance(
        string repository,
        string output,
        string provenanceDirectory,
        string wordRecipe,
        string pptRecipe,
        string wordVersion,
        int wordPages,
        string pptVersion,
        int slideCount
    )
    {
        var commit = RunGit(repository, "rev-parse HEAD");

        var record = new
        {
            schema = 1,
            generator = "tools/Yadg.ExampleGenerator",
            repositoryRevision = commit,
            diagramForgePin = "cbb84ee62df8c9680a6d1b597d388b18c7b6e862",
            dotnetSdk = RunProcess("dotnet", "--version"),
            wordVersion,
            wordPages,
            powerPointVersion = pptVersion,
            powerPointSlides = slideCount,
            derivations = new[]
            {
                new { proof = "proofs/report.docx", proofSha256 = Sha256(Path.Combine(output, "proofs", "report.docx")), derived = "workspace/YadgTemplates/report.docx", derivedSha256 = Sha256(
                    Path.Combine(output, "workspace", "YadgTemplates", "report.docx")
                ), method = "Word COM: read-only proof opened, copy edited (markers, front matter, prototype samples)" },
                new { proof = "proofs/overview.pptx", proofSha256 = Sha256(
                    Path.Combine(output, "proofs", "overview.pptx")
                ), derived = "workspace/YadgTemplates/overview.pptx", derivedSha256 = Sha256(
                    Path.Combine(output, "workspace", "YadgTemplates", "overview.pptx")
                ), method = "PowerPoint COM: copy opened and edited (layout markers, region samples, image and table markers)" },
            },
            generatedUtc = DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            inputs = new
            {
                wordRecipeSha256 = Sha256(wordRecipe),
                powerPointRecipeSha256 = Sha256(pptRecipe),
            },
            note = "Native proofs are created in desktop Word and PowerPoint. Derived templates are edited copies; the proofs are not modified (hashes verified after derivation).",
        };

        File.WriteAllText(
            Path.Combine(provenanceDirectory, "provenance.json"),
            JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true }),
            new UTF8Encoding(false)
        );
    }

    private static void WriteManifest(string output)
    {
        List<string> rows = ["sha256\tbytes\tpath"];

        foreach (var file in Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories).OrderBy(
            p => p,
            StringComparer.Ordinal
        ))
        {
            var relative = Path.GetRelativePath(output, file).Replace('\\', '/');

            if (relative == "provenance/manifest.tsv")
            {
                continue;
            }

            rows.Add($"{Sha256(file)}\t{new FileInfo(file).Length}\t{relative}");
        }

        File.WriteAllLines(Path.Combine(output, "provenance", "manifest.tsv"), rows, new UTF8Encoding(false));
    }

    private static void ValidateRepository(string repository)
    {
        if (!File.Exists(Path.Combine(repository, "Yadg.slnx")))
        {
            throw new DirectoryNotFoundException("The repository root does not contain Yadg.slnx.");
        }

        foreach (var required in new[] {
            PinFile,
            WorkspaceRelative + "/YADG.md",
            "tools/Yadg.ExampleGenerator/Inputs/word-plan.json",
            "tools/Yadg.ExampleGenerator/Inputs/powerpoint-plan.json",
            "third-party/DiagramForge/src/DiagramForge/DiagramForge.csproj"
        })
        {
            if (!File.Exists(Path.Combine(repository, required)))
            {
                throw new FileNotFoundException("Required generator input is missing.", required);
            }
        }
    }

    private static void ValidateFreshOutput(string repository, string output)
    {
        if (EntryExists(output))
        {
            throw new IOException("The output path already exists; choose a fresh staging directory.");
        }

        var repositoryPrefix = Path.GetFullPath(repository).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        if (output.StartsWith(repositoryPrefix, StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                output.TrimEnd(Path.DirectorySeparatorChar),
                repository.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase
            ))
        {
            throw new IOException(
                "The output must be outside the repository so that tracked assets are never overwritten."
            );
        }
    }

    // True for an existing file, directory or link, including a broken link. A missing entry reports attributes of -1.
    private static bool EntryExists(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            return true;
        }

        try
        {
            return (int)new FileInfo(path).Attributes != -1;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);

        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static string RunGit(string repository, string arguments)
=> RunProcess("git", $"-C \"{repository}\" {arguments}");

    private static string RunProcess(string file, string arguments)
    {
        using var process = Process.Start(
            new ProcessStartInfo(file, arguments) { RedirectStandardOutput = true, UseShellExecute = false }
        )!;

        var text = process.StandardOutput.ReadToEnd().Trim();

        process.WaitForExit();
        return text;
    }
}
