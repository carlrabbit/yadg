# Milestone — Graphics follow-up: correctness, clearance and quantitative compositions

**ID:** M0027
**State:** draft (planning contract complete in scope; readiness conditional on baseline reconciliation and dependency write/verification prerequisites below)
**Type:** feature

## Implementation responsibility

Own delivery of the milestone as a whole. Use the condensed product intent, evidence, technical guidance and validation below to reason independently, investigate, experiment and adapt. Choose better technical approaches when evidence supports them within the actual product constraints; explain consequential choices. Continue independent work through difficulties; ask the owner only for genuinely unresolved product intent or authorization. No live planner session or vendored guide reading is required.

## Goal and target capability

Owner accepted issue #39 A1, A2, outer clearance only from B, D1 and discrete D2 on 2026-12-08. Deliver correct Word drawing identity, readable state transitions, optional final SVG breathing room, and composable waterfall and discrete event-matrix graphics. One coherent milestone, no release. Issue feedback is evidence, not implementation authority. Do not copy its suggested features indiscriminately.

## Architecture and invariants

Authority: AGENTS.md; docs/ENGINEERING.md; docs/engineering/WORKBENCH.md; docs/engineering/DIAGRAMFORGE-WORKFLOW.md; docs/specs/NATIVE-GRAPHICS.md and its linked specifications (binding corrections take precedence except explicit additions below); docs/specs/DIAGRAMFORGE.md; existing structured-content, presentation-authoring, cross-format and resilience contracts. This milestone explicitly extends native v1 grammar/theme/layout for the two leaves and inset described below; all existing sources remain compatible. Native graphics remains independent of DiagramForge. No new dependency, Office automation in authoring core, arbitrary CSS, remote assets, runtime font installation, scripts, external data, or business expression language. Existing strict/YOLO recovery, preview/build selection, cancellation, output ownership, template fitting and semantic IDs remain intact. No automatic font shrinking or clipping. New generated graphics remain passive validated SVG, not user SVG policy changes.

### A1 — drawing identity

Observed in main WordAuthoring.cs around 4153/4250: both CreateFigureParagraph (PNG/JPEG) and CreateSvgParagraph hardcode DW.DocProperties.Id=1. Allocate positive unique uint IDs scoped to output document, not process or figure type. Reserve IDs of retained template drawings across relevant Word parts (main, headers/footers and other stories containing wp:docPr); traverse actual package parts once, not relationships repeatedly. Preserve valid unique retained template IDs; assign fresh IDs to inserted drawings and cloned instances. Do not repair unrelated pre-existing template duplicates silently: distinguish them from introduced duplicates and report if encountered; preserve original template bytes. Handle occupied maximum uint without overflow by finding a free ID; fail explicitly if no ID available. A final allocation/normalization pass with identity tracking of retained originals is an alternative to allocator injection if it preserves these invariants. Do not change PIC.NonVisualDrawingProperties IDs, relationship targets, names/descriptions, bookmark/reference identity or caption fields just to repair wp:docPr. M0026 user SVG must use same boundary when integrated; PNG/JPEG and all generated SVG paths covered now. Do not alter PowerPoint IDs without evidence of a separate defect.

### A2 — DiagramForge

Observed exact pin cbb84ee62df8c9680a6d1b597d388b18c7b6e862. DiagramForgeAdapter forwards warnings and validates passive SVG, not visual layout. Fork SvgRenderer.ComputeWidth/Height largely use node/group extents; SvgStructureWriter.AppendEdge emits single-line centered italic labels at path midpoint or route-specific point; no general label bounds in canvas. DefaultLayoutEngine.PrepareNodeLabels wraps nodes only. This explains plausible clipping but overlap must be reproduced. Use exact minimal source:

```text
stateDiagram-v2
  Geladen --> Wird_entladen: Kein aktiver Updatelauf und Konsistenzprüfung
  Wird_entladen --> Entladen: Erfolgreich entladen
  Entladen --> Wird_geladen: Laden
  Wird_geladen --> Geladen: Erfolgreich geladen
```

