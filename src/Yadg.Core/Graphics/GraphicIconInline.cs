using System.Text.RegularExpressions;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax.Inlines;

namespace Yadg.Core.Graphics;

internal sealed class GraphicIconInline : LeafInline
{
    public required string Name
    {
        get; init;
    }
}

internal sealed class GraphicIconInlineParser : InlineParser
{
    private static readonly Regex Token = new(
        @"^:icon\[(?<name>[a-z][a-z0-9]*(?:-[a-z0-9]+)*)\]",
        RegexOptions.CultureInvariant
    );

    public GraphicIconInlineParser() => OpeningCharacters = [':'];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (slice.CurrentChar != ':')
        {
            return false;
        }

        int slashCount = 0;

        for (var i = slice.Start - 1; i >= 0 && slice.Text[i] == '\\'; i--)
        {
            slashCount++;
        }

        if ((slashCount & 1) != 0)
        {
            return false;
        }

        var text = slice.Text[slice.Start..(slice.End + 1)];
        var match = Token.Match(text);

        if (!match.Success)
        {
            return false;
        }

        processor.Inline = new GraphicIconInline { Name = match.Groups["name"].Value };
        slice.Start += match.Length;
        return true;
    }
}
