---
{
  "version": 2,
  "document": {
    "artifacts": [
      {
        "id": "report",
        "template": "YadgTemplates/report.docx",
        "sources": [
          "chapters/00-cover.md",
          "chapters/01-motivation.md",
          "chapters/02-history.md",
          "chapters/03-design.md",
          "chapters/04-architecture.md",
          "chapters/05-templates.md",
          "chapters/06-presentations.md",
          "chapters/07-diagrams.md",
          "chapters/08-workflow.md",
          "chapters/09-limitations.md",
          "chapters/10-diagram-atlas.md"
        ],
        "output": "report.docx"
      }
    ],
    "render": { "renderer": "libreoffice" }
  },
  "presentation": {
    "artifacts": [
      {
        "id": "overview",
        "template": "YadgTemplates/overview.pptx",
        "sources": ["slides/overview.md"],
        "output": "overview.pptx"
      }
    ]
  },
  "values": {
    "publication-title": "From Markdown to Publication",
    "publication-subtitle": "YADG engineering and authoring guide",
    "edition": "Example workspace"
  },
  "markdown": { "thematicBreak": "error", "codeInline": "style" },
  "diagrams": { "autoDetect": true, "diagramforgeTheme": "themes/corporate.json" },
  "graphics": { "theme": "light" },
  "references": { "headings": "number", "figures": "label-number", "tables": "label-number" }
}
---

# Welcome to the YADG example workspace

This is a complete example publication and companion technical briefing, authored from local Markdown and native Office templates. The example uses the current supported authoring contracts, not an external diagram executable.

From this directory run:

```powershell
yadg check --list
yadg build
yadg document render --renderer libreoffice --all
```

Microsoft Word is an alternative DOCX renderer: `yadg document render --renderer word --all`. Keep copies of both renderer outputs outside generated directories if comparing them. PPTX is already editable after build.

To deliver finalized DOCX files, run `yadg document publish --publish-path ../YADG-Example-Published` only when that sibling destination is intended and safe to replace matching files. `yadg presentation publish` delivers the declared PPTX separately. No publication destination is configured automatically.

Use `yadg document inspect` to see the distinct declared Word templates. Use `yadg presentation check --id overview` or `yadg presentation build --id overview` to operate on the named deck independently of document authoring.

The chapter files and appendix provide real Markdown examples. Only sources listed under each artifact are processed. Templates under YadgTemplates/ own presentation. Keep working notes in a dot directory.

Four local DiagramForge themes are supplied: corporate.json, monochrome.json, dark.json and presentation.json. To select a different DiagramForge theme, edit the diagrams.diagramforgeTheme path above and check/build again. Native DiagramForge front matter overrides the configured theme; the theme demonstration in the report uses neutral. Dark is intended for suitable diagrams on a dark canvas, not every diagram family. Venn source styles may override palette colors.

Native graphics use their independent built-in light theme above. It does not change the DiagramForge theme or its source override rules.

For standalone authoring, see the publication's workflow chapter. Strict mode is the default; YOLO is an explicit authoring recovery option, not a way to make malformed source or unsupported diagram syntax valid.
