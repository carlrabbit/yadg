using System.Globalization;
using System.Text.RegularExpressions;
using Yadg.Core;

namespace Yadg.ExampleGenerator;

// Renders the proof illustrations with the actual Yadg.Core producers. Sources come from the canonical workspace Markdown
// fences (by identifier) or from the deck recipe's inline source. Failures are reported with their diagnostics; no
// substitute image is ever produced.
public sealed record WorkspaceFence(
    string Producer,
    string Id,
    string Body,
    string File
);

public sealed record RenderedFigure(
    string Id,
    string Producer,
    string Source,
    string Svg,
    double WidthUnits,
    double HeightUnits
);

public static partial class FigureRenderer
{
    [GeneratedRegex("^```(diagramforge|diagram|text)\\s*\\{#([A-Za-z][A-Za-z0-9_-]*)[^}]*\\}\\s*$", RegexOptions.Multiline)]
    private static partial Regex FenceOpen();

    // Reads every diagram fence of the canonical workspace Markdown. Duplicate identifiers are a generation error.
    public static IReadOnlyDictionary<string, WorkspaceFence> ReadWorkspaceFences(string workspaceRoot)
    {
        Dictionary<string, WorkspaceFence> fences = new(StringComparer.Ordinal);

        var files = Directory.EnumerateFiles(Path.Combine(workspaceRoot, "chapters"), "*.md")
            .Concat(
                Directory.EnumerateFiles(Path.Combine(workspaceRoot, "slides"), "*.md")
            )
            .OrderBy(
                path => path,
                StringComparer.Ordinal
            );

        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);

            for (var i = 0; i < lines.Length; i++)
            {
                var open = FenceOpen().Match(lines[i]);

                if (!open.Success)
                {
                    continue;
                }

                List<string> body = new();
                var j = i + 1;

                while (j < lines.Length && lines[j] != "```")
                {
                    body.Add(lines[j++]);
                }

                if (j >= lines.Length)
                {
                    throw new InvalidDataException(
                        $"Unterminated diagram fence '{open.Groups[2].Value}' in {Path.GetFileName(file)}."
                    );
                }

                var id = open.Groups[2].Value;

                if (fences.ContainsKey(id))
                {
                    throw new InvalidDataException($"Duplicate diagram identifier '{id}' in workspace Markdown.");
                }

                fences[id] = new WorkspaceFence(
                    open.Groups[1].Value,
                    id,
                    string.Join("\n", body),
                    Path.GetFileName(file)
                );

                i = j;
            }
        }

        return fences;
    }

    public static RenderedFigure Render(
        string producer,
        string id,
        string source,
        string? themeJson
    )
    {
        string? svg;
        string diagnostics;

        switch (producer)
        {
            case "diagramforge":
                if (themeJson is null)
                {
                    throw new InvalidDataException("A DiagramForge theme is required.");
                }

                var render = DiagramForgeAdapter.Render(source, themeJson, "native proof", id);

                diagnostics = string.Join(" | ", render.Diagnostics.Select(d => d.ToString()));

                if (render.Diagnostics.Any(d => d.IsError) || string.IsNullOrWhiteSpace(render.Svg))
                {
                    throw new InvalidDataException($"DiagramForge figure '{id}' failed: {diagnostics}");
                }

                svg = render.Svg;
                break;
            case "text-grid":
                var parsed = TextDiagramParser.Parse(source);

                if (!parsed.Success
                    || parsed.Model is null
                    || parsed.Model.HasInvalidOcclusion
                    || (id == "detected-workspace" && !parsed.Model.HasStrongGeometry))
                {
                    throw new InvalidDataException(
                        $"Text-grid figure '{id}' failed: {parsed.Error ?? "invalid occlusion or weak geometry"}"
                    );
                }

                svg = parsed.Model.Svg;
                break;
            default:
                throw new InvalidDataException($"Unsupported diagram producer '{producer}' for figure '{id}'.");
        }

        var (w, h) = ReadViewBox(svg!, id);
        return new RenderedFigure(id, producer, source, svg!, w, h);
    }

    private static (double Width, double Height) ReadViewBox(string svg, string id)
    {
        var match = Regex.Match(svg, "viewBox=\"\\s*[-0-9.]+\\s+[-0-9.]+\\s+([0-9.]+)\\s+([0-9.]+)\\s*\"");

        if (!match.Success)
        {
            throw new InvalidDataException($"Figure '{id}' SVG has no viewBox dimensions.");
        }

        return (double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(
            match.Groups[2].Value,
            CultureInfo.InvariantCulture
        ));
    }
}
