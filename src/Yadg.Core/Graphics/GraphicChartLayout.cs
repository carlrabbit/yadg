using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Yadg.Core.Graphics;

/// <summary>
/// Resolved chart text presentation: the inherited and local role, weight, style and colour that both measurement
/// and painting use, so the measured width is the width that is drawn.
/// </summary>
internal sealed record ChartTypography(
    string Role,
    string Weight,
    string Style,
    string Ink
)
{
    public string Family =>
        Role == "mono"
            ? "Courier New, Liberation Mono, monospace"
            : "Arial, Liberation Sans, sans-serif";
}

/// <summary>Shared measurement, wrapping and SVG text emission for native chart leaves (M0027 D1/D2).</summary>
internal abstract class ChartLayoutBase(
    Func<string, double, string, string, string, double> measure,
    IReadOnlyDictionary<string, string> palette,
    double fontSize,
    double lineHeight,
    ChartTypography typography
)
{
    public static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    protected const double ColumnGap = 12;
    protected const double MinimumColumn = 24;

    protected readonly IReadOnlyDictionary<string, string> palette = palette;
    protected readonly double fontSize = fontSize;
    protected readonly ChartTypography typography = typography;

    /// <summary>Primary chart text colour (the resolved node colour); semantic colours keep the palette.</summary>
    protected string Ink => typography.Ink;

    protected double LineBox => fontSize * lineHeight;

    protected string Color(string name) => palette.TryGetValue(name, out var value) ? value : "#000000";

    protected double Width(string text) => measure(text, fontSize, typography.Role, typography.Weight, typography.Style);

    protected double LargestToken(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).DefaultIfEmpty(string.Empty).Max(Width);

    /// <summary>Greedy wrap at whitespace. An unbreakable token stays whole; callers size columns to contain them.</summary>
    protected List<string> Wrap(string text, double maxWidth)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        List<string> lines = new();
        var current = string.Empty;

        foreach (var word in words)
        {
            var candidate = current.Length == 0 ? word : current + " " + word;

            if (current.Length > 0 && Width(candidate) > maxWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0 || lines.Count == 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    protected double MaxLineWidth(IEnumerable<string> lines) => lines.DefaultIfEmpty(string.Empty).Max(Width);

    protected XElement Text(
        double x,
        double baseline,
        string text,
        string fill,
        string anchor,
        double size
    )
=> new(
    Svg + "text",
    new XAttribute("x", F(x)),
    new XAttribute("y", F(baseline)),
    new XAttribute("font-size", F(size)),
    new XAttribute("font-family", typography.Family),
    new XAttribute("font-weight", typography.Weight),
    new XAttribute("font-style", typography.Style),
    new XAttribute("fill", fill),
    new XAttribute("text-anchor", anchor),
    new XText(text)
);

    /// <summary>Baseline of the n-th wrapped line whose box starts at top.</summary>
    protected double BaselineOf(double top, int line) => top + LineBox * line + fontSize * 0.8;

    protected static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>Vertical-axis waterfall of signed balances (M0027 D1).</summary>
internal sealed class WaterfallLayout(
    WaterfallChart chart,
    Func<string, double, string, string, string, double> measure,
    IReadOnlyDictionary<string, string> palette,
    double fontSize,
    double lineHeight,
    ChartTypography typography
) : ChartLayoutBase(measure, palette, fontSize, lineHeight, typography)
{
    /// <summary>Smallest bar height that survives SVG serialization at three decimals (half a thousandth of a unit).</summary>
    private const double MinimumVisibleExtent = 0.0005;

    private readonly WaterfallAxis axis = WaterfallAxis.Compute(chart.Steps);
    private readonly List<string> warnings = new();

    public IReadOnlyList<string> Warnings => warnings;

    private string ValueLabel(WaterfallStep step) =>
        string.IsNullOrEmpty(chart.Unit)
            ? WaterfallChart.DisplayValue(step)
            : WaterfallChart.DisplayValue(step) + " " + chart.Unit;

    private string Tick(BigInteger units) => ExactDecimal.Format(units, axis.Scale);

    private double TickWidth => axis.Ticks.Max(tick => Width(Tick(tick)));

    private double AxisWidth => TickWidth + 12;

    /// <summary>Equal column pitch: the widest per-column minimum (unbreakable label, value label, 24) plus the gap.</summary>
    private double MinimumPitch =>
        chart.Steps.Max(
            step => Math.Max(
                Math.Max(LargestToken(step.Label), Width(ValueLabel(step))),
                MinimumColumn
            ) + ColumnGap
        );

    public double MinimumWidth => AxisWidth + chart.Steps.Count * MinimumPitch;

    public double PreferredWidth => MinimumWidth;

    private double Pitch(double width) => Math.Max(MinimumPitch, (width - AxisWidth) / chart.Steps.Count);

    private double TopReserve => LineBox + 8;

    private double BottomReserve(double pitch) =>
        chart.Steps.Max(step => Wrap(step.Label, pitch - ColumnGap).Count) * LineBox + 8;

    public double NaturalHeight(double width)
    {
        var pitch = Pitch(width);

        return TopReserve + WaterfallChart.DefaultPlotHeight + BottomReserve(pitch);
    }

    public string Description()
    {
        var unit = string.IsNullOrEmpty(chart.Unit) ? string.Empty : " " + chart.Unit;

        return "Waterfall: " + string.Join(
            "; ",
            chart.Steps.Select(step => $"{step.Label} {step.Kind} {WaterfallChart.DisplayValue(step)}{unit}")
        ) + ".";
    }

    public List<XElement> Draw(
        double x0,
        double y0,
        double width,
        double height
    )
    {
        List<XElement> elements = new();
        var pitch = Pitch(width);
        var plotTop = y0 + TopReserve;
        var plotBottom = y0 + height - BottomReserve(pitch);
        var plotLeft = x0 + AxisWidth;
        var scale = plotBottom - plotTop;
        var range = axis.Upper - axis.Lower;

        // Positions are ratios of exact integers. Interval extents are computed from exact differences,
        // never by subtracting two nearly equal floating-point coordinates.
        double Y(BigInteger units) => plotBottom - (double)(units - axis.Lower) / (double)range * scale;

        double Extent(BigInteger high, BigInteger low) => scale * (double)(high - low) / (double)range;

        BigInteger Units(ExactDecimal value) => value.ScaledTo(axis.Scale).Mantissa;

        // Gridlines and tick labels: every tick, including the zero baseline.
        foreach (var tick in axis.Ticks)
        {
            var y = Y(tick);
            var isZero = tick.IsZero;

            elements.Add(
                new XElement(
                    Svg + "line",
                    new XAttribute("x1", F(plotLeft)),
                    new XAttribute("y1", F(y)),
                    new XAttribute("x2", F(x0 + width)),
                    new XAttribute("y2", F(y)),
                    new XAttribute("stroke", isZero ? Color("connector") : Color("rule")),
                    new XAttribute("stroke-width", isZero ? "1.25" : "0.75")
                )
            );

            elements.Add(Text(plotLeft - 6, y + fontSize * 0.35, Tick(tick), Color("muted"), "end", fontSize));
        }

        elements.Add(
            new XElement(
                Svg + "line",
                new XAttribute("x1", F(plotLeft)),
                new XAttribute("y1", F(plotTop)),
                new XAttribute("x2", F(plotLeft)),
                new XAttribute("y2", F(plotBottom)),
                new XAttribute("stroke", Color("connector")),
                new XAttribute("stroke-width", "1")
            )
        );

        if (!string.IsNullOrEmpty(chart.Unit))
        {
            elements.Add(Text(x0, y0 + LineBox * 0.8, chart.Unit, Color("muted"), "start", fontSize));
        }

        var barWidth = pitch - ColumnGap;

        double CenterOf(int index) => plotLeft + (index + 0.5) * pitch;

        // Running-balance connectors run from each step to the next, never after the last.
        for (var index = 0; index < chart.Steps.Count - 1; index++)
        {
            var level = Y(Units(chart.Steps[index].To));

            elements.Add(
                new XElement(
                    Svg + "line",
                    new XAttribute("x1", F(CenterOf(index) + barWidth / 2)),
                    new XAttribute("y1", F(level)),
                    new XAttribute("x2", F(CenterOf(index + 1) - barWidth / 2)),
                    new XAttribute("y2", F(level)),
                    new XAttribute("stroke", Color("connector")),
                    new XAttribute("stroke-width", "1")
                )
            );
        }

        for (var index = 0; index < chart.Steps.Count; index++)
        {
            var step = chart.Steps[index];
            var center = CenterOf(index);
            var fromUnits = Units(step.From);
            var toUnits = Units(step.To);
            var high = BigInteger.Max(fromUnits, toUnits);
            var low = BigInteger.Min(fromUnits, toUnits);
            var top = Y(high);
            var extent = Extent(high, low);

            var fill = step.Kind == "change"
                ? step.Delta.Sign > 0
                    ? Color("positive")
                    : step.Delta.Sign < 0
                        ? Color("negative")
                        : Color("muted")
                : Color("accent");

            // A nonzero interval that cannot be drawn at serialization precision keeps its exact label, is marked
            // at its level with a zero-thickness tick, and is never inflated to a minimum bar height.
            var drawable = high != low && extent >= MinimumVisibleExtent;

            if (high != low && !drawable)
            {
                warnings.Add(
                    $"Waterfall interval '{step.Label}' is too small to resolve at SVG coordinate precision; its exact value is labeled."
                );
            }

            if (drawable)
            {
                elements.Add(
                    new XElement(
                        Svg + "rect",
                        new XAttribute("x", F(center - barWidth / 2)),
                        new XAttribute("y", F(top)),
                        new XAttribute("width", F(barWidth)),
                        new XAttribute("height", F(extent)),
                        new XAttribute("fill", fill)
                    )
                );
            }
            else
            {
                // A zero-thickness level tick marks the location of a zero or unresolvable interval without inventing magnitude.
                elements.Add(
                    new XElement(
                        Svg + "line",
                        new XAttribute("x1", F(center - barWidth / 2)),
                        new XAttribute("y1", F(top)),
                        new XAttribute("x2", F(center + barWidth / 2)),
                        new XAttribute("y2", F(top)),
                        new XAttribute("stroke", Ink),
                        new XAttribute("stroke-width", "2")
                    )
                );
            }

            elements.Add(Text(center, top - 4, ValueLabel(step), Ink, "middle", fontSize));
        }

        // Category labels below the plot, confined to their own column lanes.
        for (var index = 0; index < chart.Steps.Count; index++)
        {
            var lines = Wrap(chart.Steps[index].Label, pitch - ColumnGap);

            for (var line = 0; line < lines.Count; line++)
            {
                elements.Add(
                    Text(
                        CenterOf(index),
                        BaselineOf(plotBottom + 8, line),
                        lines[line],
                        Ink,
                        "middle",
                        fontSize
                    )
                );
            }
        }

        return elements;
    }
}

/// <summary>
/// Exact axis in scaled integer units (value = units × 10^-Scale): 1/2/5 × 10^k steps, at most six intervals,
/// always including zero. Integer arithmetic has no overflow, no zero step and no precision loss at any supported scale.
/// </summary>
internal sealed record WaterfallAxis(
    int Scale,
    BigInteger Lower,
    BigInteger Upper,
    IReadOnlyList<BigInteger> Ticks
)
{
    private const int MaxExponent = 400;

    public static WaterfallAxis Compute(IReadOnlyList<WaterfallStep> steps)
    {
        var scale = steps.Max(step => Math.Max(step.Delta.Scale, Math.Max(step.From.Scale, step.To.Scale)));
        List<BigInteger> endpoints = [BigInteger.Zero];

        foreach (var step in steps)
        {
            endpoints.Add(step.From.ScaledTo(scale).Mantissa);
            endpoints.Add(step.To.ScaledTo(scale).Mantissa);
        }

        var min = endpoints.Min();
        var max = endpoints.Max();

        if (min.IsZero && max.IsZero)
        {
            min = -BigInteger.Pow(10, scale);
            max = BigInteger.Pow(10, scale);
        }

        for (var exponent = 0; exponent < MaxExponent; exponent++)
        {
            var unit = BigInteger.Pow(10, exponent);

            foreach (var mantissa in new BigInteger[] { 1, 2, 5 })
            {
                var step = mantissa * unit;
                var lower = FloorDiv(min, step) * step;
                var upper = CeilDiv(max, step) * step;
                var count = (upper - lower) / step;

                if (count >= 1 && count <= 6)
                {
                    List<BigInteger> ticks = new();

                    for (var index = 0; index <= (int)count; index++)
                    {
                        ticks.Add(lower + index * step);
                    }

                    return new(scale, lower, upper, ticks);
                }
            }
        }

        // Unreachable: a step at least as large as the range always yields at most three intervals.
        throw new InvalidOperationException("No waterfall axis step within six intervals exists.");
    }

    private static BigInteger FloorDiv(BigInteger value, BigInteger step)
    {
        var quotient = BigInteger.DivRem(value, step, out var remainder);

        return remainder.Sign < 0 ? quotient - 1 : quotient;
    }

    private static BigInteger CeilDiv(BigInteger value, BigInteger step)
    {
        var quotient = BigInteger.DivRem(value, step, out var remainder);

        return remainder.Sign > 0 ? quotient + 1 : quotient;
    }
}

/// <summary>Discrete event timeline with shared slot centers and explicit literal markers (M0027 D2).</summary>
internal sealed class TimelineLayout(
    TimelineChart chart,
    Func<string, double, string, string, string, double> measure,
    IReadOnlyDictionary<string, string> palette,
    double fontSize,
    double lineHeight,
    ChartTypography typography
) : ChartLayoutBase(measure, palette, fontSize, lineHeight, typography)
{
    private double LabelColumn => Math.Max(
        chart.Lanes.Max(lane => LargestToken(lane.Name)),
        MinimumColumn
    ) + 16;

    private double SlotMinimum => Math.Max(
        chart.Slots.Max(slot => LargestToken(slot)),
        chart.Lanes.SelectMany(lane => lane.Markers).Where(marker => marker is not null)
            .Select(
                marker => LargestToken(marker!) + 16
            )
            .DefaultIfEmpty(
                MinimumColumn
            )
            .Max()
    ) + ColumnGap;

    public double MinimumWidth => LabelColumn + chart.Slots.Count * SlotMinimum;

    public double PreferredWidth => MinimumWidth;

    private double Pitch(double width) => Math.Max(SlotMinimum, (width - LabelColumn) / chart.Slots.Count);

    private double HeaderHeight(double pitch) =>
        chart.Slots.Max(slot => Wrap(slot, pitch - ColumnGap).Count) * LineBox + 8;

    private double RowHeight(TimelineLane lane, double pitch)
    {
        var laneLines = Wrap(lane.Name, LabelColumn - 16).Count * LineBox;

        var markerHeight = lane.Markers
            .Where(marker => marker is not null)
            .Select(
                marker => Wrap(marker!, pitch - ColumnGap - 16).Count * LineBox + 8
            )
            .DefaultIfEmpty(
                0
            )
            .Max();

        return Math.Max(LineBox, Math.Max(laneLines, markerHeight)) + 16;
    }

    public double NaturalHeight(double width)
    {
        var pitch = Pitch(width);

        return HeaderHeight(pitch) + chart.Lanes.Sum(lane => RowHeight(lane, pitch));
    }

    public string Description()
    {
        var slots = string.Join(", ", chart.Slots);

        var lanes = string.Join(
            "; ",
            chart.Lanes.Select(
                lane => $"{lane.Name}: " + string.Join(
                    ", ",
                    chart.Slots.Select((slot, index) => lane.Markers[index] is { } marker ? $"{slot} {marker}" : null)
                        .Where(
                            entry => entry is not null
                        )
                )
            )
        );

        return $"Timeline slots: {slots}. Lanes: {lanes}.";
    }

    public List<XElement> Draw(
        double x0,
        double y0,
        double width,
        double height
    )
    {
        List<XElement> elements = new();
        var pitch = Pitch(width);
        var headerHeight = HeaderHeight(pitch);
        var naturalRows = chart.Lanes.Sum(lane => RowHeight(lane, pitch));
        var extra = Math.Max(0, height - headerHeight - naturalRows);
        var rowExtra = extra / chart.Lanes.Count;
        var slotCenter = (int index) => x0 + LabelColumn + (index + 0.5) * pitch;

        // Shared slot headings, centered above each slot.
        for (var index = 0; index < chart.Slots.Count; index++)
        {
            var lines = Wrap(chart.Slots[index], pitch - ColumnGap);

            for (var line = 0; line < lines.Count; line++)
            {
                elements.Add(Text(slotCenter(index), y0 + BaselineOf(4, line), lines[line], Ink, "middle", fontSize));
            }
        }

        // Dashed guides and lane rules first, so markers with opaque surfaces mask them.
        double rowTop = y0 + headerHeight;
        double[] rowTops = new double[chart.Lanes.Count];
        double[] rowHeights = new double[chart.Lanes.Count];

        for (var lane = 0; lane < chart.Lanes.Count; lane++)
        {
            rowTops[lane] = rowTop;
            rowHeights[lane] = RowHeight(chart.Lanes[lane], pitch) + rowExtra;
            rowTop += rowHeights[lane];
        }

        var bottom = rowTop;

        for (var index = 0; index < chart.Slots.Count; index++)
        {
            elements.Add(
                new XElement(
                    Svg + "line",
                    new XAttribute("x1", F(slotCenter(index))),
                    new XAttribute("y1", F(y0 + headerHeight)),
                    new XAttribute("x2", F(slotCenter(index))),
                    new XAttribute("y2", F(bottom)),
                    new XAttribute("stroke", Color("muted")),
                    new XAttribute("stroke-width", "1"),
                    new XAttribute("stroke-dasharray", "4 4")
                )
            );
        }

        for (var lane = 0; lane < chart.Lanes.Count; lane++)
        {
            var center = rowTops[lane] + rowHeights[lane] / 2;

            elements.Add(
                new XElement(
                    Svg + "line",
                    new XAttribute("x1", F(x0 + LabelColumn)),
                    new XAttribute("y1", F(center)),
                    new XAttribute("x2", F(x0 + width)),
                    new XAttribute("y2", F(center)),
                    new XAttribute("stroke", Color("rule")),
                    new XAttribute("stroke-width", "1")
                )
            );

            var laneLines = Wrap(chart.Lanes[lane].Name, LabelColumn - 16);
            var laneTop = center - laneLines.Count * LineBox / 2;

            for (var line = 0; line < laneLines.Count; line++)
            {
                elements.Add(Text(x0 + 8, BaselineOf(laneTop, line), laneLines[line], Ink, "start", fontSize));
            }
        }

        // Markers: opaque surface, accent border and text, centered on the shared slot center.
        for (var lane = 0; lane < chart.Lanes.Count; lane++)
        {
            var center = rowTops[lane] + rowHeights[lane] / 2;

            for (var index = 0; index < chart.Slots.Count; index++)
            {
                if (chart.Lanes[lane].Markers[index] is not { } marker)
                {
                    continue;
                }

                var lines = Wrap(marker, pitch - ColumnGap - 16);
                var markerWidth = MaxLineWidth(lines) + 16;
                var markerHeight = lines.Count * LineBox + 8;
                var left = slotCenter(index) - markerWidth / 2;
                var top = center - markerHeight / 2;

                elements.Add(
                    new XElement(
                        Svg + "rect",
                        new XAttribute("x", F(left)),
                        new XAttribute("y", F(top)),
                        new XAttribute("width", F(markerWidth)),
                        new XAttribute("height", F(markerHeight)),
                        new XAttribute("rx", "4"),
                        new XAttribute("fill", Color("surface")),
                        new XAttribute("stroke", Color("accent")),
                        new XAttribute("stroke-width", "1.25")
                    )
                );

                for (var line = 0; line < lines.Count; line++)
                {
                    elements.Add(
                        Text(
                            slotCenter(index),
                            BaselineOf(top + 4, line),
                            lines[line],
                            Color("accent"),
                            "middle",
                            fontSize
                        )
                    );
                }
            }
        }

        return elements;
    }
}
