using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using Yadg.Core;
using Yadg.Core.Graphics;
using Yadg.Presentation;
using Yadg.Word;
using OpenXmlPresentationDocument = DocumentFormat.OpenXml.Packaging.PresentationDocument;
using P = DocumentFormat.OpenXml.Presentation;

namespace Yadg.IntegrationTests;

public sealed class M0024GraphicsTests
{
    [Fact]
    public void RendersDataBearingGraphicAsPassiveNativeSvg()
    {
        const string body = """
version: 1
::: stack {width=260}
  ::: card {#source}
    ## Source
    **800 BT** market valuation
  :::
  ::: bar {value=640 max=800}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "capacity");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains("<svg", result.Svg, StringComparison.Ordinal);
        Assert.Contains("800 BT", result.Svg, StringComparison.Ordinal);
        Assert.Contains("640", result.Svg, StringComparison.Ordinal);
        Assert.DoesNotContain("script", result.Svg, StringComparison.OrdinalIgnoreCase);
        Assert.True(double.IsFinite(result.Dimensions!.Width));
        Assert.True(double.IsFinite(result.Dimensions.Height));
        XDocument.Parse(result.Svg!);
    }

    [Fact]
    public void InvalidBarScaleKeepsValuesVisibleAndWarns()
    {
        const string body = """
version: 1
::: stack {width=240}
  ::: bar {value=2 max=1}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "overflow");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-005");
        Assert.Contains("2 / 1", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsExcessAuthoredTableCellsInsteadOfDroppingThem()
    {
        const string body = """
version: 1
::: stack {width=320}
  ::: table {#records}
    | Key | Value |
    | --- | --- |
    | K1 | preserved | excess |
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "table");

        Assert.False(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.True(
            result.Diagnostics.Any(
                diagnostic => diagnostic.IsError
                    && diagnostic.Message.Contains("excess authored cells", StringComparison.Ordinal)
            ),
            string.Join(Environment.NewLine, result.Diagnostics)
        );
    }

    [Fact]
    public void UnknownInlineIconUsesVisibleWarningFallback()
    {
        const string body = """
version: 1
::: stack {width=240}
  Unknown :icon[not-a-real-icon] icon.
:::
""";

        var result = GraphicsRenderer.Render(body, "icon");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-003");
        Assert.Contains(">?</text>", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void RootRejectsAutomaticWidthAndConnectionRejectsUnknownEndpoint()
    {
        const string autoRoot = "version: 1\n::: stack {width=auto}\n:::\n";
        var rootResult = GraphicsRenderer.Render(autoRoot, "bad-root");

        Assert.False(rootResult.IsValid);

        Assert.Contains(
            rootResult.Diagnostics,
            diagnostic => diagnostic.IsError && diagnostic.Message.Contains("Root width", StringComparison.Ordinal)
        );

        const string badEndpoint = """
version: 1
::: stack
:::
connect missing.right -> other.left
""";

        var endpointResult = GraphicsRenderer.Render(badEndpoint, "bad-edge");

        Assert.False(endpointResult.IsValid);

        Assert.Contains(
            endpointResult.Diagnostics,
            diagnostic => diagnostic.IsError
                && diagnostic.Message.Contains("unknown endpoint", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void TableKeyAnchorResolvesExactDisplayedRowText()
    {
        const string body = """
version: 1
::: stack {width=360 gap=12}
  ::: table {#records}
    | Key | Value |
    | --- | --- |
    | **K1** | 1,200 |
    | K2 | 900 |
  :::
  ::: card {#target}
    Target
  :::
:::
anchor records.k1 {key-column=1 key="K1" side=right}
connect records.k1 -> target.left {route=straight}
""";

        var result = GraphicsRenderer.Render(body, "table-key");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var document = XDocument.Parse(result.Svg!);

        var edge = document.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.Contains("M ", (string)edge.Attribute("d")!);
    }

    [Fact]
    public void SmallBarRatiosUseNormalizedFallbackInsteadOfSaturation()
    {
        const string body = """
version: 1
::: stack {width=240}
  ::: bar {value=0.000000000002 max=0.000000000001}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "tiny-ratio");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-005");
        Assert.Contains("0.000000000002 / 0.000000000001", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomThemePatchesPaletteDefaultsAndNamedStyleWithinItsDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-graphics-theme-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            File.WriteAllText(
                Path.Combine(directory, "theme.json"),
                """
{
  "version": 1,
  "base": "dark",
  "palette": { "accent": "#008877" },
  "typography": { "fontSize": 18, "headingScale": [2, 1.3, 1.1] },
  "defaults": { "card": { "padding": 20 } },
  "styles": { "source": { "card": { "fill": "$subtle", "stroke": "$accent" } } },
  "routing": { "stubLength": 10 }
}
"""
            );

            const string body = """
version: 1
::: stack {width=280}
  ::: card {style=source}
    ## Source
  :::
:::
""";

            var result = GraphicsRenderer.Render(body, "custom-theme", theme: "theme.json", themeDirectory: directory);

            Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
            Assert.Contains("fill=\"#243649\"", result.Svg, StringComparison.Ordinal);
            Assert.Contains("stroke=\"#008877\"", result.Svg, StringComparison.Ordinal);
            Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.IsError);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void GridFixedSingletonExpandsAndFrKeepsIntrinsicMinimum()
    {
        const string body = """
version: 1
::: grid {width=150 columns="80 1fr" gap=10}
  ::: spacer {width=100 height=10}
  :::
  ::: spacer {width=60 height=10}
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "track-allocation");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(170, result.Dimensions!.Width, precision: 6);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-001");
    }

    [Fact]
    public void GrowSpacersSplitFixedStackSurplusByAuthoredWeights()
    {
        const string body = """
version: 1
::: stack {width=200 height=100 gap=0}
  ::: spacer {#short grow=1}
  :::
  ::: spacer {#long grow=3}
  :::
  ::: spacer {#target height=20}
  :::
:::
connect short.bottom -> target.top {route=straight end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "grow-allocation");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(100, result.Dimensions!.Height, precision: 6);

        var svg = XDocument.Parse(result.Svg!);

        var edge = svg.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.StartsWith("M 100 20", (string)edge.Attribute("d")!, StringComparison.Ordinal);
    }

    [Fact]
    public void AlignedPortsUseDirectRouteAndKeepEndpointGeometryStable()
    {
        const string body = """
version: 1
::: stack {width=260 gap=8}
  ::: card {#a width=100}
    A
  :::
  ::: card {#b width=100}
    B
  :::
:::
connect a.bottom -> b.top
""";

        const string withoutEdge = """
version: 1
::: stack {width=260 gap=8}
  ::: card {#a width=100}
    A
  :::
  ::: card {#b width=100}
    B
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "aligned");
        var baseline = GraphicsRenderer.Render(withoutEdge, "aligned");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Equal(baseline.Dimensions, result.Dimensions);

        Assert.DoesNotContain(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("beyond the arranged root", StringComparison.Ordinal)
        );

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.Equal(1, ((string)path.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void WaypointsPortsLabelsAndMarkerKindsRemainVisible()
    {
        const string body = """
version: 1
::: row {width=400 gap=24}
  ::: card {#a width=140}
    Source
  :::
  ::: card {#b width=140}
    Target
  :::
:::
anchor a.output {side=right offset=30% mark=dot label="out"}
waypoint bend {x=a.right y=b.left dy=35}
connect a.output -> b.left {via=bend start-marker=circle end-marker=open-diamond label="route" label-side=right label-offset=8}
""";

        var result = GraphicsRenderer.Render(body, "route-features");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var svg = XDocument.Parse(result.Svg!);

        var edge = svg.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.Contains(
            "route",
            svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)
        );

        Assert.Contains(
            "out",
            svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)
        );

        Assert.Contains(
            "Z",
            string.Join(
                ' ',
                svg.Descendants().Where(element => element.Name.LocalName == "path").Select(
                    element => (string?)element.Attribute("d")
                )
            )
        );

        Assert.Contains("circle", svg.Descendants().Select(element => element.Name.LocalName));
        Assert.True(((string)edge.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length >= 3);
    }

    [Fact]
    public void ListMarkersHaveASeparateColumnAndWrappedLinesKeepTextOrigin()
    {
        const string body = """
version: 1
::: stack {width=150}
  ::: text {width=120}
    - Preserve this long wrapped list item in a stable marker column.
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "list-layout");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var text = XDocument.Parse(result.Svg!).Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        var marker = Assert.Single(text, element => element.Value.Trim() == "•");

        var content = text.Where(element => element.Value.Trim() is not ("•" or "")).OrderBy(
            element => double.Parse((string)element.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture)
        ).ToArray();

        Assert.True(content.Length > 1, "The narrow text wrapper should wrap the list item.");

        var markerX = double.Parse((string)marker.Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture);

        var contentXs = content.Select(
            element => double.Parse((string)element.Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture)
        ).Distinct().ToArray();

        Assert.Single(contentXs);
        Assert.True(contentXs[0] > markerX);
    }

    [Fact]
    public void NondegenerateAuthoredSelfLoopKeepsItsWaypointsWithoutRecoveryLoop()
    {
        const string body = """
version: 1
::: stack {width=220}
  ::: card {#node width=120}
    Node
  :::
:::
waypoint out {x=node.top dx=20 y=node.top}
waypoint back {x=node.top y=node.top dy=20}
connect node.top -> node.top {route=straight via="out back" end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "self-loop");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.DoesNotContain(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("square loop", StringComparison.Ordinal)
        );

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.True(((string)path.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length >= 3);
    }

    [Fact]
    public void CollinearOverlapBetweenDistinctConnectionsIsWarned()
    {
        const string body = """
version: 1
::: row {width=320 gap=20}
  ::: card {#source width=80}
    Source
  :::
  ::: card {#target width=80}
    Target
  :::
:::
connect source.right -> target.left {route=straight end-marker=none}
connect source.right -> target.left {route=straight end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "overlapping-edges");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("overlaps connection", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void DistinctEndpointsAtTheSameCoordinatesRemainDistinctAndWarn()
    {
        const string body = """
version: 1
::: stack
  ::: card {#base width=100}
    Base
  :::
:::
junction first {x=base.right y=base.right}
junction second {x=base.right y=base.right}
waypoint horizontal {x=base.right dx=20 y=base.right}
waypoint vertical {x=base.right dx=20 y=base.right dy=20}
connect first -> second {route=straight via="horizontal vertical" end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "coincident-identities");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("distinct endpoint identities", StringComparison.Ordinal)
        );

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.True(((string)path.Attribute("d")!).Split(" L ", StringSplitOptions.None).Length >= 4);
    }

    [Fact]
    public void MixedStackContentKeepsAuthoredOrderAndCappedGrowRedistributesSurplus()
    {
        const string body = """
version: 1
::: stack {width=280 height=180 gap=4}
  Opening paragraph.
  ::: spacer {#short grow=1 max-height=18}
  :::
  ::: spacer {#long grow=1}
  :::
  ::: card {#middle}
    Middle content.
  :::
  ---
  Closing paragraph.
:::
connect short.top -> short.bottom {route=straight start-marker=none end-marker=none}
connect long.top -> long.bottom {route=straight start-marker=none end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "ordered-flow");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var svg = XDocument.Parse(result.Svg!);
        var text = svg.Descendants().Where(element => element.Name.LocalName == "text").ToArray();

        var opening = Assert.Single(
            text,
            element => element.Value.Contains("Opening paragraph", StringComparison.Ordinal)
        );

        var middle = Assert.Single(text, element => element.Value.Contains("Middle content", StringComparison.Ordinal));

        var closing = Assert.Single(
            text,
            element => element.Value.Contains("Closing paragraph", StringComparison.Ordinal)
        );

        var openingY = double.Parse((string)opening.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture);
        var middleY = double.Parse((string)middle.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture);
        var closingY = double.Parse((string)closing.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture);

        var growPaths = svg.Descendants().Where(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        )
            .Select(
                element => ParsePathCoordinates((string)element.Attribute("d")!)
            ).ToArray();

        Assert.True(
            openingY < middleY && middleY < closingY,
            $"Expected authored text order, got {openingY}, {middleY}, {closingY}."
        );

        Assert.Equal(180, result.Dimensions!.Height, precision: 6);
        Assert.Equal(2, growPaths.Length);
        Assert.Equal(18, Math.Abs(growPaths[0][1].Y - growPaths[0][0].Y), precision: 6);
        Assert.True(Math.Abs(growPaths[1][1].Y - growPaths[1][0].Y) > 18);
    }

    [Fact]
    public void ReferenceAHasAlignedFootersAndOnlyOrthogonalConnectionSegments()
    {
        var root = FindRepositoryRoot();

        var source = File.ReadAllText(
            Path.Combine(root, "docs", "research", "native-graphics-references", "A-contract.md")
        );

        var bodyStart = source.IndexOf('\n') + 1;
        var bodyEnd = source.LastIndexOf("\n```", StringComparison.Ordinal);
        var body = source[bodyStart..bodyEnd];
        var result = GraphicsRenderer.Render(body, "contract-k001");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var svg = XDocument.Parse(result.Svg!);
        var content = svg.Descendants().Single(element => (string?)element.Attribute("id") == "graphic-content");

        var cards = content.Elements().Where(
            element => element.Name.LocalName == "rect"
                && (string?)element.Attribute("stroke") == "#8093A6"
                && double.Parse((string)element.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture) > 200
        )
            .Select(
                element =>
                {
                    var y = double.Parse(
                        (string)element.Attribute("y")!,
                        System.Globalization.CultureInfo.InvariantCulture
                    );

                    var height = double.Parse(
                        (string)element.Attribute("height")!,
                        System.Globalization.CultureInfo.InvariantCulture
                    );

                    return (Y: y, Bottom: y + height);
                }
            ).OrderBy(
                item => item.Y
            ).ToArray();

        var totals = content.Elements().Where(
            element => element.Name.LocalName == "text"
                && element.Value.Contains("Total:", StringComparison.Ordinal)
        )
            .Select(
                element => double.Parse(
                    (string)element.Attribute("y")!,
                    System.Globalization.CultureInfo.InvariantCulture
                )
            )
            .ToArray();

        Assert.Equal(2, cards.Length);
        Assert.Equal(cards[0].Bottom, cards[1].Bottom, precision: 6);
        Assert.Equal(2, totals.Length);
        Assert.Equal(totals[0], totals[1], precision: 6);

        Assert.Contains(
            content.Elements(),
            element => element.Name.LocalName == "rect"
                && (string?)element.Attribute("fill") == "#CBD5E1"
                && double.Parse((string)element.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture) > 490
                && double.Parse((string)element.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture) < totals[0]
        );

        var paths = svg.Descendants().Where(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        ).ToArray();

        Assert.Equal(3, paths.Length);

        Assert.All(
            paths,
            path => Assert.All(
                ParsePathCoordinates((string)path.Attribute("d")!).Zip(
                    ParsePathCoordinates((string)path.Attribute("d")!).Skip(1)
                ),
                segment =>
            Assert.True(
                Math.Abs(segment.First.X - segment.Second.X) < 1e-8
                    || Math.Abs(segment.First.Y - segment.Second.Y) < 1e-8,
                $"Reference A contains a diagonal default route: {segment.First} -> {segment.Second}."
            )
            )
        );
    }

    [Fact]
    public void RowAndGridStretchAutoCardsButKeepFixedHeightCardsAndCompositionStable()
    {
        const string row = """
version: 1
::: row {width=240 height=120 gap=10}
  ::: card {#stretch width=100}
    Stretch
  :::
  ::: card {#fixed width=100 height=40}
    Fixed
  :::
:::
""";

        const string grid = """
version: 1
::: grid {width=240 height=120 columns="1fr 1fr" rows="1fr" column-gap=10 row-gap=0}
  ::: card {#stretch row=1 column=1}
    Stretch
  :::
  ::: card {#fixed row=1 column=2 height=40}
    Fixed
  :::
:::
""";

        var rowResult = GraphicsRenderer.Render(row, "row-stretch");
        var gridResult = GraphicsRenderer.Render(grid, "grid-stretch");

        var rowConnected = GraphicsRenderer.Render(
            row + "\nconnect stretch.right -> fixed.left {route=straight}\n",
            "row-stretch"
        );

        Assert.True(rowResult.IsValid, string.Join(Environment.NewLine, rowResult.Diagnostics));
        Assert.True(gridResult.IsValid, string.Join(Environment.NewLine, gridResult.Diagnostics));
        Assert.True(rowConnected.IsValid, string.Join(Environment.NewLine, rowConnected.Diagnostics));
        Assert.Equal(rowResult.Dimensions, rowConnected.Dimensions);
        AssertCardHeightContrast(rowResult.Svg!);
        AssertCardHeightContrast(gridResult.Svg!);
    }

    [Fact]
    public void DefaultOrthogonalRoutingNeverEmitsDiagonalSegments()
    {
        const string body = """
version: 1
::: grid {width=300 columns="1fr 1fr" gap=20}
  ::: card {#a row=1 column=1}
    A
  :::
  ::: spacer {row=1 column=2 width=20 height=12}
  :::
  ::: spacer {row=2 column=1 width=20 height=12}
  :::
  ::: card {#b row=2 column=2}
    B
  :::
:::
connect a.right -> b.bottom {end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "orthogonal-centerline");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element =>
                element.Name.LocalName == "path"
                    && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        var coordinates = ParsePathCoordinates((string)path.Attribute("d")!);

        Assert.True(coordinates.Count >= 2);

        Assert.All(
            coordinates.Zip(coordinates.Skip(1)),
            segment =>
                Assert.True(
                    Math.Abs(segment.First.X - segment.Second.X) < 1e-8
                        || Math.Abs(segment.First.Y - segment.Second.Y) < 1e-8,
                    $"Default orthogonal route contains diagonal segment {segment.First} -> {segment.Second}."
                )
        );
    }

    [Fact]
    public void OrthogonalRouteChoosesCollisionFreeLWhenAlternativeHitsObstacle()
    {
        const string body = """
version: 1
::: grid {width=360 columns="1fr 1fr" rows="auto auto" row-gap=12 column-gap=12}
  ::: card {#source row=1 column=1}
    Source
  :::
  ::: card {#obstacle row=1 column=2}
    Obstacle
  :::
  ::: spacer {row=2 column=1 width=40 height=40}
  :::
  ::: card {#target row=2 column=2}
    Target
  :::
:::
connect source.right -> target.left {end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "local-route-choice");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.DoesNotContain(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("obstacle", StringComparison.Ordinal)
        );

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        var points = ParsePathCoordinates((string)path.Attribute("d")!);

        Assert.True(points.Count >= 3);
        Assert.Contains(points.Zip(points.Skip(1)), segment => segment.First.X == segment.Second.X);
    }

    [Fact]
    public void FacingStubsAndNearbyViaStubsAreCappedToAvailableOutwardDistance()
    {
        const string body = """
version: 1
::: row {width=240 gap=6}
  ::: card {#a width=80}
    A
  :::
  ::: card {#b width=80}
    B
  :::
:::
waypoint near {x=a.right dx=2 y=a.right dy=24}
connect a.right -> b.left {via=near start-marker=none end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "capped-stubs");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element =>
                element.Name.LocalName == "path"
                    && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        var points = ParsePathCoordinates((string)path.Attribute("d")!);

        Assert.True(points.Count >= 3);
        Assert.InRange(points[1].X - points[0].X, 0, 2 + 1e-8);
        Assert.Equal(points[0].Y, points[1].Y, precision: 6);

        const string facing = """
version: 1
::: row {width=240 gap=6}
  ::: card {#a width=80}
    A
  :::
  ::: card {#b width=80}
    B
  :::
:::
anchor b.in {side=left offset=25%}
connect a.right -> b.in {start-marker=none end-marker=none}
""";

        var facingResult = GraphicsRenderer.Render(facing, "facing-stubs");

        Assert.True(facingResult.IsValid, string.Join(Environment.NewLine, facingResult.Diagnostics));

        var facingPath = XDocument.Parse(facingResult.Svg!).Descendants().Single(
            element =>
                element.Name.LocalName == "path"
                    && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        var facingPoints = ParsePathCoordinates((string)facingPath.Attribute("d")!);

        Assert.True(facingPoints.Count >= 3);
        Assert.InRange(facingPoints[1].X - facingPoints[0].X, 0, 3 + 1e-8);
    }

    [Fact]
    public void DegenerateViaRecoveryClosesSquareBeforePreservingOriginalWaypoints()
    {
        const string body = """
version: 1
::: stack {width=220}
  ::: card {#node width=120}
    Node
  :::
:::
junction first {x=node.right y=node.right mark=none}
junction second {x=node.right y=node.right mark=none}
waypoint out {x=node.right dx=20 y=node.right}
waypoint back {x=node.right y=node.right}
connect first -> second {route=orthogonal via="out back" end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "degenerate-via-recovery");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("square loop was added", StringComparison.Ordinal)
        );

        var path = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        var points = ParsePathCoordinates((string)path.Attribute("d")!);

        Assert.True(points.Count >= 7);
        Assert.Equal(points[0], points[4]);
        Assert.Contains(points.Skip(5), point => Math.Abs(point.X - (points[0].X + 20)) < 1e-8);
        Assert.Equal(points[0], points[^1]);
    }

    [Fact]
    public void DiagonalStraightConnectionReportsVisibleTextObstruction()
    {
        const string body = """
version: 1
::: row {width=360 gap=12}
  ::: card {#source width=90 height=60}
    Source
  :::
  ::: text {width=120 height=60}
    Visible protected text
  :::
  ::: card {#target width=90 height=60}
    Target
  :::
:::
connect source.bottom -> target.top {route=straight start-marker=none end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "diagonal-text-obstacle");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("text at line", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void CellEndpointWarnsWhenItsRouteEntersAnotherActualCell()
    {
        const string body = """
version: 1
::: row {width=420 gap=20}
  ::: table {#records columns="1fr 1fr"}
    | Key | Value |
    | --- | --- |
    | A-1 | Protected cell |
  :::
  ::: card {#target width=120 height=36}
    Target
  :::
:::
anchor records.selected {row=1 column=1 side=right}
connect records.selected -> target.left {route=straight start-marker=none end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "table-cell-collision");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("row 1 cell 2", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void UnrelatedPathCrossingConnectionLabelIsDiagnosed()
    {
        const string body = """
version: 1
::: row {width=500 gap=200}
  ::: card {#source width=100 height=80}
    Source
  :::
  ::: card {#target width=100 height=80}
    Target
  :::
:::
connect source.right -> target.left {route=straight label="crossed label"}
junction upper {x=source.right dx=100 y=source.top dy=8 mark=none}
junction lower {x=source.right dx=100 y=source.top dy=32 mark=none}
connect upper -> lower {route=straight start-marker=none end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "label-path-crossing");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("crosses unrelated label", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void PaintedStrokeTangentToExpandedObstacleBoundaryDoesNotCountAsInteriorEntry()
    {
        const string body = """
version: 1
::: row {width=360 gap=12}
  ::: card {#source width=90 height=60}
    Source
  :::
  ::: card {#obstruction width=120 height=60}
    Protected
  :::
  ::: card {#target width=90 height=60}
    Target
  :::
:::
junction start {x=source.right y=obstruction.top dy=-0.75 mark=none}
junction finish {x=target.left y=obstruction.top dy=-0.75 mark=none}
connect start -> finish {route=straight end-marker=none}
""";

        var result = GraphicsRenderer.Render(body, "tangent-route");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        Assert.DoesNotContain(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("obstruction", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void SvgLayersPlaceConnectionStrokesBelowContentAndOverlaysAbove()
    {
        const string body = """
version: 1
::: row {width=300 gap=20}
  ::: card {#a width=100 height=80}
    Source
  :::
  ::: card {#b width=100 height=80}
    Target
  :::
:::
connect a.right -> b.left {route=straight label="over text"}
""";

        var result = GraphicsRenderer.Render(body, "layer-order");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var svg = XDocument.Parse(result.Svg!);

        var ids = svg.Root!.Elements().Where(element => element.Name.LocalName == "g")
            .Select(
                element => (string?)element.Attribute("id") ?? string.Empty
            ).ToArray();

        Assert.Equal(
            ["graphic-backgrounds", "graphic-connections", "graphic-content", "graphic-overlays"],
            ids
        );

        var groups = svg.Root!.Elements().Where(element => element.Name.LocalName == "g")
            .ToDictionary(
                element => (string)element.Attribute("id")!,
                StringComparer.Ordinal
            );

        Assert.Contains(
            groups["graphic-connections"].Elements(),
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        Assert.Contains(
            groups["graphic-content"].Descendants(),
            element => element.Name.LocalName == "text"
                && element.Value == "Source"
        );

        Assert.Contains(
            groups["graphic-overlays"].Descendants(),
            element => element.Name.LocalName == "text"
                && element.Value == "over text"
        );
    }

    [Fact]
    public void ExteriorPortLabelExpandsViewBoxAndWarnsWithoutChangingComposition()
    {
        const string body = """
version: 1
::: stack {width=240}
  ::: card {#source width=120 height=80}
    Source
  :::
:::
anchor source.outside {side=left mark=dot label="external"}
""";

        const string noPort = """
version: 1
::: stack {width=240}
  ::: card {#source width=120 height=80}
    Source
  :::
:::
""";

        var result = GraphicsRenderer.Render(body, "port-overflow");
        var baseline = GraphicsRenderer.Render(noPort, "port-overflow");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var resultCard = XDocument.Parse(result.Svg!).Descendants().Single(
            element => element.Name.LocalName == "rect"
                && (string?)element.Attribute("stroke") == "#8093A6"
        );

        var baselineCard = XDocument.Parse(baseline.Svg!).Descendants().Single(
            element => element.Name.LocalName == "rect"
                && (string?)element.Attribute("stroke") == "#8093A6"
        );

        foreach (var attribute in new[] { "x", "y", "width", "height" })
        {
            Assert.Equal((string?)baselineCard.Attribute(attribute), (string?)resultCard.Attribute(attribute));
        }

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "YADG-GRAPHIC-WARN-004"
                && diagnostic.Message.Contains("beyond the arranged root", StringComparison.Ordinal)
        );

        var svg = XDocument.Parse(result.Svg!);

        var viewBox = ((string)svg.Root!.Attribute("viewBox")!).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(
                value => double.Parse(value, System.Globalization.CultureInfo.InvariantCulture)
            ).ToArray();

        Assert.Equal(4, viewBox.Length);

        Assert.True(
            viewBox[0] < 0,
            $"Expected the outside label to expand the negative viewBox origin, got {viewBox[0]}."
        );
    }

    [Fact]
    public void ShortDoubleMarkedConnectionKeepsBothEndpointsAndPositiveStroke()
    {
        const string body = """
version: 1
::: row {width=200 gap=8}
  ::: card {#a width=80 height=50}
    A
  :::
  ::: card {#b width=80 height=50}
    B
  :::
:::
connect a.right -> b.left {route=straight start-marker=diamond end-marker=arrow}
""";

        var result = GraphicsRenderer.Render(body, "short-markers");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var svg = XDocument.Parse(result.Svg!);

        var edge = svg.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        var points = ParsePathCoordinates((string)edge.Attribute("d")!);

        Assert.True(points.Count >= 2);

        var segments = points.Zip(points.Skip(1)).ToArray();

        Assert.DoesNotContain(segments, segment => segment.First.X > segment.Second.X);
        Assert.Contains(segments, segment => segment.Second.X > segment.First.X);

        Assert.True(
            segments.Sum(
                segment => Math.Sqrt(
                    Math.Pow(segment.Second.X - segment.First.X, 2) + Math.Pow(segment.Second.Y - segment.First.Y, 2)
                )
            ) > 0
        );

        var markerPaths = svg.Descendants().Where(
            element => element.Name.LocalName == "path"
                && element.Attribute("id") is null
                && (string?)element.Attribute("fill") != "none"
        ).ToArray();

        Assert.Equal(2, markerPaths.Length);

        var markerGeometry = markerPaths.Select(
            marker => ParsePathCoordinates((string)marker.Attribute("d")!)
        ).ToArray();

        foreach (var geometry in markerGeometry)
        {
            Assert.True(geometry.Max(point => point.X) - geometry.Min(point => point.X) < 9);
            Assert.True(geometry.Max(point => point.Y) - geometry.Min(point => point.Y) < 7);
            Assert.True(geometry.Max(point => point.X) > geometry.Min(point => point.X));
            Assert.True(geometry.Max(point => point.Y) > geometry.Min(point => point.Y));
        }

        Assert.InRange(Math.Abs(points[0].X - markerGeometry[0].Max(point => point.X)), 0, 1e-8);
        Assert.InRange(Math.Abs(points[^1].X - markerGeometry[1].Min(point => point.X)), 0, 1e-8);

        var circleResult = GraphicsRenderer.Render(
            body.Replace(
                "start-marker=diamond end-marker=arrow",
                "start-marker=circle end-marker=circle",
                StringComparison.Ordinal
            ),
            "short-circles"
        );

        Assert.True(circleResult.IsValid, string.Join(Environment.NewLine, circleResult.Diagnostics));

        var circleSvg = XDocument.Parse(circleResult.Svg!);

        var circles = circleSvg.Descendants()
            .Where(
                element => element.Name.LocalName == "circle"
            )
            .ToArray();

        Assert.Equal(2, circles.Length);

        Assert.All(
            circles,
            circle => Assert.InRange((double)circle.Attribute("r")!, double.Epsilon, 3.5 - double.Epsilon)
        );

        var circleEdge = circleSvg.Descendants().Single(
            element => element.Name.LocalName == "path"
                && ((string?)element.Attribute("id"))?.StartsWith("edge-", StringComparison.Ordinal) == true
        );

        var circleLine = ParsePathCoordinates((string)circleEdge.Attribute("d")!);

        Assert.InRange(
            Math.Abs(circleLine[0].X - ((double)circles[0].Attribute("cx")! + (double)circles[0].Attribute("r")!)),
            0,
            1e-8
        );

        Assert.InRange(
            Math.Abs(circleLine[^1].X - ((double)circles[1].Attribute("cx")! - (double)circles[1].Attribute("r")!)),
            0,
            1e-8
        );
    }

    private static List<(double X, double Y)> ParsePathCoordinates(string path)
    {
        var parts = path.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        List<(double X, double Y)> coordinates = new();

        for (var index = 1; index + 1 < parts.Length; index += 3)
        {
            coordinates.Add(
                (
                    double.Parse(parts[index], System.Globalization.CultureInfo.InvariantCulture),
                    double.Parse(parts[index + 1], System.Globalization.CultureInfo.InvariantCulture))
            );
        }

        return coordinates;
    }

    private static void AssertCardHeightContrast(string svg)
    {
        var cards = XDocument.Parse(svg).Descendants().Where(
            element => element.Name.LocalName == "rect"
                && (string?)element.Attribute("stroke") == "#8093A6"
        )
            .Select(
                element => double.Parse(
                    (string)element.Attribute("height")!,
                    System.Globalization.CultureInfo.InvariantCulture
                )
            )
            .Order().ToArray();

        Assert.Equal(2, cards.Length);
        Assert.Equal(40, cards[0], precision: 6);
        Assert.True(cards[1] >= 120 - 1e-6, $"Expected auto card stretch to height 120, got {cards[1]}.");
    }

    [Fact]
    public void GraphicsPreviewSelectsFenceAndPreservesPreviousOutputOnFatalInput()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-graphics-preview-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            var source = Path.Combine(directory, "source.md");
            var output = Path.Combine(directory, "preview.svg");

            File.WriteAllText(
                source,
                """
```graphic {#selected}
version: 1
::: stack {width=180}
  Selected content
:::
```

```graphic {#unselected}
this intentionally is not a valid graphics body
```
"""
            );

            var success = RunPreviewCli(directory, "--source", source, "--id", "selected", "--output", output);

            Assert.Equal(0, success.ExitCode);
            Assert.Contains("selected", success.StandardOutput, StringComparison.Ordinal);
            Assert.Empty(success.StandardError);
            Assert.Contains("Selected content", File.ReadAllText(output), StringComparison.Ordinal);

            File.WriteAllText(output, "previous output bytes");

            File.WriteAllText(source, """
```graphic {#broken}
version: 1
::: stack
```
""");

            var failure = RunPreviewCli(directory, "--source", source, "--id", "broken", "--output", output);

            Assert.Equal(2, failure.ExitCode);
            Assert.Contains("error", failure.StandardError, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(failure.StandardOutput);
            Assert.Equal("previous output bytes", File.ReadAllText(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void GraphicsPreviewCannotOverwriteItsResolvedCustomTheme()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-graphics-preview-theme-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            var source = Path.Combine(directory, "source.md");
            var theme = Path.Combine(directory, "theme.svg");
            var config = Path.Combine(directory, "authoring.yml");

            File.WriteAllText(source, """
```graphic {#selected}
version: 1
::: stack
:::
```
""");

            const string themeBytes = "{ \"version\": 1 }";

            File.WriteAllText(theme, themeBytes);

            File.WriteAllText(
                config,
                "{\"version\":2,\"graphics\":{\"theme\":\"theme.svg\"},\"graphicsPreview\":{\"source\":\"source.md\",\"id\":\"selected\"}}"
            );

            var result = RunPreviewCli(
                directory,
                "--source",
                source,
                "--id",
                "selected",
                "--config",
                config,
                "--output",
                theme
            );

            Assert.Equal(2, result.ExitCode);
            Assert.Contains("must not overwrite", result.StandardError, StringComparison.Ordinal);
            Assert.Equal(themeBytes, File.ReadAllText(theme));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void InsertsSameNativeSvgIntoRealDocxAndPptxPackages()
    {
        var root = FindRepositoryRoot();
        var artifacts = Path.Combine(root, "artifacts", "M0024");

        Directory.CreateDirectory(artifacts);

        const string body = """
version: 1
::: stack {width=260}
  ::: card {#source}
    ## Source
    Integration artifact 800 BT
  :::
:::
""";

        var svg = GraphicsRenderer.Render(body, "review-graphic");

        Assert.True(svg.IsValid, string.Join(Environment.NewLine, svg.Diagnostics));

        var markdown = "# Diagram {#text-image}\n\n## Notes {#text}\n\nGraphic follows.\n\n## Picture {#image}\n\n```graphic {#review-graphic caption=\"Review graphic\"}\n" + body + "\n```\n";
        var parsed = MarkdownDocumentParser.Parse(markdown, Path.Combine(artifacts, "review.md"));

        Assert.NotNull(parsed.Document);

        Assert.Equal(
            body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'),
            parsed.Document!.FindFigure("review-graphic")?.GeneratedSource
        );

        List<Diagnostic> dispatchDiagnostics = new();

        var resolvedDocument = DiagramForgeAdapter.RenderFigures(
            parsed.Document!,
            null,
            dispatchDiagnostics,
            GraphicTheme.BuiltIn("light")
        );

        Assert.DoesNotContain(dispatchDiagnostics, diagnostic => diagnostic.IsError);

        var templateDocx = Path.Combine(artifacts, "template.docx");

        CreateDocxTemplate(templateDocx);

        var outputDocx = Path.Combine(artifacts, "representative.docx");
        var analysis = WordAuthoring.Analyze(templateDocx, resolvedDocument);

        Assert.True(analysis.IsValid, string.Join(Environment.NewLine, analysis.Diagnostics));
        WordAuthoring.Author(templateDocx, outputDocx, resolvedDocument);

        using (var docx = WordprocessingDocument.Open(outputDocx, false))
        {
            var svgPart = Assert.Single(docx.MainDocumentPart!.ImageParts, part => part.ContentType == "image/svg+xml");
            using var stream = svgPart.GetStream();
            using StreamReader reader = new(stream);

            Assert.Equal(svg.Svg, reader.ReadToEnd());
        }

        var pptxTemplate = Path.Combine(root, "tests", "fixtures", "m0018", "impress-origin.pptx");
        var outputPptx = Path.Combine(artifacts, "representative.pptx");

        var pptxDiagnostics = PresentationAuthoring.Build(
            pptxTemplate,
            [new PresentationSource(Path.Combine(artifacts, "review-slides.md"), markdown)],
            artifacts,
            outputPptx
        );

        Assert.DoesNotContain(pptxDiagnostics, diagnostic => diagnostic.IsError);

        using var pptx = OpenXmlPresentationDocument.Open(outputPptx, false);
        var slide = pptx.PresentationPart!.SlideParts.Single();
        var picture = Assert.Single(slide.Slide.Descendants<P.Picture>());

        Assert.Contains(
            "Review graphic",
            picture.NonVisualPictureProperties!.NonVisualDrawingProperties!.Description!.Value,
            StringComparison.Ordinal
        );

        var pptxSvg = Assert.Single(slide.ImageParts, part => part.ContentType == "image/svg+xml");
        using var pptxStream = pptxSvg.GetStream();
        using StreamReader pptxReader = new(pptxStream);

        Assert.Equal(svg.Svg, pptxReader.ReadToEnd());
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Yadg.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Repository root containing Yadg.sln was not found.");
    }

    private static (int ExitCode, string StandardOutput, string StandardError) RunPreviewCli(
        string workingDirectory,
        params string[] arguments
    )
    {
        System.Diagnostics.ProcessStartInfo startInfo = new("dotnet")
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        startInfo.ArgumentList.Add(typeof(Yadg.Cli.Program).Assembly.Location);
        startInfo.ArgumentList.Add("graphics");
        startInfo.ArgumentList.Add("preview");

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = System.Diagnostics.Process.Start(startInfo)!;
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();

        process.WaitForExit();

        return (process.ExitCode, standardOutput.Result, standardError.Result);
    }

    private static void CreateDocxTemplate(string path)
    {
        using var document = WordprocessingDocument.Create(
            path,
            DocumentFormat.OpenXml.WordprocessingDocumentType.Document
        );

        var main = document.AddMainDocumentPart();
        var stylesPart = main.AddNewPart<StyleDefinitionsPart>();

        DocumentFormat.OpenXml.Wordprocessing.Styles styles = new(
            new DocumentFormat.OpenXml.Wordprocessing.Style
            {
                Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph,
                StyleId = "BodyText"
            },
            new DocumentFormat.OpenXml.Wordprocessing.Style
            {
                Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph,
                StyleId = "Caption"
            },
            new DocumentFormat.OpenXml.Wordprocessing.Style
            {
                Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Table,
                StyleId = "TableGrid"
            }
        );

        styles.Append(
            Enumerable.Range(1, 6).Select(
                index => new DocumentFormat.OpenXml.Wordprocessing.Style
                {
                    Type = DocumentFormat.OpenXml.Wordprocessing.StyleValues.Paragraph,
                    StyleId = $"Heading{index}"
                }
            )
        );

        stylesPart.Styles = styles;
        stylesPart.Styles.Save();

        main.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(
            new DocumentFormat.OpenXml.Wordprocessing.Body(
                new DocumentFormat.OpenXml.Wordprocessing.Paragraph(
                    new DocumentFormat.OpenXml.Wordprocessing.Run(
                        new DocumentFormat.OpenXml.Wordprocessing.Text("{{figure:review-graphic}}")
                    )
                ),
                new DocumentFormat.OpenXml.Wordprocessing.SectionProperties(
                    new DocumentFormat.OpenXml.Wordprocessing.PageSize { Width = 12240, Height = 15840 }
                )
            )
        );

        main.Document.Save();
    }
}
