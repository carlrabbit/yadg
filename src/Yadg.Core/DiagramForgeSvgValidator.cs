using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Yadg.Core;

/// <summary>Intrinsic size of a validated generated SVG, in SVG user units.</summary>
public sealed record SvgDimensions(double Width, double Height);

public sealed record SvgValidationResult(
    bool IsValid,
    string? Error,
    SvgDimensions? Dimensions
);

/// <summary>Shared passive-SVG validation and intrinsic sizing for YADG-owned producers.</summary>
public static class GeneratedSvgValidator
{
    public static SvgValidationResult Validate(string svg) => DiagramForgeSvgValidator.Validate(svg);

    public static SvgDimensions? ReadDimensions(XElement root) => DiagramForgeSvgValidator.ReadDimensions(root);
}

/// <summary>
/// Validates SVG as passive, self-contained vector art for both generated producers and user-authored embedding.
/// Legitimate local features (defs, gradients, markers, text/tspan, transforms, local fragment references)
/// are accepted; scripts, event handlers, foreignObject, external or non-fragment URL references, DTDs and
/// invalid intrinsic dimensions are rejected rather than stripped.
/// </summary>
public static partial class DiagramForgeSvgValidator
{
    private static readonly XNamespace SvgNs = "http://www.w3.org/2000/svg";
    private const string XmlnsNs = "http://www.w3.org/2000/xmlns/";
    private const string XlinkNs = "http://www.w3.org/1999/xlink";

