using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Yadg.Core.Graphics;

public sealed record GraphicsRenderResult(string? Svg, SvgDimensions? Dimensions, IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsValid => Svg is not null && Diagnostics.All(diagnostic => !diagnostic.IsError);
}

/// <summary>Built-in, Office-independent declarative graphics producer.</summary>
public static class GraphicsRenderer
{
    public static GraphicsRenderResult Render(string body, string figureId, string sourcePath = "<input>", int sourceLine = 1, string? theme = "light", string? themeDirectory = null)
    {
        var themeDiagnostics = new List<Diagnostic>();
        var selectedTheme = GraphicTheme.Resolve(theme, themeDirectory ?? Directory.GetCurrentDirectory(), themeDiagnostics, sourcePath);
        var result = RenderResolved(body, figureId, sourcePath, sourceLine, selectedTheme);
        return themeDiagnostics.Count == 0 ? result : result with { Diagnostics = themeDiagnostics.Concat(result.Diagnostics).ToArray() };
    }

    public static GraphicsRenderResult RenderResolved(string body, string figureId, string sourcePath, int sourceLine, GraphicTheme selectedTheme)
    {
        ArgumentNullException.ThrowIfNull(body);
        var source = new GraphicSource(body, figureId, sourcePath, sourceLine);
        var parsed = GraphicParser.Parse(source);
        var diagnostics = parsed.Diagnostics.ToList();
        if (parsed.Document is null) return new(null, null, diagnostics);
        try
        {
            var renderer = new Renderer(parsed.Document, source, selectedTheme, diagnostics);
            var svg = renderer.Render();
            if (diagnostics.Any(diagnostic => diagnostic.IsError)) return new(null, null, diagnostics);
            var validation = GeneratedSvgValidator.Validate(svg);
            if (!validation.IsValid)
            {
                diagnostics.Add(new("YADG-GRAPHIC-005", $"Generated graphic is not safe passive SVG: {validation.Error}", true, sourcePath));
                return new(null, null, diagnostics);
            }
            return new(svg, validation.Dimensions, diagnostics);
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            diagnostics.Add(new("YADG-GRAPHIC-004", $"Unable to produce graphic '{figureId}': {ex.Message}", true, sourcePath));
            return new(null, null, diagnostics);
        }
    }

    private sealed record TextRun(string Text, bool Bold = false, bool Italic = false, bool Code = false, bool HardBreak = false, string? IconName = null);
    private sealed record TextBlock(int Level, IReadOnlyList<TextRun> Runs, bool Divider = false, IReadOnlyList<IReadOnlyList<TextRun>>? Cells = null, bool Header = false, int ListLevel = -1);
    private sealed record TextLine(double Height, string Text, IReadOnlyList<TextRun> Runs, double FontSize, bool Bold = false);
    private sealed record TableRowLayout(double Y, double Height, TextBlock Block);
    private sealed record Box(GraphicNode Node, double X, double Y, double Width, double Height, List<Box> Children, List<TextBlock> Text, List<(double X, double Y, TextLine? Line)> Lines, List<TableRowLayout> TableRows);

    private sealed class Renderer(GraphicDocument document, GraphicSource source, GraphicTheme theme, List<Diagnostic> diagnostics)
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
        private readonly Dictionary<string, Box> boxes = new(StringComparer.Ordinal);
        private bool hasIcon;
        private string accessibleText = "";
        private double minX;
        private double minY;
        private double maxX;
        private double maxY;

        public string Render()
        {
            ValidateTree(document.Root, new HashSet<string>(StringComparer.Ordinal), null, null);
            ValidateDeclarations();
            var requestedWidth = Number(document.Root.Attributes, "width", theme.RootWidth);
            if (requestedWidth <= 0) Fatal(document.Root.Line, "Root width must be positive.");
            var minWidth = IntrinsicMinimumWidth(document.Root);
            var width = Math.Max(requestedWidth, minWidth);
            if (width > requestedWidth) Warn(document.Root.Line, "YADG-GRAPHIC-WARN-001", $"Root width {requestedWidth} was expanded to {width} to preserve unbreakable content.");
            var root = Arrange(document.Root, 0, 0, width);
            var requestedHeight = Number(document.Root.Attributes, "height", 0);
            var height = Math.Max(1, Math.Max(root.Height, requestedHeight));
            if (requestedHeight > 0 && root.Height > requestedHeight)
                Warn(document.Root.Line, "YADG-GRAPHIC-WARN-001", $"Root height {requestedHeight} was expanded to {root.Height} to preserve content.");
            var svg = new XElement(Svg + "svg",
                new XAttribute("width", F(width)), new XAttribute("height", F(height)), new XAttribute("viewBox", $"0 0 {F(width)} {F(height)}"),
                new XAttribute("role", "img"), new XAttribute("aria-labelledby", "graphic-title graphic-desc"),
                new XElement(Svg + "title", new XAttribute("id", "graphic-title"), source.FigureId),
                new XElement(Svg + "desc", new XAttribute("id", "graphic-desc"), accessibleText.Length == 0 ? $"Graphic {source.FigureId}" : accessibleText),
                new XElement(Svg + "metadata", "YADG native graphics v1; static SVG. Font metrics: Liberation Fonts, SIL OFL 1.1."));
            if (hasIcon) svg.Add(new XElement(Svg + "metadata", GraphicResources.LicenseText("Heroicons")));
            var canvas = theme.Color(theme.CanvasFill, theme.Color("$canvas", "#FFFFFF"));
            svg.Add(new XElement(Svg + "rect", new XAttribute("x", "0"), new XAttribute("y", "0"), new XAttribute("width", F(width)), new XAttribute("height", F(height)), new XAttribute("fill", canvas)));
            minX = minY = 0; maxX = width; maxY = height;
            Draw(root, svg);
            DrawConnections(svg);
            svg.SetAttributeValue("width", F(maxX - minX));
            svg.SetAttributeValue("height", F(maxY - minY));
            svg.SetAttributeValue("viewBox", $"{F(minX)} {F(minY)} {F(maxX - minX)} {F(maxY - minY)}");
            var background = svg.Elements(Svg + "rect").First();
            background.SetAttributeValue("x", F(minX)); background.SetAttributeValue("y", F(minY));
            background.SetAttributeValue("width", F(maxX - minX)); background.SetAttributeValue("height", F(maxY - minY));
            var result = new XDocument(new XDeclaration("1.0", "utf-8", null), svg).ToString(SaveOptions.DisableFormatting);
            return result;
        }

