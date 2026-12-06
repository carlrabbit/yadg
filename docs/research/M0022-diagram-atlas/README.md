# M0022 diagram atlas — planning seed, iteration 03

Status: v02 source revision after successful v01 diagnostic and independent planner visual review. See [review-v01.md](review-v01.md). The v01 probe at dd5f7b07 rendered 27/27 without warnings or errors; eleven source bodies were refined afterward and need focused native rendering during the next preparation/proof pass. No Office outputs have been generated. No blanket visual approval or implementation authorization. The exact YADG gitlink and eng/diagramforge-pin.json agree on cbb84ee62df8c9680a6d1b597d388b18c7b6e862. The prior design note used the upstream ancestor; the inventory is unchanged at the actual fork pin.

This is a non-product planning directory. The atlas Markdown, four native camelCase JSON themes and the narrow diagnostic probe are seeds for design verification. They are not yet production workspace assets or an implementation authorization. The sample text/fence bodies have been checked against the pinned fork's E2E input fixtures; v01 adapted labels and relationships rendered successfully; revised v02 bodies still need focused confirmation. The class names and relations were checked against src/Yadg.Core/SemanticModel.cs; the architecture diagram is intentionally a simplified component view. The layout counts are from docs/specs/PRESENTATION-AUTHORING.md. Do not copy fixture output SVGs as proof of the adapted content.

## Source correspondence

The following fixture basenames are under tests/DiagramForge.E2ETests/Fixtures/ in the pinned fork. All source labels and teaching text here are original adaptations; the existing fixture grammar is the reference.

| Atlas ID | Fixture basename |
|---|---|
| atlas-flow | mermaid-flowchart-lr.input |
| atlas-mindmap | mermaid-mindmap.input |
| atlas-venn | mermaid-venn-two-set.input |
| atlas-state | mermaid-state.input |
| atlas-block | mermaid-block.input |
| atlas-sequence | mermaid-sequence.input |
| atlas-timeline | mermaid-timeline.input |
| atlas-architecture | mermaid-architecture.input |
| atlas-xy | mermaid-xychart.input |
| atlas-class | mermaid-class-cardinality.input |
| atlas-chevrons | conceptual-chevrons.input |
| atlas-cycle | conceptual-cycle.input |
| atlas-funnel | conceptual-funnel.input |
| atlas-matrix | conceptual-matrix.input |
| atlas-pillars | conceptual-pillars.input |
| atlas-pyramid | conceptual-pyramid.input |
| atlas-radial | conceptual-radial.input |
| atlas-snake | conceptual-snake-presentation.input |
| atlas-tablist | conceptual-tablist-cards-prism.input |
| atlas-target | conceptual-target.input |
| atlas-tree | conceptual-tree.input |
| atlas-wireframe | wireframe-form.input |

## Theme decisions

Four themes retain the approved navy/teal direction. Every key is a source-observed native Theme property using the required camelCase naming. Explicit palette and stroke colors avoid reliance on unintended defaults; gradients/shadows are off. Corporate is the default. Monochrome and presentation are user-selectable alternatives; dark is intended for suitable diagrams on a dark canvas. The Venn example intentionally owns its source-level style colors; do not assume all four themes are visually interchangeable for it. In particular do not promise dark wireframe compatibility. The actual v01 corporate wireframe is readable; retain corporate. Dark wireframe is unverified.

## Focused diagnostic on the existing Windows host

For a newly authorized run after M0022 A2, apply the milestone's Workbench session entry and exit instructions with session `YADG-M0022` and actor `diagnostic-01` (or next unused diagnostic actor; reuse on resume). Record the real probe command and outcome; stop then provide sanitized Markdown report and JSON export with the diagnostic output. No eligible product C# changes, so no Autoformat run. Do not replay or repeat an already completed diagnostic merely to obtain tracing evidence.

Use the repository's existing interactive Windows / .NET 10 environment and initialized exact submodule. The temporary console references the existing Yadg.Core project, calls DiagramForgeThemeConfiguration.LoadThemeJson and DiagramForgeAdapter.Render, and therefore exercises the real theme schema and passive SVG validation. No product source/test changes, Office automation, new installed tools, external rendering process or permanent probe infrastructure. Ordinary project restore/build only. The script creates a fresh output directory, refuses overwrite, verifies the exact gitlink and clean submodule and deletes only its owned temporary project. A failure retains partial outputs and must be reported. The code compiled and ran as supplied on the authorized Windows host at the v01 baseline; see review-v01.md. Retain the probe for diagnostic reuse only. Do not repeat the full matrix merely because examples have been refined. Fix small probe mechanics as needed without changing the product or sample semantics; record actual differences.

From the planning branch root:

```powershell
./docs/research/M0022-diagram-atlas/Run-Probe.ps1 -OutputPath 'G:\My Drive\Transfer\YADG-M0022\atlas-probe-v01'
```

Choose a new directory suffix if that path already exists. This is a separate, bounded planning diagnostic, not execution of M0022. It renders all 22 examples with corporate, three further flowchart theme variants and two native override cases; compares explicit neutral override under a dark workspace theme and no workspace theme. Total 27 render calls, not a 22-by-4 matrix. The manifest includes any native warnings. Review index.html and individual SVGs at intended report width (~162 mm) and slide size; inspect labels, arrow directions, wrapping, hierarchy and contrast. Native parse/SVG success is not a visual pass. Preserve the actual output SVGs and environment report in Transfer so the planner can review without assuming the executor has image input. If actual images are not accessible to planner, return exact output paths and any observed diagnostics, not invented visual judgments.

Do not revise YADG or DiagramForge to make the probe pass. Return concrete failures for planner resolution; local syntax corrections may be proposed with the before/after source and evidence. Once reviewed, integrate the approved source into the report/selected deck regions, avoiding duplicate figure IDs across each document/deck. The raw diagram source remains the authority, never the temporary rendered SVG. Native Office proof creation may consume the same verified SVGs as development-time assets; YADG output must render its own source normally.
