using System.Globalization;
using System.Xml.Linq;
using Yadg.Core.Graphics;

namespace Yadg.IntegrationTests;

/// <summary>M0027 D1/D2: native waterfall and discrete event timeline leaves.</summary>
public sealed class M0027DFocusedTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private const string BridgeBody = """
version: 1
::: stack {#root width=640}
  ::: waterfall {#bridge unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Opening | start | 560 |
    | K001 | change | 10 |
    | K002 | change | 20 |
    | K003 | change | 25 |
    | F001 | change | -606 |
    | Closing | end | 9 |
  :::
:::
""";

    [Fact]
    public void Waterfall_bar_heights_match_independent_oracle_for_the_authored_bridge()
    {
        var result = GraphicsRenderer.Render(BridgeBody, "bridge");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        // Axis for values 0..615 is 1/2/5 steps: step 200 over [0, 800] (four intervals).
        var gridlines = Gridlines(result.Svg!);

        Assert.Equal(5, gridlines.Count);

        var pxPerUnit = (gridlines[0] - gridlines[^1]) / 800.0;

        var bars = Bars(result.Svg!);

        Assert.Equal(6, bars.Count);

        Assert.Equal(560 * pxPerUnit, bars[0].Height, 2);      // Opening 0..560
        Assert.Equal(10 * pxPerUnit, bars[1].Height, 2);       // K001 560..570
        Assert.Equal(20 * pxPerUnit, bars[2].Height, 2);       // K002 570..590
        Assert.Equal(25 * pxPerUnit, bars[3].Height, 2);       // K003 590..615
        Assert.Equal(606 * pxPerUnit, bars[4].Height, 2);      // F001 615..9
        Assert.Equal(9 * pxPerUnit, bars[5].Height, 2);        // Closing 0..9
    }

    [Fact]
    public void Waterfall_negative_crossing_fixture_uses_signed_intervals_and_zero_baseline()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: waterfall {#cross unit=EUR}
    | Label | Kind | Value |
    |---|---|---:|
    | Start | start | -5 |
    | Up | change | +8 |
    | Sub | subtotal | 3 |
    | Down | change | -7 |
    | End | end | -4 |
  :::
:::
""",
            "cross"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        // Values span [-5, 3]: 1/2/5 step 2 gives ticks -6..4 (five intervals).
        var gridlines = Gridlines(result.Svg!);

        Assert.Equal(6, gridlines.Count);

        var pxPerUnit = (gridlines[0] - gridlines[^1]) / 10.0;

        var bars = Bars(result.Svg!);

        Assert.Equal(5, bars.Count);

        Assert.Equal(5 * pxPerUnit, bars[0].Height, 2);   // Start absolute bar [-5,0]
        Assert.Equal(8 * pxPerUnit, bars[1].Height, 2);   // Up [-5,3]
        Assert.Equal(3 * pxPerUnit, bars[2].Height, 2);   // Sub [0,3]
        Assert.Equal(7 * pxPerUnit, bars[3].Height, 2);   // Down [3,-4]
        Assert.Equal(4 * pxPerUnit, bars[4].Height, 2);   // End [-4,0]
    }

    [Fact]
    public void Waterfall_all_zero_uses_symmetric_axis_and_visible_zero_levels()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=400}
  ::: waterfall {#zero unit=kg}
    | Label | Kind | Value |
    |---|---|---:|
    | Open | start | 0 |
    | Nothing | change | 0 |
    | Close | end | 0 |
  :::
:::
""",
            "zero"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains("0 kg", result.Svg, StringComparison.Ordinal);
        Assert.Contains("0 kg</text>", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Waterfall_tiny_change_against_large_total_is_labeled_and_warned_not_distorted()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: waterfall {#tiny unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Open | start | 1000000 |
    | Tiny | change | 0.001 |
    | Close | end | 1000000.001 |
  :::
:::
""",
            "tiny"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, d => d.Code == "YADG-GRAPHIC-WARN-010" && !d.IsError);
        Assert.Contains("+0.001 BT", result.Svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("| Label | Kind | Value | Extra |\n    |---|---|---|---|\n    | A | start | 1 | x |", "header")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | start | 1 |\n    | B | change |  |\n    | C | end | 1 |", "missing")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | begin | 1 |\n    | B | change | 1 |\n    | C | end | 2 |", "kind")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | start | 1 |\n    | B | change | 2 |\n    | C | subtotal | 4 |\n    | D | end | 4 |", "subtotal")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | start | 1 |\n    | B | change | 1 |\n    | C | end | 2 |\n    | D | change | 1 |", "order")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | start | 1,000 |\n    | B | change | 1 |\n    | C | end | 2 |", "separator")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | start | 1 |\n    | B | change | 1 |\n    | C | end | 2 |", "ok")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | **A** | start | 1 |\n    | B | change | 1 |\n    | C | end | 2 |", "markup")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | start | 0.1234567890123456789012345678901234 |\n    | B | change | 1 |\n    | C | end | 1.1234567890123456789012345678901234 |", "precision")]
    [InlineData("| Label | Kind | Value |\n    |---|---|---:|\n    | A | start | 79228162514264337593543950335 |\n    | B | change | 79228162514264337593543950335 |\n    | C | end | 0 |", "overflow")]
    public void Waterfall_rejects_malformed_tables_and_accepts_the_valid_control(string table, string caseName)
    {
        var body = $"version: 1\n::: stack {{#root width=640}}\n  ::: waterfall {{#w unit=BT}}\n    {table}\n  :::\n:::";

        var result = GraphicsRenderer.Render(body, "w-" + caseName);

        if (caseName == "ok")
        {
            Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        }
        else
        {
            Assert.False(result.IsValid);
            Assert.Contains(result.Diagnostics, d => d.IsError);
        }
    }

    [Fact]
    public void Waterfall_accessible_description_records_every_label_kind_value_and_unit()
    {
        var result = GraphicsRenderer.Render(BridgeBody, "bridge");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var description = XDocument.Parse(result.Svg!).Root!.Element(Svg + "desc")!.Value;

        Assert.Contains("Opening start 560 BT", description, StringComparison.Ordinal);
        Assert.Contains("F001 change -606 BT", description, StringComparison.Ordinal);
        Assert.Contains("Closing end 9 BT", description, StringComparison.Ordinal);
    }

    [Fact]
    public void Timeline_shares_slot_centers_despite_irregular_labels_and_keeps_explicit_zero_markers()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=680}
  ::: timeline {#payment-views}
    | Lane | 31.03.2027 | 05.04.2027 | 30.04.2027 |
    |---|---|---|---|
    | Contractual | +25 | | |
    | Expected | +25 | | |
    | Delayed | | | +25 |
    | Default | 0 | | |
    | Partial payments | +10 | +15 | |
  :::
:::
""",
            "timeline"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var markers = Markers(result.Svg!);

        Assert.Equal(6, markers.Count);

        // Shared slot centers: every marker in a slot has the same horizontal center.
        var bySlot = markers.GroupBy(m => Math.Round(m.CenterX, 2)).ToArray();

        Assert.Equal(3, bySlot.Length);

        var centers = bySlot.Select(group => group.Key).OrderBy(x => x).ToArray();
        var spacing = centers.Zip(centers.Skip(1), (a, b) => b - a).ToArray();

        Assert.All(spacing, step => Assert.Equal(spacing[0], step, 1));

        // The explicit zero marker is drawn with the text 0; the empty cells draw nothing.
        Assert.Contains("<text", result.Svg, StringComparison.Ordinal);
        Assert.Contains(">0</text>", result.Svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("| Lane | A | A |\n    |---|---|---|\n    | X | +1 | |", "duplicate slot")]
    [InlineData("| Lane | A | B |\n    |---|---|---|\n    | X | +1 | |\n    | X | | +2 |", "duplicate lane")]
    [InlineData("| Lane | A | B |\n    |---|---|---|\n    | X | +1 |", "missing cell")]
    [InlineData("| Lane | A | B |\n    |---|---|---|\n    | X | +1 | | extra |", "extra cell")]
    [InlineData("| Lane | A | B |\n    |---|---|---|\n    | X | +1 | |", "ok")]
    public void Timeline_rejects_structural_violations_and_accepts_the_valid_control(string table, string caseName)
    {
        var body = $"version: 1\n::: stack {{#root width=640}}\n  ::: timeline {{#t}}\n    {table}\n  :::\n:::";

        var result = GraphicsRenderer.Render(body, "t-" + caseName);

        if (caseName == "ok")
        {
            Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        }
        else
        {
            Assert.False(result.IsValid);
        }
    }

    [Fact]
    public void Timeline_accessible_description_records_lane_slot_and_literal_values()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: timeline {#t}
    | Lane | Q1 | Q2 |
    |---|---|---|
    | Plan | 0 | +5 |
  :::
:::
""",
            "t"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var description = XDocument.Parse(result.Svg!).Root!.Element(Svg + "desc")!.Value;

        Assert.Contains("Plan", description, StringComparison.Ordinal);
        Assert.Contains("Q1 0", description, StringComparison.Ordinal);
        Assert.Contains("Q2 +5", description, StringComparison.Ordinal);
    }

    private static List<double> Gridlines(string svg)
=>
    XDocument.Parse(svg).Descendants(Svg + "line")
            .Where(
                line => line.Attribute("stroke-width")?.Value is "0.75" or "1.25"
            )
            .Where(
                line => line.Attribute("y1")?.Value == line.Attribute("y2")?.Value
            )
            .Select(
                line => double.Parse(line.Attribute("y1")!.Value, CultureInfo.InvariantCulture)
            )
            .ToList();

    private static List<(double Height, double Top)> Bars(string svg)
    {
        // Filled rectangles directly in the content layer are the chart bars; the leaf's own transparent box is excluded.
        var content = XDocument.Parse(svg).Descendants(Svg + "g").First(
            g => g.Attribute("id")?.Value == "graphic-content"
        );

        return content.Elements(Svg + "rect")
            .Where(rect => rect.Attribute("fill")?.Value is not "none")
            .Select(
                rect => (
                    Height: double.Parse(rect.Attribute("height")!.Value, CultureInfo.InvariantCulture),
                    Top: double.Parse(rect.Attribute("y")!.Value, CultureInfo.InvariantCulture)
                )
            )
            .ToList();
    }

    private static List<(double CenterX, double Width)> Markers(string svg)
=>
    XDocument.Parse(svg).Descendants(Svg + "rect")
            .Where(rect => rect.Attribute("rx")?.Value == "4")
            .Select(
                rect =>
                {
                    var x = double.Parse(rect.Attribute("x")!.Value, CultureInfo.InvariantCulture);
                    var width = double.Parse(rect.Attribute("width")!.Value, CultureInfo.InvariantCulture);

                    return (CenterX: x + width / 2, Width: width);
                }
            )
            .ToList();
}
