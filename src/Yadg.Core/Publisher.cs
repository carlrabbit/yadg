namespace Yadg.Core;

public sealed record PublishResult(
    bool Success,
    IReadOnlyList<Diagnostic> Diagnostics,
    string? Destination = null,
    int PublishedCount = 0
);

public static class Publisher
{
    public static PublishResult Publish(YadgWorkspace workspace, string? cliPath = null)
    {
        var result = Publish(workspace.Root, cliPath, workspace.Values.PublishPath);

        return result with
        {
            Diagnostics = workspace.Diagnostics.Where(d => d.IsError).Concat(result.Diagnostics).ToArray()
        };
    }

    public static PublishResult Publish(
        string workspaceRoot,
        string? cliPath,
        string? configuredPath
    )
    {
        List<Diagnostic> diagnostics = new();
        var root = Path.GetFullPath(workspaceRoot);

        if (!Directory.Exists(root))
        {
            diagnostics.Add(new("YADG-PUBLISH-010", $"Workspace directory does not exist: '{root}'.", true, root));
        }

        var configured = string.IsNullOrWhiteSpace(cliPath) ? configuredPath : cliPath;

        if (string.IsNullOrWhiteSpace(configured))
        {
            diagnostics.Add(
                new(
                    "YADG-PUBLISH-001",
                    "No effective publication destination was provided. Use --publish-path or YADG.md publish.path.",
                    true,
                    root
                )
            );
        }

        var destination = configured is null
            ? null
            : Path.GetFullPath(
                Path.IsPathRooted(configured)
                    ? configured
                    : Path.Combine(root, configured)
            );

        if (destination is not null && IsReserved(destination, root))
        {
            diagnostics.Add(
                new(
                    "YADG-PUBLISH-002",
                    $"Publication destination is reserved or underneath a reserved YADG directory: '{destination}'.",
                    true,
                    destination
                )
            );
        }

        var source = Path.Combine(root, "YadgWords");

        if (!Directory.Exists(source))
        {
            diagnostics.Add(
                new("YADG-PUBLISH-003", $"Finalized DOCX directory does not exist: '{source}'.", true, source)
            );
        }

        var inputs = Directory.Exists(source)
            ? Directory.EnumerateFiles(source, "*.docx", SearchOption.TopDirectoryOnly).OrderBy(
                p => p,
                StringComparer.Ordinal
            ).ToArray()
            : Array.Empty<string>();

        if (inputs.Length == 0)
        {
            diagnostics.Add(
                new("YADG-PUBLISH-004", $"No top-level finalized DOCX files were found in '{source}'.", true, source)
            );
        }

        foreach (var input in inputs)
        {
            if ((File.GetAttributes(input) & FileAttributes.Directory) != 0)
            {
                diagnostics.Add(
                    new("YADG-PUBLISH-005", $"Publish input is not a regular file: '{input}'.", true, input)
                );
            }
        }

        if (destination is not null && File.Exists(destination))
        {
            diagnostics.Add(
                new(
                    "YADG-PUBLISH-006",
                    $"Publication destination is an existing file: '{destination}'.",
                    true,
                    destination
                )
            );
        }

        if (diagnostics.Any(d => d.IsError))
        {
            return new(false, diagnostics, destination);
        }

        try
        {
            Directory.CreateDirectory(destination!);

            int published = 0;

            foreach (var input in inputs)
            {
                // Each file is an independent publication unit; earlier committed siblings remain published on cancellation.
                OperationCancellation.Checkpoint("publish-unit");

                var final = Path.Combine(destination!, Path.GetFileName(input));
                var temp = Path.Combine(destination!, ".yadg-publish-" + Guid.NewGuid().ToString("N") + ".tmp");

                try
                {
                    File.Copy(input, temp, true);
                    // Staged copy is complete; a request is acknowledged before the previous destination is replaced.
                    OperationCancellation.Checkpoint("publish-replace");
                    File.Move(temp, final, true);
                    published++;
                }
                catch (Exception ex) when (ex is not OperationCancelledException)
                {
                    diagnostics.Add(
                        new("YADG-PUBLISH-007", $"Unable to publish '{input}' to '{final}': {ex.Message}", true, input)
                    );

                    return new(false, diagnostics, destination, published);
                }
                finally
                {
                    // Owned staging is removed on success, failure and cancellation; the previous destination file is untouched unless the move completed.
                    try
                    {
                        if (File.Exists(temp))
                        {
                            File.Delete(temp);
                        }
                    }
                    catch
                    {
                    }
                }
            }

            return new(true, diagnostics, destination, published);
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            diagnostics.Add(
                new(
                    "YADG-PUBLISH-008",
                    $"Unable to prepare publication destination '{destination}': {ex.Message}",
                    true,
                    destination
                )
            );

            return new(false, diagnostics, destination);
        }
    }

