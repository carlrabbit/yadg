YADG 2.0 declares named decks under `presentation.artifacts` in schema-v2 JSON. Presentation commands operate independently from document authoring. See [Migrating to YADG 2.0](MIGRATING-TO-2.0.md).

# PowerPoint presentations

YADG can create editable PowerPoint decks from Markdown and a prepared `.pptx` template. The template owns slide geometry, styling, static artwork and formatting examples. Markdown owns slide order, titles and content.

## Configure named decks

For a new presentation-only workspace, use `yadg init --format presentation` or follow [the starter walkthrough](GETTING-STARTED.md#presentation-only-and-mixed-workspaces). Only explicitly declared sources are read in either domain.

Add a `presentation.artifacts` array to the JSON front matter in `YADG.md`. Each entry has a unique `id`, a PPTX `template`, an ordered non-empty list of Markdown `sources`, and a unique `.pptx` output basename.

```json
---
{
  "version": 2,
  "presentation": { "artifacts": [
    { "id": "overview", "template": "YadgTemplates/corporate.pptx", "sources": ["slides/overview.md", "slides/results.md"], "output": "overview.pptx" },
    { "id": "technical", "template": "YadgTemplates/corporate.pptx", "sources": ["slides/technical.md"], "output": "technical.pptx" }
  ] }
}
---
```

Sources and templates may be shared between named decks. `yadg presentation check --all` validates every configured deck; `yadg presentation build --all` builds every deck and replaces the complete `YadgPresentations/*.pptx` result set after all decks succeed. `yadg presentation publish` publishes declared PPTX artifacts. Root `check`, `build`, and `publish` run document operations first and presentation operations second.

## Author slides

Each level-1 heading starts a slide. Its heading text becomes the title. The optional heading ID selects one of the sixteen standard layouts; without one, YADG uses `content`.

```markdown
# Architecture {#text-image}

## Explanation {#text}

### Backend
- Markdig
- Open XML

## Diagram {#image}

![System overview](images/overview.png)
```

Level-2 headings select regions. Their text is only an authoring label and is not shown on the slide. Level-3 and deeper headings are content headings. One-region layouts may use body content directly; multi-region layouts require explicit region headings. Layout and region IDs may repeat across slides.

| Layout | Regions |
|---|---|
| `title`, `content` | `content:text` |
| `section` | none |
| `two-columns` | `left:text`, `right:text` |
| `three-columns` | `left:text`, `center:text`, `right:text` |
| `two-rows` | `top:text`, `bottom:text` |
| `three-rows` | `top:text`, `middle:text`, `bottom:text` |
| `grid-2x2` | `top-left:text`, `top-right:text`, `bottom-left:text`, `bottom-right:text` |
| `image` | `image:image` |
| `text-image`, `image-text`, `image-above-text`, `text-above-image` | `text:text`, `image:image` |
| `table` | `table:table` |
| `text-table` | `text:text`, `table:table` |
| `table-text` | `table:table`, `text:text` |

Text regions support paragraphs, composed bold/italic/strikethrough, inline code, supported external hyperlinks, content headings and nested lists. Image regions accept one local PNG/JPEG or SVG Markdown image, one identified `diagramforge` fence, one qualifying built-in text-grid diagram, or one identified `graphic` fence. Built-in SVG producers and user SVG create a single vector picture contained within the template region; component shapes are not generated. See [Box diagrams](BOX-DIAGRAMS.md), [DiagramForge](MARKDOWN-AUTHORING.md#diagramforge-diagrams) and [Native graphics](NATIVE-GRAPHICS.md). Table regions accept one pipe table with a header and at least one body row; its column count must match the prepared native table. Source values are substituted literally in titles, text, lists and table cells.

## Explicit template repair

Repair is an explicit, non-destructive operation that adds selected missing native template resources. It writes a new file, never overwrites the input or an existing destination, and does not repair arbitrary corrupt Office packages or redesign existing formatting. Inspect a dry run first, then use the repaired copy as the template after reviewing it. DOCX repairs cover supported style roles and independent native ordered/unordered numbering. PPTX repairs cover selected supported layouts, regions and formatting samples; existing valid resources are preserved. A missing layout can be constructed with `--layout` alone or with `--component prototype`. `--columns` (1–8) is for construction of a table-bearing layout. Strict authoring still checks the resources actually needed by the content.

```powershell
yadg template repair overview.pptx --layout image-text --dry-run
yadg template repair overview.pptx --layout image-text --output overview.repaired.pptx
```

Do not combine `--output` and `--dry-run`. Existing valid no-op copy remains unchanged. Repair can fail on ambiguity or insufficient geometry rather than overwrite existing material.

## Prepare the template

Create editable prototype slides in PowerPoint or LibreOffice Impress. Each prototype uses one dedicated `{{slide:<layout-id>}}` marker. A title-bearing prototype uses `{{title}}`; each content region uses its plain marker such as `{{left}}`, `{{image}}` or `{{table}}`. Text shapes provide formatting examples for the roles used in Markdown. Image markers are in bounded text shapes. Table markers are the only text in the top-left cell of a native table with a header and body example row.

YADG clones only selected prototypes in Markdown order, removes control markers, preserves other static elements and emits editable text, pictures and tables. Templates need prototypes only for layouts that the source uses. When source content uses inline code with `markdown.codeInline: style`, add a uniquely marked `{{codeInline}}` run to the relevant title/text/table-cell formatting example. Existing templates without inline code do not need this sample.

## Standalone commands

For a one-off deck, use direct commands. They do not read or require `YADG.md`, run DOCX authoring, finalize documents or publish. DiagramForge renders in process using native defaults unless explicit `--config` supplies a theme (native source overrides still apply). Native graphics uses its independent light default unless `graphics.theme` is explicitly selected.

```powershell
yadg presentation check --template ./templates/corporate.pptx --source ./slides/part1.md --source ./slides/part2.md
yadg presentation build --template ./templates/corporate.pptx --source ./slides/part1.md --source ./slides/part2.md --output ./out/deck.pptx
```

Pass one template and one or more ordered sources. `check` does not accept `--output`; `build` requires one. Direct build writes only the named file and preserves an existing output if validation or generation fails.

An optional explicit `--config authoring.json` supplies version 2 JSON settings, values, diagram auto-detection, the DiagramForge theme and native graphics theme. Direct commands do not read an ambient `YADG.md`. See [Configuration](CONFIGURATION.md) for the allowed roots and path behavior. `--yolo` enables only the documented invocation-local recoveries.

For a configured workspace, select one declared deck without checking unrelated deck inputs:

```powershell
yadg presentation check --id overview
yadg presentation build --id overview --yolo
```

Selected build replaces only that deck's output file. Ordinary workspace `yadg build` still replaces the complete configured presentation output set.

A DiagramForge diagram can replace the single image in an `image` region:

````markdown
## Diagram {#image}

```diagramforge {#architecture-flow caption="Architecture flow"}
flowchart LR
  A[Source] --> B[Deck]
```
````

The DiagramForge ID must be unique within the deck. Its optional caption is accessibility metadata and is not rendered as a slide caption; without one, the picture uses the diagram's text labels or the figure ID when no labels are available. The diagram is rendered in process and embedded as a native vector picture contained in the region, with its aspect ratio preserved. An invalid body, unsupported syntax or unsafe generated output fails check and build in both strict and YOLO mode; no placeholder is substituted for a failed DiagramForge diagram.

## Diagnostics and limitations

`check` reports missing/unknown layouts or regions, malformed/duplicate markers, incompatible region content, missing assets, and unrepresentable tables with source/slide/region context where available. Fix the Markdown or prototype and rerun the command.

YADG does not measure rendered text, image or table overflow after generation. Existing AutoFit settings are preserved, but YADG does not assert visual fit or automatically shrink content. Open the generated deck in Impress or PowerPoint and review its layout.

## Native graphics in image regions

The same image-region contract accepts a single identified `graphic` fence. Use the actual prepared prototype's region selector; the [complete native graphics slide example](NATIVE-GRAPHICS.md#7-word-and-powerpoint-placement) uses the shipped image prototype. A deck-scoped outer figure ID is required, and the optional caption supplies accessibility metadata (not visible slide text). The body uses graphics-scoped Markdown and explicit composition; an inner table remains part of the picture, unlike a slide's native table region. The same body and theme can be previewed independently with `yadg graphics preview`. Review the fitted illustration at slide size. Structural errors remain fatal; recoverable presentation warnings do not require YOLO.
