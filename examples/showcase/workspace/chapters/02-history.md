# Evolution of YADG {#history}

The development milestones describe a progression from Office-independent authoring to an integrated, mixed-format workspace. They are not release version numbers. The [repository milestone history](https://github.com/carlrabbit/yadg/blob/main/docs/MILESTONES.md) records completed capabilities and release-readiness decisions.

## A document authoring foundation

M0001–M0004 established the authoring substrate, workspace discovery, structured Markdown content and native Word caption and reference mechanics. The core creates document structure without requiring the Word application. This established a boundary that remains important: authoring creates structure; finalization evaluates layout-dependent fields.

M0005–M0010 added LibreOffice and Word finalization, configurable values, template-owned table population, explicit publication and more realistic document composition. These milestones strengthened the use of prepared Office resources rather than generic synthesized documents.

M0011 completed the 1.0 release-readiness line. Subsequent work improved onboarding, diagnostics, template inspection and authoring recovery. M0014 introduced character-grid diagrams; M0016 and M0017 extended semantic links, generated references and Markdown structures. Release-readiness decisions and actual publication are separate concerns.

## Two native output formats

M0018 introduced template-based editable PowerPoint presentations. M0019 harmonized applicable authoring policies across formats without pretending that slides and Word pages have the same structures. M0020 reused the text-grid SVG embedding path in presentations.

M0021 replaced the former external Mermaid producer with embedded DiagramForge. Native diagram descriptions now render to self-contained SVG in the authoring process, with no external diagram executable. The previously supported Mermaid fence and external producer configuration were retired.

M0024 added an independent native graphics producer for data-bearing technical illustrations, with authored layout, tables, icons, shapes, bars and explicit relationships. The current workspace illustrates this evolution. The [diagram atlas](#diagram-atlas) includes a compact milestone timeline and shows both the capabilities and the practical constraints of the pinned diagram renderer.
