using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Yadg.Core.Graphics;

public sealed record GraphicsRenderResult(
    string? Svg,
    SvgDimensions? Dimensions,
    IReadOnlyList<Diagnostic> Diagnostics
)
{
    public bool IsValid => Svg is not null && Diagnostics.All(diagnostic => !diagnostic.IsError);
}

/// <summary>Built-in, Office-independent declarative graphics producer.</summary>
public static class GraphicsRenderer
{
    public static GraphicsRenderResult Render(
        string body,
        string figureId,
        string sourcePath = "<input>",
        int sourceLine = 1,
        string? theme = "light",
        string? themeDirectory = null
    )
    {
        List<Diagnostic> themeDiagnostics = new();

        var selectedTheme = GraphicTheme.Resolve(
            theme,
            themeDirectory ?? Directory.GetCurrentDirectory(),
            themeDiagnostics,
            sourcePath
        );

        var result = RenderResolved(body, figureId, sourcePath, sourceLine, selectedTheme);

        return themeDiagnostics.Count == 0
            ? result
            : result with
            {
                Diagnostics = themeDiagnostics.Concat(result.Diagnostics).ToArray()
            };
    }

    public static GraphicsRenderResult RenderResolved(
        string body,
        string figureId,
        string sourcePath,
        int sourceLine,
        GraphicTheme selectedTheme
    )
    {
        ArgumentNullException.ThrowIfNull(body);

        // Private processing keys never reach SVG titles, accessible text or diagnostics; use a neutral source description.
        figureId = AuthoredIdentity.IsPrivate(figureId)
            ? AuthoredIdentity.SourceDescription("graphic", sourcePath, sourceLine)
            : figureId;

        GraphicSource source = new(body, figureId, sourcePath, sourceLine);
        var parsed = GraphicParser.Parse(source);
        var diagnostics = parsed.Diagnostics.ToList();

        if (parsed.Document is null)
        {
            return new(null, null, diagnostics);
        }

        try
        {
            Renderer renderer = new(parsed.Document, source, selectedTheme, diagnostics);
            var svg = renderer.Render();

            if (diagnostics.Any(diagnostic => diagnostic.IsError))
            {
                return new(null, null, diagnostics);
            }

            var validation = GeneratedSvgValidator.Validate(svg);

            if (!validation.IsValid)
            {
                diagnostics.Add(
                    new(
                        "YADG-GRAPHIC-005",
                        $"Generated graphic is not safe passive SVG: {validation.Error}",
                        true,
                        sourcePath
                    )
                );

                return new(null, null, diagnostics);
            }

            return new(svg, validation.Dimensions, diagnostics);
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            diagnostics.Add(
                new("YADG-GRAPHIC-004", $"Unable to produce graphic '{figureId}': {ex.Message}", true, sourcePath)
            );

            return new(null, null, diagnostics);
        }
    }

    private sealed record TextRun(
        string Text,
        bool Bold = false,
        bool Italic = false,
        bool Code = false,
        bool HardBreak = false,
        string? IconName = null,
        double IconSize = 0
    );

    private sealed record TextBlock(
        int Level,
        IReadOnlyList<TextRun> Runs,
        bool Divider = false,
        IReadOnlyList<IReadOnlyList<TextRun>>? Cells = null,
        bool Header = false,
        int ListLevel = -1,
        IReadOnlyList<string>? Alignments = null,
        string? ListMarker = null,
        double ListMarkerWidth = 0
    );

    private sealed record TextLine(
        double Height,
        double BaselineOffset,
        double ReservedWidth,
        double EdgeInset,
        string Text,
        IReadOnlyList<TextRun> Runs,
        double FontSize,
        bool Bold = false,
        string? ListMarker = null,
        double MarkerX = 0
    );

    private sealed record TableRowLayout(
        double Y,
        double Height,
        TextBlock Block,
        double[] ColumnWidths
    );

    private sealed record MarkdownLayout(
        double Height,
        List<(double X, double Y, TextLine? Line)> Lines,
        List<TableRowLayout> TableRows
    );

    private sealed record ContentPaintItem(
        int ChildIndex,
        int LineStart,
        int LineCount,
        int TableStart,
        int TableCount
    );

    private sealed record ProtectedObstacle(
        string Identity,
        Box Owner,
        double X,
        double Y,
        double Width,
        double Height,
        bool IsSelectedEndpoint
    );

    private sealed record EndpointSelection(
        Box Owner,
        (double X, double Y, double Width, double Height) Bounds,
        bool IsTableSubregion,
        bool IsTableCell
    );

    private readonly record struct VisualBounds(
        double X,
        double Y,
        double Width,
        double Height
    )
    {
        public double Right => X + Width;

        public double Bottom => Y + Height;

        public VisualBounds Include(VisualBounds other)
        {
            var left = Math.Min(X, other.X);
            var top = Math.Min(Y, other.Y);
            var right = Math.Max(Right, other.Right);
            var bottom = Math.Max(Bottom, other.Bottom);

            return new(left, top, right - left, bottom - top);
        }

        public bool Intersects(VisualBounds other, double tolerance = 1e-8) =>
            X < other.Right - tolerance
                && Right > other.X + tolerance
                && Y < other.Bottom - tolerance
                && Bottom > other.Y + tolerance;
    }

    private readonly record struct ResolvedMarker(
        string Kind,
        double Length,
        double Width
    )
    {
        public double Footprint => Kind switch
        {
            "none" => 0,
            "circle" => Width,
            _ => Length
        };

        public double TrimDistance => Kind switch
        {
            "arrow"
                or "diamond"
                or "open-diamond" => Length,
            "circle" => Width,
            _ => 0
        };

        public ResolvedMarker Scale(double scale) => this with
        {
            Length = Length * scale,
            Width = Width * scale
        };
    }

    private sealed record PaintedGeometry(
        string Identity,
        string Kind,
        VisualBounds Bounds,
        string? ConnectionId = null,
        string? Endpoint = null,
        GraphicConnection? Edge = null,
        int Line = 0
    );

    private sealed class FlowLayoutItem
    {
        public int ChildIndex { get; init; } = -1;

        public int LineStart
        {
            get; init;
        }

        public int LineCount
        {
            get; init;
        }

        public int TableStart
        {
            get; init;
        }

        public int TableCount
        {
            get; init;
        }

        public double Height
        {
            get; set;
        }

        public double Y
        {
            get; set;
        }
    }

    private sealed record Box(
        GraphicNode Node,
        double X,
        double Y,
        double Width,
        double Height,
        List<Box> Children,
        List<TextBlock> Text,
        List<(double X, double Y, TextLine? Line)> Lines,
        List<TableRowLayout> TableRows,
        List<ContentPaintItem> ContentOrder
    );

    private sealed class Renderer(
        GraphicDocument document,
        GraphicSource source,
        GraphicTheme theme,
        List<Diagnostic> diagnostics
    )
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
        private readonly Dictionary<string, Box> boxes = new(StringComparer.Ordinal);
        private readonly HashSet<int> unsupportedScalars = [];
        private bool hasIcon;
        private string accessibleText = "";
        private double minX;
        private double minY;
        private double maxX;
        private double maxY;
        private Box? arrangedRoot;

        public string Render()
        {
            ValidateTree(document.Root, new HashSet<string>(StringComparer.Ordinal), null, null);
            ValidateDeclarations();

            var requestedWidth = theme.RootWidth;

            if (document.Root.Attributes.TryGetValue("width", out var authoredRootWidth))
            {
                if (!TryPositiveNumber(authoredRootWidth, out requestedWidth))
                {
                    Fatal(
                        document.Root.Line,
                        "Root width must be a positive finite number; auto is not valid on the root."
                    );

                    requestedWidth = theme.RootWidth;
                }
            }

            var minWidth = IntrinsicMinimumWidth(document.Root);
            var width = Math.Max(requestedWidth, minWidth);

            if (width > requestedWidth)
            {
                Warn(
                    document.Root.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"Root width {requestedWidth} was expanded to {width} to preserve unbreakable content."
                );
            }

            var root = Arrange(document.Root, 0, 0, width);

            arrangedRoot = root;

            var requestedHeight = Number(document.Root.Attributes, "height", 0);
            var height = Math.Max(1, Math.Max(root.Height, requestedHeight));

            if (requestedHeight > 0 && root.Height > requestedHeight)
            {
                Warn(
                    document.Root.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"Root height {requestedHeight} was expanded to {root.Height} to preserve content."
                );
            }

            XElement svg = new(
                Svg + "svg",
                new XAttribute("width", F(width)),
                new XAttribute("height", F(height)),
                new XAttribute("viewBox", $"0 0 {F(width)} {F(height)}"),
                new XAttribute("role", "img"),
                new XAttribute("aria-labelledby", "graphic-title graphic-desc"),
                new XElement(Svg + "title", new XAttribute("id", "graphic-title"), source.FigureId),
                new XElement(
                    Svg + "desc",
                    new XAttribute("id", "graphic-desc"),
                    accessibleText.Length == 0 ? $"Graphic {source.FigureId}" : accessibleText
                ),
                new XElement(
                    Svg + "metadata",
                    "YADG native graphics v1; static SVG. Font metrics: Liberation Fonts, SIL OFL 1.1."
                )
            );

            if (hasIcon)
            {
                svg.Add(new XElement(Svg + "metadata", GraphicResources.LicenseText("Heroicons")));
            }

            var canvas = theme.Color(theme.CanvasFill, theme.Color("$canvas", "#FFFFFF"));

            svg.Add(
                new XElement(
                    Svg + "rect",
                    new XAttribute("x", "0"),
                    new XAttribute("y", "0"),
                    new XAttribute("width", F(width)),
                    new XAttribute("height", F(height)),
                    new XAttribute("fill", canvas)
                )
            );

            minX = minY = 0;
            maxX = width;
            maxY = height;

            XElement backgroundLayer = new(Svg + "g", new XAttribute("id", "graphic-backgrounds"));
            XElement connectionLayer = new(Svg + "g", new XAttribute("id", "graphic-connections"));
            XElement contentLayer = new(Svg + "g", new XAttribute("id", "graphic-content"));
            XElement overlayLayer = new(Svg + "g", new XAttribute("id", "graphic-overlays"));

            svg.Add(backgroundLayer, connectionLayer, contentLayer, overlayLayer);
            DrawBackgrounds(root, backgroundLayer);
            DrawConnections(connectionLayer, overlayLayer);
            DrawContents(root, contentLayer);
            ApplyCanvasInset();

            svg.Element(Svg + "desc")!.Value = accessibleText.Length == 0
                ? $"Graphic {source.FigureId}"
                : accessibleText;

            svg.SetAttributeValue("width", F(maxX - minX));
            svg.SetAttributeValue("height", F(maxY - minY));
            svg.SetAttributeValue("viewBox", $"{F(minX)} {F(minY)} {F(maxX - minX)} {F(maxY - minY)}");

            var background = svg.Elements(Svg + "rect").First();

            background.SetAttributeValue("x", F(minX));
            background.SetAttributeValue("y", F(minY));
            background.SetAttributeValue("width", F(maxX - minX));
            background.SetAttributeValue("height", F(maxY - minY));

            var result = new XDocument(new XDeclaration("1.0", "utf-8", null), svg).ToString(
                SaveOptions.DisableFormatting
            );

            return result;
        }

