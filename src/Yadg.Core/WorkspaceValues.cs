using System.Text;
using System.Text.Json;
using Yadg.Core.Graphics;

namespace Yadg.Core;

public sealed record WorkspaceValues(IReadOnlyDictionary<string, string> Values)
{
    public ReferenceFormatting References { get; init; } = ReferenceFormatting.Default;

    public string? PublishPath
    {
        get; init;
    }

    public string? PresentationPublishPath
    {
        get; init;
    }

    public string ThematicBreakPolicy { get; init; } = "error";

    public string CodeInlinePolicy { get; init; } = "style";

    public bool DiagramsAutoDetect
    {
        get; init;
    }

    public string? DiagramForgeThemeJson
    {
        get; init;
    }

    public GraphicTheme? ResolvedGraphicsTheme
    {
        get; init;
    }

    public IReadOnlyList<PresentationDeclaration> Presentations { get; init; } = Array.Empty<PresentationDeclaration>();

    public IReadOnlyList<WorkspaceArtifact> Documents { get; init; } = Array.Empty<WorkspaceArtifact>();

    public bool DefaultYolo
    {
        get; init;
    }

    public bool DefaultVerbose
    {
        get; init;
    }

    public IReadOnlyDictionary<string, JsonElement> Operations
    {
        get; init;
    } = new Dictionary<string, JsonElement>(
        StringComparer.Ordinal
    );

    public JsonElement? Operation(string domain, string operation) =>
        Operations.TryGetValue($"{domain}.{operation}", out var value) ? value : null;

    public JsonElement? UtilityOperation(string name) =>
        Operations.TryGetValue(name, out var value) ? value : null;

    public static WorkspaceValues Empty { get; } = new(new Dictionary<string, string>(StringComparer.Ordinal));
}

public sealed record PresentationDeclaration(
    string Id,
    string Template,
    IReadOnlyList<string> Sources,
    string Output
);

