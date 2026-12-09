using System.Globalization;
using System.Xml.Linq;
using Yadg.Core.Graphics;

namespace Yadg.IntegrationTests;

/// <summary>
/// M0027 D review corrections: exact decimal axis and running balance, interval precision and recovery,
/// and resolved chart typography for native waterfall and timeline leaves.
/// </summary>
public sealed class M0027DCorrectionTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>The largest decimal mantissa (2^96-1) with no fraction, as authored text.</summary>
    private const string DecimalLimit = "79228162514264337593543950335";

    [Fact]
    public void Waterfall_axis_handles_the_smallest_nonzero_decimal_without_zero_steps()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: waterfall {#tiny-domain}
    | Label | Kind | Value |
    |---|---|---:|
    | Open | start | 0.0000000000000000000000000001 |
    | Step | change | 0.0000000000000000000000000001 |
    | Close | end | 0.0000000000000000000000000002 |
  :::
:::
""",
            "tiny-domain"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        // Range 0..2e-28 needs one-unit steps: ticks 0, 1e-28, 2e-28 (three gridlines, strictly ordered).
        var gridlines = Gridlines(result.Svg!);

        Assert.Equal(3, gridlines.Count);
        Assert.Equal(gridlines.OrderByDescending(y => y).ToArray(), gridlines.ToArray());
        Assert.Contains(">0.0000000000000000000000000001</text>", result.Svg, StringComparison.Ordinal);
        Assert.Contains(">0.0000000000000000000000000002</text>", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Waterfall_axis_handles_a_large_crossing_zero_range_beyond_decimal_limits()
    {
        var limit = "1" + new string('0', 29);

        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: waterfall {#wide}
    | Label | Kind | Value |
    |---|---|---:|
    | Start | start | 0 |
    | Down | change | -LIMIT |
    | Up | change | +LIMIT |
    | Up again | change | +LIMIT |
    | End | end | LIMIT |
  :::
:::
""".Replace(
                "LIMIT",
                DecimalLimit,
                StringComparison.Ordinal
            ),
            "wide"
        );

        // Balances run from -M to +M (about 1.6e29 wide), beyond decimal range; exact integer units must still produce ticks.
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        var gridlines = Gridlines(result.Svg!);

        Assert.Equal(5, gridlines.Count);
        Assert.Contains(">-" + limit + "</text>", result.Svg, StringComparison.Ordinal);
        Assert.Contains(">" + limit + "</text>", result.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Waterfall_tiny_interval_in_a_huge_range_is_labeled_warned_and_not_inflated()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: waterfall {#tiny-huge unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Start | start | -LIMIT |
    | Nudge | change | +1 |
    | End | end | -79228162514264337593543950334 |
  :::
:::
""".Replace(
                "LIMIT",
                DecimalLimit,
                StringComparison.Ordinal
            ),
            "tiny-huge"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.Contains(result.Diagnostics, d => d.Code == "YADG-GRAPHIC-WARN-010" && !d.IsError);
        Assert.Contains("+1 BT", result.Svg, StringComparison.Ordinal);

        // Only the start and end intervals are bars; the unresolvable nudge is a level tick, not an inflated rectangle.
        var bars = Bars(result.Svg!);

        Assert.Equal(2, bars.Count);
        Assert.All(bars, bar => Assert.True(bar.Height > 1, $"bar height {bar.Height} is not a substantial interval"));
    }

    [Fact]
    public void Waterfall_rejects_an_unrepresentable_running_balance_with_a_source_located_diagnostic()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: waterfall {#reject unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Start | start | LIMIT |
    | Half | change | +0.5 |
    | End | end | 1 |
  :::
:::
""".Replace(
                "LIMIT",
                DecimalLimit,
                StringComparison.Ordinal
            ),
            "reject"
        );

        // Decimal addition would round this balance silently; the exact reconciliation must reject it.
        Assert.False(result.IsValid);

        var error = Assert.Single(result.Diagnostics, d => d.IsError);

        Assert.Contains("running balance", error.Message, StringComparison.Ordinal);
        Assert.Contains("rounded", error.Message, StringComparison.Ordinal);
        Assert.NotNull(error.Location);
    }

    [Fact]
    public void Waterfall_exact_reconciliation_control_accepts_a_representable_fractional_balance()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=640}
  ::: waterfall {#control unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Start | start | 1000000000000000000000000000.5 |
    | Half | change | +0.5 |
    | End | end | 1000000000000000000000000001 |
  :::
:::
""",
            "control"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
    }

    [Fact]
    public void Chart_text_uses_the_inherited_and_local_resolved_typography_for_both_leaves()
    {
        var result = GraphicsRenderer.Render(
            """
version: 1
::: stack {#root width=720 font-role=mono font-style=italic color=$accent}
  ::: stack {#inner font-weight=bold}
    ::: waterfall {#w unit=BT font-style=normal}
      | Label | Kind | Value |
      |---|---|---:|
      | Opening | start | 560 |
      | Sale | change | -60 |
      | Closing | end | 500 |
    :::
    ::: timeline {#t}
      | Lane | Q1 | Q2 |
      |---|---|---|
      | Plan | +5 | |
    :::
  :::
:::
""",
            "typography"
        );

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        // The resolved palette accent is the timeline marker stroke; the inherited colour must paint chart text with it.
        var accent = XDocument.Parse(result.Svg!).Descendants(Svg + "rect")
            .Single(
                rect => rect.Attribute("rx")?.Value == "4"
            )
            .Attribute(
                "stroke"
            )!.Value;

        // Inherited from the stack: mono role, bold weight (inner stack), and colour; local override: waterfall style normal.
        var opening = TextNode(result.Svg!, "Opening");

        Assert.StartsWith("Courier New", opening.Attribute("font-family")!.Value, StringComparison.Ordinal);
        Assert.Equal("bold", opening.Attribute("font-weight")!.Value);
        Assert.Equal("normal", opening.Attribute("font-style")!.Value);
        Assert.Equal(accent, opening.Attribute("fill")!.Value);

        var plan = TextNode(result.Svg!, "Plan");

        Assert.StartsWith("Courier New", plan.Attribute("font-family")!.Value, StringComparison.Ordinal);
        Assert.Equal("bold", plan.Attribute("font-weight")!.Value);
        Assert.Equal("italic", plan.Attribute("font-style")!.Value);
        Assert.Equal(accent, plan.Attribute("fill")!.Value);
    }

    [Fact]
    public void Timeline_measurement_uses_the_resolved_role_and_weight_that_are_painted()
    {
        // Identical content; only the inherited role and weight change. Measured marker widths must follow the painted face.
        var sans = MarkerWidth(
            """
version: 1
::: stack {#root width=640 font-role=sans font-weight=normal}
  ::: timeline {#t}
    | Lane | Q1 |
    |---|---|
    | Plan | WWWWWWWW |
  :::
:::
"""
        );

        var mono = MarkerWidth(
            """
version: 1
::: stack {#root width=640 font-role=mono font-weight=bold}
  ::: timeline {#t}
    | Lane | Q1 |
    |---|---|
    | Plan | WWWWWWWW |
  :::
:::
"""
        );

        Assert.NotEqual(sans, mono, 3);
    }

    private static double MarkerWidth(string body)
    {
        var result = GraphicsRenderer.Render(body, "marker");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));

        return XDocument.Parse(result.Svg!).Descendants(Svg + "rect")
            .Where(rect => rect.Attribute("rx")?.Value == "4")
            .Select(
                rect => double.Parse(rect.Attribute("width")!.Value, CultureInfo.InvariantCulture)
            )
            .Single();
    }

    private static XElement TextNode(string svg, string text) =>
        XDocument.Parse(svg).Descendants(Svg + "text").Single(node => node.Value == text);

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
}
