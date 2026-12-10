using DiagramForge;
using DiagramForge.Abstractions;
using DiagramForge.Models;
using Yadg.Core.Graphics;

namespace Yadg.Core;

/// <summary>Result of rendering one native DiagramForge source body.</summary>
public sealed record DiagramForgeRender(
    string? Svg,
    IReadOnlyList<Diagnostic> Diagnostics,
    SvgDimensions? Dimensions
);

/// <summary>
/// The single in-process bridge to the embedded DiagramForge library. It renders native source
/// without invoking an external process, writing temporary producer files or keeping a persistent cache,
/// and it validates the generated SVG before YADG accepts it as derived figure data.
/// </summary>
public static class DiagramForgeAdapter
{
    public const string RenderFailureCode = "YADG-DIAGRAMFORGE-003";
    public const string WarningCode = "YADG-DIAGRAMFORGE-WARN-001";
    public const string InvalidSvgCode = "YADG-DIAGRAMFORGE-004";

    /// <param name="source">Raw native source body from the diagramforge fence (front matter, indentation and line breaks preserved).</param>
    /// <param name="themeJson">Optional configured native theme JSON (already validated). Null selects DiagramForge's default theme.</param>
    /// <param name="location">Diagnostic location for the figure.</param>
    /// <param name="figureId">Explicit figure ID, or a neutral source description for anonymous figures; used in diagnostics (see AuthoredIdentity.Describe).</param>
    public static DiagramForgeRender Render(
        string source,
        string? themeJson,
        string location,
        string figureId
    )
    {
        List<Diagnostic> diagnostics = new();
        string svg;

        try
        {
            // A fresh renderer and a freshly deserialized theme keep per-render state isolated.
            DiagramRenderer renderer = new()
            {
                WarningHandler = message => diagnostics.Add(
                    new(
                        WarningCode,
                        $"DiagramForge warning for figure '{figureId}': {NormalizeMessage(message)}",
                        false,
                        location
                    )
                ),
            };

            var theme = themeJson is null ? null : Theme.FromJson(themeJson);

            svg = renderer.Render(source, theme);
        }
        catch (DiagramParseException ex)
        {
            diagnostics.Add(
                new(
                    RenderFailureCode,
                    $"DiagramForge rejected native source for figure '{figureId}': {NormalizeMessage(ex.Message)}",
                    true,
                    location
                )
            );

            return new(null, diagnostics, null);
        }
        catch (ArgumentException ex)
        {
            diagnostics.Add(
                new(
                    RenderFailureCode,
                    $"DiagramForge rejected native source or configuration for figure '{figureId}': {NormalizeMessage(
                        ex.Message
                    )}",
                    true,
                    location
                )
            );

            return new(null, diagnostics, null);
        }
        catch (Exception ex)
        {
            diagnostics.Add(
                new(
                    RenderFailureCode,
                    $"DiagramForge failed while rendering figure '{figureId}': {NormalizeMessage(ex.Message)}",
                    true,
                    location
                )
            );

            return new(null, diagnostics, null);
        }

        var validation = DiagramForgeSvgValidator.Validate(svg);

        if (!validation.IsValid || validation.Dimensions is null)
        {
            diagnostics.Add(
                new(
                    InvalidSvgCode,
                    $"DiagramForge produced an unsupported SVG for figure '{figureId}': {validation.Error}",
                    true,
                    location
                )
            );

            return new(null, diagnostics, null);
        }

        return new(svg, diagnostics, validation.Dimensions);
    }

    /// <summary>Renders every DiagramForge figure that still carries native source, leaving other figures unchanged.</summary>
    public static YadgDocument RenderFigures(
        YadgDocument document,
        string? themeJson,
        List<Diagnostic> diagnostics,
        GraphicTheme? graphicsTheme = null
    )
    {
        Dictionary<string, YadgFigure> replacements = new(StringComparer.Ordinal);

        foreach (var figure in document.Figures.Values.Where(
            f => f.GeneratedSource is not null && f.GeneratedSvg is null
        ))
        {
            var location = figure.SourceLine is { } line ? $"{figure.SourcePath}:{line}" : figure.SourcePath;

            if (figure.GeneratedSourceType == GeneratedSourceType.DiagramForge)
            {
                var rendered = Render(
                    figure.GeneratedSource!,
                    themeJson,
                    location,
                    AuthoredIdentity.Describe(figure.Id, "diagram", figure.SourcePath, figure.SourceLine)
                );

                diagnostics.AddRange(rendered.Diagnostics);

                if (rendered.Svg is null)
                {
                    continue;
                }

                replacements[figure.Id] = figure with
                {
                    GeneratedSvg = rendered.Svg
                };
            }
            else if (figure.GeneratedSourceType == GeneratedSourceType.Graphics)
            {
                var rendered = GraphicsRenderer.RenderResolved(
                    figure.GeneratedSource!,
                    figure.Id,
                    location,
                    figure.SourceLine ?? 1,
                    graphicsTheme ?? GraphicTheme.BuiltIn("light")
                );

                diagnostics.AddRange(rendered.Diagnostics);

                if (rendered.Svg is null)
                {
                    continue;
                }

                replacements[figure.Id] = figure with
                {
                    GeneratedSvg = rendered.Svg
                };
            }
            else
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-004",
                        $"Generated source for figure '{AuthoredIdentity.Describe(
                            figure.Id,
                            "diagram",
                            figure.SourcePath,
                            figure.SourceLine
                        )}' has no recognized producer discriminator.",
                        true,
                        location
                    )
                );
            }
        }

        YadgBlock Map(YadgBlock block) =>
            block is YadgFigure figure && replacements.TryGetValue(figure.Id, out var replacement) ? replacement : block;

        var blocks = document.Blocks.Select(Map).ToArray();

        var sections = document.References.ToDictionary(
            p => p.Key,
            p => p.Value with { Body = p.Value.Body.Select(Map).ToArray() },
            StringComparer.Ordinal
        );

        var figures = document.Figures.ToDictionary(
            p => p.Key,
            p => replacements.TryGetValue(p.Key, out var replacement) ? replacement : p.Value,
            StringComparer.Ordinal
        );

        return document with
        {
            Blocks = blocks,
            References = sections,
            Figures = figures
        };
    }

    private static string NormalizeMessage(string message) =>
        string.Join(" ", message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
}
