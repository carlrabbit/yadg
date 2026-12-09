using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Yadg.Core.Graphics;

public sealed class GraphicTheme
{
    private GraphicTheme(string name, Dictionary<string, string> palette)
    {
        Name = name;
        Palette = palette;
    }

    public string Name
    {
        get;
    }

    public string? SourcePath
    {
        get; init;
    }

    public Dictionary<string, string> Palette
    {
        get;
    }

    public double FontSize { get; init; } = 16;

    public double LineHeight { get; init; } = 1.3;

    public double WidthAllowance { get; init; } = 0.05;

    public double EdgeAllowanceEm { get; init; } = 0.08;

    public double ParagraphGap { get; init; } = 8;

    public double ListIndent { get; init; } = 18;

    public double ListGap { get; init; } = 4;

    public double RootWidth { get; init; } = 720;

    public string CanvasFill { get; init; } = "$canvas";

    /// <summary>Outer canvas inset (top, right, bottom, left) added after content bounds are recovered (M0027 B).</summary>
    public double[] CanvasInset { get; init; } = [0, 0, 0, 0];

    public double[] HeadingScale { get; init; } = [1.65, 1.25, 1.1];

    public Dictionary<string, Dictionary<string, string>> Defaults { get; init; } = new(StringComparer.Ordinal);

    public Dictionary<string, Dictionary<string, Dictionary<string, string>>> Styles
    {
        get; init;
    } = new(
        StringComparer.Ordinal
    );

    public Dictionary<string, double> Routing { get; init; } = new(StringComparer.Ordinal);