        private void ValidateTree(GraphicNode node, HashSet<string> ids, string? parentKind, IReadOnlyDictionary<string, string>? inherited)
        {
            var authored = node.Attributes.Keys.ToHashSet(StringComparer.Ordinal);
            if (inherited is not null)
                foreach (var key in new[] { "font-role", "font-size", "font-weight", "font-style", "color" })
                    if (!node.Attributes.ContainsKey(key) && inherited.TryGetValue(key, out var value)) node.Attributes[key] = value;
            else
            {
                node.Attributes.TryAdd("font-role", "sans");
                node.Attributes.TryAdd("font-size", F(theme.FontSize));
                node.Attributes.TryAdd("font-weight", "normal");
                node.Attributes.TryAdd("font-style", "normal");
                node.Attributes.TryAdd("color", "$text");
            }
            var allowed = Allowed(node.Kind);
            foreach (var key in node.Attributes.Keys)
                if (!allowed.Contains(key)) Fatal(node.Line, $"Unknown or inapplicable attribute '{key}' on {node.Kind}.");
            foreach (var key in new[] { "width", "height", "min-width", "max-width", "min-height", "max-height", "padding", "stroke-width", "font-size", "gap", "row-gap", "column-gap", "cell-padding", "rule-width", "size", "grow", "weight", "max" })
            {
                if (!node.Attributes.TryGetValue(key, out var raw) || raw == "auto") continue;
                if (!System.Text.RegularExpressions.Regex.IsMatch(raw, @"^-?\d+(?:\.\d+)?$", RegexOptions.CultureInvariant) || !double.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
                {
                    if (key is "width" or "height" or "min-width" or "max-width" or "min-height" or "max-height" or "weight" or "max") Fatal(node.Line, $"Attribute '{key}' must be a finite invariant decimal number.");
                    else { Warn(node.Line, "YADG-GRAPHIC-WARN-002", $"Invalid presentation value for '{key}' was ignored; fallback: the applicable default applies."); node.Attributes.Remove(key); }
                    continue;
                }
                var positive = key is "width" or "height" or "min-width" or "max-width" or "min-height" or "max-height" or "font-size" or "size" or "weight" or "max";
                if (positive ? value <= 0 : value < 0)
                {
                    if (key is "width" or "height" or "min-width" or "max-width" or "min-height" or "max-height" or "weight" or "max") Fatal(node.Line, $"Attribute '{key}' must be {(positive ? "positive" : "nonnegative")}.");
                    else { Warn(node.Line, "YADG-GRAPHIC-WARN-002", $"Invalid presentation value for '{key}' was ignored; fallback: the applicable default applies."); node.Attributes.Remove(key); }
                }
            }
            if (node.Id is not null && !ids.Add(node.Id)) Fatal(node.Line, $"Duplicate graphic ID '{node.Id}'.");
            var hasPlacement = node.Attributes.ContainsKey("row") || node.Attributes.ContainsKey("column") || node.Attributes.ContainsKey("span") || node.Attributes.ContainsKey("row-span");
            if (parentKind is null && hasPlacement) Fatal(node.Line, "The graphic root cannot carry child placement attributes.");
            if (hasPlacement && parentKind != "grid") Fatal(node.Line, "Grid placement attributes apply only to direct grid children.");
            if (node.Attributes.ContainsKey("weight") && (parentKind != "row" || node.Attributes.ContainsKey("width") || node.Kind == "icon" || node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle")) Fatal(node.Line, "weight applies only to a direct row child without a fixed width or fixed-square size.");
            if (node.Kind == "grid" && !node.Attributes.ContainsKey("columns")) Fatal(node.Line, "Grid requires a columns track declaration.");
            if (node.Kind == "icon" && !node.Attributes.ContainsKey("name")) Fatal(node.Line, "Icon requires a name.");
            if (node.Kind == "shape" && !node.Attributes.ContainsKey("kind")) Fatal(node.Line, "Shape requires kind=circle, ellipse, diamond, or hexagon.");
            if (node.Kind == "bar" && (!node.Attributes.ContainsKey("max") || node.Attributes.ContainsKey("value") == node.Attributes.ContainsKey("segments"))) Fatal(node.Line, "Bar requires max and exactly one of value or segments.");
            if (node.Attributes.TryGetValue("style", out var style))
            {
                if (!KnownStyle(style)) Warn(node.Line, "YADG-GRAPHIC-WARN-002", $"Unknown style '{style}' was ignored; fallback: the {node.Kind} defaults apply.");
                else ApplyStyle(node, style, authored);
            }
            foreach (var (key, allowedValues) in new[]
            {
                ("font-role", new[] { "sans", "mono" }), ("font-weight", new[] { "normal", "bold" }),
                ("font-style", new[] { "normal", "italic" }), ("align", new[] { "start", "center", "end", "stretch" }),
                ("valign", new[] { "start", "center", "end", "stretch" }), ("text-align", new[] { "left", "center", "right" }),
            })
                if (node.Attributes.TryGetValue(key, out var value) && !allowedValues.Contains(value, StringComparer.Ordinal))
                { Warn(node.Line, "YADG-GRAPHIC-WARN-002", $"Invalid presentation value '{value}' for '{key}' was ignored; fallback: the applicable default applies."); node.Attributes.Remove(key); }
            foreach (var key in new[] { "fill", "stroke", "color", "rule-color", "track-color" })
                if (node.Attributes.TryGetValue(key, out var color) && !ValidColor(color, key is "fill" or "stroke" or "track-color"))
                { Warn(node.Line, "YADG-GRAPHIC-WARN-002", $"Invalid presentation color for '{key}' was ignored; fallback: the applicable default applies."); node.Attributes.Remove(key); }
            if (node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") is not ("circle" or "ellipse" or "diamond" or "hexagon")) Fatal(node.Line, "Shape kind must be circle, ellipse, diamond, or hexagon.");
            foreach (var key in new[] { "row", "column", "span", "row-span" })
                if (node.Attributes.TryGetValue(key, out var integer) && !System.Text.RegularExpressions.Regex.IsMatch(integer, @"^[1-9]\d*$", RegexOptions.CultureInvariant)) Fatal(node.Line, $"Attribute '{key}' must be a positive integer.");
            if (node.Kind == "grid" && node.Attributes.TryGetValue("columns", out var columns) && !ValidTracks(columns, true)) Fatal(node.Line, "Grid columns must be an integer shorthand or a valid positive fixed/auto/fr track list.");
            if (node.Kind == "grid" && node.Attributes.TryGetValue("rows", out var rows) && !ValidTracks(rows, false)) Fatal(node.Line, "Grid rows must be a valid positive fixed/auto/fr track list.");
            if (node.Kind == "table" && node.Attributes.TryGetValue("columns", out var tableColumns) && !ValidTracks(tableColumns, false)) Fatal(node.Line, "Table columns must be a valid fixed/auto/fr track list.");
            foreach (var child in node.Content.OfType<GraphicChild>()) ValidateTree(child.Node, ids, node.Kind, node.Attributes);
            if (node.Kind == "grid")
            {
                var placed = node.Content.OfType<GraphicChild>().Select(child => (Node: child.Node, HasRow: child.Node.Attributes.ContainsKey("row"), HasColumn: child.Node.Attributes.ContainsKey("column"))).ToArray();
                if (placed.Any(item => item.HasRow != item.HasColumn) || placed.Any(item => item.HasRow) && placed.Any(item => !item.HasRow))
                    Fatal(node.Line, "Grid children must use either complete explicit placement or fully implicit placement.");
            }
            if (node.Kind == "table")
            {
                var blocks = node.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks).ToArray();
                if (blocks.Length == 0 || blocks.Any(block => block.Cells is null) || blocks.Count(block => block.Header) != 1)
                    Fatal(node.Line, "A table wrapper requires exactly one pipe table with a header.");
            }
        }

        private void ValidateDeclarations()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            CollectIds(document.Root, ids);
            foreach (var declaration in document.Declarations)
            {
                if (!ids.Add(declaration.Id)) Fatal(declaration.Line, $"Duplicate graphic identity '{declaration.Id}'.");
                if (declaration is GraphicAnchor anchor && !ContainsElementId(document.Root, anchor.Element)) Fatal(anchor.Line, $"Anchor refers to unknown element '{anchor.Element}'.");
            }
        }

        private static void CollectIds(GraphicNode node, HashSet<string> ids)
        {
            if (node.Id is not null && !ids.Add(node.Id)) return;
            foreach (var child in node.Content.OfType<GraphicChild>()) CollectIds(child.Node, ids);
        }

        private static bool ContainsElementId(GraphicNode node, string id) => node.Id == id || node.Content.OfType<GraphicChild>().Any(child => ContainsElementId(child.Node, id));
        private static bool KnownStyle(string style) => style is "default" or "accent" or "positive" or "updated" or "negative" or "error" or "muted" or "summary" or "metric" or "source" or "properties" or "table" or "table-compact" or "caption";
        private bool ValidColor(string value, bool allowNone)
        {
            if (allowNone && value == "none") return true;
            if (System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)) return true;
            return value.StartsWith('$') && theme.Palette.ContainsKey(value[1..]);
        }
        private static bool ValidTracks(string raw, bool integerShorthand)
        {
            raw = raw.Trim().Trim('"');
            if (integerShorthand && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var count)) return count is > 0 and <= 64;
            var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length is > 0 and <= 64 && parts.All(part => part == "auto" ||
                double.TryParse(part.EndsWith("fr", StringComparison.Ordinal) ? part[..^2] : part, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) && value > 0);
        }

        private void ApplyStyle(GraphicNode node, string style, HashSet<string> authored)
        {
            var (surface, foreground) = style switch
            {
                "accent" => ("accentSurface", "accent"), "positive" => ("positiveSurface", "positive"),
                "updated" => ("updatedSurface", "updated"), "negative" or "error" => ("negativeSurface", "negative"),
                "muted" => ("subtle", "muted"), "metric" => ("accentSurface", "accent"),
                "properties" or "table-compact" => ("surface", "text"), _ => ("surface", "text"),
            };
            void Set(string key, string value) { if (!authored.Contains(key)) node.Attributes[key] = value; }
            if (node.Kind is "card" or "shape") Set("fill", "$" + surface);
            if (node.Kind is "card" or "shape") Set("stroke", "$border");
            Set("color", "$" + foreground);
            if (style == "metric") { Set("font-weight", "bold"); Set("font-size", F(theme.FontSize * 1.65)); }
        }