        private void ValidateTree(
            GraphicNode node,
            HashSet<string> ids,
            string? parentKind,
            IReadOnlyDictionary<string, string>? inherited
        )
        {
            var authored = node.Attributes.Keys.ToHashSet(StringComparer.Ordinal);

            if (inherited is not null)
            {
                foreach (var key in new[] { "font-role", "font-size", "font-weight", "font-style", "color" })
                {
                    if (!node.Attributes.ContainsKey(key) && inherited.TryGetValue(key, out var value))
                    {
                        node.Attributes[key] = value;
                    }
                }
            }
            else
            {
                node.Attributes.TryAdd("font-role", "sans");
                node.Attributes.TryAdd("font-size", F(theme.FontSize));
                node.Attributes.TryAdd("font-weight", "normal");
                node.Attributes.TryAdd("font-style", "normal");
                node.Attributes.TryAdd("color", "$text");
            }

            ApplyDefaults(node, authored);

            var allowed = Allowed(node.Kind);

            foreach (var key in node.Attributes.Keys)
            {
                // canvas-inset is a root-only outer canvas property (M0027 B); nested use is inapplicable.
                if (!allowed.Contains(key) && !(key == "canvas-inset" && parentKind is null))
                {
                    Fatal(node.Line, $"Unknown or inapplicable attribute '{key}' on {node.Kind}.");
                }
            }

            if (parentKind is null
                && node.Attributes.TryGetValue("canvas-inset", out var rawCanvasInset)
                && !TryParsePadding(rawCanvasInset, out _))
            {
                Fatal(
                    node.Line,
                    "Attribute 'canvas-inset' must be one, two, or four finite nonnegative decimal numbers."
                );
            }

            foreach (var key in new[] {
                "width",
                "height",
                "min-width",
                "max-width",
                "min-height",
                "max-height",
                "stroke-width",
                "font-size",
                "gap",
                "row-gap",
                "column-gap",
                "rule-width",
                "size",
                "grow",
                "weight",
                "max"
            })
            {
                if (!node.Attributes.TryGetValue(key, out var raw) || raw == "auto")
                {
                    continue;
                }

                if (!System.Text.RegularExpressions.Regex.IsMatch(
                    raw,
                    @"^-?\d+(?:\.\d+)?$",
                    RegexOptions.CultureInvariant
                )
                    || !double.TryParse(
                        raw,
                        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out var value
                    )
                    || !double.IsFinite(value))
                {
                    if (key is "width"
                        or "height"
                        or "min-width"
                        or "max-width"
                        or "min-height"
                        or "max-height"
                        or "weight"
                        or "grow"
                        or "max")
                    {
                        Fatal(node.Line, $"Attribute '{key}' must be a finite invariant decimal number.");
                    }
                    else
                    {
                        Warn(
                            node.Line,
                            "YADG-GRAPHIC-WARN-002",
                            $"Invalid presentation value for '{key}' was ignored; fallback: the applicable default applies."
                        );

                        node.Attributes.Remove(key);
                    }

                    continue;
                }

                var positive = key is "width"
                    or "height"
                    or "min-width"
                    or "max-width"
                    or "min-height"
                    or "max-height"
                    or "font-size"
                    or "size"
                    or "weight"
                    or "grow"
                    or "max";

                if (positive ? value <= 0 : value < 0)
                {
                    if (key is "width"
                        or "height"
                        or "min-width"
                        or "max-width"
                        or "min-height"
                        or "max-height"
                        or "weight"
                        or "grow"
                        or "max")
                    {
                        Fatal(node.Line, $"Attribute '{key}' must be {(positive ? "positive" : "nonnegative")}.");
                    }
                    else
                    {
                        Warn(
                            node.Line,
                            "YADG-GRAPHIC-WARN-002",
                            $"Invalid presentation value for '{key}' was ignored; fallback: the applicable default applies."
                        );

                        node.Attributes.Remove(key);
                    }
                }
            }

            foreach (var key in new[] { "padding", "cell-padding" })
            {
                if (node.Attributes.TryGetValue(key, out var rawPadding) && !TryParsePadding(rawPadding, out _))
                {
                    Warn(
                        node.Line,
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid presentation value for '{key}' was ignored; fallback: the applicable default applies."
                    );

                    node.Attributes.Remove(key);
                }
            }

            if (node.Kind is "waterfall" or "timeline")
            {
                RegisterChart(node);
            }

            if (node.Id is not null && !ids.Add(node.Id))
            {
                Fatal(node.Line, $"Duplicate graphic ID '{node.Id}'.");
            }

            var hasPlacement = node.Attributes.ContainsKey("row")
                || node.Attributes.ContainsKey("column")
                || node.Attributes.ContainsKey("span")
                || node.Attributes.ContainsKey("row-span");

            if (parentKind is null && hasPlacement)
            {
                Fatal(node.Line, "The graphic root cannot carry child placement attributes.");
            }

            if (hasPlacement && parentKind != "grid")
            {
                Fatal(node.Line, "Grid placement attributes apply only to direct grid children.");
            }

            if (node.Attributes.ContainsKey("weight")
                && (
                    parentKind != "row"
                    || node.Attributes.ContainsKey("width")
                    || node.Kind == "icon"
                    || node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle"
                ))
            {
                Fatal(
                    node.Line,
                    "weight applies only to a direct row child without a fixed width or fixed-square size."
                );
            }

            if (node.Attributes.ContainsKey("grow")
                && (
                    parentKind is not ("stack" or "card")
                    || node.Kind != "spacer"
                    || node.Attributes.ContainsKey("height") && node.Attributes["height"] != "auto"
                ))
            {
                Fatal(node.Line, "grow applies only to a direct stack/card spacer without fixed height.");
            }

            if (node.Kind == "grid" && !node.Attributes.ContainsKey("columns"))
            {
                Fatal(node.Line, "Grid requires a columns track declaration.");
            }

            if (node.Kind == "icon" && !node.Attributes.ContainsKey("name"))
            {
                Fatal(node.Line, "Icon requires a name.");
            }

            if (node.Kind == "shape" && !node.Attributes.ContainsKey("kind"))
            {
                Fatal(node.Line, "Shape requires kind=circle, ellipse, diamond, or hexagon.");
            }

            if (node.Kind == "bar"
                && (
                    !node.Attributes.ContainsKey("max")
                    || node.Attributes.ContainsKey("value") == node.Attributes.ContainsKey("segments")
                ))
            {
                Fatal(node.Line, "Bar requires max and exactly one of value or segments.");
            }

            if (node.Attributes.TryGetValue("style", out var style))
            {
                if (!KnownStyle(style))
                {
                    Warn(
                        node.Line,
                        "YADG-GRAPHIC-WARN-002",
                        $"Unknown style '{style}' was ignored; fallback: the {node.Kind} defaults apply."
                    );
                }
                else if (!ApplyStyle(node, style, authored))
                {
                    Warn(
                        node.Line,
                        "YADG-GRAPHIC-WARN-002",
                        $"Style '{style}' does not apply to {node.Kind}; fallback: the {node.Kind} defaults apply."
                    );
                }
            }

            foreach (var (key, allowedValues) in new[]
            {
                ("font-role", new[] { "sans", "mono" }),
                ("font-weight", new[] { "normal", "bold" }),
                ("font-style", new[] { "normal", "italic" }),
                ("align", new[] { "start", "center", "end", "stretch" }),
                ("valign", new[] { "start", "center", "end", "stretch" }),
                ("text-align", new[] { "left", "center", "right" }),
            })
            {
                if (node.Attributes.TryGetValue(key, out var value)
                    && !allowedValues.Contains(value, StringComparer.Ordinal))
                {
                    Warn(
                        node.Line,
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid presentation value '{value}' for '{key}' was ignored; fallback: the applicable default applies."
                    );

                    node.Attributes.Remove(key);
                }
            }

            foreach (var key in new[] { "fill", "stroke", "color", "rule-color", "track-color" })
            {
                if (node.Attributes.TryGetValue(key, out var color)
                    && !ValidColor(
                        color,
                        key is "fill"
                            or "stroke"
                            or "track-color"
                    ))
                {
                    Warn(
                        node.Line,
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid presentation color for '{key}' was ignored; fallback: the applicable default applies."
                    );

                    node.Attributes.Remove(key);
                }
            }

            if (node.Kind == "shape"
                && node.Attributes.GetValueOrDefault("kind") is not (
                    "circle"
                    or "ellipse"
                    or "diamond"
                    or "hexagon"
                ))
            {
                Fatal(node.Line, "Shape kind must be circle, ellipse, diamond, or hexagon.");
            }

            foreach (var key in new[] { "row", "column", "span", "row-span" })
            {
                if (node.Attributes.TryGetValue(key, out var integer)
                    && !System.Text.RegularExpressions.Regex.IsMatch(
                        integer,
                        @"^[1-9]\d*$",
                        RegexOptions.CultureInvariant
                    ))
                {
                    Fatal(node.Line, $"Attribute '{key}' must be a positive integer.");
                }
            }

            if (node.Kind == "grid"
                && node.Attributes.TryGetValue("columns", out var columns)
                && !ValidTracks(columns, true))
            {
                Fatal(
                    node.Line,
                    "Grid columns must be an integer shorthand or a valid positive fixed/auto/fr track list."
                );
            }

            if (node.Kind == "grid"
                && node.Attributes.TryGetValue("rows", out var rows)
                && !ValidTracks(rows, false))
            {
                Fatal(node.Line, "Grid rows must be a valid positive fixed/auto/fr track list.");
            }

            if (node.Kind == "table"
                && node.Attributes.TryGetValue("columns", out var tableColumns)
                && !ValidTracks(tableColumns, false))
            {
                Fatal(node.Line, "Table columns must be a valid fixed/auto/fr track list.");
            }

            foreach (var child in node.Content.OfType<GraphicChild>())
            {
                ValidateTree(child.Node, ids, node.Kind, node.Attributes);
            }

            if (node.Kind == "grid")
            {
                var placed = node.Content.OfType<GraphicChild>().Select(
                    child => (child.Node, HasRow: child.Node.Attributes.ContainsKey("row"), HasColumn: child.Node.Attributes.ContainsKey(
                        "column"
                    ))
                ).ToArray();

                if (placed.Any(item => item.HasRow != item.HasColumn)
                    || placed.Any(item => item.HasRow) && placed.Any(item => !item.HasRow))
                {
                    Fatal(
                        node.Line,
                        "Grid children must use either complete explicit placement or fully implicit placement."
                    );
                }

                if (node.Attributes.TryGetValue("rows", out var rowTracks))
                {
                    var trackCount = rowTracks.Trim().Trim('"').Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

                    var placements = PlaceGridChildren(
                        node,
                        placed.Select(item => item.Node).ToArray(),
                        GridColumns(node.Attributes.GetValueOrDefault("columns", "1"))
                    );

                    if (placements.Any(item => item.Row + item.RowSpan > trackCount))
                    {
                        Fatal(node.Line, "Grid row placement exceeds the declared row track count.");
                    }

                    if (rowTracks.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(
                        token => token.EndsWith("fr", StringComparison.Ordinal)
                    )
                        && (!node.Attributes.TryGetValue("height", out var gridHeight) || gridHeight == "auto"))
                    {
                        Fatal(node.Line, "Fractional grid rows require a fixed grid height.");
                    }
                }
            }

            if (node.Kind == "table")
            {
                var blocks = node.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks).ToArray();

                if (blocks.Length == 0
                    || blocks.Any(block => block.Cells is null)
                    || blocks.Count(block => block.Header) != 1)
                {
                    Fatal(node.Line, "A table wrapper requires exactly one pipe table with a header.");
                }

                ValidateTableSelectors(node, blocks);
            }
        }

        private void ValidateDeclarations()
        {
            HashSet<string> ids = new(StringComparer.Ordinal);

            CollectIds(document.Root, ids);

            foreach (var declaration in document.Declarations)
            {
                if (!ids.Add(declaration.Id))
                {
                    Fatal(declaration.Line, $"Duplicate graphic identity '{declaration.Id}'.");
                }

                switch (declaration)
                {
                    case GraphicAnchor anchor:
                        ValidateAnchor(anchor);
                        break;
                    case GraphicWaypoint waypoint:
                        ValidatePoint(waypoint);
                        break;
                    case GraphicJunction junction:
                        ValidatePoint(junction);
                        ValidateMark(junction.Attributes, junction.Line);
                        break;
                    case GraphicConnection connection:
                        ValidateConnection(connection);
                        break;
                }
            }

            var alignGraph = document.Declarations.OfType<GraphicAnchor>()
                .Where(
                    anchor => anchor.Attributes.ContainsKey("align-to")
                )
                .ToDictionary(
                    anchor => $"{anchor.Element}.{anchor.Name}",
                    anchor => anchor.Attributes["align-to"],
                    StringComparer.Ordinal
                );

            foreach (var key in alignGraph.Keys)
            {
                HashSet<string> seen = new(StringComparer.Ordinal);
                var cursor = key;

                while (alignGraph.TryGetValue(cursor, out var next))
                {
                    if (!seen.Add(cursor))
                    {
                        Fatal(
                            document.Declarations.OfType<GraphicAnchor>().First(
                                anchor => $"{anchor.Element}.{anchor.Name}" == key
                            ).Line,
                            "Anchor align-to references cannot contain cycles."
                        );

                        break;
                    }

                    cursor = next;
                }
            }
        }

        private void ValidateAnchor(GraphicAnchor anchor)
        {
            if (!ContainsElementId(document.Root, anchor.Element))
            {
                Fatal(anchor.Line, $"Anchor refers to unknown element '{anchor.Element}'.");
            }

            if (anchor.Name is "top"
                or "right"
                or "bottom"
                or "left")
            {
                Fatal(
                    anchor.Line,
                    $"Named anchor '{anchor.Element}.{anchor.Name}' cannot shadow an implicit side anchor."
                );
            }

            foreach (var key in anchor.Attributes.Keys)
            {
                if (key is not (
                    "side"
                    or "offset"
                    or "align-to"
                    or "row"
                    or "column"
                    or "key-column"
                    or "key"
                    or "mark"
                    or "label"
                    or "style"
                ))
                {
                    Fatal(anchor.Line, $"Unknown anchor attribute '{key}'.");
                }
            }

            if (!anchor.Attributes.TryGetValue("side", out var side)
                || side is not (
                    "top"
                    or "right"
                    or "bottom"
                    or "left"
                ))
            {
                Fatal(anchor.Line, "Anchor requires side=top, right, bottom, or left.");
            }

            if (anchor.Attributes.ContainsKey("offset") && anchor.Attributes.ContainsKey("align-to"))
            {
                Fatal(anchor.Line, "Anchor offset and align-to are mutually exclusive.");
            }

            if (anchor.Attributes.TryGetValue("offset", out var offset))
            {
                var text = offset.EndsWith('%') ? offset[..^1] : string.Empty;

                if (!TryPositiveOrZeroNumber(text, out var percent) || percent > 100)
                {
                    Fatal(anchor.Line, "Anchor offset must be a percentage from 0% through 100%.");
                }
            }

            if (anchor.Attributes.TryGetValue("align-to", out var alignTo) && !IsElementAnchor(alignTo))
            {
                Fatal(anchor.Line, "Anchor align-to must reference an element anchor.");
            }

            var hasRow = anchor.Attributes.ContainsKey("row");
            var hasKeyColumn = anchor.Attributes.ContainsKey("key-column");
            var hasKey = anchor.Attributes.ContainsKey("key");

            if (hasKeyColumn != hasKey)
            {
                Fatal(anchor.Line, "Table key-column and key selectors must be supplied together.");
            }

            if ((hasRow || hasKey)
                && !IsTableElement(anchor.Element))
            {
                Fatal(anchor.Line, "Row and key selectors apply only to a table wrapper.");
            }

            if (hasRow && hasKey)
            {
                Fatal(anchor.Line, "A table anchor cannot select both a row and a key.");
            }

            if (anchor.Attributes.ContainsKey("column")
                && !hasRow
                && !hasKey)
            {
                Fatal(anchor.Line, "A table column selector requires a row or key selector.");
            }

            foreach (var key in new[] { "row", "column", "key-column" })
            {
                if (anchor.Attributes.TryGetValue(key, out var number)
                    && number != "header"
                    && !Regex.IsMatch(number, @"^[1-9]\d*$", RegexOptions.CultureInvariant))
                {
                    Fatal(anchor.Line, $"Anchor {key} must be a positive integer{(key == "row" ? " or header" : "")}.");
                }
            }

            ValidateMark(anchor.Attributes, anchor.Line);
            ValidateRole(anchor.Attributes, "anchor", anchor.Line);
        }

        private void ValidatePoint(GraphicDeclaration point)
        {
            foreach (var key in point.Attributes.Keys)
            {
                if (key is not (
                    "x"
                    or "y"
                    or "dx"
                    or "dy"
                )
                    && (point is GraphicWaypoint || key is not ("mark" or "style")))
                {
                    Fatal(point.Line, $"Unknown point attribute '{key}'.");
                }
            }

            foreach (var axis in new[] { "x", "y" })
            {
                if (!point.Attributes.TryGetValue(axis, out var references))
                {
                    Fatal(point.Line, $"Point requires {axis} anchor reference(s).");
                    continue;
                }

                var refs = references.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (refs.Length is < 1 or > 2 || refs.Any(reference => !IsElementAnchor(reference)))
                {
                    Fatal(point.Line, $"Point {axis} must reference one or two element anchors.");
                }
            }

            foreach (var offset in new[] { "dx", "dy" })
            {
                if (point.Attributes.TryGetValue(offset, out var value) && !TryFiniteSignedNumber(value, out _))
                {
                    Fatal(point.Line, $"Point {offset} must be a finite invariant decimal number.");
                }
            }

            if (point is GraphicJunction junction)
            {
                ValidateRole(junction.Attributes, "junction", junction.Line);
            }
        }

        private void ValidateConnection(GraphicConnection connection)
        {
            foreach (var key in connection.Attributes.Keys)
            {
                if (key is not (
                    "route"
                    or "via"
                    or "line"
                    or "start-marker"
                    or "end-marker"
                    or "label"
                    or "label-at"
                    or "label-side"
                    or "label-offset"
                    or "style"
                    or "stroke"
                    or "stroke-width"
                    or "color"
                    or "font-size"
                ))
                {
                    Fatal(connection.Line, $"Unknown connection attribute '{key}'.");
                }
            }

            if (!IsEndpoint(connection.Source) || !IsEndpoint(connection.Target))
            {
                Fatal(connection.Line, $"Connection '{connection.Id}' has an unknown endpoint.");
            }

            if (connection.Attributes.TryGetValue("route", out var route) && route is not ("orthogonal" or "straight"))
            {
                Fatal(connection.Line, "Connection route must be orthogonal or straight.");
            }

            if (connection.Attributes.TryGetValue("line", out var line)
                && line is not (
                    "solid"
                    or "dashed"
                    or "dotted"
                ))
            {
                Warn(
                    connection.Line,
                    "YADG-GRAPHIC-WARN-002",
                    $"Invalid connection line style '{line}' was ignored; fallback: solid."
                );

                connection.Attributes.Remove("line");
            }

            foreach (var key in new[] { "start-marker", "end-marker" })
            {
                if (connection.Attributes.TryGetValue(key, out var marker)
                    && marker is not (
                        "none"
                        or "arrow"
                        or "open-arrow"
                        or "diamond"
                        or "open-diamond"
                        or "circle"
                    ))
                {
                    Warn(
                        connection.Line,
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid marker '{marker}' for {key} was ignored; fallback: the default marker applies."
                    );

                    connection.Attributes.Remove(key);
                }
            }

            if (connection.Attributes.TryGetValue("label-side", out var labelSide)
                && labelSide is not ("left" or "right"))
            {
                Warn(connection.Line, "YADG-GRAPHIC-WARN-002", "Invalid label-side was ignored; fallback: left.");
                connection.Attributes.Remove("label-side");
            }

            if (connection.Attributes.TryGetValue("label-at", out var labelAt)
                && (!TryPositiveOrZeroNumber(labelAt.TrimEnd('%'), out var fraction) || fraction > 100))
            {
                Fatal(connection.Line, "Connection label-at must be a percentage from 0% through 100%.");
            }

            if (connection.Attributes.TryGetValue("label-offset", out var labelOffset)
                && (!TryPositiveOrZeroNumber(labelOffset, out var offset) || offset < 0))
            {
                Warn(
                    connection.Line,
                    "YADG-GRAPHIC-WARN-002",
                    "Invalid label-offset was ignored; fallback: the theme default applies."
                );

                connection.Attributes.Remove("label-offset");
            }

            if (connection.Attributes.TryGetValue("stroke-width", out var strokeWidth)
                && (!TryPositiveOrZeroNumber(strokeWidth, out var width) || width <= 0))
            {
                Warn(
                    connection.Line,
                    "YADG-GRAPHIC-WARN-002",
                    "Invalid connection stroke-width was ignored; fallback: the theme default applies."
                );

                connection.Attributes.Remove("stroke-width");
            }

            foreach (var key in new[] { "stroke", "color" })
            {
                if (connection.Attributes.TryGetValue(key, out var color) && !ValidColor(color, allowNone: false))
                {
                    Warn(
                        connection.Line,
                        "YADG-GRAPHIC-WARN-002",
                        $"Invalid connection {key} was ignored; fallback: the theme default applies."
                    );

                    connection.Attributes.Remove(key);
                }
            }

            if (connection.Attributes.TryGetValue("font-size", out var fontSize)
                && (!TryPositiveOrZeroNumber(fontSize, out var parsedSize) || parsedSize <= 0))
            {
                Warn(
                    connection.Line,
                    "YADG-GRAPHIC-WARN-002",
                    "Invalid connection font-size was ignored; fallback: the theme default applies."
                );

                connection.Attributes.Remove("font-size");
            }

            ValidateRole(connection.Attributes, "connection", connection.Line);

            if (connection.Attributes.TryGetValue("via", out var via))
            {
                foreach (var waypointId in via.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!document.Declarations.OfType<GraphicWaypoint>().Any(waypoint => waypoint.Id == waypointId))
                    {
                        Fatal(
                            connection.Line,
                            $"Connection '{connection.Id}' references unknown waypoint '{waypointId}'."
                        );
                    }
                }
            }
        }

        private void ValidateRole(
            Dictionary<string, string> attributes,
            string target,
            int line
        )
        {
            if (!attributes.TryGetValue("style", out var role) || role == "default")
            {
                return;
            }

            var builtIn = role switch
            {
                "accent"
                    or "positive"
                    or "updated"
                    or "negative"
                    or "error"
                    or "muted" => target is "anchor"
                        or "junction"
                        or "connection",
                _ => false,
            };

            if (builtIn
                || theme.Styles.TryGetValue(role, out var targets) && targets.ContainsKey(target))
            {
                return;
            }

            Warn(
                line,
                "YADG-GRAPHIC-WARN-002",
                $"Style '{role}' is unknown or inapplicable to {target}; fallback: the default style applies."
            );

            attributes.Remove("style");
        }

        private void ValidateMark(IReadOnlyDictionary<string, string> attributes, int line)
        {
            if (attributes.TryGetValue("mark", out var mark) && mark is not ("none" or "dot"))
            {
                Warn(
                    line,
                    "YADG-GRAPHIC-WARN-002",
                    $"Invalid mark '{mark}' was ignored; fallback: the default mark applies."
                );

                if (attributes is Dictionary<string, string> mutable)
                {
                    mutable.Remove("mark");
                }
            }
        }

        private void ValidateTableSelectors(GraphicNode node, IReadOnlyList<TextBlock> blocks)
        {
            var dataRows = blocks.Where(block => !block.Header).ToArray();

            if (node.Attributes.TryGetValue("row-styles", out var rowStyles))
            {
                HashSet<int> seen = new();

                foreach (var token in rowStyles.Split(','))
                {
                    var match = Regex.Match(
                        token,
                        @"^\s*([1-9]\d*)\s*:\s*([a-z][a-z0-9-]*)\s*$",
                        RegexOptions.CultureInvariant
                    );

                    if (!match.Success)
                    {
                        Fatal(
                            node.Line,
                            "row-styles must be a nonempty comma-separated list of data-row:style selectors."
                        );

                        continue;
                    }

                    var row = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);

                    if (!seen.Add(row))
                    {
                        Fatal(node.Line, $"Duplicate row style selector for data row {row}.");
                    }

                    if (row > dataRows.Length)
                    {
                        Warn(
                            node.Line,
                            "YADG-GRAPHIC-WARN-002",
                            $"row-styles selector for row {row} is outside the table and was skipped."
                        );
                    }

                    if (!KnownStyle(match.Groups[2].Value))
                    {
                        Warn(
                            node.Line,
                            "YADG-GRAPHIC-WARN-002",
                            $"Unknown row style '{match.Groups[2].Value}' was ignored."
                        );
                    }
                }
            }

            if (node.Attributes.TryGetValue("cell-styles", out var cellStyles))
            {
                HashSet<(int Row, int Column)> seen = new();

                foreach (var token in cellStyles.Split(','))
                {
                    var match = Regex.Match(
                        token,
                        @"^\s*([1-9]\d*)\.([1-9]\d*)\s*:\s*([a-z][a-z0-9-]*)\s*$",
                        RegexOptions.CultureInvariant
                    );

                    if (!match.Success)
                    {
                        Fatal(
                            node.Line,
                            "cell-styles must be a nonempty comma-separated list of data-row.column:style selectors."
                        );

                        continue;
                    }

                    var row = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                    var column = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);

                    if (!seen.Add((row, column)))
                    {
                        Fatal(node.Line, $"Duplicate cell style selector for data row {row}, column {column}.");
                    }

                    if (row > dataRows.Length || column > (dataRows.ElementAtOrDefault(row - 1)?.Cells?.Count ?? 0))
                    {
                        Warn(
                            node.Line,
                            "YADG-GRAPHIC-WARN-002",
                            $"cell-styles selector for {row}.{column} is outside the table and was skipped."
                        );
                    }

                    if (!KnownStyle(match.Groups[3].Value))
                    {
                        Warn(
                            node.Line,
                            "YADG-GRAPHIC-WARN-002",
                            $"Unknown cell style '{match.Groups[3].Value}' was ignored."
                        );
                    }
                }
            }
        }

        private Dictionary<string, string> TableStylePatch(
            GraphicNode table,
            string target,
            int? dataRow = null,
            int? column = null
        )
        {
            Dictionary<string, string> result = new(StringComparer.Ordinal);

            if (target == "tableHeader")
            {
                result["fill"] = "$header";
                result["font-weight"] = "bold";
            }

            if (theme.Defaults.TryGetValue(target, out var defaults))
            {
                foreach (var item in defaults)
                {
                    result[item.Key] = item.Value;
                }
            }

            var wrapperStyle = table.Attributes.GetValueOrDefault("style");

            ApplyStyleRole(wrapperStyle, target, result);

            if (target == "tableRow" && dataRow.HasValue)
            {
                ApplySelectorRole(
                    table.Attributes.GetValueOrDefault("row-styles"),
                    dataRow.Value.ToString(CultureInfo.InvariantCulture),
                    target,
                    result
                );
            }

            if (target == "tableCell" && dataRow.HasValue)
            {
                ApplySelectorRole(
                    table.Attributes.GetValueOrDefault("row-styles"),
                    dataRow.Value.ToString(CultureInfo.InvariantCulture),
                    "tableRow",
                    result
                );

                if (column.HasValue)
                {
                    ApplySelectorRole(
                        table.Attributes.GetValueOrDefault("cell-styles"),
                        $"{dataRow.Value}.{column.Value}",
                        target,
                        result
                    );
                }
            }

            return result;
        }

        private void ApplySelectorRole(
            string? selectors,
            string selector,
            string target,
            Dictionary<string, string> result
        )
        {
            if (string.IsNullOrWhiteSpace(selectors))
            {
                return;
            }

            foreach (var token in selectors.Split(','))
            {
                var separator = token.IndexOf(':');

                if (separator <= 0 || !token[..separator].Trim().Equals(selector, StringComparison.Ordinal))
                {
                    continue;
                }

                ApplyStyleRole(token[(separator + 1)..].Trim(), target, result);
            }
        }

        private void ApplyStyleRole(
            string? role,
            string target,
            Dictionary<string, string> result
        )
        {
            if (string.IsNullOrWhiteSpace(role) || role == "default")
            {
                return;
            }

            if (theme.Styles.TryGetValue(role, out var custom) && custom.TryGetValue(target, out var patch))
            {
                foreach (var item in patch)
                {
                    result[item.Key] = item.Value;
                }

                return;
            }

            var color = role switch
            {
                "accent" => "accent",
                "positive" => "positive",
                "updated" => "updated",
                "negative" or "error" => "negative",
                "muted" => "muted",
                _ => null
            };

            if (target == "tableRow" && role == "summary")
            {
                result["fill"] = "$header";
                result["font-weight"] = "bold";
            }
            else if (target == "tableCell" && role == "summary")
            {
                result["font-weight"] = "bold";
            }
            else if (target == "card" && role == "summary")
            {
                result["fill"] = "$header";
                result["font-weight"] = "bold";
            }
            else if (target == "bar" && role == "summary")
            {
                result["fill"] = "$connector";
            }
            else if (target == "tableHeader" && role == "properties")
            {
                result["fill"] = "none";
                result["color"] = "$muted";
            }
            else if (color is not null && target == "tableRow")
            {
                result["fill"] = "$" + color + "Surface";
            }
            else if (color is not null && target == "tableCell")
            {
                result["color"] = "$" + color;
                result["font-weight"] = "bold";
            }
            else if (target == "connection" && role == "muted")
            {
                result["stroke"] = "$border";
                result["color"] = "$muted";
            }
            else if (color is not null && target == "connection")
            {
                result["stroke"] = "$" + color;
                result["color"] = "$" + color;
                result["stroke-width"] = "2";
            }
            else if (color is not null && target == "anchor")
            {
                result["fill"] = "$" + color;
                result["color"] = "$" + color;
            }
            else if (color is not null && target == "junction")
            {
                result["fill"] = "$" + color;
            }
            else if (role == "muted" && target == "tableCell")
            {
                result["color"] = "$muted";
            }
        }

        private bool IsEndpoint(string endpoint)
        {
            if (document.Declarations.OfType<GraphicJunction>().Any(junction => junction.Id == endpoint))
            {
                return true;
            }

            return IsElementAnchor(endpoint);
        }

        private bool IsElementAnchor(string endpoint)
        {
            var parts = endpoint.Split('.', 2);

            if (parts.Length != 2 || !ContainsElementId(document.Root, parts[0]))
            {
                return false;
            }

            return parts[1] is "top"
                or "right"
                or "bottom"
                or "left"
                || document.Declarations.OfType<GraphicAnchor>().Any(
                    anchor => anchor.Element == parts[0] && anchor.Name == parts[1]
                );
        }

        private bool IsTableElement(string id) => FindNode(document.Root, id)?.Kind == "table";

        private static GraphicNode? FindNode(GraphicNode node, string id) =>
            node.Id == id
                ? node
                : node.Content.OfType<GraphicChild>().Select(child => FindNode(child.Node, id)).FirstOrDefault(
                    candidate => candidate is not null
                );

        private static bool TryPositiveOrZeroNumber(string raw, out double value)
        {
            value = 0;

            return Regex.IsMatch(raw, @"^\d+(?:\.\d+)?$", RegexOptions.CultureInvariant)
                && double.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
                && double.IsFinite(value);
        }

        private static bool TryFiniteSignedNumber(string raw, out double value)
        {
            value = 0;

            return Regex.IsMatch(raw, @"^-?\d+(?:\.\d+)?$", RegexOptions.CultureInvariant)
                && double.TryParse(
                    raw,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out value
                )
                && double.IsFinite(value);
        }

        private static void CollectIds(GraphicNode node, HashSet<string> ids)
        {
            if (node.Id is not null && !ids.Add(node.Id))
            {
                return;
            }

            foreach (var child in node.Content.OfType<GraphicChild>())
            {
                CollectIds(child.Node, ids);
            }
        }

        private static bool ContainsElementId(GraphicNode node, string id) =>
            node.Id == id || node.Content.OfType<GraphicChild>().Any(child => ContainsElementId(child.Node, id));

        private bool KnownStyle(string style) =>
            style is "default"
                or "accent"
                or "positive"
                or "updated"
                or "negative"
                or "error"
                or "muted"
                or "summary"
                or "metric"
                or "source"
                or "properties"
                or "table"
                or "table-compact"
                or "caption"
                || theme.Styles.ContainsKey(style);

        private bool ValidColor(string value, bool allowNone)
        {
            if (allowNone && value == "none")
            {
                return true;
            }

            if (System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant))
            {
                return true;
            }

            return value.StartsWith('$') && theme.Palette.ContainsKey(value[1..]);
        }

        private static bool ValidTracks(string raw, bool integerShorthand)
        {
            raw = raw.Trim().Trim('"');

            if (integerShorthand && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            {
                return count is > 0 and <= 64;
            }

            var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            return parts.Length is > 0 and <= 64
                && parts.All(
                    part => part == "auto"
                        || double.TryParse(
                            part.EndsWith("fr", StringComparison.Ordinal) ? part[..^2] : part,
                            NumberStyles.AllowDecimalPoint,
                            CultureInfo.InvariantCulture,
                            out var value
                        )
                            && double.IsFinite(value)
                            && value > 0
                );
        }

        private static bool TryPositiveNumber(string raw, out double value)
        {
            value = 0;

            return Regex.IsMatch(raw, @"^\d+(?:\.\d+)?$", RegexOptions.CultureInvariant)
                && double.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
                && double.IsFinite(value)
                && value > 0;
        }

        private void ApplyDefaults(GraphicNode node, HashSet<string> authored)
        {
            if (ReferenceEquals(node, document.Root) && theme.Defaults.TryGetValue("*", out var typography))
            {
                foreach (var (key, value) in typography)
                {
                    if (!authored.Contains(key))
                    {
                        node.Attributes[key] = value;
                    }
                }
            }

            if (theme.Defaults.TryGetValue(node.Kind, out var defaults))
            {
                foreach (var (key, value) in defaults)
                {
                    if (!authored.Contains(key))
                    {
                        node.Attributes[key] = value;
                    }
                }
            }
        }

        private bool ApplyStyle(
            GraphicNode node,
            string style,
            HashSet<string> authored
        )
        {
            if (style == "default")
            {
                return true;
            }

            if (theme.Styles.TryGetValue(style, out var custom))
            {
                var customApplies = custom.ContainsKey(node.Kind)
                    || node.Kind == "table"
                        && custom.Keys.Any(
                            key => key is "tableHeader"
                                or "tableCell"
                                or "tableRow"
                        );

                if (!customApplies)
                {
                    return false;
                }

                if (custom.TryGetValue(node.Kind, out var patch))
                {
                    foreach (var (key, value) in patch)
                    {
                        if (!authored.Contains(key))
                        {
                            node.Attributes[key] = value;
                        }
                    }
                }

                return true;
            }

            var applies = style switch
            {
                "metric" or "caption" => node.Kind == "text",
                "properties"
                    or "table"
                    or "table-compact" => node.Kind == "table",
                "summary" => node.Kind is "card"
                    or "table"
                    or "bar",
                "source" => node.Kind is "card" or "text",
                "muted" => node.Kind is "text"
                    or "card"
                    or "table"
                    or "icon"
                    or "bar",
                "accent"
                    or "positive"
                    or "updated"
                    or "negative"
                    or "error" => node.Kind is "text"
                        or "card"
                        or "shape"
                        or "table"
                        or "bar"
                        or "icon",
                _ => false,
            };

            if (!applies)
            {
                return false;
            }

            var (surface, foreground) = style switch
            {
                "accent" => ("accentSurface", "accent"),
                "positive" => ("positiveSurface", "positive"),
                "updated" => ("updatedSurface", "updated"),
                "negative" or "error" => ("negativeSurface", "negative"),
                "muted" => ("subtle", "muted"),
                "metric" => ("accentSurface", "accent"),
                "properties" or "table-compact" => ("surface", "text"),
                _ => ("surface", "text"),
            };

            void Set(string key, string value)
            {
                if (!authored.Contains(key))
                {
                    node.Attributes[key] = value;
                }
            }

            if (node.Kind is "card" or "shape")
            {
                Set("fill", "$" + surface);
            }

            if (node.Kind is "card" or "shape")
            {
                Set("stroke", "$border");
            }

            if (style == "summary" && node.Kind == "card")
            {
                Set("fill", "$header");
                Set("font-weight", "bold");
            }

            if (node.Kind == "table" && style == "properties")
            {
                Set("fill", "none");
                Set("stroke", "none");
                Set("rule-color", "$rule");
            }

            if (node.Kind == "bar")
            {
                Set("fill", style == "summary" ? "$connector" : "$" + foreground);
            }

            if (node.Kind == "icon")
            {
                Set("color", "$" + foreground);
            }

            Set("color", "$" + foreground);

            if (style == "metric")
            {
                Set("font-weight", "bold");
                Set("font-size", F(theme.FontSize * 1.65));
            }

            return true;
        }

        private double IntrinsicMinimumWidth(GraphicNode node)
        {
            var (_, paddingRight, _, paddingLeft) = Padding(
                node.Attributes,
                "padding",
                node.Kind == "card"
                    ? 16
                    : node.Kind == "shape"
                        ? 8
                        : 0
            );

            var horizontalInset = paddingRight + paddingLeft + 2 * Number(
                node.Attributes,
                "stroke-width",
                node.Kind is "card"
                    or "table"
                    or "shape"
                    ? 1
                    : 0
            );

            var textWidth = node.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks).SelectMany(
                block => LongestWordWidth(
                    block.Runs,
                    Number(node.Attributes, "font-size", theme.FontSize),
                    node.Attributes.GetValueOrDefault("font-role", "sans"),
                    node.Attributes.GetValueOrDefault("font-weight", "normal"),
                    node.Attributes.GetValueOrDefault("font-style", "normal")
                )
            ).DefaultIfEmpty(
                0
            ).Max();

            var childWidths = node.Content.OfType<GraphicChild>().Select(child => IntrinsicMinimumWidth(child.Node)).ToArray();

            var gap = Number(
                node.Attributes,
                "gap",
                node.Kind switch
                {
                    "row" => 16,
                    "grid" => 24,
                    "card" => 10,
                    _ => 0
                }
            );

            var content = node.Kind switch
            {
                "row" => RowMinimumWidth(
                    node,
                    node.Content.OfType<GraphicChild>().Select(child => child.Node).ToArray(),
                    gap
                ),
                "table" => Math.Max(TableMinimumWidth(node), childWidths.DefaultIfEmpty(0).Max()),
                "waterfall" or "timeline" => ChartMinimumWidth(node),
                "stack"
                    or "card"
                    or "text" => Math.Max(textWidth, childWidths.DefaultIfEmpty(0).Max()),
                "grid" => GridMinimumTrackWidth(
                    node,
                    node.Content.OfType<GraphicChild>().Select(child => child.Node).ToArray(),
                    Number(node.Attributes, "column-gap", gap)
                ),
                "icon" => Number(node.Attributes, "size", 24),
                "shape" when node.Attributes.GetValueOrDefault("kind") == "circle" => Number(
                    node.Attributes,
                    "size",
                    48
                ),
                "shape" => Math.Max(
                    Number(node.Attributes, "width", 48),
                    Number(node.Attributes, "stroke-width", 1) + 1
                ),
                "bar" => 48,
                _ => 0,
            };

            var minimum = Math.Max(content + horizontalInset, node.Kind == "icon" ? content : 0);
            var requested = Number(node.Attributes, "width", 0);

            if (node.Kind == "icon")
            {
                requested = Number(node.Attributes, "size", 24);
            }

            if (node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle")
            {
                requested = Number(node.Attributes, "size", 48);
            }

            var authoredMinimum = Number(node.Attributes, "min-width", 0);

            minimum = Math.Max(minimum, authoredMinimum);

            if (requested > 0 && requested < minimum)
            {
                Warn(
                    node.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"Requested width {requested} was expanded to {minimum} to preserve content and minimum size."
                );
            }

            var effective = Math.Max(minimum, requested);
            var authoredMaximum = Number(node.Attributes, "max-width", double.PositiveInfinity);

            if (authoredMaximum < effective)
            {
                Warn(
                    node.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"Maximum width {authoredMaximum} was relaxed to {effective} to preserve content."
                );
            }

            return Math.Max(effective, authoredMaximum < minimum ? minimum : Math.Min(effective, authoredMaximum));
        }

        private double IntrinsicPreferredWidth(GraphicNode node)
        {
            var (_, paddingRight, _, paddingLeft) = Padding(
                node.Attributes,
                "padding",
                node.Kind == "card"
                    ? 16
                    : node.Kind == "shape"
                        ? 8
                        : 0
            );

            var stroke = Number(
                node.Attributes,
                "stroke-width",
                node.Kind is "card"
                    or "table"
                    or "shape"
                    ? 1
                    : 0
            );

            var textWidth = node.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks)
                .SelectMany(
                    block => block.Cells is null ? [block.Runs] : block.Cells
                )
                .Select(
                    runs => runs.Sum(
                        run => run.IconName is null
                            ? MeasureRun(run, Number(node.Attributes, "font-size", theme.FontSize))
                            : run.IconSize > 0
                                ? run.IconSize
                                : Number(node.Attributes, "font-size", theme.FontSize)
                    )
                )
                .DefaultIfEmpty(
                    0
                ).Max();

            var children = node.Content.OfType<GraphicChild>().Select(child => child.Node).ToArray();

            var gap = Number(
                node.Attributes,
                "gap",
                node.Kind switch
                {
                    "row" => 16,
                    "grid" => 24,
                    "card" => 10,
                    _ => 0
                }
            );

            var content = node.Kind switch
            {
                "row" => RowPreferredWidth(node, children, gap),
                "grid" => GridPreferredTrackWidth(node, children, Number(node.Attributes, "column-gap", gap)),
                "table" => TablePreferredWidth(node),
                "waterfall" or "timeline" => ChartPreferredWidth(node),
                "stack" or "card" => Math.Max(
                    textWidth,
                    children.Select(IntrinsicPreferredWidth).DefaultIfEmpty(0).Max()
                ),
                _ => textWidth,
            };

            var square = node.Kind == "icon"
                || node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle";

            var requested = Number(
                node.Attributes,
                "width",
                square
                    ? Number(
                        node.Attributes,
                        "size",
                        node.Kind == "icon"
                            ? 24
                            : 48
                    )
                    : 0
            );

            var preferred = Math.Max(
                content + paddingLeft + paddingRight + 2 * stroke,
                Math.Max(IntrinsicMinimumWidth(node), requested)
            );

            var maximum = Number(node.Attributes, "max-width", double.PositiveInfinity);

            return Math.Max(IntrinsicMinimumWidth(node), Math.Min(preferred, maximum));
        }

        private double RowMinimumWidth(
            GraphicNode row,
            GraphicNode[] children,
            double gap
        )