    public static GraphicTheme BuiltIn(string? name)
    {
        var dark = name == "dark";

        var p = dark
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["canvas"] = "#142230",
                ["surface"] = "#1C2A38",
                ["subtle"] = "#243649",
                ["header"] = "#344C65",
                ["text"] = "#E7EFF7",
                ["muted"] = "#B7CADC",
                ["border"] = "#708AA3",
                ["rule"] = "#50677E",
                ["connector"] = "#A1B5C9",
                ["accent"] = "#9BC8E5",
                ["accentSurface"] = "#294459",
                ["positive"] = "#85C8B2",
                ["positiveSurface"] = "#29483F",
                ["updated"] = "#F0CA8D",
                ["updatedSurface"] = "#493C29",
                ["negative"] = "#F0A49C",
                ["negativeSurface"] = "#482F35",
            }
            : new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["canvas"] = "#FFFFFF",
                ["surface"] = "#F8FAFC",
                ["subtle"] = "#EDF2F7",
                ["header"] = "#E2E8F0",
                ["text"] = "#172B3E",
                ["muted"] = "#526579",
                ["border"] = "#8093A6",
                ["rule"] = "#CBD5E1",
                ["connector"] = "#526B82",
                ["accent"] = "#245B80",
                ["accentSurface"] = "#E5F0F7",
                ["positive"] = "#17644D",
                ["positiveSurface"] = "#E4F3EA",
                ["updated"] = "#80500F",
                ["updatedSurface"] = "#FFF0D5",
                ["negative"] = "#9A3434",
                ["negativeSurface"] = "#FCE8E6",
            };

        return new(dark ? "dark" : "light", p);
    }

    public string Color(string? value, string fallback)
    {
        if (string.IsNullOrEmpty(value))
        {
            return fallback;
        }

        if (value.StartsWith('$'))
        {
            return Palette.TryGetValue(value[1..], out var color) ? color : fallback;
        }

        return value == "none"
            || System.Text.RegularExpressions.Regex.IsMatch(
                value,
                "^#[0-9A-Fa-f]{6}$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant
            )
            ? value
            : fallback;
    }

    public static GraphicTheme Resolve(
        string? selector,
        string configDirectory,
        List<Diagnostic> diagnostics,
        string? location = null
    )
    {
        if (string.IsNullOrWhiteSpace(selector) || selector == "light")
        {
            return BuiltIn("light");
        }

        if (selector == "dark")
        {
            return BuiltIn("dark");
        }

        var fallback = BuiltIn("light");
        var diagnosticLocation = location ?? configDirectory;

        if (Path.IsPathRooted(selector)
            || selector.Contains(':')
            || selector.Contains('*')
            || selector.Contains('?')
            || selector.Contains("..", StringComparison.Ordinal))
        {
            diagnostics.Add(
                new(
                    "YADG-GRAPHIC-WARN-002",
                    "Graphics theme path must be a relative JSON file within its configuration directory; fallback: built-in light theme.",
                    false,
                    diagnosticLocation
                )
            );

            return fallback;
        }

        try
        {
            var root = Path.GetFullPath(configDirectory);
            var path = Path.GetFullPath(Path.Combine(root, selector));

            if (!path.StartsWith(
                root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase
            )
                || !File.Exists(path))
            {
                throw new IOException("path is outside the configuration root or does not exist");
            }

            for (var current = new FileInfo(path); current is not null
                && current.FullName.StartsWith(root, StringComparison.OrdinalIgnoreCase); current = current.Directory is null
                    ? null
                    : new FileInfo(current.Directory.FullName))
            {
                if ((File.GetAttributes(current.FullName) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("theme path contains a reparse point");
                }
            }

            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var element = doc.RootElement;

            RejectDuplicateProperties(element);

            if (element.ValueKind != JsonValueKind.Object
                || !element.TryGetProperty("version", out var version)
                || version.GetInt32() != 1)
            {
                throw new InvalidDataException("theme must be a JSON object with version 1");
            }

            foreach (var property in element.EnumerateObject())
            {
                if (property.Name is not (
                    "version"
                    or "base"
                    or "palette"
                    or "canvasFill"
                    or "canvasInset"
                    or "typography"
                    or "defaults"
                    or "routing"
                    or "styles"
                ))
                {
                    diagnostics.Add(
                        new(
                            "YADG-GRAPHIC-WARN-002",
                            $"Unknown graphics theme field '{property.Name}' was ignored.",
                            false,
                            diagnosticLocation
                        )
                    );
                }
            }

            var baseName = element.TryGetProperty("base", out var baseElement)
                && baseElement.ValueKind == JsonValueKind.String
                ? baseElement.GetString()
                : "light";

            if (baseName is not ("light" or "dark"))
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid graphics theme base '{baseName}' was ignored; fallback: light.",
                        false,
                        diagnosticLocation
                    )
                );

                baseName = "light";
            }

            var selected = BuiltIn(baseName);

            if (element.TryGetProperty("palette", out var palette) && palette.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in palette.EnumerateObject())
                {
                    if (selected.Palette.ContainsKey(property.Name)
                        && property.Value.ValueKind == JsonValueKind.String
                        && System.Text.RegularExpressions.Regex.IsMatch(
                            property.Value.GetString() ?? "",
                            "^#[0-9A-Fa-f]{6}$"
                        ))
                    {
                        selected.Palette[property.Name] = property.Value.GetString()!;
                    }
                    else
                    {
                        diagnostics.Add(
                            new(
                                "YADG-GRAPHIC-WARN-002",
                                $"Invalid graphics theme palette property '{property.Name}' was ignored.",
                                false,
                                diagnosticLocation
                            )
                        );
                    }
                }
            }

            var canvasFill = element.TryGetProperty("canvasFill", out var canvas)
                && canvas.ValueKind == JsonValueKind.String
                ? canvas.GetString()
                : "$canvas";

            if (canvasFill != "none"
                && !(canvasFill?.StartsWith('$') == true && selected.Palette.ContainsKey(canvasFill[1..]))
                && !System.Text.RegularExpressions.Regex.IsMatch(canvasFill ?? "", "^#[0-9A-Fa-f]{6}$"))
            {
                diagnostics.Add(
                    new("YADG-GRAPHIC-WARN-002", "Invalid graphics canvasFill was ignored.", false, diagnosticLocation)
                );

                canvasFill = "$canvas";
            }

            var canvasInset = ReadCanvasInset(element, diagnostics, diagnosticLocation);

            var typography = element.TryGetProperty("typography", out var typographyElement)
                && typographyElement.ValueKind == JsonValueKind.Object
                ? typographyElement
                : default;

            if (element.TryGetProperty("typography", out _) && typography.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        "Invalid graphics typography object was ignored.",
                        false,
                        diagnosticLocation
                    )
                );
            }

            if (typography.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in typography.EnumerateObject())
                {
                    if (property.Name is not (
                        "fontRole"
                        or "fontSize"
                        or "fontWeight"
                        or "fontStyle"
                        or "color"
                        or "widthAllowance"
                        or "edgeAllowanceEm"
                        or "lineHeight"
                        or "headingScale"
                        or "paragraphGap"
                        or "listIndent"
                        or "listGap"
                    ))
                    {
                        diagnostics.Add(
                            new(
                                "YADG-GRAPHIC-WARN-002",
                                $"Unknown graphics typography field '{property.Name}' was ignored.",
                                false,
                                diagnosticLocation
                            )
                        );
                    }
                }
            }

            var fontSize = ThemeNumber(
                typography,
                "fontSize",
                selected.FontSize,
                diagnostics,
                diagnosticLocation,
                minimumExclusive: 0
            );

            var lineHeight = ThemeNumber(
                typography,
                "lineHeight",
                selected.LineHeight,
                diagnostics,
                diagnosticLocation,
                minimumInclusive: 1
            );

            var widthAllowance = ThemeNumber(
                typography,
                "widthAllowance",
                selected.WidthAllowance,
                diagnostics,
                diagnosticLocation,
                minimumInclusive: 0
            );

            var edgeAllowance = ThemeNumber(
                typography,
                "edgeAllowanceEm",
                selected.EdgeAllowanceEm,
                diagnostics,
                diagnosticLocation,
                minimumInclusive: 0
            );

            var paragraphGap = ThemeNumber(
                typography,
                "paragraphGap",
                selected.ParagraphGap,
                diagnostics,
                diagnosticLocation,
                minimumInclusive: 0
            );

            var listIndent = ThemeNumber(
                typography,
                "listIndent",
                selected.ListIndent,
                diagnostics,
                diagnosticLocation,
                minimumInclusive: 0
            );

            var listGap = ThemeNumber(
                typography,
                "listGap",
                selected.ListGap,
                diagnostics,
                diagnosticLocation,
                minimumInclusive: 0
            );

            var fontRole = ReadTypographyString(
                typography,
                "fontRole",
                "sans",
                ["sans", "mono"],
                diagnostics,
                diagnosticLocation
            );

            var fontWeight = ReadTypographyString(
                typography,
                "fontWeight",
                "normal",
                ["normal", "bold"],
                diagnostics,
                diagnosticLocation
            );

            var fontStyle = ReadTypographyString(
                typography,
                "fontStyle",
                "normal",
                ["normal", "italic"],
                diagnostics,
                diagnosticLocation
            );

            var textColor = ReadThemeColor(
                typography,
                "color",
                "$text",
                selected.Palette,
                false,
                diagnostics,
                diagnosticLocation
            );

            var headingScale = ReadHeadingScale(typography, selected.HeadingScale, diagnostics, diagnosticLocation);
            var defaults = ReadDefaults(element, selected.Palette, diagnostics, diagnosticLocation);
            var styles = ReadStyles(element, selected.Palette, diagnostics, diagnosticLocation);
            var routing = ReadRouting(element, diagnostics, diagnosticLocation);

            defaults["*"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["font-role"] = fontRole,
                ["font-size"] = fontSize.ToString(CultureInfo.InvariantCulture),
                ["font-weight"] = fontWeight,
                ["font-style"] = fontStyle,
                ["color"] = textColor,
            };

            return new GraphicTheme("custom", selected.Palette)
            {
                SourcePath = path,
                CanvasFill = canvasFill ?? "$canvas",
                CanvasInset = canvasInset,
                FontSize = fontSize,
                LineHeight = lineHeight,
                WidthAllowance = widthAllowance,
                EdgeAllowanceEm = edgeAllowance,
                ParagraphGap = paragraphGap,
                ListIndent = listIndent,
                ListGap = listGap,
                HeadingScale = headingScale,
                Defaults = defaults,
                Styles = styles,
                Routing = routing,
            };
        }
        catch (Exception ex) when (
            ex is IOException
                or UnauthorizedAccessException
                or JsonException
                or InvalidDataException
                or ArgumentException
                or FormatException
        )
        {
            diagnostics.Add(
                new(
                    "YADG-GRAPHIC-WARN-002",
                    $"Unable to resolve graphics theme '{selector}': {ex.Message}; fallback: built-in light theme.",
                    false,
                    diagnosticLocation
                )
            );

            return fallback;
        }
    }

    private static string ReadTypographyString(
        JsonElement root,
        string name,
        string fallback,
        string[] allowed,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var property))
        {
            return fallback;
        }

        if (property.ValueKind == JsonValueKind.String && allowed.Contains(property.GetString(), StringComparer.Ordinal))
        {
            return property.GetString()!;
        }

        diagnostics.Add(
            new(
                "YADG-GRAPHIC-WARN-002",
                $"Invalid graphics typography value '{name}' was ignored; fallback: {fallback}.",
                false,
                location
            )
        );

        return fallback;
    }

    private static string ReadThemeColor(
        JsonElement root,
        string name,
        string fallback,
        Dictionary<string, string> palette,
        bool allowNone,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var property))
        {
            return fallback;
        }

        if (property.ValueKind == JsonValueKind.String)
        {
            var value = property.GetString()!;

            if ((allowNone && value == "none")
                || Regex.IsMatch(value, "^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)
                || value.StartsWith('$') && palette.ContainsKey(value[1..]))
            {
                return value;
            }
        }

        diagnostics.Add(
            new(
                "YADG-GRAPHIC-WARN-002",
                $"Invalid graphics typography color '{name}' was ignored; fallback: {fallback}.",
                false,
                location
            )
        );

        return fallback;
    }

    /// <summary>
    /// Reads the optional top-level canvasInset: a finite nonnegative number (all sides) or a 2/4 array
    /// in CSS order. Invalid values warn and preserve the zero default.
    /// </summary>
    private static double[] ReadCanvasInset(
        JsonElement root,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        double[] fallback = [0, 0, 0, 0];

        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("canvasInset", out var property))
        {
            return fallback;
        }

        static bool Valid(JsonElement item, out double value)
        {
            value = 0;

            return item.ValueKind == JsonValueKind.Number
                && item.TryGetDouble(out value)
                && double.IsFinite(value)
                && value >= 0;
        }

        if (property.ValueKind == JsonValueKind.Number && Valid(property, out var scalar))
        {
            return [scalar, scalar, scalar, scalar];
        }

        if (property.ValueKind == JsonValueKind.Array && property.GetArrayLength() is 2 or 4)
        {
            var values = property.EnumerateArray().Select(item => Valid(item, out var v) ? v : double.NaN).ToArray();

            if (values.All(double.IsFinite))
            {
                return values.Length == 2
                    ? [values[0], values[1], values[0], values[1]]
                    : values;
            }
        }

        diagnostics.Add(
            new(
                "YADG-GRAPHIC-WARN-002",
                "Invalid graphics canvasInset was ignored; fallback: 0.",
                false,
                location
            )
        );

        return fallback;
    }

    private static double[] ReadHeadingScale(
        JsonElement root,
        double[] fallback,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("headingScale", out var property))
        {
            return fallback;
        }

        if (property.ValueKind == JsonValueKind.Array && property.GetArrayLength() == 3)
        {
            var values = property.EnumerateArray().Select(
                item => item.ValueKind == JsonValueKind.Number
                    && item.TryGetDouble(out var value)
                    && double.IsFinite(value)
                    && value > 0
                    ? value
                    : double.NaN
            ).ToArray();

            if (values.All(double.IsFinite))
            {
                return values;
            }
        }

        diagnostics.Add(
            new(
                "YADG-GRAPHIC-WARN-002",
                "Invalid headingScale was ignored; fallback: the built-in three-level scale.",
                false,
                location
            )
        );

        return fallback;
    }

    private static Dictionary<string, Dictionary<string, string>> ReadDefaults(
        JsonElement root,
        Dictionary<string, string> palette,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        Dictionary<string, Dictionary<string, string>> result = new(StringComparer.Ordinal);

        if (!root.TryGetProperty("defaults", out var defaults))
        {
            return result;
        }

        if (defaults.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(
                new("YADG-GRAPHIC-WARN-002", "Invalid graphics defaults object was ignored.", false, location)
            );

            return result;
        }

        foreach (var target in defaults.EnumerateObject())
        {
            var patch = ReadPatch(target.Value, target.Name, palette, diagnostics, location);

            if (patch.Count > 0)
            {
                result[target.Name] = patch;
            }
        }

        return result;
    }

    private static Dictionary<string, Dictionary<string, Dictionary<string, string>>> ReadStyles(
        JsonElement root,
        Dictionary<string, string> palette,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        Dictionary<string, Dictionary<string, Dictionary<string, string>>> result = new(StringComparer.Ordinal);

        if (!root.TryGetProperty("styles", out var styles))
        {
            return result;
        }

        if (styles.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(
                new("YADG-GRAPHIC-WARN-002", "Invalid graphics styles object was ignored.", false, location)
            );

            return result;
        }

        foreach (var role in styles.EnumerateObject())
        {
            if (!Regex.IsMatch(role.Name, "^[a-z][a-z0-9-]*$", RegexOptions.CultureInvariant)
                || role.Value.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(
                    new("YADG-GRAPHIC-WARN-002", $"Invalid graphics style '{role.Name}' was ignored.", false, location)
                );

                continue;
            }

            Dictionary<string, Dictionary<string, string>> targets = new(StringComparer.Ordinal);

            foreach (var target in role.Value.EnumerateObject())
            {
                var patch = ReadPatch(target.Value, target.Name, palette, diagnostics, location);

                if (patch.Count > 0)
                {
                    targets[target.Name] = patch;
                }
            }

            result[role.Name] = targets;
        }

        return result;
    }

    private static Dictionary<string, string> ReadPatch(
        JsonElement element,
        string target,
        Dictionary<string, string> palette,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        HashSet<string> allowedTargets = new(
            [
                "stack",
                "row",
                "grid",
                "card",
                "text",
                "table",
                "tableHeader",
                "tableRow",
                "tableCell",
                "divider",
                "connection",
                "anchor",
                "junction",
                "icon",
                "shape",
                "bar"
            ],
            StringComparer.Ordinal
        );

        HashSet<string> common = new(
            [
                "fill",
                "stroke",
                "strokeWidth",
                "padding",
                "radius",
                "gap",
                "rowGap",
                "columnGap",
                "fontRole",
                "fontSize",
                "fontWeight",
                "fontStyle",
                "color",
                "textAlign",
                "cellPadding",
                "ruleColor",
                "ruleWidth",
                "size",
                "trackColor",
                "height"
            ],
            StringComparer.Ordinal
        );

        Dictionary<string, string> patch = new(StringComparer.Ordinal);

        if (!allowedTargets.Contains(target) || element.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(
                new(
                    "YADG-GRAPHIC-WARN-002",
                    $"Invalid or unsupported graphics theme target '{target}' was ignored.",
                    false,
                    location
                )
            );

            return patch;
        }

        foreach (var property in element.EnumerateObject())
        {
            var key = property.Name;

            if (!common.Contains(key) || !ThemeTargetAllows(target, key))
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        $"Unknown or inapplicable graphics theme property '{target}.{key}' was ignored.",
                        false,
                        location
                    )
                );

                continue;
            }

            var value = property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Number => property.Value.GetRawText(),
                JsonValueKind.Array when (key is "padding" or "cellPadding")
                    && (property.Value.GetArrayLength() is 2 or 4) => string.Join(
                        ' ',
                        property.Value.EnumerateArray().Select(
                            item => item.ValueKind == JsonValueKind.Number ? item.GetRawText() : "invalid"
                        )
                    ),
                _ => null,
            };

            if (value is null)
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid graphics theme value '{target}.{key}' was ignored.",
                        false,
                        location
                    )
                );

                continue;
            }

            if (key is "fill"
                or "stroke"
                or "color"
                or "ruleColor"
                or "trackColor")
            {
                var allowNone = key == "trackColor"
                    || key == "fill" && target is not ("anchor" or "junction")
                    || key == "stroke" && target != "connection";

                if (!(
                    (allowNone && value == "none")
                    || Regex.IsMatch(value, "^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)
                    || value.StartsWith('$') && palette.ContainsKey(value[1..])
                ))
                {
                    diagnostics.Add(
                        new(
                            "YADG-GRAPHIC-WARN-002",
                            $"Invalid graphics theme color '{target}.{key}' was ignored.",
                            false,
                            location
                        )
                    );

                    continue;
                }
            }
            else if (key is "fontRole" && value is not ("sans" or "mono")
                || key is "fontWeight" && value is not ("normal" or "bold")
                || key is "fontStyle" && value is not ("normal" or "italic")
                || key is "textAlign"
                    && value is not (
                        "left"
                        or "center"
                        or "right"
                    ))
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid graphics theme enum '{target}.{key}' was ignored.",
                        false,
                        location
                    )
                );

                continue;
            }
            else if (property.Value.ValueKind == JsonValueKind.Number
                && double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var numeric)
                && (
                    !double.IsFinite(numeric)
                    || ((key is "fontSize"
                        or "size"
                        or "height")
                        ? numeric <= 0
                        : numeric < 0)
                ))
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid graphics theme number '{target}.{key}' was ignored.",
                        false,
                        location
                    )
                );

                continue;
            }

            patch[Regex.Replace(
                key,
                "[A-Z]",
                match => "-" + match.Value.ToLowerInvariant(),
                RegexOptions.CultureInvariant
            )] = value;
        }

        return patch;
    }

    private static bool ThemeTargetAllows(string target, string key) => target switch
    {
        "stack" or "row" => key is "fill"
            or "stroke"
            or "strokeWidth"
            or "padding"
            or "radius"
            or "gap"
            or "fontRole"
            or "fontSize"
            or "fontWeight"
            or "fontStyle"
            or "color",
        "grid" => key is "fill"
            or "stroke"
            or "strokeWidth"
            or "padding"
            or "radius"
            or "gap"
            or "rowGap"
            or "columnGap"
            or "fontRole"
            or "fontSize"
            or "fontWeight"
            or "fontStyle"
            or "color",
        "card" => key is "fill"
            or "stroke"
            or "strokeWidth"
            or "padding"
            or "radius"
            or "gap"
            or "fontRole"
            or "fontSize"
            or "fontWeight"
            or "fontStyle"
            or "color",
        "text" => key is "fill"
            or "stroke"
            or "strokeWidth"
            or "padding"
            or "radius"
            or "fontRole"
            or "fontSize"
            or "fontWeight"
            or "fontStyle"
            or "color"
            or "textAlign",
        "table" => key is "fill"
            or "stroke"
            or "strokeWidth"
            or "padding"
            or "fontRole"
            or "fontSize"
            or "fontWeight"
            or "fontStyle"
            or "color"
            or "cellPadding"
            or "ruleColor"
            or "ruleWidth",
        "tableHeader"
            or "tableRow"
            or "tableCell" => key is "fill"
                or "fontRole"
                or "fontSize"
                or "fontWeight"
                or "fontStyle"
                or "color",
        "divider" => key is "stroke" or "strokeWidth",
        "connection" => key is "stroke"
            or "strokeWidth"
            or "color"
            or "fontSize"
            or "fontRole"
            or "fontWeight"
            or "fontStyle",
        "anchor" => key is "fill"
            or "color"
            or "fontSize"
            or "fontRole"
            or "fontWeight"
            or "fontStyle",
        "junction" => key is "fill",
        "icon" => key is "color"
            or "size"
            or "strokeWidth",
        "shape" => key is "fill"
            or "stroke"
            or "strokeWidth"
            or "padding"
            or "fontRole"
            or "fontSize"
            or "fontWeight"
            or "fontStyle"
            or "color",
        "bar" => key is "fill"
            or "trackColor"
            or "height",
        _ => false,
    };

    private static Dictionary<string, double> ReadRouting(
        JsonElement root,
        List<Diagnostic> diagnostics,
        string location
    )
    {
        Dictionary<string, double> result = new(StringComparer.Ordinal);

        if (!root.TryGetProperty("routing", out var routing))
        {
            return result;
        }

        if (routing.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(
                new("YADG-GRAPHIC-WARN-002", "Invalid graphics routing object was ignored.", false, location)
            );

            return result;
        }

        HashSet<string> allowed = new(
            [
                "stubLength",
                "loopSize",
                "markerLength",
                "markerWidth",
                "pointRadius",
                "labelOffset",
                "portLabelGap",
                "dashLength",
                "dashGap",
                "dotLength",
                "dotGap"
            ],
            StringComparer.Ordinal
        );

        foreach (var item in routing.EnumerateObject())
        {
            if (!allowed.Contains(item.Name))
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        $"Unknown graphics routing setting '{item.Name}' was ignored.",
                        false,
                        location
                    )
                );

                continue;
            }

            if (item.Value.ValueKind != JsonValueKind.Number
                || !item.Value.TryGetDouble(out var value)
                || !double.IsFinite(value)
                || value <= 0)
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid graphics routing setting '{item.Name}' was ignored.",
                        false,
                        location
                    )
                );

                continue;
            }

            result[Regex.Replace(
                item.Name,
                "[A-Z]",
                match => "-" + match.Value.ToLowerInvariant(),
                RegexOptions.CultureInvariant
            )] = value;
        }

        return result;
    }

    private static double ThemeNumber(
        JsonElement root,
        string propertyName,
        double fallback,
        List<Diagnostic> diagnostics,
        string location,
        double minimumInclusive = double.NegativeInfinity,
        double minimumExclusive = double.NegativeInfinity
    )
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return fallback;
        }

        if (!root.TryGetProperty(propertyName, out var property))
        {
            return fallback;
        }

        if (property.ValueKind == JsonValueKind.Number
            && property.TryGetDouble(out var value)
            && double.IsFinite(value)
            && value >= minimumInclusive
            && value > minimumExclusive)
        {
            return value;
        }

        diagnostics.Add(
            new(
                "YADG-GRAPHIC-WARN-002",
                $"Invalid graphics theme value '{propertyName}' was ignored; fallback: the previous value applies.",
                false,
                location
            )
        );

        return fallback;
    }

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var duplicate = element.EnumerateObject().GroupBy(property => property.Name, StringComparer.Ordinal).FirstOrDefault(
                group => group.Count() > 1
            );

            if (duplicate is not null)
            {
                throw new InvalidDataException($"theme contains duplicate property '{duplicate.Key}'");
            }

            foreach (var property in element.EnumerateObject())
            {
                RejectDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                RejectDuplicateProperties(item);
            }
        }
    }
}

