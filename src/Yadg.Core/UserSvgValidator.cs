using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Yadg.Core;

/// <summary>Validation for the deliberately narrow, passive SVG subset accepted from authors.</summary>
public static class UserSvgValidator
{
    public const int MaximumBytes = 2 * 1024 * 1024;
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static readonly HashSet<string> Elements = new(StringComparer.Ordinal)
    {
        "svg",
        "g",
        "defs",
        "title",
        "desc",
        "rect",
        "circle",
        "ellipse",
        "line",
        "polyline",
        "polygon",
        "path",
        "text",
        "tspan",
        "linearGradient",
        "radialGradient",
        "stop",
        "clipPath",
        "marker"
    };

    private static readonly HashSet<string> Attributes = new(StringComparer.Ordinal)
    {
        "id",
        "x",
        "y",
        "x1",
        "y1",
        "x2",
        "y2",
        "cx",
        "cy",
        "r",
        "rx",
        "ry",
        "fx",
        "fy",
        "fr",
        "width",
        "height",
        "viewBox",
        "preserveAspectRatio",
        "d",
        "points",
        "transform",
        "fill",
        "fill-opacity",
        "fill-rule",
        "stroke",
        "stroke-width",
        "stroke-opacity",
        "stroke-linecap",
        "stroke-linejoin",
        "stroke-miterlimit",
        "stroke-dasharray",
        "stroke-dashoffset",
        "opacity",
        "font-family",
        "font-size",
        "font-weight",
        "font-style",
        "text-anchor",
        "dominant-baseline",
        "alignment-baseline",
        "dx",
        "dy",
        "rotate",
        "textLength",
        "lengthAdjust",
        "offset",
        "stop-color",
        "stop-opacity",
        "gradientUnits",
        "gradientTransform",
        "spreadMethod",
        "clip-path",
        "clip-rule",
        "clipPathUnits",
        "marker-start",
        "marker-mid",
        "marker-end",
        "markerWidth",
        "markerHeight",
        "markerUnits",
        "refX",
        "refY",
        "orient",
        "overflow"
    };

    public static SvgValidationResult Validate(string svg)
    {
        if (Encoding.UTF8.GetByteCount(svg) > MaximumBytes)
        {
            return Invalid("SVG exceeds the 2 MiB limit");
        }

        var declaration = System.Text.RegularExpressions.Regex.Match(
            svg,
            "^\\uFEFF?\\s*<\\?xml\\s+[^?]*encoding\\s*=\\s*['\"](?<encoding>[^'\"]+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant
        );

        if (declaration.Success
            && !declaration.Groups["encoding"].Value.Equals("utf-8", StringComparison.OrdinalIgnoreCase))
            return Invalid("SVG XML declaration must specify UTF-8 encoding");

        XDocument doc;

        try
        {
            XmlReaderSettings settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaximumBytes
            };

            using var reader = XmlReader.Create(new StringReader(svg), settings);

            doc = XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            return Invalid($"SVG is not well-formed XML ({ex.Message})");
        }

        var root = doc.Root;

        if (root?.Name != Svg + "svg")
            return Invalid("root element must be SVG svg");

        if (doc.DescendantNodes().OfType<XProcessingInstruction>().Any())
            return Invalid("processing instructions are not permitted");

        var nodes = root.DescendantsAndSelf().ToArray();

