using System.Security.Cryptography;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;
using Yadg.Word;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;

namespace Yadg.IntegrationTests;

/// <summary>
/// M0027 A1: document-scoped drawing identity across body, header, and authored SVG drawings.
/// </summary>
public sealed class M0027A1FocusedTests
{
    private const string Box = "┌────────────┐\n│ Outer      │\n│ ┌──────┐   │\n│ │Inner │   │\n│ └──────┘   │\n└────────────┘";

    [Fact]
    public void Authored_diagrams_receive_distinct_positive_ids_avoiding_retained_template_ids()
    {
        using var workspace = DrawingWorkspace.Create(
            bodyDrawings: [(1U, "retained-1"), (7U, "retained-7")],
            headerDrawings: [(3U, "retained-header-3")],
            figureIds: ["first", "second"]
        );

        var model = Parse(
            $"```diagram {{#first}}\n{Box}\n```\n\n```diagram {{#second}}\n{Box}\n```"
        );

        var output = Path.Combine(workspace.Root, "authored.docx");
        var templateHashBefore = Sha256(workspace.Template);

        var diagnostics = WordAuthoring.Author(workspace.Template, output, model);

        Assert.Empty(diagnostics);
        Assert.Equal(templateHashBefore, Sha256(workspace.Template));

        using var document = WordprocessingDocument.Open(output, false);
        var all = AllDrawingProperties(document).ToArray();
        var ids = all.Select(p => p.Id!.Value).ToArray();

        Assert.Equal(5, ids.Length);
        Assert.All(ids, id => Assert.True(id > 0));
        Assert.Equal(ids.Length, ids.Distinct().Count());

        // Retained template identifiers keep their original values and names.
        Assert.Contains(all, p => p.Id!.Value == 1U && NameOf(p) == "retained-1");
        Assert.Contains(all, p => p.Id!.Value == 7U && NameOf(p) == "retained-7");
        Assert.Contains(all, p => p.Id!.Value == 3U && NameOf(p) == "retained-header-3");

        // Authored figures receive fresh identifiers, never a retained value.
        var authored = all.Where(p => NameOf(p) is "first" or "second").Select(p => p.Id!.Value).ToArray();

        Assert.Equal(2, authored.Length);
        Assert.All(authored, id => Assert.DoesNotContain(id, new[] { 1U, 3U, 7U }));
    }

    [Fact]
    public void Retained_duplicate_identifiers_are_preserved_and_disclosed_without_reuse()
    {
        using var workspace = DrawingWorkspace.Create(
            bodyDrawings: [(2U, "retained-a"), (2U, "retained-b")],
            headerDrawings: [],
            figureIds: ["only"]
        );

        var model = Parse($"```diagram {{#only}}\n{Box}\n```");
        var output = Path.Combine(workspace.Root, "authored.docx");

        var diagnostics = WordAuthoring.Author(workspace.Template, output, model);

        var disclosure = Assert.Single(diagnostics);

        Assert.Equal("YADG-WORD-DRAWING-001", disclosure.Code);
        Assert.False(disclosure.IsError);

        using var document = WordprocessingDocument.Open(output, false);
        var all = AllDrawingProperties(document).ToArray();

        Assert.Equal(2, all.Count(p => p.Id!.Value == 2U));

        var authored = Assert.Single(all, p => NameOf(p) == "only");

        Assert.NotEqual(2U, authored.Id!.Value);
        Assert.True(authored.Id!.Value > 0);
    }

    [Fact]
    public void Occupied_maximum_identifier_is_preserved_and_allocation_does_not_wrap()
    {
        using var workspace = DrawingWorkspace.Create(
            bodyDrawings: [(uint.MaxValue, "retained-max")],
            headerDrawings: [],
            figureIds: ["last"]
        );

        var model = Parse($"```diagram {{#last}}\n{Box}\n```");
        var output = Path.Combine(workspace.Root, "authored.docx");

        WordAuthoring.Author(workspace.Template, output, model);

        using var document = WordprocessingDocument.Open(output, false);
        var all = AllDrawingProperties(document).ToArray();

        var listing = string.Join(";", all.Select(p => $"{p.Id?.Value}:{NameOf(p)}"));

        Assert.True(all.Any(p => p.Id!.Value == uint.MaxValue && NameOf(p) == "retained-max"), listing);

        var authored = Assert.Single(all, p => NameOf(p) == "last");

        Assert.True(authored.Id!.Value > 0);
        Assert.NotEqual(uint.MaxValue, authored.Id!.Value);
    }

