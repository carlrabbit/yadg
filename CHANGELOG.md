# Changelog

## [Unreleased]

- Markdown thematic breaks render as native DOCX horizontal rules by default; PPTX keeps the error policy. Explicit `markdown.thematicBreak: error|ignore` still applies to both formats. An optional DOCX template `styles.thematicBreak` role selects a template-owned border style.
- Pipe/grid tables, standalone local images and explicit diagram, diagramforge, graphic and svg fences no longer require a stable ID. Anonymous objects render at their source position, are not reference or placement targets, and use private internal keys that are not listed or shown to users.
- Captions for tables and explicit fences can be given with caption-only metadata, independent of IDs.
- `graphics preview` needs no `--id` when the source contains exactly one graphic fence; with several fences, select an explicit ID.

## 1.4.0 — 2026-12-09

### YADG 1.4.0

Published to NuGet.org on 2026-12-09 at 12:51:19 UTC: [Yadg 1.4.0](https://www.nuget.org/packages/Yadg/1.4.0). The NuGet.org version index, signed flat-container archive, and a fresh isolated NuGet.org-only installation were verified; `yadg --version` reported `1.4.0`.

- Explicit non-destructive DOCX/PPTX template repair, including independent list-kind resources and selected native presentation prototypes.
- User-authored SVG fences and local SVG files in both formats through the existing passive embedding boundary.
- Document-scoped unique drawing identifiers for newly inserted/cloned Word drawings; existing invalid template IDs are reported rather than silently repaired.
- Pinned DiagramForge state-transition label and viewport correction; bounded routing can still produce warnings.
- Native waterfall and discrete timeline leaves, and optional final canvas inset.
- Updated authoring examples and installed-tool release qualification.

## 1.3.0 — 2026-12-08

### YADG 1.3.0

This release extends the earlier 1.2 release line with a third independent SVG producer and a comprehensive offline example workspace.

Published to NuGet.org on 2026-12-08 at 08:15:23 UTC: [Yadg 1.3.0](https://www.nuget.org/packages/Yadg/1.3.0). The NuGet.org version index and a fresh isolated NuGet.org-only installation were verified; `yadg --version` reported `1.3.0`.

#### Added

- Native declarative graphics: `graphic {#id caption="..."}` fences describe measured Markdown text, cards, layout tracks, tables, icons, shapes, quantitative bars and explicit connections. The same passive SVG picture is embedded in ordinary DOCX figures and PPTX image regions.
- Independent `graphics.theme` configuration: built-in light/dark presets or a relative local JSON theme. `yadg graphics preview --source <file.md> --output <file.svg>` renders one selected graphic without Office or implicit workspace discovery; explicit workspace/direct configuration and optional ID selection are supported.
- `yadg init --example` extracts an offline mixed-format example: prepared Word/PowerPoint templates, 11 chapters, 17 slides using 16 prototype layouts, four DiagramForge themes, all 22 supported DiagramForge kinds, and a native graphics atlas illustration and landscape companion.
- [Complete native graphics authoring reference](docs/user/NATIVE-GRAPHICS.md), with worked source examples, the closed directive/attribute vocabulary, table selectors, explicit relationships, theme configuration and preview/diagnostic guidance. The [Markdown authoring guide](docs/user/MARKDOWN-AUTHORING.md) indexes the three independent producer paths and the pinned DiagramForge atlas.

#### Changed

- Shared passive SVG validation and placement support the integrated producer set without making native graphics dependent on DiagramForge.
- Example authoring and template integration retain the established semantic identity, editable surrounding Office content and format-specific placement boundaries. No new document schema or renderer is required for native graphics.
- The package bundles the pinned Heroicons outline data (MIT) and derived Liberation Fonts metrics (OFL-1.1) with original notices, alongside DiagramForge (MIT). No font binaries or runtime icon/font downloads.

#### Compatibility and limitations

- Existing minimal `init`, text-grid and DiagramForge contracts remain available. Workspace schema remains version 1; text-grid auto-detection is opt-in. Graphics defaults to light; DiagramForge theme configuration is separate.
- Graphics body Markdown and relationships are scoped to the graphic; outer captions retain normal substitution/reference behavior. Recoverable visual warnings preserve authored content even in strict mode; malformed structure, ambiguous identity and unsafe output remain fatal in strict and YOLO.
- Graphics are static SVG pictures, not individually editable Office shapes. Static text metrics are conservative; full Unicode shaping and exact font-substitution fidelity are not promised. Review actual fitted output.
- Existing Windows x64, framework-dependent net10.0 and real Office finalization boundaries remain. Source-file figures remain PNG/JPEG; arbitrary SVG files are not enabled. Earlier Mermaid retirement and script migration guidance below still applies to upgrades from older versions.

## 1.2.0 — publication date not yet reconciled

### YADG 1.2.0

YADG 1.2 adds editable PowerPoint presentations next to DOCX output, built-in diagrams with no external tool, and a more precise command-line contract for scripts. It also retires the external Mermaid integration. Read the migration notes below before upgrading scripts or workspaces.

Version 1.2.0 is published (owner confirmation and authoritative feed query recorded in [PR #36](https://github.com/carlrabbit/yadg/pull/36#issuecomment-7493890613)). The following notes describe the earlier M0015 approved candidate scope; the actual published package bytes, source revision and publication date have not been independently reconciled.

#### Added

- Markdown authoring for paragraphs and inline content, lists, tables, file-backed figures, captions and references, with an explicit Markdown policy for thematic breaks and inline code.
- Built-in box diagrams: `diagram {#id caption="..."}` fences convert Unicode or ASCII source-grid boxes, arrows and nested boxes into vector SVG embedded in DOCX figures and PPTX image regions. Strong diagram geometry inside unlabeled or `text` fences can be detected by opting in with `diagrams.autoDetect`.
- Embedded DiagramForge: `diagramforge {#id caption="..."}` fences render native semantic, conceptual and wireframe DiagramForge source in process as validated SVG. `diagrams.diagramforgeTheme` selects an optional native JSON theme. The pinned DiagramForge (MIT) library and its notice are bundled in the package; no separate DiagramForge package, executable or feed is required.
- Template-based editable PowerPoint presentations: named decks in `YADG.md`, slide prototypes in a prepared PPTX template with sixteen layouts, native text and table structures, and SVG diagram pictures placed in template-owned image regions. Decks can be built from the workspace (`presentation build --id`) or directly from explicit template, source, output and config options.
- Workspace values and document-wide visible-text value substitution in DOCX, with strict mode by default and invocation-local `--yolo` for truthful best-effort output.
- `yadg init` creates a self-describing schema-v1 workspace: a documented `YADG.md`, a starter `content.md` and an empty `YadgTemplates/`. It never overwrites an existing owned path and creates no generated output.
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

- Workspace schema remains version 1. Text-diagram auto-detection is off by default.
- The package is a framework-dependent `net10.0` .NET tool for x64. Windows x64 is the authoritative full-product validation target. Word rendering requires activated desktop Word in an interactive logged-on session; LibreOffice rendering requires Writer.
- The embedded DiagramForge dependency is the fork's `yadg` integration revision recorded in `eng/diagramforge-pin.json`. It rejects chained flowchart edges explicitly.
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
