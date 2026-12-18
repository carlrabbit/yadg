using Yadg.Core.Graphics;

namespace Yadg.Core;

public sealed record YadgWorkspace(
    string Root,
    IReadOnlyList<string> Sources,
    IReadOnlyList<string> Templates,
    YadgDocument Document,
    WorkspaceValues Values,
    IReadOnlyList<Diagnostic> Diagnostics
)
{
    public IReadOnlyList<WorkspaceLoader.ResolvedPresentation> Presentations { get; init; } = Array.Empty<WorkspaceLoader.ResolvedPresentation>();

    public IReadOnlyList<WorkspaceLoader.ResolvedDocument> Documents { get; init; } = Array.Empty<WorkspaceLoader.ResolvedDocument>();

    public bool IsValid => Diagnostics.All(d => !d.IsError);
}

public static class WorkspaceLoader
{
    public static YadgWorkspace LoadSelectedPresentation(
        string? requestedRoot,
        string id,
        string? templateOverride = null,
        IReadOnlyList<string>? sourcesOverride = null
    )
    {
        List<Diagnostic> diagnostics = new();
        var root = Path.GetFullPath(requestedRoot ?? Directory.GetCurrentDirectory());

        if (!Directory.Exists(root))
        {
            return Invalid(root, diagnostics, new("YADG-WS-001", $"Workspace directory does not exist: '{root}'."));
        }

        var marker = Path.Combine(root, "YADG.md");

        if (!File.Exists(marker))
        {
            return Invalid(root, diagnostics, new("YADG-WS-001", $"Missing workspace marker '{marker}'.", true, marker));
        }

        var values = WorkspaceValuesParser.Parse(marker, diagnostics, bindDocuments: false, bindPresentations: true);

        var declaration = values.Presentations.FirstOrDefault(
            candidate => string.Equals(candidate.Id, id, StringComparison.Ordinal)
        );

        if (declaration is null)
        {
            diagnostics.Add(
                new("YADG-PRESENTATION-SELECT-001", $"No configured presentation has ID '{id}'.", true, marker)
            );
        }

        if (declaration is not null
            && (templateOverride is not null || sourcesOverride is not null))
            declaration = declaration with
            {
                Template = templateOverride ?? declaration.Template,
                Sources = sourcesOverride ?? declaration.Sources
            };

        var selected = declaration is null
            ? Array.Empty<ResolvedPresentation>()
            : ResolvePresentations(root, new[] { declaration }, diagnostics).ToArray();

        if (selected.Length == 0
            && declaration is not null
            && !diagnostics.Any(diagnostic => diagnostic.IsError))
        {
            diagnostics.Add(
                new(
                    "YADG-PRESENTATION-SELECT-002",
                    $"Presentation '{id}' does not have a usable template and ordered source set.",
                    true,
                    marker
                )
            );
        }

        return new(root, Array.Empty<string>(), Array.Empty<string>(), EmptyDocument(), values, diagnostics)
        {
            Presentations = selected
        };
    }

    public static YadgWorkspace Load(string? requestedRoot = null, bool yolo = false)
=> LoadExplicit(requestedRoot, yolo, includeDocuments: true, includePresentations: true);

    public static YadgWorkspace LoadDocument(
        string? requestedRoot = null,
        bool yolo = false,
        string? id = null,
        Action<string>? sourceParsed = null,
        string? templateOverride = null,
        IReadOnlyList<string>? sourcesOverride = null
    ) =>
        LoadExplicit(
            requestedRoot,
            yolo,
            includeDocuments: true,
            includePresentations: false,
            documentId: id,
            sourceParsed: sourceParsed,
            documentTemplateOverride: templateOverride,
            documentSourcesOverride: sourcesOverride
        );

    public static YadgWorkspace LoadPresentation(string? requestedRoot = null, bool yolo = false) =>
        LoadExplicit(requestedRoot, yolo, includeDocuments: false, includePresentations: true);

