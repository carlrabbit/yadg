using System.Text.Json;

namespace Yadg.Core;

/// <summary>Strict JSON payload handling shared by workspace, direct config and DOCX metadata binders.</summary>
public static class WorkspaceJsonConfiguration
{
    private static readonly HashSet<string> RootProperties = new(
        [
            "version",
            "document",
            "presentation",
            "defaults",
            "values",
            "markdown",
            "diagrams",
            "graphics",
            "references",
            "init",
            "templateRepair",
            "graphicsPreview"
        ],
        StringComparer.Ordinal
    );

    public static JsonDocument? ReadMarker(string path, List<Diagnostic> diagnostics)
    {
        string text;

        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            diagnostics.Add(new("YADG-VALUES-001", $"Unable to read workspace marker: {ex.Message}", true, path));
            return null;
        }

        if (text.Length > 0 && text[0] == '\ufeff')
        {
            text = text[1..];
        }

        if (!text.StartsWith("---\n", StringComparison.Ordinal)
            && !text.StartsWith("---\r\n", StringComparison.Ordinal))
        {
            // A plain marker remains a valid empty/default workspace marker.
            return Parse("{\"version\":2}", path, diagnostics);
        }

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var close = Array.FindIndex(lines, 1, line => line == "---");

        if (close < 0)
        {
            diagnostics.Add(new("YADG-VALUES-002", "Workspace front matter has no closing delimiter.", true, path));
            return null;
        }

        var payload = string.Join("\n", lines.Skip(1).Take(close - 1));

