using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Yadg.Core.Graphics;

/// <summary>A parsed cell: plain literal text and whether the author wrote it (Markdig authored-empty versus normalized-missing).</summary>
internal sealed record ChartCell(
    string Text,
    bool Authored,
    int Line
);

/// <summary>The single Markdown pipe table that is the entire body of a native waterfall or timeline leaf (M0027 D1/D2).</summary>
internal sealed record ChartTable(
    IReadOnlyList<ChartCell> Header,
    IReadOnlyList<IReadOnlyList<ChartCell>> Rows
);

internal sealed record ChartError(int Line, string Message);

internal static class GraphicChartTables
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePipeTables(
        new PipeTableOptions { RequireHeaderSeparator = true, UseHeaderForColumnCount = false }
    ).Build();

    /// <summary>
    /// Reads exactly one pipe table with a declared column count. Excess cells and missing cells are errors
    /// and no authored cell is silently dropped. Cell content must be plain literal text.
    /// </summary>
    public static bool TryParse(
        GraphicMarkdown body,
        out ChartTable? table,
        List<ChartError> errors
    )
    {
        table = null;

        var ast = Markdown.Parse(body.Source, Pipeline);
        var blocks = ast.Where(block => block is not LinkReferenceDefinitionGroup).ToArray();

        if (blocks.Length != 1 || blocks[0] is not Table markdownTable)
        {
            errors.Add(new(body.Line, "The body must be exactly one Markdown pipe table."));
            return false;
        }

        var rows = markdownTable.OfType<TableRow>().ToArray();
        var header = rows.FirstOrDefault(row => row.IsHeader);

        if (header is null)
        {
            errors.Add(new(body.Line + markdownTable.Line, "The table must have a header row."));
            return false;
        }

        var declared = header.OfType<TableCell>().Count(cell => cell.Any());

        if (declared == 0 || declared > markdownTable.ColumnDefinitions.Count)
        {
            errors.Add(new(body.Line + markdownTable.Line, "The table header must declare at least one column."));
            return false;
        }

        var headerCells = ReadRow(header, declared, body.Line, errors, requireAll: true);

        List<IReadOnlyList<ChartCell>> dataRows = new();

        foreach (var row in rows.Where(row => !row.IsHeader))
        {
            var cells = ReadRow(row, declared, body.Line, errors, requireAll: false);

            if (cells is not null)
            {
                dataRows.Add(cells);
            }
        }

        if (headerCells is null || errors.Count > 0)
        {
            return false;
        }

        table = new(headerCells, dataRows);
        return true;
    }

    private static IReadOnlyList<ChartCell>? ReadRow(
        TableRow row,
        int declared,
        int bodyLine,
        List<ChartError> errors,
        bool requireAll
    )
    {
        var sourceCells = row.OfType<TableCell>().ToArray();
        var line = bodyLine + row.Line;
        List<ChartCell> result = new();
        bool ok = true;

        if (sourceCells.Length > declared)
        {
            errors.Add(
                new(
                    line,
                    $"Table row has {sourceCells.Length} cells; the header declares {declared}. Excess cells are never discarded."
                )
            );

            ok = false;
        }

        for (var index = 0; index < declared; index++)
        {
            var cell = index < sourceCells.Length ? sourceCells[index] : null;

            if (cell is null || !cell.Any())
            {
                errors.Add(new(line, $"Table row is missing cell {index + 1} of {declared}."));
                ok = false;
                result.Add(new(string.Empty, false, line));
                continue;
            }

            var paragraph = cell.OfType<ParagraphBlock>().FirstOrDefault();
            StringBuilder builder = new();

            if (paragraph?.Inline is { } inline)
            {
                foreach (var child in inline)
                {
                    if (child is LiteralInline literal)
                    {
                        builder.Append(literal.Content.ToString());
                    }
                    else if (child is LineBreakInline)
                    {
                        continue;
                    }
                    else
                    {
                        errors.Add(
                            new(line, "Table cells must contain plain literal text; inline markup is not supported.")
                        );

                        ok = false;
                        break;
                    }
                }
            }

            result.Add(new(builder.ToString().Trim(), true, line));
        }

        if (requireAll && !ok)
        {
            return null;
        }

        return ok ? result : null;
    }
}

