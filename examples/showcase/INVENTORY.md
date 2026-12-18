# Example capability inventory (M0022 AC-04 and AC-05)

Repository-side source documentation. It is not embedded in the package and is not part of the example workspace.

Status: implementation evidence for the current revision. Planner review of rendered outputs is still pending. This inventory is traceability evidence and makes no acceptance claim.

Authorities: the user guides under `docs/user/`, `docs/specs/AUTHORING-EXPERIENCE.md`, `docs/specs/CROSS-FORMAT-AUTHORING.md`, `docs/specs/WORD-REFERENCES.md`, `docs/specs/PRESENTATION-AUTHORING.md`, `docs/specs/TEMPLATE-PRESENTATION.md` and `docs/specs/DIAGRAMFORGE.md`. Diagram parser families come from the pinned DiagramForge fork at `cbb84ee62df8c9680a6d1b597d388b18c7b6e862`.

Status key:

- **Demonstrated**: used in the example sources and visible in the strict build or the native render.
- **Described**: documented as an instruction in the example, but not executed by the example itself.
- **Excluded**: not demonstrated, with the reason stated.

## DOCX authoring

| Capability | Authority | Where it is demonstrated | Status |
|---|---|---|---|
| Schema-v1 workspace configuration (values, markdown policy, diagrams, references, presentations) | CONFIGURATION | `workspace/YADG.md` front matter | Demonstrated |
| Stable heading identifiers `{#id}` | MARKDOWN-AUTHORING | Every chapter heading, for example `# Motivation {#motivation}` in `chapters/01-motivation.md` | Demonstrated |
| Section placement `{{section:id}}` in a prepared template | DOCX-TEMPLATE-AUTHORING | `YadgTemplates/report.docx`, ten sections (architecture, design, diagram-atlas, diagrams, history, limitations, motivation, presentations, templates, workflow) | Demonstrated |
| Content placement `{{content:id}}` | DOCX-TEMPLATE-AUTHORING | `YadgTemplates/report.docx` (`cover-summary`) | Demonstrated |
| Figure placement `{{figure:id}}` | DOCX-TEMPLATE-AUTHORING | `YadgTemplates/report.docx` (`cover-visual`, `authoring-boundary`) | Demonstrated |
| Table row population `{{table-rows:id}}` | DOCX-TEMPLATE-AUTHORING | `YadgTemplates/report.docx` (`template-roles`) | Demonstrated |
| Workspace values `{{value:id}}` | DOCX-TEMPLATE-AUTHORING, CONFIGURATION | `YADG.md` values; template title, subtitle and edition; `chapters/03-design.md` | Demonstrated |
| Template front matter and prototype blocks | DOCX-TEMPLATE-AUTHORING | `YadgTemplates/report.docx` frontmatter and `yadg:prototype:*` regions for bullet, number, figure caption and table caption | Demonstrated |
| Paragraphs, strong and emphasis, links | MARKDOWN-AUTHORING | Prose across chapters, for example `**Content is not layout.**` in `chapters/01-motivation.md`; links in chapter and slide sources | Demonstrated |
| Inline code (`codeInline: style`) | MARKDOWN-AUTHORING | Chapters 04 and 05 | Demonstrated |
| Blockquotes, including a nested quote | MARKDOWN-AUTHORING | `chapters/01-motivation.md`, `chapters/08-workflow.md` | Demonstrated |
| Ordered lists | MARKDOWN-AUTHORING | `chapters/03-design.md` | Demonstrated |
| Bulleted lists | MARKDOWN-AUTHORING | `chapters/08-workflow.md` | Demonstrated |
| Markdown tables with captions | MARKDOWN-AUTHORING | `chapters/03-design.md`, `05-templates.md`, `09-limitations.md` | Demonstrated |
| File-backed figures with local PNG | MARKDOWN-AUTHORING | `images/workspace-anatomy.png` on the cover and in chapter 06 | Demonstrated |
| Explicit text-grid diagram (`diagram` fence) | MARKDOWN-AUTHORING | `chapters/04-architecture.md` (`text-authoring`) | Demonstrated |
| Text-grid auto-detection (`diagrams.autoDetect: true`) | MARKDOWN-AUTHORING, BOX-DIAGRAMS | `chapters/07-diagrams.md` (`detected-workspace`, a `text` fence without explicit diagram syntax) | Demonstrated |
| DiagramForge figures | MARKDOWN-AUTHORING, DIAGRAMFORGE | 22 atlas kinds in `chapters/10-diagram-atlas.md`, plus `authoring-boundary` in chapter 04 | Demonstrated |
| Native graphics | NATIVE-GRAPHICS | One authored atlas figure (`atlas-native-graphics`) and its preview command in chapter 07 | Demonstrated |
| Workspace DiagramForge theme and native source override precedence | CONFIGURATION | `diagrams.diagramforgeTheme: themes/corporate.json`; `theme-override` figure in chapter 07 | Demonstrated |
| Independent native graphics theme | CONFIGURATION, NATIVE-GRAPHICS | `graphics.theme: light` in `YADG.md`; independent of the four DiagramForge themes | Demonstrated |
| Captions, `[@id]` references, SEQ and REF fields, `references` policy | WORD-REFERENCES | Chapter and slide sources; numbered headings and label-number figures and tables | Demonstrated |
| Template TOC and PAGEREF fields | DOCX-TEMPLATE-AUTHORING | Template TOC fields and PAGEREF entries, renderer-updated in the finalized DOCX | Demonstrated |
| Thematic breaks | MARKDOWN-AUTHORING | Not used. The configured policy is `markdown.thematicBreak: error`. | Excluded: rejected by the example's strict policy |
| Raw HTML, figures and tables inside text regions | PRESENTATION-AUTHORING | Not used in DOCX. Text regions for PPTX produce diagnostics rather than content loss. | Excluded: unsupported structure in text regions |
| Publication destination (`yadg publish`) | CONFIGURATION, COMMAND-LINE | `YADG.md` describes the command. No destination is configured. | Described |
| YOLO recovery | COMMAND-LINE, MARKDOWN-AUTHORING | `YADG.md` and `chapters/08-workflow.md` describe it. The default example is strict. | Described |
| Literal YADG tags shown as examples | MARKDOWN-AUTHORING | Code blocks in `chapters/05-templates.md`, marked as literal examples rather than active tags | Demonstrated as literal examples |