Fix at producer boundary, not by rewriting returned XML in YADG. Recommended approach: calculate state transition geometry and measured label boxes once before serialization, including route-specific placement, conservative text width/height, marker/stroke extents; choose deterministic collision-free label positions along/near edge, reserve space via state-specific spacing/wrapping if useful, preserve arrow association and distinguish opposite transitions. Shared measurement/geometry should feed both SVG paint and viewport. Include negative extents by translated geometry or nonzero viewBox and matching background; do not merely add constant right padding or shrink text. If unavoidable collision remains, forward a concrete warning identifying affected transition(s), never silently omit or clip text. Bound candidate search; no general layout rewrite. Keep non-state diagram behavior unless a shared fix is shown necessary and protected by tests. No obligation to update to latest upstream; inspect fork/upstream relevant changes before selecting candidate. Use the existing fork workflow and exact pin alignment. Authorized planning scope includes a focused fork change; publication of fork commit requires repository write permission and operator/owner authorization for the actual target branch. Prefer reviewed fork PR targeting yadg; no force pushes, no unrelated updates. Parent pin and JSON must match actual reachable tested fork commit. No dependency release/package publication. If reproduction fails at exact pin, report actual SVG and investigate version/theme/source discrepancy, do not invent a defect; preserve other work.

### B — final canvas inset

Add optional native theme top-level canvasInset (number or array of 2/4 finite nonnegative numbers; CSS-like order: scalar all sides, 2 vertical/horizontal, 4 top/right/bottom/left), default 0 in both palettes. Add root-only canvas-inset attribute using existing padding token syntax (scalar or quoted space-separated 2/4 values); local explicit override replaces whole resolved inset. Nested use is invalid structural applicability; malformed local numeric/arity is fatal, consistent with root padding validation; invalid theme patch warns and preserves default. Never inherit or apply to children. Root width/height remain arranged dimensions, not outer SVG dimensions. After existing bounds recovery (including paths, labels, strokes, markers), compute minX-left, minY-top, maxX+right, maxY+bottom; use these in viewBox, intrinsic width/height and canvas background rectangle, including fill none. Do not move root, reroute, modify layout constraints or warn merely for requested inset. Existing overflow warnings compare original arranged root. Guard nonfinite sums; do not emit invalid SVG. Zero inset preserves previous SVG geometry (and bytes where possible). Example recovered bounds [-10,-5,760,300] interpreted minX/minY/maxX/maxY; inset [8,12,16,20] -> viewBox -30 -13 802 329; background same. Office aspect-fit remains unchanged; larger intrinsic size can shrink physical text.

### D1 — waterfall

Planner selects a native composable leaf rather than an extension of DiagramForge XY because rich surrounding text/cards, native theme and shared composition are the value. No generic chart framework. Version 1 additive. Use a single directive containing exactly one Markdown pipe table of fixed plain-text columns Label | Kind | Value, header case-sensitive; kind start, change, subtotal, end (lowercase); first start, last end, at least one change, optional subtotal between, no other start/end. Values invariant finite signed decimal (optional sign, decimal point, no thousands separators/exponent; use decimal checked accumulation and report overflow). Start/end/subtotal values are explicit absolute balances; change is signed delta. Subtotal/end must equal current running balance exactly in decimal arithmetic; subtotal does not reset balance; mismatch fatal with row/source location. Negative starts, changes, balances and zero valid. No inferred domain data, no formulas, no locale interpretation. Example:

```text
::: waterfall {#bridge unit=BT}
  | Label | Kind | Value |
  |---|---|---:|
  | Opening | start | 560 |
  | K001 | change | 10 |
  | K002 | change | 20 |
  | K003 | change | 25 |
  | F001 | change | -606 |
  | Closing | end | 9 |
:::
```

