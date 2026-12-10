# Getting started

YADG turns source-controlled Markdown into authored DOCX documents and editable PPTX presentations while keeping presentation in prepared Office templates.

The ownership model is:

```text
Markdown        -> maintainable semantic content
YADG.md         -> workspace values/policies/diagram theme/publication config
DOCX template   -> layout, styles, numbering, fields, Word-native structure
PPTX template   -> slide layouts, regions, formatting examples and static artwork
YADG            -> authoring, validation, DOCX finalization orchestration
```

## Requirements

After YADG 1.2.0 is available from your NuGet source, install it as a .NET tool:

```powershell
dotnet tool install --global Yadg --version 1.2.0
yadg --version
```

The authoritative full-product target is Windows x64.

Microsoft Word rendering requires activated desktop Word in an interactive logged-on Windows session. LibreOffice rendering requires Writer. All three built-in SVG producers need no external diagram tool; user SVG is a separate input path.

## 1. Create a workspace

```powershell
mkdir MyReport
cd MyReport
yadg init
```

The command creates:

```text
YADG.md
content.md
YadgTemplates/
```

`YADG.md` contains schema-v1 front matter with commented optional settings and guidance after the closing delimiter. Only `yadg.version: 1` is active. `content.md` contains a starter section `# Introduction {#introduction}`. `YadgTemplates/` is empty. No template or generated output is synthesized. If any of these paths exists, `init` fails before changing any of them. Use `yadg init --workspace <path>` to select a different root.

To start from a complete worked example instead of the minimal starter, run `yadg init --example --workspace <path>` in a target that contains none of the owned paths. It creates the example chapters, slides, images, themes and the `YadgTemplates/report.docx` and `overview.pptx` templates, and it passes `yadg check`. Building it needs no Office installation; rendering it needs Word or LibreOffice, as in the steps below.

