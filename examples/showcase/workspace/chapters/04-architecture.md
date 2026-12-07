# Architecture {#architecture}

The authoring path uses a shared semantic model to represent input blocks and inline content. DOCX and PPTX authoring consume the relevant semantics while retaining their separate native output contracts. DiagramForge is an embedded producer of SVG figures, not a document renderer. Native graphics is an independent producer of data-bearing illustrations; it shares the passive SVG embedding boundary, not DiagramForge's parser or layout engine.

The [component view](#authoring-boundary), also numbered as [@authoring-boundary], shows the principal authoring boundaries. Core owns shared semantics, the DiagramForge adapter, character-grid rendering and native graphics; document and presentation authoring produce their respective Office packages.

```diagramforge {#authoring-boundary caption="Authoring component boundaries"}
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

## Authoring is independent of finalization

```diagram {#text-authoring caption="Explicit text-grid workspace containment"}
┌──────────────────┐
│ Workspace        │
│ ┌──────────────┐ │
│ │   Sources    │ │
│ └──────────────┘ │
└──────────────────┘
```

The character-grid illustration above deliberately fixes the position of its nested rectangles and labels. The same geometry is used in the diagram chapter to contrast explicit identification with auto-detection; the layout is typed in the source, not selected by a semantic graph engine.

A successful build produces authored native documents. DOCX finalization subsequently uses a real Word or LibreOffice renderer to update fields, indexes and other renderer-dependent results. Editable presentations do not need that DOCX rendering step.

Publication is a separate filesystem delivery operation for finalized DOCX. It does not re-read Markdown or render diagrams.

## Semantic identities and output

A stable heading, figure or table identifier names an object in the semantic source. It is not a public Word bookmark name. Native fields and bookmarks are artifact mechanics generated from the source and selected template.

The class diagram in the atlas illustrates a small part of this model. A YadgDocument contains references to YadgSection records; each section has a heading. The figure and table collections remain distinct semantic resources. This allows physical placement to change without requiring authors to type a new figure number.
