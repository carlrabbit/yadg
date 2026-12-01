# M0022 — Showcase design preparation

Status: planning draft, not an accepted visual design or an implementation contract. M0022 remains draft until the planner resolves the open design and verification questions and promotes binding decisions/seeds into the milestone or explicitly referenced planning artifacts. This file is a working surface for owner/planner iteration, not an instruction to the Implementer to fill gaps.

## Design brief

Create a real technical publication and companion briefing about YADG, not a feature catalogue or synthetic compatibility fixture. Native application-authored finished documents precede their derived YADG templates. The generated artifacts should resemble the independent proofs while respecting the existing grammar and native structures.

Retain the established scope: A4 report, 16:9 presentation, English, approximately 12–16 pages and 16–22 slides as adjustable targets, a cohesive technical editorial identity, all sixteen slide layouts, both diagram paths and all supported DiagramForge families with coordinated themes. The navy/teal direction is provisional, not approved artwork.

## Planner-owned design deliverables before readiness

| Deliverable | Required resolution | Status |
|---|---|---|
| Shared design system | Explicit colors, typography with locally available fallback fonts, spacing, hierarchy, contrast, diagram palette and page/slide grid | Open |
| DOCX design | Cover, front matter, ordinary chapter, table/figure/caption, code/quote and header/footer examples with dimensions, styles, native numbering and fields; distinguish dynamic from static content | Open |
| PPTX design | Representative finished slides and precise reusable geometry/formatting for all sixteen layouts, including safe region sizes and content budgets, native editable table/text roles and image containment | Open |
| Content plan | Actual history and claims checked against repository; chapter and slide outline with planned placements, assets, figure/table references and mapping to supported capabilities; representative real text | Open |
| DiagramForge plan | Actual pin capability inventory, valid theme vocabulary and representative concrete source/visual references, including readable light/dark use | Open |
| Technical seeds | Review actual Office APIs, current scripts and template contracts for difficult native operations, supply narrowly scoped snippets or assets where prose is insufficient, distinguish tested and untested portions | Open |
| Visual evaluation | Establish actual image export and inspection route and who makes the visual judgment; use planner/owner review of representative renders if baseline executor cannot inspect or judge them | Open |

Design outputs can be visual references, exact layout specifications and technical seeds. They need not be entire prebuilt product artifacts. They must be specific enough for the latest Luna or Haiku baseline to reproduce without inventing aesthetic or quality-critical technical choices. Do not equate exact pixel match to correctness. The planner owns the quality decisions and may revise designs during iteration. Do not create a new runtime design/generation subsystem.

## Native authoring evidence and constraints

Observed repository source: `eng/create-m0010-word-fixture.ps1` demonstrates Word COM creation of native sections, styles, headers/footers, tables, page fields and shapes; `eng/create-m0018-powerpoint-fixture.ps1` demonstrates native PowerPoint master/layout use, 960 × 540 pt geometry, text role samples and tables; `eng/create-m0018-impress-fixture.py` demonstrates UNO native slide creation. `tests/fixtures/m0021/word-origin-captioned.provenance.json` documents a real Word COM SEQ caption. These are starting points, not proof of high-quality design or current executor visual capability. M0021's failed Writer-native caption attempt argues against requiring a second origin or choosing Writer for difficult Word-specific fields merely for symmetry. Prefer the already demonstrated Word and PowerPoint COM route, using reusable development-time creation/derivation scripts, not runtime Office automation. Verify exact current APIs against the existing scripts and template contract; preserve the real application origin rule. Seeds must be planning-only, with their verification limits stated.

## Readiness boundary

The configured baseline is the latest Luna model or Haiku. Access to Office, image export, reading images, UI control and aesthetic judgment are distinct capabilities. The planner has not probed the executor session or established an image-feedback route. Existing application-origin fixtures and M0015/M0021 completion records support the historical native automation capability, not current visual inspection. Establish a feasible real export path (PowerPoint slide export and Word PDF/page rendering through available tooling) and planner/owner review path via Transfer before marking ready; do not assume direct desktop vision. If needed, separately authorize a narrowly scoped disposable feasibility probe on the actual executor host, with no product changes. Prior evidence can settle already demonstrated operations; do not repeat broad qualification. If a necessary operation cannot be performed through the actual environment, resolve an authorized alternate locus or adjust the design with the owner before ready. Keep the milestone draft while material design or feasibility gaps remain.

Suggested iteration order: shared visual system and representative Word/PPTX layouts, then exact layout and content mapping, diagram design, technical seed and verification review. No implementation handoff yet.