## PPTX authoring

| Capability | Authority | Where it is demonstrated | Status |
|---|---|---|---|
| Named deck configuration (`presentation.artifacts`) | PRESENTATION-AUTHORING | `YADG.md` (`overview`) | Demonstrated |
| Explicit domain source assignment | CROSS-FORMAT-AUTHORING | `slides/overview.md` is declared as a presentation source; domain `check --list` reports declared inputs only | Demonstrated |
| Sixteen standard layouts | PRESENTATION-AUTHORING (layout catalog) | `slides/overview.md` (table below); all sixteen selectors are used across 20 slides; the template carries one `{{slide:<layout>}}` prototype for each | Demonstrated |
| Typed text regions with nested bullet lists (AC-10) | PRESENTATION-AUTHORING | Two-level bullet list on the `content` slide (`Run yadg check --list.` and `Run yadg build.`, each with a nested item); the template bullet prototype is matched by level | Demonstrated |
| Native editable tables | PRESENTATION-AUTHORING | Two tables on the `table` and `table-text` slides | Demonstrated |
| Image regions with local raster | PRESENTATION-AUTHORING | `images/workspace-anatomy.png` on the `text-image` slide | Demonstrated |
| DiagramForge picture regions | PRESENTATION-AUTHORING, DIAGRAMFORGE | `slide-workflow`, `slide-wireframe` and `slide-timeline` fences | Demonstrated |
| Native graphics picture region | NATIVE-GRAPHICS | `slide-native-graphics` on the reusable image-layout slide | Demonstrated |
| Text-grid picture region | PRESENTATION-AUTHORING, BOX-DIAGRAMS | `slide-text-grid` (`diagram` fence) | Demonstrated |
| Inline code in slides | PRESENTATION-AUTHORING | Inline code on the `content` slide (`yadg check --list`, `yadg build`); the template carries 22 `{{codeInline}}` formatting exemplars | Demonstrated |
| Standalone deck commands (`presentation check` and `presentation build`) | COMMAND-LINE | `YADG.md` describes them. The build check covers the deck through `build`. | Described |

### Layout coverage

| Layout | Deck heading ID |
|---|---|
| title | `title` (publication title slide) |
| section | `section` |
| content | `content` |
| two-columns | `two-columns` |
| three-columns | `three-columns` |
| two-rows | `two-rows` |
| three-rows | `three-rows` |
| grid-2x2 | `grid-2x2` |
| image | `image` |
| text-image | `text-image` |
| image-text | `image-text` |
| image-above-text | `image-above-text` |
| text-above-image | `text-above-image` |
| table | `table` |
| text-table | `text-table` |
| table-text | `table-text` |

All sixteen selectors in the catalog are used across seventeen slides; the reusable `image` layout appears twice.

## CLI and renderer capabilities

