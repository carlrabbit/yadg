# Markdown authoring

This is the canonical source-authoring guide for YADG.

Markdown owns maintainable semantic content. `YADG.md` owns workspace configuration such as Markdown policy, values, diagram auto-detection, the DiagramForge and native graphics themes, and publication defaults. Prepared DOCX and PPTX templates own presentation and native structure.

For template construction, see [DOCX template authoring](DOCX-TEMPLATE-AUTHORING.md).

## Workspace and source files

A typical workspace contains:

```text
MyReport/
├── YADG.md
├── content.md
├── chapters/
│   └── architecture.md
├── images/
│   └── context.png
└── YadgTemplates/
    └── report.docx
```

YADG discovers Markdown source recursively while pruning dot directories and YADG-owned/generated directories. Linked child directories are not recursively followed.

Use:

```powershell
yadg check --list
```

to inspect discovered sources, templates, and referenceable semantic objects.

## Supported Markdown profile

YADG accepts a constrained, Markdig-based profile: CommonMark blocks and inlines, pipe and Pandoc-style grid tables, GFM strikethrough and task markers, plus explicit `{#id}` attributes on supported semantic objects. Supported authoring includes fenced and indented code, nested lists, and blockquotes. This is not full Pandoc, MyST, or GitHub-flavored Markdown compatibility; unsupported extensions are outside the contract.

| Authoring intent | Syntax | Word result |
|---|---|---|
| Link to a rendered semantic object | `[the model description](#liquidity-model)` | Clickable link; preserves exactly “the model description” |
| Generate a heading number | `Section [@architecture]` | Updateable Word `REF` field for the heading number |
| Generate a figure number | `Figure [@system-context]` | Updateable `REF` field; configured label-number mode uses its caption prototype |
| Generate a table number | `Table [@interfaces]` | Updateable `REF` field; configured label-number mode uses its caption prototype |
| Link to an external URL or file | `[reference](https://example.com)` | Normal hyperlink retaining its authored wording |

Ordinary Markdown links and generated references are different constructs. A fragment link never replaces its words with a title or number. `[@id]` emits only the configured generated reference; write any surrounding prose and label yourself.

Internal fragment links require one explicit stable ID and a target that renders exactly once in the selected DOCX. A target omitted by template placement, such as a heading whose template uses only `{{content:id}}`, is not a rendered heading target. Strict `check` reports broken, ambiguous, and non-rendered targets. Under YOLO, unresolved internal links keep their authored wording and are reported as unclickable degradations.

## Stable IDs

Stable IDs identify semantic objects across source files and templates.

Heading:

```markdown
# Architecture {#architecture}
```

Table:

```markdown
| Component | Purpose |
|---|---|
| YADG | Authors DOCX |
{#components}
```

Figure:

