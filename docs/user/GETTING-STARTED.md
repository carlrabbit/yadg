# Getting started with YADG 2.0

YADG creates editable DOCX and PPTX artifacts from explicitly assigned Markdown sources and prepared Office templates. Document and presentation work are independent. Configuration uses version 2 JSON; there is no recursive source or template discovery. See [Migrating to YADG 2.0](MIGRATING-TO-2.0.md) if upgrading a 1.x workspace.

## Start with the example workspace

Create a complete working example in an empty directory:

```powershell
yadg init --example --workspace .\demo
```

The example includes a DOCX template and sources, a PowerPoint template and source, images, themes, and a schema-v2 `YADG.md`. Check and build both domains:

```powershell
cd .\demo
yadg check --list
yadg build
```

`build` authors DOCX intermediates under `YadgPreWords/` and produces PPTX decks under `YadgPresentations/`. Rendering is a separate document operation:

```powershell
yadg document render --renderer word
```

Word rendering produces finalized DOCX files in `YadgWords/`. LibreOffice is also supported and produces corresponding PDFs in `YadgPdfs/`:

```powershell
yadg document render --renderer libreoffice
```

To publish finalized files, choose a destination or configure one under each domain:

```powershell
yadg publish --publish-path .\Published
```

Root `check`, `build`, and `publish` run document operations first and presentation operations second. Each domain commits its owned results independently.

## Create a domain starter

`init` defaults to a minimal document workspace and never overwrites existing owned paths:

```powershell
yadg init --workspace .\report
```

Choose a starter source format, or create the complete example subset for one domain:

```powershell
yadg init --format presentation --workspace .\slides
yadg init --example --format document --workspace .\report-example
yadg init --example --format presentation --workspace .\slides-example
```

The minimal starter creates `YADG.md`, the selected Markdown source, and an empty `YadgTemplates/`. Add a prepared matching template and declare an artifact before checking or building. Presentation-only workspaces need no DOCX template.

## Declare artifacts

`YADG.md` contains a JSON object in Markdown front matter. Each artifact declares its template, ordered Markdown sources, and output basename. For example:

```markdown
---
{
  "version": 2,
  "document": {
    "artifacts": [
      { "id": "report", "template": "YadgTemplates/report.docx", "sources": ["chapters/intro.md", "chapters/results.md"], "output": "report.docx" }
    ]
  },
  "presentation": {
    "artifacts": [
      { "id": "overview", "template": "YadgTemplates/overview.pptx", "sources": ["slides/overview.md"], "output": "overview.pptx" }
    ]
  }
}
---
```

The source order is preserved. Unassigned Markdown is ignored. Paths are relative to the workspace marker and must stay within its root. IDs are unique within each domain; output basenames are unique case-insensitively within their domain.

Run only the domain you are working on:

```powershell
yadg document check --workspace .\report
yadg document build --workspace .\report --id report
yadg presentation check --workspace .\slides --all
yadg presentation build --workspace .\slides --id overview
```

`--id` selects one declaration; `--all` selects every declaration. A configured build may override one selected output basename for that invocation. Render or publish using the same basename when consuming that override. The configuration is not changed.

## Author sources and templates

Document Markdown uses supported headings, paragraphs, references, tables, graphics, and other features described in [Markdown authoring](MARKDOWN-AUTHORING.md). Presentation Markdown uses level-1 headings as slides and prepared layout markers in a PowerPoint template; see [PowerPoint presentations](PRESENTATIONS.md).

The template controls native Office layout, styles, and static content. YADG fills existing visible tags and preserves template-owned material. DOCX template metadata keeps its visible marker paragraphs but now contains JSON version 2; see [DOCX template authoring](DOCX-TEMPLATE-AUTHORING.md).

## Inspect, render, and publish

Inspect document template resources through the domain command:

```powershell
yadg document inspect
yadg document inspect template --template .\YadgTemplates\report.docx
```

Render consumes existing `YadgPreWords/` intermediates; it does not build or parse Markdown. It can select one configured document or all configured documents. `document publish` copies declared finalized DOCX files and corresponding PDFs when available. `presentation publish` copies declared PPTX files. Neither publish command builds, renders, or reads Markdown sources.

For additional configuration, direct commands, utility settings, and safe path rules, see [Configuration](CONFIGURATION.md), [Command-line behavior](COMMAND-LINE.md), and [Publishing](PUBLISHING.md).