    /// <summary>Publishes only the configured finalized artifacts for the requested domains and IDs.</summary>
    public static PublishResult PublishConfigured(
        string workspaceRoot,
        string? cliPath,
        string? configuredPath,
        IReadOnlyList<WorkspaceArtifact> documents,
        IReadOnlyList<PresentationDeclaration> presentations,
        bool includeDocuments = true,
        bool includePresentations = true,
        string? documentId = null,
        string? presentationId = null
    )
    {
        List<Diagnostic> diagnostics = new();
        var root = Path.GetFullPath(workspaceRoot);
        var configured = string.IsNullOrWhiteSpace(cliPath) ? configuredPath : cliPath;

        if (string.IsNullOrWhiteSpace(configured))
        {
            diagnostics.Add(
                new(
                    "YADG-PUBLISH-001",
                    "No effective publication destination was provided. Use --publish-path or the domain publish.path setting.",
                    true,
                    root
                )
            );

            return new(false, diagnostics);
        }

        var destination = Path.GetFullPath(Path.IsPathRooted(configured) ? configured : Path.Combine(root, configured));

        if (IsReserved(destination, root))
        {
            diagnostics.Add(
                new(
                    "YADG-PUBLISH-002",
                    $"Publication destination is reserved or underneath an owned YADG directory: '{destination}'.",
                    true,
                    destination
                )
            );
        }

        if (File.Exists(destination))
            diagnostics.Add(
                new(
                    "YADG-PUBLISH-006",
                    $"Publication destination is an existing file: '{destination}'.",
                    true,
                    destination
                )
            );

        var selectedDocuments = includeDocuments
            ? documents.Where(item => documentId is null || item.Id == documentId).ToArray()
            : Array.Empty<WorkspaceArtifact>();

        var selectedPresentations = includePresentations
            ? presentations.Where(item => presentationId is null || item.Id == presentationId).ToArray()
            : Array.Empty<PresentationDeclaration>();

        if (documentId is not null && selectedDocuments.Length == 0)
            diagnostics.Add(
                new("YADG-PUBLISH-011", $"No configured document artifact has ID '{documentId}'.", true, root)
            );

        if (presentationId is not null && selectedPresentations.Length == 0)
            diagnostics.Add(
                new("YADG-PUBLISH-012", $"No configured presentation artifact has ID '{presentationId}'.", true, root)
            );

        List<string> inputs = new();

        foreach (var item in selectedDocuments)
        {
            var docx = Path.Combine(root, "YadgWords", item.Output);

            if (!File.Exists(docx))
                diagnostics.Add(new("YADG-PUBLISH-003", $"Required finalized DOCX is missing: '{docx}'.", true, docx));
            else
                inputs.Add(docx);

            var pdf = Path.Combine(root, "YadgPdfs", Path.ChangeExtension(item.Output, ".pdf"));

            if (File.Exists(pdf))
                inputs.Add(pdf);
        }

        foreach (var item in selectedPresentations)
        {
            var pptx = Path.Combine(root, "YadgPresentations", item.Output);

            if (!File.Exists(pptx))
                diagnostics.Add(new("YADG-PUBLISH-013", $"Required finalized PPTX is missing: '{pptx}'.", true, pptx));
            else
                inputs.Add(pptx);
        }

        HashSet<string> outputNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var input in inputs)
        {
            if (!outputNames.Add(Path.GetFileName(input)))
                diagnostics.Add(
                    new(
                        "YADG-PUBLISH-014",
                        $"Publication filename collision: '{Path.GetFileName(input)}'.",
                        true,
                        input
                    )
                );
        }

        if (selectedDocuments.Length == 0 && selectedPresentations.Length == 0)
            diagnostics.Add(new("YADG-PUBLISH-015", "No declared artifacts were selected for publication.", true, root));

        if (diagnostics.Any(item => item.IsError))
            return new(false, diagnostics, destination);

        try
        {
            Directory.CreateDirectory(destination);

            int published = 0;

            foreach (var input in inputs)
            {
                OperationCancellation.Checkpoint("publish-unit");

                var target = Path.Combine(destination, Path.GetFileName(input));
                var temp = Path.Combine(destination, ".yadg-publish-" + Guid.NewGuid().ToString("N") + ".tmp");

                try
                {
                    File.Copy(input, temp, true);
                    OperationCancellation.Checkpoint("publish-replace");
                    File.Move(temp, target, true);
                    published++;
                }
                finally
                {
                    if (File.Exists(temp))
                        File.Delete(temp);
                }
            }

            return new(true, diagnostics, destination, published);
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            diagnostics.Add(new("YADG-PUBLISH-008", $"Unable to publish artifacts: {ex.Message}", true, destination));
            return new(false, diagnostics, destination);
        }
    }

    private static bool IsReserved(string candidate, string root)
    {
        var full = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        foreach (var name in new[] { "YadgTemplates", "YadgPreWords", "YadgWords", "YadgPdfs", "YadgPresentations" })
        {
            var reserved = Path.Combine(root, name).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(full, reserved, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(reserved + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
