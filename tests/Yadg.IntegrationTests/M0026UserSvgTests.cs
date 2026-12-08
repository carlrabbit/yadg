using Yadg.Core;

namespace Yadg.IntegrationTests;

public sealed class M0026UserSvgTests
{
    private const string Valid = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"240\" height=\"100\" viewBox=\"0 0 240 100\"><defs><linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"#123456\"/><stop offset=\"1\" stop-color=\"#abcdef\"/></linearGradient></defs><rect x=\"10\" y=\"10\" width=\"220\" height=\"80\" fill=\"url(#g)\"/><text x=\"20\" y=\"50\" font-size=\"18\">Example</text></svg>";

    [Fact]
    public void User_svg_accepts_the_passive_seed_and_rejects_active_or_unsupported_content()
    {
        Assert.True(UserSvgValidator.Validate(Valid).IsValid);

        Assert.False(
            UserSvgValidator.Validate(
                Valid.Replace("</svg>", "<script>alert(1)</script></svg>", StringComparison.Ordinal)
            ).IsValid
        );

        Assert.False(
            UserSvgValidator.Validate(Valid.Replace("<rect", "<rect style=\"fill:red\"", StringComparison.Ordinal)).IsValid
        );

        Assert.False(
            UserSvgValidator.Validate(
                Valid.Replace("<svg ", "<svg xml:base=\"https://example.test/\" ", StringComparison.Ordinal)
            ).IsValid
        );

        Assert.False(
            UserSvgValidator.Validate(Valid.Replace("url(#g)", "url(\\23 g)", StringComparison.Ordinal)).IsValid
        );
    }

    [Fact]
    public void Svg_fence_becomes_an_identified_native_figure_without_value_substituting_its_body()
    {
        var source = $"```svg {{#sample caption=\"{{{{value:caption}}}}\"}}\n{Valid}\n```";
        var parsed = MarkdownDocumentParser.Parse(source, "source.md");

        Assert.True(parsed.IsValid, string.Join(Environment.NewLine, parsed.Diagnostics));

        var figure = Assert.IsType<YadgFigure>(Assert.Single(parsed.Document!.Blocks));

        Assert.Equal("sample", figure.Id);
        Assert.Equal(Valid, figure.GeneratedSvg);
        Assert.Null(figure.GeneratedSource);
    }

    [Fact]
    public void Local_svg_is_attached_as_validated_vector_and_missing_svg_is_fatal_in_yolo()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-svg-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var sourcePath = Path.Combine(root, "nested", "source.md");

            Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(sourcePath)!, "figure.svg"), Valid);

            const string markdown = "![Alternative](figure.svg){#local}";
            var parsed = MarkdownDocumentParser.Parse(markdown, sourcePath);

            Assert.True(parsed.IsValid, string.Join(Environment.NewLine, parsed.Diagnostics));

            List<Diagnostic> diagnostics = new List<Diagnostic>();
            var attached = AssetValidation.AttachAndValidate(parsed.Document!, root, diagnostics);

            Assert.Empty(diagnostics);
            Assert.Equal(Valid, Assert.IsType<YadgFigure>(Assert.Single(attached.Blocks)).GeneratedSvg);

            File.Delete(Path.Combine(Path.GetDirectoryName(sourcePath)!, "figure.svg"));

            List<Diagnostic> yoloDiagnostics = new List<Diagnostic>();

            _ = AssetValidation.AttachAndValidate(parsed.Document!, root, yoloDiagnostics, yolo: true);

            Assert.Contains(
                yoloDiagnostics,
                item => item.IsError && item.Code.StartsWith("YADG-SVG-USER-", StringComparison.Ordinal)
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