Ordinary leaf sizing/placement/id/side anchors, optional unit literal string, inherited typography/color. Reject extra data columns, missing cells, unknown kind, empty label, non-plain inline markup (ordinary escaped literal text acceptable); no silent dropping. Keep source order; labels and unit visible; no automatic title/legend (compose outside leaf). Plot vertical linear y-axis including zero and all interval endpoints. Start/subtotal/end bars span zero to absolute value; change spans previous to next; connector horizontal at running balance between successive steps, including before subtotal/end; no connector after last. Widths equal; sign shown on changes (including + for positive); preserve authored numeric precision in displayed values, no misleading minimum bar height; zero has visible tick/label at actual level. Theme palette accent for absolute, positive/negative for signed change, muted for zero, connector/rule/text for guides and labels; no domain judgment inferred from color. Built-in palettes same geometry. No custom per-record colors required; reuse existing palette overrides. Axis recommended nice 1/2/5×10^n step yielding about 4–6 intervals; expand bounds outward to tick multiples, all-zero use [-1,1], label invariant numeric values and unit. Conversion to doubles only for normalized geometry, finite and no invisible underflow for valid decimal ranges. Reserve axis tick width, top/bottom value-label space and wrapped category label height during measure. Minimum plot height 160 logical units; recommended default 220; use ordinary content-preserving growth for insufficient width/height. Use existing font metrics and wrapping; category/value labels confined to their own column lanes, value labels outside tiny bars with sufficient horizontal allocation; no collision or clipping. Width-first sizing: per-column minimum max(unbreakable category token, measured value label, 24) + 12 gap; reserve axis width from measured ticks + 12. Extra width distributed equally. At fixed height larger than natural, may extend plot; no shrinking below measured minimum. Accessible description includes original row labels, kind, value, unit. Ordinary leaf bounding-box anchors only; no per-bar port API.

Independent numerical oracle: 560 -> 570 -> 590 -> 615 -> 9, end bar 0..9; connector before removal 615, after 9. Negative crossing fixture start -5, change +8, subtotal 3, change -7, end -4; intervals [-5,3], [-4,3] and absolute bars [-5,0],[0,3],[-4,0]. No geometric distortion for small changes.

### D2 — discrete timeline

Use native composable timeline leaf; explicitly discrete categorical slots only, no calendar parsing or elapsed-time inference. Exactly one Markdown pipe table; first header Lane, remaining headers ordered unique nonempty slot labels (literal strings, no required date syntax), at least one slot and one lane. Row first cell unique nonempty lane label; remaining cells empty (no event) or one literal marker label (including "0"). Multiple events in same lane across slots supported; one marker per lane/slot in initial contract; multiple same-slot events can be authored as separate explicitly named lanes; no implicit aggregation. No identity normalization; exact case-sensitive trimmed displayed strings. Rows/columns not sorted. Source example:

```text
::: timeline {#payment-views}
  | Lane | 31.03.2027 | 05.04.2027 | 30.04.2027 |
  |---|---|---|---|
  | Contractual | +25 | | |
  | Expected | +25 | | |
  | Delayed | | | +25 |
  | Default | 0 | | |
  | Partial payments | +10 | +15 | |
:::
```

Exactly authored column count; reject excess/missing trailing cells using existing Markdig discriminator; explicit empty cells valid. Literal plain text only as waterfall. Ordinary leaf sizing, placement, ID, inherited typography; use existing palette: surface marker fill, accent border/text, connector lane rules, muted vertical guides. No inferred sign/status styling; no individual event color API required in v1. Header aligned center above each shared slot center, lane labels left, horizontal rules centered at each lane, dashed vertical guides across lanes, markers opaque surface background to mask rules. Measure label column and common slot minimum from widest unbreakable header/marker plus padding; all event slots equal width, marker width based on content plus 8 per side and no overlap with neighbor; at least 12 separation. Use measured wrapping at allocated widths for lane names, slot headings and marker labels, row heights accommodate tallest marker and lane label with >=8 vertical clearance; grow rather than shrink. Include first/last marker extents inside arranged leaf. Missing cell draws no marker; explicit zero draws a marker with text 0. No automatic chronology, interpolation, durations, continuous axis or Gantt. Accessible description records lane, slot and literal event values; ordinary leaf anchors only.

