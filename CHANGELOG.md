# Changelog

## [Unreleased]

### YADG 1.2.0

YADG 1.2 adds editable PowerPoint presentations next to DOCX output, three built-in SVG producers with no external diagram tool, a comprehensive optional example workspace, and a more precise command-line contract for scripts. It also retires the external Mermaid integration. Read the migration notes below before upgrading scripts or workspaces.

Release date is assigned only at explicit publication.

#### Added

- Markdown authoring for paragraphs and inline content, lists, tables, file-backed figures, captions and references, with an explicit Markdown policy for thematic breaks and inline code.
- Built-in box diagrams: `diagram {#id caption="..."}` fences convert Unicode or ASCII source-grid boxes, arrows and nested boxes into vector SVG embedded in DOCX figures and PPTX image regions. Strong diagram geometry inside unlabeled or `text` fences can be detected by opting in with `diagrams.autoDetect`.
- Embedded DiagramForge: `diagramforge {#id caption="..."}` fences render native semantic, conceptual and wireframe DiagramForge source in process as validated SVG. `diagrams.diagramforgeTheme` selects an optional native JSON theme. The pinned DiagramForge (MIT) library and its notice are bundled in the package; no separate DiagramForge package, executable or feed is required.
- Native declarative graphics: `graphic {#id caption="..."}` fences describe cards, layout tracks, rich text, tables, icons, shapes, quantitative bars and explicit connections. `graphics.theme` selects light/dark or custom local JSON independently of DiagramForge. `yadg graphics preview` renders one selected source fence to SVG without Office or implicit workspace discovery. Graphics are embedded vector pictures, not individually editable Office shapes. Recoverable visual warnings preserve authored content; structural/identity and unsafe-output failures remain fatal.
- Template-based editable PowerPoint presentations: named decks in `YADG.md`, slide prototypes in a prepared PPTX template with sixteen layouts, native text and table structures, and SVG diagram pictures placed in template-owned image regions. Decks can be built from the workspace (`presentation build --id`) or directly from explicit template, source, output and config options.
- Workspace values and document-wide visible-text value substitution in DOCX, with strict mode by default and invocation-local `--yolo` for truthful best-effort output.
- `yadg init` creates a self-describing schema-v1 workspace: a documented `YADG.md`, a starter `content.md` and an empty `YadgTemplates/`. It never overwrites an existing owned path and creates no generated output.
- `yadg init --example` extracts a complete offline mixed-format example with 11 chapters, 17 slides, 16 prototype layouts, prepared templates, four DiagramForge themes, 22 DiagramForge kinds and a native graphics atlas illustration and companion slide. Minimal init remains unchanged.
- `yadg debug cancellation`, a developer diagnostic that exercises the same Ctrl+C handling as ordinary operations.

#### Changed (breaking for scripts)

- Stdout carries only successful results, requested listings, help and version. Invalid-operation summaries, errors, warnings, YOLO degradation notices, verbose progress and cancellation notices go to stderr.
- Exit codes are distinct: `0` success (including permitted YOLO degradations, help and version), `1` invalid invocation, `2` failed operation, `130` an acknowledged Ctrl+C at a safe boundary.
- Ctrl+C on Windows requests cooperative cancellation at the next safe checkpoint. It does not interrupt a running renderer, Office call or DiagramForge render, and it never starts a new commit. Outputs committed earlier in the same invocation are kept.
- `publish --publish-path` resolves a relative path against the workspace. Explicit publication does not read authoring configuration, and it publishes finalized DOCX only.
- Successful build and render still replace their YADG-owned generated result sets; DOCX and PPTX commits are independent.

#### Removed (breaking)

- The external Mermaid integration. `mermaid` fences are now an error (`YADG-MIGRATE-MERMAID-001`) in strict and YOLO mode, and the `producers` configuration root is an error (`YADG-MIGRATE-PRODUCERS-001`), even when empty. Mermaid executable configuration is removed.

