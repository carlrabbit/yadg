# Limitations and practical choices {#limitations}

YADG supports a deliberate Markdown subset and uses native template resources. It is not a universal Markdown converter, a graphical template editor or an automatic layout designer. For example, a PPTX prototype's existing text-frame geometry is preserved; YADG does not calculate visual overflow or choose a smaller font automatically.

The following grid table uses multiline cell content in a generated Word table. It illustrates a document-specific authoring structure rather than a presentation region.

+-----------+----------------------+
| Boundary  | Practical choice     |
+===========+======================+
| Layout    | Use native styles.   |
|           | Inspect the output.  |
+-----------+----------------------+
| Diagrams  | Keep labels concise. |
|           | Choose adequate size.|
+-----------+----------------------+
{#boundary-grid}

The supported Word and PowerPoint contracts differ. Do not attempt to put a literal fenced code block, a blockquote or a grid table inside a slide text region.

## Validation and recovery

Strict check is the default. YOLO is an explicit option for an operation when the documented recovery is appropriate. A missing value may remain visible, and a missing presentation resource may use a documented fallback. Duplicate stable IDs, invalid configuration and unsupported explicit DiagramForge syntax or invalid native graphics structure remain fatal. Recoverable graphics presentation issues remain visible as warnings in strict mode.

A diagram can parse successfully and still be difficult to read. A title can be valid Markdown and still be too long for a slide. Native rendering and review remain necessary.

The change from ~~external diagram production~~ to embedded DiagramForge removed an external diagram process, not the need to inspect actual SVG output. Text-grid, DiagramForge and native graphics figures are native vector pictures in the generated artifacts. YADG has three built-in SVG producers: text-grid diagrams, DiagramForge and native graphics. You can also supply your own SVG as an identified lowercase `svg` fence or a local `.svg` image. The source is embedded as a vector picture, not editable Office shapes. You own its graphic content, complexity, visual quality and compatibility with the chosen Office consumer. YADG checks the existing passive embedding boundary (well-formed XML, no DTD, active content, external resources or `xml:base`) and requires positive finite intrinsic width and height in SVG user units or px and a valid `viewBox`. Local paths are source-relative, within the effective workspace root, without linked path components; SVG files use UTF-8. Invalid or missing SVG is fatal even in YOLO. Fenced bodies are literal, not value-substituted. PNG and JPEG support is unchanged.

The full Windows product build and real desktop Office automation have their documented environment requirements. No Office application is required merely to initialize the embedded example or author its OpenXML outputs. Finalization, however, requires an available supported renderer.

Use the maintained [authoring documentation](https://github.com/carlrabbit/yadg/blob/main/docs/user/AUTHORING.md) for precise current contracts. This publication deliberately does not include malformed source as active workspace content.