## Scope and exclusions

In scope: A1/A2/B outer inset/D1/discrete D2, shared producer integration, focused tests and direct docs. Independent work packages are implementation choices. Not in scope: M0026 repair/user SVG policy, custom spacing presets or default padding changes, C routing changes/graph helpers, proportional timeline, arbitrary charts, business arithmetic expressions, native Office chart objects, broad upstream dependency update, release/publication, broad docs synchronization, confidential LQR source/artifacts, new validation infrastructure. No caption numbering change based on cached SEQ results.

## Acceptance and material obligations

- **AC-01:** Document-scoped unique drawing IDs across raster/SVG insertion and cloned content.
- **AC-02:** Pinned DiagramForge state transition label placement, bounds and truthful diagnostics.
- **AC-03:** Opt-in native final canvas inset with unchanged default geometry.
- **AC-04:** Native waterfall leaf with signed intervals, totals and truthful quantitative axis.
- **AC-05:** Native discrete event timeline leaf with shared slots, lanes and explicit zero events.
- **AC-06:** Shared preview/check/build, deterministic passive SVG and DOCX/PPTX integration.
- **AC-07:** Focused regression checks and actual representative review artifacts.
- **DOC-01:** Update affected normative specs and direct authoring examples.
- **DOC-02:** Completion note with verification, limitations, pin and Workbench outcomes.

## Execution obligation ledger

Planner-seeded .execution/M0027.md; keep all IDs and meanings; follow existing M0024 convention to preserve local ignored ledger after removing tracked transport seed from implementation branch before clean formatter checkpoint. Do not commit mutable operational state.

## Validation

- Real DOCX authoring fixture with existing template drawing in body/header, repeated mixed PNG/JPEG and native/DiagramForge/text-grid SVG, repeated template placements and a cloned drawing if supported by existing prototype path. Inspect actual package wp:docPr values across relevant parts; count drawings, assert distinct positive IDs, preserved original valid IDs, names, references and relationship targets; compare original template hash. Include occupied uint.MaxValue test at allocation boundary; no overflow or wrap collision. Re-run after integrating M0026 user SVG path, not separate producer-specific allocator.
- Exact state reproduction at pinned fork before/after; actual SVG visual inspection, independently measure label rectangles with available existing viewer or font metrics; all labels inside viewport, no overlap for reported case, distinct reverse transition contrast, long label near left/right boundary and ordinary short state example. Check path/marker extents and actual labels, not merely positive dimensions or passive validation. If pathological overlap remains, verify real warning forwarded by adapter. Run relevant existing fork tests and parent adapter checks; compare unrelated diagram fixtures where shared geometry changes. No full diagram family × Office matrix.
- Canvas inset numeric oracle above, asymmetric/zero/custom theme/local precedence, root with outlying label and negative origin, transparent background and invalid local/theme values. Compare actual content/anchor coordinates before/after (unchanged) and final SVG dimensions/background. Light/dark geometry equal for same inset.
- Waterfall fixtures above, zero-only case, tiny change vs large total, long German labels and negative values. Independently calculate endpoints and ratios from input, inspect actual SVG coordinates, connector levels, zero baseline, tick mapping, visible exact amounts and accessible text. Reject mismatch subtotal/end, malformed/overflow values, missing/extra cells. No positive-only normalization or minimum height distortion. Compare theme geometry and narrow width expansion.
- Timeline example above, deliberately irregular date spacing, repeated/duplicate labels rejection, explicit zero vs empty, two events in distinct slots, long labels at both boundaries. Inspect shared x centers, equal spacing despite dates, lanes and label extents, exact text and absent marker distinction. Reject missing/extra cells. No automatic date sorting or proportional time.
- Use real current preview/check/build paths with one synthetic composition containing both leaves and optional inset, on both Word and PPTX fixture paths; compare embedded SVG bytes to standalone preview for same config, verify template-owned fit/aspect, caption/reference and semantic ID unchanged. Strict and YOLO both reject invalid data; existing recoverable presentation warnings unchanged. Reuse earlier integration guarantees rather than duplicate all tests.
- Produce actual rendered SVGs (state before/after, waterfall positive and negative, timeline, inset comparison), representative authored DOCX/PPTX and concise commands/results under G:/My Drive/Transfer/YADG-M0027, synthetic only. Inspect SVGs at intended physical placement; if existing desktop Office available open representative outputs, otherwise disclose native viewing limitation. Planner visual review, no new formal human gate. Run existing ./eng/validate.ps1 after final formatting; report unrelated local manifest failure separately, do not mutate unrelated evidence.

