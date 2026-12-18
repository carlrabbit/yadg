# YADG

YADG is a template-first document authoring tool. Maintain semantic content in Markdown, configure workspace values and diagram themes in `YADG.md`, and keep layout and native structure in prepared DOCX and PPTX templates.

YADG 2.0 authors independent named DOCX and PPTX artifacts from explicit Markdown source lists. Documents can be finalized through Microsoft Word or LibreOffice; publication copies only declared finalized artifacts.

YADG also creates editable PowerPoint presentations from Markdown and prepared slide prototypes. See [PowerPoint presentations](https://github.com/carlrabbit/yadg/blob/main/docs/user/PRESENTATIONS.md) for named deck configuration, the sixteen layouts, template markers, and standalone commands.

## Install

YADG 1.4.0 is a published, framework-dependent .NET 10 tool. Install it from NuGet.org with:

```powershell
dotnet tool install --global Yadg --version 1.4.0
yadg --version
```

The package bundles the embedded DiagramForge renderer, so no separate DiagramForge package, executable or feed is required. To build from source, clone with `git clone --recurse-submodules` or run `git submodule update --init --recursive`; see [DiagramForge submodule workflow](https://github.com/carlrabbit/yadg/blob/main/docs/engineering/DIAGRAMFORGE-WORKFLOW.md).

The authoritative full-product validation target is Windows x64. Word rendering requires activated desktop Word in an interactive logged-on session. LibreOffice rendering requires Writer. The package targets `net10.0`; this does not promise every renderer on every .NET platform.

## Start a workspace

```powershell
mkdir MyReport
cd MyReport
yadg init
```

`init` creates a documented `YADG.md`, starter `content.md` and an empty `YadgTemplates/`. For DOCX, add a prepared Word template at `YadgTemplates/report.docx` with the visible tag `{{content:introduction}}`, then author Markdown in `content.md`. For PPTX-only or mixed workspaces, follow [the presentation startup walkthrough](https://github.com/carlrabbit/yadg/blob/main/docs/user/GETTING-STARTED.md#presentation-only-and-mixed-workspaces). YADG uses visible text tags rather than Word content controls.

Choose `yadg init --format document|presentation|all` for a starter, or run `yadg init --example --format all --workspace <path>` for the complete worked example. `--example --format document` and `--example --format presentation` extract independently usable subsets. It extracts an offline example publication and briefing (DOCX and PPTX templates, 11 chapters, 20 slides, 22 DiagramForge atlas kinds, a native graphics atlas illustration and companion slide, and themes) that passes `yadg check` and builds with `yadg build`. Finalizing it still needs Word or LibreOffice. See [the example assets](https://github.com/carlrabbit/yadg/blob/main/examples/showcase/README.md) for provenance and maintenance.

```powershell
yadg document check --workspace .
yadg document build --workspace . --all
yadg document render --renderer word --workspace .
yadg document publish --workspace . --publish-path ./Published
yadg presentation check --all --workspace .
yadg presentation build --all --workspace .
```

LibreOffice is the default document renderer and can be selected explicitly with `yadg document render --renderer libreoffice`. LibreOffice also produces PDF output. Domain publication copies already finalized declared artifacts; it does not build, render, parse Markdown, or render diagrams.

Build, render and publish act on declared artifacts. Selected operations preserve siblings; all operations replace their domain-owned result set after success. Document and presentation outputs commit independently. Keep unrelated files elsewhere.

## Choose a diagramming path

Built-in text diagrams preserve source-grid geometry and generate internal SVG without an external tool. In PowerPoint, place one identified diagram in a template-owned image region; YADG embeds it as a vector picture:

````markdown
```diagram {#service-flow}
┌──────────┐
│ Service  │
│ ┌──────┐ │
│ │Worker│ │
│ └──────┘ │
└──────────┘
```
````

DiagramForge diagrams (`diagramforge` fences) are built into YADG: they render in process from native DiagramForge syntax and are embedded as validated SVG vector figures; no external tool is needed. In DOCX identified text-grid and DiagramForge diagrams use ordinary figure placement; in PPTX they occupy an existing image region as SVG pictures. The retired Mermaid fence and `producers` root are errors with migration guidance. See [Box diagrams](https://github.com/carlrabbit/yadg/blob/main/docs/user/BOX-DIAGRAMS.md) and [Configuration](https://github.com/carlrabbit/yadg/blob/main/docs/user/CONFIGURATION.md).

Data-bearing compositions can use the built-in declarative `graphic` fence for native SVG preview and DOCX/PPTX figures. It uses Markdown text, cards, tables, icons, shapes, bars and explicit relationships; it is separate from DiagramForge. See [Native graphics](https://github.com/carlrabbit/yadg/blob/main/docs/user/NATIVE-GRAPHICS.md) for the complete v1 authoring syntax, preview command and limits. Built-in and user-supplied SVG figures use the same ordinary figure/image placement; the illustration itself remains a picture.

## Strict and YOLO

Strict mode is the default and checks whether the requested operation is production-correct. `check`, `build`, and `render` also accept invocation-local `--yolo` for truthful best-effort output:

```powershell
yadg check --yolo
yadg build --yolo
yadg render --renderer word --yolo
```

YOLO reports each recovery as a visible degradation and still fails when it cannot produce a useful artifact without guessing semantic meaning.

## Guides

- [Getting started](https://github.com/carlrabbit/yadg/blob/main/docs/user/GETTING-STARTED.md) — guided workspace tutorial.
- [Markdown authoring](https://github.com/carlrabbit/yadg/blob/main/docs/user/MARKDOWN-AUTHORING.md) — source grammar, figures, all three SVG producers, IDs, and references.
- [Native graphics](https://github.com/carlrabbit/yadg/blob/main/docs/user/NATIVE-GRAPHICS.md) — directive and attribute reference, tables, icons, shapes, bars, connections, custom themes and preview.
- [Box diagrams](https://github.com/carlrabbit/yadg/blob/main/docs/user/BOX-DIAGRAMS.md) — Unicode and ASCII examples, validation rules, and DOCX/PPTX placement.
- [PowerPoint presentations](https://github.com/carlrabbit/yadg/blob/main/docs/user/PRESENTATIONS.md) — named decks, slide source, templates and direct commands.
- [Configuration](https://github.com/carlrabbit/yadg/blob/main/docs/user/CONFIGURATION.md) — schema-v2 JSON workspace/direct configuration and manual migration guide.
- [Migrating to YADG 2.0](https://github.com/carlrabbit/yadg/blob/main/docs/user/MIGRATING-TO-2.0.md) — breaking CLI, workspace and DOCX metadata changes.
- [Command-line behavior](https://github.com/carlrabbit/yadg/blob/main/docs/user/COMMAND-LINE.md) — help and version, stdout and stderr, exit codes, configuration selection, and Ctrl+C cancellation.
- [DOCX template authoring](https://github.com/carlrabbit/yadg/blob/main/docs/user/DOCX-TEMPLATE-AUTHORING.md) — visible tags, front matter, styles, prototypes, and template presentation.
- [Troubleshooting](https://github.com/carlrabbit/yadg/blob/main/docs/user/TROUBLESHOOTING.md) — diagnostics, diagram and graphics failures, renderers, and YOLO behavior.

YADG has three built-in SVG producers: text-grid diagrams, DiagramForge and native graphics. You can also supply your own SVG as an identified lowercase `svg` fence or a local `.svg` image. The source is embedded as a vector picture, not editable Office shapes. You own its graphic content, complexity, visual quality and compatibility with the chosen Office consumer. YADG checks the existing passive embedding boundary (well-formed XML, no DTD, active content, external resources or `xml:base`) and requires positive finite intrinsic width and height in SVG user units or px and a valid `viewBox`. Local paths are source-relative, within the effective workspace root, without linked path components; SVG files use UTF-8. Invalid or missing SVG is fatal even in YOLO. Fenced bodies are literal, not value-substituted. PNG and JPEG support is unchanged.

Repair is an explicit, non-destructive operation that adds selected missing native template resources. It writes a new file, never overwrites the input or an existing destination, and does not repair arbitrary corrupt Office packages or redesign existing formatting. Inspect a dry run first, then use the repaired copy as the template after reviewing it. DOCX repairs cover supported style roles and independent native ordered/unordered numbering. PPTX repairs cover selected supported layouts, regions and formatting samples; existing valid resources are preserved. A missing layout can be constructed with `--layout` alone or with `--component prototype`. `--columns` (1–8) is for construction of a table-bearing layout. Strict authoring still checks the resources actually needed by the content.

```powershell
yadg template repair report.docx --component unordered --dry-run
yadg template repair report.docx --component unordered --output report.repaired.docx
yadg template repair overview.pptx --layout image-text --dry-run
yadg template repair overview.pptx --layout image-text --output overview.repaired.pptx
```

Do not combine `--output` and `--dry-run`. Existing valid no-op copy remains unchanged. Repair can fail on ambiguity or insufficient geometry rather than overwrite existing material.

The historical [AUTHORING.md](https://github.com/carlrabbit/yadg/blob/main/docs/user/AUTHORING.md) and [TEMPLATES.md](https://github.com/carlrabbit/yadg/blob/main/docs/user/TEMPLATES.md) paths remain as maintained links to the canonical guides.

YADG is licensed under MIT. Microsoft Word, LibreOffice, .NET dependencies, and other third-party software remain subject to their own licenses and terms. The package bundles DiagramForge (MIT), pinned Heroicons outline data (MIT) and derived Liberation Fonts metrics (OFL-1.1); their original notices are under `THIRD-PARTY-NOTICES/DiagramForge/`, `THIRD-PARTY-NOTICES/Heroicons/` and `THIRD-PARTY-NOTICES/LiberationFonts/`. No font binaries are distributed.