Choose the DOCX walkthrough below, or [start a presentation-only or mixed workspace](#presentation-only-and-mixed-workspaces).

## 2. Add a prepared DOCX

Create or copy a Word document into:

```text
YadgTemplates/report.docx
```

Put this visible text where the starter introduction body should appear:

```text
{{content:introduction}}
```

YADG uses visible text tags; you do not need Word content controls.

## 3. Author Markdown

A useful `content.md` might be:

```markdown
# Introduction {#introduction}

This document describes the system.

## Architecture {#architecture}

The workflow is:

1. Author Markdown.
2. Build DOCX.
3. Finalize through Word or LibreOffice.

```

Stable IDs use:

```text
{#id}
```

If your prepared template provides the relevant numbered heading or caption, semantic numeric references use:

```text
[@id]
```

`{{section:id}}` in a template inserts the selected heading and body. `{{content:id}}` inserts only the body.

## 4. Check the workspace

```powershell
yadg check --list
```

`check` validates without producing normal generated documents.

`--list` also shows discovered Markdown sources, DOCX templates, referenceable semantic objects and configured presentation decks.

Fix strict errors before production output.

## 5. Inspect the template

When you need to know what Word actually stored:

```powershell
yadg inspect styles
```

When you need to know what YADG will use:

```powershell
yadg inspect template
```

The latter explains presentation roles, prototypes, style/resource resolution, searchable Word locations, and possible YOLO fallbacks.

## 6. Build

```powershell
yadg build
```

Authored intermediate DOCX files are written to:

```text
YadgPreWords/
```

This is a YADG-generated result set.

## 7. Render/finalize

With Microsoft Word:

```powershell
yadg render --renderer word
```

With LibreOffice:

```powershell
yadg render --renderer libreoffice
```

LibreOffice is the default renderer.

Finalized DOCX files go to:

```text
YadgWords/
```

LibreOffice also produces:

```text
YadgPdfs/
```

Successful rendering replaces the complete current generated result set. Do not store unrelated persistent files in these directories.

## 8. Publish

Publish finalized DOCX to a filesystem directory:

```powershell
yadg publish --publish-path ./Published
```

Or configure:

```yaml
publish:
  path: ./Published
```

and run:

```powershell
yadg publish
```

Publishing does not build/render and does not reload authoring content or render diagrams. It copies current top-level finalized `YadgWords/*.docx`.

## Presentation-only and mixed workspaces

After `yadg init`, a PPTX-only workspace can use the existing starter `content.md` as its declared slide source (replace its contents), or delete it and create `slides/overview.md`. The latter layout is shown here. **Do not leave unused Markdown files outside declared decks**: workspace discovery treats them as DOCX sources and will require a DOCX template.

Prepare `YadgTemplates/overview.pptx` with a `content` prototype: dedicated `{{slide:content}}` marker, `{{title}}` shape, and a `{{content}}` text region with an ordinary paragraph formatting example. See [PowerPoint presentations](PRESENTATIONS.md#prepare-the-template).

Create `slides/overview.md`:

```markdown
# Overview {#content}

This is our first slide.
```

Add the named deck to the existing front matter in `YADG.md` (do not duplicate the root):

```yaml
---
yadg:
  version: 1
presentations:
  - id: overview
    template: YadgTemplates/overview.pptx
    sources:
      - slides/overview.md
    output: overview.pptx
---
```

Then run:

```powershell
yadg check --list
yadg build
```

The deck is written to `YadgPresentations/overview.pptx`. Open it in PowerPoint or Impress to inspect layout. No render or publish step is required for PPTX.

For a mixed workspace, keep `content.md` and add a prepared top-level DOCX template alongside the PPTX template. Both are built by `yadg build`; declared deck sources are excluded from DOCX discovery. Use `yadg presentation build --id overview` to replace only one named deck.

## Workspace layout and ownership

Example mixed workspace after authoring and finalization:

```text
MyWorkspace/
  YADG.md
  content.md
  slides/overview.md
  themes/brand.json
  images/context.png
  YadgTemplates/report.docx
  YadgTemplates/overview.pptx
  YadgPreWords/report.docx
  YadgPresentations/overview.pptx
  YadgWords/report.docx
  YadgPdfs/report.pdf
  Published/report.docx
```

Only the marker, starter content and empty template directory come from `init`. The source, image and theme subdirectories are optional conventions. Build owns `YadgPreWords/` and `YadgPresentations/`; render owns `YadgWords/` and (for LibreOffice) `YadgPdfs/`. These are independently committed result sets: a DOCX set may have been committed before a PPTX failure. Publication copies finalized DOCX to an explicitly configured or selected destination, not a reserved folder. Keep unrelated files out of generated sets. Recursive Markdown discovery excludes template/generated directories and dot directories; put explanatory workspace notes in `YADG.md`, not an unassigned README.md.

## Add values

In `YADG.md`:

```yaml
---
yadg:
  version: 1
values:
  document-version: "1.2"
---
```

Use:

```text
{{value:document-version}}
```

in supported visible DOCX template text, for example:

```text
Document version: {{value:document-version}}
```

The same token is supported in eligible Markdown source text in DOCX and PPTX, including graphics captions. Values are literal, nonrecursive substitutions; they do not generate Markdown structure or rewrite fenced diagram source. See [Markdown authoring](MARKDOWN-AUTHORING.md) for the supported positions and [Configuration](CONFIGURATION.md) for explicit direct configuration.

## Add a figure

```markdown
![System context](images/system-context.png){#system-context}
```

Figures currently support PNG and JPEG/JPG.

The path is relative to the Markdown source and must remain lexically inside the workspace.

## Add a table

```markdown
| Component | Purpose |
|---|---|
| YADG | Authors DOCX |
| Word | Finalizes fields |
{#component-table}
```

Tables need a stable ID only when you reference or place them directly; add `{caption="..."}` on the line after a table for a caption.

## Add a DiagramForge diagram

DiagramForge is built into YADG and needs no configuration. Use a `diagramforge` fence with a stable ID and an optional caption. The body is native DiagramForge source:

````markdown
```diagramforge {#system-flow caption="System flow"}
flowchart LR
  Markdown[Markdown] --> YADG[YADG]
  YADG --> DOCX[DOCX]
```
````

YADG renders the diagram in process, validates the generated SVG and embeds it as a vector figure. Nothing is executed as an external command.

## Three diagramming paths

Use a built-in text-grid diagram when the source characters should set each element's position:

````markdown
```diagram {#request-flow}
┌────────┐
│ Client │
└───┬────┘
    ▼
┌────────┐
│ YADG   │
└────────┘
```
````

Use `diagramforge` when DiagramForge's semantic, conceptual or wireframe syntax and automatic layout fit better. Use `graphic` when cards, data tables, quantitative bars, icons and explicit connections should form one measured composition. The [native graphics guide](NATIVE-GRAPHICS.md) provides complete copyable examples and a preview command that needs no Office application. Built-in and user-supplied SVG figures use the ordinary DOCX figure placement; in PPTX each occupies one existing image region as an SVG picture. The complete `init --example` workspace contains the 22 DiagramForge kinds and the native graphics atlas and companion slide. See [Box diagrams](BOX-DIAGRAMS.md).

See [Markdown authoring](MARKDOWN-AUTHORING.md#diagramforge-diagrams) for examples of each family, the pinned native syntax reference and theme configuration. Retired `mermaid` fences and the `producers` root are errors; see the migration steps there.

## Strict versus YOLO

Normal commands are strict:

```powershell
yadg check
yadg build
yadg render --renderer word
```

Strict answers whether the requested operation is production-correct.

During authoring you can explicitly request best effort:

```powershell
yadg check --yolo
yadg build --yolo
yadg render --renderer word --yolo
```

YOLO never hides a recovery. It prints a `degradation` showing the problem and selected fallback.

Examples of defined best-effort behavior include:

- choose a compatible template presentation resource;
- use built-in real Word list numbering;
- preserve inline code as plain text;
- preserve an unresolved value/reference visibly;
- insert an obvious placeholder for a missing figure (a fatal explicit DiagramForge or native graphics failure is never replaced by a placeholder);
- substitute the alternate renderer.

If Word is unavailable and LibreOffice succeeds, `render --renderer word --yolo` may complete through LibreOffice and reports that actual renderer.

YOLO still refuses semantic ambiguity, malformed required configuration, lexical asset escape, corrupt DOCX handling, no useful output, or both renderers failing.

Use strict mode for production/CI gates.

## Next

- [Native graphics](NATIVE-GRAPHICS.md) — layout, tables, icons, explicit relationships, themes and preview.

- [Markdown authoring](MARKDOWN-AUTHORING.md) — source grammar, IDs, values, figures, and diagrams
- [DOCX template authoring](DOCX-TEMPLATE-AUTHORING.md) — placements, styles, prototypes, and presentation
- [PowerPoint presentations](PRESENTATIONS.md) — deck configuration, slide syntax and prepared templates
- [Configuration](CONFIGURATION.md) — workspace schema and direct authoring
- [Command-line behavior](COMMAND-LINE.md) — process contract and diagnostics
- [Troubleshooting](TROUBLESHOOTING.md) — diagnostics and YOLO recovery