**Execution and verification feasibility:** baseline latest Luna or Haiku on existing Windows interactive developer host, documented SDK/PowerShell, existing tests and initialized submodule. M0024 and M0026 reports show local validation and artifact transfer feasible; planner checked main Word/graphics source and exact pinned fork renderer, not executable reproduction. Concrete grammar, geometry and independent oracles above constrain quality-critical design; local implementation mechanics delegated. Routine preflight verify SDK, checkout, pin, current installed Workbench hooks/skills, viewer and Transfer availability. No new provisioning. M0026 PR #37 is still open: this planning branch is based on main 71d32e7f5d7b5d157e48b23b6dd6bcfb50989da0; reconcile M0026 accepted changes before implementation, especially WordAuthoring and SVG policy, without duplicating them. Fork write route/permission and current hook field-check evidence not independently confirmed for this assignment; resolve before ready, do not assume authority from credentials. No runnable .NET/Office evidence produced by planner. State reproduction is a bounded implementation experiment, not a reason to block unrelated work.

**Important risks:** duplicate IDs hidden by Office tolerance; clip fixed without resolving overlapping labels; new inset accidentally moves nodes or alters default; chart bars normalized independently or misleading small heights; timeline incorrectly treated as proportional or missing event treated as zero; new DSL alters ordinary Markdown or producer policy; pin drift; stale review artifacts.

**Deferred to release:** installed-package qualification, broad Office/platform compatibility and publication. No release authorization here.

## Operational instructions

Follow current docs/engineering/WORKBENCH.md (extension 0.3.0). Use existing installed commands and synchronized skills; hook-first Claude/Codex native recording, check corresponding registration and prior operator live field check. No manual lifecycle/command duplication, assigned session key, launch variables, installation or activation. Report recording failure once and continue authorized product work, disclose gaps; material missing required trace evidence prevents unqualified completion. Unsupported runtime requires separately resolved manual policy. At clean agent-owned checkpoint run repository-wide dotnet autoformat normalize before final validation; inspect diff, separate mechanical changes when practical; no mandatory repeat or init/policy migration, no Hygiene/Biome. Do not commit incidental submodule changes outside authorized fork fix; follow dependency runbook. Before substantive completion or blocked handoff inspect actual attributable native session, produce sanitized attempt-specific markdown/JSON per WORKBENCH.md, transfer to G:/My Drive/Transfer/YADG-M0027. No raw database, unrelated sessions or fabricated exit; uncertainty disclosed, combined local report only if supported. No mandatory transfer on routine pause.

## Documentation and other obligations

Update directly affected normative native grammar/layout/theme/integration and user examples with exact accepted additive syntax, fallback and constraints; clarify discrete vs proportional, physical fit and theme override. Preserve previous authority except explicit additions; no broad sync. Record old/new fork pin and changed-contract evidence, not unrelated upstream history. No private LQR material in fixtures.

## Completion note

Pending implementation.
