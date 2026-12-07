# YADG Product Specifications

## Purpose

This file is the index and cross-cutting map for active product specifications.

Detailed normative behavior lives in focused files under `docs/specs/`.

When a focused specification explicitly states that it supersedes an earlier rule, the newer focused specification governs that overlapping subject.

## CLI and process contract

- `docs/specs/CLI-CONTRACT.md` — cross-cutting invocation, stdout/stderr, exit classes, configuration precedence, help/version and bounded cooperative interruption (M0021 A1); command-specific semantics remain in focused specifications.

## Core authoring and composition

- `docs/specs/AUTHORING-EXPERIENCE.md` — workspace bootstrap, configurable Markdown authoring policies, diagnostics, `check --list`, and authoring-oriented CLI behavior.
- `docs/specs/DOCUMENT-COMPOSITION.md` — template-relative headings, paragraph composition, visible value substitution, and realistic document compatibility.
- `docs/specs/STRUCTURED-CONTENT.md` — lists, tables, figures, assets, captions, and float-like placement; list-style details are specialized/superseded by `TEMPLATE-STYLES.md`.
- `docs/specs/PREPARED-TABLES.md` — prepared Word table-row population.
- `docs/specs/TEXT-DIAGRAMS.md` — built-in character-grid diagrams, vector rendering, containment/occlusion, and opt-in fenced-block auto-detection.
- `docs/specs/PRESENTATION-AUTHORING.md` — M0018 editable PowerPoint authoring, named deck configuration, prototype slides, typed regions, direct CLI, and rendering exclusions.
- `docs/specs/PRESENTATION-TEXT-DIAGRAMS.md` — M0020 shared SVG vector placement in existing PPTX image regions.
- `docs/specs/CROSS-FORMAT-AUTHORING.md` — M0019 shared Markdown policies, source/template values, YOLO, direct DOCX/PPTX authoring, explicit direct config and selected-deck workflows; specializes earlier format-specific rules only for named overlaps. Diagram production is superseded by `DIAGRAMFORGE.md` for M0021.
- `docs/specs/DIAGRAMFORGE.md` — M0021 embedded DiagramForge source dependency, `diagramforge` fences, native theme configuration, in-process SVG validation, DOCX/PPTX placement, and retirement of external Mermaid.

- [Native graphics v1](specs/NATIVE-GRAPHICS.md) — M0024 independent declarative SVG producer; grammar, layout, relationships, themes, primitives and integration are defined in the linked companion specs, with binding corrections taking precedence.

## Template presentation and Word structures

- `docs/specs/TEMPLATE-STYLES.md` — style discovery/resolution, style role types, Word UI name/alias handling, inline-code character styles, numbering resolution, and list-item prototypes.
- `docs/specs/WORD-REFERENCES.md` — template control region/front matter, caption prototypes, bookmarks/fields, and semantic numeric references. Its older raw-style-ID requirement is superseded by `TEMPLATE-STYLES.md`.

## Workspace/configuration and diagrams

- `docs/specs/WORKSPACE-VALUES.md` — `YADG.md`, workspace values, and schema-v1 root configuration.
- `docs/specs/CONTENT-PRODUCERS.md` — retired by M0021; external content producers and Mermaid are no longer supported.

## Rendering and delivery

- `docs/specs/RENDERING.md` — renderer-neutral finalization contract.
- `docs/specs/WORD-RENDERER.md` — Microsoft Word renderer specialization.
- `docs/specs/PUBLISHING.md` — finalized DOCX publication behavior.

## Cross-cutting product model

YADG remains template-first:

```text
Markdown/workspace data own maintainable semantic content.
Prepared DOCX/PPTX templates own presentation and native structure.
YADG authors Office-independent DOCX and PPTX.
A selected renderer finalizes fields/index/layout-dependent state.
Publishing copies finalized DOCX explicitly.
```

Built-in text diagrams preserve source-authored geometry; DiagramForge produces SVG from native semantic/conceptual/wireframe source. Native graphics measures explicit authored compositions, structured data and relationships. All three produce derived passive SVG image payloads, not source authority.

YADG 1.1 improves authoring/discovery ergonomics without changing that ownership model.

`YadgTemplates` is user/template input. `YadgPreWords`, `YadgPresentations`, `YadgWords`, and `YadgPdfs` are YADG-owned generated result sets and must not hold unrelated persistent files. Recursive Markdown discovery excludes those directories and dot directories. DOCX and PPTX sets commit independently. Publication is downstream-only and does not load authoring inputs or render diagrams; successful rendering replaces its complete finalized result set.

## Presentation and authoring resilience authority

- `docs/specs/TEMPLATE-PRESENTATION.md` — generalized template-owned examples/resources and deterministic strict/YOLO presentation role resolution; supersedes narrower style/list presentation framing where stated.
- `docs/specs/AUTHORING-RESILIENCE.md` — explicit `--yolo`, recovery catalog, visible degradation output, renderer fallback, and fatal boundaries; supersedes earlier failure-only statements for the named recoverable cases.
