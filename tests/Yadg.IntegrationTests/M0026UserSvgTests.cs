using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;
using Yadg.Presentation;
using Yadg.Word;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace Yadg.IntegrationTests;

public sealed class M0026UserSvgTests
{
    private const string Valid = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20000\" height=\"100\" viewBox=\"0 0 20000 100\"><style>.shape{fill:currentColor}</style><defs><path id=\"shape\" d=\"M0 0h1v1z\"/></defs><use href=\"#shape\" class=\"shape\" fill=\"none\"/></svg>";

    [Fact]
    public void User_svg_uses_shared_passive_validation_without_user_only_feature_limits()
    {
        const string userSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20000\" height=\"100\" viewBox=\"0 0 20000 100\"><style>.shape{fill:currentColor}</style><defs><path id=\"shape\" d=\"M0 0h1v1z\"/></defs><use href=\"#shape\" class=\"shape\" fill=\"none\"/></svg>";

        Assert.True(GeneratedSvgValidator.Validate(userSvg).IsValid);

        Assert.False(
            GeneratedSvgValidator.Validate(
                userSvg.Replace("<svg ", "<svg xml:base=\"relative/\" ", StringComparison.Ordinal)
            ).IsValid
        );

        Assert.False(
            GeneratedSvgValidator.Validate(userSvg.Replace("</svg>", "<script/> </svg>", StringComparison.Ordinal)).IsValid
        );

        Assert.False(GeneratedSvgValidator.Validate("<?xml version=\"1.0\" encoding=\"UTF-16\"?>" + userSvg).IsValid);
    }

