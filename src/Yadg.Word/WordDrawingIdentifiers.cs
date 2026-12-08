using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;

namespace Yadg.Word;

/// <summary>
/// Document-scoped identity ledger for <c>wp:docPr</c> drawing properties (M0027 A1).
/// Captures the drawings that already exist in the output package (template-retained drawings)
/// before any YADG insertion, then assigns fresh positive identifiers to every drawing that
/// YADG introduced or cloned, avoiding every retained identifier. Retained drawings are never
/// modified; their original identifiers are preserved even when they are invalid or duplicated.
/// </summary>
internal sealed class WordDrawingIdentifiers
{
    private readonly HashSet<OpenXmlElement> retained = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<uint> occupied = new();
    private readonly SortedSet<uint> duplicateRetained = new();
    private int invalidRetained;

    private WordDrawingIdentifiers()
    {
    }

    /// <summary>Retained positive identifiers that appear on more than one retained drawing (pre-existing defect).</summary>
    public IReadOnlyCollection<uint> DuplicateRetainedIds => duplicateRetained;

    /// <summary>Retained drawings whose identifier is absent or zero (pre-existing defect, left unchanged).</summary>
    public int InvalidRetainedCount => invalidRetained;

    /// <summary>Captures retained drawing identity across every package part reachable from the main document, traversing each part once.</summary>
    public static WordDrawingIdentifiers Capture(WordprocessingDocument document)
    {
        var ledger = new WordDrawingIdentifiers();
        var counts = new Dictionary<uint, int>();

        foreach (var drawing in EnumerateDrawingProperties(document))
        {
            ledger.retained.Add(drawing);

            if (drawing.Id?.Value is { } id && id > 0)
            {
                ledger.occupied.Add(id);
                counts[id] = counts.GetValueOrDefault(id) + 1;
            }
            else
            {
                ledger.invalidRetained++;
            }
        }

        foreach (var (id, count) in counts)
        {
            if (count > 1)
            {
                ledger.duplicateRetained.Add(id);
            }
        }

        return ledger;
    }

    /// <summary>
    /// Assigns a fresh identifier to every drawing property that was not retained from the template.
    /// Each identifier is positive, unique within the document, and avoids all retained identifiers.
    /// </summary>
    public void Normalize(WordprocessingDocument document)
    {
        ulong next = 1;

        foreach (var drawing in EnumerateDrawingProperties(document))
        {
            if (retained.Contains(drawing))
            {
                continue;
            }

            while (next <= uint.MaxValue && occupied.Contains((uint)next))
            {
                next++;
            }

            if (next > uint.MaxValue)
            {
                throw new InvalidDataException(
                    "The output document has no free Word drawing identifier available for a new drawing."
                );
            }

            var id = (uint)next;
            drawing.Id = id;
            occupied.Add(id);
            next++;
        }
    }

    private static IEnumerable<DW.DocProperties> EnumerateDrawingProperties(WordprocessingDocument document)
    {
        var main = document.MainDocumentPart;

        if (main is null)
        {
            yield break;
        }

        var visited = new HashSet<OpenXmlPart>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<OpenXmlPart>();
        pending.Push(main);

        while (pending.Count > 0)
        {
            var part = pending.Pop();

            if (!visited.Add(part))
            {
                continue;
            }

            if (part.RootElement is { } root)
            {
                foreach (var drawing in root.Descendants<DW.DocProperties>().ToList())
                {
                    yield return drawing;
                }
            }

            foreach (var child in part.Parts.Select(pair => pair.OpenXmlPart))
            {
                pending.Push(child);
            }
        }
    }
}
