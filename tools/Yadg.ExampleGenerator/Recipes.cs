using System.Text.Json;
using System.Text.Json.Serialization;

namespace Yadg.ExampleGenerator;

// Typed fixed maintenance recipes for the native proofs. Variants are selected by the "kind" discriminator; an unknown
// kind fails deserialization instead of being skipped. These records describe the planner-reviewed publication inputs,
// not a general YADG input schema.

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(TextInline), "text")]
[JsonDerivedType(typeof(BoldInline), "bold")]
[JsonDerivedType(typeof(StrikeInline), "strike")]
[JsonDerivedType(typeof(CodeInline), "code")]
[JsonDerivedType(typeof(LinkInline), "link")]
[JsonDerivedType(typeof(RefInline), "ref")]
public abstract record Inline;

public sealed record TextInline(string Text) : Inline;

public sealed record BoldInline(string Text) : Inline;

public sealed record StrikeInline(string Text) : Inline;

public sealed record CodeInline(string Text) : Inline;

public sealed record LinkInline(string Text, string Target) : Inline;

public sealed record RefInline(string Target) : Inline;

public sealed record ListItemModel(
    int Level,
    bool Ordered,
    bool? Task,
    IReadOnlyList<Inline> Inlines
);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(HeadingBlock), "heading")]
[JsonDerivedType(typeof(ParagraphBlock), "paragraph")]
[JsonDerivedType(typeof(ListBlock), "list")]
[JsonDerivedType(typeof(QuoteBlock), "quote")]
[JsonDerivedType(typeof(CodeBlock), "code-block")]
[JsonDerivedType(typeof(TableBlock), "table")]
[JsonDerivedType(typeof(GridTableBlock), "grid-table")]
[JsonDerivedType(typeof(FigureBlock), "figure")]
public abstract record Block;

public sealed record HeadingBlock(
    int Level,
    string? Id,
    IReadOnlyList<Inline> Inlines
) : Block;

public sealed record ParagraphBlock(IReadOnlyList<Inline> Inlines) : Block;

public sealed record ListBlock(IReadOnlyList<ListItemModel> Items) : Block;

public sealed record QuoteBlock(int Level, IReadOnlyList<Inline> Inlines) : Block;

public sealed record CodeBlock(string Language, IReadOnlyList<string> Lines) : Block;

public sealed record TableBlock(
    string Id,
    string? Caption,
    IReadOnlyList<IReadOnlyList<Inline>> Header,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<Inline>>> Rows
) : Block;

public sealed record GridTableBlock(
    string Id,
    string? Caption,
    IReadOnlyList<IReadOnlyList<Inline>> Header,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<Inline>>> Rows
) : Block;

// Producer "raster" uses Path (workspace-relative local PNG). Diagram producers use Source (for the deck) or the workspace
// Markdown fence with the same identifier (for the Word report).
public sealed record FigureBlock(
    string Id,
    string? Caption,
    string Producer,
    string? Path,
    string? Source
) : Block;

public sealed record WordSection(string Id, IReadOnlyList<Block> Blocks);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(CoverPlacement), "cover")]
[JsonDerivedType(typeof(IndexesPlacement), "indexes")]
[JsonDerivedType(typeof(SectionPlacement), "section")]
[JsonDerivedType(typeof(FigurePlacement), "figure")]
[JsonDerivedType(typeof(PreparedTablePlacement), "prepared-table")]
public abstract record Placement;

public sealed record CoverPlacement(
    string Title,
    string Subtitle,
    string Edition,
    string Figure,
    string Section
) : Placement;

public sealed record IndexesPlacement(
    IReadOnlyList<int> TocLevels,
    string FigureSequence,
    string TableSequence
) : Placement;

public sealed record SectionPlacement(string Id) : Placement;

public sealed record FigurePlacement(string Id) : Placement;

public sealed record PreparedTablePlacement(string Id) : Placement;

public sealed record WordPlan(
    int Version,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyList<Placement> PhysicalOrder,
    IReadOnlyList<string> Overrides,
    IReadOnlyList<WordSection> Sections,
    string? Notes
);

public sealed record RegionGeometry(
    string Type,
    double[] Rect,
    double? Pad,
    double? Body,
    double? Heading,
    double[]? Columns
);

public sealed record SlideGeometry(
    double[] Title,
    double TitleSize,
    bool Dark,
    IReadOnlyDictionary<string, RegionGeometry> Regions
);

public sealed record SlidePlan(
    string Layout,
    IReadOnlyList<Inline> Title,
    SlideGeometry Geometry,
    IReadOnlyDictionary<string, IReadOnlyList<Block>> Regions
);

public sealed record PowerPointPlan(
    int Version,
    double[] Canvas,
    IReadOnlyDictionary<string, string> Colors,
    string? Font,
    string? CodeFont,
    IReadOnlyList<SlidePlan> Slides
);

public static class RecipeLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowOutOfOrderMetadataProperties = true,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static WordPlan ReadWordPlan(string path) =>
        JsonSerializer.Deserialize<WordPlan>(File.ReadAllText(path), Options) ?? throw new InvalidDataException(
            $"Empty Word recipe: {path}"
        );

    public static PowerPointPlan ReadPowerPointPlan(string path) =>
        JsonSerializer.Deserialize<PowerPointPlan>(File.ReadAllText(path), Options) ?? throw new InvalidDataException(
            $"Empty PowerPoint recipe: {path}"
        );
}
