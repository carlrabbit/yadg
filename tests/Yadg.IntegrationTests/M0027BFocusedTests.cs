using System.Globalization;
using System.Xml.Linq;
using Yadg.Core.Graphics;

namespace Yadg.IntegrationTests;

/// <summary>
/// M0027 B: optional outer canvas inset for native graphics. Content geometry is unchanged;
/// only the viewBox, intrinsic size and canvas background extend by the resolved inset.
/// </summary>
public sealed class M0027BFocusedTests
{
    private const string Plain = """
version: 1
::: stack {#root width=260}
  ::: card {#source}
    ## Source
    Body text
  :::
:::
""";

    [Fact]
    public void Zero_default_inset_preserves_the_original_geometry()
    {
        var baseline = Render(Plain);
        var explicitZero = Render(Plain.Replace("#root ", "#root canvas-inset=0 ", StringComparison.Ordinal));

        Assert.Equal(baseline.Svg, explicitZero.Svg);
    }

    [Fact]
    public void Local_inset_extends_viewbox_intrinsic_size_and_background_by_the_resolved_sides()
    {
        var baseline = ViewBox(Render(Plain).Svg);
        var result = Render(Plain.Replace("#root ", "#root canvas-inset=\"8 12 16 20\" ", StringComparison.Ordinal));

        var (x, y, width, height) = ViewBox(result.Svg);

        // [top, right, bottom, left] = [8, 12, 16, 20].
        Assert.Equal(baseline.X - 20, x, 6);
        Assert.Equal(baseline.Y - 8, y, 6);
        Assert.Equal(baseline.Width + 32, width, 6);
        Assert.Equal(baseline.Height + 24, height, 6);

        var doc = XDocument.Parse(result.Svg!);
        var svg = doc.Root!;

        Assert.Equal(F(width), svg.Attribute("width")!.Value);
        Assert.Equal(F(height), svg.Attribute("height")!.Value);

        var background = svg.Elements().First(e => e.Name.LocalName == "rect");

        Assert.Equal(F(x), background.Attribute("x")!.Value);
        Assert.Equal(F(y), background.Attribute("y")!.Value);
        Assert.Equal(F(width), background.Attribute("width")!.Value);
        Assert.Equal(F(height), background.Attribute("height")!.Value);
    }

    [Fact]
    public void Two_value_form_is_vertical_then_horizontal_and_scalar_applies_to_all_sides()
    {
        var baseline = ViewBox(Render(Plain).Svg);

        var two = ViewBox(Render(Plain.Replace("#root ", "#root canvas-inset=\"3 5\" ", StringComparison.Ordinal)).Svg);

        Assert.Equal(baseline.X - 5, two.X, 6);
        Assert.Equal(baseline.Y - 3, two.Y, 6);
        Assert.Equal(baseline.Width + 10, two.Width, 6);
        Assert.Equal(baseline.Height + 6, two.Height, 6);

        var scalar = ViewBox(Render(Plain.Replace("#root ", "#root canvas-inset=4 ", StringComparison.Ordinal)).Svg);

        Assert.Equal(baseline.X - 4, scalar.X, 6);
        Assert.Equal(baseline.Y - 4, scalar.Y, 6);
        Assert.Equal(baseline.Width + 8, scalar.Width, 6);
        Assert.Equal(baseline.Height + 8, scalar.Height, 6);
    }

    [Fact]
    public void Theme_inset_applies_and_local_root_inset_replaces_it_as_a_whole()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-m0027-b-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            File.WriteAllText(
                Path.Combine(directory, "inset.json"),
                """{ "version": 1, "canvasInset": [8, 12, 16, 20] }"""
            );

            var baseline = ViewBox(Render(Plain).Svg);

            var themed = ViewBox(Render(Plain, "inset.json", directory).Svg);

            Assert.Equal(baseline.X - 20, themed.X, 6);
            Assert.Equal(baseline.Width + 32, themed.Width, 6);

            // A local inset replaces the theme inset entirely: only the local four-side scalar applies.
            var local = ViewBox(
                Render(
                    Plain.Replace("#root ", "#root canvas-inset=4 ", StringComparison.Ordinal),
                    "inset.json",
                    directory
                ).Svg
            );

            Assert.Equal(baseline.X - 4, local.X, 6);
            Assert.Equal(baseline.Width + 8, local.Width, 6);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Light_and_dark_themes_with_the_same_inset_have_equal_geometry()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-m0027-b-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            File.WriteAllText(
                Path.Combine(directory, "inset-light.json"),
                """{ "version": 1, "base": "light", "canvasInset": 6 }"""
            );

            File.WriteAllText(
                Path.Combine(directory, "inset-dark.json"),
                """{ "version": 1, "base": "dark", "canvasInset": 6 }"""
            );

            var light = ViewBox(Render(Plain, "inset-light.json", directory).Svg);
            var dark = ViewBox(Render(Plain, "inset-dark.json", directory).Svg);

            Assert.Equal(light.X, dark.X, 6);
            Assert.Equal(light.Y, dark.Y, 6);
            Assert.Equal(light.Width, dark.Width, 6);
            Assert.Equal(light.Height, dark.Height, 6);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Nested_canvas_inset_is_rejected_as_inapplicable()
    {
        var result = Render(
            """
version: 1
::: stack {#root width=260}
  ::: card {#source canvas-inset=4}
    Body text
  :::
:::
"""
        );

        Assert.False(result.IsValid);

        Assert.Contains(
            result.Diagnostics,
            d => d.IsError && d.Message.Contains("canvas-inset", StringComparison.Ordinal)
        );
    }

    [Theory]
    [InlineData("1 2 3")]
    [InlineData("-1")]
    [InlineData("nope")]
    public void Malformed_local_canvas_inset_is_fatal(string value)
    {
        var result = Render(Plain.Replace("#root ", $"#root canvas-inset=\"{value}\" ", StringComparison.Ordinal));

        Assert.False(result.IsValid);

        Assert.Contains(
            result.Diagnostics,
            d => d.IsError && d.Message.Contains("canvas-inset", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Invalid_theme_canvas_inset_warns_and_preserves_the_zero_default()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yadg-m0027-b-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        try
        {
            File.WriteAllText(
                Path.Combine(directory, "bad-inset.json"),
                """{ "version": 1, "canvasInset": [1, -2] }"""
            );

            var baseline = ViewBox(Render(Plain).Svg);
            var result = Render(Plain, "bad-inset.json", directory);

            Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
            Assert.Contains(result.Diagnostics, d => d.Code == "YADG-GRAPHIC-WARN-002" && !d.IsError);
            Assert.Equal(baseline, ViewBox(result.Svg));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static GraphicsRenderResult Render(
        string body,
        string? theme = null,
        string? themeDirectory = null
    ) =>
        GraphicsRenderer.Render(body, "inset-fixture", theme: theme ?? "light", themeDirectory: themeDirectory);

    private static (double X, double Y, double Width, double Height) ViewBox(string? svg)
    {
        var viewBox = XDocument.Parse(svg!).Root!.Attribute("viewBox")!.Value;

        var parts = viewBox.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(
                part => double.Parse(part, CultureInfo.InvariantCulture)
            )
            .ToArray();

        return (parts[0], parts[1], parts[2], parts[3]);
    }

    private static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
