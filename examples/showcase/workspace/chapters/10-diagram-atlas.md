# Diagram atlas {#diagram-atlas}

These examples show the native diagram descriptions embedded in ordinary YADG source. The first 22 figures use the pinned DiagramForge parser kinds; the final illustration uses native graphics. Diagrams explain real authoring concepts rather than benchmarking YADG. The wireframe illustrates an interface concept, not a product feature.

## Workspace authoring and DOCX delivery {#atlas-flow-topic}

The check and build commands operate on authoring inputs. Rendering and publishing are separate DOCX-only operations.

```diagramforge {#atlas-flow caption="Workspace authoring and DOCX delivery"}
flowchart TD
  A[Workspace] --> B[Check]
  B --> C[Build]
  C --> D[Authored DOCX]
  C --> E[Editable PPTX]
  D --> F[Render]
  F --> G[Publish]
```

## Workspace concepts {#atlas-mindmap-topic}

A workspace brings together Markdown and images, native DOCX and PPTX templates, configuration with values and themes, and separate derived results. The compact mindmap shows their four principal categories.

```diagramforge {#atlas-mindmap caption="Workspace concepts"}
mindmap
  root((YADG))
    Sources
    Templates
    Config
    Outputs
```

## Shared and format-specific authoring {#atlas-venn-topic}

Both formats support semantic text, tables and diagrams; native Word references and slide regions remain format-specific.

```diagramforge {#atlas-venn caption="Shared and format-specific authoring"}
venn-beta
  title "Shared authoring"
  set A["DOCX"]
    text References["Refs"]
  set B["PPTX"]
    text Regions["Slides"]
  union A,B["Shared"]
    text Content["Text"]
  style A fill:#C7D9E7, stroke:#142C46, fill-opacity:0.35
  style B fill:#B4DCD7, stroke:#147D85, fill-opacity:0.35
  style A,B color:#142C46
```

## Conceptual document lifecycle {#atlas-state-topic}

This is an explanatory model of the forward DOCX artifact states, not an implementation state machine. Editing requires rebuilding before finalization; the separate authoring feedback-loop diagram illustrates iteration.

```diagramforge {#atlas-state caption="Conceptual document lifecycle"}
stateDiagram-v2
  Source --> Authored : build
  Authored --> Finalized : render
  Finalized --> Published : publish
```

## Workspace resource boundaries {#atlas-block-topic}

Source, configuration and templates are inputs. Generated artifacts are separate result sets.

```diagramforge {#atlas-block caption="Workspace resource boundaries"}
block-beta
  columns 3
  Markdown Config Templates
  Authored:3
  Markdown --> Authored
  Config --> Authored
  Templates --> Authored
```

## Authoring and finalization interactions {#atlas-sequence-topic}

The caller explicitly invokes each operation. The finalizer consumes authored DOCX rather than implicitly authoring again.

```diagramforge {#atlas-sequence caption="Authoring and finalization interactions"}
sequenceDiagram
  participant U as Author
  participant C as YADG
  participant R as Renderer
  U->>C: build
  C-->>U: DOCX and PPTX
  U->>C: render
  C->>R: Authored DOCX
  R-->>C: Finalized DOCX
  C-->>U: Result
```

## Capability evolution {#atlas-timeline-topic}

Milestone identifiers identify development phases, not release dates or version numbers. The three compact periods summarize document authoring and finalization, Markdown and text-grid improvements, and subsequent PowerPoint and DiagramForge integration.

```diagramforge {#atlas-timeline caption="Capability evolution"}
timeline
  title Capability evolution
  M0001-M0010 : DOCX and render
  M0014-M0017 : Markdown
  M0018-M0021 : PPTX and diagrams
```

## Authoring component boundaries {#atlas-architecture-topic}

A simplified dependency view. Core owns shared semantics and the DiagramForge adapter; the two authoring formats consume those semantics.

```diagramforge {#atlas-architecture caption="Authoring component boundaries"}
architecture-beta
  group yadg(cloud)[YADG]
  service cli(server)[CLI] in yadg
  service core(server)[Core] in yadg
  service word(server)[Word] in yadg
  service ppt(server)[Presentation] in yadg
  service forge(server)[DiagramForge] in yadg
  cli:R -- L:core
  core:T -- B:word
  core:B -- T:ppt
  core:R -- L:forge
```

