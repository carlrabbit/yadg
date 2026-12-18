# Workspace Front Matter and Values Specification

> **Current YADG 2.0 contract:** Workspace configuration is schema-v2 JSON, and artifact sources are explicit. The earlier schema-v1 YAML and discovery rules below are historical. The [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md) is authoritative where they differ.

## Status

Authoritative for root `YADG.md` front matter and workspace scalar values.

Other root mappings are specialized by:

- `markdown` -> `docs/specs/AUTHORING-EXPERIENCE.md`
- `producers` -> retired by M0021 (`YADG-MIGRATE-PRODUCERS-001`); see `docs/specs/DIAGRAMFORGE.md`
- `diagrams` -> `docs/specs/TEXT-DIAGRAMS.md` and `docs/specs/DIAGRAMFORGE.md` (`diagramforgeTheme`)
- `graphics` -> `docs/specs/NATIVE-GRAPHICS.md` (M0024)
- `publish` -> `docs/specs/PUBLISHING.md`
- `presentations` -> `docs/specs/PRESENTATION-AUTHORING.md` (M0018)

Document-wide visible-text replacement behavior is specialized by:

- `docs/specs/DOCUMENT-COMPOSITION.md`

**M0019 historical note:** `docs/specs/CROSS-FORMAT-AUTHORING.md` originally specified YAML direct config. YADG 2.0 uses the schema-v2 JSON grammar from M0029 and preserves template-visible Word story substitution.

## `YADG.md`

`YADG.md` remains the workspace marker. It may contain optional schema-v2 JSON front matter followed by human-facing notes that are not document source. Explicit `--config` files contain the same JSON object without front-matter delimiters.

A file without front matter remains valid and defines empty values, no DiagramForge theme, default light native graphics theme, diagram auto-detection disabled, and no declared artifacts or publication destination.

## Current schema-v2 payload

```json
{
  "version": 2,
  "document": {
    "artifacts": [
      { "id": "report", "template": "YadgTemplates/report.docx", "sources": ["chapters/intro.md"], "output": "report.docx" }
    ],
    "publish": { "path": "Published/Documents" }
  }
}
```

Workspace-owned configuration uses strict JSON. Each configured authoring domain declares an ordered `artifacts` array with explicit, ordered source paths. There is no recursive source or template discovery. See [M0029](M0029-DOMAIN-CLI-V2.md) for the full schema and migration contract.

## Front-matter syntax

Front matter starts at the first effective line with exactly `---` and ends at the next line exactly `---`.

An optional UTF-8 BOM is permitted before the opening delimiter.

An unclosed region is an error.

## Historical schema-v1 YAML (superseded by M0029)

The following YAML description records the pre-2.0 schema only:

```yaml
yadg:
  version: 1
```

M0010 does not increment it.

Allowed root keys are (the retired `producers` root is a migration error, not an allowed key):

```text
yadg
values
markdown
diagrams
publish
presentations
```

`markdown` is an optional schema-v1 mapping specialized by `AUTHORING-EXPERIENCE.md`. It accepts only `thematicBreak: error|ignore` and `codeInline: error|ignore|style`; `thematicBreak` defaults to `error`; `codeInline` defaults to `style` per M0017.

`diagrams` is an optional schema-v1 mapping specialized by `TEXT-DIAGRAMS.md`; it accepts boolean `autoDetect`, default `false`, and optional `diagramforgeTheme` as specialized by [DIAGRAMFORGE.md](DIAGRAMFORGE.md).

`presentations` is an optional non-empty **sequence** of named deck mappings, specialized by `PRESENTATION-AUTHORING.md`. Every entry requires exactly `id`, `template`, `sources`, and `output`; `sources` is a non-empty ordered sequence. Declaration IDs and output basenames are unique in their respective defined comparisons. The same source or template may be used by multiple declarations. The old singular `presentation` key is invalid; no automatic migration. See the presentation specification for path, source discovery, command, and complete PPTX result-set semantics. There is no presentation by default. Configuration-free `yadg presentation check/build` commands do not read `YADG.md` at all.

`yadg` is required whenever front matter is present.

Unknown root keys, duplicate mapping keys, aliases, anchors, merge keys, and custom YAML tags remain errors.

## Values

`values` optionally maps case-sensitive IDs to single-line YAML string scalars.

Value IDs:

```text
[A-Za-z][A-Za-z0-9_-]*
```

Values remain in a namespace separate from semantic object IDs.

Numeric, boolean, null, sequence, mapping, and multiline values are invalid. Empty string is valid.

`{{value:<id>}}` resolves workspace values; `[@id]` resolves semantic objects.

Missing referenced values fail; unused values are allowed.

## Literal substitution

Value replacement is literal and non-recursive.

Replacement inherits formatting from the run/text position containing the first logical tag character.

After M0010, value substitution is a visible-template-text mechanism across the supported Word stories defined by `docs/specs/DOCUMENT-COMPOSITION.md`, including:

- main body and table cells;
- headers;
- footers;
- footnotes;
- endnotes;
- comments;
- supported text-box/shape text.

A value tag may be split across runs within one supported paragraph/text-container scope.

Field instruction code, package metadata/properties, relationship targets, arbitrary XML attributes, and other non-visible metadata are not value-substitution targets.

## Publication mapping

`publish` is optional and governed by `docs/specs/PUBLISHING.md`.

Its `path` is a publication default, not a redefinition of workspace output directories.

`check`, `build`, and `render` remain valid without it.

## Security

Values are source-controlled data, not secrets.

The retired `producers` root is rejected in strict and YOLO authoring configuration; no executable configuration exists since M0021. Downstream render/publish retain their independent input boundaries.

Publication configuration is filesystem destination configuration and defines no credential or remote protocol.

## Compatibility

Existing schema-v1 workspaces containing only `yadg` and `values` remain valid. The `producers` root is no longer accepted (M0021 migration error). M0021 adds the optional `diagrams.diagramforgeTheme` key without changing the schema version. M0012 adds the optional `markdown` mapping and M0014 adds the optional `diagrams` mapping without changing the schema version. Diagram auto-detection defaults to off. M0018 adds the optional `presentations` sequence without changing the schema version; its declared sources are excluded from DOCX discovery.

M0010 changes where existing `{{value:<id>}}` tags are supported; it does not add new workspace value syntax.

## M0012 resilience specialization

Malformed YAML/configuration remains fatal in every mode. The missing-value failure above describes strict validation; explicit `--yolo` may preserve the visible template token without inventing a value. Workspace Markdown policy and this recovery do not become persistent YOLO configuration. See `AUTHORING-RESILIENCE.md`.

## Native graphics configuration (M0024)

M0024 adds optional schema-v1 `graphics.theme` to workspace and direct configuration, default `light`. The [native graphics integration specification](native-graphics-integration.md) defines allowed keys, theme path resolution and fallback warnings. Existing workspace schema/version and other mappings remain unchanged.

## YADG 2.0 domain migration

M0029 introduces the breaking independent-domain, explicit-artifact and schema-v2 JSON contract. This contract supersedes earlier version-1 YAML, implicit source-discovery, root inspection, and downstream DOCX-only statements in this document. See [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md) and [the manual migration guide](../user/MIGRATING-TO-2.0.md).
