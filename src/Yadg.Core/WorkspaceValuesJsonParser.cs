using System.Text.Json;
using System.Text.RegularExpressions;
using Yadg.Core.Graphics;

namespace Yadg.Core;

/// <summary>Semantic binders for workspace-owned JSON sections.</summary>
public static class WorkspaceValuesJsonParser
{
    private static readonly Regex ValueId = new("^[A-Za-z][A-Za-z0-9_-]*$", RegexOptions.Compiled);

    public static WorkspaceValues BindShared(
        JsonElement root,
        string location,
        List<Diagnostic> diagnostics,
        bool bindDocuments = true,
        bool bindPresentations = true
    )
    {
        ValidateDefaults(root, location, diagnostics);

        Dictionary<string, string> values = new(StringComparer.Ordinal);
        var thematicBreak = "error";
        var codeInline = "style";
        bool autoDetect = false;
        string? diagramThemePath = null;
        string? graphicThemeSelector = null;
        var references = ReferenceFormatting.Default;
        bool defaultsYolo = false;
        bool defaultsVerbose = false;
        Dictionary<string, JsonElement> operations = new(StringComparer.Ordinal);

        foreach (var section in new[] { "init", "templateRepair", "graphicsPreview" })
            if (root.TryGetProperty(section, out var utilitySettings))
                operations[section] = utilitySettings.Clone();

        string? publishPath = null;
        string? presentationPublishPath = null;
        var configDirectory = Path.GetDirectoryName(Path.GetFullPath(location)) ?? Directory.GetCurrentDirectory();

        if (root.TryGetProperty("defaults", out var defaults) && defaults.ValueKind == JsonValueKind.Object)
        {
            if (defaults.TryGetProperty("yolo", out var defaultYolo)
                && defaultYolo.ValueKind is JsonValueKind.True or JsonValueKind.False)
                defaultsYolo = defaultYolo.GetBoolean();

            if (defaults.TryGetProperty("verbose", out var defaultVerbose)
                && defaultVerbose.ValueKind is JsonValueKind.True or JsonValueKind.False)
                defaultsVerbose = defaultVerbose.GetBoolean();
        }

        BindDomainOperations("document", bindDocuments);
        BindDomainOperations("presentation", bindPresentations);

        if (root.TryGetProperty("values", out var valuesObject))
        {
            if (valuesObject.ValueKind != JsonValueKind.Object)
            {
                Error("'values' must be an object.");
            }
            else
            {
                foreach (var property in valuesObject.EnumerateObject())
                {
                    if (!ValueId.IsMatch(property.Name)
                        || property.Value.ValueKind != JsonValueKind.String
                        || property.Value.GetString() is not { } value
                        || value.Contains('\r')
                        || value.Contains('\n'))
                    {
                        Error($"Workspace value '{property.Name}' must be a single-line string with a valid ID.");
                        continue;
                    }

                    values[property.Name] = value;
                }
            }
        }

        if (root.TryGetProperty("markdown", out var markdown))
        {
            if (markdown.ValueKind != JsonValueKind.Object)
            {
                Error("'markdown' must be an object.");
            }
            else
            {
                WorkspaceJsonConfiguration.ValidateProperties(
                    markdown,
                    new(["thematicBreak", "codeInline"], StringComparer.Ordinal),
                    "markdown",
                    location,
                    diagnostics
                );

                thematicBreak = ReadMode(markdown, "thematicBreak", "error", ["error", "ignore"], "markdown");
                codeInline = ReadMode(markdown, "codeInline", "style", ["error", "ignore", "style"], "markdown");
            }
        }

        if (root.TryGetProperty("diagrams", out var diagrams))
        {
            if (diagrams.ValueKind != JsonValueKind.Object)
            {
                Error("'diagrams' must be an object.");
            }
            else
            {
                WorkspaceJsonConfiguration.ValidateProperties(
                    diagrams,
                    new(["autoDetect", "diagramforgeTheme"], StringComparer.Ordinal),
                    "diagrams",
                    location,
                    diagnostics
                );

                if (diagrams.TryGetProperty("autoDetect", out var detect))
                {
                    if (detect.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        autoDetect = detect.GetBoolean();
                    }
                    else
                    {
                        Error("diagrams.autoDetect must be a boolean.");
                    }
                }

                diagramThemePath = ReadOptionalString(diagrams, "diagramforgeTheme", "diagrams");
            }
        }

        if (root.TryGetProperty("graphics", out var graphics))
        {
            if (graphics.ValueKind != JsonValueKind.Object)
            {
                Error("'graphics' must be an object.");
            }
            else
            {
                WorkspaceJsonConfiguration.ValidateProperties(
                    graphics,
                    new(["theme"], StringComparer.Ordinal),
                    "graphics",
                    location,
                    diagnostics
                );

                graphicThemeSelector = ReadOptionalString(graphics, "theme", "graphics");
            }
        }

        if (bindDocuments && root.TryGetProperty("references", out var refs))
        {
            if (refs.ValueKind != JsonValueKind.Object)
            {
                Error("'references' must be an object.");
            }
            else
            {
                WorkspaceJsonConfiguration.ValidateProperties(
                    refs,
                    new(["headings", "figures", "tables"], StringComparer.Ordinal),
                    "references",
                    location,
                    diagnostics
                );

                references = new(
                    ReadMode(refs, "headings", "number", ["number"], "references"),
                    ReadMode(refs, "figures", "number", ["number", "label-number"], "references"),
                    ReadMode(refs, "tables", "number", ["number", "label-number"], "references")
                );
            }
        }

        if (bindDocuments
            && root.TryGetProperty("document", out var document)
            && document.ValueKind == JsonValueKind.Object
            && document.TryGetProperty("publish", out var publish))
        {
            if (publish.ValueKind != JsonValueKind.Object)
            {
                Error("document.publish must be an object.");
            }
            else
            {
                WorkspaceJsonConfiguration.ValidateProperties(
                    publish,
                    new(["path"], StringComparer.Ordinal),
                    "document.publish",
                    location,
                    diagnostics
                );

                publishPath = ReadOptionalString(publish, "path", "document.publish");
            }
        }

        if (bindPresentations
            && root.TryGetProperty("presentation", out var presentation)
            && presentation.ValueKind == JsonValueKind.Object
            && presentation.TryGetProperty("publish", out var presentationPublish))
        {
            if (presentationPublish.ValueKind != JsonValueKind.Object)
            {
                Error("presentation.publish must be an object.");
            }
            else
            {
                WorkspaceJsonConfiguration.ValidateProperties(
                    presentationPublish,
                    new(["path"], StringComparer.Ordinal),
                    "presentation.publish",
                    location,
                    diagnostics
                );

                presentationPublishPath = ReadOptionalString(presentationPublish, "path", "presentation.publish");
            }
        }

        string? themeJson = null;

        if (diagramThemePath is not null)
        {
            themeJson = DiagramForgeThemeConfiguration.LoadThemeJson(
                configDirectory,
                diagramThemePath,
                location,
                diagnostics
            );
        }

        var graphicsTheme = GraphicTheme.Resolve(
            graphicThemeSelector ?? "light",
            configDirectory,
            diagnostics,
            location
        );

        var presentations = bindPresentations
            ? WorkspaceJsonConfiguration.ReadArtifacts(root, "presentation", location, configDirectory, diagnostics)
                .Select(
                    artifact => new PresentationDeclaration(
                        artifact.Id,
                        artifact.Template,
                        artifact.Sources,
                        artifact.Output
                    )
                )
                .ToArray()
            : Array.Empty<PresentationDeclaration>();

        return new WorkspaceValues(values)
        {
            PublishPath = publishPath,
            PresentationPublishPath = presentationPublishPath,
            ThematicBreakPolicy = thematicBreak,
            CodeInlinePolicy = codeInline,
            DiagramsAutoDetect = autoDetect,
            References = references,
            DiagramForgeThemeJson = themeJson,
            ResolvedGraphicsTheme = graphicsTheme,
            Presentations = presentations,
            Documents = bindDocuments
                ? WorkspaceJsonConfiguration.ReadArtifacts(root, "document", location, configDirectory, diagnostics)
                : Array.Empty<WorkspaceArtifact>(),
            DefaultYolo = defaultsYolo,
            DefaultVerbose = defaultsVerbose,
            Operations = operations
        };

        string ReadMode(
            JsonElement element,
            string key,
            string fallback,
            string[] allowed,
            string path
        )
        {
            if (!element.TryGetProperty(key, out var property))
            {
                return fallback;
            }

            if (property.ValueKind != JsonValueKind.String
                || property.GetString() is not { } mode
                || !allowed.Contains(mode, StringComparer.Ordinal))
            {
                Error($"{path}.{key} must be one of: {string.Join(", ", allowed)}.");
                return fallback;
            }

            return mode;
        }

        string? ReadOptionalString(
            JsonElement element,
            string key,
            string path
        )
        {
            if (!element.TryGetProperty(key, out var property))
            {
                return null;
            }

            if (property.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(property.GetString()))
            {
                Error($"{path}.{key} must be a non-empty string.");
                return null;
            }

            return property.GetString();
        }

        void Error(string message) => diagnostics.Add(new("YADG-CONFIG-021", message, true, location));

        void BindDomainOperations(string name, bool enabled)
        {
            if (!enabled
                || !root.TryGetProperty(name, out var domain)
                || domain.ValueKind != JsonValueKind.Object)
                return;

            foreach (var operation in name == "document"
                ? new[] { "check", "build", "render", "publish", "inspect" }
                : new[] { "check", "build", "publish" })
                if (domain.TryGetProperty(operation, out var settings))
                    operations[$"{name}.{operation}"] = settings.Clone();
        }
    }