    [Fact]
    public void Retained_zero_identifier_is_preserved_and_disclosed()
    {
        using var workspace = DrawingWorkspace.Create(
            bodyDrawings: [(0U, "retained-zero")],
            headerDrawings: [],
            figureIds: ["zero"]
        );

        var model = Parse($"```diagram {{#zero}}\n{Box}\n```");
        var output = Path.Combine(workspace.Root, "authored.docx");

        var diagnostics = WordAuthoring.Author(workspace.Template, output, model);

        Assert.Contains(diagnostics, d => d.Code == "YADG-WORD-DRAWING-002" && !d.IsError);

        using var document = WordprocessingDocument.Open(output, false);
        var all = AllDrawingProperties(document).ToArray();

        Assert.Contains(all, p => p.Id!.Value == 0U && NameOf(p) == "retained-zero");

        var authored = Assert.Single(all, p => NameOf(p) == "zero");

        Assert.True(authored.Id!.Value > 0);
    }

    private static YadgDocument Parse(string markdown)
    {
        var result = MarkdownDocumentParser.Parse(markdown, "m0027-a1.md");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics));
        return result.Document!;
    }

    /// <summary>Every wp:docPr in the body and in header parts of the authored document.</summary>
    private static IEnumerable<DW.DocProperties> AllDrawingProperties(WordprocessingDocument document)
    {
        var main = document.MainDocumentPart!;
        List<OpenXmlElement> roots = [main.Document!];

        roots.AddRange(main.HeaderParts.Select(part => (OpenXmlElement)part.Header!));

        return roots.SelectMany(root => root.Descendants<DW.DocProperties>()).ToList();
    }

    private static string NameOf(DW.DocProperties properties) => properties.Name?.Value ?? string.Empty;

    private static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);

        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private sealed class DrawingWorkspace : IDisposable
    {
        public string Root
        {
            get;
        }

        public string Template
        {
            get;
        }

        private DrawingWorkspace(string root, string template)
        {
            Root = root;
            Template = template;
        }

        public static DrawingWorkspace Create(
            (uint Id, string Name)[] bodyDrawings,
            (uint Id, string Name)[] headerDrawings,
            string[] figureIds
        )
        {
            var root = Path.Combine(Path.GetTempPath(), "yadg-m0027-a1-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(root);

            var template = Path.Combine(root, "template.docx");

            using (var document = WordprocessingDocument.Create(template, WordprocessingDocumentType.Document))
            {
                var main = document.AddMainDocumentPart();
                Styles styles = new(new Style { Type = StyleValues.Paragraph, StyleId = "BodyText" });

                styles.Append(
                    Enumerable.Range(1, 9).Select(
                        i => new Style { Type = StyleValues.Paragraph, StyleId = $"Heading{i}" }
                    )
                );

                main.AddNewPart<StyleDefinitionsPart>().Styles = styles;
                main.StyleDefinitionsPart!.Styles!.Save();

                Body body = new();

                foreach (var (id, name) in bodyDrawings)
                {
                    body.Append(new Paragraph(new Run(RetainedDrawing(id, name))));
                }

                foreach (var figure in figureIds)
                {
                    body.Append(new Paragraph(new Run(new Text($"{{{{figure:{figure}}}}}"))));
                }

                body.Append(new Paragraph(new Run(new Text("Static after."))));
                main.Document = new Document(body);

                SectionProperties sectionProperties = new(new PageSize { Width = 11906U, Height = 16838U });

                body.Append(sectionProperties);

                if (headerDrawings.Length > 0)
                {
                    var header = main.AddNewPart<HeaderPart>();

                    header.Header = new Header(
                        headerDrawings.Select(d => new Paragraph(new Run(RetainedDrawing(d.Id, d.Name))))
                    );

                    header.Header.Save();

                    sectionProperties.InsertAt(
                        new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(header) },
                        0
                    );
                }

                main.Document.Save();
            }

            return new DrawingWorkspace(root, template);
        }

        private static Drawing RetainedDrawing(uint id, string name) => new(
            new DW.Inline(
                new DW.Extent { Cx = 1L, Cy = 1L },
                new DW.DocProperties { Id = id, Name = name },
                new DW.NonVisualGraphicFrameDrawingProperties(),
                new A.Graphic(new A.GraphicData())
            )
        );

        public void Dispose() => Directory.Delete(Root, true);
    }
}