    [Fact]
    public void Svg_fence_becomes_an_identified_native_figure_without_value_substituting_its_body()
    {
        var literalSvg = Valid.Replace("Example", "{{value:literal}}", StringComparison.Ordinal);
        var source = $"```svg {{#sample caption=\"{{{{value:caption}}}}\"}}\n{literalSvg}\n```";
        var parsed = MarkdownDocumentParser.Parse(source, "source.md");

        Assert.True(parsed.IsValid, string.Join(Environment.NewLine, parsed.Diagnostics));

        var figure = Assert.IsType<YadgFigure>(Assert.Single(parsed.Document!.Blocks));

        Assert.Equal("sample", figure.Id);
        Assert.Equal(literalSvg, figure.GeneratedSvg);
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

            List<Diagnostic> diagnostics = new();
            var attached = AssetValidation.AttachAndValidate(parsed.Document!, root, diagnostics);

            Assert.Empty(diagnostics);
            Assert.Equal(Valid, Assert.IsType<YadgFigure>(Assert.Single(attached.Blocks)).GeneratedSvg);

            File.Delete(Path.Combine(Path.GetDirectoryName(sourcePath)!, "figure.svg"));

            List<Diagnostic> yoloDiagnostics = new();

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

    [Fact]
    public void Docx_repair_adds_only_selected_missing_style_and_is_idempotent()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-docx-repair-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var repository = FindRepositoryRoot();
            var fixture = Path.Combine(repository, "tests", "fixtures", "m0010", "word-origin.docx");
            var copy = Path.Combine(root, "template.docx");

            File.Copy(fixture, copy);

            using (var document = WordprocessingDocument.Open(copy, true))
            {
                var styles = document.MainDocumentPart!.StyleDefinitionsPart!.Styles!;

                styles.Elements<Style>().Where(style => style.StyleId?.Value == "Heading9").ToList().ForEach(
                    style => style.Remove()
                );

                styles.Save();
            }

            var actions = WordAuthoring.RepairStyles(copy, ["heading9"]);

            Assert.Single(actions);

            using (var document = WordprocessingDocument.Open(copy, false))
            {
                var styles = document.MainDocumentPart!.StyleDefinitionsPart!.Styles!;

                var repair = Assert.Single(
                    styles.Elements<Style>(),
                    style => style.StyleId?.Value == "YadgRepairHeading9"
                );

                Assert.Equal(StyleValues.Paragraph, repair.Type?.Value);
                Assert.Equal(8, repair.StyleParagraphProperties?.Descendants<OutlineLevel>().Single().Val?.Value);
                Assert.Empty(new OpenXmlValidator().Validate(document.MainDocumentPart.StyleDefinitionsPart));
            }

            Assert.Empty(WordAuthoring.RepairStyles(copy, ["heading9"]));

            Assert.Contains(
                WordAuthoring.InspectTemplate(copy),
                line => line.Contains("role heading9:", StringComparison.Ordinal)
                    && line.Contains("strict=", StringComparison.Ordinal)
                    && !line.Contains("strict=unresolved", StringComparison.Ordinal)
            );

            var authoredTemplate = Path.Combine(root, "authored-template.docx");

            CreateHeading9DocxTemplate(authoredTemplate);
            WordAuthoring.RepairStyles(authoredTemplate, ["heading9"]);

            var authored = Path.Combine(root, "authored.docx");
            YadgSection section = new("deep", new YadgHeading(1, "Root heading"), [new YadgHeading(9, "Deep heading")]);

            YadgDocument model = new(
                Array.Empty<YadgBlock>(),
                new Dictionary<string, YadgSection>(StringComparer.Ordinal) { ["deep"] = section },
                new Dictionary<string, YadgTable>(),
                new Dictionary<string, YadgFigure>()
            );

            WordAuthoring.Author(authoredTemplate, authored, model);

            using (var document = WordprocessingDocument.Open(authored, false))
            {
                var heading = Assert.Single(
                    document.MainDocumentPart!.Document.Descendants<Paragraph>(),
                    paragraph => paragraph.InnerText.Contains("Deep heading", StringComparison.Ordinal)
                );

                Assert.Equal("YadgRepairHeading9", heading.ParagraphProperties?.ParagraphStyleId?.Val?.Value);
                Assert.Empty(new OpenXmlValidator().Validate(document.MainDocumentPart));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Docx_list_repair_creates_independent_native_bullet_and_decimal_numbering()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-numbering-repair-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var path = Path.Combine(root, "template.docx");

            using (var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
            {
                var main = document.AddMainDocumentPart();
                var stylesPart = main.AddNewPart<StyleDefinitionsPart>();

                stylesPart.Styles = new Styles(new Style { Type = StyleValues.Paragraph, StyleId = "Heading1" });
                stylesPart.Styles.Save();
                main.Document = new Document(new Body(new Paragraph(new Run(new Text("content")))));
                main.Document.Body!.Elements<Paragraph>().Single().RemoveAllChildren<Run>();
                main.Document.Body.Elements<Paragraph>().Single().AppendChild(new Run(new Text("{{section:list}}")));
                main.Document.Save();
            }

            var actions = WordAuthoring.RepairStyles(path, ["unordered", "ordered"]);

            Assert.Equal(2, actions.Count);

            using var repaired = WordprocessingDocument.Open(path, false);
            var numbering = repaired.MainDocumentPart!.NumberingDefinitionsPart!.Numbering!;

            Assert.Equal(2, numbering.Elements<AbstractNum>().Count());

            Assert.All(
                numbering.Elements<AbstractNum>(),
                definition => Assert.Equal(9, definition.Elements<Level>().Count())
            );

            foreach (var (role, expected) in new[] {
                ("unordered", NumberFormatValues.Bullet),
                ("ordered", NumberFormatValues.Decimal)
            })
            {
                var styleId = role == "unordered" ? "YadgRepairUnordered" : "YadgRepairOrdered";

                var style = Assert.Single(
                    repaired.MainDocumentPart.StyleDefinitionsPart!.Styles!.Elements<Style>(),
                    item => item.StyleId?.Value == styleId
                );

                Assert.Contains("numPr", style.OuterXml, StringComparison.Ordinal);

                Assert.True(
                    style.StyleParagraphProperties?.NumberingProperties?.NumberingId is not null,
                    style.OuterXml
                );

                var numId = style.StyleParagraphProperties!.NumberingProperties!.NumberingId!.Val!.Value;

                var instance = Assert.Single(
                    numbering.Elements<NumberingInstance>(),
                    item => item.NumberID?.Value == numId
                );

                var abstractId = instance.AbstractNumId!.Val!.Value;

                var abstractNumber = Assert.Single(
                    numbering.Elements<AbstractNum>(),
                    item => item.AbstractNumberId?.Value == abstractId
                );

                Assert.All(
                    abstractNumber.Elements<Level>(),
                    level => Assert.Equal(expected, level.NumberingFormat?.Val?.Value)
                );
            }

            Assert.Empty(new OpenXmlValidator().Validate(repaired.MainDocumentPart.NumberingDefinitionsPart));
            Assert.Empty(new OpenXmlValidator().Validate(repaired.MainDocumentPart.StyleDefinitionsPart!));

            YadgList nestedBullet = new(false, [new YadgListItem([new YadgText("deep bullet")])], Level: 8);

            YadgList nestedNumber = new(
                true,
                [new YadgListItem([new YadgText("number")], [nestedBullet])],
                Level: 0
            );

            YadgSection listSection = new("list", new YadgHeading(1, "List"), [nestedNumber]);

            YadgDocument listModel = new(
                Array.Empty<YadgBlock>(),
                new Dictionary<string, YadgSection>(StringComparer.Ordinal) { ["list"] = listSection },
                new Dictionary<string, YadgTable>(),
                new Dictionary<string, YadgFigure>()
            );

            var authoredPath = Path.Combine(root, "authored.docx");

            WordAuthoring.Author(path, authoredPath, listModel);

            using var authored = WordprocessingDocument.Open(authoredPath, false);

            var emitted = authored.MainDocumentPart!.Document.Descendants<Paragraph>().Where(
                paragraph => paragraph.InnerText is "number" or "deep bullet"
            ).ToArray();

            Assert.Equal(2, emitted.Length);

            Assert.All(
                emitted,
                paragraph => Assert.NotNull(
                    paragraph.ParagraphProperties?.NumberingProperties?.NumberingLevelReference?.Val
                )
            );

            Assert.Equal(
                "YadgRepairOrdered",
                emitted.Single(paragraph => paragraph.InnerText == "number").ParagraphProperties!.ParagraphStyleId!.Val!.Value
            );

            Assert.Equal(
                "YadgRepairUnordered",
                emitted.Single(paragraph => paragraph.InnerText == "deep bullet").ParagraphProperties!.ParagraphStyleId!.Val!.Value
            );

            var numberLevel = emitted.Single(paragraph => paragraph.InnerText == "number").ParagraphProperties!.NumberingProperties!.NumberingLevelReference!.Val!.Value;
            var bulletLevel = emitted.Single(paragraph => paragraph.InnerText == "deep bullet").ParagraphProperties!.NumberingProperties!.NumberingLevelReference!.Val!.Value;

            Assert.Equal(0, numberLevel);
            Assert.Equal(8, bulletLevel);
            Assert.Empty(new OpenXmlValidator().Validate(authored.MainDocumentPart.NumberingDefinitionsPart!));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Pptx_repair_adds_native_ordered_exemplar_to_existing_content_region_without_rewriting_bullets()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-pptx-repair-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "impress-origin.pptx");
            var path = Path.Combine(root, "template.pptx");

            File.Copy(fixture, path);

            int bulletCountBefore;

            using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false))
            {
                var slide = document.PresentationPart!.SlideParts.Single(
                    item => item.Slide.Descendants<P.Shape>().Any(
                        shape => shape.TextBody?.InnerText == "{{slide:content}}"
                    )
                );

                var shape = slide.Slide.Descendants<P.Shape>().Single(
                    item => item.TextBody?.InnerText.Contains("{{content}}", StringComparison.Ordinal) == true
                );

                bulletCountBefore = shape.TextBody!.Descendants<A.CharacterBullet>().Count();
                Assert.True(bulletCountBefore > 0);
                Assert.Empty(shape.TextBody.Descendants<A.AutoNumberedBullet>());
            }