    public static WorkspaceValues BindUtility(
        JsonElement root,
        string location,
        string section,
        List<Diagnostic> diagnostics
    )
    {
        Dictionary<string, JsonElement> operations = new(StringComparer.Ordinal);
        GraphicTheme? graphicsTheme = null;

        if (root.TryGetProperty(section, out var settings))
        {
            ValidateUtilitySection(settings, location, section, diagnostics);
            operations[section] = settings.Clone();
        }

        if (section == "graphicsPreview")
        {
            var selector = "light";

            if (root.TryGetProperty("graphics", out var graphics))
            {
                if (graphics.ValueKind != JsonValueKind.Object)
                    diagnostics.Add(new("YADG-CONFIG-021", "graphics must be an object.", true, location));
                else
                {
                    WorkspaceJsonConfiguration.ValidateProperties(
                        graphics,
                        new(["theme"], StringComparer.Ordinal),
                        "graphics",
                        location,
                        diagnostics
                    );

                    if (graphics.TryGetProperty("theme", out var theme))
                    {
                        if (theme.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(theme.GetString()))
                            diagnostics.Add(
                                new("YADG-CONFIG-021", "graphics.theme must be a non-empty string.", true, location)
                            );
                        else
                            selector = theme.GetString()!;
                    }
                }
            }

            var directory = Path.GetDirectoryName(Path.GetFullPath(location)) ?? Directory.GetCurrentDirectory();

            graphicsTheme = GraphicTheme.Resolve(selector, directory, diagnostics, location);
        }

        return new WorkspaceValues(new Dictionary<string, string>(StringComparer.Ordinal))
        {
            Operations = operations,
            ResolvedGraphicsTheme = graphicsTheme
        };
    }

