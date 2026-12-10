# YADG configuration

`YADG.md` is the canonical workspace marker and configuration filename. It may contain one YAML front matter document followed by optional explanatory text. Schema version remains `1`. Unknown keys, duplicate keys, aliases, anchors, merge keys, custom tags, and malformed YAML are errors.

## Complete workspace schema

```yaml
---
yadg:
  version: 1
values:
  release: "2.4"
markdown:
  # thematicBreak: error|ignore  (omit for format defaults: DOCX native rule, PPTX error)
  codeInline: style
diagrams:
  autoDetect: false
graphics:
  theme: light
references:
  headings: number
  figures: number
  tables: label-number
presentations:
  - id: overview
    template: YadgTemplates/overview.pptx
    sources:
      - slides/overview.md
    output: overview.pptx
publish:
  path: ./Published
---
Workspace notes may follow the closing delimiter.
```

This example assumes the named template and source already exist. Omit optional settings and unused deck declarations; the minimal bootstrap enables none of them. `diagrams.diagramforgeTheme` is omitted here because it requires an existing native theme file; see [Diagrams and the DiagramForge theme](#diagrams-and-the-diagramforge-theme).

All keys are case-sensitive. Values are parsed as YAML and validated by the section that owns them.

| Root | Type and default | Allowed children and behavior |
|---|---|---|
| `yadg` | Mapping; required when front matter exists | `version`: integer `1`. No other child keys. |
| `values` | Optional mapping; empty by default | Stable IDs matching `[A-Za-z][A-Za-z0-9_-]*` map to single-line YAML string scalars. Empty strings are valid. Numbers, booleans, null, sequences, mappings, and multiline values are invalid. Values are literal, nonrecursive data, not secrets. |
| `markdown` | Optional mapping | `thematicBreak`: omitted by default (DOCX renders a native horizontal rule; PPTX errors), or explicit `error` or `ignore`; `codeInline`: `style` (default), `error`, or `ignore`. Unknown keys or values fail. These settings are not persistent YOLO behavior. |
| `graphics` | Optional mapping | `theme`: `light` (default), `dark`, or a relative local JSON theme path resolved within the selected configuration directory. Applies only to native `graphic` fences. |
| `diagrams` | Optional mapping | `autoDetect`: YAML boolean, default `false`. Only unlabeled and exact lowercase `text` fences are candidates; weak candidates remain unsupported fenced code. `diagramforgeTheme`: optional relative path to a native DiagramForge JSON theme. See [Diagrams](#diagrams-and-the-diagramforge-theme). |
| `references` | Optional mapping | `headings`: `number` (default); `figures`: `number` (default) or `label-number`; `tables`: `number` (default) or `label-number`. Controls generated `[@id]` display and relies on real template caption/numbering mechanics. |
| `presentations` | Optional non-empty sequence; no decks by default | Each deck has exactly `id`, `template`, `sources`, and `output`. `id` is unique; `template` is a PPTX template path; `sources` is a non-empty ordered list of Markdown paths; `output` is a unique `.pptx` basename. Declared sources are excluded from DOCX discovery. See [PowerPoint presentations](PRESENTATIONS.md). |
| `publish` | Optional mapping; no default destination | `path`: publication destination. An explicit `--publish-path` overrides it. Publishing copies finalized DOCX and does not parse authoring sources or render diagrams. |
| `producers` | Retired | Not supported. Its presence (even empty) is the error `YADG-MIGRATE-PRODUCERS-001` in authoring configuration (strict and YOLO). Downstream render/publish do not load unrelated authoring settings. Remove the root and run `yadg check`. External producers and the Mermaid executable configuration were removed in M0021. |

`YADG.md` without front matter is valid and means empty values, default Markdown policies, auto-detection off, no DiagramForge theme, the built-in light graphics theme, no presentation declarations, and no publication destination. Front matter opens on the first effective line with exactly `---` and closes on the next exact `---`; an unclosed region is an error. UTF-8 BOM is allowed.

## Paths and trust

Workspace template and source paths follow the workspace presentation rules. Local Markdown image paths resolve relative to the source and must remain lexically inside the effective workspace. `publish.path` names a filesystem destination. A configured DiagramForge theme is parsed as data; YADG does not execute it or any other configured program.

`workspace.yaml` is not a supported configuration filename. Bootstrap a workspace with `yadg init`; it creates `YADG.md`, `content.md`, and `YadgTemplates/` without replacing existing owned paths.

## Direct `--config`

Direct `yadg document check/build` and `yadg presentation check/build` commands with explicit `--template` and ordered `--source` do not discover a workspace or read ambient `YADG.md`. Build requires `--output`; check does not accept it. An explicit `--config <file>` is one YAML mapping document without Markdown front matter. It is not a workspace marker. Allowed roots are `yadg`, `markdown`, `values`, `diagrams`, `graphics`, and `references`; `presentations`, `publish` and the retired `producers` are not allowed. `yadg.version` must be `1`. Detection is off unless this file explicitly sets `diagrams.autoDetect: true`.

Direct source and template paths resolve from the caller's working directory. Image paths retain direct-authoring root and source-file constraints. A `diagrams.diagramforgeTheme` or custom `graphics.theme` path in a direct config resolves relative to the config file's directory. No other workspace source or template is discovered. `--yolo` is invocation-local and does not change configuration.

## Diagrams and the DiagramForge theme

`diagrams.diagramforgeTheme` is an optional relative path to a native DiagramForge JSON theme file, for example `themes/brand.json`. It applies to every `diagramforge` fence in the applicable workspace, direct document or direct deck.

- Absolute paths, paths that leave the configuration directory, wildcards, URLs, missing files, unreadable files and malformed theme JSON are errors, even when no diagram uses the theme. Diagnostics: `YADG-DIAGRAMFORGE-THEME-001` (path or file) and `YADG-DIAGRAMFORGE-THEME-002` (invalid theme).
- Theme JSON must be an object using native camelCase property names; unknown or incorrectly cased properties are errors (`YADG-DIAGRAMFORGE-THEME-002`). For example, a file with `{"nodeFillColor":"#123456"}` overrides the native default for that property.
- Without this key, DiagramForge's default theme is used.
- To switch the workspace theme, edit the path, for example from `themes/corporate.json` to `themes/dark.json`, then run `yadg check` and `yadg build` again. The example workspace ships `corporate.json` (default), `monochrome.json`, `dark.json` and `presentation.json`. `dark.json` is intended for diagrams on a dark canvas, not every diagram family.
- Native source front matter (for example `theme: forest`) and native per-source options take precedence over the configured theme. YADG adds no theme schema.

```yaml
---
yadg:
  version: 1
diagrams:
  diagramforgeTheme: themes/brand.json
---
```

## Native graphics theme

`graphics.theme` selects the built-in `light` or `dark` palette, or a relative JSON theme file such as `Themes/technical.json`. The file path is resolved from the selected workspace/direct configuration and must remain inside that directory. Custom themes can patch the built-in graphics palette, typography, defaults, styles and routing dimensions; they do not configure DiagramForge. Missing, invalid or escaping graphics theme selections recover with warnings rather than accessing an unsafe path; malformed workspace YAML still fails. This differs from invalid DiagramForge themes, which are errors. See [native graphics themes](NATIVE-GRAPHICS.md#6-themes-and-styles) for a complete custom JSON example. Preview does not read ambient YADG.md; select `--workspace` or `--config` explicitly.

```yaml
---
yadg:
  version: 1
graphics:
  theme: dark
---
```

## Examples

Enable diagram auto-detection in workspace sources:

```yaml
---
yadg:
  version: 1
diagrams:
  autoDetect: true
---
```

An explicit direct-authoring config, saved as `authoring.yaml`:

```yaml
yadg:
  version: 1
diagrams:
  autoDetect: true
values:
  release: "2.4"
```

For diagram syntax, see [Box diagrams](BOX-DIAGRAMS.md), [DiagramForge](MARKDOWN-AUTHORING.md#diagramforge-diagrams), and [Native graphics](NATIVE-GRAPHICS.md). For broader workflows, see [Authoring](AUTHORING.md).
