# Architecture

## Objective

YADG separates:

```text
workspace/content semantics
-> built-in SVG production
-> Office-independent DOCX authoring
-> Office-independent PPTX authoring
-> renderer-specific finalization
-> explicit publication
```

## Authoring core

Owns workspace/front-matter discovery, Markdown parsing, semantic objects, values, references, built-in text-diagram parsing/geometry, embedded DiagramForge rendering, independent native graphics rendering, passive SVG validation and engine-independent validation.

It must not depend on Microsoft Word COM automation.

The workspace selected by the user is trusted local input. YADG does not sandbox filesystem links or require physical containment of file-link targets. Recursive Markdown discovery prunes dot directories and `YadgTemplates`, `YadgPreWords`, `YadgWords`, and `YadgPdfs` before descent, and skips linked child directories without following them. Explicit workspace and conventional-directory paths use normal operating-system file access. Figure paths still must remain lexically inside the workspace.

Markdown source heading levels remain semantic source hierarchy. Template-relative Word heading levels are an authoring concern because they depend on the concrete insertion context of each DOCX template.

## Built-in text diagrams

M0014 adds an Office-independent diagram path from fenced character grids through a primitive/connectivity model and conservative rectangle containment/occlusion to passive, self-contained SVG.

Source controls geometry. The core does not perform graph layout, infer domain node/edge semantics, or route connectors. Identified diagrams become ordinary semantic figures; auto-detected unlabeled diagrams may remain anonymous natural visual blocks without synthesized public IDs.

The internally generated SVG path does not authorize arbitrary source-file SVG figures.

## Word authoring

Owns prepared DOCX inspection/transformation through Open XML.

It creates structurally complete DOCX artifacts without requiring an Office renderer.

## PowerPoint authoring

M0018 adds a separate Office-independent PPTX authoring path. Presentation Markdown is parsed in a presentation-scoped model so repeated layout/region selectors do not enter DOCX semantic identity. Prepared PPTX prototype slides own geometry, styling, static elements and role examples. The authoring boundary clones selected prototypes and creates native editable text, picture and table objects through Open XML. It does not measure post-flight visual overflow or require an Office runtime to generate output.

M0010 makes two template-sensitive authoring concerns explicit:

1. resolve each `section`/`content` placement's existing template outline context and map emitted Markdown headings to effective Word heading levels;
2. discover supported Word text stories/containers and apply workspace value substitution consistently across them.

The semantic Markdown model remains OOXML-free and does not store template-specific effective heading levels.

Word authoring may embed the internally generated SVG product for M0014 while preserving the existing PNG/JPEG file-figure contract.

## Heading composition boundary

Heading rebasing belongs to Word authoring, not Markdown parsing.

For one selected section, Word authoring combines:

```text
selected Markdown root level
+ source descendant level delta
+ prepared-template outline context
= effective Word heading level
```

The prepared template context is resolved before placement replacement.

Generated headings from one placement do not become planning/context input to another placement.

Effective Word heading role/style and numbering validation operate on the mapped level.

## Visible-text story boundary

Workspace values remain ordinary source-controlled scalar data.

Word authoring is responsible for locating ordinary visible text in the supported story parts:

```text
main document
headers
footers
footnotes
endnotes
comments
nested text boxes / shape text
```

Each paragraph/text-container scope is processed independently so nested text boxes are not accidentally concatenated into an outer paragraph's logical text.

This is template text substitution, not semantic Markdown authoring in those stories.

## Embedded diagram engines

External content producers and the Mermaid process boundary were retired in M0021. There is no external producer, no producer configuration and no temporary producer file.

DiagramForge is an in-process, source-distributed .NET dependency built from the pinned submodule `third-party/DiagramForge` through a `ProjectReference` from `Yadg.Core`. A single shared adapter (`DiagramForgeAdapter`) renders native `diagramforge` source to passive SVG, validates the output and reports warnings and contextual failures. Both Markdown parsers keep their own ASTs and call the adapter after value resolution. Text diagrams (`diagram`, auto-detected text) remain the separate character-grid engine and are unchanged.

Generated SVG is ephemeral derived data. Word and presentation authoring embed it as a native vector picture in an identified figure or typed image region. See [specs/DIAGRAMFORGE.md](specs/DIAGRAMFORGE.md) and [engineering/DIAGRAMFORGE-WORKFLOW.md](engineering/DIAGRAMFORGE-WORKFLOW.md).

## M0019 shared authoring service boundary

Common Markdown policy interpretation, source-authored value resolution, strict/YOLO degradation classification, and structured diagnostics belong to reusable authoring services that do not depend on either Office package format or Office automation. These services may be called by the existing Word and presentation parsers without imposing a shared document/slide AST.