    private static void ValidateUtilitySection(
        JsonElement value,
        string location,
        string name,
        List<Diagnostic> diagnostics
    )
    {
        var allowed = name switch
        {
            "init" => new HashSet<string>(["example", "format"], StringComparer.Ordinal),
            "templateRepair" => new HashSet<string>(
                ["path", "output", "dryRun", "component", "layout", "columns"],
                StringComparer.Ordinal
            ),
            "graphicsPreview" => new HashSet<string>(["source", "output", "id"], StringComparer.Ordinal),
            _ => new HashSet<string>(StringComparer.Ordinal)
        };

        if (value.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(new("YADG-CONFIG-021", $"{name} must be an object.", true, location));
            return;
        }

        WorkspaceJsonConfiguration.ValidateProperties(value, allowed, name, location, diagnostics);

        foreach (var property in value.EnumerateObject())
        {
            if (name == "templateRepair" && property.Name == "dryRun"
                || name == "init" && property.Name == "example")
            {
                if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    diagnostics.Add(
                        new("YADG-CONFIG-021", $"{name}.{property.Name} must be a boolean.", true, location)
                    );
            }
            else if (name == "templateRepair" && property.Name == "columns")
            {
                if (property.Value.ValueKind != JsonValueKind.Number
                    || !property.Value.TryGetInt32(out var columns)
                    || columns is < 1 or > 8)
                    diagnostics.Add(
                        new(
                            "YADG-CONFIG-021",
                            "templateRepair.columns must be an integer from 1 through 8.",
                            true,
                            location
                        )
                    );
            }
            else if (property.Value.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(property.Value.GetString()))
                diagnostics.Add(
                    new("YADG-CONFIG-021", $"{name}.{property.Name} must be a non-empty string.", true, location)
                );
        }
    }

    private static void ValidateDefaults(
        JsonElement root,
        string location,
        List<Diagnostic> diagnostics
    )
    {
        if (!root.TryGetProperty("defaults", out var defaults))
            return;

        if (defaults.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(new("YADG-CONFIG-021", "defaults must be an object.", true, location));
            return;
        }

        WorkspaceJsonConfiguration.ValidateProperties(
            defaults,
            new HashSet<string>(["yolo", "verbose"], StringComparer.Ordinal),
            "defaults",
            location,
            diagnostics
        );

        foreach (var item in defaults.EnumerateObject())
            if (item.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                diagnostics.Add(new("YADG-CONFIG-021", $"defaults.{item.Name} must be a boolean.", true, location));
    }
}