    private static readonly HashSet<string> ForbiddenElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "script",
        "foreignObject",
        "iframe",
        "object",
        "embed",
        "audio",
        "video",
        "handler",
        "listener",
        "animate",
        "animateColor",
        "animateMotion",
        "animateTransform",
        "set",
    };

    private static readonly Regex Length = LengthPattern();
    private static readonly Regex UrlFunction = UrlFunctionPattern();
    private static readonly Regex LocalUrlTarget = LocalUrlTargetPattern();
    private static readonly Regex ViewBox = ViewBoxPattern();

    private static readonly Regex XmlEncoding = new(
        @"\A<\?xml\s+[^?]*\bencoding\s*=\s*(['""])(?<encoding>[^'""]+)\1[^?]*\?>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    );

    public static SvgValidationResult Validate(string svg)
    {
        if (string.IsNullOrWhiteSpace(svg))
        {
            return Invalid("the output is empty");
        }

        var declaration = XmlEncoding.Match(svg);

        if (declaration.Success
            && !string.Equals(declaration.Groups["encoding"].Value, "UTF-8", StringComparison.OrdinalIgnoreCase))
        {
            return Invalid("the XML declaration must match UTF-8 SVG content");
        }

        XDocument document;

        try
        {
            XmlReaderSettings settings = new()
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };

            using var reader = XmlReader.Create(new StringReader(svg), settings);

            document = XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            return Invalid($"the output is not well-formed passive XML ({ex.Message})");
        }

        var root = document.Root;

        if (root is null || root.Name != SvgNs + "svg")
        {
            return Invalid("the root element is not an SVG svg element");
        }

        // Any processing instruction (including xml-stylesheet links) is an active or external hook; the XML declaration is not a node.
        if (document.DescendantNodes().OfType<XProcessingInstruction>().Any())
        {
            return Invalid(
                "processing instructions (including external stylesheet links) are not permitted in embedded figures"
            );
        }

        foreach (var element in root.DescendantsAndSelf())
        {
            if (element.Name.Namespace != SvgNs)
            {
                return Invalid($"element '{element.Name.LocalName}' is outside the SVG namespace");
            }

            if (ForbiddenElements.Contains(element.Name.LocalName))
            {
                return Invalid($"element '{element.Name.LocalName}' is not permitted in embedded figures");
            }

            if (element.Name.LocalName.Equals("style", StringComparison.OrdinalIgnoreCase))
            {
                var css = element.Value;

                if (css.Contains("@import", StringComparison.OrdinalIgnoreCase)
                    || HasNonLocalUrl(css)
                    || css.Contains("expression(", StringComparison.OrdinalIgnoreCase))
                {
                    return Invalid("a style element references an external resource");
                }
            }

            foreach (var attribute in element.Attributes())
            {
                if (attribute.IsNamespaceDeclaration || attribute.Name.NamespaceName == XmlnsNs)
                {
                    continue;
                }

                var name = attribute.Name.LocalName;
                var value = attribute.Value;

                if (attribute.Name == XName.Get("base", "http://www.w3.org/XML/1998/namespace"))
                {
                    return Invalid("xml:base can redirect local SVG references");
                }

                if (attribute.Name.NamespaceName.Length == 0
                    && name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                {
                    return Invalid($"attribute '{name}' is an event handler");
                }

                if ((attribute.Name.NamespaceName.Length == 0 && name.Equals("href", StringComparison.OrdinalIgnoreCase))
                    || attribute.Name == XName.Get("href", XlinkNs))
                {
                    if (!IsLocalFragment(value))
                    {
                        return Invalid($"element '{element.Name.LocalName}' references a non-local resource");
                    }

                    continue;
                }

                if (ContainsUnsafeScheme(value))
                {
                    return Invalid($"attribute '{name}' contains an active or external URI");
                }

                if (HasNonLocalUrl(value))
                {
                    return Invalid($"attribute '{name}' contains a non-local URL reference");
                }
            }
        }

        var dimensions = ReadDimensions(root);

        if (dimensions is null)
        {
            return Invalid("intrinsic width, height and viewBox must be positive, finite numeric values");
        }

        return new(true, null, dimensions);
    }

    /// <summary>Extracts validated intrinsic dimensions from an SVG root without checking content safety.</summary>
    public static SvgDimensions? ReadDimensions(XElement root)
    {
        var width = ParseLength(root.Attribute("width")?.Value);
        var height = ParseLength(root.Attribute("height")?.Value);
        var viewBox = root.Attribute("viewBox")?.Value;

        if (width is null
            || height is null
            || viewBox is null)
        {
            return null;
        }

        // The whole attribute must be exactly four SVG numbers separated by whitespace and/or one comma; extra or malformed text is invalid.
        var match = ViewBox.Match(viewBox);

        if (!match.Success)
        {
            return null;
        }

        var minX = ParseNumber(match.Groups["x"].Value);
        var minY = ParseNumber(match.Groups["y"].Value);
        var extentWidth = ParseNumber(match.Groups["w"].Value);
        var extentHeight = ParseNumber(match.Groups["h"].Value);

        if (minX is null
            || minY is null
            || extentWidth is null
            || extentHeight is null)
        {
            return null;
        }

        // Origins may be zero or negative; the extent must be strictly positive.
        if (extentWidth <= 0 || extentHeight <= 0)
        {
            return null;
        }

        return new(width.Value, height.Value);
    }

    private static SvgValidationResult Invalid(string reason) => new(false, reason, null);

    private static bool IsLocalFragment(string value)
    {
        var trimmed = value.Trim();

        return trimmed.Length > 1
            && trimmed[0] == '#'
            && !trimmed.Any(char.IsWhiteSpace);
    }

    private static bool ContainsUnsafeScheme(string value) =>
        value.Contains("javascript:", StringComparison.OrdinalIgnoreCase)
            || value.Contains("vbscript:", StringComparison.OrdinalIgnoreCase)
            || value.Contains("data:", StringComparison.OrdinalIgnoreCase)
            || value.Contains("expression(", StringComparison.OrdinalIgnoreCase)
            || value.Contains("://", StringComparison.Ordinal)
            || value.Contains("@import", StringComparison.OrdinalIgnoreCase);

    private static bool HasNonLocalUrl(string value)
    {
        foreach (Match match in UrlFunction.Matches(value))
        {
            var target = match.Groups["target"].Value.Trim().Trim('\'', '"').Trim();

            if (!LocalUrlTarget.IsMatch(target))
            {
                return true;
            }
        }

        return false;
    }

    private static double? ParseLength(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var match = Length.Match(value);

        if (!match.Success)
        {
            return null;
        }

        var number = ParseNumber(match.Groups["number"].Value);

        return number is > 0 ? number : null;
    }

    private static double? ParseNumber(string text)
    {
        if (!double.TryParse(
            text,
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture,
            out var number
        ))
        {
            return null;
        }

        return double.IsFinite(number) ? number : null;
    }

    [GeneratedRegex(@"^[ \t\r\n]*(?<number>[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)(?:px)?[ \t\r\n]*$", RegexOptions.CultureInvariant)]
    private static partial Regex LengthPattern();

    [GeneratedRegex(@"url\(\s*(?<target>[^)]*)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlFunctionPattern();

    [GeneratedRegex(@"^#[A-Za-z0-9_\-.:]+$", RegexOptions.CultureInvariant)]
    private static partial Regex LocalUrlTargetPattern();

    [GeneratedRegex(@"^[ \t\r\n]*(?<x>[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)(?:[ \t\r\n]*,[ \t\r\n]*|[ \t\r\n]+)(?<y>[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)(?:[ \t\r\n]*,[ \t\r\n]*|[ \t\r\n]+)(?<w>[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)(?:[ \t\r\n]*,[ \t\r\n]*|[ \t\r\n]+)(?<h>[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)[ \t\r\n]*$", RegexOptions.CultureInvariant)]
    private static partial Regex ViewBoxPattern();
}
