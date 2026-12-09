using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Yadg.Core;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace Yadg.Presentation;

public static partial class PresentationAuthoring
{
    private static readonly string[] RepairComponents = [
        "plain",
        "heading",
        "unordered",
        "ordered",
        "codeInline",
        "title",
        "region",
        "prototype"
    ];

    /// <summary>Repairs missing formatting examples in recognized existing prototypes without changing existing examples.</summary>
    public static IReadOnlyList<string> RepairTemplate(
        string templatePath,
        string? component = null,
        string? layout = null,
        int? columns = null,
        ICollection<string>? warnings = null
    )
    {
        if (component is not null && !RepairComponents.Contains(component, StringComparer.Ordinal))
        {
            throw new ArgumentException($"Unknown PPTX component '{component}'.", nameof(component));
        }

        if (layout is not null && !PresentationLayouts.All.ContainsKey(layout))
        {
            throw new ArgumentException($"Unknown PPTX layout '{layout}'.", nameof(layout));
        }

        if (columns is < 1 or > 8)
        {
            throw new ArgumentOutOfRangeException(nameof(columns), "PPTX table columns must be from 1 through 8.");
        }

        if (layout is null
            && component is (
                "title"
                or "region"
                or "prototype"
            ))
        {
            throw new ArgumentException($"--layout is required when --component is '{component}'.");
        }

        using var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(templatePath, true);
        var part = document.PresentationPart ?? throw new InvalidDataException("PPTX has no presentation part.");
        List<Diagnostic> diagnostics = new();
        var prototypes = DiscoverPrototypes(part, diagnostics, templatePath);

        if (diagnostics.Any(diagnostic => diagnostic.IsError))
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, diagnostics));
        }

        if (prototypes.Count == 0 && layout is null)
        {
            throw new InvalidDataException(
                "No recognized prototypes were found. Select a standard layout with --layout to create one."
            );
        }

        if (columns.HasValue
            && (layout is null || !PresentationLayouts.All[layout].Regions.Values.Contains(PresentationRegionType.Table)))
        {
            throw new ArgumentException("--columns requires --layout targeting a table-bearing layout.");
        }

        if (columns.HasValue
            && component is not (
                null
                or "region"
                or "prototype"
            ))
        {
            throw new ArgumentException(
                "--columns is valid only when the selected repair includes a missing table region."
            );
        }

        if (layout is not null && !prototypes.ContainsKey(layout))
        {
            if (component is not (null or "prototype"))
            {
                throw new InvalidDataException(
                    $"No prototype exists for layout '{layout}'; select --component prototype to create it."
                );
            }

            var created = CreatePrototype(part, layout, columns ?? 3);

            var prototype = DiscoverPrototypes(part, new List<Diagnostic>(), templatePath)[layout];

            if (!IsCompletePrototype(prototype, layout))
            {
                throw new InvalidDataException($"Created prototype '{layout}' is missing required native examples.");
            }

            var errors = new OpenXmlValidator().Validate(prototype.Slide).ToArray();

            if (errors.Length > 0)
            {
                throw new InvalidDataException(
                    $"Created prototype '{layout}' is structurally invalid: {errors[0].Description}"
                );
            }

            part.Presentation.Save();
            return created;
        }

        if (component == "prototype")
        {
            if (!IsCompletePrototype(prototypes[layout!], layout!))
            {
                throw new InvalidDataException(
                    $"Prototype '{layout}' is incomplete; select --component title or region to repair its missing structures."
                );
            }

            return Array.Empty<string>();
        }

        if (columns.HasValue)
        {
            if (layout is null || !PresentationLayouts.All[layout].Regions.Values.Contains(PresentationRegionType.Table))
            {
                throw new ArgumentException("--columns requires --layout targeting a table-bearing layout.");
            }

            var selectedPrototype = prototypes[layout];

            if (selectedPrototype.Slide.Descendants<P.GraphicFrame>().Any(
                frame => frame.Graphic?.GraphicData?.GetFirstChild<A.Table>()?.InnerText.Contains(
                    "{{table}}",
                    StringComparison.Ordinal
                ) == true
            ))
            {
                throw new ArgumentException("--columns is valid only when a native table needs creation.");
            }
        }

        var selected = layout is null
            ? prototypes.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            : prototypes.Where(pair => pair.Key == layout);

        List<string> actions = new();

        foreach (var (layoutId, slide) in selected)
        {
            var titles = slide.Slide.Descendants<P.Shape>().Where(
                shape => shape.TextBody?.InnerText.Contains("{{title}}", StringComparison.Ordinal) == true
            ).ToArray();

            if (titles.Length > 1)
            {
                throw new InvalidDataException($"Layout '{layoutId}' has duplicate title markers.");
            }

            var title = titles.SingleOrDefault();

            if (title is null
                && layout is null
                && component is null)
            {
                warnings?.Add(
                    $"Layout '{layoutId}' has no title region; select '--layout {layoutId} --component title' to add one."
                );
            }

            if (title is null && component == "title")
            {
                title = AddMissingShape(part, slide, layoutId, "title", new Rect(.06, .05, .88, .12));
                actions.Add($"title shape added to {layoutId}");
            }

            if (title is null
                && layout is not null
                && component is null)
            {
                title = AddMissingShape(part, slide, layoutId, "title", new Rect(.06, .05, .88, .12));
                actions.Add($"title shape added to {layoutId}");
            }

            if (title is null
                && (
                    component == "title"
                    || component is null && layout is not null
                ))
            {
                throw new InvalidDataException(
                    $"Layout '{layoutId}' has no unique {{title}} shape to repair; select --component title."
                );
            }

            if (title is not null
                && (component is null
                    or "title"
                    or "codeInline"))
            {
                AddCodeSample(title, $"title {layoutId}", actions);
            }

            if (component is "title" or "prototype")
            {
                slide.Slide.Save();
                continue;
            }

            var geometry = RegionRectangles(layoutId);

            foreach (var region in PresentationLayouts.All[layoutId].Regions)
            {
                var marker = $"{{{{{region.Key}}}}}";

                var matchingShapes = slide.Slide.Descendants<P.Shape>().Where(
                    candidate => candidate.TextBody?.InnerText.Contains(marker, StringComparison.Ordinal) == true
                ).ToArray();

                var matchingFrames = slide.Slide.Descendants<P.GraphicFrame>().Where(
                    candidate => candidate.Descendants<A.Text>().Any(text => text.Text == marker)
                ).ToArray();

                var markerOccurrences = slide.Slide.Descendants<P.Shape>()
                    .Sum(
                        candidate => CountOccurrences(candidate.TextBody?.InnerText ?? string.Empty, marker)
                    )
                    + slide.Slide.Descendants<P.GraphicFrame>()
                        .Sum(
                            candidate => CountOccurrences(
                                candidate.Graphic?.GraphicData?.GetFirstChild<A.Table>()?.InnerText ?? string.Empty,
                                marker
                            )
                        );

                if (markerOccurrences > 1)
                {
                    throw new InvalidDataException(
                        $"Layout '{layoutId}' has duplicate region markers for '{region.Key}'."
                    );
                }

                if (region.Value == PresentationRegionType.Table && matchingShapes.Length > 0
                    || region.Value != PresentationRegionType.Table && matchingFrames.Length > 0)
                {
                    throw new InvalidDataException(
                        $"Layout '{layoutId}' has a wrongly typed region marker for '{region.Key}'."
                    );
                }

                if (matchingShapes.Length + matchingFrames.Length == 0
                    && layout is null
                    && component is null)
                {
                    warnings?.Add(
                        $"Layout '{layoutId}' has no '{region.Key}' region; select '--layout {layoutId}' to add its required structures."
                    );

                    continue;
                }

                if (matchingShapes.Length + matchingFrames.Length == 0
                    && layout is not null
                    && (component is null or "region"))
                {
                    var rect = geometry[region.Key];

                    if (region.Value == PresentationRegionType.Table)
                    {
                        EnsureAvailable(
                            slide,
                            rect,
                            part.Presentation.SlideSize!.Cx!.Value,
                            part.Presentation.SlideSize.Cy!.Value,
                            layoutId,
                            region.Key
                        );

                        slide.Slide.CommonSlideData!.ShapeTree!.Append(
                            CreateTableFrame(part, rect, columns ?? 3, id: NextShapeId(slide.Slide, layoutId))
                        );

                        AddTableCodeSamples(
                            slide.Slide.Descendants<P.GraphicFrame>().Last(),
                            layoutId,
                            actions
                        );

                        actions.Add($"native table region added to {layoutId}/{region.Key}");
                    }
                    else
                    {
                        var created = AddMissingShape(
                            part,
                            slide,
                            layoutId,
                            region.Key,
                            rect,
                            image: region.Value == PresentationRegionType.Image
                        );

                        actions.Add(
                            $"{region.Value.ToString().ToLowerInvariant()} region added to {layoutId}/{region.Key}"
                        );

                        if (region.Value == PresentationRegionType.Text)
                        {
                            AddPlainSample(created, layoutId, region.Key, actions);
                            AddHeadingSample(created, layoutId, region.Key, actions);
                            AddListSample(created, layoutId, region.Key, ordered: false, actions);
                            AddListSample(created, layoutId, region.Key, ordered: true, actions);
                            AddCodeSample(created, $"region {layoutId}/{region.Key}", actions);
                        }
                    }

                    continue;
                }

                if (region.Value != PresentationRegionType.Text)
                {
                    continue;
                }

                var shape = matchingShapes.SingleOrDefault();

                if (shape is null || shape.TextBody is null)
                {
                    continue;
                }

                var wantsAll = component is null or "region";

                if (wantsAll || component == "plain")
                {
                    AddPlainSample(shape, layoutId, region.Key, actions);
                }

                if (wantsAll || component == "heading")
                {
                    AddHeadingSample(shape, layoutId, region.Key, actions);
                }

                if (wantsAll || component == "unordered")
                {
                    AddListSample(shape, layoutId, region.Key, ordered: false, actions);
                }

                if (wantsAll || component == "ordered")
                {
                    AddListSample(shape, layoutId, region.Key, ordered: true, actions);
                }

                if (wantsAll || component == "codeInline")
                {
                    AddCodeSample(shape, $"region {layoutId}/{region.Key}", actions);
                }
            }

            foreach (var frame in slide.Slide.Descendants<P.GraphicFrame>().Where(
                candidate => PresentationLayouts.All[layoutId].Regions.Any(
                    region => region.Value == PresentationRegionType.Table
                        && CountOccurrences(
                            candidate.Graphic?.GraphicData?.GetFirstChild<A.Table>()?.InnerText ?? string.Empty,
                            $"{{{{{region.Key}}}}}"
                        ) == 1
                )
            ))
            {
                if (component is null
                    or "region"
                    or "codeInline")
                {
                    AddTableCodeSamples(frame, layoutId, actions);
                }
            }

            ValidateRepairScope(slide, layoutId, component);

            slide.Slide.Save();
        }

        part.Presentation.Save();
        return actions;
    }

    private readonly record struct Rect(
        double X,
        double Y,
        double Width,
        double Height
    );

    private static bool IsCompletePrototype(SlidePart slide, string layout)
    {
        var title = slide.Slide.Descendants<P.Shape>().SingleOrDefault(
            shape => shape.TextBody?.InnerText.Contains("{{title}}", StringComparison.Ordinal) == true
        );

        if (title is null || CountCodeSamples(title) != 1)
        {
            return false;
        }

        foreach (var region in PresentationLayouts.All[layout].Regions)
        {
            var token = $"{{{{{region.Key}}}}}";

            if (region.Value == PresentationRegionType.Table)
            {
                var frame = slide.Slide.Descendants<P.GraphicFrame>().SingleOrDefault(
                    candidate => candidate.Graphic?.GraphicData?.GetFirstChild<A.Table>()?.InnerText.Contains(
                        token,
                        StringComparison.Ordinal
                    ) == true
                );

                if (frame is null || frame.Descendants<A.TableCell>().Any(cell => CountCodeSamples(cell) != 1))
                {
                    return false;
                }

                continue;
            }

            var matches = slide.Slide.Descendants<P.Shape>().Where(
                shape => shape.TextBody?.InnerText.Contains(token, StringComparison.Ordinal) == true
            ).ToArray();

            if (matches.Length != 1)
            {
                return false;
            }

            if (region.Value == PresentationRegionType.Image)
            {
                continue;
            }

            var shape = matches[0];
            var samples = RepairSamples(shape);

            if (!samples.Any(sample => !IsBulletParagraph(sample))
                || !HasHeadingExample(shape.TextBody!, region.Key)
                || !shape.TextBody!.Elements<A.Paragraph>().Any(paragraph => ListKind(paragraph) == 1)
                || !shape.TextBody.Elements<A.Paragraph>().Any(paragraph => ListKind(paragraph) == 2)
                || CountCodeSamples(shape) != 1)
            {
                return false;
            }

            continue;
        }

        return true;
    }

    private static IReadOnlyDictionary<string, Rect> RegionRectangles(string layout)
    {
        const double x = .06, y = .22, w = .88, h = .70, gap = .03;
        string[] ids = PresentationLayouts.All[layout].Regions.Keys.ToArray();
        Dictionary<string, Rect> result = new(StringComparer.Ordinal);

        if (layout is "two-columns"
            or "text-image"
            or "image-text"
            or "text-table"
            or "table-text")
        {
            double width = (w - gap) / 2;

            for (var index = 0; index < ids.Length; index++)
            {
                result[ids[index]] = new Rect(x + index * (width + gap), y, width, h);
            }
        }
        else if (layout is "three-columns")
        {
            double width = (w - 2 * gap) / 3;

            for (var index = 0; index < ids.Length; index++)
            {
                result[ids[index]] = new Rect(x + index * (width + gap), y, width, h);
            }
        }
        else if (layout is "two-rows"
            or "image-above-text"
            or "text-above-image")
        {
            double height = (h - gap) / 2;

            for (var index = 0; index < ids.Length; index++)
            {
                result[ids[index]] = new Rect(x, y + index * (height + gap), w, height);
            }
        }
        else if (layout is "three-rows")
        {
            double height = (h - 2 * gap) / 3;

            for (var index = 0; index < ids.Length; index++)
            {
                result[ids[index]] = new Rect(x, y + index * (height + gap), w, height);
            }
        }
        else if (layout is "grid-2x2")
        {
            double width = (w - gap) / 2, height = (h - gap) / 2;

            for (var index = 0; index < ids.Length; index++)
            {
                result[ids[index]] = new Rect(
                    x + (index % 2) * (width + gap),
                    y + (index / 2) * (height + gap),
                    width,
                    height
                );
            }
        }
        else if (ids.Length == 1)
        {
            result[ids[0]] = new Rect(x, y, w, h);
        }

        return result;
    }

    private static IReadOnlyList<string> CreatePrototype(
        PresentationPart part,
        string layout,
        int columns
    )
    {
        if (columns is < 1 or > 8)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }

        var master = part.SlideMasterParts.FirstOrDefault() ?? throw new InvalidDataException(
            "Cannot create a prototype without a slide master."
        );

        var slideLayout = master.SlideLayoutParts.FirstOrDefault(
            item => item.SlideLayout.Type?.Value == P.SlideLayoutValues.Blank
        )
            ?? master.SlideLayoutParts.FirstOrDefault()
            ?? throw new InvalidDataException("Cannot create a prototype without a related slide layout.");

        var width = part.Presentation.SlideSize?.Cx?.Value ?? 0;
        var height = part.Presentation.SlideSize?.Cy?.Value ?? 0;

        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException("Cannot create a prototype without positive slide dimensions.");
        }

        var slide = part.AddNewPart<SlidePart>();

        slide.AddPart(slideLayout);

        A.TransformGroup groupTransform = new(
            new A.Offset { X = 0, Y = 0 },
            new A.Extents { Cx = width, Cy = height },
            new A.ChildOffset { X = 0, Y = 0 },
            new A.ChildExtents { Cx = width, Cy = height }
        );

        P.ShapeTree tree = new(
            new P.NonVisualGroupShapeProperties(
                new P.NonVisualDrawingProperties { Id = 1U, Name = "" },
                new P.NonVisualGroupShapeDrawingProperties(),
                new P.ApplicationNonVisualDrawingProperties()
            ),
            new P.GroupShapeProperties(groupTransform)
        );

        AddMarkerShape(tree, 2, "prototype", $"{{{{slide:{layout}}}}}", new Rect(.005, .005, .04, .025), width, height);

        List<string> actions = [$"native prototype slide added for {layout}"];
        var title = AddShape(tree, 3, "title", "{{title}}", new Rect(.06, .05, .88, .12), width, height, 2800);

        AddCodeSample(title, $"title {layout}", actions);

        var geometry = RegionRectangles(layout);
        uint id = 4;

        foreach (var region in PresentationLayouts.All[layout].Regions)
        {
            var rect = geometry[region.Key];

            if (region.Value == PresentationRegionType.Table)
            {
                var frame = CreateTableFrame(part, rect, columns, width, height, id++);

                tree.Append(frame);
                AddTableCodeSamples(frame, layout, actions);
            }
            else
            {
                var shape = AddShape(
                    tree,
                    id++,
                    region.Key,
                    $"{{{{{region.Key}}}}}",
                    rect,
                    width,
                    height,
                    1800,
                    image: region.Value == PresentationRegionType.Image
                );

                if (region.Value == PresentationRegionType.Text)
                {
                    AddPlainSample(shape, layout, region.Key, actions);
                    AddHeadingSample(shape, layout, region.Key, actions);
                    AddListSample(shape, layout, region.Key, ordered: false, actions);
                    AddListSample(shape, layout, region.Key, ordered: true, actions);
                    AddCodeSample(shape, $"region {layout}/{region.Key}", actions);
                }
            }
        }

        slide.Slide = new P.Slide(new P.CommonSlideData(tree), new P.ColorMapOverride(new A.MasterColorMapping()))
        {
            ShowMasterShapes = false
        };

        slide.Slide.Save();

        var ids = part.Presentation.SlideIdList ??= new P.SlideIdList();
        var maxId = ids.Elements<P.SlideId>().Select(item => item.Id?.Value ?? 255U).DefaultIfEmpty(255U).Max();

        if (maxId == uint.MaxValue)
        {
            throw new InvalidDataException("No available slide ID.");
        }

        uint next = Math.Max(256U, maxId + 1U);

        while (ids.Elements<P.SlideId>().Any(item => item.Id?.Value == next))
        {
            if (next == uint.MaxValue)
            {
                throw new InvalidDataException("No available slide ID.");
            }

            next++;
        }

        ids.Append(new P.SlideId { Id = next, RelationshipId = part.GetIdOfPart(slide) });
        return actions;
    }

    private static P.Shape AddMissingShape(
        PresentationPart part,
        SlidePart slide,
        string layout,
        string name,
        Rect rect,
        bool image = false
    )
    {
        var x = part.Presentation.SlideSize!.Cx!.Value;
        var y = part.Presentation.SlideSize!.Cy!.Value;
        var tree = slide.Slide.CommonSlideData!.ShapeTree!;
        uint id = NextShapeId(slide.Slide, layout);
        var shape = CreateShape(id, name, image ? $"{{{{{name}}}}}" : $"{{{{{name}}}}}", rect, x, y, 1800);

        EnsureAvailable(slide, rect, x, y, layout, name);
        tree.Append(shape);
        return shape;
    }

    private static void EnsureAvailable(
        SlidePart slidePart,
        Rect rect,
        long width,
        long height,
        string layout,
        string region
    )
    {
        double x = rect.X * width, y = rect.Y * height, right = (rect.X + rect.Width) * width, bottom = (rect.Y + rect.Height) * height;
        var slide = slidePart.Slide;
        var tree = slide.CommonSlideData?.ShapeTree ?? throw new InvalidDataException("Slide has no shape tree.");

        foreach (var child in tree.ChildElements.Skip(2))
        {
            if (child is P.Shape shape && SlideMarker.IsMatch(shape.TextBody?.InnerText ?? string.Empty))
            {
                continue;
            }

            if (child is P.GroupShape)
            {
                throw new InvalidDataException(
                    $"Cannot place missing {region} region in '{layout}' because a grouped shape has unknown bounds; add the region manually."
                );
            }

            long sx, sy, sw, sh;

            if (child is P.Shape pshape && GetShapeTransform(slidePart, pshape) is { } transform)
            {
                sx = transform.Offset?.X?.Value ?? throw new InvalidDataException(
                    $"Cannot determine shape bounds in '{layout}'."
                );

                sy = transform.Offset?.Y?.Value ?? throw new InvalidDataException(
                    $"Cannot determine shape bounds in '{layout}'."
                );

                sw = transform.Extents?.Cx?.Value ?? throw new InvalidDataException(
                    $"Cannot determine shape bounds in '{layout}'."
                );

                sh = transform.Extents?.Cy?.Value ?? throw new InvalidDataException(
                    $"Cannot determine shape bounds in '{layout}'."
                );
            }
            else if (child is P.GraphicFrame frame)
            {
                sx = frame.Transform?.Offset?.X?.Value ?? throw new InvalidDataException(
                    $"Cannot determine frame bounds in '{layout}'."
                );

                sy = frame.Transform?.Offset?.Y?.Value ?? throw new InvalidDataException(
                    $"Cannot determine frame bounds in '{layout}'."
                );

                sw = frame.Transform?.Extents?.Cx?.Value ?? throw new InvalidDataException(
                    $"Cannot determine frame bounds in '{layout}'."
                );

                sh = frame.Transform?.Extents?.Cy?.Value ?? throw new InvalidDataException(
                    $"Cannot determine frame bounds in '{layout}'."
                );
            }
            else if (child is P.Picture picture && picture.ShapeProperties?.Transform2D is { } pictureTransform)
            {
                sx = pictureTransform.Offset?.X?.Value ?? throw new InvalidDataException(
                    $"Cannot determine picture bounds in '{layout}'."
                );

                sy = pictureTransform.Offset?.Y?.Value ?? throw new InvalidDataException(
                    $"Cannot determine picture bounds in '{layout}'."
                );

                sw = pictureTransform.Extents?.Cx?.Value ?? throw new InvalidDataException(
                    $"Cannot determine picture bounds in '{layout}'."
                );

                sh = pictureTransform.Extents?.Cy?.Value ?? throw new InvalidDataException(
                    $"Cannot determine picture bounds in '{layout}'."
                );
            }
            else if (child is P.ConnectionShape connector
                && connector.ShapeProperties?.Transform2D is { } connectorTransform)
            {
                sx = connectorTransform.Offset?.X?.Value ?? throw new InvalidDataException(
                    $"Cannot determine connector bounds in '{layout}'."
                );

                sy = connectorTransform.Offset?.Y?.Value ?? throw new InvalidDataException(
                    $"Cannot determine connector bounds in '{layout}'."
                );

                sw = connectorTransform.Extents?.Cx?.Value ?? throw new InvalidDataException(
                    $"Cannot determine connector bounds in '{layout}'."
                );

                sh = connectorTransform.Extents?.Cy?.Value ?? throw new InvalidDataException(
                    $"Cannot determine connector bounds in '{layout}'."
                );
            }
            else
            {
                throw new InvalidDataException(
                    $"Cannot determine whether existing content of type '{child.GetType().Name}' ({(child is P.Shape unknownShape
                        ? unknownShape.NonVisualShapeProperties?.NonVisualDrawingProperties?.Name?.Value + " " + unknownShape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.OuterXml
                        : child.InnerText)}) overlaps the approved {region} area in '{layout}'; add it manually after reviewing the slide."
                );
            }

            if (sx < right
                && sx + sw > x
                && sy < bottom
                && sy + sh > y)
            {
                throw new InvalidDataException(
                    $"Cannot place missing {region} region in '{layout}' because existing content occupies the approved area; move existing content or edit the template manually."
                );
            }
        }
    }

    private static A.Transform2D? GetShapeTransform(SlidePart slidePart, P.Shape shape)
    {
        if (shape.ShapeProperties?.Transform2D is { } transform)
        {
            return transform;
        }

        var placeholder = shape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape;

        if (placeholder is null)
        {
            return null;
        }

        var layoutPart = slidePart.GetPartsOfType<SlideLayoutPart>().SingleOrDefault();

        if (layoutPart is null)
        {
            return null;
        }

        var candidates = layoutPart.SlideLayout.CommonSlideData?.ShapeTree?.Elements<P.Shape>() ?? Enumerable.Empty<P.Shape>();

        var layoutTransform = candidates.FirstOrDefault(
            candidate =>
                    candidate.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Index?.Value == placeholder.Index?.Value
                        && candidate.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Type?.Value == placeholder.Type?.Value
        )?.ShapeProperties?.Transform2D
            ?? candidates.FirstOrDefault(
                candidate => candidate.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Type?.Value == placeholder.Type?.Value
            )?.ShapeProperties?.Transform2D;

        if (layoutTransform is not null)
        {
            return layoutTransform;
        }

        var masterShapes = layoutPart.SlideMasterPart?.SlideMaster.CommonSlideData?.ShapeTree?.Elements<P.Shape>() ?? Enumerable.Empty<P.Shape>();

        return masterShapes.FirstOrDefault(
            candidate =>
                    candidate.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Index?.Value == placeholder.Index?.Value
                        && candidate.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Type?.Value == placeholder.Type?.Value
        )?.ShapeProperties?.Transform2D
            ?? masterShapes.FirstOrDefault(
                candidate => candidate.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Type?.Value == placeholder.Type?.Value
            )?.ShapeProperties?.Transform2D;
    }

    private static uint NextShapeId(P.Slide slide, string layout)
    {
        var maxId = slide.Descendants<P.NonVisualDrawingProperties>().Select(item => item.Id?.Value ?? 1U).DefaultIfEmpty(
            1U
        ).Max();

        if (maxId == uint.MaxValue)
        {
            throw new InvalidDataException($"No available shape ID in layout '{layout}'.");
        }

        return maxId + 1U;
    }

    private static void AddMarkerShape(
        P.ShapeTree tree,
        uint id,
        string name,
        string text,
        Rect rect,
        long width,
        long height
    ) => tree.Append(CreateShape(id, name, text, rect, width, height, 1000, marker: true));

    private static P.Shape AddShape(
        P.ShapeTree tree,
        uint id,
        string name,
        string text,
        Rect rect,
        long width,
        long height,
        int font,
        bool image = false
    )
    {
        var shape = CreateShape(id, name, text, rect, width, height, font, image);

        tree.Append(shape);
        return shape;
    }

    private static P.Shape CreateShape(
        uint id,
        string name,
        string text,
        Rect rect,
        long width,
        long height,
        int font,
        bool image = false,
        bool marker = false
    )
    {
        long x = (long)Math.Round(rect.X * width), y = (long)Math.Round(rect.Y * height), cx = (long)Math.Round(
            rect.Width * width
        ), cy = (long)Math.Round(rect.Height * height);

        P.Shape shape = new(
            new P.NonVisualShapeProperties(
                new P.NonVisualDrawingProperties { Id = id, Name = name },
                new P.NonVisualShapeDrawingProperties { TextBox = true },
                new P.ApplicationNonVisualDrawingProperties()
            ),
            new P.ShapeProperties(
                new A.Transform2D(new A.Offset { X = x, Y = y }, new A.Extents { Cx = cx, Cy = cy }),
                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }
            ),
            new P.TextBody(
                new A.BodyProperties(),
                new A.ListStyle(),
                new A.Paragraph(
                    new A.ParagraphProperties(new A.NoBullet()),
                    new A.Run(
                        new A.RunProperties { FontSize = font, Bold = name == "title" || marker },
                        new A.Text(text)
                    )
                )
            )
        );

        return shape;
    }

    private static P.GraphicFrame CreateTableFrame(
        PresentationPart part,
        Rect rect,
        int columns,
        long? slideWidth = null,
        long? slideHeight = null,
        uint id = 100
    )
    {
        var width = slideWidth ?? part.Presentation.SlideSize!.Cx!.Value;
        var height = slideHeight ?? part.Presentation.SlideSize!.Cy!.Value;

        long x = (long)Math.Round(rect.X * width), y = (long)Math.Round(rect.Y * height), cx = (long)Math.Round(
            rect.Width * width
        ), cy = (long)Math.Round(rect.Height * height);

        A.TableCell Cell(string text, bool header) => new(
            new A.TextBody(
                new A.BodyProperties(),
                new A.ListStyle(),
                new A.Paragraph(
                    new A.ParagraphProperties(new A.NoBullet()),
                    new A.Run(new A.RunProperties { Bold = header, FontSize = 1800 }, new A.Text(text))
                )
            ),
            new A.TableCellProperties()
        );

        A.TableRow Row(bool header) => new(
            Enumerable.Range(0, columns).Select(
                index => Cell(
                    header && index == 0
                        ? "{{table}}"
                        : header
                            ? $"Header {index + 1}"
                            : $"Value {index + 1}",
                    header
                )
            ).ToArray()
        )
        {
            Height = cy / 2
        };

        A.Table table = new(
            new A.TableProperties(),
            new A.TableGrid(
                Enumerable.Range(0, columns).Select(_ => new A.GridColumn { Width = cx / columns }).ToArray()
            ),
            Row(true),
            Row(false)
        );

        return new P.GraphicFrame(
            new P.NonVisualGraphicFrameProperties(
                new P.NonVisualDrawingProperties { Id = id, Name = "table" },
                new P.NonVisualGraphicFrameDrawingProperties(),
                new P.ApplicationNonVisualDrawingProperties()
            ),
            new P.Transform(new A.Offset { X = x, Y = y }, new A.Extents { Cx = cx, Cy = cy }),
            new A.Graphic(new A.GraphicData(table) { Uri = "http://schemas.openxmlformats.org/drawingml/2006/table" })
        );
    }

    private static A.Paragraph[] RepairSamples(P.Shape shape) =>
        shape.TextBody!.Elements<A.Paragraph>().Where(
            paragraph =>
                paragraph.InnerText.Length > 0
                    && !paragraph.InnerText.Contains("{{", StringComparison.Ordinal)
                    && !paragraph.Descendants<A.Run>().Any(IsCodeSample)
        ).ToArray();

    private static void AddPlainSample(
        P.Shape shape,
        string layout,
        string region,
        List<string> actions
    )
    {
        var samples = RepairSamples(shape);
        var plain = samples.Where(paragraph => !IsBulletParagraph(paragraph)).ToArray();

        if (plain.Length == 1 && IsLikelyHeading(plain[0]))
        {
            var headingSize = ParagraphFontSize(plain[0]);

            if (headingSize <= 1000)
            {
                throw new InvalidDataException(
                    $"Cannot place a plain sample below the existing heading sample in {layout}/{region}; adjust the sample manually."
                );
            }

            var bodySize = Math.Max(1000, Math.Min(1800, headingSize - 400));
            var body = NewSampleFromShape(shape, "Body text", bodySize, noBullet: true);

            plain[0].InsertBeforeSelf(body);
            actions.Add($"plain sample added before the existing heading in {layout}/{region}");
            return;
        }

        if (plain.Length > 0)
        {
            return;
        }

        InsertSample(shape, NewSampleFromShape(shape, "Body text", 1800, noBullet: true));
        actions.Add($"plain sample added to {layout}/{region}");
    }

    private static bool IsLikelyHeading(A.Paragraph paragraph) =>
        ParagraphFontSize(paragraph) >= 2400
            || paragraph.Descendants<A.RunProperties>().Any(properties => properties.Bold?.Value == true);

    private static void AddHeadingSample(
        P.Shape shape,
        string layout,
        string region,
        List<string> actions
    )
    {
        if (HasHeadingExample(shape.TextBody!, region))
        {
            return;
        }

        var existingSize = RepairSamples(shape).Select(ParagraphFontSize).Where(size => size > 0).DefaultIfEmpty(1800).Max();
        var size = existingSize > 2200 ? existingSize + 400 : 2200;

        if (size > 9600)
        {
            throw new InvalidDataException(
                $"Cannot choose a safe heading sample size in {layout}/{region}; existing sample exceeds the 96 pt limit."
            );
        }

        InsertSample(shape, NewSampleFromShape(shape, "Content heading", size, noBullet: true, bold: true));
        actions.Add($"heading sample added to {layout}/{region}");
    }

    private static void AddListSample(
        P.Shape shape,
        string layout,
        string region,
        bool ordered,
        List<string> actions
    )
    {
        var expected = ordered ? 2 : 1;

        if (shape.TextBody!.Elements<A.Paragraph>().Any(paragraph => ListKind(paragraph) == expected))
        {
            return;
        }

        for (var level = 0; level < 9; level++)
        {
            var sample = NewSampleFromShape(shape, "List item", 1800, ordered ? 2 : 1);
            var properties = sample.ParagraphProperties!;

            properties.Level = level;
            properties.LeftMargin = (level + 1) * 228600;
            properties.Indent = -114300;
            InsertSample(shape, sample);
        }

        actions.Add($"{(ordered ? "ordered" : "unordered")} list sample added to {layout}/{region}");
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int offset = 0;

        while ((offset = text.IndexOf(value, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += value.Length;
        }

        return count;
    }

    private static void ValidateRepairScope(
        SlidePart slide,
        string layout,
        string? component
    )
    {
        var titleOccurrences = slide.Slide.Descendants<P.Shape>()
            .Sum(
                shape => CountOccurrences(shape.TextBody?.InnerText ?? string.Empty, "{{title}}")
            );

        if (component is null
            or "title"
            or "prototype"
            && titleOccurrences > 1)
        {
            throw new InvalidDataException($"Layout '{layout}' has duplicate title markers.");
        }

        foreach (var region in PresentationLayouts.All[layout].Regions)
        {
            var token = $"{{{{{region.Key}}}}}";

            var shapeCount = slide.Slide.Descendants<P.Shape>()
                .Sum(
                    shape => CountOccurrences(shape.TextBody?.InnerText ?? string.Empty, token)
                );

            var tableCount = slide.Slide.Descendants<P.GraphicFrame>()
                .Sum(
                    frame => CountOccurrences(
                        frame.Graphic?.GraphicData?.GetFirstChild<A.Table>()?.InnerText ?? string.Empty,
                        token
                    )
                );

            var expected = region.Value == PresentationRegionType.Table ? tableCount : shapeCount;
            var wrongType = region.Value == PresentationRegionType.Table ? shapeCount : tableCount;

            if (expected > 1 || wrongType > 0)
            {
                throw new InvalidDataException(
                    $"Layout '{layout}' has a duplicate or wrongly typed marker for '{region.Key}'."
                );
            }

            if (component is "plain"
                or "heading"
                or "unordered"
                or "ordered"
                or "codeInline"
                && region.Value != PresentationRegionType.Text)
            {
                continue;
            }

            if (region.Value != PresentationRegionType.Text || expected == 0)
            {
                continue;
            }

            var shape = slide.Slide.Descendants<P.Shape>().Single(
                candidate =>
                    CountOccurrences(candidate.TextBody?.InnerText ?? string.Empty, token) == 1
            );

            if (component is null
                or "region"
                or "prototype"
                or "plain")
            {
                if (!RepairSamples(shape).Any(sample => !IsBulletParagraph(sample)))
                {
                    throw new InvalidDataException($"Repaired text region '{layout}/{region.Key}' has no plain sample.");
                }
            }

            if (component is null
                or "region"
                or "prototype"
                or "heading")
            {
                if (!HasHeadingExample(shape.TextBody!, region.Key))
                {
                    throw new InvalidDataException(
                        $"Repaired text region '{layout}/{region.Key}' has no heading sample."
                    );
                }
            }

            if (component is null
                or "region"
                or "prototype"
                or "unordered")
            {
                if (!shape.TextBody!.Elements<A.Paragraph>().Any(paragraph => ListKind(paragraph) == 1))
                {
                    throw new InvalidDataException(
                        $"Repaired text region '{layout}/{region.Key}' has no unordered-list sample."
                    );
                }
            }

            if (component is null
                or "region"
                or "prototype"
                or "ordered")
            {
                if (!shape.TextBody!.Elements<A.Paragraph>().Any(paragraph => ListKind(paragraph) == 2))
                {
                    throw new InvalidDataException(
                        $"Repaired text region '{layout}/{region.Key}' has no ordered-list sample."
                    );
                }
            }

            if (component is null
                or "region"
                or "prototype"
                or "codeInline")
            {
                if (CountCodeSamples(shape) != 1)
                {
                    throw new InvalidDataException(
                        $"Repaired text region '{layout}/{region.Key}' has no unique inline-code sample."
                    );
                }
            }
        }

        var errors = new OpenXmlValidator().Validate(slide.Slide).ToArray();

        if (errors.Length > 0)
        {
            throw new InvalidDataException(
                $"Repaired prototype '{layout}' is structurally invalid: {errors[0].Description}"
            );
        }
    }

    private static A.Paragraph NewSample(
        string text,
        int fontSize,
        int bulletKind = -1,
        bool noBullet = false,
        bool bold = false
    )
    {
        A.ParagraphProperties paragraphProperties = new();

        if (noBullet || bulletKind < 0)
        {
            paragraphProperties.AppendChild(new A.NoBullet());
        }
        else
        {
            paragraphProperties.Level = 0;
            paragraphProperties.LeftMargin = 228600;
            paragraphProperties.Indent = -114300;

            if (bulletKind == 1)
            {
                paragraphProperties.AppendChild(new A.CharacterBullet { Char = "•" });
            }
            else
            {
                paragraphProperties.AppendChild(
                    new A.AutoNumberedBullet { Type = A.TextAutoNumberSchemeValues.ArabicPeriod, StartAt = 1 }
                );
            }
        }

        A.RunProperties runProperties = new()
        {
            FontSize = fontSize
        };

        if (bold)
        {
            runProperties.Bold = true;
        }

        return new A.Paragraph(paragraphProperties, new A.Run(runProperties, new A.Text(text)));
    }

    private static A.Paragraph NewSampleFromShape(
        P.Shape shape,
        string text,
        int fontSize,
        int bulletKind = -1,
        bool noBullet = false,
        bool bold = false
    )
    {
        var exemplar = RepairSamples(shape).FirstOrDefault(paragraph => !IsBulletParagraph(paragraph))
            ?? RepairSamples(shape).FirstOrDefault();

        if (exemplar is null)
        {
            return NewSample(text, fontSize, bulletKind, noBullet, bold);
        }

        var clone = (A.Paragraph)exemplar.CloneNode(true);
        var properties = clone.ParagraphProperties ?? new A.ParagraphProperties();

        if (clone.ParagraphProperties is null)
        {
            clone.PrependChild(properties);
        }

        properties.RemoveAllChildren<A.BulletColor>();
        properties.RemoveAllChildren<A.BulletSizePercentage>();
        properties.RemoveAllChildren<A.BulletSizePoints>();
        properties.RemoveAllChildren<A.BulletSizeText>();
        properties.RemoveAllChildren<A.BulletFont>();
        properties.RemoveAllChildren<A.NoBullet>();
        properties.RemoveAllChildren<A.CharacterBullet>();
        properties.RemoveAllChildren<A.AutoNumberedBullet>();

        if (bulletKind < 0 || noBullet)
        {
            properties.AddChild(new A.NoBullet(), true);
        }
        else
        {
            properties.Level = 0;
            properties.LeftMargin = 228600;
            properties.Indent = -114300;

            if (bulletKind == 1)
            {
                properties.AddChild(new A.CharacterBullet { Char = "•" }, true);
            }
            else
            {
                properties.AddChild(
                    new A.AutoNumberedBullet { Type = A.TextAutoNumberSchemeValues.ArabicPeriod, StartAt = 1 },
                    true
                );
            }
        }

        foreach (var child in clone.ChildElements.Where(child => child != properties).ToArray())
        {
            child.Remove();
        }

        var sourceRun = exemplar.Elements<A.Run>().FirstOrDefault();
        A.Run run;

        if (sourceRun is null)
        {
            run = new A.Run(new A.RunProperties(), new A.Text(text));
        }
        else
        {
            run = (A.Run)sourceRun.CloneNode(true);

            foreach (var child in run.ChildElements.Where(child => child is not A.RunProperties).ToArray())
            {
                child.Remove();
            }

            run.AppendChild(new A.Text(text));
            run.RunProperties ??= new A.RunProperties();
        }

        run.RunProperties!.FontSize = fontSize;

        if (bold)
        {
            run.RunProperties.Bold = true;
        }
        else if (noBullet)
        {
            run.RunProperties.Bold = false;
        }

        clone.AppendChild(run);
        return clone;
    }

    private static void InsertSample(P.Shape shape, A.Paragraph sample)
    {
        var paragraphs = shape.TextBody!.Elements<A.Paragraph>().ToArray();

        var marker = paragraphs.FirstOrDefault(
            paragraph => paragraph.InnerText.Contains("{{", StringComparison.Ordinal)
        );

        var cursor = paragraphs.LastOrDefault(paragraph => paragraph != marker) ?? marker;

        if (cursor is null)
        {
            shape.TextBody.AppendChild(sample);
        }
        else
        {
            cursor.InsertAfterSelf(sample);
        }
    }

    private static void AddCodeSample(
        P.Shape shape,
        string scope,
        List<string> actions
    )
    {
        var count = CountCodeSamples(shape);

        if (count > 1)
        {
            throw new InvalidDataException($"Duplicate inline-code examples in {scope}.");
        }

        if (count == 1)
        {
            return;
        }

        A.RunProperties runProperties = new()
        {
            FontSize = 1800
        };

        runProperties.AppendChild(new A.LatinFont { Typeface = "Consolas" });

        A.Paragraph paragraph = new(
            new A.ParagraphProperties(new A.NoBullet()),
            new A.Run(runProperties, new A.Text("{{codeInline}}"))
        );

        InsertSample(shape, paragraph);
        actions.Add($"inline-code sample added to {scope}");
    }

    private static void AddTableCodeSamples(
        OpenXmlElement shape,
        string layout,
        List<string> actions
    )
    {
        foreach (var cell in shape.Descendants<A.TableCell>())
        {
            var count = CountCodeSamples(cell);

            if (count > 1)
            {
                throw new InvalidDataException($"Duplicate inline-code examples in a table cell on layout '{layout}'.");
            }

            if (count == 1)
            {
                continue;
            }

            var textBody = cell.GetFirstChild<A.TextBody>() ?? throw new InvalidDataException(
                $"Table cell on layout '{layout}' has no text body."
            );

            var paragraphs = textBody.Elements<A.Paragraph>().ToArray();

            A.RunProperties properties = new()
            {
                FontSize = 1800
            };

            properties.AppendChild(new A.LatinFont { Typeface = "Consolas" });

            A.Run run = new(properties, new A.Text("{{codeInline}}"));

            if (paragraphs.Length == 1 && paragraphs[0].InnerText.Trim() == "{{table}}")
            {
                textBody.AppendChild(new A.Paragraph(new A.ParagraphProperties(new A.NoBullet()), run));
            }
            else if (paragraphs.Length > 0)
            {
                paragraphs[0].AppendChild(run);
            }
            else
            {
                textBody.AppendChild(new A.Paragraph(new A.ParagraphProperties(new A.NoBullet()), run));
            }

            actions.Add($"inline-code example added to a table cell on {layout}");
        }
    }
}
