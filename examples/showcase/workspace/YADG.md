---
yadg:
  version: 1
values:
  publication-title: "From Markdown to Publication"
  publication-subtitle: "YADG engineering and authoring guide"
  edition: "Example workspace"
markdown:
  # thematicBreak: error|ignore  (omit for format defaults: DOCX native rule, PPTX error)
  codeInline: style
diagrams:
  autoDetect: true
  diagramforgeTheme: themes/corporate.json
graphics:
  theme: light
references:
  headings: number
  figures: label-number
  tables: label-number
presentations:
  # For explicit template repair use yadg template repair on a separate copy; the supplied templates already contain their authoring resources.
  - id: overview
    template: YadgTemplates/overview.pptx
    sources:
      - slides/overview.md
    output: overview.pptx
---

# Welcome to the YADG example workspace

This is a complete example publication and companion technical briefing, authored from local Markdown and native Office templates. The example uses the current supported authoring contracts, not an external diagram executable.

From this directory run:

```powershell
yadg check --list
yadg build
yadg render --renderer libreoffice
```

Microsoft Word is an alternative DOCX renderer: `yadg render --renderer word`. Keep copies of both renderer outputs outside generated directories if comparing them. PPTX is already editable after build.

To deliver finalized DOCX files, run `yadg publish --publish-path ../YADG-Example-Published` only when that sibling destination is intended and safe to replace matching files. No publication destination is configured automatically.

Use `yadg inspect styles` and `yadg inspect template` to see the actual Word resources. Use `yadg presentation check --id overview` or `yadg presentation build --id overview` to operate on the named deck independently of DOCX authoring.

The chapter files and appendix provide real Markdown examples. Deck sources under slides/ are excluded from document discovery by the configured deck. Templates under YadgTemplates/ own presentation. Do not put unrelated Markdown in the workspace; keep working notes in a dot directory. Keep generated result sets free of persistent unrelated files.

Four local DiagramForge themes are supplied: corporate.json, monochrome.json, dark.json and presentation.json. To select a different DiagramForge theme, edit the diagrams.diagramforgeTheme path above and check/build again. Native DiagramForge front matter overrides the configured theme; the theme demonstration in the report uses neutral. Dark is intended for suitable diagrams on a dark canvas, not every diagram family. Venn source styles may override palette colors.

Native graphics use their independent built-in light theme above. It does not change the DiagramForge theme or its source override rules.

For direct mode, see the publication's workflow chapter. Direct commands use only explicitly supplied config, not this ambient file. Strict mode is the default; YOLO is an explicit authoring recovery option, not a way to make malformed source or unsupported diagram syntax valid.
