using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Yadg.Core;

namespace Yadg.Word;

public static partial class WordAuthoring
{
    private static readonly string[] RepairableStyleRoles =
    [
        "heading1",
        "heading2",
        "heading3",
        "heading4",
        "heading5",
        "heading6",
        "heading7",
        "heading8",
        "heading9",
        "unordered",
        "ordered",
        "caption",
        "generatedTable",
        "codeInline",
        "blockquote",
        "codeBlock"
    ];

    /// <summary>Adds independent strict style resources for unresolved DOCX roles and binds only those roles.</summary>
    public static IReadOnlyList<string> RepairStyles(string templatePath, IReadOnlyCollection<string>? components = null)
    {
        var selected = components is null
            ? RepairableStyleRoles.ToHashSet(StringComparer.Ordinal)
            : components.ToHashSet(StringComparer.Ordinal);

        var unknown = selected.Except(RepairableStyleRoles, StringComparer.Ordinal).FirstOrDefault();

        if (unknown is not null)
        {
            throw new ArgumentException($"Unknown DOCX component '{unknown}'.", nameof(components));
        }

        using var document = WordprocessingDocument.Open(templatePath, true);
        var main = document.MainDocumentPart ?? throw new InvalidDataException("DOCX has no main document part.");
        var body = main.Document?.Body ?? throw new InvalidDataException("DOCX has no main document body.");
        List<Diagnostic> metadataDiagnostics = new();
        var metadata = ReadMetadata(body, templatePath, metadataDiagnostics);

        if (metadataDiagnostics.Any(diagnostic => diagnostic.IsError))
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, metadataDiagnostics));
        }

        var originalMetadata = metadata;

        foreach (var role in selected)
        {
            if (CountRepairStyleKeys(metadata, role) > 1)
            {
                throw new InvalidDataException($"Duplicate style selector lines for role '{role}' prevent safe repair.");
            }
        }

        var stylesPart = main.StyleDefinitionsPart;
        var styles = stylesPart?.Styles;
        var numbering = main.NumberingDefinitionsPart?.Numbering;
        var resolved = ResolvePresentation(metadata, styles, numbering, templatePath, yolo: false);

        var rolesToRepair = selected.Where(
            role => !resolved.Roles.TryGetValue(role, out var resolution) || !resolution.StrictResolved
        )
            .OrderBy(
                role => Array.IndexOf(RepairableStyleRoles, role)
            ).ToArray();

        List<string> actions = new();
        Dictionary<string, string> repairedStyleIds = new(StringComparer.Ordinal);

        foreach (var role in rolesToRepair)
        {
            var prototype = role switch
            {
                "unordered" => "unorderedListItem",
                "ordered" => "orderedListItem",
                "caption" when metadata.PrototypeBindings.ContainsKey("figureCaption") => "figureCaption",
                "caption" => "tableCaption",
                _ => null
            };

            if (prototype is not null && metadata.PrototypeBindings.ContainsKey(prototype))
            {
                throw new InvalidDataException(
                    $"Selected role '{role}' has an explicitly bound but invalid prototype '{metadata.PrototypeBindings[prototype]}'; repair or remove that prototype binding explicitly first."
                );
            }

            var selector = metadata.Styles.GetValueOrDefault(role, role);
            var existing = styles?.Elements<Style>().ToArray() ?? Array.Empty<Style>();

            var selectorMatches = existing.Where(
                style =>
                    string.Equals(style.StyleId?.Value, selector, StringComparison.Ordinal)
                        || string.Equals(style.StyleName?.Val?.Value, selector, StringComparison.OrdinalIgnoreCase)
                        || (style.Aliases?.Val?.Value ?? string.Empty).Split(',').Any(
                            alias => string.Equals(alias.Trim(), selector, StringComparison.OrdinalIgnoreCase)
                        )
            )
                .ToArray();

            var namedMatches = existing.Where(
                style => string.Equals(style.StyleName?.Val?.Value, selector, StringComparison.OrdinalIgnoreCase)
                    || (style.Aliases?.Val?.Value ?? string.Empty).Split(',').Any(
                        alias => string.Equals(alias.Trim(), selector, StringComparison.OrdinalIgnoreCase)
                    )
            ).ToArray();

            if (selectorMatches.Length > 1 && namedMatches.Length > 1)
            {
                throw new InvalidDataException(
                    $"Style selector '{selector}' for '{role}' is ambiguous; resolve it explicitly before repair."
                );
            }

            stylesPart ??= main.AddNewPart<StyleDefinitionsPart>();
            styles ??= stylesPart.Styles = new Styles();
            var (styleId, displayName) = NewRepairStyleIdentity(role, styles);

            var type = role == "generatedTable"
                ? StyleValues.Table
                : role == "codeInline"
                    ? StyleValues.Character
                    : StyleValues.Paragraph;

            var style = CreateRepairStyle(
                role,
                styleId,
                displayName,
                type,
                role is "unordered" or "ordered"
                    ? AddRepairNumbering(document, ordered: role == "ordered")
                    : null
            );

            styles.AppendChild(style);
            repairedStyleIds[role] = styleId;

            var oldResource = selectorMatches.FirstOrDefault()?.StyleId?.Value;

            actions.Add(
                oldResource is null
                    ? $"{role}: selector '{selector}' added as '{styleId}' ({displayName})."
                    : $"{role}: selector '{selector}' replaced with '{styleId}' ({displayName}); prior style '{oldResource}' retained."
            );

            metadata = BindRepairStyle(body, metadata, role, styleId);
        }

        List<Diagnostic> finalMetadataDiagnostics = new();
        var finalMetadata = ReadMetadata(body, templatePath, finalMetadataDiagnostics);

        if (finalMetadataDiagnostics.Any(diagnostic => diagnostic.IsError))
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, finalMetadataDiagnostics));
        }

        var expectedVersion = originalMetadata.Version == 0 && repairedStyleIds.Count > 0
            ? 2
            : originalMetadata.Version;

        if (finalMetadata.Version != expectedVersion
            || !DictionaryEquals(finalMetadata.PrototypeBindings, originalMetadata.PrototypeBindings))
        {
            throw new InvalidDataException("Repair changed unrelated version or prototype metadata.");
        }

        foreach (var role in RepairableStyleRoles.Except(selected, StringComparer.Ordinal))
        {
            if (!string.Equals(
                finalMetadata.Styles.GetValueOrDefault(role),
                originalMetadata.Styles.GetValueOrDefault(role),
                StringComparison.Ordinal
            ))
            {
                throw new InvalidDataException($"Repair changed the unrelated '{role}' style selector.");
            }
        }

        if (repairedStyleIds.Count > 0)
        {
            numbering = main.NumberingDefinitionsPart?.Numbering;

            var finalResolution = ResolvePresentation(finalMetadata, styles, numbering, templatePath, yolo: false);

            foreach (var (role, expectedId) in repairedStyleIds)
            {
                if (!finalResolution.Roles.TryGetValue(role, out var resolution)
                    || !resolution.StrictResolved
                    || !string.Equals(resolution.SourceId, expectedId, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"Repaired role '{role}' did not strictly resolve to '{expectedId}'."
                    );
                }
            }
        }

        styles?.Save();
        main.Document.Save();
        return actions;
    }

    private static (string Id, string Name) NewRepairStyleIdentity(string role, Styles styles)
    {
        var stem = "YadgRepair" + char.ToUpperInvariant(role[0]) + role[1..];

        var ids = styles.Elements<Style>().Select(style => style.StyleId?.Value).Where(value => value is not null).ToHashSet(
            StringComparer.Ordinal
        );

        var names = styles.Elements<Style>().SelectMany(
            style => new[] { style.StyleName?.Val?.Value }.Concat(
                (style.Aliases?.Val?.Value ?? string.Empty).Split(',')
            )
        )
            .Where(
                value => !string.IsNullOrWhiteSpace(value)
            ).ToHashSet(
                StringComparer.OrdinalIgnoreCase
            );

        for (var suffix = 1; suffix < int.MaxValue; suffix++)
        {
            var id = suffix == 1 ? stem : stem + suffix;
            var name = suffix == 1 ? $"YADG Repair {role}" : $"YADG Repair {role} {suffix}";

            if (!ids.Contains(id) && !names.Contains(name))
            {
                return (id, name);
            }
        }

        throw new InvalidDataException("Unable to allocate a unique repair style identity.");
    }

    private static Style CreateRepairStyle(
        string role,
        string id,
        string name,
        StyleValues type,
        int? numId
    )
    {
        Style style = new()
        {
            Type = type,
            StyleId = id,
            CustomStyle = true
        };

        style.AppendChild(new StyleName { Val = name });

        if (type != StyleValues.Table)
        {
            style.AppendChild(new PrimaryStyle());
        }

        if (type == StyleValues.Table)
        {
            style.AppendChild(
                new StyleTableProperties(
                    new TableBorders(
                        new TopBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                        new LeftBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                        new BottomBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                        new RightBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                        new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                        new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "auto" }
                    )
                )
            );

            return style;
        }

        if (type == StyleValues.Character)
        {
            style.AppendChild(new StyleRunProperties(new RunFonts { Ascii = "Consolas", HighAnsi = "Consolas" }));
            return style;
        }

        ParagraphProperties paragraph = new();
        RunProperties run = new();

        if (role.StartsWith("heading", StringComparison.Ordinal))
        {
            var level = int.Parse(role.AsSpan("heading".Length), System.Globalization.CultureInfo.InvariantCulture);

            paragraph.AppendChild(new KeepNext());
            paragraph.AppendChild(new OutlineLevel { Val = level - 1 });
            run.AppendChild(new Bold());

            run.AppendChild(
                new FontSize
                {
                    Val = level == 1
                        ? "28"
                        : level == 2
                            ? "24"
                            : "22"
                }
            );
        }
        else if (role is "unordered" or "ordered")
        {
            paragraph.AppendChild(
                new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = numId!.Value })
            );

            paragraph.AppendChild(new OutlineLevel { Val = 9 });
        }
        else if (role == "caption")
        {
            run.AppendChild(new Italic());
            run.AppendChild(new FontSize { Val = "18" });
        }
        else if (role == "blockquote")
        {
            paragraph.AppendChild(new Indentation { Left = "360" });
            run.AppendChild(new Italic());
        }
        else if (role == "codeBlock")
        {
            paragraph.AppendChild(new Indentation { Left = "240" });
            run.AppendChild(new RunFonts { Ascii = "Consolas", HighAnsi = "Consolas" });
            run.AppendChild(new FontSize { Val = "20" });
        }

        if (paragraph.ChildElements.Count > 0)
        {
            style.AppendChild(
                new StyleParagraphProperties(paragraph.ChildElements.Select(child => child.CloneNode(true)))
            );
        }

        if (run.ChildElements.Count > 0)
        {
            style.AppendChild(new StyleRunProperties(run.ChildElements.Select(child => child.CloneNode(true))));
        }

        return style;
    }

    private static int AddRepairNumbering(WordprocessingDocument document, bool ordered)
    {
        var main = document.MainDocumentPart!;
        var part = main.NumberingDefinitionsPart ?? main.AddNewPart<NumberingDefinitionsPart>();
        var numbering = part.Numbering ??= new Numbering();

        var abstractIds = numbering.Elements<AbstractNum>().Select(item => item.AbstractNumberId?.Value).Where(
            value => value is >= 0
        ).Select(
            value => value!.Value
        ).ToArray();

        var instanceIds = numbering.Elements<NumberingInstance>().Select(item => item.NumberID?.Value).Where(
            value => value is >= 0
        ).Select(
            value => value!.Value
        ).ToArray();

        if (abstractIds.DefaultIfEmpty(-1).Max() == int.MaxValue || instanceIds.DefaultIfEmpty(0).Max() == int.MaxValue)
        {
            throw new InvalidDataException("DOCX numbering identifiers are exhausted.");
        }

        var abstractId = abstractIds.DefaultIfEmpty(-1).Max() + 1;
        var numId = instanceIds.DefaultIfEmpty(0).Max() + 1;

        AbstractNum abstractNum = new()
        {
            AbstractNumberId = abstractId,
            MultiLevelType = new MultiLevelType { Val = MultiLevelValues.Multilevel }
        };

        for (var levelIndex = 0; levelIndex < 9; levelIndex++)
        {
            var left = (levelIndex + 1) * 360;

            Level level = new()
            {
                LevelIndex = levelIndex
            };

            level.AppendChild(new StartNumberingValue { Val = 1 });

            level.AppendChild(
                new NumberingFormat { Val = ordered ? NumberFormatValues.Decimal : NumberFormatValues.Bullet }
            );

            level.AppendChild(new LevelSuffix { Val = LevelSuffixValues.Tab });
            level.AppendChild(new LevelText { Val = ordered ? $"%{levelIndex + 1}." : "•" });
            level.AppendChild(new LevelJustification { Val = LevelJustificationValues.Left });

            level.AppendChild(
                new PreviousParagraphProperties(
                    new Tabs(new TabStop { Val = TabStopValues.Left, Position = left }),
                    new Indentation
                    {
                        Left = left.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        Hanging = "180"
                    }
                )
            );

            abstractNum.AppendChild(level);
        }

        var firstInstance = numbering.Elements<NumberingInstance>().FirstOrDefault();

        if (firstInstance is null)
        {
            numbering.AppendChild(abstractNum);
        }
        else
        {
            numbering.InsertBefore(abstractNum, firstInstance);
        }

        numbering.AppendChild(new NumberingInstance(new AbstractNumId { Val = abstractId }) { NumberID = numId });
        numbering.Save();
        return numId;
    }

    private static TemplateMetadata BindRepairStyle(
        Body body,
        TemplateMetadata metadata,
        string role,
        string styleId
    )
    {
        Dictionary<string, string> styles = new(metadata.Styles, StringComparer.Ordinal)
        {
            [role] = styleId
        };

        var updated = metadata with
        {
            Version = 2,
            Styles = styles
        };

        WriteMetadataJson(body, updated);

        List<Diagnostic> parsedDiagnostics = new();
        var reparsed = ReadMetadata(body, "<template>", parsedDiagnostics);

        if (parsedDiagnostics.Any(diagnostic => diagnostic.IsError))
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, parsedDiagnostics));
        }

        return reparsed;
    }

    private static int CountRepairStyleKeys(TemplateMetadata metadata, string role)
    {
        var start = metadata.ControlParagraphs.FirstOrDefault(
            paragraph => ParagraphText(paragraph).Trim() == "{{yadg:frontmatter}}"
        );

        var end = metadata.ControlParagraphs.FirstOrDefault(
            paragraph => ParagraphText(paragraph).Trim() == "{{/yadg:frontmatter}}"
        );

        if (start?.Parent is not { } body || end is null)
        {
            return 0;
        }

        var paragraphs = body.Elements<Paragraph>().ToArray();
        var startIndex = Array.IndexOf(paragraphs, start);
        var endIndex = Array.IndexOf(paragraphs, end);

        if (startIndex < 0 || endIndex <= startIndex)
        {
            return 0;
        }

        var payload = string.Concat(
            paragraphs.Skip(startIndex + 1).Take(endIndex - startIndex - 1).Select(ParagraphText)
        );

        using var json = JsonDocument.Parse(payload);
        var root = json.RootElement;

        if (!root.TryGetProperty("styles", out var styleObject) || styleObject.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        JsonElement container;
        string key;

        if (role.StartsWith("heading", StringComparison.Ordinal))
        {
            if (!styleObject.TryGetProperty("headings", out container))
                return 0;

            key = role[^1].ToString();
        }
        else if (role is "unordered" or "ordered")
        {
            if (!styleObject.TryGetProperty("lists", out container))
                return 0;

            key = role;
        }
        else
        {
            container = styleObject;
            key = role;
        }

        return container.ValueKind == JsonValueKind.Object
            ? container.EnumerateObject().Count(property => property.NameEquals(key))
            : 0;
    }

    private static void WriteMetadataJson(Body body, TemplateMetadata metadata)
    {
        Dictionary<string, string> headings = new(StringComparer.Ordinal);
        Dictionary<string, string> lists = new(StringComparer.Ordinal);

        for (var level = 1; level <= 9; level++)
        {
            var key = $"heading{level}";

            if (metadata.Styles.TryGetValue(key, out var selector))
                headings[level.ToString()] = selector;
        }

        foreach (var key in new[] { "unordered", "ordered" })
        {
            if (metadata.Styles.TryGetValue(key, out var selector))
                lists[key] = selector;
        }

        Dictionary<string, object> stylePayload = new(StringComparer.Ordinal)
        {
            ["headings"] = headings,
            ["lists"] = lists
        };

        foreach (var key in new[] { "generatedTable", "caption", "codeInline", "blockquote", "codeBlock" })
        {
            if (metadata.Styles.TryGetValue(key, out var selector))
                stylePayload[key] = selector;
        }

        var payload = JsonSerializer.Serialize(
            new
            {
                version = 2,
                styles = stylePayload,
                prototypes = metadata.PrototypeBindings
            }
        );

        var paragraphs = body.Elements<Paragraph>().ToArray();
        var start = Array.FindIndex(paragraphs, paragraph => ParagraphText(paragraph).Trim() == "{{yadg:frontmatter}}");

        var end = start < 0
            ? -1
            : Array.FindIndex(
                paragraphs,
                start + 1,
                paragraph => ParagraphText(paragraph).Trim() == "{{/yadg:frontmatter}}"
            );

        if (start >= 0 && end > start)
        {
            var endParagraph = paragraphs[end];

            for (var index = end - 1; index > start; index--)
                paragraphs[index].Remove();

            body.InsertBefore(
                new Paragraph(new Run(new Text(payload) { Space = SpaceProcessingModeValues.Preserve })),
                endParagraph
            );

            return;
        }

        Paragraph[] controls =
        [
            new(new Run(new Text("{{yadg:frontmatter}}"))),
            new(new Run(new Text(payload) { Space = SpaceProcessingModeValues.Preserve })),
            new(new Run(new Text("{{/yadg:frontmatter}}")))
        ];

        var firstContent = body.Elements<Paragraph>().FirstOrDefault(
            paragraph => !string.IsNullOrWhiteSpace(ParagraphText(paragraph))
        );

        OpenXmlElement? cursor = null;

        foreach (var paragraph in controls)
        {
            if (cursor is not null)
                body.InsertAfter(paragraph, cursor);
            else if (firstContent is not null)
                body.InsertBefore(paragraph, firstContent);
            else
                body.AppendChild(paragraph);

            cursor = paragraph;
        }
    }

    private static bool DictionaryEquals(IReadOnlyDictionary<string, string> left, IReadOnlyDictionary<string, string> right) =>
        left.Count == right.Count
            && left.All(
                pair => right.TryGetValue(pair.Key, out var value)
                    && string.Equals(pair.Value, value, StringComparison.Ordinal)
            );

}
