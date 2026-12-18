# M0029 domain and CLI contract (YADG 2.0)

This specification records the accepted M0029 breaking migration. It supersedes the version 1 YAML workspace/direct configuration and DOCX metadata grammars in older operational documents. Historical milestone records remain unchanged.

## Independent artifacts

`YADG.md` is UTF-8 Markdown with optional JSON front matter delimited by exact `---` lines. The JSON root is a closed object requiring integer `version: 2`. Duplicate properties at any depth, unknown root keys, malformed JSON, wrong types and other schema versions fail. A marker without front matter means an empty configuration. Explicit `--config` selects a plain JSON root object with the same version and schema, anchored to the config directory; it never consults ambient `YADG.md`.

The root supports `document.artifacts` and `presentation.artifacts`. Each ordered artifact requires a case-sensitive ID, relative template path, non-empty ordered `sources` array and unique case-insensitive output basename (`.docx` or `.pptx`). Source lists are explicit. Recursive source/template discovery is removed. Paths must stay inside the effective authoring root, including after resolving links. Inputs crossing a nested `YADG.md` boundary are rejected. Only sources assigned to the active domain/artifact are read.

Example:

```json
{
  "version": 2,
  "document": {
    "artifacts": [
      { "id": "report", "template": "YadgTemplates/report.docx", "sources": ["chapters/intro.md", "chapters/results.md"], "output": "report.docx" }
    ],
    "publish": { "path": "Published" }
  },
  "presentation": {
    "artifacts": [
      { "id": "briefing", "template": "YadgTemplates/briefing.pptx", "sources": ["slides/overview.md"], "output": "briefing.pptx" }
    ],
    "publish": { "path": "Published" }
  },
  "values": { "edition": "2026 Q4" },
  "markdown": { "thematicBreak": "error", "codeInline": "style" },
  "diagrams": { "autoDetect": false }
}
```

Common sections retain their prior semantic values but are JSON typed: `values` maps stable IDs to single-line strings; `markdown` accepts `thematicBreak` (`error`/`ignore`) and `codeInline` (`style`/`error`/`ignore`); `diagrams.autoDetect` is boolean and `diagrams.diagramforgeTheme` is a relative theme path; `graphics.theme` is a selector/path; `references` uses the existing enum values. Inactive known domain sections are not semantically bound by domain-only commands, although JSON structure and root keys are always checked.

## Invocation and ownership

Root `check` and `build` operate on all declared document artifacts and presentations, committing the document result set before attempting presentation output. Domain commands provide isolated selection. `--id` selects one declaration; omitted selection or `--all` selects all. `--id` and `--all` conflict. A selected `--output` overrides only that invocation's output basename; it does not edit configuration. No compatibility discovery or legacy alias is retained.

`document check/build --workspace <root>` and `presentation check/build --workspace <root>` use explicit artifacts. `--config <file>` may select the same v2 workspace payload without an ambient marker. Direct authoring remains available with explicit `--template`, repeated ordered `--source`, and build `--output`; direct mode does not load workspace configuration implicitly.

Configured document build stages the complete DOCX set before replacing `YadgPreWords`. Selected build replaces only its selected basename. Presentation build stages `YadgPresentations` independently. Failed generation preserves prior owned bytes. `document render` uses declared existing intermediates only and never parses Markdown or builds. Selected render preserves siblings and removes a stale selected PDF only after successful Word finalization; full render replaces owned finalized sets. Presentation has no render/PDF operation.

`document publish` and `presentation publish` copy declared finalized outputs only. Document publication requires each selected DOCX and includes a corresponding PDF when present; PPTX is required. Publication does not build, render, or parse sources. Explicit `--publish-path` overrides configured destination. Files replace atomically one at a time; unrelated destination files remain. Destinations within any owned output or template directory, output collisions, missing required final files and protected aliases fail before copying.

`document inspect` lists distinct declared DOCX templates in declaration order or inspects an explicit `--template`. Root `inspect` is removed. `init --format document|presentation|all` creates a matching starter; `init --example --format ...` extracts the selected complete example subset, and default example format is `all`.

## DOCX metadata migration

Visible `{{yadg:frontmatter}}` and `{{/yadg:frontmatter}}` paragraphs remain. The body between them is JSON, not YAML, requiring integer `version: 2`; `styles` and `prototypes` keep the existing enumerated role names and binding semantics. No metadata block remains valid. Malformed JSON, duplicates, unknown keys and wrong types are strict failures, including YOLO. Repair and generated template producers emit schema v2 while preserving prototype controls, marker placement and native formatting.

## Manual migration

1. Replace YAML `yadg.version: 1` with JSON `"version": 2` in workspace/direct config. Use the README example above as a starting point.
2. Replace workspace discovery with one or more explicit `document.artifacts` and/or `presentation.artifacts` records. Assign every source to its intended artifact in order and choose a unique output basename.
3. Move publication settings under `document.publish.path` and/or `presentation.publish.path`.
4. Replace direct YAML config files with plain JSON version 2. Do not retain `yadg:` wrappers.
5. Replace DOCX metadata YAML with JSON version 2; retain the visible marker paragraphs and existing supported bindings.
6. Use `document` and `presentation` command groups, move template inspection to `document inspect`, and select artifacts with `--id` or `--all`.

YADG 2.0 is a breaking CLI/configuration migration. No v1 parsing fallback is provided.