/// <summary>Reads YADG-owned JSON payloads and binds their shared semantic settings.</summary>
public static class WorkspaceValuesParser
{
    public static (IReadOnlyList<WorkspaceArtifact> Documents, IReadOnlyList<PresentationDeclaration> Presentations, string? DocumentPath, string? PresentationPath, bool DefaultYolo, bool DefaultVerbose, IReadOnlyDictionary<string, JsonElement> Operations) ParsePublicationConfig(
        string path,
        List<Diagnostic> diagnostics,
        bool includeDocuments = true,
        bool includePresentations = true,
        bool direct = false
    )
    {
        using var json = direct
            ? WorkspaceJsonConfiguration.ReadDirect(path, diagnostics)
            : WorkspaceJsonConfiguration.ReadMarker(path, diagnostics);

        if (json is null)
            return (Array.Empty<WorkspaceArtifact>(), Array.Empty<PresentationDeclaration>(), null, null, false, false, new Dictionary<string, JsonElement>());

        var root = json.RootElement;
        var configDirectory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? Directory.GetCurrentDirectory();

        var defaultsYolo = root.TryGetProperty("defaults", out var defaults)
            && defaults.ValueKind == JsonValueKind.Object
            && defaults.TryGetProperty("yolo", out var yolo)
            && yolo.ValueKind is JsonValueKind.True or JsonValueKind.False
            && yolo.GetBoolean();

        var defaultsVerbose = root.TryGetProperty("defaults", out defaults)
            && defaults.ValueKind == JsonValueKind.Object
            && defaults.TryGetProperty("verbose", out var verbose)
            && verbose.ValueKind is JsonValueKind.True or JsonValueKind.False
            && verbose.GetBoolean();

        Dictionary<string, JsonElement> operations = new(StringComparer.Ordinal);

        var documents = includeDocuments
            ? WorkspaceJsonConfiguration.ReadArtifacts(
                root,
                "document",
                path,
                configDirectory,
                diagnostics,
                validateOperations: false
            )
            : Array.Empty<WorkspaceArtifact>();

        var presentations = includePresentations
            ? WorkspaceJsonConfiguration.ReadArtifacts(
                root,
                "presentation",
                path,
                configDirectory,
                diagnostics,
                validateOperations: false
            )
                .Select(
                    item => new PresentationDeclaration(item.Id, item.Template, item.Sources, item.Output)
                ).ToArray()
            : Array.Empty<PresentationDeclaration>();

        void ReadOperations(string domain, bool enabled)
        {
            if (!enabled
                || !root.TryGetProperty(domain, out var value)
                || value.ValueKind != JsonValueKind.Object)
                return;

            foreach (var operation in domain == "document"
                ? new[] { "check", "build", "render", "publish", "inspect" }
                : new[] { "check", "build", "publish" })
                if (value.TryGetProperty(operation, out var settings))
                {
                    operations[$"{domain}.{operation}"] = settings.Clone();

                    if (operation == "publish")
                        WorkspaceJsonConfiguration.ValidateOperation(settings, domain, operation, path, diagnostics);
                }
        }

        ReadOperations("document", includeDocuments);
        ReadOperations("presentation", includePresentations);

        string? ReadPath(string domain)
        {
            if (!root.TryGetProperty(domain, out var item))
                return null;

            if (item.ValueKind != System.Text.Json.JsonValueKind.Object)
                return null;

            if (!item.TryGetProperty("publish", out var publish))
                return null;

            if (publish.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                diagnostics.Add(new("YADG-CONFIG-021", $"{domain}.publish must be an object.", true, path));
                return null;
            }

            WorkspaceJsonConfiguration.ValidateProperties(
                publish,
                new HashSet<string>(["path"], StringComparer.Ordinal),
                $"{domain}.publish",
                path,
                diagnostics
            );

            if (!publish.TryGetProperty("path", out var value))
                return null;

            if (value.ValueKind != System.Text.Json.JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
            {
                diagnostics.Add(
                    new("YADG-PUBLISH-009", $"{domain}.publish.path must be a non-empty string.", true, path)
                );

                return null;
            }

            return value.GetString();
        }

        return (documents, presentations, includeDocuments ? ReadPath("document") : null, includePresentations
            ? ReadPath("presentation")
            : null, defaultsYolo, defaultsVerbose, operations);
    }

    public static WorkspaceValues ParseDirectConfig(
        string path,
        List<Diagnostic> diagnostics,
        bool bindDocuments = true,
        bool bindPresentations = true
    )
    {
        var fullPath = Path.GetFullPath(path);
        using var json = WorkspaceJsonConfiguration.ReadDirect(fullPath, diagnostics);

        return json is null
            ? WorkspaceValues.Empty
            : WorkspaceValuesJsonParser.BindShared(
                json.RootElement,
                fullPath,
                diagnostics,
                bindDocuments,
                bindPresentations
            );
    }

    public static WorkspaceValues ParseUtilityConfig(
        string path,
        string section,
        List<Diagnostic> diagnostics
    )
    {
        var fullPath = Path.GetFullPath(path);
        using var json = WorkspaceJsonConfiguration.ReadDirect(fullPath, diagnostics);

        return json is null
            ? WorkspaceValues.Empty
            : WorkspaceValuesJsonParser.BindUtility(json.RootElement, fullPath, section, diagnostics);
    }

    public static string? ParsePublishPath(string path, List<Diagnostic> diagnostics)
    {
        using var json = WorkspaceJsonConfiguration.ReadMarker(path, diagnostics);

        if (json is null || !json.RootElement.TryGetProperty("document", out var document))
        {
            return null;
        }

        if (document.ValueKind != JsonValueKind.Object
            || !document.TryGetProperty("publish", out var publish))
        {
            return null;
        }

        if (publish.ValueKind != JsonValueKind.Object
            || !publish.TryGetProperty("path", out var publishPath)
            || publishPath.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(publishPath.GetString()))
        {
            diagnostics.Add(new("YADG-PUBLISH-009", "document.publish.path must be a non-empty string.", true, path));
            return null;
        }

        return publishPath.GetString();
    }

    public static WorkspaceValues Parse(
        string path,
        List<Diagnostic> diagnostics,
        bool bindDocuments = true,
        bool bindPresentations = true
    )
    {
        using var json = WorkspaceJsonConfiguration.ReadMarker(path, diagnostics);

        return json is null
            ? WorkspaceValues.Empty
            : WorkspaceValuesJsonParser.BindShared(
                json.RootElement,
                path,
                diagnostics,
                bindDocuments,
                bindPresentations
            );
    }

    public static WorkspaceValues Parse(
        string text,
        string location,
        List<Diagnostic> diagnostics,
        bool bindDocuments = true,
        bool bindPresentations = true
    )
    {
        if (text.Length > 0 && text[0] == '\ufeff')
        {
            text = text[1..];
        }

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

        if (lines.Length == 0 || lines[0] != "---")
        {
            // A human-only marker without front matter contributes no settings or artifacts.
            return WorkspaceValues.Empty;
        }

        var close = Array.FindIndex(lines, 1, line => line == "---");

        if (close < 0)
        {
            diagnostics.Add(new("YADG-VALUES-002", "Workspace front matter has no closing delimiter.", true, location));
            return WorkspaceValues.Empty;
        }

        using var json = WorkspaceJsonConfiguration.Parse(
            string.Join("\n", lines.Skip(1).Take(close - 1)),
            location,
            diagnostics
        );

        return json is null
            ? WorkspaceValues.Empty
            : WorkspaceValuesJsonParser.BindShared(
                json.RootElement,
                location,
                diagnostics,
                bindDocuments,
                bindPresentations
            );
    }
}