=> RowTrackWidths(children, 0, gap).Sum() + gap * Math.Max(0, children.Length - 1);

        private double RowPreferredWidth(
            GraphicNode row,
            GraphicNode[] children,
            double gap
        )
        {
            var widths = children.Select(
                child => Math.Max(IntrinsicPreferredWidth(child), Number(child.Attributes, "width", 0))
            ).ToArray();

            return widths.Sum() + gap * Math.Max(0, children.Length - 1);
        }

        private double TableMinimumWidth(GraphicNode table)
        {
            var blocks = table.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks).Where(
                block => block.Cells is not null
            ).ToArray();

            if (blocks.Length == 0)
            {
                return 0;
            }

            var columns = blocks[0].Cells!.Count;
            var rule = Number(table.Attributes, "rule-width", 1);

            return TableColumnWidths(table, blocks, 0, rule, preferred: false).Sum() + Math.Max(0, columns - 1) * rule;
        }

        private double TablePreferredWidth(GraphicNode table)
        {
            var blocks = table.Content.OfType<GraphicMarkdown>().SelectMany(ParseBlocks).Where(
                block => block.Cells is not null
            ).ToArray();

            if (blocks.Length == 0)
            {
                return 0;
            }

            var columns = blocks[0].Cells!.Count;
            var rule = Number(table.Attributes, "rule-width", 1);

            return TableColumnWidths(table, blocks, 0, rule, preferred: true).Sum() + Math.Max(0, columns - 1) * rule;
        }

        private double[] TableColumnWidths(
            GraphicNode table,
            IReadOnlyList<TextBlock> rows,
            double available,
            double rule,
            bool preferred
        )
        {
            var columns = rows.FirstOrDefault(row => row.Header)?.Cells?.Count ?? rows.FirstOrDefault()?.Cells?.Count ?? 0;

            if (columns == 0)
            {
                return [];
            }

            var tokens = table.Attributes.TryGetValue("columns", out var rawColumns)
                ? rawColumns.Trim().Trim('"').Split(' ', StringSplitOptions.RemoveEmptyEntries)
                : Enumerable.Repeat("1fr", columns).ToArray();

            if (tokens.Length != columns)
            {
                Fatal(table.Line, $"Table declares {tokens.Length} column tracks for {columns} Markdown columns.");
                tokens = Enumerable.Repeat("1fr", columns).ToArray();
            }

            var (_, cellRight, _, cellLeft) = CellPadding(table.Attributes, table.Kind == "table" ? 6 : 8, 8);

            double[] widths = new double[columns];
            double[] fr = new double[columns];
            double[] requiredFr = new double[columns];

            for (var column = 0; column < columns; column++)
            {
                var token = tokens[column];
                var cellRuns = rows.Select(row => row.Cells![column]).ToArray();

                var minimum = cellRuns.Select(
                    runs => LongestWordWidth(
                        runs,
                        Number(table.Attributes, "font-size", 14),
                        table.Attributes.GetValueOrDefault("font-role", "sans"),
                        table.Attributes.GetValueOrDefault("font-weight", "normal"),
                        table.Attributes.GetValueOrDefault("font-style", "normal")
                    ).DefaultIfEmpty(
                        0
                    ).Max()
                ).DefaultIfEmpty(
                    0
                ).Max() + cellLeft + cellRight;

                var natural = cellRuns.Select(
                    runs => runs.Sum(
                        run => run.IconName is null
                            ? MeasureRun(run, Number(table.Attributes, "font-size", 14))
                            : Number(table.Attributes, "font-size", 14)
                    ) + cellLeft + cellRight
                ).DefaultIfEmpty(
                    0
                ).Max();

                if (token == "auto")
                {
                    widths[column] = preferred ? natural : minimum;
                }
                else if (token.EndsWith("fr", StringComparison.Ordinal)
                    && double.TryParse(
                        token[..^2],
                        NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out var weight
                    ))
                {
                    fr[column] = weight;
                    requiredFr[column] = preferred ? natural : minimum;
                }
                else if (double.TryParse(
                    token,
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var fixedWidth
                ))
                {
                    widths[column] = Math.Max(fixedWidth, minimum);
                }
                else
                {
                    Fatal(table.Line, $"Invalid table track '{token}'.");
                    widths[column] = minimum;
                }
            }

            var totalFr = fr.Sum();

            if (totalFr > 0)
            {
                var requiredTotal = Enumerable.Range(0, columns).Select(
                    column => fr[column] > 0 ? requiredFr[column] / fr[column] * totalFr : 0
                ).DefaultIfEmpty(
                    0
                ).Max();

                for (var column = 0; column < columns; column++)
                {
                    if (fr[column] > 0)
                    {
                        widths[column] = requiredTotal * fr[column] / totalFr;
                    }
                }

                var free = Math.Max(0, available - widths.Sum() - Math.Max(0, columns - 1) * rule);

                for (var column = 0; column < columns; column++)
                {
                    if (fr[column] > 0)
                    {
                        widths[column] += free * fr[column] / totalFr;
                    }
                }
            }

            return widths;
        }

        private double[] RowTrackWidths(
            GraphicNode[] children,
            double available,
            double gap
        )
        {
            double[] widths = new double[children.Length];
            double[] weights = new double[children.Length];

            for (var index = 0; index < children.Length; index++)
            {
                var child = children[index];

                var fixedSquare = child.Kind == "icon"
                    || child.Kind == "shape" && child.Attributes.GetValueOrDefault("kind") == "circle";

                var fixedWidth = Number(
                    child.Attributes,
                    "width",
                    fixedSquare
                        ? Number(
                            child.Attributes,
                            "size",
                            child.Kind == "icon"
                                ? 24
                                : 48
                        )
                        : 0
                );

                var minimum = IntrinsicMinimumWidth(child);

                if (fixedWidth > 0 || fixedSquare)
                {
                    widths[index] = Math.Max(minimum, fixedWidth);

                    if (fixedWidth > 0 && fixedWidth < minimum)
                    {
                        Warn(
                            child.Line,
                            "YADG-GRAPHIC-WARN-001",
                            $"Requested row width {fixedWidth} was expanded to {minimum} to preserve content."
                        );
                    }
                }
                else
                {
                    weights[index] = Number(child.Attributes, "weight", 1);
                }
            }

            var minimumFr = children.Select(
                (child, index) => weights[index] > 0 ? Math.Max(0, IntrinsicMinimumWidth(child)) : 0
            ).ToArray();

            var baseTotal = widths.Sum() + minimumFr.Sum() + gap * Math.Max(0, children.Length - 1);
            var spare = Math.Max(0, available - baseTotal);
            var remainingWeight = weights.Sum();

            for (var index = 0; index < children.Length; index++)
            {
                if (weights[index] <= 0)
                {
                    continue;
                }

                var allocated = minimumFr[index] + (remainingWeight > 0 ? spare * weights[index] / remainingWeight : 0);
                var maximum = Number(children[index].Attributes, "max-width", double.PositiveInfinity);

                widths[index] = Math.Max(minimumFr[index], Math.Min(allocated, maximum));
            }

            return widths;
        }

        private IEnumerable<double> LongestWordWidth(
            IReadOnlyList<TextRun> runs,
            double size,
            string fontRole,
            string fontWeight,
            string fontStyle
        )
        {
            List<double> output = new();
            StringBuilder word = new();

            void Flush()
            {
                if (word.Length > 0)
                {
                    output.Add(MeasureRun(new TextRun(word.ToString()), size, fontRole, fontWeight, fontStyle));
                }

                word.Clear();
            }

            foreach (var run in runs)
            {
                if (run.IconName is not null)
                {
                    Flush();
                    output.Add(run.IconSize > 0 ? run.IconSize : size);
                    continue;
                }

                if (run.Code)
                {
                    Flush();
                    output.Add(MeasureRun(run, size, fontRole, fontWeight, fontStyle));
                    continue;
                }

                foreach (var character in run.Text)
                {
                    if (character is ' '
                        or '\t'
                        or '\r'
                        or '\n')
                    {
                        Flush();
                    }
                    else
                    {
                        word.Append(character);
                    }
                }
            }

            Flush();
            return output;
        }

        private static HashSet<string> Allowed(string kind)
        {
            string[] common = [
                "#id",
                "row",
                "column",
                "span",
                "row-span",
                "weight",
                "align",
                "valign",
                "width",
                "height",
                "min-width",
                "max-width",
                "min-height",
                "max-height",
                "fill",
                "stroke",
                "stroke-width",
                "padding",
                "font-role",
                "font-size",
                "font-weight",
                "font-style",
                "color",
                "style"
            ];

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
                "waterfall" => new[] { "unit" },
                _ => Array.Empty<string>(),
            };

            return new(common.Concat(extra), StringComparer.Ordinal);
        }

        private Box Arrange(
            GraphicNode node,
            double x,
            double y,
            double slotWidth,
            double? allocatedHeight = null
        )
        {
            OperationCancellation.Checkpoint("graphics-layout");

            var (paddingTop, paddingRight, paddingBottom, paddingLeft) = Padding(
                node.Attributes,
                "padding",
                node.Kind == "card"
                    ? 16
                    : node.Kind == "shape"
                        ? 8
                        : 0
            );

            var strokeWidth = Number(
                node.Attributes,
                "stroke-width",
                node.Kind is "card"
                    or "table"
                    or "shape"
                    ? 1
                    : 0
            );

            if (node.Attributes.GetValueOrDefault("stroke") == "none")
            {
                strokeWidth = 0;
            }

            var gap = Number(
                node.Attributes,
                "gap",
                node.Kind switch
                {
                    "card" => 10,
                    "row" => 16,
                    "grid" => 24,
                    _ => 10
                }
            );

            var requestedWidth = ReferenceEquals(node, document.Root) ? 0 : Number(node.Attributes, "width", 0);

            var fixedSquare = node.Kind == "icon"
                || node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle";

            if (node.Kind == "icon")
            {
                requestedWidth = Number(node.Attributes, "size", 24);
            }

            if (node.Kind == "shape" && node.Attributes.GetValueOrDefault("kind") == "circle")
            {
                requestedWidth = Number(node.Attributes, "size", 48);
            }

            var shapeFloor = node.Kind == "shape" ? strokeWidth + 1 : 0;
            var minimumWidth = Math.Max(IntrinsicMinimumWidth(node), shapeFloor);
            var wantedWidth = requestedWidth > 0 ? requestedWidth : slotWidth;
            var maximumWidth = Number(node.Attributes, "max-width", double.PositiveInfinity);

            if (maximumWidth < minimumWidth)
            {
                Warn(
                    node.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"Maximum width {maximumWidth} was relaxed to {minimumWidth} to preserve content."
                );

                maximumWidth = minimumWidth;
            }

            var effectiveWidth = Math.Max(minimumWidth, Math.Min(wantedWidth, maximumWidth));

            effectiveWidth = Math.Max(effectiveWidth, shapeFloor);

            if (node.Kind == "bar")
            {
                effectiveWidth = Math.Max(effectiveWidth, 48);
            }

            if (fixedSquare)
            {
                effectiveWidth = Math.Max(effectiveWidth, shapeFloor);
            }

            if (node.Kind == "shape"
                && requestedWidth > 0
                && requestedWidth < shapeFloor)
            {
                Warn(
                    node.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"Shape width {requestedWidth} was expanded to {shapeFloor} to contain its stroke."
                );
            }

            if (effectiveWidth < slotWidth)
            {
                var alignment = node.Attributes.GetValueOrDefault("align", fixedSquare ? "center" : "stretch");

                if (alignment == "center")
                {
                    x += (slotWidth - effectiveWidth) / 2;
                }
                else if (alignment == "end")
                {
                    x += slotWidth - effectiveWidth;
                }
            }

            var width = effectiveWidth;
            var innerX = x + paddingLeft + strokeWidth;
            var innerY = y + paddingTop + strokeWidth;
            var innerWidth = Math.Max(0, width - paddingLeft - paddingRight - 2 * strokeWidth);
            List<(GraphicNode? Child, List<TextBlock> Blocks)> orderedContent = new();

            foreach (var item in node.Content)
            {
                if (item is GraphicChild child)
                {
                    orderedContent.Add((child.Node, []));
                }
                else if (item is GraphicMarkdown sourceBlock && node.Kind is not ("waterfall" or "timeline"))
                {
                    // Chart bodies are data tables consumed by RegisterChart, never ordinary Markdown content.
                    orderedContent.Add((null, ParseBlocks(sourceBlock)));
                }
            }

            var markdown = orderedContent.SelectMany(item => item.Blocks).ToList();

            if (node.Kind == "card" && node.Attributes.TryGetValue("icon", out var headingIcon))
            {
                var headingItem = orderedContent.FindIndex(
                    item => item.Child is null && item.Blocks.Any(block => block.Level > 0)
                );

                if (headingItem >= 0)
                {
                    var blocks = orderedContent[headingItem].Blocks;
                    var headingIndex = blocks.FindIndex(block => block.Level > 0);
                    var heading = blocks[headingIndex];

                    blocks[headingIndex] = heading with
                    {
                        Runs = new[] { new TextRun(string.Empty, IconName: headingIcon), new TextRun(" ") }.Concat(
                            heading.Runs
                        ).ToArray()
                    };

                    markdown = orderedContent.SelectMany(item => item.Blocks).ToList();
                }
                else
                {
                    Warn(
                        node.Line,
                        "YADG-GRAPHIC-WARN-001",
                        "Card icon has no direct heading; fallback: render it as a standalone icon."
                    );

                    orderedContent.Insert(
                        0,
                        (null, [new(0, [new TextRun(string.Empty, IconName: headingIcon, IconSize: 24)])])
                    );

                    markdown = orderedContent.SelectMany(item => item.Blocks).ToList();
                }
            }

            var childNodes = orderedContent.Where(item => item.Child is not null).Select(item => item.Child!).ToArray();

            if (node.Kind == "bar")
            {
                var authored = node.Attributes.GetValueOrDefault("value") ?? node.Attributes.GetValueOrDefault(
                    "segments"
                ) ?? "";

                accessibleText += (accessibleText.Length == 0 ? "" : " ") + "Bar " + authored + " / " + node.Attributes.GetValueOrDefault(
                    "max",
                    "1"
                );
            }

            double contentHeight = 0;
            List<Box> childBoxes = new();
            List<(double X, double Y, TextLine? Line)> linePositions = new();
            List<TableRowLayout> tableRows = new();
            List<ContentPaintItem> contentOrder = new();

            if (node.Kind is "stack" or "card")
            {
                List<FlowLayoutItem> flow = new();
                var cursorY = innerY;

                foreach (var (item, itemIndex) in orderedContent.Select((item, index) => (item, index)))
                {
                    var flowItem = new FlowLayoutItem { Y = cursorY };

                    if (item.Child is not null)
                    {
                        var box = Arrange(item.Child, innerX, cursorY, innerWidth);

                        flowItem = new()
                        {
                            ChildIndex = childBoxes.Count,
                            Height = box.Height,
                            Y = cursorY
                        };

                        contentOrder.Add(new(flowItem.ChildIndex, 0, 0, 0, 0));
                        childBoxes.Add(box);
                    }
                    else
                    {
                        var lineStart = linePositions.Count;
                        var tableStart = tableRows.Count;
                        var layout = ArrangeMarkdown(node, item.Blocks, innerX, cursorY, innerWidth);

                        linePositions.AddRange(layout.Lines);
                        tableRows.AddRange(layout.TableRows);

                        flowItem = new()
                        {
                            Height = layout.Height,
                            Y = cursorY,
                            LineStart = lineStart,
                            LineCount = linePositions.Count - lineStart,
                            TableStart = tableStart,
                            TableCount = tableRows.Count - tableStart
                        };

                        contentOrder.Add(
                            new(-1, flowItem.LineStart, flowItem.LineCount, flowItem.TableStart, flowItem.TableCount)
                        );
                    }

                    flow.Add(flowItem);
                    cursorY += flowItem.Height;

                    if (itemIndex + 1 < orderedContent.Count)
                    {
                        cursorY += gap;
                    }
                }

                contentHeight = Math.Max(0, cursorY - innerY);

                var requestedOuterHeight = Number(node.Attributes, "height", 0);

                var targetOuterHeight = requestedOuterHeight > 0
                    ? requestedOuterHeight
                    : allocatedHeight.GetValueOrDefault();

                var contentInsetY = paddingTop + paddingBottom + 2 * strokeWidth;
                var remaining = Math.Max(0, targetOuterHeight - contentHeight - contentInsetY);

                var growItems = flow.Where(
                    item => item.ChildIndex >= 0
                        && childNodes[item.ChildIndex].Kind == "spacer"
                        && childNodes[item.ChildIndex].Attributes.ContainsKey("grow")
                ).ToArray();

                while (remaining > 1e-8)
                {
                    var active = growItems.Where(
                        item =>
                        {
                            var child = childNodes[item.ChildIndex];

                            return Number(child.Attributes, "max-height", double.PositiveInfinity) > item.Height + 1e-8;
                        }
                    ).ToArray();

                    if (active.Length == 0)
                    {
                        break;
                    }

                    var totalGrow = active.Sum(item => Number(childNodes[item.ChildIndex].Attributes, "grow", 1));

                    if (totalGrow <= 0)
                    {
                        break;
                    }

                    double used = 0;

                    foreach (var item in active)
                    {
                        var child = childNodes[item.ChildIndex];
                        var share = remaining * Number(child.Attributes, "grow", 1) / totalGrow;

                        var nextHeight = Math.Min(
                            Number(child.Attributes, "max-height", double.PositiveInfinity),
                            item.Height + share
                        );

                        used += nextHeight - item.Height;

                        if (nextHeight > item.Height)
                        {
                            var current = childBoxes[item.ChildIndex];

                            childBoxes[item.ChildIndex] = Arrange(
                                child,
                                current.X,
                                current.Y,
                                current.Width,
                                nextHeight
                            );

                            item.Height = nextHeight;
                        }
                    }

                    if (used <= 1e-8)
                    {
                        break;
                    }

                    remaining -= used;
                    contentHeight += used;
                }

                cursorY = innerY;

                foreach (var item in flow)
                {
                    var deltaY = cursorY - item.Y;

                    item.Y = cursorY;

                    if (item.ChildIndex >= 0)
                    {
                        childBoxes[item.ChildIndex] = Shift(childBoxes[item.ChildIndex], 0, deltaY);
                    }
                    else
                    {
                        for (var index = item.LineStart; index < item.LineStart + item.LineCount; index++)
                        {
                            var line = linePositions[index];

                            linePositions[index] = (line.X, line.Y + deltaY, line.Line);
                        }

                        for (var index = item.TableStart; index < item.TableStart + item.TableCount; index++)
                        {
                            tableRows[index] = tableRows[index] with
                            {
                                Y = tableRows[index].Y + deltaY
                            };
                        }
                    }

                    cursorY += item.Height;

                    if (!ReferenceEquals(item, flow[^1]))
                    {
                        cursorY += gap;
                    }
                }
            }
            else if (node.Kind == "row")
            {
                var rowWidths = RowTrackWidths(childNodes, innerWidth, gap);
                var cursor = innerX;
                List<double> rowSlotXs = new();

                for (var childIndex = 0; childIndex < childNodes.Length; childIndex++)
                {
                    var child = childNodes[childIndex];
                    var childWidth = rowWidths[childIndex];

                    rowSlotXs.Add(cursor);

                    var box = Arrange(child, cursor, innerY, childWidth);

                    childBoxes.Add(box);
                    contentOrder.Add(new(childIndex, 0, 0, 0, 0));
                    cursor += childWidth + gap;
                    contentHeight = Math.Max(contentHeight, box.Height);
                }

                var rowInsetHeight = paddingTop + paddingBottom + 2 * strokeWidth;

                var rowTargetHeight = Number(node.Attributes, "height", 0) > 0
                    ? Number(node.Attributes, "height", 0)
                    : allocatedHeight.GetValueOrDefault();

                if (rowTargetHeight > 0)
                {
                    contentHeight = Math.Max(contentHeight, Math.Max(0, rowTargetHeight - rowInsetHeight));
                }

                for (var childIndex = 0; childIndex < childBoxes.Count; childIndex++)
                {
                    var child = childNodes[childIndex];
                    var childBox = childBoxes[childIndex];

                    var valign = child.Attributes.GetValueOrDefault(
                        "valign",
                        child.Kind is "bar" or "icon"
                            || child.Kind == "shape" && child.Attributes.GetValueOrDefault("kind") == "circle"
                            ? "start"
                            : "stretch"
                    );

                    var autoHeight = !child.Attributes.TryGetValue("height", out var authoredHeight)
                        || authoredHeight == "auto";

                    var childIsSquare = child.Kind == "icon"
                        || child.Kind == "shape" && child.Attributes.GetValueOrDefault("kind") == "circle";

                    if (valign == "stretch"
                        && autoHeight
                        && !childIsSquare)
                    {
                        var allocated = Math.Max(
                            childBox.Height,
                            Math.Min(contentHeight, Number(child.Attributes, "max-height", double.PositiveInfinity))
                        );

                        if (allocated > childBox.Height + 1e-8)
                        {
                            var accessibleBefore = accessibleText;

                            accessibleText = string.Empty;
                            childBox = Arrange(child, rowSlotXs[childIndex], innerY, rowWidths[childIndex], allocated);
                            accessibleText = accessibleBefore;
                        }
                    }

                    var offsetY = valign == "center"
                        ? Math.Max(0, (contentHeight - childBox.Height) / 2)
                        : valign == "end"
                            ? Math.Max(0, contentHeight - childBox.Height)
                            : 0;

                    childBoxes[childIndex] = Shift(childBox, 0, innerY + offsetY - childBox.Y);
                }
            }
            else if (node.Kind == "grid")
            {
                var columnSpec = node.Attributes.GetValueOrDefault("columns") ?? "1";
                var cols = GridColumns(columnSpec);
                var columnGap = Number(node.Attributes, "column-gap", gap);
                var trackWidths = GridTrackWidths(node, childNodes, innerWidth, columnGap);
                var placements = PlaceGridChildren(node, childNodes, cols);
                List<(Box Box, int Row, int RowSpan, GraphicNode Child, double SlotX, double SlotWidth)> arranged = new();

                foreach (var placement in placements)
                {
                    var span = placement.Span;

                    var cellWidth = trackWidths.Skip(placement.Column).Take(span).Sum() + columnGap * Math.Max(
                        0,
                        span - 1
                    );

                    var cellX = innerX + trackWidths.Take(placement.Column).Sum() + columnGap * placement.Column;
                    var box = Arrange(placement.Child, cellX, innerY, cellWidth);

                    contentOrder.Add(new(childBoxes.Count, 0, 0, 0, 0));
                    childBoxes.Add(box);
                    arranged.Add((box, placement.Row, placement.RowSpan, placement.Child, cellX, cellWidth));
                }

                var rowGap = Number(node.Attributes, "row-gap", gap);

                var rowCount = Math.Max(
                    placements.Select(item => item.Row + item.RowSpan).DefaultIfEmpty(0).Max(),
                    node.Attributes.TryGetValue("rows", out var rowDeclaration) ? GridColumns(rowDeclaration) : 0
                );

                var rowTokens = node.Attributes.TryGetValue("rows", out rowDeclaration)
                    ? rowDeclaration.Trim().Trim('"').Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    : Enumerable.Repeat("auto", rowCount).ToArray();

                if (rowTokens.Length < rowCount)
                {
                    rowTokens = rowTokens.Concat(Enumerable.Repeat("auto", rowCount - rowTokens.Length)).ToArray();
                }

                var rowHeights = AllocateGridHeights(
                    node,
                    placements,
                    arranged.Select(item => item.Box).ToArray(),
                    rowTokens,
                    rowGap,
                    innerHeight: Math.Max(
                        0,
                        (Number(node.Attributes, "height", 0) > 0
                            ? Number(node.Attributes, "height", 0)
                            : allocatedHeight.GetValueOrDefault())
                            - 2 * (paddingTop + paddingBottom + strokeWidth)
                    )
                );

                var rowY = innerY;
                Dictionary<int, double> rowTops = new();

                for (var row = 0; row < rowHeights.Length; row++)
                {
                    rowTops[row] = rowY;
                    rowY += rowHeights[row] + rowGap;
                }

                for (var childIndex = 0; childIndex < arranged.Count; childIndex++)
                {
                    var item = arranged[childIndex];
                    var slotY = rowTops.GetValueOrDefault(item.Row, innerY);

                    var slotHeight = rowHeights.Skip(item.Row).Take(item.RowSpan).Sum() + rowGap * Math.Max(
                        0,
                        item.RowSpan - 1
                    );

                    var valign = item.Child.Attributes.GetValueOrDefault(
                        "valign",
                        item.Child.Kind is "bar" or "icon"
                            || item.Child.Kind == "shape" && item.Child.Attributes.GetValueOrDefault("kind") == "circle"
                            ? "start"
                            : "stretch"
                    );

                    var childBox = item.Box;

                    var autoHeight = !item.Child.Attributes.TryGetValue("height", out var authoredHeight)
                        || authoredHeight == "auto";

                    var childIsSquare = item.Child.Kind == "icon"
                        || item.Child.Kind == "shape" && item.Child.Attributes.GetValueOrDefault("kind") == "circle";

                    if (valign == "stretch"
                        && autoHeight
                        && !childIsSquare)
                    {
                        var maximum = Number(item.Child.Attributes, "max-height", double.PositiveInfinity);
                        var allocated = Math.Max(childBox.Height, Math.Min(slotHeight, maximum));

                        if (allocated > childBox.Height + 1e-8)
                        {
                            var accessibleBefore = accessibleText;

                            accessibleText = string.Empty;
                            childBox = Arrange(item.Child, item.SlotX, slotY, item.SlotWidth, allocated);
                            accessibleText = accessibleBefore;
                        }
                    }

                    var offsetY = valign == "center"
                        ? Math.Max(0, (slotHeight - childBox.Height) / 2)
                        : valign == "end"
                            ? Math.Max(0, slotHeight - childBox.Height)
                            : 0;

                    childBoxes[childIndex] = Shift(childBox, 0, slotY + offsetY - childBox.Y);
                }

                contentHeight = Math.Max(0, rowY - innerY - (rowHeights.Length > 0 ? rowGap : 0));
            }
            else
            {
                var cursorY = innerY;
                int tableDataRow = 0;

                foreach (var (block, blockIndex) in markdown.Select((block, index) => (block, index)))
                {
                    if (block.Divider)
                    {
                        linePositions.Add((innerX, cursorY + 1, null));
                        cursorY += 2;
                        continue;
                    }

                    if (block.Cells is not null)
                    {
                        var (cellTop, cellRight, cellBottom, cellLeft) = CellPadding(
                            node.Attributes,
                            node.Kind == "table" ? 6 : 8,
                            8
                        );

                        var rule = Number(node.Attributes, "rule-width", node.Kind == "table" ? 1 : 0);
                        var tableBlocks = markdown.Where(item => item.Cells is not null).ToArray();
                        var columnWidths = TableColumnWidths(node, tableBlocks, innerWidth, rule, preferred: false);

                        if (!block.Header)
                        {
                            tableDataRow++;
                        }

                        var rowHeight = block.Cells.Select(
                            (cell, index) =>
                            {
                                var patch = node.Kind == "table"
                                    ? TableStylePatch(
                                        node,
                                        block.Header
                                            ? "tableHeader"
                                            : "tableCell",
                                        block.Header
                                            ? null
                                            : tableDataRow,
                                        block.Header
                                            ? null
                                            : index + 1
                                    )
                                    : new Dictionary<string, string>();

                                var fontSize = Number(
                                    patch,
                                    "font-size",
                                    Number(node.Attributes, "font-size", node.Kind == "table" ? 14 : theme.FontSize)
                                );

                                var fontWeight = patch.GetValueOrDefault(
                                    "font-weight",
                                    block.Header ? "bold" : node.Attributes.GetValueOrDefault("font-weight", "normal")
                                );

                                return Wrap(
                                    cell,
                                    Math.Max(
                                        1,
                                        columnWidths[Math.Min(index, columnWidths.Length - 1)] - cellLeft - cellRight
                                    ),
                                    fontSize,
                                    patch.GetValueOrDefault(
                                        "font-role",
                                        node.Attributes.GetValueOrDefault("font-role", "sans")
                                    ),
                                    fontWeight,
                                    patch.GetValueOrDefault(
                                        "font-style",
                                        node.Attributes.GetValueOrDefault("font-style", "normal")
                                    )
                                ).Sum(
                                    line => line.Height
                                ) + cellTop + cellBottom;
                            }
                        ).DefaultIfEmpty(
                            0
                        ).Max();

                        rowHeight = Math.Max(rowHeight, 14 * theme.LineHeight + cellTop + cellBottom);
                        tableRows.Add(new(cursorY, rowHeight, block, columnWidths));

                        foreach (var cell in block.Cells)
                        {
                            accessibleText += (accessibleText.Length == 0 ? "" : " ") + string.Concat(
                                cell.Select(run => run.Text)
                            );
                        }

                        var hasNextTableRow = blockIndex + 1 < markdown.Count
                            && markdown[blockIndex + 1].Cells is not null;

                        cursorY += rowHeight + (hasNextTableRow ? rule : 0);
                        continue;
                    }

                    var fontSize = block.Level > 0
                        ? Number(node.Attributes, "font-size", theme.FontSize) * theme.HeadingScale[Math.Clamp(
                            block.Level - 1,
                            0,
                            2
                        )]
                        : Number(node.Attributes, "font-size", theme.FontSize);

                    var listIndent = block.ListLevel < 0 ? 0 : block.ListLevel * theme.ListIndent;
                    var markerWidth = block.ListLevel < 0 ? 0 : block.ListMarkerWidth;

                    var lines = Wrap(
                        block.Runs,
                        Math.Max(1, innerWidth - listIndent - markerWidth),
                        fontSize,
                        node.Attributes.GetValueOrDefault("font-role", "sans"),
                        node.Attributes.GetValueOrDefault("font-weight", "normal"),
                        node.Attributes.GetValueOrDefault("font-style", "normal")
                    )
                        .Select(
                            (line, index) => line with
                            {
                                Bold = block.Level > 0,
                                ListMarker = index == 0 ? block.ListMarker : null,
                                MarkerX = innerX + listIndent
                            }
                        ).ToArray();

                    foreach (var line in lines)
                    {
                        linePositions.Add((innerX + listIndent + markerWidth, cursorY + line.BaselineOffset, line));
                        cursorY += line.Height;
                        accessibleText += (accessibleText.Length == 0 ? "" : " ") + (line.ListMarker ?? "") + line.Text;
                    }

                    cursorY += block.Level > 0
                        ? 4
                        : block.ListLevel >= 0
                            ? theme.ListGap
                            : theme.ParagraphGap;
                }

                var textHeight = node.Kind == "table"
                    ? Math.Max(
                        0,
                        cursorY - innerY - (tableRows.Count > 1
                            ? Number(node.Attributes, "rule-width", 1)
                            : 0)
                    )
                    : markdown.Count == 0
                        ? 0
                        : Math.Max(0, cursorY - innerY - theme.ParagraphGap);

                if (node.Kind is "stack"
                    or "card"
                    or "text"
                    or "table")
                {
                    contentHeight = textHeight;
                }

                contentOrder.Add(new(-1, 0, linePositions.Count, 0, tableRows.Count));
            }

            if (node.Kind is "icon"
                or "bar"
                or "spacer"
                || node.Kind == "shape" && markdown.Count == 0)
            {
                contentHeight = LeafHeight(node, innerWidth);
            }

            if (node.Kind is "waterfall" or "timeline")
            {
                contentHeight = ChartNaturalHeight(node, innerWidth);
            }

            if (node.Kind == "shape" && contentHeight > 0)
            {
                contentHeight = Math.Max(contentHeight, shapeFloor);
            }

            var explicitHeight = Number(node.Attributes, "height", 0);

            if (fixedSquare)
            {
                explicitHeight = Number(node.Attributes, "size", node.Kind == "icon" ? 24 : 48);
            }

            var naturalHeight = node.Kind == "shape" && markdown.Count == 0
                ? LeafHeight(node, innerWidth)
                : contentHeight + paddingTop + paddingBottom + 2 * strokeWidth;

            var minimumHeight = Math.Max(
                Number(node.Attributes, "min-height", 0),
                node.Kind == "shape" ? shapeFloor : 0
            );

            var height = Math.Max(
                Math.Max(explicitHeight > 0 ? explicitHeight : naturalHeight, minimumHeight),
                Math.Max(node.Kind == "shape" ? shapeFloor : 0, allocatedHeight.GetValueOrDefault())
            );

            if (node.Kind == "shape"
                && explicitHeight > 0
                && explicitHeight < shapeFloor)
            {
                Warn(
                    node.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"Shape height {explicitHeight} was expanded to {shapeFloor} to contain its stroke."
                );
            }

            var maxHeight = Number(node.Attributes, "max-height", double.PositiveInfinity);

            if (height > maxHeight)
            {
                Warn(
                    node.Line,
                    "YADG-GRAPHIC-WARN-001",
                    $"{node.Kind} maximum height {maxHeight} was relaxed to {height} to preserve content."
                );

                maxHeight = height;
            }
            else if (explicitHeight <= 0)
            {
                height = Math.Min(height, maxHeight);
            }

            if (node.Kind == "shape" && linePositions.Count > 0)
            {
                var textHeight = linePositions.Sum(item => item.Line?.Height ?? 0);
                var availableTextHeight = Math.Max(0, height - paddingTop - paddingBottom - 2 * strokeWidth);
                var shiftY = Math.Max(0, (availableTextHeight - textHeight) / 2);

                for (var index = 0; index < linePositions.Count; index++)
                {
                    linePositions[index] = (linePositions[index].X, linePositions[index].Y + shiftY, linePositions[index].Line);
                }
            }

            if (node.Id is not null)
            {
                boxes[node.Id] = new(
                    node,
                    x,
                    y,
                    width,
                    height,
                    childBoxes,
                    markdown,
                    linePositions,
                    tableRows,
                    contentOrder
                );
            }

            return new(node, x, y, width, height, childBoxes, markdown, linePositions, tableRows, contentOrder);
        }

        private MarkdownLayout ArrangeMarkdown(
            GraphicNode node,
            IReadOnlyList<TextBlock> markdown,
            double x,
            double y,
            double width
        )
        {
            double cursorY = y;
            int tableDataRow = 0;
            List<(double X, double Y, TextLine? Line)> lines = new();
            List<TableRowLayout> rows = new();

            for (var blockIndex = 0; blockIndex < markdown.Count; blockIndex++)
            {
                var block = markdown[blockIndex];

                if (block.Divider)
                {
                    lines.Add((x, cursorY + 1, null));
                    cursorY += 2;
                    continue;
                }

                if (block.Cells is not null)
                {
                    var (cellTop, cellRight, cellBottom, cellLeft) = CellPadding(
                        node.Attributes,
                        node.Kind == "table" ? 6 : 8,
                        8
                    );

                    var rule = Number(node.Attributes, "rule-width", node.Kind == "table" ? 1 : 0);
                    var tableBlocks = markdown.Where(item => item.Cells is not null).ToArray();
                    var columnWidths = TableColumnWidths(node, tableBlocks, width, rule, preferred: false);

                    if (!block.Header)
                    {
                        tableDataRow++;
                    }

                    var rowHeight = block.Cells.Select(
                        (cell, index) =>
                        {
                            var patch = node.Kind == "table"
                                ? TableStylePatch(
                                    node,
                                    block.Header
                                        ? "tableHeader"
                                        : "tableCell",
                                    block.Header
                                        ? null
                                        : tableDataRow,
                                    block.Header
                                        ? null
                                        : index + 1
                                )
                                : new Dictionary<string, string>();

                            var fontSize = Number(
                                patch,
                                "font-size",
                                Number(node.Attributes, "font-size", node.Kind == "table" ? 14 : theme.FontSize)
                            );

                            var fontWeight = patch.GetValueOrDefault(
                                "font-weight",
                                block.Header ? "bold" : node.Attributes.GetValueOrDefault("font-weight", "normal")
                            );

                            return Wrap(
                                cell,
                                Math.Max(
                                    1,
                                    columnWidths[Math.Min(index, columnWidths.Length - 1)] - cellLeft - cellRight
                                ),
                                fontSize,
                                patch.GetValueOrDefault(
                                    "font-role",
                                    node.Attributes.GetValueOrDefault("font-role", "sans")
                                ),
                                fontWeight,
                                patch.GetValueOrDefault(
                                    "font-style",
                                    node.Attributes.GetValueOrDefault("font-style", "normal")
                                )
                            ).Sum(
                                line => line.Height
                            ) + cellTop + cellBottom;
                        }
                    ).DefaultIfEmpty(
                        0
                    ).Max();

                    rowHeight = Math.Max(rowHeight, 14 * theme.LineHeight + cellTop + cellBottom);
                    rows.Add(new(cursorY, rowHeight, block, columnWidths));

                    foreach (var cell in block.Cells)
                    {
                        accessibleText += (accessibleText.Length == 0 ? "" : " ") + string.Concat(
                            cell.Select(run => run.Text)
                        );
                    }

                    var hasNextTableRow = blockIndex + 1 < markdown.Count && markdown[blockIndex + 1].Cells is not null;

                    cursorY += rowHeight + (hasNextTableRow ? rule : 0);
                    continue;
                }

                var fontSize = block.Level > 0
                    ? Number(node.Attributes, "font-size", theme.FontSize) * theme.HeadingScale[Math.Clamp(
                        block.Level - 1,
                        0,
                        2
                    )]
                    : Number(node.Attributes, "font-size", theme.FontSize);

                var listIndent = block.ListLevel < 0 ? 0 : block.ListLevel * theme.ListIndent;
                var markerWidth = block.ListLevel < 0 ? 0 : block.ListMarkerWidth;

                var wrapped = Wrap(
                    block.Runs,
                    Math.Max(1, width - listIndent - markerWidth),
                    fontSize,
                    node.Attributes.GetValueOrDefault("font-role", "sans"),
                    node.Attributes.GetValueOrDefault("font-weight", "normal"),
                    node.Attributes.GetValueOrDefault("font-style", "normal")
                ).Select(
                    (line, index) => line with
                    {
                        Bold = block.Level > 0,
                        ListMarker = index == 0 ? block.ListMarker : null,
                        MarkerX = x + listIndent
                    }
                ).ToArray();

                foreach (var line in wrapped)
                {
                    lines.Add((x + listIndent + markerWidth, cursorY + line.BaselineOffset, line));
                    cursorY += line.Height;
                    accessibleText += (accessibleText.Length == 0 ? "" : " ") + (line.ListMarker ?? "") + line.Text;
                }

                cursorY += block.Level > 0
                    ? 4
                    : block.ListLevel >= 0
                        ? theme.ListGap
                        : theme.ParagraphGap;
            }

            var trailingGap = markdown.Count == 0
                || markdown[^1].Divider
                || markdown[^1].Cells is not null
                ? 0
                : markdown[^1].Level > 0
                    ? 4
                    : markdown[^1].ListLevel >= 0
                        ? theme.ListGap
                        : theme.ParagraphGap;

            var height = node.Kind == "table"
                ? Math.Max(0, cursorY - y)
                : Math.Max(0, cursorY - y - trailingGap);

            return new(height, lines, rows);
        }

        private double LeafHeight(GraphicNode node, double available)
        {
            if (node.Kind == "spacer")
            {
                return Number(node.Attributes, "height", 0);
            }

            if (node.Kind == "icon")
            {
                return Number(node.Attributes, "size", 24);
            }

            if (node.Kind == "bar")
            {
                return node.Attributes.ContainsKey("height") ? Number(node.Attributes, "height", 12) : 12;
            }

            var size = node.Attributes.GetValueOrDefault("kind") == "circle"
                ? Number(node.Attributes, "size", 48)
                : Number(node.Attributes, "height", 48);

            return Math.Max(1, size);
        }

        private double GridMinimumTrackWidth(
            GraphicNode grid,
            GraphicNode[] children,
            double gap
        ) =>
            GridTrackAllocation(grid, children, gap, false).Widths.Sum() + gap * Math.Max(
                0,
                GridColumns(grid.Attributes.GetValueOrDefault("columns", "1")) - 1
            );

        private double GridPreferredTrackWidth(
            GraphicNode grid,
            GraphicNode[] children,
            double gap
        ) =>
            GridTrackAllocation(grid, children, gap, true).Widths.Sum() + gap * Math.Max(
                0,
                GridColumns(grid.Attributes.GetValueOrDefault("columns", "1")) - 1
            );

        private (double[] Widths, double[] FrWeights) GridTrackAllocation(
            GraphicNode grid,
            GraphicNode[] children,
            double gap,
            bool preferred
        )
        {
            var specification = grid.Attributes.GetValueOrDefault("columns", "1").Trim().Trim('"');

            var tokens = int.TryParse(specification, NumberStyles.None, CultureInfo.InvariantCulture, out var shorthand)
                ? Enumerable.Repeat("1fr", Math.Clamp(shorthand, 1, 64)).ToArray()
                : specification.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (tokens.Length == 0)
            {
                tokens = ["1fr"];
            }

            double[] widths = new double[tokens.Length];
            double[] fr = new double[tokens.Length];
            bool[] auto = new bool[tokens.Length];
            bool[] fixedTrack = new bool[tokens.Length];

            for (var index = 0; index < tokens.Length; index++)
            {
                var token = tokens[index];

                if (token == "auto")
                {
                    auto[index] = true;
                }
                else if (token.EndsWith("fr", StringComparison.Ordinal)
                    && double.TryParse(
                        token[..^2],
                        NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out var weight
                    ))
                {
                    fr[index] = weight;
                }
                else if (double.TryParse(
                    token,
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var fixedWidth
                ))
                {
                    widths[index] = fixedWidth;
                    fixedTrack[index] = true;
                }
                else
                {
                    fr[index] = 1;
                }
            }

            var placements = PlaceGridChildren(grid, children, tokens.Length);

            foreach (var placement in placements.Where(item => item.Span == 1))
            {
                var track = placement.Column;
                var requiredMinimum = IntrinsicMinimumWidth(placement.Child);
                var required = preferred ? IntrinsicPreferredWidth(placement.Child) : requiredMinimum;

                if (fr[track] > 0)
                { /* Required fr space is resolved proportionally after all singleton and spanning constraints. */
                }
                else if (auto[track])
                {
                    widths[track] = Math.Max(widths[track], required);
                }
                else if (fixedTrack[track] && requiredMinimum > widths[track])
                {
                    Warn(
                        placement.Child.Line,
                        "YADG-GRAPHIC-WARN-001",
                        $"Fixed grid track {track + 1} was expanded from {widths[track]} to {requiredMinimum} to preserve content."
                    );

                    widths[track] = requiredMinimum;
                }
            }

            foreach (var placement in placements.Where(
                item => item.Span > 1 && !Enumerable.Range(item.Column, item.Span).Any(index => fr[index] > 0)
            ))
            {
                var required = IntrinsicMinimumWidth(placement.Child);
                var covered = Enumerable.Range(placement.Column, placement.Span).ToArray();
                var current = covered.Sum(index => widths[index]) + gap * (placement.Span - 1);

                if (required <= current)
                {
                    continue;
                }

                var recipients = covered.Where(index => auto[index]).ToArray();

                if (recipients.Length == 0)
                {
                    recipients = covered.Where(index => fixedTrack[index]).ToArray();
                }

                if (recipients.Length == 0)
                {
                    continue;
                }

                var deficit = (required - current) / recipients.Length;

                foreach (var index in recipients)
                {
                    widths[index] += deficit;
                }

                if (recipients.All(index => fixedTrack[index]))
                {
                    Warn(
                        placement.Child.Line,
                        "YADG-GRAPHIC-WARN-001",
                        $"Fixed grid tracks covered by a spanning child were expanded by {deficit} each to preserve content."
                    );
                }
            }

            var totalFr = fr.Sum();

            if (totalFr > 0)
            {
                var requiredFrSpace = widths.Select((width, index) => fr[index] > 0 ? width / fr[index] * totalFr : 0).DefaultIfEmpty(
                    0
                ).Max();

                foreach (var placement in placements.Where(
                    item => Enumerable.Range(item.Column, item.Span).Any(index => fr[index] > 0)
                ))
                {
                    var covered = Enumerable.Range(placement.Column, placement.Span).ToArray();
                    var coveredFr = covered.Sum(index => fr[index]);
                    var nonFrAndGap = covered.Where(index => fr[index] == 0).Sum(index => widths[index]) + gap * (placement.Span - 1);

                    var required = preferred
                        ? IntrinsicPreferredWidth(placement.Child)
                        : IntrinsicMinimumWidth(placement.Child);

                    var candidate = Math.Max(0, required - nonFrAndGap) * totalFr / coveredFr;

                    requiredFrSpace = Math.Max(requiredFrSpace, candidate);
                }

                var currentFrSpace = Enumerable.Range(0, fr.Length).Sum(index => fr[index] > 0 ? widths[index] : 0);

                if (requiredFrSpace > currentFrSpace)
                {
                    var deficit = requiredFrSpace - currentFrSpace;

                    for (var index = 0; index < fr.Length; index++)
                    {
                        if (fr[index] > 0)
                        {
                            widths[index] += deficit * fr[index] / totalFr;
                        }
                    }
                }
            }

            return (widths, fr);
        }

        private double[] GridTrackWidths(
            GraphicNode grid,
            GraphicNode[] children,
            double available,
            double gap
        )
        {
            var allocation = GridTrackAllocation(grid, children, gap, false);
            var widths = allocation.Widths;
            var minimum = widths.Sum() + gap * Math.Max(0, widths.Length - 1);
            var extra = Math.Max(0, available - minimum);
            var totalFr = allocation.FrWeights.Sum();

            if (totalFr > 0)
            {
                for (var index = 0; index < widths.Length; index++)
                {
                    if (allocation.FrWeights[index] > 0)
                    {
                        widths[index] += extra * allocation.FrWeights[index] / totalFr;
                    }
                }
            }

            return widths;
        }

        private double[] AllocateGridHeights(
            GraphicNode grid,
            IReadOnlyList<(GraphicNode Child, int Row, int Column, int Span, int RowSpan)> placements,
            Box[] boxesByPlacement,
            string[] tokens,
            double gap,
            double innerHeight
        )
        {
            var count = tokens.Length;
            double[] heights = new double[count];
            double[] fr = new double[count];
            bool[] auto = new bool[count];
            bool[] fixedTrack = new bool[count];

            for (var index = 0; index < count; index++)
            {
                var token = tokens[index];

                if (token == "auto")
                {
                    auto[index] = true;
                }
                else if (token.EndsWith("fr", StringComparison.Ordinal)
                    && double.TryParse(
                        token[..^2],
                        NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out var weight
                    ))
                {
                    fr[index] = weight;
                }
                else if (double.TryParse(
                    token,
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var height
                ))
                {
                    heights[index] = height;
                    fixedTrack[index] = true;
                }
            }

            for (var index = 0; index < placements.Count; index++)
            {
                var placement = placements[index];
                var natural = boxesByPlacement[index].Height;

                if (placement.RowSpan != 1)
                {
                    continue;
                }

                var row = placement.Row;

                if (auto[row])
                {
                    heights[row] = Math.Max(heights[row], natural);
                }
                else if (fixedTrack[row] && natural > heights[row])
                {
                    Warn(
                        placement.Child.Line,
                        "YADG-GRAPHIC-WARN-001",
                        $"Fixed grid row {row + 1} was expanded from {heights[row]} to {natural} to preserve content."
                    );

                    heights[row] = natural;
                }
            }

            for (var index = 0; index < placements.Count; index++)
            {
                var placement = placements[index];

                if (placement.RowSpan <= 1 || Enumerable.Range(placement.Row, placement.RowSpan).Any(row => fr[row] > 0))
                {
                    continue;
                }

                var covered = Enumerable.Range(placement.Row, placement.RowSpan).ToArray();
                var current = covered.Sum(row => heights[row]) + gap * (placement.RowSpan - 1);
                var deficit = boxesByPlacement[index].Height - current;

                if (deficit <= 0)
                {
                    continue;
                }

                var recipients = covered.Where(row => auto[row]).ToArray();

                if (recipients.Length == 0)
                {
                    recipients = covered.Where(row => fixedTrack[row]).ToArray();
                }

                if (recipients.Length == 0)
                {
                    continue;
                }

                foreach (var row in recipients)
                {
                    heights[row] += deficit / recipients.Length;
                }

                if (recipients.All(row => fixedTrack[row]))
                {
                    Warn(
                        placement.Child.Line,
                        "YADG-GRAPHIC-WARN-001",
                        $"Fixed grid rows covered by a spanning child were expanded by {deficit / recipients.Length} each to preserve content."
                    );
                }
            }

            var totalFr = fr.Sum();

            if (totalFr > 0)
            {
                double requiredTotal = 0d;

                for (var index = 0; index < placements.Count; index++)
                {
                    var placement = placements[index];
                    var covered = Enumerable.Range(placement.Row, placement.RowSpan).ToArray();
                    var coveredWeight = covered.Sum(row => fr[row]);

                    if (coveredWeight <= 0)
                    {
                        continue;
                    }

                    var fixedHeight = covered.Where(row => fr[row] == 0).Sum(row => heights[row]) + gap * (placement.RowSpan - 1);

                    requiredTotal = Math.Max(
                        requiredTotal,
                        Math.Max(0, boxesByPlacement[index].Height - fixedHeight) * totalFr / coveredWeight
                    );
                }

                for (var row = 0; row < count; row++)
                {
                    if (fr[row] > 0)
                    {
                        heights[row] = requiredTotal * fr[row] / totalFr;
                    }
                }

                var minimum = heights.Sum() + gap * Math.Max(0, count - 1);
                var extra = Math.Max(0, innerHeight - minimum);

                for (var row = 0; row < count; row++)
                {
                    if (fr[row] > 0)
                    {
                        heights[row] += extra * fr[row] / totalFr;
                    }
                }
            }

            return heights;
        }

        private List<(GraphicNode Child, int Row, int Column, int Span, int RowSpan)> PlaceGridChildren(
            GraphicNode grid,
            GraphicNode[] children,
            int columns
        )
        {
            List<(GraphicNode, int, int, int, int)> result = new();

            var explicitPlacement = children.Any(
                child => child.Attributes.ContainsKey("row") || child.Attributes.ContainsKey("column")
            );

            HashSet<(int Row, int Column)> occupied = new();
            int cursorRow = 0;
            int cursorColumn = 0;

            foreach (var (child, index) in children.Select((child, index) => (child, index)))
            {
                var span = Math.Max(1, (int)Number(child.Attributes, "span", 1));
                var rowSpan = Math.Max(1, (int)Number(child.Attributes, "row-span", 1));
                var row = explicitPlacement ? Math.Max(1, (int)Number(child.Attributes, "row", 1)) - 1 : cursorRow;

                var column = explicitPlacement
                    ? Math.Max(1, (int)Number(child.Attributes, "column", 1)) - 1
                    : cursorColumn;

                if (!explicitPlacement)
                {
                    while (true)
                    {
                        if (column + span > columns)
                        {
                            row++;
                            column = 0;
                        }

                        var free = Enumerable.Range(row, rowSpan).All(
                            r => Enumerable.Range(column, span).All(c => !occupied.Contains((r, c)))
                        );

                        if (free)
                        {
                            break;
                        }

                        if (++column >= columns)
                        {
                            row++;
                            column = 0;
                        }
                    }

                    for (var r = row; r < row + rowSpan; r++)
                    {
                        for (var c = column; c < column + span; c++)
                        {
                            occupied.Add((r, c));
                        }
                    }

                    cursorRow = row;
                    cursorColumn = column + 1;
                }
                else
                {
                    if (column + span > columns)
                    {
                        Fatal(child.Line, "Grid child span exceeds the declared column count.");
                    }

                    for (var r = row; r < row + rowSpan; r++)
                    {
                        for (var c = column; c < column + span; c++)
                        {
                            if (!occupied.Add((r, c)))
                            {
                                Fatal(child.Line, "Grid children overlap in their declared cells.");
                            }
                        }
                    }
                }

                result.Add((child, row, column, span, rowSpan));
            }

            return result;
        }

        private Box Shift(
            Box box,
            double dx,
            double dy
        )
        {
            var children = box.Children.Select(child => Shift(child, dx, dy)).ToList();
            var lines = box.Lines.Select(line => (line.X + dx, line.Y + dy, line.Line)).ToList();
            var rows = box.TableRows.Select(row => row with { Y = row.Y + dy }).ToList();

            var shifted = box with
            {
                X = box.X + dx,
                Y = box.Y + dy,
                Children = children,
                Lines = lines,
                TableRows = rows
            };

            if (box.Node.Id is not null)
            {
                boxes[box.Node.Id] = shifted;
            }

            return shifted;
        }

        private void DrawBackgrounds(Box box, XElement parent)
        {
            var node = box.Node;

            var fill = theme.Color(
                node.Attributes.GetValueOrDefault("fill"),
                node.Kind switch
                {
                    "card"
                        or "shape"
                        or "table" => theme.Palette["surface"],
                    _ => "none"
                }
            );

            if ((node.Kind is "card"
                or "stack"
                or "row"
                or "grid"
                or "table")
                && fill != "none")
            {
                XElement rect = new(
                    Svg + "rect",
                    new XAttribute("x", F(box.X)),
                    new XAttribute("y", F(box.Y)),
                    new XAttribute("width", F(Math.Max(1, box.Width))),
                    new XAttribute("height", F(Math.Max(1, box.Height))),
                    new XAttribute("fill", fill),
                    new XAttribute("stroke", "none")
                );

                if (node.Kind is "card"
                    or "stack"
                    or "row"
                    or "grid")
                {
                    rect.Add(new XAttribute("rx", F(Number(node.Attributes, "radius", node.Kind == "card" ? 5 : 0))));
                }

                parent.Add(rect);
            }

            if (node.Kind == "shape" && fill != "none")
            {
                DrawShape(node, box, parent, drawFill: true, drawStroke: false);
            }

            IEnumerable<ContentPaintItem> items = box.ContentOrder.Count == 0
                ? box.Children.Select((_, index) => new ContentPaintItem(index, 0, 0, 0, 0)).ToArray()
                : box.ContentOrder;

            foreach (var item in items)
            {
                if (item.ChildIndex >= 0)
                {
                    DrawBackgrounds(box.Children[item.ChildIndex], parent);
                }
                else if (item.TableCount > 0)
                {
                    DrawTable(
                        box,
                        parent,
                        box.TableRows.Skip(item.TableStart).Take(item.TableCount).ToArray(),
                        backgroundsOnly: true
                    );
                }
            }
        }

        private void DrawContents(Box box, XElement parent)
        {
            var node = box.Node;

            var stroke = theme.Color(
                node.Attributes.GetValueOrDefault("stroke"),
                node.Kind is "card"
                    or "shape"
                    or "table"
                    ? theme.Palette["border"]
                    : "none"
            );

            var strokeWidth = Number(
                node.Attributes,
                "stroke-width",
                node.Kind is "card"
                    or "table"
                    or "shape"
                    ? 1
                    : 0
            );

            if (node.Attributes.GetValueOrDefault("stroke") == "none")
            {
                strokeWidth = 0;
            }

            if (node.Kind is "card"
                or "stack"
                or "row"
                or "grid"
                or "table")
            {
                XElement rect = new(
                    Svg + "rect",
                    new XAttribute("x", F(box.X)),
                    new XAttribute("y", F(box.Y)),
                    new XAttribute("width", F(Math.Max(1, box.Width))),
                    new XAttribute("height", F(Math.Max(1, box.Height))),
                    new XAttribute("fill", "none"),
                    new XAttribute("stroke", stroke),
                    new XAttribute("stroke-width", F(strokeWidth))
                );

                if (node.Kind is "card"
                    or "stack"
                    or "row"
                    or "grid")
                {
                    rect.Add(new XAttribute("rx", F(Number(node.Attributes, "radius", node.Kind == "card" ? 5 : 0))));
                }

                parent.Add(rect);
            }

            if (strokeWidth > 0
                && (node.Kind is "card"
                    or "stack"
                    or "row"
                    or "grid"
                    or "table"
                    or "shape"))
            {
                minX = Math.Min(minX, box.X - strokeWidth / 2);
                minY = Math.Min(minY, box.Y - strokeWidth / 2);
                maxX = Math.Max(maxX, box.X + box.Width + strokeWidth / 2);
                maxY = Math.Max(maxY, box.Y + box.Height + strokeWidth / 2);
            }

            if (node.Kind == "icon")
            {
                DrawIcon(
                    node.Attributes.GetValueOrDefault("name") ?? "",
                    box.X,
                    box.Y,
                    Number(node.Attributes, "size", 24),
                    parent,
                    node.Line,
                    theme.Color(node.Attributes.GetValueOrDefault("color"), theme.Palette["accent"]),
                    Number(node.Attributes, "stroke-width", 1.5)
                );
            }

            if (node.Kind == "bar")
            {
                DrawBar(node, box, parent);
            }

            if (node.Kind is "waterfall" or "timeline")
            {
                DrawChart(node, box, parent);
            }

            if (node.Kind == "shape")
            {
                DrawShape(node, box, parent, drawFill: false, drawStroke: true);
            }

            IEnumerable<ContentPaintItem> items = box.ContentOrder.Count == 0
                ? box.Children.Select((_, index) => new ContentPaintItem(index, 0, 0, 0, 0)).ToArray()
                : box.ContentOrder;

            foreach (var item in items)
            {
                if (item.ChildIndex >= 0)
                {
                    DrawContents(box.Children[item.ChildIndex], parent);
                    continue;
                }

                if (item.LineCount > 0)
                {
                    DrawText(box, parent, box.Lines.Skip(item.LineStart).Take(item.LineCount).ToArray());
                }

                if (item.TableCount > 0)
                {
                    DrawTable(
                        box,
                        parent,
                        box.TableRows.Skip(item.TableStart).Take(item.TableCount).ToArray(),
                        backgroundsOnly: false
                    );
                }
            }
        }

        private void Draw(Box box, XElement parent)
        {
            var node = box.Node;

            var fill = theme.Color(
                node.Attributes.GetValueOrDefault("fill"),
                node.Kind switch
                {
                    "card" => theme.Palette["surface"],
                    "shape" => theme.Palette["surface"],
                    "table" => theme.Palette["surface"],
                    _ => "none"
                }
            );

            var stroke = theme.Color(
                node.Attributes.GetValueOrDefault("stroke"),
                node.Kind switch
                {
                    "card"
                        or "shape"
                        or "table" => theme.Palette["border"],
                    _ => "none"
                }
            );

            var sw = Number(node.Attributes, "stroke-width", fill == "none" && stroke == "none" ? 0 : 1);

            if (node.Kind is "card"
                or "stack"
                or "row"
                or "grid"
                or "table")
            {
                XElement rect = new(
                    Svg + "rect",
                    new XAttribute("x", F(box.X)),
                    new XAttribute("y", F(box.Y)),
                    new XAttribute("width", F(Math.Max(1, box.Width))),
                    new XAttribute("height", F(Math.Max(1, box.Height))),
                    new XAttribute("fill", fill),
                    new XAttribute("stroke", stroke),
                    new XAttribute("stroke-width", F(sw))
                );

                if (node.Kind is "card"
                    or "stack"
                    or "row"
                    or "grid")
                {
                    rect.Add(new XAttribute("rx", F(Number(node.Attributes, "radius", node.Kind == "card" ? 5 : 0))));
                }

                parent.Add(rect);
            }

            if (sw > 0
                && node.Kind is (
                    "card"
                    or "stack"
                    or "row"
                    or "grid"
                    or "table"
                    or "shape"
                ))
            {
                minX = Math.Min(minX, box.X - sw / 2);
                minY = Math.Min(minY, box.Y - sw / 2);
                maxX = Math.Max(maxX, box.X + box.Width + sw / 2);
                maxY = Math.Max(maxY, box.Y + box.Height + sw / 2);
            }

            if (node.Kind == "icon")
            {
                DrawIcon(
                    node.Attributes.GetValueOrDefault("name") ?? "",
                    box.X,
                    box.Y,
                    Number(node.Attributes, "size", 24),
                    parent,
                    node.Line,
                    theme.Color(node.Attributes.GetValueOrDefault("color"), theme.Palette["accent"]),
                    Number(node.Attributes, "stroke-width", 1.5)
                );
            }

            if (node.Kind == "bar")
            {
                DrawBar(node, box, parent);
            }

            if (node.Kind == "shape")
            {
                DrawShape(node, box, parent, drawFill: true, drawStroke: true);
            }

            DrawText(box, parent);
            DrawTable(box, parent);

            foreach (var child in box.Children)
            {
                Draw(child, parent);
            }
        }

        private void DrawTable(
            Box box,
            XElement parent,
            IReadOnlyList<TableRowLayout>? selectedRows = null,
            bool backgroundsOnly = false
        )
        {
            var tableRows = selectedRows ?? box.TableRows;

            if (tableRows.Count == 0)
            {
                return;
            }

            var columns = tableRows.Select(row => row.Block.Cells?.Count ?? 0).DefaultIfEmpty(0).Max();

            if (columns == 0)
            {
                return;
            }

            var (_, frameRight, _, frameLeft) = Padding(box.Node.Attributes, "padding", 0);

            var frameStroke = box.Node.Attributes.GetValueOrDefault("stroke") == "none"
                ? 0
                : Number(box.Node.Attributes, "stroke-width", 1);

            var tableX = box.X + frameLeft + frameStroke;
            var tableWidth = Math.Max(0, box.Width - frameLeft - frameRight - 2 * frameStroke);

            var (_, cellRight, _, cellLeft) = CellPadding(box.Node.Attributes, box.Node.Kind == "table" ? 6 : 8, 8);

            var rule = Number(box.Node.Attributes, "rule-width", 1);
            var ruleColor = theme.Color(box.Node.Attributes.GetValueOrDefault("rule-color"), theme.Palette["rule"]);
            int dataRow = 0;

            foreach (var row in tableRows)
            {
                var cells = row.Block.Cells!;
                var widths = row.ColumnWidths;

                if (!row.Block.Header)
                {
                    dataRow++;
                }

                var rowPatch = TableStylePatch(
                    box.Node,
                    row.Block.Header ? "tableHeader" : "tableRow",
                    row.Block.Header ? null : dataRow
                );

                var rowFill = theme.Color(
                    rowPatch.GetValueOrDefault("fill"),
                    row.Block.Header ? theme.Palette["header"] : "none"
                );

                if (backgroundsOnly && rowFill != "none")
                {
                    parent.Add(
                        new XElement(
                            Svg + "rect",
                            new XAttribute("x", F(tableX)),
                            new XAttribute("y", F(row.Y)),
                            new XAttribute("width", F(tableWidth)),
                            new XAttribute("height", F(row.Height)),
                            new XAttribute("fill", rowFill)
                        )
                    );
                }

                var cursorX = tableX;

                for (var c = 0; c < columns; c++)
                {
                    var cellWidth = widths[c];
                    var left = cursorX;

                    var cellPatch = row.Block.Header
                        ? new Dictionary<string, string>(rowPatch, StringComparer.Ordinal)
                        : TableStylePatch(box.Node, "tableCell", dataRow, c + 1);

                    var cellFill = theme.Color(cellPatch.GetValueOrDefault("fill"), "none");

                    if (backgroundsOnly && cellFill != "none")
                    {
                        parent.Add(
                            new XElement(
                                Svg + "rect",
                                new XAttribute("x", F(left)),
                                new XAttribute("y", F(row.Y)),
                                new XAttribute("width", F(cellWidth)),
                                new XAttribute("height", F(row.Height)),
                                new XAttribute("fill", cellFill)
                            )
                        );
                    }

                    if (backgroundsOnly)
                    {
                        cursorX += cellWidth + (c + 1 < columns ? rule : 0);
                        continue;
                    }

                    var cell = c < cells.Count ? cells[c] : Array.Empty<TextRun>();
                    var font = Number(cellPatch, "font-size", Number(box.Node.Attributes, "font-size", 14));

                    var fontRole = cellPatch.GetValueOrDefault(
                        "font-role",
                        box.Node.Attributes.GetValueOrDefault("font-role", "sans")
                    );

                    var fontWeight = cellPatch.GetValueOrDefault(
                        "font-weight",
                        row.Block.Header ? "bold" : box.Node.Attributes.GetValueOrDefault("font-weight", "normal")
                    );

                    var fontStyle = cellPatch.GetValueOrDefault(
                        "font-style",
                        box.Node.Attributes.GetValueOrDefault("font-style", "normal")
                    );

                    var color = theme.Color(
                        cellPatch.GetValueOrDefault("color") ?? box.Node.Attributes.GetValueOrDefault("color", "$text"),
                        theme.Palette["text"]
                    );

                    var wrapped = Wrap(
                        cell,
                        Math.Max(1, cellWidth - cellLeft - cellRight),
                        font,
                        fontRole,
                        fontWeight,
                        fontStyle
                    );

                    var textHeight = wrapped.Sum(line => line.Height);
                    var y = row.Y + Math.Max(0, (row.Height - textHeight) / 2);

                    foreach (var line in wrapped)
                    {
                        y += line.BaselineOffset;

                        var alignment = row.Block.Alignments is not null && c < row.Block.Alignments.Count
                            ? row.Block.Alignments[c]
                            : "left";

                        DrawTableLine(
                            line,
                            left + cellLeft,
                            y,
                            Math.Max(0, cellWidth - cellLeft - cellRight),
                            alignment,
                            fontRole,
                            fontWeight,
                            fontStyle,
                            color,
                            box.Node.Line,
                            parent
                        );

                        y += line.Height - line.BaselineOffset;
                    }

                    cursorX += cellWidth + (c + 1 < columns ? rule : 0);
                }

                if (backgroundsOnly)
                {
                    continue;
                }

                if (rule > 0 && !ReferenceEquals(row, tableRows.LastOrDefault()))
                {
                    parent.Add(
                        new XElement(
                            Svg + "rect",
                            new XAttribute("x", F(tableX)),
                            new XAttribute("y", F(row.Y + row.Height)),
                            new XAttribute("width", F(tableWidth)),
                            new XAttribute("height", F(rule)),
                            new XAttribute("fill", ruleColor)
                        )
                    );
                }

                if (rule > 0)
                {
                    for (var c = 1; c < columns; c++)
                    {
                        parent.Add(
                            new XElement(
                                Svg + "rect",
                                new XAttribute("x", F(tableX + widths.Take(c).Sum() + (c - 1) * rule)),
                                new XAttribute("y", F(row.Y)),
                                new XAttribute("width", F(rule)),
                                new XAttribute("height", F(row.Height)),
                                new XAttribute("fill", ruleColor)
                            )
                        );
                    }
                }
            }
        }

        private void DrawTableLine(
            TextLine line,
            double x,
            double baseline,
            double width,
            string alignment,
            string fontRole,
            string fontWeight,
            string fontStyle,
            string color,
            int sourceLine,
            XElement parent
        )
        {
            var cursor = alignment switch
            {
                "center" => x + Math.Max(0, (width - line.ReservedWidth) / 2),
                "right" => x + Math.Max(0, width - line.ReservedWidth),
                _ => x,
            };

            cursor += line.EdgeInset;

            foreach (var run in line.Runs)
            {
                if (run.IconName is not null)
                {
                    var iconSize = run.IconSize > 0 ? run.IconSize : line.FontSize;

                    DrawIcon(run.IconName, cursor, baseline - iconSize * .82, iconSize, parent, sourceLine, color, 1.5);
                    cursor += iconSize;
                    continue;
                }

                var family = run.Code || fontRole == "mono"
                    ? "Courier New, Liberation Mono, monospace"
                    : "Arial, Liberation Sans, sans-serif";

                XElement text = new(
                    Svg + "text",
                    new XAttribute("x", F(cursor)),
                    new XAttribute("y", F(baseline)),
                    new XAttribute("font-size", F(line.FontSize)),
                    new XAttribute("font-weight", fontWeight),
                    new XAttribute("font-style", fontStyle),
                    new XAttribute("fill", color),
                    new XAttribute(XNamespace.Xml + "space", "preserve")
                );

                XElement span = new(Svg + "tspan", new XAttribute("font-family", family), new XText(run.Text));

                if (run.Bold)
                {
                    span.SetAttributeValue("font-weight", "bold");
                }

                if (run.Italic)
                {
                    span.SetAttributeValue("font-style", "italic");
                }

                text.Add(span);
                parent.Add(text);
                cursor += MeasureRun(run, line.FontSize, fontRole, fontWeight, fontStyle);
            }
        }

        private void DrawText(
            Box box,
            XElement parent,
            IReadOnlyList<(double X, double Y, TextLine? Line)>? selectedLines = null
        )
        {
            var node = box.Node;

            foreach (var (originX, baseline, line) in selectedLines ?? box.Lines)
            {
                if (line is null)
                {
                    var (_, dividerPadRight, _, _) = Padding(
                        node.Attributes,
                        "padding",
                        node.Kind == "card"
                            ? 16
                            : node.Kind == "shape"
                                ? 8
                                : 0
                    );

                    var strokeWidth = node.Attributes.GetValueOrDefault("stroke") == "none"
                        ? 0
                        : Number(
                            node.Attributes,
                            "stroke-width",
                            node.Kind is "card" or "shape"
                                ? 1
                                : 0
                        );

                    var right = box.X + box.Width - dividerPadRight - strokeWidth;

                    if (right > originX)
                    {
                        parent.Add(
                            new XElement(
                                Svg + "rect",
                                new XAttribute("x", F(originX)),
                                new XAttribute("y", F(baseline - .5)),
                                new XAttribute("width", F(right - originX)),
                                new XAttribute("height", "1"),
                                new XAttribute("fill", theme.Palette["rule"])
                            )
                        );
                    }

                    continue;
                }

                var font = line.FontSize;

                if (line.ListMarker is not null)
                {
                    var markerRole = node.Attributes.GetValueOrDefault("font-role", "sans");

                    var markerFace = markerRole == "mono"
                        ? "Courier New, Liberation Mono, monospace"
                        : "Arial, Liberation Sans, sans-serif";

                    parent.Add(
                        new XElement(
                            Svg + "text",
                            new XAttribute("x", F(line.MarkerX)),
                            new XAttribute("y", F(baseline)),
                            new XAttribute("font-size", F(font)),
                            new XAttribute("font-family", markerFace),
                            new XAttribute(
                                "fill",
                                theme.Color(node.Attributes.GetValueOrDefault("color"), theme.Palette["text"])
                            ),
                            new XAttribute(XNamespace.Xml + "space", "preserve"),
                            line.ListMarker
                        )
                    );
                }

                var totalWidth = line.ReservedWidth;
                var align = node.Kind == "shape" ? "center" : node.Attributes.GetValueOrDefault("text-align");

                var (_, padRight, _, padLeft) = Padding(node.Attributes, "padding", 0);

                var contentWidth = Math.Max(
                    0,
                    box.Width - padLeft - padRight - 2 * Number(node.Attributes, "stroke-width", 0)
                );

                var x = align == "center"
                    ? originX + Math.Max(0, (contentWidth - totalWidth) / 2)
                    : align == "right"
                        ? originX + Math.Max(0, contentWidth - totalWidth)
                        : originX;

                x += line.EdgeInset;

                List<TextRun> chunk = new();

                void FlushChunk()
                {
                    if (chunk.Count == 0)
                    {
                        return;
                    }

                    var width = chunk.Sum(
                        run => MeasureRun(
                            run,
                            font,
                            node.Attributes.GetValueOrDefault("font-role", "sans"),
                            line.Bold || node.Attributes.GetValueOrDefault("font-weight") == "bold" ? "bold" : "normal",
                            node.Attributes.GetValueOrDefault("font-style", "normal")
                        )
                    );

                    var startX = x;

                    XElement text = new(
                        Svg + "text",
                        new XAttribute("x", F(startX)),
                        new XAttribute("y", F(baseline)),
                        new XAttribute("font-size", F(font)),
                        new XAttribute(
                            "font-weight",
                            line.Bold || node.Attributes.GetValueOrDefault("font-weight") == "bold" ? "bold" : "normal"
                        ),
                        new XAttribute("font-style", node.Attributes.GetValueOrDefault("font-style", "normal")),
                        new XAttribute(
                            "fill",
                            theme.Color(node.Attributes.GetValueOrDefault("color"), theme.Palette["text"])
                        ),
                        new XAttribute(XNamespace.Xml + "space", "preserve")
                    );

                    double cursor = 0d;

                    foreach (var run in chunk)
                    {
                        var face = run.Code || node.Attributes.GetValueOrDefault("font-role") == "mono"
                            ? "Courier New, Liberation Mono, monospace"
                            : "Arial, Liberation Sans, sans-serif";

                        XElement span = new(
                            Svg + "tspan",
                            new XAttribute("font-family", face),
                            new XAttribute("x", F(startX + cursor))
                        );

                        if (run.Bold)
                        {
                            span.SetAttributeValue("font-weight", "bold");
                        }

                        if (run.Italic)
                        {
                            span.SetAttributeValue("font-style", "italic");
                        }

                        span.Add(new XText(run.Text));
                        text.Add(span);

                        cursor += MeasureRun(
                            run,
                            font,
                            node.Attributes.GetValueOrDefault("font-role", "sans"),
                            line.Bold || node.Attributes.GetValueOrDefault("font-weight") == "bold" ? "bold" : "normal",
                            node.Attributes.GetValueOrDefault("font-style", "normal")
                        );
                    }

                    parent.Add(text);
                    x += width;
                    chunk.Clear();
                }

                foreach (var run in line.Runs)
                {
                    if (run.IconName is null)
                    {
                        chunk.Add(run);
                        continue;
                    }

                    FlushChunk();

                    var iconSize = run.IconSize > 0 ? run.IconSize : font;

                    DrawIcon(
                        run.IconName,
                        x,
                        baseline - iconSize * .82,
                        iconSize,
                        parent,
                        node.Line,
                        theme.Color(node.Attributes.GetValueOrDefault("color"), theme.Palette["text"]),
                        1.5
                    );

                    x += iconSize;
                }

                FlushChunk();
            }
        }

        private void DrawIcon(
            string name,
            double x,
            double y,
            double size,
            XElement parent,
            int line,
            string? resolvedColor = null,
            double? resolvedStrokeWidth = null
        )
        {
            var data = GraphicResources.Icon(name);
            var color = resolvedColor ?? theme.Palette["accent"];
            var strokeWidth = resolvedStrokeWidth ?? 1.5;
            var scale = size / (24 + strokeWidth);

            XElement group = new(
                Svg + "g",
                new XAttribute(
                    "transform",
                    $"translate({F(x)},{F(y)}) scale({F(scale)}) translate({F(strokeWidth / 2)},{F(strokeWidth / 2)})"
                )
            );

            if (data is null)
            {
                Warn(line, "YADG-GRAPHIC-WARN-003", $"Unknown Heroicon '{name}' rendered as a visible placeholder.");

                group.Add(
                    new XElement(
                        Svg + "rect",
                        new XAttribute("x", "2"),
                        new XAttribute("y", "2"),
                        new XAttribute("width", "20"),
                        new XAttribute("height", "20"),
                        new XAttribute("fill", "none"),
                        new XAttribute("stroke", theme.Palette["muted"]),
                        new XAttribute("stroke-width", "1.5")
                    )
                );

                group.Add(
                    new XElement(
                        Svg + "text",
                        new XAttribute("x", "12"),
                        new XAttribute("y", "16"),
                        new XAttribute("text-anchor", "middle"),
                        new XAttribute("font-size", "12"),
                        new XAttribute("fill", theme.Palette["muted"]),
                        "?"
                    )
                );
            }
            else
            {
                hasIcon = true;

                foreach (var path in data.Value.EnumerateArray())
                {
                    group.Add(
                        new XElement(
                            Svg + "path",
                            new XAttribute("d", path.GetProperty("d").GetString()!),
                            new XAttribute("fill", "none"),
                            new XAttribute("stroke", color),
                            new XAttribute("stroke-width", F(strokeWidth)),
                            new XAttribute("stroke-linecap", path.GetProperty("strokeLinecap").GetString()!),
                            new XAttribute("stroke-linejoin", "round")
                        )
                    );
                }
            }

            parent.Add(group);
        }

        private void DrawShape(
            GraphicNode node,
            Box box,
            XElement parent,
            bool drawFill = true,
            bool drawStroke = true
        )
        {
            var kind = node.Attributes.GetValueOrDefault("kind");
            var s = theme.Color(node.Attributes.GetValueOrDefault("stroke"), theme.Palette["border"]);
            var fill = theme.Color(node.Attributes.GetValueOrDefault("fill"), theme.Palette["surface"]);
            var sw = Number(node.Attributes, "stroke-width", 1);

            XElement shape = kind switch
            {
                "circle" => new XElement(
                    Svg + "circle",
                    new XAttribute("cx", F(box.X + box.Width / 2)),
                    new XAttribute("cy", F(box.Y + box.Height / 2)),
                    new XAttribute("r", F(Math.Max(0.5, (Math.Min(box.Width, box.Height) - sw) / 2)))
                ),
                "ellipse" => new XElement(
                    Svg + "ellipse",
                    new XAttribute("cx", F(box.X + box.Width / 2)),
                    new XAttribute("cy", F(box.Y + box.Height / 2)),
                    new XAttribute("rx", F(Math.Max(0.5, (box.Width - sw) / 2))),
                    new XAttribute("ry", F(Math.Max(0.5, (box.Height - sw) / 2)))
                ),
                "diamond" => new XElement(
                    Svg + "path",
                    new XAttribute(
                        "d",
                        $"M {F(box.X + box.Width / 2)} {F(box.Y)} L {F(box.X + box.Width)} {F(box.Y + box.Height / 2)} L {F(
                            box.X + box.Width / 2
                        )} {F(box.Y + box.Height)} L {F(box.X)} {F(box.Y + box.Height / 2)} Z"
                    )
                ),
                "hexagon" => new XElement(
                    Svg + "path",
                    new XAttribute(
                        "d",
                        $"M {F(box.X + box.Width / 4)} {F(box.Y)} L {F(box.X + 3 * box.Width / 4)} {F(box.Y)} L {F(
                            box.X + box.Width
                        )} {F(box.Y + box.Height / 2)} L {F(box.X + 3 * box.Width / 4)} {F(box.Y + box.Height)} L {F(
                            box.X + box.Width / 4
                        )} {F(box.Y + box.Height)} L {F(box.X)} {F(box.Y + box.Height / 2)} Z"
                    )
                ),
                _ => new XElement(
                    Svg + "ellipse",
                    new XAttribute("cx", F(box.X + box.Width / 2)),
                    new XAttribute("cy", F(box.Y + box.Height / 2)),
                    new XAttribute("rx", F(box.Width / 2)),
                    new XAttribute("ry", F(box.Height / 2))
                ),
            };

            shape.SetAttributeValue("fill", drawFill ? fill : "none");
            shape.SetAttributeValue("stroke", drawStroke ? s : "none");
            shape.SetAttributeValue("stroke-width", F(drawStroke ? sw : 0));
            parent.Add(shape);
        }

        private void DrawBar(
            GraphicNode node,
            Box box,
            XElement parent
        )
        {
            var valueStrings = node.Attributes.GetValueOrDefault("segments")?.Split(',') ?? [
                node.Attributes.GetValueOrDefault("value") ?? ""
            ];

            if (node.Attributes.ContainsKey("value") && valueStrings.Length != 1)
            {
                Fatal(node.Line, "A single-value bar accepts exactly one value.");
                return;
            }

            var maxRaw = node.Attributes.GetValueOrDefault("max", "1");
            var max = Number(node.Attributes, "max", 1);
            List<(double Value, string Raw, string Color)> values = new();

            foreach (var part in valueStrings)
            {
                var pair = part.Split(':');
                var raw = pair[0].Trim();

                if (!System.Text.RegularExpressions.Regex.IsMatch(
                    raw,
                    @"^-?\d+(?:\.\d+)?$",
                    RegexOptions.CultureInvariant
                )
                    || !double.TryParse(
                        raw,
                        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out var value
                    )
                    || !double.IsFinite(value))
                {
                    Fatal(node.Line, "Bar data must use finite invariant decimal numbers.");
                    return;
                }

                if (pair.Length > 2)
                {
                    Fatal(node.Line, "Bar segment syntax is value:role.");
                    return;
                }

                values.Add(
                    (value, raw, pair.Length > 1
                        ? theme.Color("$" + pair[1].Trim(), theme.Palette["accent"])
                        : theme.Color(node.Attributes.GetValueOrDefault("fill"), theme.Palette["accent"]))
                );
            }

            double total = 0d;
            var invalid = max <= 0;
            List<double> proportions = new();

            foreach (var entry in values)
            {
                var quotient = entry.Value / max;

                if (entry.Value < 0 || !double.IsFinite(quotient))
                {
                    invalid = true;
                }

                proportions.Add(quotient);
                total += quotient;

                if (!double.IsFinite(total))
                {
                    invalid = true;
                }
            }

            if (total > 1 + 1e-9)
            {
                invalid = true;
            }

            var y = box.Y;
            var h = box.Height;

            if (invalid)
            {
                Warn(
                    node.Line,
                    "YADG-GRAPHIC-WARN-005",
                    "Bar values do not fit their authored scale; fallback: show all values and maximum as text."
                );

                parent.Add(
                    new XElement(
                        Svg + "text",
                        new XAttribute("x", F(box.X)),
                        new XAttribute("y", F(y + h - 2)),
                        new XAttribute("font-size", "12"),
                        new XAttribute("fill", theme.Palette["text"]),
                        string.Join(" + ", values.Select(v => v.Raw)) + " / " + maxRaw
                    )
                );

                return;
            }

            var track = theme.Color(node.Attributes.GetValueOrDefault("track-color"), theme.Palette["subtle"]);

            parent.Add(
                new XElement(
                    Svg + "rect",
                    new XAttribute("x", F(box.X)),
                    new XAttribute("y", F(y)),
                    new XAttribute("width", F(box.Width)),
                    new XAttribute("height", F(h)),
                    new XAttribute("fill", track)
                )
            );

            var cursor = box.X;
            double cumulative = 0d;

            for (var index = 0; index < values.Count; index++)
            {
                var next = Math.Min(1, cumulative + proportions[index]);
                var w = box.Width * (next - cumulative);

                if (double.IsFinite(w) && w >= 0)
                {
                    parent.Add(
                        new XElement(
                            Svg + "rect",
                            new XAttribute("x", F(cursor)),
                            new XAttribute("y", F(y)),
                            new XAttribute("width", F(w)),
                            new XAttribute("height", F(h)),
                            new XAttribute("fill", values[index].Color)
                        )
                    );
                }

                cursor += w;
                cumulative = next;
            }
        }

        private void DrawConnections(XElement strokeLayer, XElement overlayLayer)
        {
            List<(GraphicConnection Edge, IReadOnlyList<(double X, double Y)> Points)> routedEdges = new();
            List<PaintedGeometry> painted = new();

            foreach (var edge in document.Declarations.OfType<GraphicConnection>())
            {
                if (!TryEndpoint(edge.Source, out var a) || !TryEndpoint(edge.Target, out var b))
                {
                    Fatal(edge.Line, $"Connection '{edge.Id}' references an unknown endpoint.");
                    continue;
                }

                List<(double X, double Y)> via = new();

                if (edge.Attributes.TryGetValue("via", out var viaText))
                {
                    foreach (var waypointId in viaText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var waypoint = document.Declarations.OfType<GraphicWaypoint>().FirstOrDefault(
                            candidate => candidate.Id == waypointId
                        );

                        if (waypoint is null
                            || !TryRelativeAxis(waypoint.Attributes.GetValueOrDefault("x"), true, out var waypointX)
                            || !TryRelativeAxis(waypoint.Attributes.GetValueOrDefault("y"), false, out var waypointY))
                        {
                            Fatal(edge.Line, $"Connection '{edge.Id}' references an invalid waypoint '{waypointId}'.");
                            continue;
                        }

                        via.Add(
                            (waypointX + Number(waypoint.Attributes, "dx", 0), waypointY + Number(
                                waypoint.Attributes,
                                "dy",
                                0
                            ))
                        );
                    }
                }

                var points = RouteConnection(edge, a, b, via);

                if (points.Count < 2)
                {
                    continue;
                }

                routedEdges.Add((edge, points));

                var targetDefaultMarker = document.Declarations.OfType<GraphicJunction>().Any(
                    point => point.Id == edge.Target
                )
                    ? "none"
                    : "arrow";

                var startMarker = edge.Attributes.GetValueOrDefault("start-marker", "none");
                var endMarker = edge.Attributes.GetValueOrDefault("end-marker", targetDefaultMarker);

                var (startMarkerGeometry, endMarkerGeometry) = ResolveMarkerGeometry(
                    points,
                    startMarker,
                    endMarker,
                    edge.Line
                );

                var strokePoints = TrimRouteForMarkers(points, startMarkerGeometry, endMarkerGeometry);

                var d = "M " + F(strokePoints[0].X) + " " + F(strokePoints[0].Y) + string.Concat(
                    strokePoints.Skip(1).Select(point => " L " + F(point.X) + " " + F(point.Y))
                );

                var line = edge.Attributes.GetValueOrDefault("line", "solid");
                var presentation = TargetPatch("connection", edge.Attributes.GetValueOrDefault("style"));

                foreach (var item in edge.Attributes)
                {
                    presentation[item.Key] = item.Value;
                }

                var stroke = theme.Color(presentation.GetValueOrDefault("stroke"), theme.Palette["connector"]);
                var strokeWidth = ParseDisplayNumber(presentation.GetValueOrDefault("stroke-width"), 1.5);

                XElement path = new(
                    Svg + "path",
                    new XAttribute("id", edge.Id),
                    new XAttribute("d", d),
                    new XAttribute("fill", "none"),
                    new XAttribute("stroke", stroke),
                    new XAttribute("stroke-width", F(strokeWidth)),
                    new XAttribute("stroke-linecap", "butt"),
                    new XAttribute("stroke-linejoin", "miter"),
                    new XAttribute("stroke-miterlimit", "4")
                );

                if (line == "dashed")
                {
                    path.SetAttributeValue(
                        "stroke-dasharray",
                        F(RouteSetting("dash-length", 6)) + " " + F(RouteSetting("dash-gap", 4))
                    );
                }
                else if (line == "dotted")
                {
                    path.SetAttributeValue(
                        "stroke-dasharray",
                        F(RouteSetting("dot-length", 1)) + " " + F(RouteSetting("dot-gap", 4))
                    );
                }

                strokeLayer.Add(path);

                var edgeBounds = PathStrokeBounds(strokePoints, strokeWidth);

                IncludeBounds(edgeBounds);

                var startBounds = DrawMarker(
                    points[0],
                    points[1],
                    startMarkerGeometry,
                    stroke,
                    edge.Line,
                    overlayLayer
                );

                if (startBounds is { } startGeometry)
                {
                    edgeBounds = edgeBounds.Include(startGeometry);
                    painted.Add(new(edge.Id + " start marker", "marker", startGeometry, edge.Id, edge.Source, edge));
                }

                var endBounds = DrawMarker(
                    points[^1],
                    points[^2],
                    endMarkerGeometry,
                    stroke,
                    edge.Line,
                    overlayLayer
                );

                if (endBounds is { } endGeometry)
                {
                    edgeBounds = edgeBounds.Include(endGeometry);
                    painted.Add(new(edge.Id + " end marker", "marker", endGeometry, edge.Id, edge.Target, edge));
                }

                if (edge.Attributes.TryGetValue("label", out var label))
                {
                    var labelBounds = DrawConnectionLabel(points, label, presentation, overlayLayer);

                    if (labelBounds is { } labelGeometry)
                    {
                        edgeBounds = edgeBounds.Include(labelGeometry);
                        painted.Add(new(edge.Id + " label", "label", labelGeometry, edge.Id, null, edge));
                    }
                }

                if (edge.Attributes.TryGetValue("label", out var accessibleLabel))
                {
                    accessibleText += (accessibleText.Length == 0 ? "" : " ") + accessibleLabel;
                }

                var collisions = RouteCollisions(points, edge, strokeWidth / 2);

                if (collisions.Count > 0)
                {
                    Warn(
                        edge.Line,
                        "YADG-GRAPHIC-WARN-004",
                        $"Connection '{edge.Id}' crosses protected graphic content ({string.Join(
                            ", ",
                            collisions.Order(StringComparer.Ordinal)
                        )}); the authored relationship was preserved."
                    );
                }

                IncludeBounds(edgeBounds);

                if (ExceedsArrangedRoot(edgeBounds))
                {
                    Warn(
                        edge.Line,
                        "YADG-GRAPHIC-WARN-004",
                        $"Connection '{edge.Id}' paint extends beyond the arranged root; the SVG viewBox was expanded to preserve it."
                    );
                }
            }

            DiagnoseEdgeIntersections(routedEdges);

            foreach (var junction in document.Declarations.OfType<GraphicJunction>())
            {
                if (junction.Attributes.GetValueOrDefault("mark", "dot") != "none"
                    && TryEndpoint(junction.Id, out var point))
                {
                    var style = TargetPatch("junction", junction.Attributes.GetValueOrDefault("style"));

                    overlayLayer.Add(
                        new XElement(
                            Svg + "circle",
                            new XAttribute("cx", F(point.X)),
                            new XAttribute("cy", F(point.Y)),
                            new XAttribute("r", F(RouteSetting("point-radius", 3))),
                            new XAttribute(
                                "fill",
                                theme.Color(style.GetValueOrDefault("fill"), theme.Palette["connector"])
                            )
                        )
                    );

                    var radius = RouteSetting("point-radius", 3);
                    VisualBounds bounds = new(point.X - radius, point.Y - radius, 2 * radius, 2 * radius);

                    IncludeBounds(bounds);

                    painted.Add(
                        new($"junction {junction.Id}", "junction", bounds, null, junction.Id, Line: junction.Line)
                    );
                }
            }

            painted.AddRange(DrawNamedAnchors(overlayLayer));

            foreach (var geometry in painted.Where(
                item => item.ConnectionId is null
                    && item.Kind is "port mark"
                        or "port label"
                        or "junction"
            ))
            {
                if (ExceedsArrangedRoot(geometry.Bounds))
                {
                    Warn(
                        geometry.Line,
                        "YADG-GRAPHIC-WARN-004",
                        $"{geometry.Identity} extends beyond the arranged root; the SVG viewBox was expanded to preserve it."
                    );
                }
            }

            foreach (var anchor in document.Declarations.OfType<GraphicAnchor>())
            {
                if (anchor.Attributes.TryGetValue("label", out var label))
                {
                    accessibleText += (accessibleText.Length == 0 ? "" : " ") + label;
                }
            }

            DiagnosePaintedGeometry(routedEdges, painted);
        }

        private void DiagnosePaintedGeometry(
            IReadOnlyList<(GraphicConnection Edge, IReadOnlyList<(double X, double Y)> Points)> edges,
            IReadOnlyList<PaintedGeometry> painted
        )
        {
            for (var index = 0; index < painted.Count; index++)
            {
                var left = painted[index];

                foreach (var right in painted.Skip(index + 1))
                {
                    if (left.ConnectionId is not null && left.ConnectionId == right.ConnectionId)
                    {
                        continue;
                    }

                    if (left.Endpoint is not null && left.Endpoint == right.Endpoint)
                    {
                        continue;
                    }

                    if (left.Bounds.Intersects(right.Bounds))
                    {
                        Warn(
                            left.Edge?.Line ?? right.Edge?.Line ?? (left.Line > 0 ? left.Line : right.Line),
                            "YADG-GRAPHIC-WARN-004",
                            $"{left.Identity} intersects {right.Identity}; both visible geometries were preserved."
                        );
                    }
                }

                var endpoint = left.Endpoint;
                var endpointBase = endpoint?.Split('.', 2)[0];

                if (arrangedRoot is not null)
                {
                    EndpointSelection[] selections = [
                        .. new[] { endpoint, endpoint is null ? null : endpointBase + ".right" }
                            .Where(
                                value => value is not null
                            )
                            .Select(
                                value => ResolveEndpointSelection(value!)
                            )
                            .Where(
                                value => value is not null
                            )
                            .Cast<EndpointSelection>()
                    ];

                    HashSet<GraphicNode> strictAncestors = new();

                    foreach (var selection in selections)
                    {
                        if (selection.Owner.Node.Id is { } id && TryFindPath(arrangedRoot, id, out var path))
                        {
                            foreach (var ancestor in path.Take(path.Count - 1))
                            {
                                strictAncestors.Add(ancestor.Node);
                            }
                        }
                    }

                    List<ProtectedObstacle> protectedItems = new();

                    CollectProtectedObstacles(arrangedRoot, strictAncestors, selections, protectedItems);

                    var endpointMarker = left.Kind is "marker"
                        or "junction"
                        or "port mark";

                    foreach (var obstacle in protectedItems)
                    {
                        if (endpointMarker
                            && obstacle.IsSelectedEndpoint
                            && endpointBase == obstacle.Owner.Node.Id)
                        {
                            continue;
                        }

                        if (left.Bounds.Intersects(new(obstacle.X, obstacle.Y, obstacle.Width, obstacle.Height)))
                        {
                            Warn(
                                left.Edge?.Line ?? left.Line,
                                "YADG-GRAPHIC-WARN-004",
                                $"{left.Identity} intersects protected content '{obstacle.Identity}'; the geometry remains visible."
                            );
                        }
                    }
                }
            }

            foreach (var (edge, points) in edges)
            {
                var strokeHalfWidth = ConnectionStrokeWidth(edge) / 2;

                foreach (var geometry in painted)
                {
                    if (geometry.ConnectionId == edge.Id
                        || geometry.Endpoint == edge.Source
                        || geometry.Endpoint == edge.Target)
                    {
                        continue;
                    }

                    if (points.Zip(points.Skip(1)).Any(
                        segment => SegmentEnters(
                            segment.First,
                            segment.Second,
                            geometry.Bounds.X,
                            geometry.Bounds.Y,
                            geometry.Bounds.Width,
                            geometry.Bounds.Height,
                            strokeHalfWidth
                        )
                    ))
                    {
                        Warn(
                            edge.Line,
                            "YADG-GRAPHIC-WARN-004",
                            $"Connection '{edge.Id}' crosses unrelated {geometry.Kind} '{geometry.Identity}'; both remain visible."
                        );
                    }
                }
            }
        }

        private void DiagnoseEdgeIntersections(IReadOnlyList<(GraphicConnection Edge, IReadOnlyList<(double X, double Y)> Points)> edges)
        {
            foreach (var junction in document.Declarations.OfType<GraphicJunction>())
            {
                if (junction.Attributes.GetValueOrDefault("mark", "dot") == "none")
                {
                    continue;
                }

                if (!TryEndpoint(junction.Id, out var point))
                {
                    continue;
                }

                foreach (var (edge, points) in edges)
                {
                    if (edge.Source == junction.Id || edge.Target == junction.Id)
                    {
                        continue;
                    }

                    if (points.Zip(points.Skip(1)).Any(segment => PointOnSegment(point, segment.First, segment.Second)))
                    {
                        Warn(
                            edge.Line,
                            "YADG-GRAPHIC-WARN-004",
                            $"Connection '{edge.Id}' passes through unrelated junction '{junction.Id}'; no implicit junction was created."
                        );
                    }
                }
            }

            for (var leftIndex = 0; leftIndex < edges.Count; leftIndex++)
            {
                for (var rightIndex = leftIndex + 1; rightIndex < edges.Count; rightIndex++)
                {
                    var (left, leftPoints) = edges[leftIndex];
                    var (right, rightPoints) = edges[rightIndex];

                    var overlaps = leftPoints.Zip(leftPoints.Skip(1)).Any(
                        a => rightPoints.Zip(rightPoints.Skip(1)).Any(
                            b => CollinearOverlap(a.First, a.Second, b.First, b.Second)
                        )
                    );

                    if (overlaps)
                    {
                        Warn(
                            right.Line,
                            "YADG-GRAPHIC-WARN-004",
                            $"Connection '{right.Id}' overlaps connection '{left.Id}' beyond a point crossing; use a shared junction trunk or separate lanes."
                        );
                    }
                }
            }
        }

        private static bool PointOnSegment(
            (double X, double Y) point,
            (double X, double Y) start,
            (double X, double Y) end
        )
        {
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            var lengthSquared = dx * dx + dy * dy;

            if (lengthSquared <= 1e-16)
            {
                return false;
            }

            var projection = (point.X - start.X) * dx + (point.Y - start.Y) * dy;
            var cross = (point.X - start.X) * dy - (point.Y - start.Y) * dx;
            var tolerance = 1e-8 * Math.Sqrt(lengthSquared);

            return Math.Abs(cross) <= tolerance
                && projection > tolerance
                && projection < lengthSquared - tolerance;
        }

        private static bool CollinearOverlap(
            (double X, double Y) a1,
            (double X, double Y) a2,
            (double X, double Y) b1,
            (double X, double Y) b2
        )
        {
            const double tolerance = 1e-8;
            var ax = a2.X - a1.X;
            var ay = a2.Y - a1.Y;
            var bx = b2.X - b1.X;
            var by = b2.Y - b1.Y;
            var aLength = Math.Sqrt(ax * ax + ay * ay);
            var bLength = Math.Sqrt(bx * bx + by * by);

            if (aLength <= tolerance || bLength <= tolerance)
            {
                return false;
            }

            var parallelCross = ax * by - ay * bx;
            var offsetCross = ax * (b1.Y - a1.Y) - ay * (b1.X - a1.X);

            if (Math.Abs(parallelCross) > tolerance * aLength * bLength
                || Math.Abs(offsetCross) > tolerance * aLength)
            {
                return false;
            }

            var axisX = Math.Abs(ax) >= Math.Abs(ay);
            var aStart = axisX ? a1.X : a1.Y;
            var aEnd = axisX ? a2.X : a2.Y;
            var bStart = axisX ? b1.X : b1.Y;
            var bEnd = axisX ? b2.X : b2.Y;

            return Math.Min(Math.Max(aStart, aEnd), Math.Max(bStart, bEnd))
                - Math.Max(Math.Min(aStart, aEnd), Math.Min(bStart, bEnd)) > tolerance;
        }

        private double RouteSetting(string name, double fallback) => theme.Routing.GetValueOrDefault(name, fallback);

        private double ConnectionStrokeWidth(GraphicConnection edge)
        {
            var presentation = TargetPatch("connection", edge.Attributes.GetValueOrDefault("style"));

            foreach (var item in edge.Attributes)
            {
                presentation[item.Key] = item.Value;
            }

            return ParseDisplayNumber(presentation.GetValueOrDefault("stroke-width"), 1.5);
        }

        private List<(double X, double Y)> TrimRouteForMarkers(
            IReadOnlyList<(double X, double Y)> points,
            ResolvedMarker startMarker,
            ResolvedMarker endMarker
        )
        {
            var result = points.ToList();

            var startTrim = Math.Min(startMarker.TrimDistance, Distance(result[0], result[1]));
            var endTrim = Math.Min(endMarker.TrimDistance, Distance(result[^1], result[^2]));

            if (startTrim > 0)
            {
                result[0] = PointAlong(result[0], result[1], startTrim);
            }

            if (endTrim > 0)
            {
                result[^1] = PointAlong(result[^1], result[^2], endTrim);
            }

            return result;
        }

        private (ResolvedMarker Start, ResolvedMarker End) ResolveMarkerGeometry(
            IReadOnlyList<(double X, double Y)> points,
            string startKind,
            string endKind,
            int line
        )
        {
            var markerLength = RouteSetting("marker-length", 9);
            var markerWidth = RouteSetting("marker-width", 7);
            ResolvedMarker start = new(startKind, markerLength, markerWidth);
            ResolvedMarker end = new(endKind, markerLength, markerWidth);
            var startSegmentLength = Distance(points[0], points[1]);
            var endSegmentLength = Distance(points[^1], points[^2]);
            bool reduced = false;

            start = FitMarkerToTerminal(start, startSegmentLength, ref reduced);
            end = FitMarkerToTerminal(end, endSegmentLength, ref reduced);

            if (points.Count == 2)
            {
                var routeLength = startSegmentLength;
                var available = Math.Max(0, routeLength - Math.Min(routeLength * .01, .01));
                var requested = start.Footprint + end.Footprint;

                if (requested > available && requested > 0)
                {
                    var scale = available / requested;

                    start = start.Scale(scale);
                    end = end.Scale(scale);
                    reduced = true;
                }
            }

            if (reduced)
            {
                Warn(
                    line,
                    "YADG-GRAPHIC-WARN-004",
                    "Connection marker dimensions were reduced proportionally to fit the available terminal space."
                );
            }

            return (start, end);
        }

        private static ResolvedMarker FitMarkerToTerminal(
            ResolvedMarker marker,
            double terminalLength,
            ref bool reduced
        )
        {
            if (marker.Kind == "none"
                || marker.Footprint <= terminalLength
                || marker.Footprint <= 0)
            {
                return marker;
            }

            reduced = true;
            return marker.Scale(terminalLength / marker.Footprint);
        }

        private static double Distance((double X, double Y) first, (double X, double Y) second) =>
            Math.Sqrt(
                Math.Pow(second.X - first.X, 2) + Math.Pow(second.Y - first.Y, 2)
            );

        private static (double X, double Y) PointAlong(
            (double X, double Y) origin,
            (double X, double Y) toward,
            double distance
        )
        {
            var dx = toward.X - origin.X;
            var dy = toward.Y - origin.Y;
            var length = Math.Sqrt(dx * dx + dy * dy);

            return length == 0 ? origin : (origin.X + dx / length * distance, origin.Y + dy / length * distance);
        }

        private Dictionary<string, string> TargetPatch(string target, string? role)
        {
            Dictionary<string, string> result = new(StringComparer.Ordinal);

            if (theme.Defaults.TryGetValue(target, out var defaults))
            {
                foreach (var item in defaults)
                {
                    result[item.Key] = item.Value;
                }
            }

            ApplyStyleRole(role, target, result);
            return result;
        }

        private static double ParseDisplayNumber(string? raw, double fallback) =>
            raw is not null
                && double.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                && double.IsFinite(value)
                ? value
                : fallback;

        private List<(double X, double Y)> RouteConnection(
            GraphicConnection edge,
            (double X, double Y) source,
            (double X, double Y) target,
            IReadOnlyList<(double X, double Y)> via
        )
        {
            if (edge.Source != edge.Target && source == target)
            {
                Warn(
                    edge.Line,
                    "YADG-GRAPHIC-WARN-004",
                    $"Connection '{edge.Id}' joins distinct endpoint identities at the same coordinates; both identities remain distinct."
                );
            }

            var sourceNormal = EndpointOutwardNormal(edge.Source);
            var targetNormal = EndpointOutwardNormal(edge.Target);
            var stub = RouteSetting("stub-length", 8);
            var straight = edge.Attributes.GetValueOrDefault("route") == "straight";
            var strokeWidth = ConnectionStrokeWidth(edge);

            var sourceStubLength = straight || sourceNormal is null ? 0 : stub;
            var targetStubLength = straight || targetNormal is null ? 0 : stub;

            if (sourceNormal is { } sourceDirection
                && targetNormal is { } targetDirection
                && sourceDirection.X * targetDirection.X + sourceDirection.Y * targetDirection.Y <= -1
                && !straight)
            {
                var separation = (target.X - source.X) * sourceDirection.X
                    + (target.Y - source.Y) * sourceDirection.Y;

                if (separation > 0)
                {
                    sourceStubLength = Math.Min(sourceStubLength, separation / 2);
                    targetStubLength = Math.Min(targetStubLength, separation / 2);
                }
            }

            if (!straight && via.Count > 0)
            {
                if (sourceNormal is { } sourceOutward)
                {
                    var firstWaypointDistance = (via[0].X - source.X) * sourceOutward.X
                        + (via[0].Y - source.Y) * sourceOutward.Y;

                    if (firstWaypointDistance > 0)
                    {
                        sourceStubLength = Math.Min(sourceStubLength, firstWaypointDistance);
                    }
                }

                if (targetNormal is { } targetOutward)
                {
                    var lastWaypointDistance = (via[^1].X - target.X) * targetOutward.X
                        + (via[^1].Y - target.Y) * targetOutward.Y;

                    if (lastWaypointDistance > 0)
                    {
                        targetStubLength = Math.Min(targetStubLength, lastWaypointDistance);
                    }
                }
            }

            var sourceStub = sourceNormal is { } sn
                ? (source.X + sn.X * sourceStubLength, source.Y + sn.Y * sourceStubLength)
                : source;

            var targetStub = targetNormal is { } tn
                ? (target.X + tn.X * targetStubLength, target.Y + tn.Y * targetStubLength)
                : target;

            var stops = new[] { sourceStub }.Concat(via).Append(targetStub).ToArray();
            var chosen = new List<(double X, double Y)> { source };

            if (sourceStub != source)
            {
                chosen.Add(sourceStub);
            }

            if (via.Count == 0)
            {
                var candidates = straight
                    ? new List<List<(double X, double Y)>> { new() { sourceStub, targetStub } }
                    : RouteCandidates(sourceStub, targetStub);

                List<(double X, double Y)>? bestPoints = null;
                (int Violations, int Reversals, int Obstacles, double Length, int Bends, int Candidate) bestScore = default;
                var directEligible = !straight && DirectCompatible(sourceNormal, targetNormal, source, target);

                void Consider(IReadOnlyList<(double X, double Y)> route, int candidateIndex)
                {
                    var points = NormalizeRoute(route.ToList());

                    var score = RouteScore(
                        points,
                        sourceNormal,
                        targetNormal,
                        candidateIndex,
                        edge,
                        strokeWidth,
                        final: true
                    );

                    if (bestPoints is null || CompareRouteScore(score, bestScore) < 0)
                    {
                        bestPoints = points;
                        bestScore = score;
                    }
                }

                if (directEligible)
                {
                    Consider([source, target], 0);
                }

                var prefix = chosen;

                foreach (var (candidate, index) in candidates.Select((candidate, index) => (candidate, index)))
                {
                    var route = prefix.Concat(candidate.Skip(1)).ToList();

                    if (route[^1] != target)
                    {
                        route.Add(target);
                    }

                    Consider(route, index + (directEligible ? 1 : 0));
                }

                chosen = bestPoints ?? [source, target];
            }
            else
            {
                for (var leg = 0; leg < stops.Length - 1; leg++)
                {
                    var from = stops[leg];
                    var to = stops[leg + 1];

                    var candidates = straight
                        ? new List<List<(double X, double Y)>> { new() { from, to } }
                        : RouteCandidates(from, to);

                    var finalLeg = leg == stops.Length - 2;

                    var best = candidates.Select(
                        (candidate, index) =>
                        {
                            var points = NormalizeRoute(chosen.Concat(candidate.Skip(1)).ToList(), via.ToHashSet());

                            if (finalLeg && points[^1] != target)
                            {
                                points.Add(target);
                            }

                            points = NormalizeRoute(points, via.ToHashSet());

                            return (Points: points, Score: RouteScore(
                                points,
                                sourceNormal,
                                targetNormal,
                                index,
                                edge,
                                strokeWidth,
                                final: finalLeg
                            ));
                        }
                    ).OrderBy(
                        item => item.Score
                    ).First();

                    chosen = best.Points;
                }
            }

            chosen = NormalizeRoute(chosen, via.ToHashSet());

            if (chosen.Count < 2 || IsDegenerateLoop(chosen))
            {
                var normal = sourceNormal ?? (1d, 0d);
                var length = RouteSetting("loop-size", 16);
                var perpendicular = (-normal.Y, normal.X);

                List<(double X, double Y)> loop = [
                    source,
                    (source.X + normal.X * length, source.Y + normal.Y * length),
                    (source.X + (normal.X + perpendicular.Item1) * length, source.Y + (normal.Y + perpendicular.Item2) * length),
                    (source.X + perpendicular.Item1 * length, source.Y + perpendicular.Item2 * length),
                    source
                ];

                if (via.Count > 0)
                {
                    loop.RemoveAt(loop.Count - 1);
                    loop.AddRange(chosen);
                }

                chosen = loop;

                Warn(
                    edge.Line,
                    "YADG-GRAPHIC-WARN-004",
                    $"Connection '{edge.Id}' had coincident or retracing geometry; a visible square loop was added."
                );
            }

            var finalScore = RouteScore(
                chosen,
                sourceNormal,
                targetNormal,
                0,
                edge,
                strokeWidth,
                final: true
            );

            if (finalScore.Violations > 0 || finalScore.Reversals > 0)
            {
                Warn(
                    edge.Line,
                    "YADG-GRAPHIC-WARN-004",
                    $"Connection '{edge.Id}' retains a route with an endpoint-normal violation or immediate reversal; authored geometry was preserved."
                );
            }

            return chosen;
        }

        private static List<List<(double X, double Y)>> RouteCandidates((double X, double Y) from, (double X, double Y) to)
        {
            List<List<(double X, double Y)>> candidates = new();

            if (from.X == to.X || from.Y == to.Y)
            {
                candidates.Add([from, to]);
            }

            candidates.Add([from, (to.X, from.Y), to]);
            candidates.Add([from, (from.X, to.Y), to]);

            var midX = (from.X + to.X) / 2;
            var midY = (from.Y + to.Y) / 2;

            candidates.Add([from, (midX, from.Y), (midX, to.Y), to]);
            candidates.Add([from, (from.X, midY), (to.X, midY), to]);
            return candidates;
        }

        private static List<(double X, double Y)> NormalizeRoute(List<(double X, double Y)> points, IReadOnlySet<(double X, double Y)>? preserved = null)
        {
            List<(double X, double Y)> unique = new();

            foreach (var point in points)
            {
                if (unique.Count == 0 || unique[^1] != point)
                {
                    unique.Add(point);
                }
            }

            for (var i = 1; i < unique.Count - 1; i++)
            {
                var a = unique[i - 1];
                var b = unique[i];
                var c = unique[i + 1];

                if (preserved?.Contains(b) != true
                    && (
                        (
                            a.X == b.X
                            && b.X == c.X
                            && Math.Sign(b.Y - a.Y) == Math.Sign(c.Y - b.Y)
                        )
                        || (
                            a.Y == b.Y
                            && b.Y == c.Y
                            && Math.Sign(b.X - a.X) == Math.Sign(c.X - b.X)
                        )
                    ))
                {
                    unique.RemoveAt(i);
                    i--;
                }
            }

            return unique;
        }

        private static bool IsDegenerateLoop(IReadOnlyList<(double X, double Y)> points)
        {
            if (points.Count < 2)
            {
                return true;
            }

            if (points[0] != points[^1])
            {
                return false;
            }

            var all = points.Distinct().ToArray();
            List<((double X, double Y) Start, (double X, double Y) End)> residual = new();

            for (var index = 1; index < points.Count; index++)
            {
                var start = points[index - 1];
                var end = points[index];
                var dx = end.X - start.X;
                var dy = end.Y - start.Y;
                var lengthSquared = dx * dx + dy * dy;

                if (lengthSquared <= 1e-16)
                {
                    continue;
                }

                var split = all.Select(
                    point => (Point: point, T: ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / lengthSquared)
                )
                    .Where(
                        item => item.T >= 0
                            && item.T <= 1
                            && Math.Abs((item.Point.X - start.X) * dy - (item.Point.Y - start.Y) * dx) < 1e-8
                    )
                    .OrderBy(
                        item => item.T
                    ).Select(
                        item => item.Point
                    ).Distinct().ToArray();

                for (var segment = 1; segment < split.Length; segment++)
                {
                    var atom = (Start: split[segment - 1], End: split[segment]);

                    if (residual.Count > 0
                        && residual[^1].Start == atom.End
                        && residual[^1].End == atom.Start)
                    {
                        residual.RemoveAt(residual.Count - 1);
                    }
                    else
                    {
                        residual.Add(atom);
                    }
                }
            }

            return residual.Count == 0;
        }

        private bool DirectCompatible(
            (double X, double Y)? source,
            (double X, double Y)? target,
            (double X, double Y) a,
            (double X, double Y) b
        )
        {
            var delta = (X: b.X - a.X, Y: b.Y - a.Y);

            return (delta.X == 0 || delta.Y == 0)
                && NormalAllows(source, delta)
                && NormalAllows(target, (-delta.X, -delta.Y));
        }

        private static bool NormalAllows((double X, double Y)? normal, (double X, double Y) direction) =>
            normal is null || normal.Value.X * direction.X + normal.Value.Y * direction.Y >= 0;

        private (int Violations, int Reversals, int Obstacles, double Length, int Bends, int Candidate) RouteScore(
            IReadOnlyList<(double X, double Y)> points,
            (double X, double Y)? sourceNormal,
            (double X, double Y)? targetNormal,
            int candidate,
            GraphicConnection edge,
            double strokeWidth,
            bool final
        )
        {
            var violations = points.Count > 1
                && sourceNormal is { } start
                && start.X * (points[1].X - points[0].X) + start.Y * (points[1].Y - points[0].Y) < 0
                ? 1
                : 0;

            if (final
                && points.Count > 1
                && targetNormal is { } end
                && end.X * (points[^1].X - points[^2].X) + end.Y * (points[^1].Y - points[^2].Y) > 0)
            {
                violations++;
            }

            int reversals = 0;
            double length = 0d;
            int bends = 0;

            for (var i = 1; i < points.Count; i++)
            {
                var dx = points[i].X - points[i - 1].X;
                var dy = points[i].Y - points[i - 1].Y;

                length += Math.Abs(dx) + Math.Abs(dy);
            }

            for (var i = 1; i < points.Count - 1; i++)
            {
                var before = (X: points[i].X - points[i - 1].X, Y: points[i].Y - points[i - 1].Y);
                var after = (X: points[i + 1].X - points[i].X, Y: points[i + 1].Y - points[i].Y);

                if (before.X * after.X + before.Y * after.Y < 0)
                {
                    reversals++;
                }

                if ((before.X == 0) != (after.X == 0))
                {
                    bends++;
                }
            }

            var obstacles = RouteCollisions(points, edge, strokeWidth / 2).Count;

            return (violations, reversals, obstacles, length, bends, candidate);
        }

        private static int CompareRouteScore(
            (int Violations, int Reversals, int Obstacles, double Length, int Bends, int Candidate) left,
            (int Violations, int Reversals, int Obstacles, double Length, int Bends, int Candidate) right
        ) => left.CompareTo(right);

        private HashSet<string> RouteCollisions(
            IReadOnlyList<(double X, double Y)> points,
            GraphicConnection edge,
            double strokeHalfWidth
        )
        {
            HashSet<string> collisions = new(StringComparer.Ordinal);

            var selections = new[] { ResolveEndpointSelection(edge.Source), ResolveEndpointSelection(edge.Target) }
                .Where(
                    selection => selection is not null
                )
                .Cast<EndpointSelection>()
                .ToArray();

            HashSet<GraphicNode> strictAncestors = new();

            foreach (var selection in selections)
            {
                if (arrangedRoot is not null
                    && TryFindPath(arrangedRoot, selection.Owner.Node.Id!, out var path))
                {
                    foreach (var ancestor in path.Take(path.Count - 1))
                    {
                        strictAncestors.Add(ancestor.Node);
                    }
                }
            }

            List<ProtectedObstacle> obstacles = new();

            if (arrangedRoot is not null)
            {
                CollectProtectedObstacles(arrangedRoot, strictAncestors, selections, obstacles);
            }

            for (var index = 1; index < points.Count; index++)
            {
                foreach (var obstacle in obstacles)
                {
                    var padding = obstacle.IsSelectedEndpoint ? 0 : strokeHalfWidth;

                    if (SegmentEnters(
                        points[index - 1],
                        points[index],
                        obstacle.X,
                        obstacle.Y,
                        obstacle.Width,
                        obstacle.Height,
                        padding
                    ))
                    {
                        collisions.Add(obstacle.Identity);
                    }
                }
            }

            return collisions;
        }

        private EndpointSelection? ResolveEndpointSelection(string endpoint)
        {
            if (document.Declarations.OfType<GraphicJunction>().Any(junction => junction.Id == endpoint))
            {
                return null;
            }

            var parts = endpoint.Split('.', 2);

            if (!boxes.TryGetValue(parts[0], out var box))
            {
                return null;
            }

            var anchor = parts.Length == 2
                ? document.Declarations.OfType<GraphicAnchor>().FirstOrDefault(
                    candidate => candidate.Element == parts[0] && candidate.Name == parts[1]
                )
                : null;

            var bounds = (box.X, box.Y, box.Width, box.Height);

            var subregion = anchor is not null
                && (anchor.Attributes.ContainsKey("row") || anchor.Attributes.ContainsKey("key"));

            var cell = subregion && anchor!.Attributes.ContainsKey("column");

            if (anchor is not null && !TryAnchorBounds(box, anchor, out bounds))
            {
                return null;
            }

            return new(box, bounds, subregion, cell);
        }

        private static bool TryFindPath(
            Box current,
            string targetId,
            out List<Box> path
        )
        {
            List<Box> candidatePath = new();

            bool Visit(Box box)
            {
                candidatePath.Add(box);

                if (box.Node.Id == targetId)
                {
                    return true;
                }

                foreach (var child in box.Children)
                {
                    if (Visit(child))
                    {
                        return true;
                    }
                }

                candidatePath.RemoveAt(candidatePath.Count - 1);
                return false;
            }

            var found = Visit(current);

            path = found ? candidatePath : [];
            return found;
        }

        private void CollectProtectedObstacles(
            Box box,
            IReadOnlySet<GraphicNode> strictAncestors,
            IReadOnlyList<EndpointSelection> selections,
            List<ProtectedObstacle> obstacles
        )
        {
            var id = box.Node.Id ?? $"{box.Node.Kind} at line {source.OpeningLine + box.Node.Line}";
            var boxSelections = selections.Where(selection => ReferenceEquals(selection.Owner, box)).ToArray();

            var hasTableSubregion = box.Node.Kind == "table"
                && boxSelections.Any(selection => selection.IsTableSubregion);

            if (hasTableSubregion)
            {
                AddTableSubregionObstacles(box, id, boxSelections, obstacles);
                return;
            }

            if (!strictAncestors.Contains(box.Node) && IsProtectedContainer(box.Node))
            {
                var selected = boxSelections.Any(
                    selection => BoundsEqual(selection.Bounds, (box.X, box.Y, box.Width, box.Height))
                );

                obstacles.Add(new(id, box, box.X, box.Y, box.Width, box.Height, selected));
                return;
            }

            AddVisibleContentObstacles(box, id, boxSelections, obstacles);

            foreach (var child in box.Children)
            {
                CollectProtectedObstacles(child, strictAncestors, selections, obstacles);
            }
        }

        private bool IsProtectedContainer(GraphicNode node)
        {
            if (node.Kind == "spacer")
            {
                return false;
            }

            if (node.Kind is "card"
                or "table"
                or "shape"
                or "bar"
                or "icon")
            {
                return true;
            }

            return node.Attributes.TryGetValue("fill", out var fill) && fill != "none"
                || node.Attributes.TryGetValue("stroke", out var stroke) && stroke != "none";
        }

        private void AddTableSubregionObstacles(
            Box table,
            string id,
            IReadOnlyList<EndpointSelection> selections,
            List<ProtectedObstacle> obstacles
        )
        {
            var (tableX, ruleWidth) = TableContentOrigin(table);

            var cellMode = selections.Any(selection => selection.IsTableCell);
            int dataRow = 0;

            for (var rowIndex = 0; rowIndex < table.TableRows.Count; rowIndex++)
            {
                var row = table.TableRows[rowIndex];
                var rowLabel = row.Block.Header ? "header" : (++dataRow).ToString(CultureInfo.InvariantCulture);
                var rowWidth = row.ColumnWidths.Sum() + ruleWidth * Math.Max(0, row.ColumnWidths.Length - 1);

                if (!cellMode)
                {
                    var selected = selections.Any(
                        selection => BoundsEqual(
                            selection.Bounds,
                            (tableX, row.Y, rowWidth, row.Height)
                        )
                    );

                    obstacles.Add(new($"{id} row {rowLabel}", table, tableX, row.Y, rowWidth, row.Height, selected));
                    continue;
                }

                var cellX = tableX;

                for (var column = 0; column < row.ColumnWidths.Length; column++)
                {
                    var cellWidth = row.ColumnWidths[column];
                    var rowBounds = (tableX, row.Y, rowWidth, row.Height);
                    var cellBounds = (cellX, row.Y, cellWidth, row.Height);

                    var selected = selections.Any(
                        selection => selection.IsTableCell
                            ? BoundsEqual(selection.Bounds, cellBounds)
                            : BoundsEqual(selection.Bounds, rowBounds)
                    );

                    obstacles.Add(
                        new(
                            $"{id} row {rowLabel} cell {column + 1}",
                            table,
                            cellX,
                            row.Y,
                            cellWidth,
                            row.Height,
                            selected
                        )
                    );

                    cellX += cellWidth + ruleWidth;
                }
            }
        }

        private (double X, double RuleWidth) TableContentOrigin(Box table)
        {
            var (_, _, _, frameLeft) = Padding(table.Node.Attributes, "padding", 0);

            var frameStroke = table.Node.Attributes.GetValueOrDefault("stroke") == "none"
                ? 0
                : Number(table.Node.Attributes, "stroke-width", 1);

            return (table.X + frameLeft + frameStroke, Number(table.Node.Attributes, "rule-width", 1));
        }

        private void AddVisibleContentObstacles(
            Box box,
            string identity,
            IReadOnlyList<EndpointSelection> selections,
            List<ProtectedObstacle> obstacles
        )
        {
            if (box.Node.Kind == "table")
            {
                var selected = selections.Any(
                    selection => BoundsEqual(
                        selection.Bounds,
                        (box.X, box.Y, box.Width, box.Height)
                    )
                );

                obstacles.Add(new(identity, box, box.X, box.Y, box.Width, box.Height, selected));
                return;
            }

            var (_, right, bottom, left) = Padding(
                box.Node.Attributes,
                "padding",
                box.Node.Kind == "card"
                    ? 16
                    : box.Node.Kind == "shape"
                        ? 8
                        : 0
            );

            var strokeWidth = box.Node.Attributes.GetValueOrDefault("stroke") == "none"
                ? 0
                : Number(
                    box.Node.Attributes,
                    "stroke-width",
                    box.Node.Kind is "card" or "shape"
                        ? 1
                        : 0
                );

            foreach (var (lineX, baseline, line) in box.Lines)
            {
                if (line is null)
                {
                    var x = box.X + left + strokeWidth;
                    var y = baseline - .5;
                    var width = Math.Max(0, box.Width - left - right - 2 * strokeWidth);

                    obstacles.Add(new($"{identity} divider", box, x, y, width, 1, false));
                }
                else if (line.ReservedWidth > 0)
                {
                    var height = Math.Max(1, line.Height);

                    obstacles.Add(
                        new(
                            $"{identity} text at line {source.OpeningLine + box.Node.Line}",
                            box,
                            lineX + line.EdgeInset,
                            baseline - line.BaselineOffset,
                            line.ReservedWidth,
                            height,
                            false
                        )
                    );
                }
            }

            if (box.TableRows.Count > 0)
            {
                var (tableX, ruleWidth) = TableContentOrigin(box);

                int dataRow = 0;

                foreach (var row in box.TableRows)
                {
                    var rowLabel = row.Block.Header ? "header" : (++dataRow).ToString(CultureInfo.InvariantCulture);
                    var cellX = tableX;

                    for (var column = 0; column < row.ColumnWidths.Length; column++)
                    {
                        var cellWidth = row.ColumnWidths[column];

                        obstacles.Add(
                            new(
                                $"{identity} row {rowLabel} cell {column + 1}",
                                box,
                                cellX,
                                row.Y,
                                cellWidth,
                                row.Height,
                                false
                            )
                        );

                        cellX += cellWidth + ruleWidth;
                    }
                }
            }
        }

        private static bool BoundsEqual(
            (double X, double Y, double Width, double Height) left,
            (double X, double Y, double Width, double Height) right
        ) =>
            Math.Abs(left.X - right.X) < 1e-8
                && Math.Abs(left.Y - right.Y) < 1e-8
                && Math.Abs(left.Width - right.Width) < 1e-8
                && Math.Abs(left.Height - right.Height) < 1e-8;

        private static bool SegmentEnters(
            (double X, double Y) start,
            (double X, double Y) end,
            double x,
            double y,
            double width,
            double height,
            double padding
        )
        {
            const double tolerance = 1e-8;
            var left = x - padding + tolerance;
            var right = x + width + padding - tolerance;
            var top = y - padding + tolerance;
            var bottom = y + height + padding - tolerance;

            if (right <= left || bottom <= top)
            {
                return false;
            }

            double enter = 0d;
            double exit = 1d;

            static bool Clip(
                double origin,
                double delta,
                double minimum,
                double maximum,
                ref double enter,
                ref double exit
            )
            {
                if (Math.Abs(delta) < 1e-12)
                {
                    return origin > minimum && origin < maximum;
                }

                var first = (minimum - origin) / delta;
                var second = (maximum - origin) / delta;

                enter = Math.Max(enter, Math.Min(first, second));
                exit = Math.Min(exit, Math.Max(first, second));
                return exit - enter > 1e-12;
            }

            return Clip(start.X, end.X - start.X, left, right, ref enter, ref exit)
                && Clip(start.Y, end.Y - start.Y, top, bottom, ref enter, ref exit)
                && exit - enter > 1e-12;
        }

        private (double X, double Y)? EndpointOutwardNormal(string endpoint)
        {
            if (document.Declarations.OfType<GraphicJunction>().Any(candidate => candidate.Id == endpoint))
            {
                return null;
            }

            var parts = endpoint.Split('.', 2);

            var declared = document.Declarations.OfType<GraphicAnchor>().FirstOrDefault(
                anchor => anchor.Element == parts[0] && anchor.Name == (parts.Length == 2 ? parts[1] : "right")
            );

            var side = declared?.Attributes.GetValueOrDefault("side") ?? (parts.Length == 2 ? parts[1] : "right");

            return side switch
            {
                "top" => (0, -1),
                "bottom" => (0, 1),
                "left" => (-1, 0),
                "right" => (1, 0),
                _ => null
            };
        }

        private VisualBounds? DrawMarker(
            (double X, double Y) tip,
            (double X, double Y) toward,
            ResolvedMarker marker,
            string color,
            int line,
            XElement parent
        )
        {
            var kind = marker.Kind;

            if (kind == "none")
            {
                return null;
            }

            var dx = tip.X - toward.X;
            var dy = tip.Y - toward.Y;
            var length = Math.Sqrt(dx * dx + dy * dy);

            if (length <= 0)
            {
                Warn(line, "YADG-GRAPHIC-WARN-004", $"A {kind} marker had no terminal segment and was omitted.");
                return null;
            }

            var ux = dx / length;
            var uy = dy / length;
            var markerLength = marker.Length;
            var halfWidth = marker.Width / 2;

            var basePoint = (X: tip.X - ux * markerLength, Y: tip.Y - uy * markerLength);
            var px = -uy * halfWidth;
            var py = ux * halfWidth;
            var open = kind.StartsWith("open-", StringComparison.Ordinal);
            var fill = open ? "none" : color;
            XElement shape;
            VisualBounds bounds;

            if (kind is "arrow" or "open-arrow")
            {
                var d = open
                    ? $"M {F(basePoint.X + px)} {F(basePoint.Y + py)} L {F(tip.X)} {F(tip.Y)} L {F(basePoint.X - px)} {F(
                        basePoint.Y - py
                    )}"
                    : $"M {F(tip.X)} {F(tip.Y)} L {F(basePoint.X + px)} {F(basePoint.Y + py)} L {F(basePoint.X - px)} {F(
                        basePoint.Y - py
                    )} Z";

                shape = new XElement(
                    Svg + "path",
                    new XAttribute("d", d),
                    new XAttribute("fill", fill),
                    new XAttribute("stroke", color),
                    new XAttribute("stroke-width", "1.5")
                );

                bounds = PolylineStrokeBounds(
                    [(basePoint.X + px, basePoint.Y + py), tip, (basePoint.X - px, basePoint.Y - py)],
                    1.5,
                    closed: kind == "arrow"
                );
            }
            else if (kind is "diamond" or "open-diamond")
            {
                var back = (X: tip.X - ux * markerLength, Y: tip.Y - uy * markerLength);
                var center = (X: tip.X - ux * markerLength / 2, Y: tip.Y - uy * markerLength / 2);

                shape = new XElement(
                    Svg + "path",
                    new XAttribute(
                        "d",
                        $"M {F(tip.X)} {F(tip.Y)} L {F(center.X + px)} {F(center.Y + py)} L {F(back.X)} {F(back.Y)} L {F(
                            center.X - px
                        )} {F(center.Y - py)} Z"
                    ),
                    new XAttribute("fill", fill),
                    new XAttribute("stroke", color),
                    new XAttribute("stroke-width", "1.5")
                );

                bounds = PolylineStrokeBounds(
                    [tip, (center.X + px, center.Y + py), back, (center.X - px, center.Y - py)],
                    1.5,
                    closed: true
                );
            }
            else
            {
                var radius = marker.Width / 2;
                var center = (X: tip.X - ux * radius, Y: tip.Y - uy * radius);

                shape = new XElement(
                    Svg + "circle",
                    new XAttribute("cx", F(center.X)),
                    new XAttribute("cy", F(center.Y)),
                    new XAttribute("r", F(radius)),
                    new XAttribute("fill", fill),
                    new XAttribute("stroke", color),
                    new XAttribute("stroke-width", "1")
                );

                bounds = new(center.X - radius - .5, center.Y - radius - .5, 2 * radius + 1, 2 * radius + 1);
                parent.Add(shape);
                return bounds;
            }

            parent.Add(shape);
            return bounds;
        }

        private static VisualBounds PathStrokeBounds(
            IReadOnlyList<(double X, double Y)> points,
            double strokeWidth
        ) => PolylineStrokeBounds(points, strokeWidth, closed: false);

        private static VisualBounds PolylineStrokeBounds(
            IReadOnlyList<(double X, double Y)> points,
            double strokeWidth,
            bool closed
        )
        {
            if (points.Count == 0)
            {
                return new(0, 0, 0, 0);
            }

            var half = strokeWidth / 2;
            List<(double X, double Y)> painted = new(points);

            List<((double X, double Y) Start, (double X, double Y) End)> segments = points.Zip(
                points.Skip(1),
                (start, end) => (start, end)
            ).ToList();

            if (closed && points.Count > 2)
            {
                segments.Add((points[^1], points[0]));
            }

            foreach (var (start, end) in segments)
            {
                var dx = end.X - start.X;
                var dy = end.Y - start.Y;
                var length = Distance(start, end);

                if (length <= 1e-12)
                {
                    continue;
                }

                var nx = -dy / length * half;
                var ny = dx / length * half;

                painted.Add((start.X + nx, start.Y + ny));
                painted.Add((start.X - nx, start.Y - ny));
                painted.Add((end.X + nx, end.Y + ny));
                painted.Add((end.X - nx, end.Y - ny));
            }

            var firstVertex = closed ? 0 : 1;
            var lastVertex = closed ? points.Count : points.Count - 1;

            for (var index = firstVertex; index < lastVertex; index++)
            {
                var previous = points[(index - 1 + points.Count) % points.Count];
                var current = points[index];
                var next = points[(index + 1) % points.Count];
                var beforeLength = Distance(previous, current);
                var afterLength = Distance(current, next);

                if (beforeLength <= 1e-12 || afterLength <= 1e-12)
                {
                    continue;
                }

                var before = ((current.X - previous.X) / beforeLength, (current.Y - previous.Y) / beforeLength);
                var after = ((next.X - current.X) / afterLength, (next.Y - current.Y) / afterLength);
                var beforeNormal = (-before.Item2, before.Item1);
                var afterNormal = (-after.Item2, after.Item1);
                var sum = (X: beforeNormal.Item1 + afterNormal.Item1, Y: beforeNormal.Item2 + afterNormal.Item2);
                var sumLength = Math.Sqrt(sum.X * sum.X + sum.Y * sum.Y);

                if (sumLength <= 1e-12)
                {
                    continue;
                }

                var denominator = Math.Sqrt(
                    Math.Max(
                        1e-12,
                        (1 + before.Item1 * after.Item1 + before.Item2 * after.Item2) / 2
                    )
                );

                var miterLength = Math.Min(half / denominator, half * 4);
                var mx = sum.X / sumLength * miterLength;
                var my = sum.Y / sumLength * miterLength;

                painted.Add((current.X + mx, current.Y + my));
                painted.Add((current.X - mx, current.Y - my));
            }

            var minX = painted.Min(point => point.X);
            var minY = painted.Min(point => point.Y);
            var maxX = painted.Max(point => point.X);
            var maxY = painted.Max(point => point.Y);

            return new(minX, minY, maxX - minX, maxY - minY);
        }

        /// <summary>
        /// Adds the optional outer canvas inset after bounds recovery (M0027 B). A local root
        /// canvas-inset replaces the theme inset as a whole. Root arranged dimensions are not changed.
        /// </summary>
        private void ApplyCanvasInset()
        {
            var inset = document.Root.Attributes.ContainsKey("canvas-inset")
                ? Padding(document.Root.Attributes, "canvas-inset", 0)
                : (
                    Top: theme.CanvasInset[0],
                    Right: theme.CanvasInset[1],
                    Bottom: theme.CanvasInset[2],
                    Left: theme.CanvasInset[3]
                );

            var nextMinX = minX - inset.Left;
            var nextMinY = minY - inset.Top;
            var nextMaxX = maxX + inset.Right;
            var nextMaxY = maxY + inset.Bottom;

            if (!double.IsFinite(nextMinX)
                || !double.IsFinite(nextMinY)
                || !double.IsFinite(nextMaxX)
                || !double.IsFinite(nextMaxY))
            {
                Fatal(document.Root.Line, "Canvas inset produces a nonfinite canvas extent.");
                return;
            }

            minX = nextMinX;
            minY = nextMinY;
            maxX = nextMaxX;
            maxY = nextMaxY;
        }

        private void IncludeBounds(VisualBounds bounds)
        {
            minX = Math.Min(minX, bounds.X);
            minY = Math.Min(minY, bounds.Y);
            maxX = Math.Max(maxX, bounds.Right);
            maxY = Math.Max(maxY, bounds.Bottom);
        }

        private bool ExceedsArrangedRoot(VisualBounds bounds)
        {
            if (arrangedRoot is null)
            {
                return false;
            }

            const double tolerance = 1e-8;

            return bounds.X < arrangedRoot.X - tolerance
                || bounds.Y < arrangedRoot.Y - tolerance
                || bounds.Right > arrangedRoot.X + arrangedRoot.Width + tolerance
                || bounds.Bottom > arrangedRoot.Y + arrangedRoot.Height + tolerance;
        }

        private List<PaintedGeometry> DrawNamedAnchors(XElement parent)
        {
            List<PaintedGeometry> painted = new();

            foreach (var anchor in document.Declarations.OfType<GraphicAnchor>())
            {
                if (!TryEndpoint(anchor.Element + "." + anchor.Name, out var point))
                {
                    continue;
                }

                var side = anchor.Attributes.GetValueOrDefault("side", "right");
                var normal = EndpointOutwardNormal(anchor.Element + "." + anchor.Name) ?? (1d, 0d);
                var patch = TargetPatch("anchor", anchor.Attributes.GetValueOrDefault("style"));
                var anchorColor = patch.TryGetValue("fill", out var fill) ? fill : patch.GetValueOrDefault("color");
                var color = theme.Color(anchorColor, theme.Palette["connector"]);

                if (anchor.Attributes.GetValueOrDefault("mark") == "dot")
                {
                    var radius = RouteSetting("point-radius", 3);

                    parent.Add(
                        new XElement(
                            Svg + "circle",
                            new XAttribute("cx", F(point.X)),
                            new XAttribute("cy", F(point.Y)),
                            new XAttribute("r", F(radius)),
                            new XAttribute("fill", color)
                        )
                    );

                    VisualBounds markBounds = new(
                        point.X - radius,
                        point.Y - radius,
                        2 * radius,
                        2 * radius
                    );

                    IncludeBounds(markBounds);

                    painted.Add(
                        new(
                            $"port mark {anchor.Element}.{anchor.Name}",
                            "port mark",
                            markBounds,
                            null,
                            anchor.Element,
                            Line: anchor.Line
                        )
                    );
                }

                if (anchor.Attributes.TryGetValue("label", out var label))
                {
                    var size = ParseDisplayNumber(patch.GetValueOrDefault("font-size"), theme.FontSize);
                    var width = MeasureText(label, size);
                    var height = size * theme.LineHeight;
                    var gap = RouteSetting("port-label-gap", 5);
                    var tangent = side is "top" or "bottom" ? (X: 1d, Y: 0d) : (X: 0d, Y: 1d);
                    var normalExtent = Math.Abs(normal.X) * width / 2 + Math.Abs(normal.Y) * height / 2;
                    var tangentExtent = Math.Abs(tangent.X) * width / 2 + Math.Abs(tangent.Y) * height / 2;

                    var markClearance = anchor.Attributes.GetValueOrDefault("mark") == "dot"
                        ? RouteSetting("point-radius", 3)
                        : 0;

                    var x = point.X + normal.X * (gap + normalExtent + markClearance)
                        + tangent.X * (tangentExtent + gap + markClearance);

                    var y = point.Y + normal.Y * (gap + normalExtent + markClearance)
                        + tangent.Y * (tangentExtent + gap + markClearance);

                    var textX = x - width / 2;
                    var baseline = y + height / 2 - size * .8;

                    parent.Add(
                        new XElement(
                            Svg + "text",
                            new XAttribute("x", F(textX)),
                            new XAttribute("y", F(baseline)),
                            new XAttribute("font-size", F(size)),
                            new XAttribute("fill", theme.Color(patch.GetValueOrDefault("color"), theme.Palette["text"])),
                            label
                        )
                    );

                    VisualBounds labelBounds = new(textX, y - height / 2, width, height);

                    IncludeBounds(labelBounds);

                    painted.Add(
                        new(
                            $"port label {anchor.Element}.{anchor.Name}",
                            "port label",
                            labelBounds,
                            null,
                            anchor.Element,
                            Line: anchor.Line
                        )
                    );
                }
            }

            return painted;
        }

        private VisualBounds? DrawConnectionLabel(
            IReadOnlyList<(double X, double Y)> points,
            string label,
            IReadOnlyDictionary<string, string> attributes,
            XElement parent
        )
        {
            if (points.Count < 2)
            {
                return null;
            }

            var lengths = points.Zip(
                points.Skip(1),
                (a, b) => Math.Sqrt(
                    Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2)
                )
            ).ToArray();

            var total = lengths.Sum();

            if (total <= 0)
            {
                return null;
            }

            var fraction = Math.Clamp(Percentage(attributes.GetValueOrDefault("label-at"), 50) / 100, 0, 1);
            var distance = total * fraction;

            for (var index = 0; index < lengths.Length; index++)
            {
                if (distance > lengths[index]
                    || distance == lengths[index] && index < lengths.Length - 1)
                {
                    distance -= lengths[index];
                    continue;
                }

                var start = points[index];
                var end = points[index + 1];
                var length = lengths[index];
                var ratio = length == 0 ? 0 : distance / length;
                var x = start.X + (end.X - start.X) * ratio;
                var y = start.Y + (end.Y - start.Y) * ratio;
                var size = ParseDisplayNumber(attributes.GetValueOrDefault("font-size"), 12);
                var width = MeasureText(label, size);
                var height = size * theme.LineHeight;
                var dx = length == 0 ? 0 : (end.X - start.X) / length;
                var dy = length == 0 ? 0 : (end.Y - start.Y) / length;
                var side = attributes.GetValueOrDefault("label-side", "left");
                var nx = side == "right" ? -dy : dy;
                var ny = side == "right" ? dx : -dx;
                var extent = Math.Abs(nx) * width / 2 + Math.Abs(ny) * height / 2;

                var offset = ParseDisplayNumber(
                    attributes.GetValueOrDefault("label-offset"),
                    RouteSetting("label-offset", 6)
                );

                var cx = x + nx * (offset + extent);
                var cy = y + ny * (offset + extent);
                var textX = cx - width / 2;
                var baseline = cy + height / 2 - size * .8;

                parent.Add(
                    new XElement(
                        Svg + "text",
                        new XAttribute("x", F(textX)),
                        new XAttribute("y", F(baseline)),
                        new XAttribute("font-size", F(size)),
                        new XAttribute(
                            "fill",
                            theme.Color(attributes.GetValueOrDefault("color"), theme.Palette["text"])
                        ),
                        label
                    )
                );

                VisualBounds labelBounds = new(textX, cy - height / 2, width, height);

                IncludeBounds(labelBounds);
                return labelBounds;
            }

            return null;
        }

        private (double X, double Y) EndpointNormal(string endpoint)
        {
            var side = endpoint.Split('.', 2).LastOrDefault() ?? "right";

            return side switch
            {
                "top" => (0, -1),
                "bottom" => (0, 1),
                "left" => (-1, 0),
                _ => (1, 0)
            };
        }

        private bool TryEndpoint(string endpoint, out (double X, double Y) point)
        {
            var parts = endpoint.Split('.', 2);

            var junction = document.Declarations.OfType<GraphicJunction>().FirstOrDefault(
                candidate => candidate.Id == parts[0]
            );

            if (junction is not null)
            {
                if (!TryRelativeAxis(junction.Attributes.GetValueOrDefault("x"), true, out var x)
                    || !TryRelativeAxis(junction.Attributes.GetValueOrDefault("y"), false, out var y))
                {
                    point = default;
                    return false;
                }

                point = (x + Number(junction.Attributes, "dx", 0), y + Number(junction.Attributes, "dy", 0));
                return true;
            }

            if (!boxes.TryGetValue(parts[0], out var box))
            {
                point = default;
                return false;
            }

            var side = parts.Length == 2 ? parts[1] : "right";

            var declared = document.Declarations.OfType<GraphicAnchor>().FirstOrDefault(
                anchor => anchor.Element == parts[0] && anchor.Name == side
            );

            if (declared is not null)
            {
                var declaredSide = declared.Attributes.GetValueOrDefault("side", "right");

                if (!TryAnchorBounds(box, declared, out var bounds))
                {
                    point = default;
                    return false;
                }

                if (declared.Attributes.TryGetValue("align-to", out var alignTo)
                    && TryEndpoint(alignTo, out var aligned))
                {
                    var desired = declaredSide is "top" or "bottom" ? aligned.X : aligned.Y;
                    var lower = declaredSide is "top" or "bottom" ? bounds.X : bounds.Y;
                    var upper = lower + (declaredSide is "top" or "bottom" ? bounds.Width : bounds.Height);
                    var projected = Math.Clamp(desired, lower, upper);

                    if (Math.Abs(projected - desired) > 1e-8)
                    {
                        Warn(
                            declared.Line,
                            "YADG-GRAPHIC-WARN-001",
                            $"Anchor align-to projection {desired} was clamped to {projected} on {declaredSide}."
                        );
                    }

                    point = declaredSide switch
                    {
                        "top" => (projected, bounds.Y),
                        "bottom" => (projected, bounds.Y + bounds.Height),
                        "left" => (bounds.X, projected),
                        _ => (bounds.X + bounds.Width, projected)
                    };
                }
                else
                {
                    var offset = Percentage(declared.Attributes.GetValueOrDefault("offset"), 50) / 100;

                    point = declaredSide switch
                    {
                        "top" => (bounds.X + bounds.Width * offset, bounds.Y),
                        "bottom" => (bounds.X + bounds.Width * offset, bounds.Y + bounds.Height),
                        "left" => (bounds.X, bounds.Y + bounds.Height * offset),
                        "right" => (bounds.X + bounds.Width, bounds.Y + bounds.Height * offset),
                        _ => (bounds.X + bounds.Width, bounds.Y + bounds.Height / 2),
                    };
                }

                if (box.Node.Kind == "shape")
                {
                    point = ShapeBoundary(box, declaredSide, point);
                }

                return true;
            }

            point = side switch
            {
                "top" => (box.X + box.Width / 2, box.Y),
                "bottom" => (box.X + box.Width / 2, box.Y + box.Height),
                "left" => (box.X, box.Y + box.Height / 2),
                _ => (box.X + box.Width, box.Y + box.Height / 2)
            };

            if (box.Node.Kind == "shape")
            {
                point = ShapeBoundary(box, side, point);
            }

            return true;
        }

        private static (double X, double Y) ShapeBoundary(
            Box box,
            string side,
            (double X, double Y) point
        )
        {
            var kind = box.Node.Attributes.GetValueOrDefault("kind");
            var cx = box.X + box.Width / 2;
            var cy = box.Y + box.Height / 2;

            if (kind is "circle" or "ellipse")
            {
                if (side is "top" or "bottom")
                {
                    var a = Math.Max(.001, box.Width / 2);
                    var b = Math.Max(.001, box.Height / 2);

                    var y = cy + (side == "top" ? -1 : 1) * b * Math.Sqrt(
                        Math.Max(0, 1 - Math.Pow((point.X - cx) / a, 2))
                    );

                    return (point.X, y);
                }
                else
                {
                    var a = Math.Max(.001, box.Width / 2);
                    var b = Math.Max(.001, box.Height / 2);

                    var x = cx + (side == "left" ? -1 : 1) * a * Math.Sqrt(
                        Math.Max(0, 1 - Math.Pow((point.Y - cy) / b, 2))
                    );

                    return (x, point.Y);
                }
            }

            if (kind == "diamond")
            {
                if (side is "top" or "bottom")
                {
                    var distance = Math.Abs(point.X - cx) / Math.Max(.001, box.Width / 2);

                    return (point.X, cy + (side == "top" ? -1 : 1) * box.Height / 2 * (1 - distance));
                }

                var verticalDistance = Math.Abs(point.Y - cy) / Math.Max(.001, box.Height / 2);

                return (cx + (side == "left" ? -1 : 1) * box.Width / 2 * (1 - verticalDistance), point.Y);
            }

            if (kind == "hexagon")
            {
                if (side is "top" or "bottom")
                {
                    var distance = Math.Max(0, Math.Abs(point.X - cx) - box.Width / 4) / Math.Max(.001, box.Width / 4);

                    return (point.X, cy + (side == "top" ? -1 : 1) * box.Height / 2 * (1 - Math.Min(1, distance)));
                }

                var verticalDistance = Math.Abs(point.Y - cy) / Math.Max(.001, box.Height / 2);

                return (cx + (side == "left" ? -1 : 1) * box.Width / 2 * (1 - verticalDistance / 2), point.Y);
            }

            return point;
        }

        private bool TryAnchorBounds(
            Box box,
            GraphicAnchor anchor,
            out (double X, double Y, double Width, double Height) bounds
        )
        {
            bounds = (box.X, box.Y, box.Width, box.Height);

            if (!anchor.Attributes.ContainsKey("row") && !anchor.Attributes.ContainsKey("key"))
            {
                return true;
            }

            if (box.Node.Kind != "table" || box.TableRows.Count == 0)
            {
                return false;
            }

            var rows = box.TableRows;
            int rowIndex;

            if (anchor.Attributes.TryGetValue("row", out var rowSelector))
            {
                if (rowSelector == "header")
                {
                    rowIndex = rows.FindIndex(row => row.Block.Header);
                }
                else
                {
                    var dataRows = rows.Select((row, index) => (row, index)).Where(item => !item.row.Block.Header).ToArray();
                    var dataIndex = int.Parse(rowSelector, CultureInfo.InvariantCulture) - 1;

                    rowIndex = dataIndex >= 0 && dataIndex < dataRows.Length ? dataRows[dataIndex].index : -1;
                }
            }
            else
            {
                var keyColumn = int.Parse(anchor.Attributes["key-column"], CultureInfo.InvariantCulture) - 1;
                var key = anchor.Attributes["key"].Trim();

                var matches = rows.Select((row, index) => (row, index)).Where(
                    item => !item.row.Block.Header
                        && keyColumn < item.row.Block.Cells!.Count
                        && string.Concat(
                            item.row.Block.Cells[keyColumn].Where(run => run.IconName is null).Select(run => run.Text)
                        ).Replace(
                            '\n',
                            ' '
                        ).Trim().Equals(
                            key,
                            StringComparison.Ordinal
                        )
                ).ToArray();

                if (matches.Length != 1)
                {
                    Fatal(
                        anchor.Line,
                        matches.Length == 0 ? $"Table key '{key}' was not found." : $"Table key '{key}' is ambiguous."
                    );

                    return false;
                }

                rowIndex = matches[0].index;
            }

            if (rowIndex < 0 || rowIndex >= rows.Count)
            {
                Fatal(anchor.Line, "Table anchor row is outside the arranged table.");
                return false;
            }

            var selected = rows[rowIndex];

            var (_, frameRight, _, frameLeft) = Padding(box.Node.Attributes, "padding", 0);

            var frameStroke = box.Node.Attributes.GetValueOrDefault("stroke") == "none"
                ? 0
                : Number(box.Node.Attributes, "stroke-width", 1);

            var tableX = box.X + frameLeft + frameStroke;
            var tableWidth = Math.Max(0, box.Width - frameLeft - frameRight - 2 * frameStroke);
            var columns = selected.Block.Cells!.Count;
            var rule = Number(box.Node.Attributes, "rule-width", 1);
            var cellWidth = Math.Max(0, (tableWidth - Math.Max(0, columns - 1) * rule) / columns);

            if (anchor.Attributes.TryGetValue("column", out var columnText))
            {
                var column = int.Parse(columnText, CultureInfo.InvariantCulture) - 1;

                if (column < 0 || column >= columns)
                {
                    Fatal(anchor.Line, "Table anchor column is outside the selected row.");
                    return false;
                }

                bounds = (tableX + column * (cellWidth + rule), selected.Y, cellWidth, selected.Height);
            }
            else
            {
                bounds = (tableX, selected.Y, tableWidth, selected.Height);
            }

            return true;
        }

        private bool TryRelativeAxis(
            string? reference,
            bool horizontal,
            out double value
        )
        {
            value = 0;

            if (string.IsNullOrWhiteSpace(reference))
            {
                return false;
            }

            var anchors = reference.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (anchors.Length is < 1 or > 2)
            {
                return false;
            }

            List<(double X, double Y)> points = new();

            foreach (var anchor in anchors)
            {
                if (!TryEndpoint(anchor, out var point))
                {
                    return false;
                }

                points.Add(point);
            }

            value = points.Average(point => horizontal ? point.X : point.Y);
            return double.IsFinite(value);
        }

        private List<TextBlock> ParseBlocks(GraphicMarkdown block)
        {
            List<TextBlock> result = new();

            var builder = new MarkdownPipelineBuilder().UsePipeTables(
                new PipeTableOptions { RequireHeaderSeparator = true, UseHeaderForColumnCount = false }
            );

            builder.InlineParsers.Insert(0, new GraphicIconInlineParser());

            var pipeline = builder.Build();
            var ast = Markdown.Parse(block.Source, pipeline);

            foreach (var node in ast)
            {
                if (node is HeadingBlock heading)
                {
                    result.Add(new(heading.Level, ReadInline(heading.Inline)));
                }
                else if (node is ParagraphBlock paragraph)
                {
                    result.Add(new(0, ReadInline(paragraph.Inline)));
                }
                else if (node is ListBlock list)
                {
                    AppendList(list, 0, result, block.Line);
                }
                else if (node is ThematicBreakBlock)
                {
                    result.Add(new(0, [], true));
                }
                else if (node is Table table)
                {
                    var header = table.OfType<TableRow>().FirstOrDefault(row => row.IsHeader);
                    // PipeTableOptions.UseHeaderForColumnCount=false normalizes every row to the
                    // widest authored row. The header's populated AST cells preserve the actual
                    // declared width: authored empty cells still contain a paragraph, while
                    // Markdig's normalization padding cells are childless.
                    var declaredColumns = header?.OfType<TableCell>().Count(cell => cell.Any()) ?? 0;

                    if (declaredColumns == 0)
                    {
                        Fatal(block.Line + table.Line, "Graphic table must declare at least one header column.");
                        continue;
                    }

                    if (declaredColumns > table.ColumnDefinitions.Count)
                    {
                        Fatal(
                            block.Line + table.Line,
                            "Graphic table header exceeds Markdig's declared column definitions."
                        );

                        continue;
                    }

                    foreach (var row in table.OfType<TableRow>())
                    {
                        var sourceCells = row.OfType<TableCell>().ToArray();

                        if (row.IsHeader && sourceCells.Count(cell => cell.Any()) != declaredColumns)
                        {
                            Fatal(
                                block.Line + row.Line,
                                $"Graphic table header has {sourceCells.Count(cell => cell.Any())} authored cells; expected {declaredColumns}."
                            );
                        }

                        if (sourceCells.Length > declaredColumns)
                        {
                            Fatal(
                                block.Line + row.Line,
                                $"Graphic table row has excess authored cells beyond {declaredColumns}; excess authored cells are never discarded."
                            );
                        }

                        List<IReadOnlyList<TextRun>> cells = new();
                        int missing = 0;

                        foreach (var cell in sourceCells.Take(declaredColumns))
                        {
                            var cellParagraph = cell.OfType<ParagraphBlock>().FirstOrDefault();

                            if (!cell.Any())
                            {
                                missing++;
                            }

                            cells.Add(cellParagraph is null ? Array.Empty<TextRun>() : ReadInline(cellParagraph.Inline));
                        }

                        if (!row.IsHeader && sourceCells.Length < declaredColumns)
                        {
                            var absent = declaredColumns - cells.Count;

                            missing += absent;

                            cells.AddRange(
                                Enumerable.Range(0, absent).Select(_ => (IReadOnlyList<TextRun>)Array.Empty<TextRun>())
                            );
                        }

                        if (!row.IsHeader && missing > 0)
                        {
                            Warn(
                                block.Line + row.Line,
                                "YADG-GRAPHIC-WARN-001",
                                $"Data row is missing {missing} trailing cell(s); fallback: keep the row and display the cells as empty."
                            );
                        }

                        if (cells.Count > declaredColumns)
                        {
                            cells.RemoveRange(declaredColumns, cells.Count - declaredColumns);
                        }

                        var alignments = table.ColumnDefinitions.Select(
                            column => (column.Alignment?.ToString() ?? "left").ToLowerInvariant()
                        ).ToArray();

                        result.Add(new(0, [], Cells: cells, Header: row.IsHeader, Alignments: alignments));
                    }
                }
                else
                {
                    Fatal(block.Line + node.Line, $"Unsupported Markdown block '{node.GetType().Name}' in graphic.");
                }
            }

            return result;
        }

        private void AppendList(
            ListBlock list,
            int depth,
            List<TextBlock> output,
            int sourceLine
        )
        {
            if (depth >= 9)
            {
                Fatal(sourceLine, "Graphic lists are limited to nine nesting levels.");
                return;
            }

            var ordinal = int.TryParse(
                list.OrderedStart,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var start
            )
                ? start
                : 1;

            var items = list.OfType<ListItemBlock>().ToArray();
            var markers = items.Select((_, index) => list.IsOrdered ? $"{ordinal + index}." : "•").ToArray();

            var markerWidth = Math.Max(
                theme.ListIndent,
                markers.Select(marker => MeasureText(marker, theme.FontSize) + 6).DefaultIfEmpty(0).Max()
            );

            for (var itemIndex = 0; itemIndex < items.Length; itemIndex++)
            {
                var item = items[itemIndex];
                var blocks = item.ToArray();
                var paragraph = blocks.OfType<ParagraphBlock>().FirstOrDefault();

                if (paragraph is null)
                {
                    Fatal(sourceLine + item.Line, "Graphic list items require a paragraph.");
                    continue;
                }

                if (blocks.OfType<ParagraphBlock>().Skip(1).Any()
                    || blocks.Any(child => child is not ParagraphBlock and not ListBlock))
                {
                    Fatal(
                        sourceLine + item.Line,
                        "Graphic list items support one paragraph and optional nested lists only."
                    );
                }

                var marker = markers[itemIndex] + (list.IsOrdered ? " " : " ");

                output.Add(
                    new(
                        0,
                        ReadInline(paragraph.Inline),
                        ListLevel: depth,
                        ListMarker: marker,
                        ListMarkerWidth: markerWidth
                    )
                );

                foreach (var nested in blocks.OfType<ListBlock>())
                {
                    AppendList(nested, depth + 1, output, sourceLine + nested.Line);
                }
            }
        }

        private List<TextRun> ReadInline(ContainerInline? container)
        {
            List<TextRun> runs = new();

            for (var child = container?.FirstChild; child is not null; child = child.NextSibling)
            {
                switch (child)
                {
                    case GraphicIconInline icon:
                        runs.Add(new(string.Empty, IconName: icon.Name));
                        break;
                    case LiteralInline literal:
                        runs.Add(new(literal.Content.ToString()));
                        break;
                    case CodeInline code:
                        runs.Add(new(code.Content, Code: true));
                        break;
                    case EmphasisInline emphasis:
                        runs.AddRange(
                            ReadInline(emphasis).Select(
                                run => run with
                                {
                                    Bold = emphasis.DelimiterCount > 1 || run.Bold,
                                    Italic = emphasis.DelimiterCount == 1 || run.Italic
                                }
                            )
                        );

                        break;
                    case LineBreakInline br:
                        runs.Add(new(br.IsHard ? "\n" : " ", HardBreak: br.IsHard));
                        break;
                    case HtmlEntityInline entity:
                        runs.Add(new(entity.Transcoded.ToString()));
                        break;
                    case ContainerInline nested:
                        runs.AddRange(ReadInline(nested));
                        break;
                    default:
                        Fatal(0, $"Unsupported Markdown inline '{child.GetType().Name}' in graphic.");
                        break;
                }
            }

            return runs;
        }

        private List<TextLine> Wrap(
            IReadOnlyList<TextRun> runs,
            double width,
            double size
        )