/// <summary>
/// Exact decimal value: mantissa × 10^-scale with no rounding. The supported domain is the exact decimal
/// domain of System.Decimal (scale 0–28, mantissa magnitude at most 2^96−1 after trailing-zero normalization);
/// every value and running balance is checked against it instead of relying on rounding arithmetic.
/// </summary>
internal readonly record struct ExactDecimal(BigInteger Mantissa, int Scale)
{
    private static readonly BigInteger DecimalMantissaLimit = (BigInteger.One << 96) - BigInteger.One;

    public static readonly ExactDecimal Zero = new(BigInteger.Zero, 0);

    public bool IsZero => Mantissa.IsZero;

    public int Sign => Mantissa.Sign;

    public bool IsDecimalRepresentable =>
        Scale is >= 0 and <= 28 && BigInteger.Abs(Mantissa) <= DecimalMantissaLimit;

    /// <summary>Parses a signed decimal already validated by the waterfall value pattern. Returns false when it lies outside the exact decimal domain.</summary>
    public static bool TryParseSigned(string text, out ExactDecimal value)
    {
        var negative = text.StartsWith('-');
        var unsigned = text.TrimStart('+', '-');
        var parts = unsigned.Split('.');
        var fraction = parts.Length > 1 ? parts[1] : string.Empty;
        var magnitude = BigInteger.Parse(parts[0] + fraction, NumberStyles.None, CultureInfo.InvariantCulture);

        value = new ExactDecimal(negative ? -magnitude : magnitude, fraction.Length).Normalized();

        return value.IsDecimalRepresentable;
    }

    /// <summary>Removes trailing fractional zeros so equal values have one representation.</summary>
    public ExactDecimal Normalized()
    {
        if (Mantissa.IsZero)
        {
            return Zero;
        }

        var mantissa = Mantissa;
        var scale = Scale;

        while (scale > 0 && (mantissa % 10).IsZero)
        {
            mantissa /= 10;
            scale--;
        }

        return new(mantissa, scale);
    }

    public ExactDecimal ScaledTo(int scale) => new(Mantissa * BigInteger.Pow(10, scale - Scale), scale);

    /// <summary>Exact sum with no rounding; the caller decides whether the result is representable.</summary>
    public static ExactDecimal Add(ExactDecimal left, ExactDecimal right)
    {
        var scale = Math.Max(left.Scale, right.Scale);
        var sum = left.ScaledTo(scale).Mantissa + right.ScaledTo(scale).Mantissa;

        return new ExactDecimal(sum, scale).Normalized();
    }

    /// <summary>Plain decimal text with trailing fractional zeros removed; no exponent or separators.</summary>
    public static string Format(BigInteger mantissa, int scale)
    {
        if (mantissa.IsZero)
        {
            return "0";
        }

        var digits = BigInteger.Abs(mantissa).ToString(CultureInfo.InvariantCulture);

        if (scale > 0)
        {
            digits = digits.PadLeft(scale + 1, '0');

            var fraction = digits[^scale..].TrimEnd('0');

            digits = digits[..^scale] + (fraction.Length > 0 ? "." + fraction : string.Empty);
        }

        return (mantissa.Sign < 0 ? "-" : string.Empty) + digits;
    }

    public override string ToString() => Format(Mantissa, Scale);
}

/// <summary>Waterfall (D1): signed decimal running balance with a truthful quantitative axis.</summary>
internal sealed class WaterfallChart
{
    public const double DefaultPlotHeight = 220;
    public const double MinimumPlotHeight = 160;
    private const double ColumnGap = 12;
    private const double MinimumColumn = 24;

    private static readonly Regex ValuePattern = new(@"^[+-]?\d+(?:\.\d+)?$", RegexOptions.CultureInvariant);

    public required IReadOnlyList<WaterfallStep> Steps
    {
        get; init;
    }

    public required string Unit
    {
        get; init;
    }