#### Migration

1. Replace each compatible `mermaid {#id caption="..."}` fence label with `diagramforge {#id caption="..."}`, keeping the ID and caption. YADG does not translate Mermaid automatically; adapt any unsupported native syntax by hand.
2. Remove the `producers` root from `YADG.md`.
3. Write each DiagramForge flowchart edge on its own line. A chained line such as `A --> B --> C` is rejected with `YADG-DIAGRAMFORGE-003` (strict and YOLO) instead of producing a garbled label.
4. Run `yadg check` until it reports no migration diagnostics.
5. Update scripts that read stdout for failure text, that treated any non-zero exit as one failure, or that depended on a relative publish path resolving from the current directory. Read diagnostics from stderr, handle `1`, `2` and `130` separately, and pass workspace-relative destinations to `publish`.

See the [command-line behavior](docs/user/COMMAND-LINE.md), [Markdown authoring](docs/user/MARKDOWN-AUTHORING.md#migrating-from-mermaid), [box diagrams](docs/user/BOX-DIAGRAMS.md), [PowerPoint presentations](docs/user/PRESENTATIONS.md) and [configuration](docs/user/CONFIGURATION.md) guides for the complete contracts.

#### Compatibility

- Workspace schema remains version 1. Text-diagram auto-detection is off by default. Native graphics defaults to the light theme.
- The package is a framework-dependent `net10.0` .NET tool for x64. Windows x64 is the authoritative full-product validation target. Word rendering requires activated desktop Word in an interactive logged-on session; LibreOffice rendering requires Writer.
- The embedded DiagramForge dependency is the fork's `yadg` integration revision recorded in `eng/diagramforge-pin.json`. It rejects chained flowchart edges explicitly.
- The pinned Heroicons outline data (MIT) and derived Liberation Fonts metrics (OFL-1.1) are bundled with original notices; no font binaries or runtime icon/font downloads. Native graphics uses conservative static text metrics, not full Unicode shaping.
- Source-file figures remain PNG or JPEG. Internal SVG generation does not enable arbitrary source SVG figures.

## 1.1.0 — 2026-09-30

### YADG 1.1.0

YADG 1.1 focuses on authoring ergonomics, template discoverability, and explicit best-effort recovery without weakening strict production validation.

#### Added

- `yadg init` to bootstrap a new workspace without overwriting existing owned paths.
- `yadg check --list` to show discovered Markdown sources, DOCX templates, and referenceable semantic objects.
- `yadg inspect styles` and `yadg inspect template` for concrete template resource discovery.
- configurable Markdown policy for thematic breaks and inline code.
- character-style presentation for inline code.
- list-item prototypes using real template paragraphs and numbering.
- generalized template-presentation resolution and human-searchable DOCX diagnostics.
- invocation-local `--yolo` for `check`, `build`, and `render` with visible degradation reporting.
- deterministic presentation fallback, visible missing-figure/Mermaid placeholders, unresolved value/reference preservation, and renderer fallback.

#### Changed

- style selectors resolve concrete internal IDs/names/aliases instead of relying on gallery assumptions;
- ordered-list presentation accepts real non-decimal ordered numbering;
- successful build/render replace their complete generated result sets;
- publishing is downstream-only and does not rebuild/revalidate authoring input;
- recursive Markdown discovery prunes YADG/dot directories and does not follow linked child directories;
- user documentation was expanded around authoring, template inspection, and YOLO.

## 1.0.0

Initial YADG 1.0 release:

- one `Yadg` .NET tool exposing `yadg check`, `build`, `render`, and `publish`;
- template-first Markdown/DOCX authoring with relative heading composition and document-wide visible value substitution;
- structured tables, prepared table rows, figures, captions, references, and trusted external Mermaid production;
- LibreOffice and interactive Microsoft Word finalization paths;
- explicit finalized-DOCX filesystem publishing.
