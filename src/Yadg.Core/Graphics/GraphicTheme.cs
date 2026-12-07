using System.Text.Json;
using System.Text;

namespace Yadg.Core.Graphics;

public sealed class GraphicTheme
{
    private GraphicTheme(string name, Dictionary<string, string> palette)
    {
        Name = name;
        Palette = palette;
    }

    public string Name { get; }
    public Dictionary<string, string> Palette { get; }
    public double FontSize { get; init; } = 16;
    public double LineHeight { get; init; } = 1.3;
    public double WidthAllowance { get; init; } = 0.05;
    public double EdgeAllowanceEm { get; init; } = 0.08;
    public double ParagraphGap { get; init; } = 8;
    public double ListIndent { get; init; } = 18;
    public double ListGap { get; init; } = 4;
    public double RootWidth { get; init; } = 720;
    public string CanvasFill { get; init; } = "$canvas";

    public static GraphicTheme BuiltIn(string? name)
    {
        var dark = name == "dark";
        var p = dark
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["canvas"] = "#142230", ["surface"] = "#1C2A38", ["subtle"] = "#243649", ["header"] = "#344C65",
                ["text"] = "#E7EFF7", ["muted"] = "#B7CADC", ["border"] = "#708AA3", ["rule"] = "#50677E",
                ["connector"] = "#A1B5C9", ["accent"] = "#9BC8E5", ["accentSurface"] = "#294459", ["positive"] = "#85C8B2",
                ["positiveSurface"] = "#29483F", ["updated"] = "#F0CA8D", ["updatedSurface"] = "#493C29", ["negative"] = "#F0A49C", ["negativeSurface"] = "#482F35",
            }
            : new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["canvas"] = "#FFFFFF", ["surface"] = "#F8FAFC", ["subtle"] = "#EDF2F7", ["header"] = "#E2E8F0",
                ["text"] = "#172B3E", ["muted"] = "#526579", ["border"] = "#8093A6", ["rule"] = "#CBD5E1",
                ["connector"] = "#526B82", ["accent"] = "#245B80", ["accentSurface"] = "#E5F0F7", ["positive"] = "#17644D",
                ["positiveSurface"] = "#E4F3EA", ["updated"] = "#80500F", ["updatedSurface"] = "#FFF0D5", ["negative"] = "#9A3434", ["negativeSurface"] = "#FCE8E6",
            };
        return new(dark ? "dark" : "light", p);
    }

    public string Color(string? value, string fallback)
    {
        if (string.IsNullOrEmpty(value)) return fallback;
        if (value.StartsWith('$')) return Palette.TryGetValue(value[1..], out var color) ? color : fallback;
        return value == "none" || System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9A-Fa-f]{6}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant) ? value : fallback;
    }

    public static GraphicTheme Resolve(string? selector, string configDirectory, List<Diagnostic> diagnostics, string? location = null)
    {
        if (string.IsNullOrWhiteSpace(selector) || selector == "light") return BuiltIn("light");
        if (selector == "dark") return BuiltIn("dark");
        var fallback = BuiltIn("light");
        var diagnosticLocation = location ?? configDirectory;
        if (Path.IsPathRooted(selector) || selector.Contains(':') || selector.Contains('*') || selector.Contains('?') || selector.Contains("..", StringComparison.Ordinal))
        {
            diagnostics.Add(new("YADG-GRAPHIC-WARN-002", "Graphics theme path must be a relative JSON file within its configuration directory; fallback: built-in light theme.", false, diagnosticLocation));
            return fallback;
        }
        try
        {
            var root = Path.GetFullPath(configDirectory);
            var path = Path.GetFullPath(Path.Combine(root, selector));
            if (!path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                throw new IOException("path is outside the configuration root or does not exist");
            for (var current = new FileInfo(path); current is not null && current.FullName.StartsWith(root, StringComparison.OrdinalIgnoreCase); current = current.Directory is null ? null : new FileInfo(current.Directory.FullName))
                if ((File.GetAttributes(current.FullName) & FileAttributes.ReparsePoint) != 0) throw new IOException("theme path contains a reparse point");
            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var element = doc.RootElement;
            RejectDuplicateProperties(element);
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("version", out var version) || version.GetInt32() != 1)
                throw new InvalidDataException("theme must be a JSON object with version 1");
            var baseName = element.TryGetProperty("base", out var baseElement) && baseElement.ValueKind == JsonValueKind.String ? baseElement.GetString() : "light";
            var selected = BuiltIn(baseName == "dark" ? "dark" : "light");
            if (element.TryGetProperty("palette", out var palette) && palette.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in palette.EnumerateObject())
                {
                    if (selected.Palette.ContainsKey(property.Name) && property.Value.ValueKind == JsonValueKind.String && System.Text.RegularExpressions.Regex.IsMatch(property.Value.GetString() ?? "", "^#[0-9A-Fa-f]{6}$"))
                        selected.Palette[property.Name] = property.Value.GetString()!;
                    else diagnostics.Add(new("YADG-GRAPHIC-WARN-002", $"Invalid graphics theme palette property '{property.Name}' was ignored.", false, diagnosticLocation));
                }
            }
            var canvasFill = element.TryGetProperty("canvasFill", out var canvas) && canvas.ValueKind == JsonValueKind.String ? canvas.GetString() : "$canvas";
            if (canvasFill != "$canvas" && canvasFill != "none" && !System.Text.RegularExpressions.Regex.IsMatch(canvasFill ?? "", "^#[0-9A-Fa-f]{6}$"))
            {
                diagnostics.Add(new("YADG-GRAPHIC-WARN-002", "Invalid graphics canvasFill was ignored.", false, diagnosticLocation));
                canvasFill = "$canvas";
            }
            var fontSize = ThemeNumber(element, "fontSize", selected.FontSize, diagnostics, diagnosticLocation, minimumExclusive: 0);
            var lineHeight = ThemeNumber(element, "lineHeight", selected.LineHeight, diagnostics, diagnosticLocation, minimumExclusive: 0);
            var widthAllowance = ThemeNumber(element, "widthAllowance", selected.WidthAllowance, diagnostics, diagnosticLocation, minimumInclusive: 0);
            var edgeAllowance = ThemeNumber(element, "edgeAllowanceEm", selected.EdgeAllowanceEm, diagnostics, diagnosticLocation, minimumInclusive: 0);
            var paragraphGap = ThemeNumber(element, "paragraphGap", selected.ParagraphGap, diagnostics, diagnosticLocation, minimumInclusive: 0);
            var listIndent = ThemeNumber(element, "listIndent", selected.ListIndent, diagnostics, diagnosticLocation, minimumInclusive: 0);
            var listGap = ThemeNumber(element, "listGap", selected.ListGap, diagnostics, diagnosticLocation, minimumInclusive: 0);
            return new GraphicTheme("custom", selected.Palette)
            {
                CanvasFill = canvasFill ?? "$canvas", FontSize = fontSize, LineHeight = lineHeight,
                WidthAllowance = widthAllowance, EdgeAllowanceEm = edgeAllowance,
                ParagraphGap = paragraphGap, ListIndent = listIndent, ListGap = listGap,
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or FormatException)
        {
            diagnostics.Add(new("YADG-GRAPHIC-WARN-002", $"Unable to resolve graphics theme '{selector}': {ex.Message}; fallback: built-in light theme.", false, diagnosticLocation));
            return fallback;
        }
    }

    private static double ThemeNumber(JsonElement root, string propertyName, double fallback, List<Diagnostic> diagnostics, string location, double minimumInclusive = double.NegativeInfinity, double minimumExclusive = double.NegativeInfinity)
    {
        if (!root.TryGetProperty(propertyName, out var property)) return fallback;
        if (property.ValueKind == JsonValueKind.Number && property.TryGetDouble(out var value) && double.IsFinite(value) && value >= minimumInclusive && value > minimumExclusive) return value;
        diagnostics.Add(new("YADG-GRAPHIC-WARN-002", $"Invalid graphics theme value '{propertyName}' was ignored; fallback: the previous value applies.", false, location));
        return fallback;
    }

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var duplicate = element.EnumerateObject().GroupBy(property => property.Name, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);
            if (duplicate is not null) throw new InvalidDataException($"theme contains duplicate property '{duplicate.Key}'");
            foreach (var property in element.EnumerateObject()) RejectDuplicateProperties(property.Value);
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) RejectDuplicateProperties(item);
    }
}

