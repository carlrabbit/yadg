# Diagram atlas {#diagram-atlas}

These examples show the native diagram descriptions embedded in ordinary YADG source. Each figure uses one of the pinned DiagramForge parser kinds. Diagrams explain real authoring concepts rather than benchmarking YADG. The wireframe illustrates an interface concept, not a product feature.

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

A workspace brings together semantic sources, template resources, configuration and derived results.

```diagramforge {#atlas-mindmap caption="Workspace concepts"}
mindmap
  root((YADG))
    Sources
      Markdown
      Images
    Templates
      DOCX
      PPTX
    Configuration
      Values
      Themes
    Outputs
```

## Shared and format-specific authoring {#atlas-venn-topic}

Both formats support semantic text, tables and diagrams; native Word references and slide regions remain format-specific.

```diagramforge {#atlas-venn caption="Shared and format-specific authoring"}
venn-beta
  title "Shared authoring"
  set A["DOCX"]
    text References["SEQ and REF"]
  set B["PPTX"]
    text Regions["Slide regions"]
  union A,B["Shared"]
    text Content["Markdown"]
  style A fill:#C7D9E7, stroke:#142C46, fill-opacity:0.35
  style B fill:#B4DCD7, stroke:#147D85, fill-opacity:0.35
  style A,B color:#142C46
```

## Conceptual document lifecycle {#atlas-state-topic}

This is an explanatory model of the DOCX artifact states, not an implementation state machine. Editing requires rebuilding before finalization.

```diagramforge {#atlas-state caption="Conceptual document lifecycle"}
stateDiagram-v2
  [*] --> Source
  Source --> Authored : build
  Authored --> Finalized : render
  Finalized --> Published : publish
  Authored --> Source : edit
  Finalized --> Source : edit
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
  participant C as CLI
  participant A as Authoring
  participant R as Renderer
  U->>C: build
  C->>A: Author inputs
  A-->>C: DOCX and PPTX
  C-->>U: Result
  U->>C: render
  C->>R: Authored DOCX
  R-->>U: Finalized result
```

## Capability evolution {#atlas-timeline-topic}

Milestone identifiers identify development phases, not release dates or version numbers.

```diagramforge {#atlas-timeline caption="Capability evolution"}
timeline
  title Capability evolution
  M0001-M0004 : DOCX and references
  M0005-M0010 : Finalization and native templates
  M0014-M0017 : Text diagrams and Markdown
  M0018-M0020 : PowerPoint and shared SVG
  M0021 : Embedded DiagramForge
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
  y-axis "Layouts" 0 --> 8
  bar [7, 1, 5, 3]
```

## Selected semantic model types {#atlas-class-topic}

The model includes YadgDocument, YadgSection, YadgHeading, YadgTable and YadgFigure. The associations below summarize record properties, not inheritance or a complete UML model.

```diagramforge {#atlas-class caption="Selected semantic model types"}
classDiagram
  direction LR
  YadgDocument "1" --> "*" YadgSection : References
  YadgDocument "1" --> "*" YadgTable : Tables
  YadgDocument "1" --> "*" YadgFigure : Figures
  YadgSection "1" --> "1" YadgHeading : Heading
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

This conceptual funnel represents successive processing boundaries, not measured volumes or conversion rates.

```diagramforge {#atlas-funnel caption="From inputs to deliverables"}
diagram: funnel
stages:
  - Workspace inputs
  - Checked content
  - Authored artifacts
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

Content and templates are the foundation; authoring precedes optional DOCX finalization and delivery.

```diagramforge {#atlas-pyramid caption="Foundation and delivery"}
diagram: pyramid
levels:
  - Delivery
  - Finalization
  - Authoring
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
  - Inspect: Review results
  - Render: Finalize DOCX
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

The tree illustrates the proposed example workspace, not a requirement for every YADG project.

```diagramforge {#atlas-tree caption="Example workspace structure"}
diagram: tree
tree:
  Workspace
    YADG.md
    chapters
    slides
    images
    themes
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