internal static class GraphicResources
{
    private static readonly Lazy<JsonDocument> Icons = new(
        () => Load("Yadg.Core.Graphics.Resources.heroicons-outline.json")
    );

    private static readonly Lazy<JsonDocument> Metrics = new(
        () => Load("Yadg.Core.Graphics.Resources.font-metrics.json")
    );

    private static JsonDocument Load(string name)
    {
        using var stream = typeof(GraphicResources).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Required embedded graphics resource '{name}' is missing.");

        return JsonDocument.Parse(stream);
    }

    public static JsonElement? Icon(string name) =>
        Icons.Value.RootElement.GetProperty("icons").TryGetProperty(name, out var value) ? value : null;

    public static (double Advance, double Ascent, double Descent, double LineGap) Measure(
        Rune rune,
        double size,
        bool mono = false,
        bool bold = false,
        bool italic = false
    )
    {
        var face = (mono ? "mono-" : "sans-") + (bold
            ? (italic
                ? "bold-italic"
                : "bold")
            : (italic
                ? "italic"
                : "regular"));

        var data = Metrics.Value.RootElement.GetProperty("faces").GetProperty(face);
        var cp = rune.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var advances = data.GetProperty("advances");

        var advance = advances.TryGetProperty(cp, out var entry)
            ? entry.GetInt32()
            : (int)data.GetProperty("unitsPerEm").GetInt32();

        var units = data.GetProperty("unitsPerEm").GetInt32();

        return (advance * size / units, data.GetProperty("ascent").GetInt32() * size / units, Math.Abs(
            data.GetProperty("descent").GetInt32()
        ) * size / units, data.GetProperty("lineGap").GetInt32() * size / units);
    }

    public static bool HasMetric(
        Rune rune,
        bool mono = false,
        bool bold = false,
        bool italic = false
    )
    {
        var face = (mono ? "mono-" : "sans-") + (bold
            ? (italic
                ? "bold-italic"
                : "bold")
            : (italic
                ? "italic"
                : "regular"));

        return Metrics.Value.RootElement.GetProperty("faces").GetProperty(face).GetProperty("advances")
            .TryGetProperty(
                rune.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                out _
            );
    }

    public static string LicenseText(string name)
    {
        using var stream = typeof(GraphicResources).Assembly.GetManifestResourceStream(
            $"Yadg.Core.Graphics.Resources.{name}-LICENSE.txt"
        )
            ?? throw new InvalidDataException($"Required embedded graphics notice '{name}' is missing.");

        using StreamReader reader = new(stream, Encoding.UTF8, true);

        return reader.ReadToEnd();
    }
}
