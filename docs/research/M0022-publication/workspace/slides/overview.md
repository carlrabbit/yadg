# {{value:publication-title}} {#title}

YADG engineering and authoring

A practical technical briefing

# Content is not layout {#two-columns}

## left {#left}

### Source content

Markdown describes **what** the publication says.

Stable IDs connect headings, tables and figures.

## right {#right}

### Native presentation

Templates describe **how** content appears.

Real styles, fields and editable slide regions remain native.

# Three cooperating inputs {#three-columns}

## left {#left}

### Markdown

Semantic paragraphs, lists, tables and figures.

## center {#center}

### Configuration

Values, policies, themes and named decks.

## right {#right}

### Templates

Typography, numbering, geometry and native resources.

# How YADG works {#section}



# From inputs to native artifacts {#image-above-text}

## image {#image}

```diagramforge {#slide-workflow caption="Explicit DOCX workflow"}
diagram: chevrons
steps:
  - Check
  - Build
  - Render
  - Publish
```

## text {#text}

Validation and authoring precede optional DOCX finalization and publication. Each operation has its own boundary.

# Two different responsibilities {#two-rows}

## top {#top}

### Authoring

Create editable native Office artifacts from semantic inputs.

## bottom {#bottom}

### Finalization

Use a real DOCX renderer to evaluate fields and indexes.

# From a document tool to a mixed workspace {#three-rows}

## top {#top}

### Foundation

Native Word authoring and references.

## middle {#middle}

### Expansion

Markdown, values and text-grid diagrams.

## bottom {#bottom}

### Integration

Editable PowerPoint and embedded DiagramForge.

# Four commands, distinct responsibilities {#grid-2x2}

## top-left {#top-left}

### Check

Validate inputs before writing outputs.

## top-right {#top-right}

### Build

Author DOCX and editable PPTX.

## bottom-left {#bottom-left}

### Render

Finalize authored DOCX files.

## bottom-right {#bottom-right}

### Publish

Deliver finalized DOCX files.

# The workspace is the source of truth {#text-image}

## text {#text}

### Local resources

Maintain semantic sources and templates together. Generated outputs are replaceable results.

## image {#image}

![Illustrative workspace anatomy](../images/workspace-anatomy.png)

# A wireframe is not an implemented interface {#image-text}

## image {#image}

```diagramforge {#slide-wireframe caption="Hypothetical workspace preview"}
wireframe: Workspace preview
::: HEADER :::
  # YADG workspace
--- END ---
[ text: Workspace path ]
[v] Output {DOCX, PPTX}
[ ] Finalize DOCX
(( READY )) Preview only
=== ROW ===
  [ Check ](#check)
  [ Build ](#build)
--- END ---
```

## text {#text}

### Design illustration

DiagramForge can describe low-fidelity interfaces. This illustration does not represent a graphical YADG application.

# The authoring and delivery boundary {#image}

```diagram {#slide-text-grid caption="Source to native artifact"}
┌──────────────┐
│   Markdown   │
└──────┬───────┘
       ▼
┌──────────────┐
│  Authoring   │
└──────┬───────┘
       ▼
┌──────────────┐
│  Native file │
└──────────────┘
```

# Development has expanded in stages {#text-above-image}

## text {#text}

The milestone history records capabilities, not release dates.

## image {#image}

```diagramforge {#slide-timeline caption="Capability evolution"}
timeline
  title Capability evolution
  M0001-M0010 : DOCX and render
  M0014-M0017 : Markdown
  M0018-M0021 : PPTX and diagrams
```

# Which format owns which capability? {#table}

| Capability | Ownership |
|---|---|
| Semantic text | Both formats |
| Native fields | DOCX |
| Typed slide regions | PPTX |
| Diagram pictures | Both formats |

# Choose the diagram path for the job {#text-table}

## text {#text}

### Two layout models

Choose explicit geometry or automatic native layout according to the purpose of the figure.

## table {#table}

| Path | Layout |
|---|---|
| Text grid | Typed canvas |
| DiagramForge | Native DSL |
| Local image | Source pixels |

# Keep generated results separate {#table-text}

## table {#table}

| Result set | Contents |
|---|---|
| YadgPreWords | Authored DOCX |
| YadgPresentations | Editable PPTX |
| YadgWords | Finalized DOCX |
| YadgPdfs | LibreOffice PDF |

## text {#text}

### Replaceable outputs

Store persistent material elsewhere. Publish DOCX only to an intended destination.

# Start with a prepared workspace {#content}

### Inspect and build

1. Run `yadg check --list`.
   - Review the selected inputs.
2. Run `yadg build`.
   - Inspect the native outputs.

See the [authoring guide](https://github.com/carlrabbit/yadg/blob/main/docs/user/AUTHORING.md). **{{value:edition}}**.