    public static YadgWorkspace LoadConfig(
        string configPath,
        bool yolo = false,
        bool includeDocuments = true,
        bool includePresentations = true,
        string? documentId = null,
        string? presentationId = null,
        Action<string>? sourceParsed = null,
        string? documentTemplateOverride = null,
        IReadOnlyList<string>? documentSourcesOverride = null,
        string? presentationTemplateOverride = null,
        IReadOnlyList<string>? presentationSourcesOverride = null
    ) =>
        LoadExplicit(
            Path.GetDirectoryName(Path.GetFullPath(configPath)),
            yolo,
            includeDocuments,
            includePresentations,
            Path.GetFullPath(configPath),
            documentId,
            presentationId,
            sourceParsed,
            documentTemplateOverride,
            documentSourcesOverride,
            presentationTemplateOverride,
            presentationSourcesOverride
        );

    private static YadgWorkspace LoadExplicit(
        string? requestedRoot,
        bool yolo,
        bool includeDocuments,
        bool includePresentations,
        string? configPath = null,
        string? documentId = null,
        string? presentationId = null,
        Action<string>? sourceParsed = null,
        string? documentTemplateOverride = null,
        IReadOnlyList<string>? documentSourcesOverride = null,
        string? presentationTemplateOverride = null,
        IReadOnlyList<string>? presentationSourcesOverride = null
    )
    {
        List<Diagnostic> diagnostics = new();
        var root = Path.GetFullPath(requestedRoot ?? Directory.GetCurrentDirectory());

        if (!Directory.Exists(root))
        {
            return Invalid(root, diagnostics, new("YADG-WS-001", $"Workspace directory does not exist: '{root}'."));
        }

        var marker = configPath ?? Path.Combine(root, "YADG.md");

        if (!File.Exists(marker))
        {
            return Invalid(
                root,
                diagnostics,
                new(
                    configPath is null ? "YADG-WS-001" : "YADG-CONFIG-001",
                    $"Missing configuration file '{marker}'.",
                    true,
                    marker
                )
            );
        }

        var values = configPath is null
            ? WorkspaceValuesParser.Parse(marker, diagnostics, includeDocuments, includePresentations)
            : WorkspaceValuesParser.ParseDirectConfig(marker, diagnostics, includeDocuments, includePresentations);

        List<ResolvedDocument> documents = new();
        Dictionary<string, (ParseResult Parse, string Text)> parsedSources = new(StringComparer.OrdinalIgnoreCase);
        List<string> trackedTemplates = new List<string>();
        List<string> trackedSources = new List<string>();

        var documentDeclarations = values.Documents;

        if (documentId is not null)
        {
            var selected = values.Documents.FirstOrDefault(
                declaration => string.Equals(declaration.Id, documentId, StringComparison.Ordinal)
            );

            if (selected is null)
            {
                diagnostics.Add(
                    new("YADG-DOC-SELECT-001", $"No configured document artifact has ID '{documentId}'.", true, marker)
                );

                documentDeclarations = Array.Empty<WorkspaceArtifact>();
            }
            else
            {
                documentDeclarations = [
                    selected with
                    {
                        Template = documentTemplateOverride ?? selected.Template,
                        Sources = documentSourcesOverride ?? selected.Sources
                    }
                ];
            }
        }

        foreach (var declaration in documentDeclarations)
        {
            List<Diagnostic> artifactDiagnostics = new List<Diagnostic>();

            var template = ResolveExplicitPath(
                root,
                declaration.Template,
                ".docx",
                mustExist: true,
                marker,
                artifactDiagnostics,
                "document template"
            );

            List<string> sourcePaths = new();
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

            foreach (var source in declaration.Sources)
            {
                var resolved = ResolveExplicitPath(
                    root,
                    source,
                    ".md",
                    mustExist: true,
                    marker,
                    artifactDiagnostics,
                    "document source"
                );

                if (resolved is null)
                {
                    continue;
                }

                if (!seen.Add(resolved))
                {
                    artifactDiagnostics.Add(
                        new(
                            "YADG-CONFIG-020",
                            $"Document artifact '{declaration.Id}' repeats source '{source}'.",
                            true,
                            marker
                        )
                    );

                    continue;
                }

                if (HasNestedWorkspaceMarker(root, resolved))
                {
                    artifactDiagnostics.Add(
                        new(
                            "YADG-WS-002",
                            "Selected input crosses a nested YADG.md workspace boundary.",
                            true,
                            resolved
                        )
                    );

                    continue;
                }

                sourcePaths.Add(resolved);
                trackedSources.Add(resolved);
            }

            if (template is not null)
            {
                trackedTemplates.Add(template);
            }

            List<Diagnostic> parseDiagnostics = new();
            List<(string Location, ParseResult Result)> parseInputs = new List<(string Location, ParseResult Result)>();

            foreach (var sourcePath in sourcePaths)
            {
                if (!parsedSources.TryGetValue(sourcePath, out var cached))
                {
                    try
                    {
                        var text = File.ReadAllText(sourcePath);

                        if (yolo)
                        {
                            var graphicsLines = GraphicFence.GraphicBodyLines(text);

                            bool InsideGraphic(System.Text.RegularExpressions.Match match) =>
                                graphicsLines.Contains(text[..match.Index].Count(character => character == '\n'));

                            if (values.ThematicBreakPolicy == "error"
                                && System.Text.RegularExpressions.Regex.Matches(
                                    text,
                                    @"(?m)^\s{0,3}([-*_])(?:\s*\1){2,}\s*$"
                                ).Cast<System.Text.RegularExpressions.Match>().Any(
                                    match => !InsideGraphic(match)
                                ))
                            {
                                artifactDiagnostics.Add(
                                    new Diagnostic(
                                        "YADG-YOLO-MD-001",
                                        "Markdown thematic break omitted; fallback: no thematic-break output.",
                                        false,
                                        sourcePath
                                    )
                                    {
                                        IsDegradation = true
                                    }
                                );
                            }

                            if (values.CodeInlinePolicy == "error"
                                && System.Text.RegularExpressions.Regex.Matches(text, @"(?<!`)`[^`\r\n]+`(?!`)").Cast<System.Text.RegularExpressions.Match>().Any(
                                    match => !InsideGraphic(match)
                                ))
                            {
                                artifactDiagnostics.Add(
                                    new Diagnostic(
                                        "YADG-YOLO-MD-002",
                                        "Inline code styling is unsupported by the configured Markdown policy; fallback: preserve code text as plain text.",
                                        false,
                                        sourcePath
                                    )
                                    {
                                        IsDegradation = true
                                    }
                                );
                            }
                        }

                        var parsed = MarkdownDocumentParser.Parse(
                            text,
                            sourcePath,
                            yolo && values.ThematicBreakPolicy == "error" ? "ignore" : values.ThematicBreakPolicy,
                            yolo && values.CodeInlinePolicy == "error" ? "ignore" : values.CodeInlinePolicy,
                            values.DiagramsAutoDetect
                        );

                        cached = (parsed, text);
                        parsedSources.Add(sourcePath, cached);
                        sourceParsed?.Invoke(sourcePath);
                    }
                    catch (Exception ex)
                    {
                        artifactDiagnostics.Add(
                            new(
                                "YADG-WS-009",
                                $"Unable to read selected Markdown source: {ex.Message}",
                                true,
                                sourcePath
                            )
                        );

                        continue;
                    }
                }

                var result = cached.Parse;

                if (result.Document is not null)
                {
                    result = result with
                    {
                        Document = ValueSubstitution.ApplyToDocument(
                            result.Document,
                            values.Values,
                            yolo,
                            artifactDiagnostics,
                            sourcePath
                        )
                    };
                }

                parseInputs.Add((sourcePath, result));
            }

            var model = MarkdownDocumentParser.Merge(parseInputs, parseDiagnostics) with
            {
                ReferenceFormatting = values.References
            };

            artifactDiagnostics.AddRange(parseDiagnostics);
            model = AssetValidation.AttachAndValidate(model, root, artifactDiagnostics, yolo);

            model = DiagramForgeAdapter.RenderFigures(
                model,
                values.DiagramForgeThemeJson,
                artifactDiagnostics,
                values.ResolvedGraphicsTheme
            );

            if (template is null || sourcePaths.Count != declaration.Sources.Count)
            {
                artifactDiagnostics.Add(
                    new(
                        "YADG-CONFIG-022",
                        $"Document artifact '{declaration.Id}' has no complete effective template/source set.",
                        true,
                        marker
                    )
                );
            }

            documents.Add(new(declaration, template ?? string.Empty, sourcePaths, model, artifactDiagnostics));
            diagnostics.AddRange(artifactDiagnostics);
        }

        var presentationDeclarations = values.Presentations;

        if (presentationId is not null)
        {
            var selected = values.Presentations.FirstOrDefault(
                item => string.Equals(item.Id, presentationId, StringComparison.Ordinal)
            );

            if (selected is null)
            {
                diagnostics.Add(
                    new(
                        "YADG-PRESENTATION-SELECT-001",
                        $"No configured presentation has ID '{presentationId}'.",
                        true,
                        marker
                    )
                );

                presentationDeclarations = Array.Empty<PresentationDeclaration>();
            }
            else
                presentationDeclarations = [
                    selected with
                {
                    Template = presentationTemplateOverride ?? selected.Template,
                    Sources = presentationSourcesOverride ?? selected.Sources
                }
                ];
        }

        var presentations = includePresentations
            ? ResolvePresentations(root, presentationDeclarations, diagnostics)
            : Array.Empty<ResolvedPresentation>();

        var allBlocks = documents.FirstOrDefault()?.Document ?? EmptyDocument();
        var aggregateSources = trackedSources.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var aggregateTemplates = trackedTemplates.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        if (includeDocuments
            && includePresentations
            && values.Documents.Count == 0
            && values.Presentations.Count == 0)
        {
            diagnostics.Add(
                new("YADG-WS-003", "Workspace declares no document or presentation artifacts.", true, marker)
            );
        }

        return new(root, aggregateSources, aggregateTemplates, allBlocks, values, diagnostics)
        {
            Presentations = presentations,
            Documents = documents
        };

        static string? ResolveExplicitPath(
            string root,
            string path,
            string extension,
            bool mustExist,
            string location,
            List<Diagnostic> output,
            string role
        )
        {
            try
            {
                if (Path.IsPathRooted(path)
                    || path.Contains('*')
                    || path.Contains('?'))
                {
                    throw new InvalidDataException("Configured paths must be local relative paths without patterns.");
                }

                var full = Path.GetFullPath(Path.Combine(root, path));
                var relative = Path.GetRelativePath(root, full);

                if (relative == ".."
                    || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    || Path.IsPathRooted(relative))
                {
                    throw new InvalidDataException("Configured paths must remain inside the effective authoring root.");
                }

                if (!Path.GetExtension(full).Equals(extension, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Configured {role} must use the {extension} extension.");
                }

                if (mustExist && !File.Exists(full))
                {
                    throw new FileNotFoundException($"Configured {role} does not exist.", full);
                }

                if (mustExist && IsLinkedEscape(root, full))
                {
                    throw new InvalidDataException(
                        $"Configured {role} resolves through a link outside the effective authoring root."
                    );
                }

                return full;
            }
            catch (Exception ex)
            {
                output.Add(new("YADG-CONFIG-023", $"Invalid {role} '{path}': {ex.Message}", true, location));
                return null;
            }
        }

    }

    public sealed record ResolvedDocument(
        WorkspaceArtifact Declaration,
        string TemplatePath,
        IReadOnlyList<string> SourcePaths,
        YadgDocument Document,
        IReadOnlyList<Diagnostic> Diagnostics
    );

    private static YadgWorkspace Invalid(
        string root,
        List<Diagnostic> diagnostics,
        Diagnostic diagnostic
    )
    {
        diagnostics.Add(diagnostic);

        return new(
            root,
            Array.Empty<string>(),
            Array.Empty<string>(),
            new YadgDocument(
                Array.Empty<YadgBlock>(),
                new Dictionary<string, YadgSection>(),
                new Dictionary<string, YadgTable>(),
                new Dictionary<string, YadgFigure>()
            ),
            WorkspaceValues.Empty,
            diagnostics
        );
    }

    private static YadgDocument EmptyDocument() => new(
        Array.Empty<YadgBlock>(),
        new Dictionary<string, YadgSection>(),
        new Dictionary<string, YadgTable>(),
        new Dictionary<string, YadgFigure>()
    );

    private static IReadOnlyList<ResolvedPresentation> ResolvePresentations(
        string root,
        IReadOnlyList<PresentationDeclaration> declarations,
        List<Diagnostic> diagnostics
    )
    {
        List<ResolvedPresentation> resolved = new();
        HashSet<string> outputs = new(StringComparer.OrdinalIgnoreCase);

        foreach (var declaration in declarations)
        {
            var template = ResolveContained(root, declaration.Template);

            if (template is null
                || !Path.GetExtension(template).Equals(".pptx", StringComparison.OrdinalIgnoreCase)
                || !File.Exists(template))
            {
                diagnostics.Add(
                    new(
                        "YADG-PRESENTATION-CONFIG-012",
                        $"Presentation '{declaration.Id}' template must be an existing workspace-relative .pptx file: '{declaration.Template}'.",
                        true,
                        Path.Combine(root, "YADG.md")
                    )
                );
            }

            List<string> sourcePaths = new();
            HashSet<string> seenSources = new(StringComparer.OrdinalIgnoreCase);

            foreach (var source in declaration.Sources)
            {
                var full = ResolveContained(root, source);

                if (full is null
                    || !Path.GetExtension(full).Equals(".md", StringComparison.OrdinalIgnoreCase)
                    || !File.Exists(full)
                    || HasNestedWorkspaceMarker(root, full))
                {
                    diagnostics.Add(
                        new(
                            "YADG-PRESENTATION-CONFIG-013",
                            $"Presentation '{declaration.Id}' source must be an existing workspace-relative .md file that does not cross a nested workspace marker: '{source}'.",
                            true,
                            Path.Combine(root, "YADG.md")
                        )
                    );

                    continue;
                }

                if (!seenSources.Add(full))
                {
                    diagnostics.Add(
                        new(
                            "YADG-PRESENTATION-CONFIG-014",
                            $"Presentation '{declaration.Id}' lists source more than once: '{source}'.",
                            true,
                            Path.Combine(root, "YADG.md")
                        )
                    );
                }
                else
                {
                    sourcePaths.Add(full);
                }
            }

            if (!outputs.Add(declaration.Output))
            {
                diagnostics.Add(
                    new(
                        "YADG-PRESENTATION-CONFIG-008",
                        $"Duplicate presentation output basename '{declaration.Output}' (case-insensitive).",
                        true,
                        Path.Combine(root, "YADG.md")
                    )
                );
            }

            if (template is not null && sourcePaths.Count > 0)
            {
                resolved.Add(new(declaration, template, sourcePaths));
            }
        }

        return resolved;
    }

    private static string? ResolveContained(string root, string path)
    {
        try
        {
            if (Path.IsPathRooted(path)
                || Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile
                || path.Contains('*')
                || path.Contains('?'))
            {
                return null;
            }

            var full = Path.GetFullPath(Path.Combine(root, path));
            var relative = Path.GetRelativePath(root, full);

            if (relative == ".."
                || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || Path.IsPathRooted(relative)
                || !File.Exists(full)
                || IsLinkedEscape(root, full))
            {
                return null;
            }

            return full;
        }
        catch
        {
            return null;
        }
    }

    private static bool HasNestedWorkspaceMarker(string root, string source)
    {
        var directory = Path.GetDirectoryName(source);

        while (directory is not null && !string.Equals(directory, root, StringComparison.OrdinalIgnoreCase))
        {
            if (File.Exists(Path.Combine(directory, "YADG.md")))
            {
                return true;
            }

            directory = Path.GetDirectoryName(directory);
        }

        return false;
    }

    private static bool IsLinkedEscape(string root, string candidate)
    {
        var rootFull = Path.GetFullPath(root);
        var current = Path.GetFullPath(candidate);

        while (!string.Equals(current, rootFull, StringComparison.OrdinalIgnoreCase))
        {
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);

            try
            {
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    var target = info.ResolveLinkTarget(true);

                    if (target is null)
                    {
                        return true;
                    }

                    var resolved = Path.GetFullPath(target.FullName);
                    var relative = Path.GetRelativePath(rootFull, resolved);

                    if (relative == ".."
                        || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                        || Path.IsPathRooted(relative))
                    {
                        return true;
                    }

                    current = resolved;
                }
            }
            catch
            {
                return true;
            }

            var parent = Path.GetDirectoryName(current);

            if (parent is null || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            current = parent;
        }

        return false;
    }

    private static bool IsWithin(string parent, string child)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(parent), Path.GetFullPath(child));

        return relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }

    public sealed record ResolvedPresentation(
        PresentationDeclaration Declaration,
        string TemplatePath,
        IReadOnlyList<string> SourcePaths
    );

}