| Capability | Authority | Evidence | Status |
|---|---|---|---|
| `yadg init` (default starter) | COMMAND-LINE, AUTHORING-EXPERIENCE | Unchanged default path; focused test `Default_init_keeps_the_minimal_starter_outputs` | Demonstrated |
| `yadg init --example` | AUTHORING-EXPERIENCE (M0022) | Installed-package extraction and focused tests, including conflict refusal and rollback | Demonstrated |
| `yadg check --list` and strict `yadg check` | COMMAND-LINE | Strict validation of the example; exact source and reference counts are recorded in the A3 verification manifest | Demonstrated |
| `yadg build` | COMMAND-LINE | Authored DOCX in `YadgPreWords` and PPTX in `YadgPresentations` | Demonstrated |
| `yadg render --renderer word` | RENDERING | Word finalization of the authored DOCX | Demonstrated |
| `yadg render --renderer libreoffice`, with explicit `soffice.exe` and `--verbose` | RENDERING, TROUBLESHOOTING | Finalized DOCX and PDF; selected executable reported as the sibling `soffice.com` (issue 33) | Demonstrated |
| `yadg document inspect styles`, `yadg document inspect template` | COMMAND-LINE | Named in `YADG.md`; see the verification record for the run | Described |
| `yadg publish` | COMMAND-LINE | Named in `YADG.md`; no destination configured | Described |
| `--yolo` | COMMAND-LINE | Described as explicit recovery only | Described |

## DiagramForge families

Parser families and kinds from the pinned fork: 10 Mermaid kinds, 11 conceptual kinds and 1 wireframe kind, 22 in total. Each kind has a compact example in the atlas.

| Family | Kind | Atlas ID | Fixture basename in the fork | Placement |
|---|---|---|---|---|
| Mermaid | flowchart | `atlas-flow` | `mermaid-flowchart-lr` | Chapter 10 |
| Mermaid | mindmap | `atlas-mindmap` | `mermaid-mindmap` | Chapter 10 |
| Mermaid | venn | `atlas-venn` | `mermaid-venn-two-set` | Chapter 10 |
| Mermaid | state | `atlas-state` | `mermaid-state` | Chapter 10 |
| Mermaid | block | `atlas-block` | `mermaid-block` | Chapter 10 |
| Mermaid | sequence | `atlas-sequence` | `mermaid-sequence` | Chapter 10 |
| Mermaid | timeline | `atlas-timeline` | `mermaid-timeline` | Chapter 10 |
| Mermaid | architecture | `atlas-architecture` | `mermaid-architecture` | Chapter 10 |
| Mermaid | xychart | `atlas-xy` | `mermaid-xychart` | Chapter 10 |
| Mermaid | class | `atlas-class` | `mermaid-class-cardinality` | Chapter 10 |
| Conceptual | chevrons | `atlas-chevrons` | `conceptual-chevrons` | Chapter 10 |
| Conceptual | cycle | `atlas-cycle` | `conceptual-cycle` | Chapter 10 |
| Conceptual | funnel | `atlas-funnel` | `conceptual-funnel` | Chapter 10 |
| Conceptual | matrix | `atlas-matrix` | `conceptual-matrix` | Chapter 10 |
| Conceptual | pillars | `atlas-pillars` | `conceptual-pillars` | Chapter 10 |
| Conceptual | pyramid | `atlas-pyramid` | `conceptual-pyramid` | Chapter 10 |
| Conceptual | radial | `atlas-radial` | `conceptual-radial` | Chapter 10 |
| Conceptual | snake | `atlas-snake` | `conceptual-snake-presentation` | Chapter 10 |
| Conceptual | tablist | `atlas-tablist` | `conceptual-tablist-cards-prism` | Chapter 10 |
| Conceptual | target | `atlas-target` | `conceptual-target` | Chapter 10 |
| Conceptual | tree | `atlas-tree` | `conceptual-tree` | Chapter 10 |
| Wireframe | form | `atlas-wireframe` | `wireframe-form` | Chapter 10 |

The atlas examples are original adaptations of the fork's grammar, not copies of its fixtures. Their source bodies and the revision history are recorded in `docs/research/M0022-diagram-atlas/`.

Limitations, from the diagnostic and planner review:

- The Venn example keeps its source-level style colors, so the theme does not change its palette.
- Dark-theme compatibility is verified for the flowchart only. A dark wireframe is untested, and no all-theme compatibility claim is made for every family.
- Native Office rendering was not inspected at every family and theme combination. The planner review covers the actual full artifacts.

## Themes

| File | Role | Verification |
|---|---|---|
| `themes/corporate.json` | Default (configured in `YADG.md`) | Native parse by `yadg check`; all 22 atlas kinds rendered and used in the example |
| `themes/monochrome.json` | Alternative | Native parse; flowchart rendered in the atlas diagnostic |
| `themes/dark.json` | Alternative for dark canvases | Native parse; flowchart rendered in the atlas diagnostic; intended for suitable diagrams only |
| `themes/presentation.json` | Alternative for slides | Native parse; flowchart rendered in the atlas diagnostic |

Native source front matter and per-source options override the configured theme (`theme-override` figure, neutral). The example's `YADG.md` documents switching the workspace theme by editing `diagrams.diagramforgeTheme`.

## Explicitly excluded from the normal publication

- Mermaid syntax beyond the fork's supported families, and every exhaustive permutation of a family.
- A general template generator or runtime template generation. Templates are reviewed committed sources.
- Office-origin qualification beyond the proof and template evidence in `proofs/`.
- General overflow detection and pixel-identical rendering.
- Full release packaging, version selection and publication (M0011 and later).
