# YADG configuration (2.0)

YADG 2.0 uses version 2 JSON configuration and explicit named artifacts. `YADG.md` remains the workspace marker: put a JSON object between its Markdown front matter delimiters. Direct `--config` files contain the JSON object alone. Version 1 YAML is a breaking-change migration; see [Migrating to YADG 2.0](MIGRATING-TO-2.0.md) and the [complete configuration and CLI contract](../specs/M0029-DOMAIN-CLI-V2.md).

```markdown
---
{
  "version": 2,
  "document": {
    "artifacts": [
      { "id": "report", "template": "YadgTemplates/report.docx", "sources": ["chapters/overview.md", "chapters/results.md"], "output": "report.docx" }
    ],
    "publish": { "path": "Published/Documents" }
  },
  "presentation": {
    "artifacts": [
      { "id": "briefing", "template": "YadgTemplates/briefing.pptx", "sources": ["slides/intro.md"], "output": "briefing.pptx" }
    ],
    "publish": { "path": "Published/Presentations" }
  },
  "defaults": { "yolo": false, "verbose": false },
  "values": { "release": "2.4" },
  "markdown": { "thematicBreak": "error", "codeInline": "style" },
  "diagrams": { "autoDetect": false },
  "graphics": { "theme": "light" },
  "references": { "headings": "number", "figures": "number", "tables": "label-number" }
}
---
Workspace notes can follow the configuration.
```

The artifact arrays are optional. If present, each declaration requires a unique domain-local `id`, a local template path, an ordered non-empty list of local Markdown `sources`, and a unique output basename with the domain extension. Document and presentation artifacts are independent; an operation reads and validates only its applicable domain and shared settings. Unassigned Markdown is never discovered implicitly.

## Configuration rules

- JSON keys are case-sensitive. The root must be an object with integer `"version": 2`. Unknown root keys, malformed JSON, comments, trailing commas, or duplicate properties at any depth are errors.
- Values use stable IDs and single-line string values. They are literal, nonrecursive data.
- `markdown.thematicBreak` accepts `error` or `ignore`; `markdown.codeInline` accepts `style`, `error`, or `ignore`.
- `diagrams.autoDetect` is a boolean, default `false`. `diagrams.diagramforgeTheme` may name an existing local DiagramForge JSON theme, resolved relative to the config directory.
- `graphics.theme` selects built-in `light` or `dark`, or a local JSON theme. Its path is config-relative.
- `references` accepts `headings`, `figures`, and `tables` with the established `number` and `label-number` values.
- `defaults.yolo` and `defaults.verbose` are booleans. Operation settings can override them; explicit CLI options take precedence.
- `document` supports `artifacts`, `check`, `build`, `render`, `publish`, and `inspect`. `presentation` supports `artifacts`, `check`, `build`, and `publish`.

An operation may specify `id`, `all`, supported booleans (`list`, `yolo`, `verbose`), renderer settings, or a publication `path`, as applicable. `--all` selects all declarations and clears a configured ID. Artifact template/source/output settings can be overridden for a single selected artifact; overrides apply only to that invocation.

## Paths and direct configuration

Workspace paths resolve from the `YADG.md` directory. Paths in explicit JSON `--config` resolve from that file's directory. Configured artifact templates and sources must stay inside that root. CLI paths resolve from the caller's working directory; in configured mode a CLI output override is a basename within the owned output directory.

Direct commands do not read an ambient `YADG.md`. They can use explicit CLI inputs or an explicit version 2 JSON config. Workspace/config locators are mutually exclusive. A supplied invalid config is an error and is never ignored. Theme paths are config-relative. Markdown image and asset containment rules continue to apply.

```json
{
  "version": 2,
  "values": { "release": "2.4" },
  "diagrams": { "autoDetect": true },
  "graphics": { "theme": "themes/technical.json" }
}
```

## Publication

`document publish` copies declared finalized DOCX files and any corresponding PDFs. `presentation publish` copies declared PPTX files. Publication reads only declarations and destination settings; it does not parse Markdown, build artifacts, or render documents. `--publish-path` overrides the configured destination. Existing unrelated destination files are preserved.

## Template metadata

DOCX template metadata also uses JSON version 2 inside the existing visible `{{yadg:frontmatter}}` and `{{/yadg:frontmatter}}` paragraphs. YADG still removes those controls and preserves native template content, styles, and prototypes. Metadata is optional; when present it is strict. See [DOCX template authoring](DOCX-TEMPLATE-AUTHORING.md) and the [migration guide](MIGRATING-TO-2.0.md).

DiagramForge source front matter and its native theme format are unchanged. See [DiagramForge diagrams](MARKDOWN-AUTHORING.md#diagramforge-diagrams), [native graphics themes](NATIVE-GRAPHICS.md#6-themes-and-styles), and [PowerPoint presentations](PRESENTATIONS.md).