        private double IntrinsicMinimumWidth(GraphicNode node)
        {
            var horizontalInset = 2 * (Number(node.Attributes, "padding", node.Kind == "card" ? 16 : node.Kind == "shape" ? 8 : 0) + Number(node.Attributes, "stroke-width", node.Kind is "card" or "table" or "shape" ? 1 : 0));
            var textWidth = node.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks).SelectMany(block => LongestWordWidth(block.Runs)).DefaultIfEmpty(0).Max();
            var childWidths = node.Content.OfType<GraphicChild>().Select(child => IntrinsicMinimumWidth(child.Node)).ToArray();
            var gap = Number(node.Attributes, "gap", node.Kind switch { "row" => 16, "grid" => 24, "card" => 10, _ => 0 });
            var content = node.Kind switch
            {
                "row" => childWidths.Sum() + gap * Math.Max(0, childWidths.Length - 1),
                "stack" or "card" or "text" or "table" => Math.Max(textWidth, childWidths.DefaultIfEmpty(0).Max()),
                "grid" => childWidths.DefaultIfEmpty(0).Max(),
                "icon" => Number(node.Attributes, "size", 24),
                "shape" when node.Attributes.GetValueOrDefault("kind") == "circle" => Number(node.Attributes, "size", 48),
                "shape" => Math.Max(Number(node.Attributes, "width", 48), Number(node.Attributes, "stroke-width", 1) + 1),
                "bar" => 48,
                _ => 0,
            };
            var minimum = Math.Max(content + horizontalInset, node.Kind == "icon" ? content : 0);
            var requested = Number(node.Attributes, "width", 0);
            if (node.Kind == "icon") requested = Number(node.Attributes, "size", 24);
            if (node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle") requested = Number(node.Attributes, "size", 48);
            return Math.Max(minimum, requested);
        }

        private IEnumerable<double> LongestWordWidth(IReadOnlyList<TextRun> runs)
        {
            var words = string.Concat(runs.Where(run => run.IconName is null).Select(run => run.Text));
            foreach (var word in Regex.Split(words, "[ \\t\\r\\n]+", RegexOptions.CultureInvariant).Where(word => word.Length > 0))
                yield return MeasureText(word, Number(document.Root.Attributes, "font-size", theme.FontSize));
            if (runs.Any(run => run.IconName is not null)) yield return theme.FontSize;
        }

        private static HashSet<string> Allowed(string kind)
        {
            var common = new[] { "#id", "row", "column", "span", "row-span", "weight", "align", "valign", "width", "height", "min-width", "max-width", "min-height", "max-height", "fill", "stroke", "stroke-width", "padding", "font-role", "font-size", "font-weight", "font-style", "color", "style" };
            var extra = kind switch
            {
                "stack" => new[] { "gap", "radius" },
                "card" => new[] { "gap", "radius", "icon" },
                "row" => new[] { "gap", "radius" },
                "grid" => new[] { "gap", "row-gap", "column-gap", "radius", "columns", "rows" },
                "text" => new[] { "radius", "text-align" },
                "table" => new[] { "columns", "cell-padding", "rule-color", "rule-width", "row-styles", "cell-styles" },
                "spacer" => new[] { "grow" },
                "icon" => new[] { "name", "size", "stroke-width" },
                "shape" => new[] { "kind", "size", "radius" },
                "bar" => new[] { "value", "segments", "max", "track-color" },
                _ => Array.Empty<string>(),
            };
            return new(common.Concat(extra), StringComparer.Ordinal);
        }

        private Box Arrange(GraphicNode node, double x, double y, double slotWidth)
        {
            OperationCancellation.Checkpoint("graphics-layout");
            var padding = Number(node.Attributes, "padding", node.Kind == "card" ? 16 : node.Kind == "shape" ? 8 : 0);
            var strokeWidth = Number(node.Attributes, "stroke-width", node.Kind is "card" or "table" or "shape" ? 1 : 0);
            if (node.Attributes.GetValueOrDefault("stroke") == "none") strokeWidth = 0;
            var gap = Number(node.Attributes, "gap", node.Kind switch { "card" => 10, "row" => 16, "grid" => 24, _ => 10 });
            var requestedWidth = ReferenceEquals(node, document.Root) ? 0 : Number(node.Attributes, "width", 0);
            var fixedSquare = node.Kind == "icon" || node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle";
            if (node.Kind == "icon") requestedWidth = Number(node.Attributes, "size", 24);
            if (node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle") requestedWidth = Number(node.Attributes, "size", 48);
            var shapeFloor = node.Kind == "shape" ? strokeWidth + 1 : 0;
            var effectiveWidth = Math.Max(requestedWidth > 0 ? requestedWidth : slotWidth, shapeFloor);
            if (node.Kind == "bar") effectiveWidth = Math.Max(effectiveWidth, 48);
            if (fixedSquare) effectiveWidth = Math.Max(effectiveWidth, shapeFloor);
            if (node.Kind == "shape" && requestedWidth > 0 && requestedWidth < shapeFloor)
                Warn(node.Line, "YADG-GRAPHIC-WARN-001", $"Shape width {requestedWidth} was expanded to {shapeFloor} to contain its stroke.");
            if (effectiveWidth < slotWidth)
            {
                var alignment = node.Attributes.GetValueOrDefault("align", fixedSquare ? "center" : "stretch");
                if (alignment == "center") x += (slotWidth - effectiveWidth) / 2;
                else if (alignment == "end") x += slotWidth - effectiveWidth;
            }
            var width = effectiveWidth;
            var innerX = x + padding + strokeWidth;
            var innerY = y + padding + strokeWidth;
            var innerWidth = Math.Max(0, width - 2 * (padding + strokeWidth));
            var childNodes = node.Content.OfType<GraphicChild>().Select(child => child.Node).ToArray();
            var markdown = node.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks).ToList();
            if (node.Kind == "bar")
            {
                var authored = node.Attributes.GetValueOrDefault("value") ?? node.Attributes.GetValueOrDefault("segments") ?? "";
                accessibleText += (accessibleText.Length == 0 ? "" : " ") + "Bar " + authored + " / " + node.Attributes.GetValueOrDefault("max", "1");
            }
            double contentHeight = 0;
            var childBoxes = new List<Box>();
            var linePositions = new List<(double X, double Y, TextLine? Line)>();
            var tableRows = new List<TableRowLayout>();
            if (node.Kind == "row")
            {
                var weightTotal = childNodes.Sum(child => Number(child.Attributes, "weight", 1));
                var each = childNodes.Length == 0 ? 0 : (innerWidth - gap * (childNodes.Length - 1)) / Math.Max(1, weightTotal);
                var cursor = innerX;
                foreach (var child in childNodes)
                {
                    var childWidth = each * Number(child.Attributes, "weight", 1);
                    var box = Arrange(child, cursor, innerY, childWidth); childBoxes.Add(box); cursor += childWidth + gap;
                    contentHeight = Math.Max(contentHeight, box.Height);
                }
            }
            else if (node.Kind == "grid")
            {
                var columnSpec = node.Attributes.GetValueOrDefault("columns") ?? "1";
                var cols = GridColumns(columnSpec);
                var columnGap = Number(node.Attributes, "column-gap", gap);
                var trackWidths = GridTrackWidths(columnSpec, childNodes, innerWidth, columnGap);
                var rowHeights = new Dictionary<int, double>();
                var placements = PlaceGridChildren(node, childNodes, cols);
                var arranged = new List<(Box Box, int Row, int RowSpan)>();
                foreach (var placement in placements)
                {
                    var span = placement.Span;
                    var cellWidth = trackWidths.Skip(placement.Column).Take(span).Sum() + columnGap * Math.Max(0, span - 1);
                    var cellX = innerX + trackWidths.Take(placement.Column).Sum() + columnGap * placement.Column;
                    var box = Arrange(placement.Child, cellX, innerY, cellWidth);
                    childBoxes.Add(box); arranged.Add((box, placement.Row, placement.RowSpan));
                    var rowHeight = box.Height / placement.RowSpan;
                    for (var row = placement.Row; row < placement.Row + placement.RowSpan; row++) rowHeights[row] = Math.Max(rowHeights.GetValueOrDefault(row), rowHeight);
                }
                var rowGap = Number(node.Attributes, "row-gap", gap);
                var rowY = innerY;
                var rowTops = new Dictionary<int, double>();
                for (var row = 0; row <= rowHeights.Keys.DefaultIfEmpty(-1).Max(); row++)
                {
                    rowTops[row] = rowY;
                    rowY += rowHeights.GetValueOrDefault(row) + rowGap;
                }
                for (var childIndex = 0; childIndex < arranged.Count; childIndex++)
                    childBoxes[childIndex] = Shift(arranged[childIndex].Box, 0, rowTops.GetValueOrDefault(arranged[childIndex].Row, innerY) - arranged[childIndex].Box.Y);
                contentHeight = Math.Max(0, rowY - innerY - (rowHeights.Count > 0 ? rowGap : 0));
            }
            else
            {
                var cursorY = innerY;
                foreach (var (block, blockIndex) in markdown.Select((block, index) => (block, index)))
                {
                    if (block.Divider) { linePositions.Add((innerX, cursorY + 1, null)); cursorY += 2; continue; }
                    if (block.Cells is not null)
                    {
                        var cellWidth = block.Cells.Count == 0 ? 0 : (node.Kind == "table" ? innerWidth : innerWidth) / block.Cells.Count;
                        var cellPadding = 8d;
                        var rowHeight = block.Cells.Select(cell => Wrap(cell, Math.Max(1, cellWidth - 2 * cellPadding), node.Kind == "table" ? 14 : theme.FontSize).Sum(line => line.Height)).DefaultIfEmpty(0).Max();
                        rowHeight = Math.Max(rowHeight, 14 * theme.LineHeight + 2 * Number(node.Attributes, "cell-padding", node.Kind == "table" ? 6 : 8));
                        tableRows.Add(new(cursorY, rowHeight, block));
                        foreach (var cell in block.Cells) accessibleText += (accessibleText.Length == 0 ? "" : " ") + string.Concat(cell.Select(run => run.Text));
                        var hasNextTableRow = blockIndex + 1 < markdown.Count && markdown[blockIndex + 1].Cells is not null;
                        cursorY += rowHeight + (hasNextTableRow ? Number(node.Attributes, "rule-width", node.Kind == "table" ? 1 : 0) : 0);
                        continue;
                    }
                    var fontSize = block.Level > 0 ? Number(node.Attributes, "font-size", theme.FontSize) * new[] { 1.65, 1.25, 1.1 }[Math.Clamp(block.Level - 1, 0, 2)] : Number(node.Attributes, "font-size", theme.FontSize);
                    var listIndent = block.ListLevel < 0 ? 0 : (block.ListLevel + 1) * theme.ListIndent;
                    var lines = Wrap(block.Runs, Math.Max(1, innerWidth - listIndent), fontSize).Select(line => line with { Bold = block.Level > 0 }).ToArray();
                    foreach (var line in lines)
                    {
                        linePositions.Add((innerX + listIndent, cursorY + line.Height, line)); cursorY += line.Height;
                        accessibleText += (accessibleText.Length == 0 ? "" : " ") + line.Text;
                    }
                    cursorY += block.Level > 0 ? 4 : block.ListLevel >= 0 ? theme.ListGap : theme.ParagraphGap;
                }
                var textHeight = node.Kind == "table"
                    ? Math.Max(0, cursorY - innerY - (tableRows.Count > 1 ? Number(node.Attributes, "rule-width", 1) : 0))
                    : markdown.Count == 0 ? 0 : Math.Max(0, cursorY - innerY - theme.ParagraphGap);
                if (node.Kind is "stack" or "card" or "text" or "table") contentHeight = textHeight;
                if (node.Kind is "stack" or "card")
                {
                    if (markdown.Count > 0 && childNodes.Length > 0) cursorY += gap;
                    foreach (var child in childNodes)
                    {
                        var box = Arrange(child, innerX, cursorY, innerWidth); childBoxes.Add(box); cursorY += box.Height + gap;
                    }
                    contentHeight = Math.Max(0, cursorY - innerY - (childNodes.Length > 0 ? gap : 0));
                }
            }
            if (node.Kind is "icon" or "bar" or "spacer" || node.Kind == "shape" && markdown.Count == 0) contentHeight = LeafHeight(node, innerWidth);
            if (node.Kind == "shape" && contentHeight > 0) contentHeight = Math.Max(contentHeight, shapeFloor);
            var explicitHeight = Number(node.Attributes, "height", 0);
            if (fixedSquare) explicitHeight = Number(node.Attributes, "size", node.Kind == "icon" ? 24 : 48);
            var naturalHeight = node.Kind == "shape" && markdown.Count == 0 ? LeafHeight(node, innerWidth) : contentHeight + 2 * (padding + strokeWidth);
            var height = Math.Max(explicitHeight > 0 ? explicitHeight : naturalHeight, node.Kind == "shape" ? shapeFloor : 0);
            if (node.Kind == "shape" && explicitHeight > 0 && explicitHeight < shapeFloor)
                Warn(node.Line, "YADG-GRAPHIC-WARN-001", $"Shape height {explicitHeight} was expanded to {shapeFloor} to contain its stroke.");
            var maxHeight = Number(node.Attributes, "max-height", double.PositiveInfinity);
            if (height > maxHeight) Warn(node.Line, "YADG-GRAPHIC-WARN-001", $"{node.Kind} height constraint was expanded to preserve content.");
            if (node.Id is not null) boxes[node.Id] = new(node, x, y, width, height, childBoxes, markdown, linePositions, tableRows);
            return new(node, x, y, width, height, childBoxes, markdown, linePositions, tableRows);
        }