=> Wrap(runs, width, size, "sans", "normal", "normal");

        private List<TextLine> Wrap(
            IReadOnlyList<TextRun> runs,
            double width,
            double size,
            string fontRole,
            string fontWeight,
            string fontStyle
        )
        {
            List<TextLine> result = new();
            List<TextRun> lineRuns = new();
            double lineWidth = 0d;
            List<TextRun> wordRuns = new();
            double wordWidth = 0d;
            bool pendingSpace = false;
            bool trailingHardBreak = false;
            var limit = Math.Max(1, width);
            var spaceWidth = MeasureRun(new TextRun(" "), size, fontRole, fontWeight, fontStyle);

            double Reserved(double raw) =>
                raw == 0 ? 0 : raw * (1 + theme.WidthAllowance) + 2 * theme.EdgeAllowanceEm * size;

            void FlushWord()
            {
                if (wordRuns.Count == 0)
                {
                    return;
                }

                var separator = pendingSpace && lineWidth > 0 ? spaceWidth : 0;

                if (lineWidth > 0 && Reserved(lineWidth + separator + wordWidth) > limit)
                {
                    PushLine();
                    separator = 0;
                }

                if (separator > 0)
                {
                    lineRuns.Add(new(" "));
                    lineWidth += separator;
                }

                lineRuns.AddRange(wordRuns);
                lineWidth += wordWidth;
                wordRuns.Clear();
                wordWidth = 0;
                pendingSpace = false;
                trailingHardBreak = false;
            }

            void PushLine()
            {
                var text = string.Concat(lineRuns.Select(run => run.IconName is null ? run.Text : string.Empty));
                double ascent = 0d;
                double descent = 0d;
                double lineGap = 0d;

                foreach (var run in lineRuns)
                {
                    if (run.IconName is not null)
                    {
                        var iconSize = run.IconSize > 0 ? run.IconSize : size;

                        ascent = Math.Max(ascent, iconSize * .82);
                        descent = Math.Max(descent, iconSize * .18);
                        continue;
                    }

                    foreach (var rune in run.Text.Normalize(NormalizationForm.FormC).EnumerateRunes())
                    {
                        var metrics = MeasureGlyph(rune, size, run, fontRole, fontWeight, fontStyle, 0);

                        ascent = Math.Max(ascent, metrics.Ascent);
                        descent = Math.Max(descent, metrics.Descent);
                        lineGap = Math.Max(lineGap, metrics.LineGap);
                    }
                }

                if (lineRuns.Count == 0)
                {
                    var metrics = GraphicResources.Measure(
                        new Rune('M'),
                        size,
                        fontRole == "mono",
                        fontWeight == "bold",
                        fontStyle == "italic"
                    );

                    ascent = metrics.Ascent;
                    descent = metrics.Descent;
                    lineGap = metrics.LineGap;
                }

                var lineHeight = Math.Max(ascent + descent + Math.Max(0, lineGap), theme.LineHeight * size);
                var baseline = ascent + (lineHeight - ascent - descent) / 2;
                var reservedWidth = Reserved(lineWidth);

                result.Add(
                    new(
                        lineHeight,
                        baseline,
                        reservedWidth,
                        reservedWidth == 0 ? 0 : theme.EdgeAllowanceEm * size,
                        text,
                        lineRuns.ToArray(),
                        size
                    )
                );

                lineRuns.Clear();
                lineWidth = 0;
            }

            foreach (var run in runs)
            {
                if (run.HardBreak)
                {
                    FlushWord();
                    PushLine();
                    trailingHardBreak = true;
                    pendingSpace = false;
                    continue;
                }

                if (run.IconName is not null)
                {
                    FlushWord();

                    TextRun iconWord = new(string.Empty, IconName: run.IconName);
                    var iconSize = run.IconSize > 0 ? run.IconSize : size;
                    var separator = pendingSpace && lineWidth > 0 ? spaceWidth : 0;

                    if (lineWidth > 0 && Reserved(lineWidth + separator + iconSize) > limit)
                    {
                        PushLine();
                        separator = 0;
                    }

                    if (separator > 0)
                    {
                        lineRuns.Add(new(" "));
                        lineWidth += separator;
                    }

                    lineRuns.Add(
                        iconWord with
                        {
                            IconSize = iconSize
                        }
                    );

                    lineWidth += iconSize;
                    pendingSpace = false;
                    trailingHardBreak = false;
                    continue;
                }

                var parts = run.Code ? [run.Text] : Regex.Split(run.Text, "(?<= )|(?= )", RegexOptions.CultureInvariant);

                foreach (var part in parts)
                {
                    if (part.Length == 0)
                    {
                        continue;
                    }

                    if (!run.Code && part.All(c => c is ' ' or '\t'))
                    {
                        FlushWord();
                        pendingSpace = true;
                        continue;
                    }

                    var piece = run with
                    {
                        Text = part
                    };

                    wordRuns.Add(piece);
                    wordWidth += MeasureRun(piece, size, fontRole, fontWeight, fontStyle);
                    trailingHardBreak = false;
                }
            }

            FlushWord();

            if (lineRuns.Count > 0
                || result.Count == 0
                || trailingHardBreak)
            {
                PushLine();
            }

            return result;
        }

        private double MeasureRun(
            TextRun run,
            double size,
            string fontRole = "sans",
            string fontWeight = "normal",
            string fontStyle = "normal"
        )
        {
            double width = 0d;

            foreach (var rune in run.Text.Normalize(NormalizationForm.FormC).EnumerateRunes())
            {
                width += MeasureGlyph(rune, size, run, fontRole, fontWeight, fontStyle, 0).Advance;
            }

            return width;
        }

        private (double Advance, double Ascent, double Descent, double LineGap) MeasureGlyph(
            Rune rune,
            double size,
            TextRun run,
            string fontRole,
            string fontWeight,
            string fontStyle,
            int line
        )
        {
            var mono = run.Code || fontRole == "mono";
            var bold = run.Bold || fontWeight == "bold";
            var italic = run.Italic || fontStyle == "italic";

            if (!GraphicResources.HasMetric(rune, mono, bold, italic) && unsupportedScalars.Add(rune.Value))
            {
                Warn(
                    line,
                    "YADG-GRAPHIC-WARN-002",
                    $"No pinned font metric exists for U+{rune.Value:X}; fallback: use one em for measurement while preserving the original text."
                );
            }

            return GraphicResources.Measure(rune, size, mono, bold, italic);
        }

        private double MeasureText(string text, double size) => MeasureRun(new(text), size);

        /// <summary>
        /// Parses a native waterfall or timeline body (exactly one Markdown pipe table) and stores its layout (M0027 D1/D2).
        /// Every malformed authored value is fatal; nothing is dropped or clipped.
        /// </summary>
        private void RegisterChart(GraphicNode node)
        {
            if (node.Content.Count != 1 || node.Content[0] is not GraphicMarkdown body)
            {
                Fatal(node.Line, $"{node.Kind} body must be exactly one Markdown pipe table.");
                return;
            }

            List<ChartError> errors = new();

            if (!GraphicChartTables.TryParse(body, out var table, errors) || table is null)
            {
                FatalChartErrors(errors);
                return;
            }

            var fontSize = Number(node.Attributes, "font-size", theme.FontSize);

            // Resolved chart typography: the inherited and local role, weight, style and colour the leaf paints with.
            // Measurement receives the same resolved properties, so measured widths are the painted widths.
            ChartTypography typography = new(
                node.Attributes.GetValueOrDefault("font-role", "sans"),
                node.Attributes.GetValueOrDefault("font-weight", "normal"),
                node.Attributes.GetValueOrDefault("font-style", "normal"),
                theme.Color(node.Attributes.GetValueOrDefault("color", "$text"), theme.Palette["text"])
            );

            Func<string, double, string, string, string, double> measure = (
                text,
                size,
                role,
                weight,
                style
            ) =>
                MeasureRun(new(text), size, role, weight, style);

            if (node.Kind == "waterfall")
            {
                if (!WaterfallChart.TryParse(
                    table,
                    node.Attributes.GetValueOrDefault("unit", string.Empty),
                    errors,
                    body.Line,
                    out var chart
                )
                    || chart is null)
                {
                    FatalChartErrors(errors);
                    return;
                }

                chartLayouts[node] = new WaterfallLayout(
                    chart,
                    measure,
                    theme.Palette,
                    fontSize,
                    theme.LineHeight,
                    typography
                );
            }
            else
            {
                if (!TimelineChart.TryParse(table, errors, body.Line, out var chart) || chart is null)
                {
                    FatalChartErrors(errors);
                    return;
                }

                chartLayouts[node] = new TimelineLayout(
                    chart,
                    measure,
                    theme.Palette,
                    fontSize,
                    theme.LineHeight,
                    typography
                );
            }
        }

        private void FatalChartErrors(IEnumerable<ChartError> errors)
        {
            foreach (var error in errors)
            {
                Fatal(error.Line, error.Message);
            }
        }

        private double ChartMinimumWidth(GraphicNode node) =>
            chartLayouts.TryGetValue(node, out var layout)
                ? layout switch
                {
                    WaterfallLayout waterfall => waterfall.MinimumWidth,
                    TimelineLayout timeline => timeline.MinimumWidth,
                    _ => 0,
                }
                : 0;

        private double ChartPreferredWidth(GraphicNode node) =>
            chartLayouts.TryGetValue(node, out var layout)
                ? layout switch
                {
                    WaterfallLayout waterfall => waterfall.PreferredWidth,
                    TimelineLayout timeline => timeline.PreferredWidth,
                    _ => 0,
                }
                : 0;

        private double ChartNaturalHeight(GraphicNode node, double width) =>
            chartLayouts.TryGetValue(node, out var layout)
                ? layout switch
                {
                    WaterfallLayout waterfall => waterfall.NaturalHeight(width),
                    TimelineLayout timeline => timeline.NaturalHeight(width),
                    _ => 0,
                }
                : 0;

        private void DrawChart(
            GraphicNode node,
            Box box,
            XElement parent
        )
        {
            if (!chartLayouts.TryGetValue(node, out var layout))
            {
                return;
            }

            switch (layout)
            {
                case WaterfallLayout waterfall:
                    foreach (var element in waterfall.Draw(box.X, box.Y, box.Width, box.Height))
                    {
                        parent.Add(element);
                    }

                    foreach (var warning in waterfall.Warnings)
                    {
                        Warn(node.Line, "YADG-GRAPHIC-WARN-010", warning);
                    }

                    AppendAccessible(waterfall.Description());
                    break;

                case TimelineLayout timeline:
                    foreach (var element in timeline.Draw(box.X, box.Y, box.Width, box.Height))
                    {
                        parent.Add(element);
                    }

                    AppendAccessible(timeline.Description());
                    break;
            }
        }

        private void AppendAccessible(string text)
