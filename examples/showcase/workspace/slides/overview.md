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

# From documents to mixed workspaces {#three-rows}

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

# A wireframe is a design sketch {#image-text}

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

# The source-controlled workspace {#image}

```diagram {#slide-text-grid caption="Workspace containment"}
┌──────────────────┐
│ Workspace        │
│ ┌──────────────┐ │
│ │   Sources    │ │
│ └──────────────┘ │
└──────────────────┘
```

# Three ways to create an SVG figure {#image}

```graphic {#slide-native-graphics caption="Three source forms, one SVG boundary"}
version: 1

::: stack {width=960 padding=12 gap=44 font-size=20}
  ::: row {gap=20}
    ::: card {#grid-path}
      ## Character grid

      Typed geometry

      `diagram`
    :::
    ::: card {#forge-path}
      ## DiagramForge

      Native layout

      `diagramforge`
    :::
    ::: card {#native-path style=accent}
      ## Native graphics

      Data and explicit composition

      `graphic`
    :::
  :::
  ::: card {#svg-boundary style=accent}
    ## Passive SVG

    ::: row {gap=30}
      ::: text {weight=1}
        **DOCX figures**
        Captions and references
      :::
      ::: text {weight=1}
        **PPTX pictures**
        Native slide regions
      :::
    :::
  :::
:::

junction combine {x=forge-path.bottom y="forge-path.bottom svg-boundary.top"}
connect grid-path.bottom -> combine {end-marker=none}
connect forge-path.bottom -> combine {end-marker=none}
connect native-path.bottom -> combine {end-marker=none}
connect combine -> svg-boundary.top {style=accent route=straight}
```

# An authored vector picture {#image}

## image {#image}

```svg {#slide-authored-vector caption="User-authored vector example"}
<svg xmlns="http://www.w3.org/2000/svg" width="360" height="100" viewBox="0 0 360 100">
  <rect x="2" y="2" width="356" height="96" rx="8" fill="#F2F6FA" stroke="#607D98"/>
  <path d="M24 50h58m-10-10 10 10-10 10" fill="none" stroke="#244B70" stroke-width="3"/>
  <text x="100" y="57" font-family="sans-serif" font-size="18" fill="#244B70">Authored SVG</text>
</svg>
```

# Reconcile a balance {#image}

## image {#image}

```graphic {#slide-balance-bridge caption="Illustrative balance reconciliation"}
version: 1

::: stack {width=640 canvas-inset=16}
  ::: waterfall {#bridge unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Opening | start | 560 |
    | Addition A | change | +10 |
    | Addition B | change | +20 |
    | Addition C | change | +25 |
    | Discharge | change | -606 |
    | Closing | end | 9 |
  :::
:::
```

# Compare discrete event slots {#image}

## image {#image}

```graphic {#slide-event-slots caption="Illustrative payment scenarios"}
version: 1

::: stack {width=640 canvas-inset=16}
  ::: timeline {#payments}
    | Lane | 31 Mar | 5 Apr | 30 Apr |
    |---|---|---|---|
    | Contract | +25 | | |
    | Delayed | | | +25 |
    | Default | 0 | | |
    | Partial | +10 | +15 | |
  :::
:::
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

### Three SVG producers

Choose the layout that fits the figure. Local PNG/JPEG and user SVG are separate inputs.

## table {#table}

| Path | Layout |
|---|---|
| Text grid | Typed canvas |
| DiagramForge | Semantic layout |
| Native graphics | Explicit composition |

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

- Run `yadg check --list`.
  - Review the selected inputs.
- Run `yadg build`.
  - Inspect the native outputs.

See the [authoring guide](https://github.com/carlrabbit/yadg/blob/main/docs/user/AUTHORING.md). **{{value:edition}}**.
