using System.Text;
using System.Text.Json;
using DiagramForge.Models;

namespace Yadg.Core;

/// <summary>
/// Loads the optional workspace/direct <c>diagrams.diagramforgeTheme</c> native theme file.
/// The file is a relative path resolved under the directory of the configuration file and validated
/// eagerly, so a configured but unused theme is still checked.
/// </summary>
public static class DiagramForgeThemeConfiguration
{
    public const string ConfigCode = "YADG-DIAGRAMFORGE-CONFIG-001";
    public const string PathCode = "YADG-DIAGRAMFORGE-THEME-001";
    public const string JsonCode = "YADG-DIAGRAMFORGE-THEME-002";

    // DiagramForge serializes Theme with camelCase names; these are the only top-level keys it reads.
    private static readonly HashSet<string> KnownCamelCaseProperties = typeof(Theme)
        .GetProperties(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance
        )
        .Select(
            property => char.ToLowerInvariant(property.Name[0]) + property.Name[1..]
        )
        .ToHashSet(
            StringComparer.Ordinal
        );

    /// <summary>Returns the validated theme JSON text, or null with fatal diagnostics.</summary>
    public static string? LoadThemeJson(
        string configDirectory,
        string relativePath,
        string configLocation,
        List<Diagnostic> diagnostics
    )
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            diagnostics.Add(
                new(
                    ConfigCode,
                    "diagrams.diagramforgeTheme must be a non-empty relative path to a native DiagramForge JSON theme file.",
                    true,
                    configLocation
                )
            );

            return null;
        }

        if (Path.IsPathRooted(relativePath)
            || relativePath.Contains("://", StringComparison.Ordinal)
            || relativePath.Contains('*')
            || relativePath.Contains('?'))
        {
            diagnostics.Add(
                new(
                    PathCode,
                    $"diagrams.diagramforgeTheme must be a relative local file path without wildcards or URIs: '{relativePath}'.",
                    true,
                    configLocation
                )
            );

            return null;
        }

        string fullPath;

        try
        {
            var baseDirectory = Path.GetFullPath(configDirectory);

            fullPath = Path.GetFullPath(Path.Combine(baseDirectory, relativePath));

            var relative = Path.GetRelativePath(baseDirectory, fullPath);

            if (relative == ".."
                || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || Path.IsPathRooted(relative))
            {
                diagnostics.Add(
                    new(
                        PathCode,
                        $"diagrams.diagramforgeTheme must stay within the configuration directory: '{relativePath}'.",
                        true,
                        configLocation
                    )
                );

                return null;
            }
        }
        catch (Exception ex)
        {
            diagnostics.Add(
                new(
                    PathCode,
                    $"diagrams.diagramforgeTheme path is invalid: '{relativePath}' ({ex.Message}).",
                    true,
                    configLocation
                )
            );

            return null;
        }

        if (!File.Exists(fullPath))
        {
            diagnostics.Add(
                new(
                    PathCode,
                    $"diagrams.diagramforgeTheme file does not exist: '{relativePath}'.",
                    true,
                    configLocation
                )
            );

            return null;
        }

        string text;

        try
        {
            text = File.ReadAllText(fullPath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            diagnostics.Add(
                new(
                    PathCode,
                    $"diagrams.diagramforgeTheme file cannot be read: '{relativePath}' ({ex.Message}).",
                    true,
                    fullPath
                )
            );

            return null;
        }

        if (text.Length > 0 && text[0] == '﻿')
        {
            text = text[1..];
        }

        try
        {
            // Validate the native contract now; each render re-deserializes the text for fresh per-render state.
            Theme.FromJson(text);

            // DiagramForge ignores unknown keys, so a misspelled or wrongly cased property would silently keep the default theme.
            var known = KnownCamelCaseProperties;
            using var document = JsonDocument.Parse(text);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("the theme must be a JSON object");
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!known.Contains(property.Name))
                {
                    diagnostics.Add(
                        new(
                            JsonCode,
                            $"diagrams.diagramforgeTheme has an unknown theme property '{property.Name}' (theme property names are camelCase, for example nodeFillColor): '{relativePath}'.",
                            true,
                            fullPath
                        )
                    );

                    return null;
                }
            }
        }
        catch (Exception ex) when (ex is ArgumentException or JsonException)
        {
            diagnostics.Add(
                new(
                    JsonCode,
                    $"diagrams.diagramforgeTheme is not a valid DiagramForge theme: '{relativePath}' ({ex.Message}).",
                    true,
                    fullPath
                )
            );

            return null;
        }

        return text;
    }
}