<!-- M0015-example: markdown-figure -->
````markdown
![System context](images/context.png){#system-context}
````

Explicit text diagram:

````markdown
```diagram {#system-flow caption="System flow"}
┌──────────┐
│ Gateway  │
└────┬─────┘
     ▼
┌──────────┐
│ Worker   │
└──────────┘
```
````

IDs are workspace-wide. Duplicate or ambiguous IDs are errors, including under YOLO.

## Sections and content

Given:

```markdown
# Architecture {#architecture}

Introductory text.

## Assumptions

Details.
```

A DOCX template can insert the selected heading plus body with:

```text
{{section:architecture}}
```

or only the body with:

```text
{{content:architecture}}
```

Source heading levels remain semantic hierarchy. YADG composes the effective Word heading level relative to the prepared template context.

## Paragraphs and inline content

YADG supports ordinary paragraph text and the documented inline subset, including emphasis and strong emphasis.

Semantic numeric references use:

```markdown
See Section [@architecture].
```

The reference emits only its configured Word result when the target has the required numbering/reference structure. With no `references` settings, it remains the legacy numeric-only output. Source text owns labels such as “Section”, “Figure”, or “Table” in that default mode.

### Generated reference display

Configure generated reference display once in the root `YADG.md` front matter:

```yaml
---
yadg:
  version: 1

references:
  headings: number
  figures: label-number
  tables: label-number
---
```

`headings` accepts only `number`. `figures` and `tables` accept `number` or `label-number`. Omitted settings mean `number`, preserving existing projects. Unknown keys and values fail validation. This setting changes only generated `[@id]` references; it does not affect `[authored words](#id)`.

In `label-number` mode, the actual DOCX caption prototype supplies the label, its spacing/punctuation, and the sequence field format. YADG creates a Word field targeting that prototype-derived label and `SEQ` number. If the selected template cannot supply a clear label and sequence target, strict validation reports a template capability error. YADG never translates or hardcodes caption labels or cached numerals.

## Lists

Ordered and unordered lists support mixed nesting through nine Word numbering levels.

<!-- M0015-example: markdown-unordered-list -->
````markdown
- First
- Second with **emphasis**
````

<!-- M0015-example: markdown-ordered-list -->
````markdown
1. First
2. Second
   - Nested unordered item
````

Task markers `[ ]`, `[x]`, and `[X]` in list items render as static checkbox glyphs. List items may contain one paragraph and nested lists; unrelated block content and multi-paragraph list items are not supported. Blockquotes support paragraphs, inline formatting, links, and nested blockquotes. Their paragraph style comes from the template's `blockquote` role (default selector `Quote`); nested levels retain the role and gain indentation.

List presentation is controlled by the DOCX template through styles, numbering, or prototypes.

## Thematic breaks

Markdown thematic breaks render as native horizontal rules in DOCX by default. PowerPoint does not provide the corresponding native text-flow border; thematic breaks remain errors in strict PPTX authoring and are omitted with a reported degradation in YOLO. Explicit `markdown.thematicBreak: error` or `ignore` continues to apply to either format. Omit the setting for format-specific defaults. A DOCX template may optionally bind `styles.thematicBreak` to a paragraph style with a visible bottom border; the default needs no template change.

## Tables

Pipe and grid tables do not require a stable ID. Add an attribute-only line immediately after the table when you need a reference target, a direct template placement, or a caption:

<!-- M0015-example: markdown-table -->
````markdown
| System | Protocol |
|---|---|
| Alpha | HTTPS |
| Beta | SFTP |
{#interfaces caption="Interfaces"}
````

A caption-only table uses `{caption="Product overview"}` on that line without an ID.

Templates may allow YADG to generate the table or may provide a prepared table-row prototype. The Markdown table remains the semantic data source in either case.

Ordinary DOCX tables, standalone local images and explicit diagram, diagramforge, graphic and svg fences do not require a stable ID. Add {#id} when you need an addressable reference target or direct template placement. An omitted ID is private to the current preparation and is not listed or selectable. Captions are independent of IDs; a table may use {caption="Product overview"} immediately after it, and a fence may use the same caption-only metadata. Image alt text retains its existing caption convention. PPTX diagram captions are accessibility text only. Layout/region selectors and other structural IDs still follow their existing rules.

## File-backed figures

A local image is a standalone block paragraph. Add `{#id}` only when you need a reference target or direct placement:

```markdown
![System context](images/system-context.png){#system-context}
```

An image without an ID is also valid:

```markdown
![System context](images/system-context.png)
```

Images must be standalone block paragraphs. An image mixed into running text, or a title in the image syntax (`![alt](path "title")`), is an error.

Supported source image formats are:

```text
PNG
JPEG/JPG
```

The image target is relative to the Markdown source file and must remain lexically inside the workspace. Remote URLs and data URIs are unsupported.

YADG has three built-in SVG producers: text-grid diagrams, DiagramForge and native graphics. You can also supply your own SVG as an identified lowercase `svg` fence or a local `.svg` image. The source is embedded as a vector picture, not editable Office shapes. You own its graphic content, complexity, visual quality and compatibility with the chosen Office consumer. YADG checks the existing passive embedding boundary (well-formed XML, no DTD, active content, external resources or `xml:base`) and requires positive finite intrinsic width and height in SVG user units or px and a valid `viewBox`. Local paths are source-relative, within the effective workspace root, without linked path components; SVG files use UTF-8. Invalid or missing SVG is fatal even in YOLO. Fenced bodies are literal, not value-substituted. PNG and JPEG support is unchanged.

An identified `svg` fence is a literal vector picture:

```svg {#authored-vector caption="User-authored vector example"}
<svg xmlns="http://www.w3.org/2000/svg" width="360" height="100" viewBox="0 0 360 100">
  <rect x="2" y="2" width="356" height="96" rx="8" fill="#F2F6FA" stroke="#607D98"/>
  <path d="M24 50h58m-10-10 10 10-10 10" fill="none" stroke="#244B70" stroke-width="3"/>
  <text x="100" y="57" font-family="sans-serif" font-size="18" fill="#244B70">Authored SVG</text>
</svg>
```

A local `.svg` file is referenced like another source-relative image, for example `![Vector figure](images/diagram.svg){#local-vector}`.

## Captions and references

Figure alt text is semantic caption text.

Tables and diagrams can carry captions according to their syntax. Numeric figure/table references require truthful template caption/numbering mechanics; YADG does not invent numbering when the template cannot provide it.

## Markdown policy

The workspace schema remains version 1.

Configure unsupported-construct behavior in `YADG.md`:

<!-- M0015-example: workspace-schema-v1 -->
```yaml
---
yadg:
  version: 1

markdown:
  thematicBreak: ignore
  codeInline: ignore
---
```

### Thematic breaks

Accepted values:

```text
error
ignore
```

Default is `style` for inline code. A matching template character style is required when styled inline code is present. Explicit `error` and `ignore` remain available.

Pipe tables are the preferred form for simple rectangular data. Pandoc-style grid tables support multiline cell paragraphs and horizontal/vertical cell spans. Cells may contain paragraphs and supported inline content; nested tables, lists, headings, images, and fenced code blocks are rejected with a diagnostic.

Fenced and indented code blocks are emitted literally with source indentation, blank lines, and line boundaries preserved. Every code line uses the template's `codeBlock` paragraph role (default selector `HTMLPreformatted`), rather than the placement marker's paragraph style. Blockquotes use the template's `blockquote` paragraph role (default selector `Quote`) for paragraphs and nested levels without synthetic labels. Templates can bind either role to another concrete paragraph style. `~~struck~~` uses Word strike formatting. Task markers `[ ]`, `[x]`, and `[X]` become static checkbox glyphs rather than interactive controls.

### Inline code

Accepted values:

```text
error
ignore
style
```

The workspace schema default is `style`.

`ignore` preserves code text as ordinary text. `style` requires a suitable template character-style role.

YADG also supports literal, nonrecursive source values in either output format:

```markdown
# Report {{value:period}}

Revenue for {{value:period}} was {{value:revenue}}.
```

Values come from the workspace `values` mapping or an explicitly supplied direct-authoring config. Missing values are errors in strict mode. YOLO retains a valid unresolved token visibly and records a degradation; malformed value tokens remain errors.

Ordinary fenced and indented code blocks are emitted as literal code. Explicit `diagramforge` and `graphic` fences and the supported text-diagram fence forms described below retain their diagram behavior. The retired `mermaid` fence is an error.

# Diagramming in Markdown

YADG provides three independent SVG producers.

## Choose a diagramming path

| Need | Text grid (`diagram`) | DiagramForge (`diagramforge`) | Native graphics (`graphic`) |
|---|---|---|---|
| Layout authority | Typed character geometry | Semantic source and computed layout | Authored composition and relationships |
| Best for | Compact hand-positioned boxes and arrows | Semantic diagrams, concepts and mockups | Data-rich figures, tables, cards and record links |
| Automatic detection | Optional for unlabeled or `text` fences | No | No |
| Configuration | `diagrams.autoDetect` | `diagrams.diagramforgeTheme` | `graphics.theme` |
| Output | Passive SVG | Passive SVG | Passive SVG |

All built-in producers run in process without an external diagram executable or network requirement. An identified figure uses ordinary DOCX figure placement and captions/references, or one prepared PPTX image region. Its contents are a single vector picture, not editable individual Office elements. Local PNG/JPEG and user SVG are separate inputs.

## Built-in text-grid diagrams

Use exact lowercase `diagram`, a stable ID, and optionally a plain caption:

<!-- M0015-example: explicit-text-diagram -->
````markdown
```diagram {#service-flow caption="Service flow"}
┌────────────┐
│ Outer      │
│ ┌──────┐   │
│ │Inner │   │
│ └───┴──┘   │
└─────┼──────┘
      │
      ▼
```
````

The source characters and whitespace define the grid. YADG does not arrange nodes or route edges.

Supported structural vocabulary includes at least:

```text
─ │ ┌ ┐ └ ┘ ├ ┤ ┬ ┴ ┼
→ ← ↑ ↓ ► ◄ ▲ ▼
```

and connected ASCII forms:

```text
- | + > < ^ v
```

Ordinary text remains text positioned on the grid.

### Standalone arrows

Unicode arrows can be useful even when not joined directly to another line cell. Explicit diagrams can therefore express vertical flows such as:

<!-- M0015-example: standalone-arrow-diagram -->
````markdown
```diagram {#pipeline}
Input
  ↓
Transform
  ↓
Output
```
````

A lone arrow by itself is not enough to qualify an auto-detected block.

### Nested boxes

Containment is visual rather than semantic:

<!-- M0015-example: nested-box-diagram -->
````markdown
```diagram {#nested}
┌────────────────┐
│ Outer          │
│  ┌──────────┐  │
│  │ Inner    │  │
│  └──────────┘  │
└────────────────┘
```
````

### Overlap and occlusion

A higher rectangle may visually cover part of a lower rectangle. YADG reconstructs hidden lower geometry only when one recognized covering rectangle explains the interruption unambiguously.

The hidden part may include a corner:

<!-- M0015-example: corner-occlusion-diagram -->
````markdown
```diagram {#overlap}
┌────────┐
│lower   │
│        │
│      ┌─┼───┐
└──────│     │
       │     │
       └─────┘
```
````

The visible grid remains the authoring authority. YADG does not invent hidden geometry through uncovered or ambiguous gaps.

Connectors may cross a box boundary; boxes are not clipping regions.

### Figure behavior

An explicit identified diagram is an ordinary semantic figure. It supports:

- natural Markdown placement;
- direct `{{figure:id}}` placement in a template;
- captions;
- bookmarks/numbering when the template provides truthful caption mechanics;
- `[@id]` references under the normal figure rules.

Generated SVG is passive and self-contained and is embedded in the authored DOCX. It is not written as workspace source/cache.

## Optional text-diagram auto-detection

In PPTX, built-in diagrams are accepted in a prepared `image` region as one SVG vector picture. See [Box diagrams](BOX-DIAGRAMS.md) for the presentation grammar and limitations.

Auto-detection is disabled by default.

Enable it in root `YADG.md` front matter:

<!-- M0015-example: autodetect-schema-v1 -->
```yaml
---
yadg:
  version: 1

diagrams:
  autoDetect: true
---
```

Only these fenced blocks are candidates:

- unlabeled fences;
- exact lowercase `text` fences.

Other language-tagged fences are never auto-detected.

Detection reuses the real diagram parser and requires strong renderable geometry such as a complete/reconstructable rectangle, connected arrow path, branching/joining component, or substantial multi-row box drawing.

YADG deliberately prefers false negatives over false positives. Examples such as:

<!-- M0015-example: autodetect-weak-negative -->
````markdown
```text
A -> B
```
````

ordinary key/value text, aligned prose, or isolated punctuation do not qualify merely because they contain diagram-like characters.

A weak candidate keeps the normal unsupported-fenced-block behavior.

### Anonymous detected diagrams

An unlabeled detected diagram has no public semantic ID. It renders naturally at its source location and has:

- no `{{figure:id}}` target;
- no `[@id]` reference;
- no caption/numbering/bookmark;
- no `check --list` reference entry.

A successfully detected exact `text` fence can become an identified figure when it carries normal attributes:

<!-- M0015-example: autodetect-identified-positive -->
````markdown
```text {#detected-flow caption="Detected flow"}
┌──────┐
│  A   │
└──┬───┘
   ▼
```
````

## DiagramForge diagrams

Use a `diagramforge` fence for semantic diagrams, conceptual diagrams and wireframes. DiagramForge is built into YADG; no external tool, configuration or network access is needed. The fence label is lower-case and the attributes are a stable figure ID and an optional caption:

````markdown
```diagramforge {#system-flow caption="System flow"}
flowchart LR
  A[Plan] --> B[Build]
  B --> C{Review}
  C -->|approve| D[Release]
```
````

The body is native DiagramForge input, so it can use DiagramForge's own syntax families. Each family is selected automatically from the body.

Conceptual pillars (two to five pillars):

````markdown
```diagramforge {#process-pillars caption="Process pillars"}
diagram: pillars
pillars:
  - title: Process
    segments:
      - Intake
      - Delivery [icon:builtin:database]
  - title: Review
    segments:
      - Check
```
````

Wireframe with a text input, an image placeholder, a checkbox and buttons:

````markdown
```diagramforge {#settings-dialog caption="Settings dialog"}
wireframe: Settings Dialog
::: HEADER :::
  # Preferences
--- END ---
[ text: Display name ]
[ IMG: Logo ]
[v] Theme {Light, Dark, System}
[ Save ](#save)
[ Cancel ]
```
````

Rules:

- The ID follows the normal stable-ID rules and is referenced as `[@system-flow]` where the template supports figure references.
- The body is not value-substituted; `{{value:...}}` in the body is passed to DiagramForge unchanged. Captions do accept workspace values.
- Front matter inside the body is native DiagramForge front matter. YADG does not read it as workspace configuration.
- In DOCX the diagram is an ordinary figure. In PPTX it occupies one identified image region; the caption becomes accessibility text and is not shown as a slide caption.
- A DiagramForge warning (for example, an unregistered icon pack) is reported as a warning and the diagram is still produced. An invalid body, unsupported syntax or unsafe generated output fails the build in both strict and YOLO mode, with the figure ID and source location. YADG never substitutes a placeholder for it.
- Flowcharts (`flowchart` and `graph`) take one edge per line. A chained line such as `A --> B --> C` is rejected with `YADG-DIAGRAMFORGE-003`, the figure ID and the source location, in strict and YOLO mode. Write `A --> B` and `B --> C` on separate lines. Edge-like text inside quoted labels, bracketed node labels and `|edge labels|` is not an edge.
- Theme: set `diagrams.diagramforgeTheme` in `YADG.md` to a native DiagramForge theme file, or use a native `theme:` line in the diagram's front matter. The native front matter wins. See [Configuration](CONFIGURATION.md#diagrams-and-the-diagramforge-theme).


### Supported diagram kinds

The shipped [diagram atlas](../../examples/showcase/workspace/chapters/10-diagram-atlas.md) contains a complete worked source example for each of the 22 DiagramForge kinds supported at the pinned YADG revision. These links open the corresponding source sections at the accepted integration revision. The atlas is also extracted by `yadg init --example`.

| Syntax family | Worked examples |
|---|---|
| Mermaid-compatible subset | [Flowchart](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L5-L17), [Mindmap](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L19-L30), [Venn](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L32-L48), [State](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L50-L59), [Block](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L61-L73), [Sequence](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L75-L90), [Timeline](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L92-L102), [Architecture](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L104-L120), [XY chart](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L122-L132), [Class](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L134-L143) |
| Conceptual DSL | [Chevrons](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L145-L156), [Cycle](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L158-L169), [Funnel](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L171-L181), [Matrix](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L183-L195), [Pillars](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L197-L216), [Pyramid](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L218-L228), [Radial](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L230-L242), [Snake](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L244-L255), [Tablist](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L257-L280), [Target](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L282-L293), [Tree](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L295-L306) |
| Wireframe DSL | [Wireframe](https://github.com/carlrabbit/yadg/blob/14f41bd8705caf8582e20811e281e80b455c574d/examples/showcase/workspace/chapters/10-diagram-atlas.md#L308-L325) |

For detailed syntax and theme properties, use the [pinned DiagramForge README](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/README.md). The atlas demonstrates the integration's supported kinds, not every possible syntax feature. Library-only registration, standalone CLI options and external icon packs are not automatically YADG features. The two other built-in producers use their own independent syntax and settings.

### Migrating from Mermaid

The `mermaid` fence and the `producers` configuration root were removed. Both are errors in strict and YOLO mode with migration diagnostics (`YADG-MIGRATE-MERMAID-001` and `YADG-MIGRATE-PRODUCERS-001`). YADG does not translate Mermaid automatically:

1. Replace a compatible fence label `mermaid {#id caption="..."}` with `diagramforge {#id caption="..."}`, keeping the ID and caption.
2. Remove the `producers` root from `YADG.md`.
3. Run `yadg check` and adapt any unsupported native Mermaid syntax manually. Do not migrate chained edges as they are: write `A --> B --> C` as `A --> B` and `B --> C` on separate lines. DiagramForge rejects chains explicitly; there is no automatic translation.

DiagramForge implements a subset of Mermaid syntax. Unsupported syntax is reported as an error rather than approximated. For the native grammar and theme options, see the [DiagramForge README at the current YADG pin](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/README.md). The pin is recorded in [the dependency pin](../../eng/diagramforge-pin.json); do not assume the newest upstream syntax is supported by an older installed tool. CLI-only or external icon features in native docs do not imply YADG support.

At the current pin, long wireframe placeholder labels may not wrap, wide layouts may need shorter labels/fewer columns, and button/header text can disappear if the native theme's text color matches the background. Adjust the native source or theme; these are renderer layout limitations, not Office placement controls. Layout and text metrics are not promised to be identical across operating systems, fonts or Office versions. Inspect representative generated diagrams at their intended size.

## Native graphics

Use an explicit top-level `graphic {#id caption="Caption"}` fence. The literal body begins with `version: 1` and one composition root. The [native graphics reference](NATIVE-GRAPHICS.md) defines all ten directives, layout, Markdown subset, styling, tables, icons, shapes, bars, anchors and connections, with complete previewable examples. Its independent `graphics.theme` setting selects light/dark or custom JSON. No workspace value substitution or outer Markdown policy applies inside the body; normal caption substitution applies outside it. Inner headings and tables do not become document semantic objects.

Recoverable layout/presentation warnings occur even in strict mode. Invalid grammar, ambiguous references or unsafe SVG remain fatal in strict and YOLO. Do not treat explicit failed graphics as missing local images.

## Strict and YOLO for source authors

Strict mode is the production-correctness contract.

```powershell
yadg check
yadg build
```

YOLO is explicit:

```powershell
yadg check --yolo
yadg build --yolo
```

YOLO may preserve unsupported/recoverable content visibly where the resilience specification permits it, but it does not invent semantic identity or silently guess ambiguous text-diagram geometry.

Malformed explicit diagram syntax or ambiguous explicit geometry remains an error unless an existing generic resilience rule explicitly applies.

## Related guides

- [Getting started](GETTING-STARTED.md)
- [DOCX template authoring](DOCX-TEMPLATE-AUTHORING.md)
- [Troubleshooting](TROUBLESHOOTING.md)