## Standard presentation layout catalog {#atlas-xy-topic}

The 16 standard layouts comprise seven text-only layouts (including title), one title-only section layout, five image-bearing layouts and three table-bearing layouts. These are counts, not performance measurements.

```diagramforge {#atlas-xy caption="Standard presentation layout catalog"}
xychart-beta
  title "Standard slide layouts"
  x-axis [Text, Section, Image, Table]
  y-axis "Layouts" 0 --> 10
  bar [7, 1, 5, 3]
```

## Selected semantic model types {#atlas-class-topic}

The selected semantic records illustrate two actual property relationships: YadgDocument.References contains YadgSection records, and each section has a Heading. YadgDocument also contains Tables and Figures, which are omitted from this compact diagram. The arrows are associations, not inheritance or a complete UML model.

```diagramforge {#atlas-class caption="Selected semantic model types"}
classDiagram
  direction LR
  YadgDocument --> YadgSection
  YadgSection --> YadgHeading
```

## DOCX publication workflow {#atlas-chevrons-topic}

The steps are explicit operations rather than an implicit pipeline triggered by build.

```diagramforge {#atlas-chevrons caption="DOCX publication workflow"}
diagram: chevrons
steps:
  - Check
  - Build
  - Render
  - Publish
```

## Authoring feedback loop {#atlas-cycle-topic}

Authors iterate on source content and templates, using validation and inspection to find defects.

```diagramforge {#atlas-cycle caption="Authoring feedback loop"}
diagram: cycle
steps:
  - Edit
  - Check
  - Build
  - Inspect
```

## From inputs to deliverables {#atlas-funnel-topic}

This conceptual funnel represents successive processing boundaries: workspace inputs, checked content and authored files. It does not represent measured volumes or conversion rates.

```diagramforge {#atlas-funnel caption="From inputs to deliverables"}
diagram: funnel
stages:
  - Inputs
  - Checked
  - Files
```

## Two dimensions of authoring {#atlas-matrix-topic}

The axes classify semantic and presentation responsibilities across the two output formats.

```diagramforge {#atlas-matrix caption="Two dimensions of authoring"}
diagram: matrix
rows:
  - Semantics
  - Presentation
columns:
  - DOCX
  - PPTX
```

## Design principles {#atlas-pillars-topic}

The architecture balances maintainable sources, native presentation resources and repeatable authoring.

```diagramforge {#atlas-pillars caption="Design principles"}
diagram: pillars
pillars:
  - title: Content
    segments:
      - Semantic Markdown
      - Stable IDs
  - title: Presentation
    segments:
      - Native templates
      - Editable output
  - title: Workflow
    segments:
      - Explicit commands
      - Strict checks
```

## Foundation and delivery {#atlas-pyramid-topic}

Content and templates are the foundation; build authors the artifacts, and the final use includes review and optional DOCX finalization and delivery.

```diagramforge {#atlas-pyramid caption="Foundation and delivery"}
diagram: pyramid
levels:
  - Use
  - Build
  - Sources and templates
```

## Workspace resources {#atlas-radial-topic}

The workspace connects authoring content, layout resources, values and local graphics.

```diagramforge {#atlas-radial caption="Workspace resources"}
diagram: radial
center: Workspace
items:
  - Markdown
  - Templates
  - Values
  - Diagrams
```

## First-use workflow {#atlas-snake-topic}

A prepared workspace can be checked and built immediately; review the authored artifacts before choosing a DOCX renderer.

```diagramforge {#atlas-snake caption="First-use workflow"}
diagram: snake
title: First-use workflow
steps:
  - Init: Create workspace
  - Check: Validate inputs
  - Build: Author artifacts
```

## Command responsibilities {#atlas-tablist-topic}

Commands intentionally separate validation, authoring and delivery.