        return Parse(payload, path, diagnostics);
    }

    public static JsonDocument? ReadDirect(string path, List<Diagnostic> diagnostics)
    {
        string text;

        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            diagnostics.Add(new("YADG-CONFIG-001", $"Unable to read config: {ex.Message}", true, path));
            return null;
        }

        if (text.Length > 0 && text[0] == '\ufeff')
        {
            text = text[1..];
        }

        return Parse(text, path, diagnostics);
    }

    public static JsonDocument? Parse(
        string payload,
        string location,
        List<Diagnostic> diagnostics
    )
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(
                payload,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = 128
                }
            );
        }
        catch (JsonException ex)
        {
            diagnostics.Add(new("YADG-JSON-001", $"Invalid JSON: {ex.Message}", true, location));
            return null;
        }

        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(new("YADG-JSON-002", "Configuration JSON root must be an object.", true, location));
            document.Dispose();
            return null;
        }

        if (HasDuplicateProperties(root, out var duplicate))
        {
            diagnostics.Add(new("YADG-JSON-003", $"Duplicate JSON property '{duplicate}'.", true, location));
            document.Dispose();
            return null;
        }

        if (!root.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var schemaVersion)
            || schemaVersion != 2)
        {
            diagnostics.Add(new("YADG-JSON-004", "Configuration JSON must declare integer version 2.", true, location));
            document.Dispose();
            return null;
        }

        foreach (var property in root.EnumerateObject())
        {
            if (!RootProperties.Contains(property.Name))
            {
                diagnostics.Add(
                    new("YADG-JSON-005", $"Unknown configuration root property '{property.Name}'.", true, location)
                );
            }
        }

        if (diagnostics.Any(
            diagnostic => diagnostic.IsError
                && diagnostic.Location == location
                && diagnostic.Code.StartsWith("YADG-JSON-", StringComparison.Ordinal)
        ))
        {
            document.Dispose();
            return null;
        }

        return document;
    }

    public static bool HasDuplicateProperties(JsonElement element, out string name)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = new(StringComparer.Ordinal);

            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    name = property.Name;
                    return true;
                }

                if (HasDuplicateProperties(property.Value, out name))
                {
                    name = property.Name + "." + name;
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (HasDuplicateProperties(item, out name))
                {
                    return true;
                }
            }
        }

        name = string.Empty;
        return false;
    }

    /// <summary>Bind explicit per-domain artifact declarations without touching source or template contents.</summary>
    public static IReadOnlyList<WorkspaceArtifact> ReadArtifacts(
        JsonElement root,
        string domain,
        string location,
        string rootDirectory,
        List<Diagnostic> diagnostics,
        bool validateOperations = true
    )
    {
        if (!root.TryGetProperty(domain, out var domainElement))
        {
            return Array.Empty<WorkspaceArtifact>();
        }

        if (domainElement.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(new("YADG-CONFIG-010", $"'{domain}' must be an object.", true, location));
            return Array.Empty<WorkspaceArtifact>();
        }

        var allowedDomainProperties = domain == "document"
            ? new HashSet<string>(
                ["artifacts", "check", "build", "render", "publish", "inspect"],
                StringComparer.Ordinal
            )
            : new HashSet<string>(["artifacts", "check", "build", "publish"], StringComparer.Ordinal);

        ValidateProperties(domainElement, allowedDomainProperties, domain, location, diagnostics);

        foreach (var operation in validateOperations
            ? new[] { "check", "build", "render", "publish", "inspect" }
            : Array.Empty<string>())
        {
            if (domain == "presentation" && operation is "render" or "inspect")
                continue;

            if (domainElement.TryGetProperty(operation, out var settings))
            {
                ValidateOperation(settings, domain, operation, location, diagnostics);
            }
        }

        if (!domainElement.TryGetProperty("artifacts", out var array))
        {
            return Array.Empty<WorkspaceArtifact>();
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(new("YADG-CONFIG-011", $"'{domain}.artifacts' must be an array.", true, location));
            return Array.Empty<WorkspaceArtifact>();
        }

        List<WorkspaceArtifact> artifacts = new();
        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<string> outputs = new(StringComparer.OrdinalIgnoreCase);
        var expectedExtension = domain == "document" ? ".docx" : ".pptx";
        int index = 0;

        foreach (var item in array.EnumerateArray())
        {
            index++;

            if (item.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(
                    new("YADG-CONFIG-012", $"'{domain}.artifacts[{index - 1}]' must be an object.", true, location)
                );

                continue;
            }

            ValidateProperties(
                item,
                new HashSet<string>(["id", "template", "sources", "output"], StringComparer.Ordinal),
                $"{domain}.artifacts[{index - 1}]",
                location,
                diagnostics
            );

            var id = ReadRequiredString(item, "id", domain, index, location, diagnostics);
            var template = ReadRequiredString(item, "template", domain, index, location, diagnostics);
            var output = ReadRequiredString(item, "output", domain, index, location, diagnostics);
            var sources = ReadStringArray(item, "sources", domain, index, rootDirectory, location, diagnostics);

            if (id is not null && !System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z][A-Za-z0-9_-]*$"))
            {
                diagnostics.Add(
                    new("YADG-CONFIG-013", $"{domain} artifact ID must match [A-Za-z][A-Za-z0-9_-]*.", true, location)
                );
            }
            else if (id is not null && !ids.Add(id))
            {
                diagnostics.Add(new("YADG-CONFIG-014", $"Duplicate {domain} artifact ID '{id}'.", true, location));
            }

            if (output is not null)
            {
                if (!IsValidBasename(output, expectedExtension))
                {
                    diagnostics.Add(
                        new(
                            "YADG-CONFIG-015",
                            $"{domain} output must be a valid {expectedExtension} basename.",
                            true,
                            location
                        )
                    );
                }
                else if (!outputs.Add(output))
                {
                    diagnostics.Add(
                        new(
                            "YADG-CONFIG-016",
                            $"Duplicate {domain} output basename '{output}' (case-insensitive).",
                            true,
                            location
                        )
                    );
                }
            }

            if (id is not null
                && template is not null
                && output is not null
                && sources is { Count: > 0 })
            {
                artifacts.Add(new(id, template, sources, output));
            }
        }

        return artifacts;
    }

    public static void ValidateOperation(
        JsonElement settings,
        string domain,
        string operation,
        string location,
        List<Diagnostic> diagnostics
    )
    {
        if (settings.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(new("YADG-CONFIG-024", $"'{domain}.{operation}' must be an object.", true, location));
            return;
        }

        var allowed = operation switch
        {
            "check" => new HashSet<string>(
                ["id", "all", "list", "yolo", "verbose", "template", "sources"],
                StringComparer.Ordinal
            ),
            "build" => new HashSet<string>(
                ["id", "all", "yolo", "verbose", "template", "sources", "output"],
                StringComparer.Ordinal
            ),
            "render" => new HashSet<string>(
                ["id", "all", "yolo", "verbose", "renderer", "rendererPath", "output"],
                StringComparer.Ordinal
            ),
            "publish" => new HashSet<string>(["id", "all", "path", "output"], StringComparer.Ordinal),
            "inspect" => new HashSet<string>(["template"], StringComparer.Ordinal),
            _ => new HashSet<string>(StringComparer.Ordinal)
        };

        ValidateProperties(settings, allowed, $"{domain}.{operation}", location, diagnostics);

        HashSet<string> boolKeys = new HashSet<string>(["all", "list", "yolo", "verbose"], StringComparer.Ordinal);

        HashSet<string> stringKeys = new HashSet<string>(
            ["id", "template", "output", "renderer", "rendererPath", "path"],
            StringComparer.Ordinal
        );

        foreach (var property in settings.EnumerateObject())
        {
            if (boolKeys.Contains(property.Name)
                && property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                diagnostics.Add(
                    new("YADG-CONFIG-021", $"{domain}.{operation}.{property.Name} must be a boolean.", true, location)
                );

            if (stringKeys.Contains(property.Name)
                && (
                    property.Value.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(property.Value.GetString())
                ))
                diagnostics.Add(
                    new(
                        "YADG-CONFIG-021",
                        $"{domain}.{operation}.{property.Name} must be a non-empty string.",
                        true,
                        location
                    )
                );

            if (property.Name == "sources")
            {
                if (property.Value.ValueKind != JsonValueKind.Array
                    || property.Value.GetArrayLength() == 0
                    || property.Value.EnumerateArray().Any(
                        item => item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString())
                    ))
                    diagnostics.Add(
                        new(
                            "YADG-CONFIG-021",
                            $"{domain}.{operation}.sources must be a non-empty string array.",
                            true,
                            location
                        )
                    );
            }
        }

        if (settings.TryGetProperty("all", out var all)
            && all.ValueKind == JsonValueKind.True
            && settings.TryGetProperty("id", out _))
            diagnostics.Add(
                new("YADG-CONFIG-021", $"{domain}.{operation}.all cannot be true when id is supplied.", true, location)
            );
    }

    public static void ValidateProperties(
        JsonElement value,
        HashSet<string> allowed,
        string path,
        string location,
        List<Diagnostic> diagnostics
    )
    {
        foreach (var property in value.EnumerateObject())
        {
            if (!allowed.Contains(property.Name))
            {
                diagnostics.Add(
                    new("YADG-CONFIG-017", $"Unknown configuration property '{path}.{property.Name}'.", true, location)
                );
            }
        }
    }

    private static string? ReadRequiredString(
        JsonElement value,
        string propertyName,
        string domain,
        int index,
        string location,
        List<Diagnostic> diagnostics
    )
    {
        if (!value.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(property.GetString()))
        {
            diagnostics.Add(
                new(
                    "YADG-CONFIG-018",
                    $"{domain} artifact {index} requires a non-empty string '{propertyName}'.",
                    true,
                    location
                )
            );

            return null;
        }

        return property.GetString();
    }

    private static IReadOnlyList<string>? ReadStringArray(
        JsonElement value,
        string propertyName,
        string domain,
        int index,
        string rootDirectory,
        string location,
        List<Diagnostic> diagnostics
    )
    {
        if (!value.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(
                new(
                    "YADG-CONFIG-019",
                    $"{domain} artifact {index} requires a non-empty string array '{propertyName}'.",
                    true,
                    location
                )
            );

            return null;
        }

        List<string> values = new();
        HashSet<string> unique = new(StringComparer.OrdinalIgnoreCase);

        foreach (var item in property.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
            {
                diagnostics.Add(
                    new(
                        "YADG-CONFIG-019",
                        $"{domain} artifact {index} sources must be non-empty strings.",
                        true,
                        location
                    )
                );

                continue;
            }

            var source = item.GetString()!;

            string normalizedSource;

            try
            {
                normalizedSource = Path.GetFullPath(Path.Combine(rootDirectory, source));
            }
            catch
            {
                normalizedSource = source;
            }

            if (!unique.Add(normalizedSource))
            {
                diagnostics.Add(
                    new("YADG-CONFIG-020", $"{domain} artifact {index} repeats source '{source}'.", true, location)
                );

                continue;
            }

            values.Add(source);
        }

        if (values.Count == 0)
        {
            diagnostics.Add(
                new(
                    "YADG-CONFIG-019",
                    $"{domain} artifact {index} requires a non-empty string array '{propertyName}'.",
                    true,
                    location
                )
            );

            return null;
        }

        return values;
    }

    private static bool IsValidBasename(string value, string expectedExtension) =>
        Path.GetFileName(value) == value
            && value != "."
            && value != ".."
            && Path.GetExtension(value).Equals(expectedExtension, StringComparison.OrdinalIgnoreCase)
            && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && !IsReservedDeviceName(Path.GetFileNameWithoutExtension(value));

    private static bool IsReservedDeviceName(string name) =>
        name.Equals("CON", StringComparison.OrdinalIgnoreCase)
            || name.Equals("PRN", StringComparison.OrdinalIgnoreCase)
            || name.Equals("AUX", StringComparison.OrdinalIgnoreCase)
            || name.Equals("NUL", StringComparison.OrdinalIgnoreCase)
            || System.Text.RegularExpressions.Regex.IsMatch(
                name,
                "^(COM|LPT)[1-9]$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
}

public sealed record WorkspaceArtifact(
    string Id,
    string Template,
    IReadOnlyList<string> Sources,
    string Output
);