=> accessibleText += (accessibleText.Length == 0 ? "" : " ") + text;

        private readonly Dictionary<GraphicNode, object> chartLayouts = new(ReferenceEqualityComparer.Instance);

        private static (double Top, double Right, double Bottom, double Left) Padding(
            IReadOnlyDictionary<string, string> attributes,
            string key,
            double fallback
        )
        {
            if (!attributes.TryGetValue(key, out var raw) || !TryParsePadding(raw, out var values))
            {
                return (fallback, fallback, fallback, fallback);
            }

            return values.Length switch
            {
                1 => (values[0], values[0], values[0], values[0]),
                2 => (values[0], values[1], values[0], values[1]),
                _ => (values[0], values[1], values[2], values[3]),
            };
        }

        private static (double Top, double Right, double Bottom, double Left) CellPadding(
            IReadOnlyDictionary<string, string> attributes,
            double vertical,
            double horizontal
        )
        {
            if (!attributes.TryGetValue("cell-padding", out var raw) || !TryParsePadding(raw, out var values))
            {
                return (vertical, horizontal, vertical, horizontal);
            }

            return values.Length switch
            {
                1 => (values[0], values[0], values[0], values[0]),
                2 => (values[0], values[1], values[0], values[1]),
                _ => (values[0], values[1], values[2], values[3]),
            };
        }

        private static bool TryParsePadding(string raw, out double[] values)
        {
            values = [];

            var tokens = raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (tokens.Length is not (
                1
                or 2
                or 4
            )
                || tokens.Any(token => !Regex.IsMatch(token, @"^\d+(?:\.\d+)?$", RegexOptions.CultureInvariant)))
            {
                return false;
            }

            values = tokens.Select(
                token => double.TryParse(
                    token,
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var value
                )
                    && double.IsFinite(value)
                    ? value
                    : double.NaN
            ).ToArray();

            return values.All(double.IsFinite);
        }

        private static int GridColumns(string value)
        {
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            {
                return Math.Clamp(count, 1, 64);
            }

            return Math.Max(1, value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
        }

        private static double Number(
            IReadOnlyDictionary<string, string> attrs,
            string key,
            double fallback
        )
        {
            if (!attrs.TryGetValue(key, out var value) || value is "auto")
            {
                return fallback;
            }

            return double.TryParse(
                value,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var number
            )
                && double.IsFinite(number)
                ? number
                : fallback;
        }

        private static double Percentage(string? value, double fallback) =>
            value is not null
                && value.EndsWith('%')
                && double.TryParse(
                    value[..^1],
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var parsed
                )
                && double.IsFinite(parsed)
                ? parsed
                : fallback;

        private static string F(double value)
        {
            if (!double.IsFinite(value))
            {
                throw new InvalidDataException("Graphics geometry contains a nonfinite coordinate.");
            }

            if (value == 0)
            {
                value = 0;
            }

            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private void Fatal(int line, string message)
        {
            Diagnostic diagnostic = new(
                "YADG-GRAPHIC-002",
                message,
                true,
                $"{source.SourcePath}:{source.OpeningLine + line}"
            );

            if (!diagnostics.Contains(diagnostic))
            {
                diagnostics.Add(diagnostic);
            }
        }

        private void Warn(
            int line,
            string code,
            string message
        )
        {
            Diagnostic diagnostic = new(code, message, false, $"{source.SourcePath}:{source.OpeningLine + line}");

            if (!diagnostics.Contains(diagnostic))
            {
                diagnostics.Add(diagnostic);
            }
        }
    }
}