            var actions = PresentationAuthoring.RepairTemplate(path, "ordered", "content");

            Assert.Contains(actions, action => action.Contains("ordered list sample added", StringComparison.Ordinal));

            using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false))
            {
                var slide = document.PresentationPart!.SlideParts.Single(
                    item => item.Slide.Descendants<P.Shape>().Any(
                        shape => shape.TextBody?.InnerText == "{{slide:content}}"
                    )
                );

                var shape = slide.Slide.Descendants<P.Shape>().Single(
                    item => item.TextBody?.InnerText.Contains("{{content}}", StringComparison.Ordinal) == true
                );

                Assert.Equal(bulletCountBefore, shape.TextBody!.Descendants<A.CharacterBullet>().Count());

                var orderedSamples = shape.TextBody.Elements<A.Paragraph>()
                    .Where(
                        paragraph => paragraph.ParagraphProperties?.GetFirstChild<A.AutoNumberedBullet>() is not null
                    )
                    .ToArray();

                Assert.Equal(9, orderedSamples.Length);

                foreach (var level in new[] { 0, 1, 8 })
                {
                    var sample = Assert.Single(
                        orderedSamples,
                        paragraph => paragraph.ParagraphProperties?.Level?.Value == level
                    );

                    Assert.Equal((level + 1) * 228600, sample.ParagraphProperties!.LeftMargin?.Value);
                    Assert.Equal(-114300, sample.ParagraphProperties.Indent?.Value);

                    Assert.Equal(
                        A.TextAutoNumberSchemeValues.ArabicPeriod,
                        sample.ParagraphProperties.GetFirstChild<A.AutoNumberedBullet>()!.Type?.Value
                    );
                }

                Assert.Empty(new OpenXmlValidator().Validate(slide.Slide));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Pptx_repair_creates_editable_native_prototypes_for_all_standard_layouts()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-prototypes-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "impress-origin.pptx");

            foreach (var layout in PresentationLayouts.All.Keys)
            {
                var path = Path.Combine(root, layout + ".pptx");

                File.Copy(fixture, path);

                using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, true))
                {
                    var presentationPart = document.PresentationPart!;

                    presentationPart.Presentation.SlideIdList!.RemoveAllChildren();

                    foreach (var existingSlide in presentationPart.SlideParts)
                    {
                        foreach (var marker in existingSlide.Slide.Descendants<P.Shape>().Where(
                            shape => shape.TextBody?.InnerText.Contains("{{", StringComparison.Ordinal) == true
                        ).ToArray())
                        {
                            marker.Remove();
                        }

                        foreach (var marker in existingSlide.Slide.Descendants<P.GraphicFrame>().Where(
                            frame => frame.Descendants<A.Text>().Any(
                                text => text.Text.Contains("{{", StringComparison.Ordinal)
                            )
                        ).ToArray())
                        {
                            marker.Remove();
                        }

                        existingSlide.Slide.Save();
                    }

                    presentationPart.Presentation.Save();
                }

                var hasTable = PresentationLayouts.All[layout].Regions.Values.Contains(PresentationRegionType.Table);
                var actions = PresentationAuthoring.RepairTemplate(path, "prototype", layout, hasTable ? 4 : null);

                Assert.Contains(
                    actions,
                    action => action.Contains("native prototype slide added", StringComparison.Ordinal)
                );

                using var repaired = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false);
                var part = repaired.PresentationPart!;

                var slide = Assert.Single(
                    part.SlideParts,
                    candidate => candidate.Slide.Descendants<P.Shape>().Any(
                        shape => shape.TextBody?.InnerText == $"{{{{slide:{layout}}}}}"
                    )
                );

                Assert.Single(part.Presentation.SlideIdList!.Elements<P.SlideId>());
                Assert.Single(slide.GetPartsOfType<SlideLayoutPart>());
                Assert.Empty(new OpenXmlValidator().Validate(slide.Slide));

                Assert.Equal(
                    $"{{{{slide:{layout}}}}}",
                    Assert.Single(
                        slide.Slide.Descendants<P.Shape>(),
                        shape => shape.TextBody?.InnerText.StartsWith("{{slide:", StringComparison.Ordinal) == true
                    ).TextBody!.InnerText
                );

                Assert.Single(
                    slide.Slide.Descendants<P.Shape>(),
                    shape => shape.TextBody?.InnerText.Contains("{{title}}", StringComparison.Ordinal) == true
                );

                foreach (var region in PresentationLayouts.All[layout].Regions)
                {
                    if (region.Value == PresentationRegionType.Image)
                    {
                        var imageShape = Assert.Single(
                            slide.Slide.Descendants<P.Shape>(),
                            shape => shape.TextBody?.InnerText.Contains(
                                $"{{{{{region.Key}}}}}",
                                StringComparison.Ordinal
                            ) == true
                        );

                        Assert.NotNull(imageShape.ShapeProperties?.Transform2D);
                    }
                    else if (region.Value == PresentationRegionType.Table)
                    {
                        var frame = Assert.Single(slide.Slide.Descendants<P.GraphicFrame>());
                        var table = frame.Descendants<A.Table>().Single();

                        Assert.Equal(4, table.TableGrid!.Elements<A.GridColumn>().Count());
                        Assert.Equal(2, table.Elements<A.TableRow>().Count());
                        Assert.Equal("{{table}}", table.Descendants<A.Text>().First().Text);
                    }
                    else
                    {
                        var regionShape = Assert.Single(
                            slide.Slide.Descendants<P.Shape>(),
                            shape => shape.TextBody?.InnerText.Contains(
                                $"{{{{{region.Key}}}}}",
                                StringComparison.Ordinal
                            ) == true
                        );

                        Assert.Contains("Body text", regionShape.TextBody!.InnerText, StringComparison.Ordinal);
                        Assert.Contains("Content heading", regionShape.TextBody.InnerText, StringComparison.Ordinal);
                        Assert.Contains("{{codeInline}}", regionShape.TextBody.InnerText, StringComparison.Ordinal);

                        Assert.Equal(
                            9,
                            regionShape.TextBody.Elements<A.Paragraph>().Count(
                                paragraph => paragraph.ParagraphProperties?.GetFirstChild<A.CharacterBullet>() is not null
                            )
                        );

                        Assert.Equal(
                            9,
                            regionShape.TextBody.Elements<A.Paragraph>().Count(
                                paragraph => paragraph.ParagraphProperties?.GetFirstChild<A.AutoNumberedBullet>() is not null
                            )
                        );
                    }
                }

                if (layout == "content")
                {
                    var output = Path.Combine(root, "authored-content.pptx");

                    PresentationSource source = new(
                        "content.md",
                        "# Result {#content}\n\n## Body {#content}\n\nPlain paragraph with `inline code`.\n\n- Bullet item\n\n1. Ordered item"
                    );

                    var diagnostics = PresentationAuthoring.Build(path, [source], root, output);

                    Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.IsError);

                    using var authored = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(output, false);
                    var authoredSlide = authored.PresentationPart!.SlideParts.Single();

                    Assert.Contains(authoredSlide.Slide.Descendants<A.CharacterBullet>(), _ => true);
                    Assert.Contains(authoredSlide.Slide.Descendants<A.AutoNumberedBullet>(), _ => true);
                    Assert.Contains("inline code", authoredSlide.Slide.InnerText, StringComparison.Ordinal);
                    Assert.DoesNotContain("{{", authoredSlide.Slide.InnerText, StringComparison.Ordinal);
                    Assert.Empty(new OpenXmlValidator().Validate(authoredSlide.Slide));
                }
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Pptx_repair_adds_only_missing_selected_region_and_keeps_unrelated_content()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-regions-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "impress-origin.pptx");
            var path = Path.Combine(root, "template.pptx");

            File.Copy(fixture, path);

            string[] preserved;

            using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, true))
            {
                var slide = document.PresentationPart!.SlideParts.Single(
                    item => item.Slide.Descendants<P.Shape>().Any(
                        shape => shape.TextBody?.InnerText == "{{slide:content}}"
                    )
                );

                var tree = slide.Slide.CommonSlideData!.ShapeTree!;

                preserved = tree.ChildElements.OfType<P.Shape>().Where(
                    shape => shape.NonVisualShapeProperties?.NonVisualDrawingProperties?.Name?.Value == "static"
                ).Select(
                    shape => shape.OuterXml
                ).ToArray();

                tree.ChildElements.OfType<P.Shape>().Single(
                    shape => shape.TextBody?.InnerText.Contains("{{content}}", StringComparison.Ordinal) == true
                ).Remove();

                slide.Slide.Save();
            }

            var actions = PresentationAuthoring.RepairTemplate(path, null, "content");

            Assert.Contains(actions, action => action.Contains("text region added", StringComparison.Ordinal));

            using var repaired = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false);

            var repairedSlide = repaired.PresentationPart!.SlideParts.Single(
                item => item.Slide.Descendants<P.Shape>().Any(shape => shape.TextBody?.InnerText == "{{slide:content}}")
            );

            var repairedRegion = Assert.Single(
                repairedSlide.Slide.Descendants<P.Shape>(),
                shape => shape.TextBody?.InnerText.Contains("{{content}}", StringComparison.Ordinal) == true
            );

            Assert.Contains("Body text", repairedRegion.TextBody!.InnerText, StringComparison.Ordinal);

            foreach (var original in preserved)
            {
                Assert.Contains(
                    repairedSlide.Slide.CommonSlideData!.ShapeTree!.ChildElements,
                    child => child.OuterXml == original
                );
            }

            Assert.Empty(new OpenXmlValidator().Validate(repairedSlide.Slide));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Pptx_formatting_repair_preserves_image_marker_shape_xml()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-image-preserve-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "powerpoint-origin.pptx");
            var path = Path.Combine(root, "template.pptx");

            File.Copy(fixture, path);

            string before;
            string staticTableBefore;

            using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, true))
            {
                var slide = document.PresentationPart!.SlideParts.Single(
                    item => item.Slide.Descendants<P.Shape>().Any(
                        shape => shape.TextBody?.InnerText == "{{slide:text-image}}"
                    )
                );

                var image = Assert.Single(
                    slide.Slide.Descendants<P.Shape>(),
                    shape => shape.TextBody?.InnerText.Contains("{{image}}", StringComparison.Ordinal) == true
                );

                before = image.OuterXml;

                var tablePrototype = document.PresentationPart.SlideParts.Single(
                    item => item.Slide.Descendants<P.Shape>().Any(
                        shape => shape.TextBody?.InnerText == "{{slide:table}}"
                    )
                );

                var staticTable = (P.GraphicFrame)tablePrototype.Slide.Descendants<P.GraphicFrame>().Single(
                    frame => frame.Graphic?.GraphicData?.GetFirstChild<A.Table>() is not null
                ).CloneNode(
                    true
                );

                foreach (var text in staticTable.Descendants<A.Text>().Where(
                    text => text.Text is "{{table}}" or "{{codeInline}}"
                ))
                {
                    text.Text = "Static";
                }

                staticTable.NonVisualGraphicFrameProperties!.NonVisualDrawingProperties!.Id = slide.Slide.Descendants<P.GraphicFrame>()
                    .Select(
                        frame => frame.NonVisualGraphicFrameProperties!.NonVisualDrawingProperties!.Id!.Value
                    )
                    .DefaultIfEmpty(
                        1U
                    ).Max() + 1U;

                slide.Slide.CommonSlideData!.ShapeTree!.Append(staticTable);
                slide.Slide.Save();
                staticTableBefore = staticTable.OuterXml;
            }

            var actions = PresentationAuthoring.RepairTemplate(path, null, "text-image");

            Assert.Contains(actions, action => action.Contains("list sample added", StringComparison.Ordinal));

            using var repaired = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false);

            var repairedSlide = repaired.PresentationPart!.SlideParts.Single(
                item => item.Slide.Descendants<P.Shape>().Any(
                    shape => shape.TextBody?.InnerText == "{{slide:text-image}}"
                )
            );

            var after = Assert.Single(
                repairedSlide.Slide.Descendants<P.Shape>(),
                shape => shape.TextBody?.InnerText.Contains("{{image}}", StringComparison.Ordinal) == true
            ).OuterXml;

            Assert.Equal(before, after);

            Assert.Equal(
                staticTableBefore,
                Assert.Single(
                    repairedSlide.Slide.Descendants<P.GraphicFrame>(),
                    frame => frame.Graphic?.GraphicData?.GetFirstChild<A.Table>() is not null
                ).OuterXml
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Pptx_repair_creates_native_table_region_with_requested_columns_and_separate_markers()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-table-repair-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var fixture = Path.Combine(FindRepositoryRoot(), "tests", "fixtures", "m0018", "powerpoint-origin.pptx");
            var path = Path.Combine(root, "template.pptx");

            File.Copy(fixture, path);

            using (var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, true))
            {
                var slide = document.PresentationPart!.SlideParts.Single(
                    item => item.Slide.Descendants<P.Shape>().Any(
                        shape => shape.TextBody?.InnerText == "{{slide:table}}"
                    )
                );

                var frame = slide.Slide.Descendants<P.GraphicFrame>().Single(
                    candidate => candidate.Descendants<A.Text>().Any(text => text.Text == "{{table}}")
                );

                frame.Remove();

                var tree = slide.Slide.CommonSlideData!.ShapeTree!;

                foreach (var child in tree.ChildElements.Where(
                    child => child is not P.NonVisualGroupShapeProperties and not P.GroupShapeProperties
                        && !(child is P.Shape shape && shape.TextBody?.InnerText == "{{slide:table}}")
                ).ToArray())
                {
                    child.Remove();
                }

                slide.Slide.Save();
            }

            var actions = PresentationAuthoring.RepairTemplate(path, null, "table", 4);

            Assert.Contains(actions, action => action.Contains("native table region added", StringComparison.Ordinal));

            using var repaired = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false);

            var repairedSlide = repaired.PresentationPart!.SlideParts.Single(
                item => item.Slide.Descendants<P.Shape>().Any(shape => shape.TextBody?.InnerText == "{{slide:table}}")
            );

            var table = Assert.Single(repairedSlide.Slide.Descendants<A.Table>());

            Assert.Equal(4, table.TableGrid!.Elements<A.GridColumn>().Count());

            var firstCell = table.Descendants<A.TableCell>().First();
            var paragraphs = firstCell.GetFirstChild<A.TextBody>()!.Elements<A.Paragraph>().ToArray();

            Assert.Equal("{{table}}", paragraphs.First().InnerText);
            Assert.Equal("{{codeInline}}", paragraphs.Last().InnerText);
            Assert.Empty(new OpenXmlValidator().Validate(repairedSlide.Slide));

            var output = Path.Combine(root, "authored.pptx");

            PresentationSource source = new(
                "source.md",
                "# Result {#table}\n\n## Data {#table}\n\n| H1 | H2 | H3 | H4 |\n|---|---|---|---|\n| A | B | C | D |"
            );

            var buildDiagnostics = PresentationAuthoring.Build(path, [source], root, output);

            Assert.DoesNotContain(buildDiagnostics, diagnostic => diagnostic.IsError);

            using var authored = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(output, false);
            var authoredSlide = Assert.Single(authored.PresentationPart!.SlideParts);
            var authoredTable = Assert.Single(authoredSlide.Slide.Descendants<A.Table>());

            Assert.Equal(4, authoredTable.TableGrid!.Elements<A.GridColumn>().Count());
            Assert.Contains("H1", authoredSlide.Slide.InnerText, StringComparison.Ordinal);
            Assert.DoesNotContain("{{", authoredSlide.Slide.InnerText, StringComparison.Ordinal);
            Assert.Empty(new OpenXmlValidator().Validate(authoredSlide.Slide));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void User_svg_fences_and_local_files_are_embedded_as_native_vectors_in_docx_and_pptx()
    {
        var root = Path.Combine(Path.GetTempPath(), "yadg-m0026-svg-output-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            var sourceDirectory = Path.Combine(root, "nested");
            var assets = Path.Combine(sourceDirectory, "assets");

            Directory.CreateDirectory(assets);

            var svgPath = Path.Combine(assets, "user.svg");

            File.WriteAllText(svgPath, Valid, new System.Text.UTF8Encoding(false));

            var sourcePath = Path.Combine(sourceDirectory, "source.md");
            var fence = $"```svg {{#fenced caption=\"Vector figure\"}}\n{Valid}\n```";
            string local = "![File vector](assets/user.svg){#local}";
            var docxTemplate = Path.Combine(root, "template.docx");

            CreateFigureDocxTemplate(docxTemplate, "fenced");

            var fenceDocx = Path.Combine(root, "fence.docx");
            var fenceModel = MarkdownDocumentParser.Parse(fence, sourcePath);

            Assert.True(fenceModel.IsValid, string.Join(Environment.NewLine, fenceModel.Diagnostics));
            WordAuthoring.Author(docxTemplate, fenceDocx, fenceModel.Document!);
            AssertEmbeddedDocxSvg(fenceDocx, Valid);

            var fileDocx = Path.Combine(root, "file.docx");
            var fileDocxTemplate = Path.Combine(root, "file-template.docx");

            CreateFigureDocxTemplate(fileDocxTemplate, "local");

            var fileModel = MarkdownDocumentParser.Parse(local, sourcePath);
            List<Diagnostic> fileDiagnostics = new();
            var attached = AssetValidation.AttachAndValidate(fileModel.Document!, root, fileDiagnostics);

            Assert.Empty(fileDiagnostics);
            WordAuthoring.Author(fileDocxTemplate, fileDocx, attached);
            AssertEmbeddedDocxSvg(fileDocx, Valid);

            var pptxTemplate = Path.Combine(
                FindRepositoryRoot(),
                "tests",
                "fixtures",
                "m0018",
                "powerpoint-origin.pptx"
            );

            var fencePptx = Path.Combine(root, "fence.pptx");

            PresentationSource fenceSource = new(
                sourcePath,
                $"# Vector {{#text-image}}\n\n## Notes {{#text}}\n\nSample text.\n\n## Artwork {{#image}}\n\n{fence}"
            );

            var fenceDiagnostics = PresentationAuthoring.Build(pptxTemplate, [fenceSource], root, fencePptx);

            Assert.DoesNotContain(fenceDiagnostics, diagnostic => diagnostic.IsError);
            AssertEmbeddedPptxSvg(fencePptx, Valid, "Vector figure");

            var filePptx = Path.Combine(root, "file.pptx");

            PresentationSource fileSource = new(
                sourcePath,
                $"# Vector {{#text-image}}\n\n## Notes {{#text}}\n\nSample text.\n\n## Artwork {{#image}}\n\n{local}"
            );

            var filePptxDiagnostics = PresentationAuthoring.Build(pptxTemplate, [fileSource], root, filePptx);

            Assert.DoesNotContain(filePptxDiagnostics, diagnostic => diagnostic.IsError);
            AssertEmbeddedPptxSvg(filePptx, Valid, "File vector");

            var safePptxBytes = File.ReadAllBytes(filePptx);
            var unsafePath = Path.Combine(assets, "unsafe.svg");

            File.WriteAllText(
                unsafePath,
                Valid.Replace("</svg>", "<script>alert(1)</script></svg>", StringComparison.Ordinal)
            );

            string unsafeMarkdown = "![Unsafe](assets/unsafe.svg){#local}";
            var unsafeParsed = MarkdownDocumentParser.Parse(unsafeMarkdown, sourcePath);

            foreach (var yolo in new[] { false, true })
            {
                List<Diagnostic> unsafeDiagnostics = new();

                var unsafeDocument = AssetValidation.AttachAndValidate(
                    unsafeParsed.Document!,
                    root,
                    unsafeDiagnostics,
                    yolo
                );

                Assert.Contains(
                    unsafeDiagnostics,
                    diagnostic => diagnostic.IsError
                        && diagnostic.Code.StartsWith("YADG-SVG-USER-", StringComparison.Ordinal)
                );

                Assert.DoesNotContain(unsafeDocument.Figures.Values, figure => figure.GeneratedSvg is not null);

                PresentationSource unsafeSource = new(
                    sourcePath,
                    $"# Vector {{#text-image}}\n\n## Notes {{#text}}\n\nSample text.\n\n## Artwork {{#image}}\n\n{unsafeMarkdown}"
                );

                var unsafePptxDiagnostics = PresentationAuthoring.Build(
                    pptxTemplate,
                    [unsafeSource],
                    root,
                    filePptx,
                    yolo: yolo
                );

                Assert.Contains(
                    unsafePptxDiagnostics,
                    diagnostic => diagnostic.IsError
                        && diagnostic.Code.StartsWith("YADG-SVG-USER-", StringComparison.Ordinal)
                );

                Assert.Equal(safePptxBytes, File.ReadAllBytes(filePptx));
            }

            var externalSvg = Path.Combine(
                Directory.GetParent(root)!.FullName,
                "yadg-m0026-outside-" + Guid.NewGuid().ToString("N") + ".svg"
            );

            try
            {
                File.WriteAllText(externalSvg, Valid);

                var escapeMarkdown = $"![Escape](../../{Path.GetFileName(externalSvg)}){{#escape}}";
                var escapeParsed = MarkdownDocumentParser.Parse(escapeMarkdown, sourcePath);
                List<Diagnostic> escapeDiagnostics = new();

                _ = AssetValidation.AttachAndValidate(escapeParsed.Document!, root, escapeDiagnostics);

                Assert.Contains(
                    escapeDiagnostics,
                    diagnostic => diagnostic.IsError && diagnostic.Code == "YADG-SVG-USER-002"
                );

                var linkDirectory = Path.Combine(sourceDirectory, "linked-assets");
                bool linkCreated = false;

                try
                {
                    Directory.CreateSymbolicLink(linkDirectory, assets);
                    linkCreated = true;
                }
                catch (Exception ex) when (ex is IOException
                    or UnauthorizedAccessException
                    or PlatformNotSupportedException)
                {
                // This Windows execution context may not grant symbolic-link creation; lexical escape coverage still runs.
                }

                if (linkCreated)
                {
                    string linkedMarkdown = "![Linked](linked-assets/user.svg){#linked}";
                    var linkedParsed = MarkdownDocumentParser.Parse(linkedMarkdown, sourcePath);
                    List<Diagnostic> linkedDiagnostics = new();

                    _ = AssetValidation.AttachAndValidate(linkedParsed.Document!, root, linkedDiagnostics);

                    Assert.Contains(
                        linkedDiagnostics,
                        diagnostic => diagnostic.IsError && diagnostic.Code == "YADG-SVG-USER-002"
                    );

                    var linkedPptx = Path.Combine(root, "linked.pptx");

                    PresentationSource linkedSource = new(
                        sourcePath,
                        $"# Vector {{#text-image}}\n\n## Notes {{#text}}\n\nSample text.\n\n## Artwork {{#image}}\n\n{linkedMarkdown}"
                    );

                    var linkedPptxDiagnostics = PresentationAuthoring.Build(
                        pptxTemplate,
                        [linkedSource],
                        root,
                        linkedPptx
                    );

                    Assert.Contains(
                        linkedPptxDiagnostics,
                        diagnostic => diagnostic.IsError && diagnostic.Code == "YADG-SVG-USER-002"
                    );

                    Assert.False(File.Exists(linkedPptx));
                }
            }
            finally
            {
                if (File.Exists(externalSvg))
                {
                    File.Delete(externalSvg);
                }
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void AssertEmbeddedDocxSvg(string path, string expected)
    {
        using var document = WordprocessingDocument.Open(path, false);
        var svg = Assert.Single(document.MainDocumentPart!.ImageParts, part => part.ContentType == "image/svg+xml");
        using var stream = svg.GetStream();
        using StreamReader reader = new(stream);

        Assert.Equal(expected, reader.ReadToEnd());

        var extent = Assert.Single(
            document.MainDocumentPart.Document.Descendants<DocumentFormat.OpenXml.Drawing.Wordprocessing.Extent>()
        );

        Assert.True(extent.Cx?.Value > 0 && extent.Cy?.Value > 0);
    }

    private static void AssertEmbeddedPptxSvg(
        string path,
        string expected,
        string accessibleText
    )
    {
        using var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false);
        var slide = Assert.Single(document.PresentationPart!.SlideParts);
        var picture = Assert.Single(slide.Slide.Descendants<P.Picture>());

        Assert.Contains(
            accessibleText,
            picture.NonVisualPictureProperties!.NonVisualDrawingProperties!.Description!.Value,
            StringComparison.Ordinal
        );

        var svg = Assert.Single(slide.ImageParts, part => part.ContentType == "image/svg+xml");
        using var stream = svg.GetStream();
        using StreamReader reader = new(stream);

        Assert.Equal(expected, reader.ReadToEnd());

        var extents = picture.ShapeProperties!.Transform2D!.Extents!;

        Assert.True(extents.Cx?.Value > 0 && extents.Cy?.Value > 0);
        Assert.Empty(new OpenXmlValidator().Validate(slide.Slide));
    }

    private static void CreateFigureDocxTemplate(string path, string figureId)
    {
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        var stylePart = main.AddNewPart<StyleDefinitionsPart>();

        Styles styles = new(
            new Style { Type = StyleValues.Paragraph, StyleId = "Caption" },
            new Style { Type = StyleValues.Table, StyleId = "TableGrid" }
        );

        for (var level = 1; level <= 6; level++)
        {
            styles.AppendChild(new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{level}" });
        }

        stylePart.Styles = styles;
        stylePart.Styles.Save();

        main.Document = new Document(
            new Body(
                new Paragraph(new Run(new Text($"{{{{figure:{figureId}}}}}"))),
                new SectionProperties(new PageSize { Width = 12240, Height = 15840 })
            )
        );

        main.Document.Save();
    }

    private static void CreateHeading9DocxTemplate(string path)
    {
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        var stylePart = main.AddNewPart<StyleDefinitionsPart>();
        Styles styles = new();

        for (var level = 1; level <= 8; level++)
        {
            styles.AppendChild(new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{level}" });
        }

        stylePart.Styles = styles;
        stylePart.Styles.Save();

        main.Document = new Document(
            new Body(
                new Paragraph(new Run(new Text("{{yadg:frontmatter}}"))),
                new Paragraph(new Run(new Text("{\"version\":2,"))),
                new Paragraph(new Run(new Text("\"styles\":{\"headings\":{"))),
                new Paragraph(new Run(new Text("\"9\":\"MissingSelector\"}"))),
                new Paragraph(new Run(new Text("}}"))),
                new Paragraph(new Run(new Text("{{/yadg:frontmatter}}"))),
                new Paragraph(new Run(new Text("{{section:deep}}"))),
                new SectionProperties(new PageSize { Width = 12240, Height = 15840 })
            )
        );

        main.Document.Save();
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

        throw new DirectoryNotFoundException("Repository root containing Yadg.slnx was not found.");
    }
}