        private double LeafHeight(GraphicNode node, double available)
        {
            if (node.Kind == "spacer") return Number(node.Attributes, "height", 0);
            if (node.Kind == "icon") return Number(node.Attributes, "size", 24);
            if (node.Kind == "bar") return node.Attributes.ContainsKey("height") ? Number(node.Attributes, "height", 12) : 12;
            var size = node.Attributes.GetValueOrDefault("kind") == "circle" ? Number(node.Attributes, "size", 48) : Number(node.Attributes, "height", 48);
            return Math.Max(1, size);
        }

        private double[] GridTrackWidths(string specification, GraphicNode[] children, double available, double gap)
        {
            var tokens = int.TryParse(specification, NumberStyles.None, CultureInfo.InvariantCulture, out var shorthand)
                ? Enumerable.Repeat("1fr", Math.Clamp(shorthand, 1, 64)).ToArray()
                : specification.Trim('"').Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var widths = new double[tokens.Length];
            var fr = new double[tokens.Length];
            for (var i = 0; i < tokens.Length; i++)
            {
                var matching = children.Where((child, childIndex) => (int)Number(child.Attributes, "column", childIndex % tokens.Length + 1) == i + 1 && (int)Number(child.Attributes, "span", 1) == 1).ToArray();
                var token = tokens[i];
                if (token == "auto") widths[i] = matching.Select(IntrinsicMinimumWidth).DefaultIfEmpty(0).Max();
                else if (token.EndsWith("fr", StringComparison.Ordinal) && double.TryParse(token[..^2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var weight) && weight > 0) fr[i] = weight;
                else if (double.TryParse(token, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var fixedWidth) && fixedWidth > 0) widths[i] = fixedWidth;
                else fr[i] = 1;
                if (fr[i] > 0) widths[i] = matching.Select(IntrinsicMinimumWidth).DefaultIfEmpty(0).Max();
            }
            var remaining = Math.Max(0, available - gap * Math.Max(0, widths.Length - 1) - widths.Sum());
            var totalFr = fr.Sum();
            if (totalFr > 0) for (var i = 0; i < widths.Length; i++) widths[i] += remaining * fr[i] / totalFr;
            return widths;
        }

        private List<(GraphicNode Child, int Row, int Column, int Span, int RowSpan)> PlaceGridChildren(GraphicNode grid, GraphicNode[] children, int columns)
        {
            var result = new List<(GraphicNode, int, int, int, int)>();
            var explicitPlacement = children.Any(child => child.Attributes.ContainsKey("row") || child.Attributes.ContainsKey("column"));
            var occupied = new HashSet<(int Row, int Column)>();
            var cursorRow = 0; var cursorColumn = 0;
            foreach (var (child, index) in children.Select((child, index) => (child, index)))
            {
                var span = Math.Max(1, (int)Number(child.Attributes, "span", 1));
                var rowSpan = Math.Max(1, (int)Number(child.Attributes, "row-span", 1));
                var row = explicitPlacement ? Math.Max(1, (int)Number(child.Attributes, "row", 1)) - 1 : cursorRow;
                var column = explicitPlacement ? Math.Max(1, (int)Number(child.Attributes, "column", 1)) - 1 : cursorColumn;
                if (!explicitPlacement)
                {
                    while (true)
                    {
                        if (column + span > columns) { row++; column = 0; }
                        var free = Enumerable.Range(row, rowSpan).All(r => Enumerable.Range(column, span).All(c => !occupied.Contains((r, c))));
                        if (free) break;
                        if (++column >= columns) { row++; column = 0; }
                    }
                    for (var r = row; r < row + rowSpan; r++) for (var c = column; c < column + span; c++) occupied.Add((r, c));
                    cursorRow = row; cursorColumn = column + 1;
                }
                else
                {
                    if (column + span > columns) Fatal(child.Line, "Grid child span exceeds the declared column count.");
                    for (var r = row; r < row + rowSpan; r++)
                        for (var c = column; c < column + span; c++)
                            if (!occupied.Add((r, c))) Fatal(child.Line, "Grid children overlap in their declared cells.");
                }
                result.Add((child, row, column, span, rowSpan));
            }
            return result;
        }

        private Box Shift(Box box, double dx, double dy)
        {
            var children = box.Children.Select(child => Shift(child, dx, dy)).ToList();
            var lines = box.Lines.Select(line => (line.X + dx, line.Y + dy, line.Line)).ToList();
            var rows = box.TableRows.Select(row => row with { Y = row.Y + dy }).ToList();
            var shifted = box with { X = box.X + dx, Y = box.Y + dy, Children = children, Lines = lines, TableRows = rows };
            if (box.Node.Id is not null) boxes[box.Node.Id] = shifted;
            return shifted;
        }

        private void Draw(Box box, XElement parent)
        {
            var node = box.Node;
            var fill = theme.Color(node.Attributes.GetValueOrDefault("fill"), node.Kind switch { "card" => theme.Palette["surface"], "shape" => theme.Palette["surface"], "table" => theme.Palette["surface"], _ => "none" });
            var stroke = theme.Color(node.Attributes.GetValueOrDefault("stroke"), node.Kind switch { "card" or "shape" or "table" => theme.Palette["border"], _ => "none" });
            var sw = Number(node.Attributes, "stroke-width", fill == "none" && stroke == "none" ? 0 : 1);
            if (node.Kind is "card" or "shape" or "table")
            {
                var rect = new XElement(Svg + "rect", new XAttribute("x", F(box.X)), new XAttribute("y", F(box.Y)), new XAttribute("width", F(Math.Max(1, box.Width))), new XAttribute("height", F(Math.Max(1, box.Height))), new XAttribute("fill", fill), new XAttribute("stroke", stroke), new XAttribute("stroke-width", F(sw)));
                if (node.Kind is "card" or "stack") rect.Add(new XAttribute("rx", F(Number(node.Attributes, "radius", node.Kind == "card" ? 5 : 0))));
                parent.Add(rect);
            }
            if (node.Kind == "icon") DrawIcon(node.Attributes.GetValueOrDefault("name") ?? "", box.X, box.Y, Number(node.Attributes, "size", 24), parent, node.Line);
            if (node.Kind == "bar") DrawBar(node, box, parent);
            if (node.Kind == "shape") DrawShape(node, box, parent);
            DrawText(box, parent);
            DrawTable(box, parent);
            foreach (var child in box.Children) Draw(child, parent);
        }

        private void DrawTable(Box box, XElement parent)
        {
            if (box.TableRows.Count == 0) return;
            var columns = box.TableRows.Select(row => row.Block.Cells?.Count ?? 0).DefaultIfEmpty(0).Max();
            if (columns == 0) return;
            var padding = Number(box.Node.Attributes, "cell-padding", box.Node.Kind == "table" ? 6 : 8); var rule = Number(box.Node.Attributes, "rule-width", 1); var ruleColor = theme.Color(box.Node.Attributes.GetValueOrDefault("rule-color"), theme.Palette["rule"]);
            var cellWidth = Math.Max(0, (box.Width - Math.Max(0, columns - 1) * rule) / columns);
            foreach (var row in box.TableRows)
            {
                var cells = row.Block.Cells!;
                for (var c = 0; c < columns; c++)
                {
                    var left = box.X + c * (cellWidth + rule);
                    if (row.Block.Header) parent.Add(new XElement(Svg + "rect", new XAttribute("x", F(left)), new XAttribute("y", F(row.Y)), new XAttribute("width", F(cellWidth)), new XAttribute("height", F(row.Height)), new XAttribute("fill", theme.Palette["header"])));
                    var cell = c < cells.Count ? cells[c] : Array.Empty<TextRun>();
                    var font = row.Block.Header ? 14d : 14d;
                    var wrapped = Wrap(cell, Math.Max(1, cellWidth - 2 * padding), font);
                    var textHeight = wrapped.Sum(line => line.Height);
                    var y = row.Y + Math.Max(0, (row.Height - textHeight) / 2);
                    foreach (var line in wrapped)
                    {
                        y += line.Height;
                        var text = new XElement(Svg + "text", new XAttribute("x", F(left + padding)), new XAttribute("y", F(y)), new XAttribute("font-size", F(font)), new XAttribute("font-weight", row.Block.Header ? "bold" : "normal"), new XAttribute("fill", theme.Palette["text"]), new XAttribute(XNamespace.Xml + "space", "preserve"), line.Text);
                        parent.Add(text);
                    }
                }
                if (rule > 0 && !ReferenceEquals(row, box.TableRows.LastOrDefault())) parent.Add(new XElement(Svg + "rect", new XAttribute("x", F(box.X)), new XAttribute("y", F(row.Y + row.Height)), new XAttribute("width", F(box.Width)), new XAttribute("height", F(rule)), new XAttribute("fill", ruleColor)));
                if (rule > 0)
                    for (var c = 1; c < columns; c++) parent.Add(new XElement(Svg + "rect", new XAttribute("x", F(box.X + c * cellWidth + (c - 1) * rule)), new XAttribute("y", F(row.Y)), new XAttribute("width", F(rule)), new XAttribute("height", F(row.Height)), new XAttribute("fill", ruleColor)));
            }
        }

        private void DrawText(Box box, XElement parent)
        {
            var node = box.Node;
            foreach (var (originX, baseline, line) in box.Lines)
            {
                if (line is null) continue;
                var font = line.FontSize;
                var totalWidth = line.Runs.Sum(run => run.IconName is not null ? font : MeasureRun(run, font));
                var align = node.Attributes.GetValueOrDefault("text-align");
                var x = align == "center" ? originX + Math.Max(0, (box.Width - totalWidth) / 2) : align == "right" ? originX + Math.Max(0, box.Width - totalWidth) : originX;
                var chunk = new List<TextRun>();
                void FlushChunk()
                {
                    if (chunk.Count == 0) return;
                    var width = chunk.Sum(run => MeasureRun(run, font));
                    var startX = x;
                    var text = new XElement(Svg + "text", new XAttribute("x", F(startX)), new XAttribute("y", F(baseline)), new XAttribute("font-size", F(font)), new XAttribute("font-weight", line.Bold || node.Attributes.GetValueOrDefault("font-weight") == "bold" ? "bold" : "normal"), new XAttribute("font-style", node.Attributes.GetValueOrDefault("font-style", "normal")), new XAttribute("fill", theme.Color(node.Attributes.GetValueOrDefault("color"), theme.Palette["text"])), new XAttribute(XNamespace.Xml + "space", "preserve"));
                    var cursor = 0d;
                    foreach (var run in chunk)
                    {
                        var face = run.Code || node.Attributes.GetValueOrDefault("font-role") == "mono" ? "Courier New, Liberation Mono, monospace" : "Arial, Liberation Sans, sans-serif";
                        var span = new XElement(Svg + "tspan", new XAttribute("font-family", face), new XAttribute("x", F(startX + cursor)));
                        if (run.Bold) span.SetAttributeValue("font-weight", "bold");
                        if (run.Italic) span.SetAttributeValue("font-style", "italic");
                        span.Add(new XText(run.Text)); text.Add(span); cursor += MeasureRun(run, font);
                    }
                    parent.Add(text); x += width; chunk.Clear();
                }
                foreach (var run in line.Runs)
                {
                    if (run.IconName is null) { chunk.Add(run); continue; }
                    FlushChunk();
                    DrawIcon(run.IconName, x, baseline - font * .82, font, parent, node.Line, theme.Color(node.Attributes.GetValueOrDefault("color"), theme.Palette["text"]), 1.5);
                    x += font;
                }
                FlushChunk();
            }
        }

        private void DrawIcon(string name, double x, double y, double size, XElement parent, int line, string? resolvedColor = null, double? resolvedStrokeWidth = null)
        {
            var data = GraphicResources.Icon(name);
            var color = resolvedColor ?? theme.Palette["accent"];
            var group = new XElement(Svg + "g", new XAttribute("transform", $"translate({F(x)},{F(y)}) scale({F(size / 25.5)}) translate(0.75,0.75)"));
            if (data is null)
            {
                Warn(line, "YADG-GRAPHIC-WARN-003", $"Unknown Heroicon '{name}' rendered as a visible placeholder.");
                group.Add(new XElement(Svg + "rect", new XAttribute("x", "2"), new XAttribute("y", "2"), new XAttribute("width", "20"), new XAttribute("height", "20"), new XAttribute("fill", "none"), new XAttribute("stroke", theme.Palette["muted"]), new XAttribute("stroke-width", "1.5")));
                group.Add(new XElement(Svg + "text", new XAttribute("x", "12"), new XAttribute("y", "16"), new XAttribute("text-anchor", "middle"), new XAttribute("font-size", "12"), new XAttribute("fill", theme.Palette["muted"]), "?"));
            }
            else
            {
                hasIcon = true;
                foreach (var path in data.Value.EnumerateArray())
                    group.Add(new XElement(Svg + "path", new XAttribute("d", path.GetProperty("d").GetString()!), new XAttribute("fill", "none"), new XAttribute("stroke", color), new XAttribute("stroke-width", F(resolvedStrokeWidth ?? 1.5)), new XAttribute("stroke-linecap", path.GetProperty("strokeLinecap").GetString()!), new XAttribute("stroke-linejoin", "round")));
            }
            parent.Add(group);
        }

        private void DrawShape(GraphicNode node, Box box, XElement parent)
        {
            var kind = node.Attributes.GetValueOrDefault("kind"); var s = theme.Color(node.Attributes.GetValueOrDefault("stroke"), theme.Palette["border"]); var fill = theme.Color(node.Attributes.GetValueOrDefault("fill"), theme.Palette["surface"]); var sw = Number(node.Attributes, "stroke-width", 1);
            XElement shape = kind switch
            {
                "circle" => new XElement(Svg + "circle", new XAttribute("cx", F(box.X + box.Width / 2)), new XAttribute("cy", F(box.Y + box.Height / 2)), new XAttribute("r", F(Math.Max(0.5, (Math.Min(box.Width, box.Height) - sw) / 2)))),
                "ellipse" => new XElement(Svg + "ellipse", new XAttribute("cx", F(box.X + box.Width / 2)), new XAttribute("cy", F(box.Y + box.Height / 2)), new XAttribute("rx", F(Math.Max(0.5, (box.Width - sw) / 2))), new XAttribute("ry", F(Math.Max(0.5, (box.Height - sw) / 2)))),
                "diamond" => new XElement(Svg + "path", new XAttribute("d", $"M {F(box.X + box.Width / 2)} {F(box.Y)} L {F(box.X + box.Width)} {F(box.Y + box.Height / 2)} L {F(box.X + box.Width / 2)} {F(box.Y + box.Height)} L {F(box.X)} {F(box.Y + box.Height / 2)} Z")),
                "hexagon" => new XElement(Svg + "path", new XAttribute("d", $"M {F(box.X + box.Width / 4)} {F(box.Y)} L {F(box.X + 3 * box.Width / 4)} {F(box.Y)} L {F(box.X + box.Width)} {F(box.Y + box.Height / 2)} L {F(box.X + 3 * box.Width / 4)} {F(box.Y + box.Height)} L {F(box.X + box.Width / 4)} {F(box.Y + box.Height)} L {F(box.X)} {F(box.Y + box.Height / 2)} Z")),
                _ => new XElement(Svg + "ellipse", new XAttribute("cx", F(box.X + box.Width / 2)), new XAttribute("cy", F(box.Y + box.Height / 2)), new XAttribute("rx", F(box.Width / 2)), new XAttribute("ry", F(box.Height / 2))),
            };
            shape.SetAttributeValue("fill", fill); shape.SetAttributeValue("stroke", s); shape.SetAttributeValue("stroke-width", F(sw)); parent.Add(shape);
        }

        private void DrawBar(GraphicNode node, Box box, XElement parent)
        {
            var valueStrings = node.Attributes.GetValueOrDefault("value")?.Split(',') ?? node.Attributes.GetValueOrDefault("segments")?.Split(',') ?? [];
            var max = Number(node.Attributes, "max", 1); var values = new List<(double Value, string Color)>();
            foreach (var part in valueStrings)
            {
                var pair = part.Split(':'); var raw = pair[0].Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(raw, @"^-?\d+(?:\.\d+)?$", RegexOptions.CultureInvariant) || !double.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value)) { Fatal(node.Line, "Bar data must use finite invariant decimal numbers."); return; }
                values.Add((value, pair.Length > 1 ? theme.Color("$" + pair[1].Trim(), theme.Palette["accent"]) : theme.Color(node.Attributes.GetValueOrDefault("fill"), theme.Palette["accent"])));
            }
            var total = 0d; var invalid = max <= 0; var proportions = new List<double>();
            foreach (var entry in values)
            {
                var quotient = entry.Value / max;
                if (entry.Value < 0 || !double.IsFinite(quotient)) invalid = true;
                proportions.Add(quotient); total += quotient;
                if (!double.IsFinite(total)) invalid = true;
            }
            if (total > 1 + 1e-9) invalid = true;
            var y = box.Y; var h = box.Height;
            if (invalid)
            {
                Warn(node.Line, "YADG-GRAPHIC-WARN-005", "Bar values do not fit their authored scale; fallback: show all values and maximum as text.");
                parent.Add(new XElement(Svg + "text", new XAttribute("x", F(box.X)), new XAttribute("y", F(y + h - 2)), new XAttribute("font-size", "12"), new XAttribute("fill", theme.Palette["text"]), string.Join(" + ", values.Select(v => F(v.Value))) + " / " + F(max)));
                return;
            }
            var track = theme.Color(node.Attributes.GetValueOrDefault("track-color"), theme.Palette["subtle"]);
            parent.Add(new XElement(Svg + "rect", new XAttribute("x", F(box.X)), new XAttribute("y", F(y)), new XAttribute("width", F(box.Width)), new XAttribute("height", F(h)), new XAttribute("fill", track)));
            var cursor = box.X;
            var cumulative = 0d;
            for (var index = 0; index < values.Count; index++)
            {
                var next = Math.Min(1, cumulative + proportions[index]);
                var w = box.Width * (next - cumulative);
                if (double.IsFinite(w) && w >= 0) parent.Add(new XElement(Svg + "rect", new XAttribute("x", F(cursor)), new XAttribute("y", F(y)), new XAttribute("width", F(w)), new XAttribute("height", F(h)), new XAttribute("fill", values[index].Color)));
                cursor += w; cumulative = next;
            }
        }

        private void DrawConnections(XElement svg)
        {
            foreach (var edge in document.Declarations.OfType<GraphicConnection>())
            {
                if (!TryEndpoint(edge.Source, out var a) || !TryEndpoint(edge.Target, out var b))
                {
                    Fatal(edge.Line, $"Connection '{edge.Id}' references an unknown endpoint."); continue;
                }
                List<(double X, double Y)> points;
                if (Math.Abs(a.X - b.X) < .001 && Math.Abs(a.Y - b.Y) < .001)
                {
                    const double length = 16;
                    var normal = EndpointNormal(edge.Source);
                    var perpendicular = (-normal.Y, normal.X);
                    points = [a, (a.X + normal.X * length, a.Y + normal.Y * length), (a.X + (normal.X + perpendicular.Item1) * length, a.Y + (normal.Y + perpendicular.Item2) * length), (a.X + perpendicular.Item1 * length, a.Y + perpendicular.Item2 * length), b];
                    Warn(edge.Line, "YADG-GRAPHIC-WARN-006", $"Connection '{edge.Id}' had coincident endpoints; a visible square loop was added.");
                }
                else
                {
                    var via = new List<(double X, double Y)>();
                    if (edge.Attributes.TryGetValue("via", out var viaText))
                        foreach (var waypointId in viaText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var waypoint = document.Declarations.OfType<GraphicWaypoint>().FirstOrDefault(candidate => candidate.Id == waypointId);
                            if (waypoint is null || !TryRelativeAxis(waypoint.Attributes.GetValueOrDefault("x"), true, out var waypointX) || !TryRelativeAxis(waypoint.Attributes.GetValueOrDefault("y"), false, out var waypointY))
                            { Fatal(edge.Line, $"Connection '{edge.Id}' references an invalid waypoint '{waypointId}'."); continue; }
                            via.Add((waypointX + Number(waypoint.Attributes, "dx", 0), waypointY + Number(waypoint.Attributes, "dy", 0)));
                        }
                    var stops = new[] { a }.Concat(via).Append(b).ToArray();
                    points = [stops[0]];
                    for (var leg = 0; leg < stops.Length - 1; leg++)
                    {
                        var from = stops[leg]; var to = stops[leg + 1];
                        if (edge.Attributes.GetValueOrDefault("route") == "straight" || Math.Abs(from.X - to.X) < .001 || Math.Abs(from.Y - to.Y) < .001) points.Add(to);
                        else { var midX = (from.X + to.X) / 2; points.Add((midX, from.Y)); points.Add((midX, to.Y)); points.Add(to); }
                    }
                }
                var d = "M " + F(points[0].X) + " " + F(points[0].Y) + string.Concat(points.Skip(1).Select(point => " L " + F(point.X) + " " + F(point.Y)));
                foreach (var point in points) { minX = Math.Min(minX, point.X); minY = Math.Min(minY, point.Y); maxX = Math.Max(maxX, point.X); maxY = Math.Max(maxY, point.Y); }
                var line = edge.Attributes.GetValueOrDefault("line", "solid");
                var stroke = theme.Color(edge.Attributes.GetValueOrDefault("stroke"), theme.Palette["connector"]);
                var path = new XElement(Svg + "path", new XAttribute("id", edge.Id), new XAttribute("d", d), new XAttribute("fill", "none"), new XAttribute("stroke", stroke), new XAttribute("stroke-width", F(Number(edge.Attributes, "stroke-width", 1.5))));
                if (line == "dashed") path.SetAttributeValue("stroke-dasharray", "7 5");
                else if (line == "dotted") path.SetAttributeValue("stroke-dasharray", "2 4");
                svg.Add(path);
                if (points.Count >= 2 && edge.Attributes.GetValueOrDefault("end-marker", "arrow") != "none") DrawArrow(points[^2], points[^1], stroke, svg);
                if (edge.Attributes.TryGetValue("label", out var label)) DrawConnectionLabel(points, label, edge.Attributes, svg);
            }
            foreach (var junction in document.Declarations.OfType<GraphicJunction>())
                if (junction.Attributes.GetValueOrDefault("mark", "dot") != "none" && TryEndpoint(junction.Id, out var point))
                    svg.Add(new XElement(Svg + "circle", new XAttribute("cx", F(point.X)), new XAttribute("cy", F(point.Y)), new XAttribute("r", "3"), new XAttribute("fill", theme.Palette["connector"])));
        }

        private void DrawArrow((double X, double Y) from, (double X, double Y) to, string color, XElement parent)
        {
            var dx = to.X - from.X; var dy = to.Y - from.Y; var length = Math.Sqrt(dx * dx + dy * dy);
            if (length <= 0) return;
            var ux = dx / length; var uy = dy / length; var bx = to.X - ux * 8; var by = to.Y - uy * 8;
            var px = -uy * 4; var py = ux * 4;
            parent.Add(new XElement(Svg + "path", new XAttribute("d", $"M {F(to.X)} {F(to.Y)} L {F(bx + px)} {F(by + py)} L {F(bx - px)} {F(by - py)} Z"), new XAttribute("fill", color)));
            minX = Math.Min(minX, Math.Min(to.X, bx - Math.Abs(px))); minY = Math.Min(minY, Math.Min(to.Y, by - Math.Abs(py)));
            maxX = Math.Max(maxX, Math.Max(to.X, bx + Math.Abs(px))); maxY = Math.Max(maxY, Math.Max(to.Y, by + Math.Abs(py)));
        }

        private void DrawConnectionLabel(IReadOnlyList<(double X, double Y)> points, string label, IReadOnlyDictionary<string, string> attributes, XElement parent)
        {
            if (points.Count < 2) return;
            var lengths = points.Zip(points.Skip(1), (a, b) => Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y)).ToArray();
            var total = lengths.Sum(); if (total <= 0) return;
            var fraction = Math.Clamp(Number(attributes, "label-at", 50) / 100, 0, 1);
            var distance = total * fraction;
            for (var index = 0; index < lengths.Length; index++)
            {
                if (distance > lengths[index]) { distance -= lengths[index]; continue; }
                var start = points[index]; var end = points[index + 1]; var length = lengths[index];
                var ratio = length == 0 ? 0 : distance / length;
                var x = start.X + (end.X - start.X) * ratio; var y = start.Y + (end.Y - start.Y) * ratio;
                var width = MeasureText(label, 12); var baseline = y - 5;
                parent.Add(new XElement(Svg + "text", new XAttribute("x", F(x - width / 2)), new XAttribute("y", F(baseline)), new XAttribute("font-size", "12"), new XAttribute("fill", theme.Color(attributes.GetValueOrDefault("color"), theme.Palette["text"])), label));
                minX = Math.Min(minX, x - width / 2); maxX = Math.Max(maxX, x + width / 2); minY = Math.Min(minY, baseline - 14); maxY = Math.Max(maxY, baseline + 2);
                break;
            }
        }

        private (double X, double Y) EndpointNormal(string endpoint)
        {
            var side = endpoint.Split('.', 2).LastOrDefault() ?? "right";
            return side switch { "top" => (0, -1), "bottom" => (0, 1), "left" => (-1, 0), _ => (1, 0) };
        }

        private bool TryEndpoint(string endpoint, out (double X, double Y) point)
        {
            var parts = endpoint.Split('.', 2);
            var junction = document.Declarations.OfType<GraphicJunction>().FirstOrDefault(candidate => candidate.Id == parts[0]);
            if (junction is not null)
            {
                if (!TryRelativeAxis(junction.Attributes.GetValueOrDefault("x"), true, out var x) || !TryRelativeAxis(junction.Attributes.GetValueOrDefault("y"), false, out var y)) { point = default; return false; }
                point = (x + Number(junction.Attributes, "dx", 0), y + Number(junction.Attributes, "dy", 0));
                return true;
            }
            if (!boxes.TryGetValue(parts[0], out var box)) { point = default; return false; }
            var side = parts.Length == 2 ? parts[1] : "right";
            var declared = document.Declarations.OfType<GraphicAnchor>().FirstOrDefault(anchor => anchor.Element == parts[0] && anchor.Name == side);
            if (declared is not null)
            {
                if (declared.Attributes.TryGetValue("align-to", out var alignTo) && TryEndpoint(alignTo, out var aligned)) { point = aligned; return true; }
                var declaredSide = declared.Attributes.GetValueOrDefault("side", "right");
                var offset = Number(declared.Attributes, "offset", 50) / 100;
                point = declaredSide switch
                {
                    "top" => (box.X + box.Width * offset, box.Y), "bottom" => (box.X + box.Width * offset, box.Y + box.Height),
                    "left" => (box.X, box.Y + box.Height * offset), "right" => (box.X + box.Width, box.Y + box.Height * offset), _ => (box.X + box.Width, box.Y + box.Height / 2),
                };
                return true;
            }
            point = side switch { "top" => (box.X + box.Width / 2, box.Y), "bottom" => (box.X + box.Width / 2, box.Y + box.Height), "left" => (box.X, box.Y + box.Height / 2), _ => (box.X + box.Width, box.Y + box.Height / 2) };
            return true;
        }

        private bool TryRelativeAxis(string? reference, bool horizontal, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(reference)) return false;
            var anchors = reference.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (anchors.Length is < 1 or > 2) return false;
            var points = new List<(double X, double Y)>();
            foreach (var anchor in anchors)
            {
                if (!TryEndpoint(anchor, out var point)) return false;
                points.Add(point);
            }
            value = points.Average(point => horizontal ? point.X : point.Y);
            return double.IsFinite(value);
        }

        private List<TextBlock> ParseBlocks(GraphicMarkdown block)
        {
            var result = new List<TextBlock>();
            var builder = new MarkdownPipelineBuilder().UsePipeTables(new PipeTableOptions { RequireHeaderSeparator = true, UseHeaderForColumnCount = false });
            builder.InlineParsers.Insert(0, new GraphicIconInlineParser());
            var pipeline = builder.Build();
            var ast = Markdown.Parse(block.Source, pipeline);
            foreach (var node in ast)
            {
                if (node is HeadingBlock heading) result.Add(new(heading.Level, ReadInline(heading.Inline)));
                else if (node is ParagraphBlock paragraph) result.Add(new(0, ReadInline(paragraph.Inline)));
                else if (node is ListBlock list) AppendList(list, 0, result, block.Line);
                else if (node is ThematicBreakBlock) result.Add(new(0, [], true));
                else if (node is Table table)
                {
                    var header = table.OfType<TableRow>().FirstOrDefault(row => row.IsHeader);
                    var declaredColumns = header?.OfType<TableCell>().Count(cell => cell.Any()) ?? 0;
                    if (declaredColumns == 0) { Fatal(block.Line + table.Line, "Graphic table must declare at least one header column."); continue; }
                    foreach (var row in table.OfType<TableRow>())
                    {
                        var sourceCells = row.OfType<TableCell>().ToArray();
                        if (row.IsHeader && sourceCells.Count(cell => cell.Any()) != declaredColumns) Fatal(block.Line + row.Line, $"Graphic table header has {sourceCells.Count(cell => cell.Any())} authored cells; expected {declaredColumns}.");
                        if (sourceCells.Skip(declaredColumns).Any(cell => cell.Any())) Fatal(block.Line + row.Line, $"Graphic table row has excess authored cells beyond {declaredColumns}; excess authored cells are never discarded.");
                        var cells = new List<IReadOnlyList<TextRun>>();
                        var missing = 0;
                        foreach (var cell in sourceCells.Take(declaredColumns))
                        {
                            var cellParagraph = cell.OfType<ParagraphBlock>().FirstOrDefault();
                            if (!cell.Any()) missing++;
                            cells.Add(cellParagraph is null ? Array.Empty<TextRun>() : ReadInline(cellParagraph.Inline));
                        }
                        if (!row.IsHeader && sourceCells.Length < declaredColumns)
                        {
                            var absent = declaredColumns - cells.Count;
                            missing += absent;
                            cells.AddRange(Enumerable.Range(0, absent).Select(_ => (IReadOnlyList<TextRun>)Array.Empty<TextRun>()));
                        }
                        if (!row.IsHeader && missing > 0) Warn(block.Line + row.Line, "YADG-GRAPHIC-WARN-001", $"Data row is missing {missing} trailing cell(s); fallback: keep the row and display the cells as empty.");
                        if (cells.Count > declaredColumns) cells.RemoveRange(declaredColumns, cells.Count - declaredColumns);
                        result.Add(new(0, [], Cells: cells, Header: row.IsHeader));
                    }
                }
                else Fatal(block.Line + node.Line, $"Unsupported Markdown block '{node.GetType().Name}' in graphic.");
            }
            return result;
        }

        private void AppendList(ListBlock list, int depth, List<TextBlock> output, int sourceLine)
        {
            if (depth >= 9) { Fatal(sourceLine, "Graphic lists are limited to nine nesting levels."); return; }
            var ordinal = int.TryParse(list.OrderedStart, NumberStyles.None, CultureInfo.InvariantCulture, out var start) ? start : 1;
            foreach (var item in list.OfType<ListItemBlock>())
            {
                var blocks = item.ToArray();
                var paragraph = blocks.OfType<ParagraphBlock>().FirstOrDefault();
                if (paragraph is null) { Fatal(sourceLine + item.Line, "Graphic list items require a paragraph."); continue; }
                if (blocks.OfType<ParagraphBlock>().Skip(1).Any() || blocks.Any(child => child is not ParagraphBlock and not ListBlock)) Fatal(sourceLine + item.Line, "Graphic list items support one paragraph and optional nested lists only.");
                var marker = list.IsOrdered ? $"{ordinal++}. " : "• ";
                output.Add(new(0, new[] { new TextRun(marker) }.Concat(ReadInline(paragraph.Inline)).ToArray(), ListLevel: depth));
                foreach (var nested in blocks.OfType<ListBlock>()) AppendList(nested, depth + 1, output, sourceLine + nested.Line);
            }
        }

        private List<TextRun> ReadInline(ContainerInline? container)
        {
            var runs = new List<TextRun>();
            for (var child = container?.FirstChild; child is not null; child = child.NextSibling)
            {
                switch (child)
                {
                    case GraphicIconInline icon: runs.Add(new(string.Empty, IconName: icon.Name)); break;
                    case LiteralInline literal: runs.Add(new(literal.Content.ToString())); break;
                    case CodeInline code: runs.Add(new(code.Content, Code: true)); break;
                    case EmphasisInline emphasis:
                        runs.AddRange(ReadInline(emphasis).Select(run => run with { Bold = emphasis.DelimiterCount > 1 || run.Bold, Italic = emphasis.DelimiterCount == 1 || run.Italic })); break;
                    case LineBreakInline br: runs.Add(new(br.IsHard ? "\n" : " ", HardBreak: br.IsHard)); break;
                    case HtmlEntityInline entity: runs.Add(new(entity.Transcoded.ToString())); break;
                    case ContainerInline nested: runs.AddRange(ReadInline(nested)); break;
                    default: Fatal(0, $"Unsupported Markdown inline '{child.GetType().Name}' in graphic."); break;
                }
            }
            return runs;
        }

        private List<TextLine> Wrap(IReadOnlyList<TextRun> runs, double width, double size)
        {
            var result = new List<TextLine>(); var lineRuns = new List<TextRun>(); var lineWidth = 0d;
            var wordRuns = new List<TextRun>(); var wordWidth = 0d; var pendingSpace = false;
            var limit = Math.Max(1, width);
            void FlushWord()
            {
                if (wordRuns.Count == 0) return;
                var separator = pendingSpace && lineWidth > 0 ? size * .5 : 0;
                if (lineWidth > 0 && lineWidth + separator + wordWidth > limit)
                {
                    PushLine();
                    separator = 0;
                }
                if (separator > 0) { lineRuns.Add(new(" ")); lineWidth += separator; }
                lineRuns.AddRange(wordRuns);
                lineWidth += wordWidth; wordRuns.Clear(); wordWidth = 0; pendingSpace = false;
            }
            void PushLine()
            {
                var text = string.Concat(lineRuns.Select(run => run.IconName is null ? run.Text : string.Empty));
                result.Add(new(size * theme.LineHeight, text, lineRuns.ToArray(), size));
                lineRuns.Clear(); lineWidth = 0;
            }
            foreach (var run in runs)
            {
                if (run.HardBreak)
                {
                    FlushWord(); PushLine(); continue;
                }
                if (run.IconName is not null)
                {
                    FlushWord();
                    var iconWord = new TextRun(string.Empty, IconName: run.IconName);
                    var separator = pendingSpace && lineWidth > 0 ? size * .5 : 0;
                    if (lineWidth > 0 && lineWidth + separator + size > limit) { PushLine(); separator = 0; }
                    if (separator > 0) { lineRuns.Add(new(" ")); lineWidth += separator; }
                    lineRuns.Add(iconWord); lineWidth += size; pendingSpace = false; continue;
                }
                foreach (var part in Regex.Split(run.Text, "(?<= )|(?= )", RegexOptions.CultureInvariant))
                {
                    if (part.Length == 0) continue;
                    if (part.All(c => c is ' ' or '\t')) { FlushWord(); pendingSpace = true; continue; }
                    var piece = run with { Text = part };
                    wordRuns.Add(piece); wordWidth += MeasureRun(piece, size);
                }
            }
            FlushWord();
            if (lineRuns.Count > 0 || result.Count == 0) PushLine();
            return result;
        }

        private static double MeasureRun(TextRun run, double size)
        {
            var width = 0d;
            foreach (var rune in run.Text.EnumerateRunes()) width += GraphicResources.Measure(rune, size, run.Code, run.Bold, run.Italic).Advance;
            return width;
        }

        private static double MeasureText(string text, double size) => MeasureRun(new(text), size);

        private static int GridColumns(string value)
        {
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count)) return Math.Clamp(count, 1, 64);
            return Math.Max(1, value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
        }

        private static double Number(IReadOnlyDictionary<string, string> attrs, string key, double fallback)
        {
            if (!attrs.TryGetValue(key, out var value) || value is "auto") return fallback;
            return double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : fallback;
        }

        private static string F(double value)
        {
            if (!double.IsFinite(value)) throw new InvalidDataException("Graphics geometry contains a nonfinite coordinate.");
            if (value == 0) value = 0;
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private void Fatal(int line, string message)
        {
            var diagnostic = new Diagnostic("YADG-GRAPHIC-002", message, true, $"{source.SourcePath}:{source.OpeningLine + line}");
            if (!diagnostics.Contains(diagnostic)) diagnostics.Add(diagnostic);
        }

        private void Warn(int line, string code, string message)
        {
            var diagnostic = new Diagnostic(code, message, false, $"{source.SourcePath}:{source.OpeningLine + line}");
            if (!diagnostics.Contains(diagnostic)) diagnostics.Add(diagnostic);
        }
    }
}