internal static class GraphicResources
{
    private static readonly Lazy<JsonDocument> Icons = new(() => Load("Yadg.Core.Graphics.Resources.heroicons-outline.json"));
    private static readonly Lazy<JsonDocument> Metrics = new(() => Load("Yadg.Core.Graphics.Resources.font-metrics.json"));

    private static JsonDocument Load(string name)
    {
        using var stream = typeof(GraphicResources).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Required embedded graphics resource '{name}' is missing.");
        return JsonDocument.Parse(stream);
    }

    public static JsonElement? Icon(string name) => Icons.Value.RootElement.GetProperty("icons").TryGetProperty(name, out var value) ? value : null;
    public static (double Advance, double Ascent, double Descent, double LineGap) Measure(Rune rune, double size, bool mono = false, bool bold = false, bool italic = false)
    {
        var face = (mono ? "mono-" : "sans-") + (bold ? (italic ? "bold-italic" : "bold") : (italic ? "italic" : "regular"));
        var data = Metrics.Value.RootElement.GetProperty("faces").GetProperty(face);
        var cp = rune.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var advances = data.GetProperty("advances");
        var advance = advances.TryGetProperty(cp, out var entry) ? entry.GetInt32() : (int)data.GetProperty("unitsPerEm").GetInt32();
        var units = data.GetProperty("unitsPerEm").GetInt32();
        return (advance * size / units, data.GetProperty("ascent").GetInt32() * size / units, Math.Abs(data.GetProperty("descent").GetInt32()) * size / units, data.GetProperty("lineGap").GetInt32() * size / units);
    }

    public static string LicenseText(string name)
    {
        using var stream = typeof(GraphicResources).Assembly.GetManifestResourceStream($"Yadg.Core.Graphics.Resources.{name}-LICENSE.txt")
            ?? throw new InvalidDataException($"Required embedded graphics notice '{name}' is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        return reader.ReadToEnd();
    }
}
