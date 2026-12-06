namespace Yadg.Cli;

// `yadg init --example` (M0022 AC-01): extracts the finite, versioned example workspace embedded in this package. Resource
// paths are fixed, relative and contained; the embedded bytes are the reviewed committed assets, so no Office, renderer,
// network or DiagramForge process is involved. Existing owned entries (including broken links) are a conflict detected before
// any mutation; creations are tracked so an ordinary failure removes only what this command created.
internal static class ExampleWorkspace
{
    private const string ResourcePrefix = "yadg-example/";

    // Explicit manifest: exactly these served paths are owned by the example and embedded from examples/showcase/workspace.
    internal static readonly string[] Files =
    {
        "YADG.md",
        "YadgTemplates/overview.pptx",
        "YadgTemplates/report.docx",
        "chapters/00-cover.md",
        "chapters/01-motivation.md",
        "chapters/02-history.md",
        "chapters/03-design.md",
        "chapters/04-architecture.md",
        "chapters/05-templates.md",
        "chapters/06-presentations.md",
        "chapters/07-diagrams.md",
        "chapters/08-workflow.md",
        "chapters/09-limitations.md",
        "chapters/10-diagram-atlas.md",
        "images/workspace-anatomy.png",
        "slides/overview.md",
        "themes/corporate.json",
        "themes/dark.json",
        "themes/monochrome.json",
        "themes/presentation.json",
    };

    // Owned roots: an existing entry at any of these names is a conflict. Unrelated entries in the target are preserved.
    private static readonly string[] OwnedRoots = {
        "YADG.md",
        "content.md",
        "YadgTemplates",
        "chapters",
        "slides",
        "images",
        "themes"
    };

    // Deterministic test seam (M0022 AC-01): invoked with the served path before each owned file is created. Null in product use.
    internal static Action<string>? BeforeFileCreated
    {
        get; set;
    }

    public static void Initialize(string root, Action fail)
    {
        var conflicts = OwnedRoots.Where(name => EntryExists(Path.Combine(root, name))).ToArray();

        if (conflicts.Length > 0)
        {
            Console.Error.WriteLine(
                $"error YADG-INIT-001: Example workspace conflicts with existing entries (no files were changed): {string.Join(
                    ", ",
                    conflicts
                )}"
            );

            fail();
            return;
        }

        List<string> created = new();

        try
        {
            EnsureDirectory(root, created);

            var assembly = typeof(ExampleWorkspace).Assembly;

            foreach (var relative in Files)
            {
                var target = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));

                EnsureDirectory(Path.GetDirectoryName(target)!, created);

                using var resource = assembly.GetManifestResourceStream(ResourcePrefix + relative)
                    ?? throw new InvalidDataException($"Embedded example resource is missing: {relative}");

                BeforeFileCreated?.Invoke(relative);

                // Track only after exclusive creation succeeds, so rollback never removes a file this command did not create.
                using FileStream output = new(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);

                created.Add(target);
                resource.CopyTo(output);
            }
        }
        catch (Exception ex)
        {
            Rollback(created);

            Console.Error.WriteLine(
                $"error YADG-INIT-002: Example workspace extraction failed; files created by this command were removed. {ex.Message}"
            );

            fail();
            return;
        }

        Console.WriteLine(
            $"Initialized example workspace at {root} ({Files.Length} files).\n" +
            "Next steps: run yadg check --list to review the discovered documents, then yadg check for strict validation and yadg build for the authored DOCX and presentation.\n" +
            "For Word finalization run yadg render --renderer word; for LibreOffice run yadg render --renderer libreoffice. Rendering and presentation builds write only the owned output folders.\n" +
            "Edit YADG.md, chapters, slides, images and themes; keep YadgTemplates in sync with your content."
        );

    }

    // A link counts as an entry even when its target is missing, so broken links are conflicts.
    private static bool EntryExists(string path) =>
        File.Exists(path)
            || Directory.Exists(path)
            || new FileInfo(path).Attributes != (FileAttributes)(-1);

    private static void EnsureDirectory(string path, List<string> created)
    {
        Stack<string> missing = new();

        for (var current = path; !string.IsNullOrEmpty(current) && !Directory.Exists(current); current = Path.GetDirectoryName(
            current
        ))
        {
            missing.Push(current);
        }

        while (missing.Count > 0)
        {
            var directory = missing.Pop();

            Directory.CreateDirectory(directory);
            created.Add(directory);
        }
    }

    // Reverse creation order: files first, then only directories that are now empty.
    private static void Rollback(List<string> created)
    {
        for (var i = created.Count - 1; i >= 0; i--)
        {
            try
            {
                var entry = created[i];

                if (File.Exists(entry))
                {
                    File.Delete(entry);
                }
                else if (Directory.Exists(entry) && !Directory.EnumerateFileSystemEntries(entry).Any())
                {
                    Directory.Delete(entry);
                }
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
