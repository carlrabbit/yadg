# Native graphics reference designs

2026-12-06. Paired complete DSL and independently authored SVG design targets. Not actual YADG renderer output, not exact pixel golden tests. Geometry is illustrative and chosen by the planner; intended content, relationships, hierarchy, common scales and legibility are the review targets. Native renderer may produce different sizes, wrapping, routing and spacing within documented recovery. These synthetic Bibernetto examples are not product/domain authority.

| Reference | Source | Design SVG | Main design discriminator |
|---|---|---|---|
| A-contract | [Markdown](A-contract.md) | [SVG](A-contract.svg) | Nested tables, metric, explicit split, footer alignment |
| B-interest-workflow | [Markdown](B-interest-workflow.md) | [SVG](B-interest-workflow.svg) | Asymmetric tracks, projected anchors, bypass, aggregate |
| C-revision-comparison | [Markdown](C-revision-comparison.md) | [SVG](C-revision-comparison.svg) | Table highlights, change workflow |
| D-record-lineage | [Markdown](D-record-lineage.md) | [SVG](D-record-lineage.svg) | Key-selected record lineage |
| E-collateral-capacity | [Markdown](E-collateral-capacity.md) | [SVG](E-collateral-capacity.svg) | Shape, single and segmented bars, equal comparison scale, capacity check |

E includes upstream Heroicons v2.2.0 check-circle geometry and full original license in SVG metadata; see [notice](HEROICONS-LICENSE.txt). No icon pack import or production notice packaging has occurred. All sources are proposed grammar v1; no parser/render validation. SVGs are hand-composed static XML with native text, using proposed light palette. At intended placement size review actual native output later, not every glyph coordinate. Further work: refine icon-aware line layout, consolidate exact grammar/attributes, preview command/integration and scoped milestone. No new runtime or dependency.