```diagramforge {#atlas-tablist caption="Command responsibilities"}
diagram: tablist
title: Command responsibilities
categories:
  - title: Check
    items:
      - Validate sources
      - Validate templates
  - title: Build
    items:
      - Author DOCX
      - Author PPTX
  - title: Render
    items:
      - Finalize DOCX
      - Update fields
  - title: Publish
    items:
      - Deliver finalized DOCX
```

## Content and presentation {#atlas-target-topic}

The rings are conceptual layers around semantic content, not a quantitative measure of importance.

```diagramforge {#atlas-target caption="Content and presentation"}
diagram: target
center: Content
rings:
  - Delivery
  - Native artifacts
  - Template presentation
```

## Example workspace structure {#atlas-tree-topic}

The tree highlights the three principal authoring directories in the proposed example workspace, not a requirement for every YADG project. The root also contains YADG.md, images and themes.

```diagramforge {#atlas-tree caption="Example workspace structure"}
diagram: tree
tree:
  Workspace
    chapters
    slides
    YadgTemplates
```

## Hypothetical workspace preview {#atlas-wireframe-topic}

A small UI concept demonstrates wireframe syntax. YADG itself remains a command-line tool.

```diagramforge {#atlas-wireframe caption="Hypothetical workspace preview"}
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

## Three paths to native SVG {#atlas-native-graphics-topic}

Character-grid geometry, DiagramForge descriptions and native graphics directives are three independent sources for validated static SVG figures. The authored Office document and deck remain native and editable around those pictures. The bar records the atlas composition: 10 Mermaid-compatible kinds, 11 conceptual kinds and 1 wireframe kind. It does not show adoption or performance. The ten original native-graphics directives illustrated here are not diagram families; waterfall and timeline are additional native leaves.
```graphic {#atlas-native-graphics caption="Three paths to native SVG and native Office artifacts"}
version: 1

::: stack {width=720 padding=12 gap=40}
  ::: text {style=accent}
    # Three paths to native SVG
    Static vector figures within editable Office publications
  :::
  ::: row {gap=14}
    ::: card {#grid-path}
      ### Character grid

      Typed boxes and arrows

      `diagram`

      ::: spacer {grow=1}
      :::

      **Authored geometry**
    :::
    ::: card {#forge-path}
      ### DiagramForge

      Native semantic layout

      `diagramforge`

      **22 atlas kinds**

      ::: bar {max=22 segments="10:accent,11:updated,1:muted" height=12}
      :::

      10 syntax · 11 conceptual · 1 wireframe

      ::: spacer {grow=1}
      :::

      **Computed layout**
    :::
    ::: card {#native-path style=accent}
      ### Native graphics

      Markdown, data and cards

      `graphic`

      **10 directives**

      Explicit tracks, anchors and connections

      ::: spacer {grow=1}
      :::

      **Authored composition**
    :::
  :::
  ::: card {#svg-boundary style=accent icon=document-text}
    ## Shared SVG boundary

    Passive vector pictures · no external diagram executable

    Validated before native Office embedding.
  :::
  ::: row {gap=18}
    ::: card {#word weight=1}
      ## DOCX

      Native document text, captions and references

      | Operation | Result |
      |---|---|
      | Build | `YadgPreWords` |
      | Render | `YadgWords` |
      | Writer PDF | `YadgPdfs` |
      | Publish | Explicit destination |

      ::: spacer {grow=1}
      :::

      ---

      **Finalization is optional**
    :::
    ::: card {#slides weight=1.5}
      ## PPTX

      Editable text, tables and picture regions

      | Operation | Result |
      |---|---|
      | Build | `YadgPresentations` |
      | Review | Editable deck |

      SVG artwork remains a picture.

      ::: spacer {grow=1}
      :::

      ---

      **No DOCX renderer required**
    :::
  :::
:::

junction combine {x=forge-path.bottom y="forge-path.bottom svg-boundary.top"}
connect grid-path.bottom -> combine {end-marker=none}
connect forge-path.bottom -> combine {end-marker=none}
connect native-path.bottom -> combine {end-marker=none}
connect combine -> svg-boundary.top {style=accent route=straight}
junction split {x=svg-boundary.bottom y="svg-boundary.bottom word.top"}
connect svg-boundary.bottom -> split {end-marker=none}
connect split -> word.top
connect split -> slides.top
```