DOCX continues to own section-level semantics, global semantic identities, Word references/captions, story-wide template value substitution, and Word-specific figure/diagram placement. PPTX continues to own slide-scoped selectors, named typed regions, editable native slide/text/picture/table objects, and template prototype formatting. The PPTX image region consumes a validated generated DiagramForge SVG through the same embedded-SVG placement used for built-in diagrams; it does not become a Word semantic figure or a new PPTX layout.

Direct document/presentation commands resolve explicitly supplied sources/templates and optional authoring configuration without workspace discovery. Configured selected-deck commands read only needed declaration/target authoring inputs, while workspace-wide commands retain ordinary discovery and independent output result-set ownership. The existing renderer/finalization and publisher boundaries do not become part of direct authoring.

Refer to `docs/specs/CROSS-FORMAT-AUTHORING.md` for scope, configuration, source values, YOLO and direct/selected behavior.

## Renderer boundary

Renderers consume `YadgPreWords/*.docx` and produce finalized workspace artifacts.

`YadgTemplates` is user input. `YadgPreWords`, `YadgWords`, and `YadgPdfs` are YADG-owned generated artifact sets. A successful renderer replaces the complete current `YadgWords` set; LibreOffice also replaces `YadgPdfs`, while Word clears stale PDFs. Failed attempts preserve the previous finalized sets.

### LibreOffice

Existing isolated UNO renderer.

Produces finalized DOCX and its existing PDF side output.

### Microsoft Word

Windows Microsoft Word automation specialization.

Word-specific COM types/code remain isolated from authoring-core and Open XML authoring.

The full Word-enabled product is allowed to be Windows-build-specific.

## Realistic fixture boundary

Focused synthetic OpenXML tests remain useful for precise edge cases.

They are not sufficient evidence for V1 template compatibility.

M0010 adds committed binary DOCX fixtures whose origin is real Microsoft Word or LibreOffice Writer and whose application provenance/hash is recorded.

Compatibility tests copy those immutable fixture bytes into temporary workspaces; they do not recreate the template structure with OpenXML SDK during the test.

## Publication boundary

Publishing is downstream of rendering and has no Word/LibreOffice dependency.

```text
YadgWords/*.docx
       |
       | yadg publish
       v
explicit filesystem destination/*.docx
```

The publisher copies bytes; it does not open or modify Word documents.

Publication reads finalized inputs and publication destination configuration only. An explicit `--publish-path` does not read `YADG.md`; a configured destination reads only the `publish.path` portion needed for delivery. Publication never loads Markdown, templates, figures, or diagram engines.

## Dependency direction

Markdown inline link and generated-reference nodes remain renderer-neutral semantic data. The Open XML authoring boundary validates each semantic target against the actual template placements, then creates Word bookmarks/hyperlinks and updateable `REF` fields. Root workspace reference-display policy is carried with the parsed semantic document; caption labels and sequence formats still come from the selected DOCX prototype.

Semantic/core and Open XML authoring must not gain renderer-specific COM dependencies.

Renderer-specific runtime code depends inward on the common renderer contract.

Publishing depends only on workspace/finalized-artifact conventions and filesystem operations.

## Platform specialization

Windows + installed Microsoft Word is the full-product build specialization inherited from M0009.

M0010 authoritative Tier-3 compatibility additionally requires installed LibreOffice.

Where portable components can remain portable without distorting the architecture, they should.

## Trust and safety

The Word renderer processes trusted YADG-authored DOCX and owns its automation instance.

Text-diagram SVG is generated by YADG and must remain passive/self-contained with no script or external resources.

Realistic compatibility fixtures are synthetic and redistribution-safe.

The publisher does not execute content and defines no remote credential protocol.

## Template presentation and explicit resilience

Template presentation is resolved through one role/example model: contextual placement paragraphs, explicit prototypes, configured style/numbering resources, prepared table structures, placeholder run formatting, and compatibility defaults. `docs/specs/TEMPLATE-PRESENTATION.md` is authoritative; style IDs are implementation details and styles are one mechanism.

Strict validation remains default. CLI `--yolo` for check/build/render enables only the enumerated safe recoveries and visible degradation diagnostics in `docs/specs/AUTHORING-RESILIENCE.md`. It is invocation-local. Semantic identity ambiguity, malformed required configuration, lexical asset escape, and falsely claiming success remain fatal. YADG does not treat filesystem links alone as a safety violation.

## Native graphics (M0024)

M0024 adds a separate Office-independent native declarative graphics producer to the authoring core, sharing passive SVG validation and the existing vector-picture embedding boundary with DiagramForge, but not its parser, resources or routing. The accepted v1 contract is [Native graphics](specs/NATIVE-GRAPHICS.md). Existing text-grid and DiagramForge contracts remain unchanged.