        if (nodes.Length > 20_000)
            return Invalid("SVG exceeds 20,000 elements");

        Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (element, depth) in nodes.Select((e, i) => (e, Depth(e))))
        {
            if (depth > 64)
                return Invalid("SVG exceeds XML depth 64");

            if (element.Name.Namespace != Svg
                || !Elements.Contains(element.Name.LocalName)
                || (element != root && element.Name.LocalName == "svg"))
                return Invalid($"element '{element.Name.LocalName}' is unsupported");

            foreach (var attribute in element.Attributes())
            {
                if (attribute.IsNamespaceDeclaration)
                    continue;

                var name = attribute.Name.LocalName;

                if (attribute.Name.NamespaceName.Length != 0)
                {
                    if (attribute.Name.NamespaceName != XNamespace.Xml.NamespaceName || name is not ("space" or "lang"))
                        return Invalid($"namespaced attribute '{name}' is unsupported");
                }
                else if (!Attributes.Contains(name))
                    return Invalid($"attribute '{name}' is unsupported");

                var value = attribute.Value;

                if (value.Contains('\\')
                    || value.Contains("/*", StringComparison.Ordinal)
                    || System.Text.RegularExpressions.Regex.IsMatch(
                        value,
                        "(?:^|[^A-Za-z0-9+.-])[A-Za-z][A-Za-z0-9+.-]*:",
                        System.Text.RegularExpressions.RegexOptions.CultureInvariant
                    )
                    || value.Any(
                        c => char.IsControl(c)
                            && c is not (
                                '\t'
                                or '\n'
                                or '\r'
                            )
                    ))
                    return Invalid($"attribute '{name}' contains unsupported characters");

                if (name == "id")
                {
                    if (!System.Text.RegularExpressions.Regex.IsMatch(
                        value,
                        "^[A-Za-z_][A-Za-z0-9_.-]*$",
                        System.Text.RegularExpressions.RegexOptions.CultureInvariant
                    ))
                        return Invalid("SVG IDs must use the supported identifier syntax");

                    if (!ids.TryAdd(value, element.Name.LocalName))
                        return Invalid($"duplicate SVG ID '{value}'");
                }
            }
        }

        var dims = GeneratedSvgValidator.Validate(svg);

        if (!dims.IsValid)
            return dims;

        var readDims = DiagramForgeSvgValidator.ReadDimensions(root);

        if (readDims is null
            || readDims.Width > 16384
            || readDims.Height > 16384)
            return Invalid("SVG dimensions exceed the supported 16384 px limit");

        var vb = root.Attribute("viewBox")?.Value;

        if (vb is not null)
        {
            var nums = System.Text.RegularExpressions.Regex.Split(vb.Trim(), "[\\s,]+").Select(
                s => double.TryParse(
                    s,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var n
                )
                    ? n
                    : double.NaN
            ).ToArray();

            if (nums.Length != 4
                || nums.Any(n => !double.IsFinite(n) || Math.Abs(n) > 1_000_000)
                || nums[2] <= 0
                || nums[3] <= 0
                || nums[2] > 1_000_000
                || nums[3] > 1_000_000)
                return Invalid("SVG viewBox is outside the supported range");
        }

        foreach (var attr in nodes.SelectMany(e => e.Attributes()).Where(
            a => a.Name.LocalName is "fill"
                or "stroke"
                or "clip-path"
                or "marker-start"
                or "marker-mid"
                or "marker-end"
        ))
        {
            var v = attr.Value.Trim();
            var isPaint = attr.Name.LocalName is "fill" or "stroke";
            var isUrl = v.StartsWith("url(", StringComparison.Ordinal);

            if (isUrl)
            {
                var match = System.Text.RegularExpressions.Regex.Match(
                    v,
                    "^url\\(#(?<id>[A-Za-z_][A-Za-z0-9_.-]*)\\)$",
                    System.Text.RegularExpressions.RegexOptions.CultureInvariant
                );

                if (!match.Success || !ids.TryGetValue(match.Groups["id"].Value, out var target))
                    return Invalid("SVG contains an unresolved or unsupported local reference");

                var expected = attr.Name.LocalName switch
                {
                    "clip-path" => "clipPath",
                    "marker-start"
                        or "marker-mid"
                        or "marker-end" => "marker",
                    _ => new[] { "linearGradient", "radialGradient" }.Contains(target, StringComparer.Ordinal)
                        ? target
                        : ""
                };

                if (target != expected)
                    return Invalid("SVG local reference targets the wrong element kind");
            }
            else if (!isPaint && v != "none")
                return Invalid("clip and marker references must be none or a local fragment URL");
            else if (isPaint && !IsPaint(v))
                return Invalid("SVG paint values must be a supported color or local fragment URL");
        }

        var idElements = nodes.Where(element => element.Attribute("id") is not null).ToDictionary(
            element => element.Attribute("id")!.Value,
            StringComparer.Ordinal
        );

        HashSet<string> visiting = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);

        bool Cyclic(string id)
        {
            if (visiting.Contains(id))
                return true;

            if (!visited.Add(id))
                return false;

            visiting.Add(id);

            var element = idElements[id];

            foreach (var attribute in element.DescendantsAndSelf().SelectMany(candidate => candidate.Attributes()).Where(
                attribute => attribute.Value.TrimStart().StartsWith("url(", StringComparison.Ordinal)
            ))
            {
                var reference = System.Text.RegularExpressions.Regex.Match(
                    attribute.Value.Trim(),
                    "^url\\(#(?<id>[A-Za-z_][A-Za-z0-9_.-]*)\\)$"
                );

                if (reference.Success
                    && idElements.ContainsKey(reference.Groups["id"].Value)
                    && Cyclic(reference.Groups["id"].Value))
                    return true;
            }

            visiting.Remove(id);
            return false;
        }

        if (idElements.Keys.Any(Cyclic))
            return Invalid("SVG definition references cannot be cyclic");

        return new(true, null, readDims);
    }

    private static int Depth(XElement element) => element.Ancestors().Count() + 1;

    private static SvgValidationResult Invalid(string message) => new(false, message, null);

    private static bool IsPaint(string value) =>
        System.Text.RegularExpressions.Regex.IsMatch(
            value,
            "^#[0-9A-Fa-f]{3,4}([0-9A-Fa-f]{3,4})?$|^[A-Za-z]+$|^rgba?\\([0-9.,%\\s]+\\)$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant
        )
            && !value.Equals("none", StringComparison.OrdinalIgnoreCase)
            && !value.Equals("currentColor", StringComparison.OrdinalIgnoreCase);
}