    public static bool TryParse(
        ChartTable table,
        string unit,
        List<ChartError> errors,
        int line,
        out WaterfallChart? chart
    )
    {
        chart = null;

        if (!table.Header.Select(cell => cell.Text).SequenceEqual(["Label", "Kind", "Value"], StringComparer.Ordinal))
        {
            errors.Add(new(line, "Waterfall header must be exactly Label | Kind | Value (case-sensitive)."));
            return false;
        }

        List<WaterfallStep> steps = new();
        var balance = ExactDecimal.Zero;

        for (var index = 0; index < table.Rows.Count; index++)
        {
            var row = table.Rows[index];
            var rowLine = row[0].Line;
            var label = row[0].Text;
            var kind = row[1].Text;
            var valueText = row[2].Text;

            if (label.Length == 0)
            {
                errors.Add(new(rowLine, "Waterfall labels must not be empty."));
                continue;
            }

            if (kind is not (
                "start"
                or "change"
                or "subtotal"
                or "end"
            ))
            {
                errors.Add(new(rowLine, $"Unknown waterfall kind '{kind}'; expected start, change, subtotal, or end."));
                continue;
            }

            if (!ValuePattern.IsMatch(valueText))
            {
                errors.Add(
                    new(
                        rowLine,
                        $"Waterfall value '{valueText}' must be a finite signed decimal without separators or exponent."
                    )
                );

                continue;
            }

            if (!ExactDecimal.TryParseSigned(valueText, out var value))
            {
                errors.Add(
                    new(
                        rowLine,
                        $"Waterfall value '{valueText}' cannot be represented exactly in the supported decimal domain."
                    )
                );

                continue;
            }

            bool first = index == 0;
            bool last = index == table.Rows.Count - 1;

            if (kind == "start" && !first)
            {
                errors.Add(new(rowLine, "A start row is allowed only as the first row."));
                continue;
            }

            if (kind == "end" && !last)
            {
                errors.Add(new(rowLine, "An end row is allowed only as the last row."));
                continue;
            }

            if (first && kind != "start")
            {
                errors.Add(new(rowLine, "The first waterfall row must be a start row."));
                continue;
            }

            if (last && kind != "end")
            {
                errors.Add(new(rowLine, "The last waterfall row must be an end row."));
                continue;
            }

            switch (kind)
            {
                case "start":
                    balance = value;
                    steps.Add(new(label, kind, valueText, ExactDecimal.Zero, value, value));
                    break;
                case "change":
                    var next = ExactDecimal.Add(balance, value);

                    // Exact reconciliation: a balance outside the decimal domain is rejected, never silently rounded.
                    if (!next.IsDecimalRepresentable)
                    {
                        errors.Add(
                            new(
                                rowLine,
                                $"Waterfall running balance after '{label}' cannot be represented exactly in the supported decimal domain; the reconciliation is rejected rather than rounded."
                            )
                        );

                        return false;
                    }

                    steps.Add(new(label, kind, valueText, balance, next, value));
                    balance = next;
                    break;
                default:
                    if (!value.Equals(balance))
                    {
                        errors.Add(
                            new(
                                rowLine,
                                $"{kind} '{label}' value {valueText} does not equal the running balance {balance}."
                            )
                        );

                        continue;
                    }

                    steps.Add(new(label, kind, valueText, ExactDecimal.Zero, value, value));
                    break;
            }
        }

        if (steps.Count < 3
            || steps[0].Kind != "start"
            || steps[^1].Kind != "end")
        {
            errors.Add(new(line, "A waterfall requires a first start row, a last end row, and at least one change."));
            return false;
        }

        if (!steps.Any(step => step.Kind == "change"))
        {
            errors.Add(new(line, "A waterfall requires at least one change row."));
            return false;
        }

        if (errors.Count > 0)
        {
            return false;
        }

        chart = new WaterfallChart { Steps = steps, Unit = unit };
        return true;
    }

    /// <summary>Signed display: changes carry an explicit sign, absolute balances keep the authored spelling.</summary>
    public static string DisplayValue(WaterfallStep step)
    {
        if (step.Kind != "change")
        {
            return step.ValueText;
        }

        if (step.Delta.IsZero)
        {
            return "0";
        }

        var digits = step.ValueText.TrimStart('+', '-');

        return (step.Delta.Sign < 0 ? "-" : "+") + digits;
    }
}

internal sealed record WaterfallStep(
    string Label,
    string Kind,
    string ValueText,
    ExactDecimal From,
    ExactDecimal To,
    ExactDecimal Delta
);

/// <summary>Timeline (D2): explicitly discrete categorical slots, lanes, and literal markers.</summary>
internal sealed class TimelineChart
{
    public required IReadOnlyList<string> Slots
    {
        get; init;
    }

    public required IReadOnlyList<TimelineLane> Lanes
    {
        get; init;
    }

    public static bool TryParse(
        ChartTable table,
        List<ChartError> errors,
        int line,
        out TimelineChart? chart
    )
    {
        chart = null;

        if (table.Header.Count < 2 || table.Header[0].Text != "Lane")
        {
            errors.Add(new(line, "Timeline header must start with Lane and declare at least one slot."));
            return false;
        }

        var slots = table.Header.Skip(1).Select(cell => cell.Text).ToArray();

        if (slots.Any(slot => slot.Length == 0))
        {
            errors.Add(new(line, "Timeline slot labels must not be empty."));
        }

        if (slots.Distinct(StringComparer.Ordinal).Count() != slots.Length)
        {
            errors.Add(new(line, "Timeline slot labels must be unique."));
        }

        if (table.Rows.Count == 0)
        {
            errors.Add(new(line, "A timeline requires at least one lane."));
        }

        List<TimelineLane> lanes = new();
        HashSet<string> laneNames = new(StringComparer.Ordinal);

        foreach (var row in table.Rows)
        {
            var rowLine = row[0].Line;
            var name = row[0].Text;

            if (name.Length == 0)
            {
                errors.Add(new(rowLine, "Timeline lane labels must not be empty."));
                continue;
            }

            if (!laneNames.Add(name))
            {
                errors.Add(new(rowLine, $"Timeline lane label '{name}' must be unique."));
                continue;
            }

            string?[] markers = new string?[slots.Length];

            for (var index = 0; index < slots.Length; index++)
            {
                var cell = row[index + 1];

                markers[index] = cell.Text.Length == 0 ? null : cell.Text;
            }

            lanes.Add(new(name, markers));
        }

        if (errors.Count > 0
            || slots.Length == 0
            || lanes.Count == 0)
        {
            return false;
        }

        chart = new TimelineChart { Slots = slots, Lanes = lanes };
        return true;
    }
}

internal sealed record TimelineLane(string Name, IReadOnlyList<string?> Markers);
