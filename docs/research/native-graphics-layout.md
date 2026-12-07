# Design exploration — Graphics composition and layout v1

Status: proposed design decisions for owner review, 2026-12-06. Extends the [grammar draft](native-graphics-grammar.md) and [research](native-graphics.md). This is not an implemented renderer, active specification, or ready milestone. The numeric examples are arithmetic design checks, not rendered fixtures.

## Purpose and invariants

The author owns topology: tree structure, ordering, tracks, placement, spans, local identities and connections. The renderer owns geometry: text measurement, wrapping, size allocation, alignment and final coordinates. Graph topology must never move elements. The model is Office-independent and remains passive, static, SVG-oriented and offline. Preserve all authored content; no invisible truncation, automatic font reduction, automatic wrapping of a row into another row, implicit overlay, or hidden graph-layout pass. Owner decision (2026-12-06): recoverable presentation deviations are warnings in normal mode, not blockers. The planner often cannot render drafts before handoff; return useful review graphics rather than force another authoring roundtrip. Layout intent is preserved when feasible; documented recovery may relax sizes, never semantic topology.

The original seven directives cover the initial reference graphics; owner approved icon, shape and bar as the remaining three v1 leaves. See [primitive design](native-graphics-primitives.md) for their sizing, data and recovery rules.

## Element vocabulary

| Element | Responsibility | Children/content |
|---|---|---|
| stack | Vertical composition | Supported Markdown blocks and directives |
| row | Horizontal composition | Directives only |
| grid | Explicit two-dimensional composition | Directives only |
| card | Styled stack, not a fixed field schema | Same as stack |
| text | Identified/styled rich text block | Markdown headings, paragraphs, lists, dividers; no directives or tables |
| table | Identified/styled rectangular table | Exactly one Markdown pipe table |
| spacer | Reserved invisible space and optional anchor target | Empty |
| icon | Fixed-square Heroicons leaf | Empty |
| shape | Measured nonrectangular symbol | Empty or one inline-rich paragraph |
| bar | Measured proportional track | Empty |

Plain Markdown paragraphs, headings, lists, tables and dividers in a stack/card become the corresponding internal leaves in source order. No independent document-table IDs or captions inside the graphic. A `text` or `table` wrapper allows an ID, positioning and local style. All four container kinds may nest each other. Row/grid children must be explicit directives. A card is equivalent to a stack with the card presentation role; any layout container may receive a supported background, stroke and padding so visible groups do not require a separate group directive.

Properties are a two-column table with a suitable style; metrics are styled headings/text. Header/footer, annotations, legends and badges can be composed using ordinary primitives and named styles. Do not encode financial or workflow semantics into the layout engine. A future shorthand must expand to the same composition model. Rectangles are already possible using styled containers; simple shapes and proportional bars are measured leaves, not a general chart or drawing engine. Arbitrary shapes, overlays and absolute canvases remain deferred. Junctions/waypoints will be designed in the connections pass; an invisible spacer is not a new domain node.

## Geometry and attribute semantics

All dimensions are finite logical SVG units, with the origin at top left and positive y down. Root width is a positive requested value, default 720; root height is content-driven unless explicitly fixed. Requested fixed dimensions are honored when feasible and expanded with a warning when necessary to preserve content. No percentage dimensions, viewport units, arbitrary expressions or pixel coordinates are needed. Percent offsets for named anchors are a separate connection concept. Final document fitting belongs to existing YADG placement; the graphic is not re-laid out for each DOCX/PPTX region.

Use outer-box sizing (including padding and border); padding is measured inward from the inner border. Include measured border thickness in the content inset on each side. Draw the stroke fully inside the outer rectangle. Define:
- outer bounds: layout allocation/visible box, used for ordinary anchors;
- content bounds: outer bounds minus border and padding;
- slot: parent-allocated rectangle, potentially larger than a child's arranged box.

Dimensions and spacing are not fonts or physical document units. Use full-precision floating point in layout; round only at SVG serialization with a documented precision that preserves clearance and dimensions. Never distribute integer rounding errors between columns while measuring.

| Attribute | Meaning and applicability |
|---|---|
| width, height | positive fixed outer dimension or auto/omitted. Fixed values are exact in the normal allocation; they may expand only under the documented content-preserving recovery policy. Root width cannot be auto. |
| min-width, max-width, min-height, max-height | positive bounds on outer size; a contradictory maximum or fixed size is relaxed with a warning in favor of a sufficient minimum. Invalid/nonfinite dimension syntax is still an error. |
| padding | nonnegative scalar, or quoted 2/4 values (vertical horizontal; top right bottom left). |
| gap | nonnegative separation between consecutive children or adjacent grid tracks; no outer gap. |
| row-gap, column-gap | grid only; override gap independently. |
| align | horizontal slot alignment: start, center, end, stretch. |
| valign | vertical slot alignment: start, center, end, stretch. |
| row, column, span, row-span | direct grid children only; positive 1-based positions and counts. |
| weight | direct row children only; positive fractional share; incompatible with fixed width. |
| grow | direct stack/card spacer only; positive share of spare height; incompatible with fixed height. |
| columns, rows | grid track declarations; columns also allowed on table, with different default as below. |
| style, fill, stroke, color, font-size | presentation overrides where applicable, resolved before measurement. |

Padding is supported on visible and invisible layout containers, text/table wrappers; spacer is unpainted and has no padding/style. Gap is for layout containers, not text/table/spacer. Grid and row default horizontal and vertical alignment stretch; stack/card default horizontal stretch, with natural height per child. Leaf text alignment inside a box is a distinct presentation property (e.g. text-align), not slot alignment. Tables use Markdown column alignment. Defaults for padding, gap and appearance are theme-owned, except an unstyled layout container must not introduce a visible fill/border, and spacer is invisible. Theme styles do not assign positions, dimensions or identities; typography and spacing can affect measured geometry. See the [theme design](native-graphics-theme.md) for default values, inherited text properties, per-kind presentation vocabulary and provisional exact typography sizing. Consolidate full per-kind validation in the final grammar.

## Measurement model

Use a width-first Measure/Arrange pipeline:
1. Parse and validate tree, IDs, styles, placement and constraints; resolve inherited typography before sizing.
2. Measure intrinsic widths bottom-up. Minimum is the smallest outer width that permits all content with legal line breaks (including decoration); preferred is the natural unwrapped width of the widest line/child composition with explicit hard breaks. For a container, aggregate children's intrinsic widths according to its layout and spans; a conservative intrinsic bound must not imply text disappears. See consolidated grammar and theme for precomputed font metrics, whitespace, line breaking and icon-aware line sizing. Explicit constraints contribute to intrinsic sizes; preferred is clamped by max where wrapping allows. If a max contradicts the measured minimum, relax it with a warning.
3. Allocate widths top-down according to the layout rules below. Measure actual heights for those widths, including all wrapping. No height-to-width dependency, content reflow across grid cells or font-size change to squeeze content.
4. Allocate heights bottom-up/top-down as necessary; arrange each element in its slot, then resolve anchors and route connections from final geometry. No connection participates in measuring the tree.
5. Check bounds and emit SVG.

Internal implementation may use multiple passes and cached measurements within one render. No persisted cache or general constraint solver is required. Separate intrinsic widths from width-constrained heights; do not measure text once at infinite width and reuse that height at a narrower width.

For an auto-sized child, stretch uses the available slot up to its effective max; start/center/end use natural preferred size capped by the available slot and effective max, but never below minimum. A fixed size or max-capped stretch size retains its effective size; leftover space is at the end for stretch/start, evenly split for center, at start for end. A child in a natural-height stack slot does not stretch vertically merely because its parent has extra space. A requested slot narrower than minimum or shorter than measured content triggers the recovery below before arrangement. Grow the containing tracks/ancestors as necessary; do not extend a child over its siblings. Explicit constraints may leave deliberate unused space. Root expands with a warning when a requested dimension is insufficient; an omitted automatic height grows normally without warning. Check final actual rendered text bounds when supported by the selected metrics approach.

### Intrinsic composition widths

To make nested measurement reproducible, derive intrinsic width requirements using the same track rules as actual allocation:

- For stack/card, take the maximum child outer minimum and maximum child outer preferred width separately, then add horizontal insets.
- For row and grid, use the fixed/auto/fr width allocation described below, but solve for the required total fractional-track space rather than assuming a known outer width. The fixed and auto track sizes are already determined; auto tracks use preferred singleton widths. For a child's span, let K be the sum of its covered fixed/auto track widths and internal gaps, F the sum of its covered fractional weights, and T the sum of all fractional weights in the parent. Its required share of total fractional space is max(0, requiredOuterWidth - K) * T / F when F > 0. Take the maximum requirement across children, once using their minimum widths, once using their preferred widths. Add all fixed/auto widths, all column gaps and parent insets. When F=0, a minimum width greater than K is resolved by growing the covered non-fr tracks as specified under recovery before computing fractional-space requirements; preferred width above K simply wraps and does not expand the track. Row is the one-row, no-span case of this calculation. Empty fr tracks still participate in T.
- For a default adaptive table, intrinsic minimum/preferred are the sum of corresponding column sizes plus table frame insets. For explicit table tracks use the grid calculation with cell-column measurements as singleton evidence.
- Apply explicit element dimensions and min/max to the resulting outer requirements. Fixed width contributes to the requested minimum but expands if smaller than the intrinsic minimum; a preferred width may be capped without loss if minimum fits. For auto size, increase minimum to an explicit min-width and clamp preferred into the effective allowed range; relax an explicit maximum below minimum. Report each actual requested constraint relaxation with a warning. A parent slot below intrinsic minimum grows rather than revising the declared fractional ratios.

Arithmetic example: three tracks "100 2fr 1fr", gap 10, no insets. A child in the second track needs minimum 180; it requires 180*3/2=270 total fractional space. A child in the third needs 120; requires 120*3/1=360. A spanning child across tracks 1–2 needs 350; K=110, F=2, T=3; requires 360. Intrinsic minimum width = 100+20+360=480; actual track widths at 480 are 100,240,120. No iterative constraint solver is needed for this restricted model. The real text metrics and line-breaking policy remain to be selected.

## Stack and card

- Each child occupies the parent content width as a slot and its measured outer height after applying width and height constraints.
- Natural height = vertical insets + sum of measured child heights + gap times number of child boundaries.
- When parent/grid/row allocates a taller box, the natural sequence remains top-aligned. Spare height remains below content unless a direct spacer has grow.
- A grow spacer has natural height zero (or its explicit min-height); distribute remaining height among grow spacers proportional to grow, honoring max-height by redistributing surplus to remaining eligible spacers. If all capped, unused height remains at bottom. Gap still separates spacer from neighboring children, even at zero height. A non-growing spacer can have explicit height; otherwise zero. No negative gaps.
- The intended footer technique is a growing spacer before footer content. This keeps totals aligned across unequal cards without a special footer or fixed-size card content schema.

Example: a 200-unit content-height card has three children of measured heights 40, 100, 20, and a growing spacer before the last child. Gap is 8. Required height = 40+100+0+20+3*8 = 184. Spacer becomes 16. Last child ends at 200. If content height is requested as 170, expand to 184, with a warning; the grow spacer remains zero. Never compress text.

## Row: a restricted one-row grid

Row is a convenience composition: one track per child in source order. Every child with fixed width receives that width. Each remaining child receives a positive share (weight, default 1) of remaining content width after fixed widths and gaps. Width omitted or auto has the same meaning here; use a grid with auto tracks for natural-width columns. No implicit wrap. Weights do not override a fixed width, min/max or content-fit constraint. Slot width is determined by the track; an auto child's max-width can make its arranged box smaller, but does not redistribute track width. If a child's minimum exceeds its slot, grow the row and its ancestors while preserving weight ratios; for an insufficient fixed-width child grow that track. Report the relaxed authored constraints, so the author can change weights or width if desired.

Natural row height is the maximum measured child height. All children receive a slot of the final content height and may stretch or align as above. If a requested fixed row height is below that maximum, expand it with a warning. A row inside a taller grid slot may stretch vertically and align its children without changing their width.

Example: width 720, horizontal padding 16 each, gap 24, children weight 1 and 2, no stroke. Available tracks = 720-32-24 = 664. Slots are 221 1/3 and 442 2/3. If first child min-width is 240, fractional space must be at least 720, so the effective row width becomes 776 with a warning (720 + 32 + 24). Preserve the 1:2 ratio.

## Grid

### Placement

`columns=3` means three 1fr tracks. A quoted list may contain positive fixed numbers, auto, and positive nfr tokens. `rows` is optional; when absent, infer row count from occupied cells and use auto tracks. An explicit row list defines exact row count; gaps and empty cells are intentional. In v1, fractional row tracks require an explicit fixed height on the grid itself, not just a finite ancestor slot. This avoids cyclic sizing when measuring an auto-height parent.

Two mutually exclusive placement modes:
- Implicit: start at cell (1,1); place each child at the first fitting free rectangle at or after the row-major cursor; advance the cursor past that child's starting cell. Never backfill earlier holes or move earlier elements. Grow inferred rows as needed.
- Explicit: every child supplies both row and column; spans default to 1. Reject mixed modes, incomplete coordinates, out-of-range columns or explicit rows, overlaps including spans, and nonpositive spans.

Reserve route corridors using unoccupied explicit cells or spacer elements. A spanning slot includes the intervening gaps. The layout renderer does not discover a corridor from connector topology.

### Width allocation

Use a deliberately predictable track algorithm, not CSS Grid parity:
1. Subtract horizontal insets and all column gaps from the finite outer width.
2. Allocate fixed tracks at their requested sizes, expanded only when required by the recovery algorithm.
3. For each auto track, allocate the maximum preferred outer width of its non-spanning children (including explicit size/min/max); no such child means zero. An authored empty corridor should normally be a positive fixed or fractional track. Auto tracks do not silently shrink. To wrap a natural-width label inside a bounded region, use a fixed/fr track or explicit maximum.
4. Divide remaining width among fractional tracks in exact proportion to their weights. Precompute the necessary minimum fractional space using the intrinsic-width algorithm; grow the containing width if the requested space is insufficient. If no fractions, unused width remains at the end.
5. For every child, verify its effective slot (including internal spanned gaps) satisfies intrinsic minimum and effective constraints, then measure at its arranged width. A column-spanning child consumes the tracks; only an insufficient minimum triggers the documented growth recovery. Do not silently rebalance proportional tracks or move cells. This is intentionally more limited than general CSS intrinsic spanning algorithms.

This gives source-controlled proportions even when values change, which is crucial for comparable generation graphics. Auto tracks may grow when content changes; authors who want stable comparisons should choose explicit widths/fractions.

Worked example: width 760, no insets, columns "2fr 1fr", gap 36. Available tracks 724. Left = 482 2/3, right = 241 1/3, starts x=0 and x=518 2/3. A full-span child has width 760, not 724. Its content need not change the source-card widths. A rates card's midpoint is x=639 1/3; a named anchor on a full-width card at 83% is approximately x=630.8, so a small orthogonal jog is expected unless an exact aligned anchor is authored. Relative anchor alignment will be evaluated in the connection pass.

Mixed example: width 720, horizontal padding 16 each, columns "120 auto 2fr 1fr", column gap 16, auto preference 100. Available tracks = 720-32-48=640; remaining after fixed/auto=420; widths 120,100,280,140. A child spanning columns 2–3 gets 100+16+280=396. Minimum width 400 requires another 4 units in the 2fr track and 2 units in the 1fr track: effective width 726, track widths 120,100,284,142; warn about root growth. Cell membership and track ratios are unchanged.

### Height allocation

Measure each child at its actual width before computing rows.
- Fixed rows start at their requested height and expand for content only under recovery.
- Auto rows start at max measured outer height of non-row-spanning children in that row, or zero.
- For row-spanning children whose span contains auto/fixed rows but no fractional rows: compute deficit = child measured height minus sum of covered row heights and internal row gaps. If positive, distribute it equally among covered auto rows. If none are auto, distribute the deficit equally among the covered fixed rows, warning about each relaxed authored track constraint. Process in source order; increases are monotone and never invalidate a satisfied minimum. This intentionally does not promise a globally smallest grid height.
- With explicit fixed height, subtract vertical insets and gaps, effective fixed and auto row heights; compute minimum total fractional height from all children spanning any fractional rows using the same weighted formula as widths. Expand requested grid height if necessary and warn. Distribute remaining height among fr rows by exact weight. Do not enlarge auto rows for a span involving fr rows. With no fr rows, unused vertical space remains at bottom.
- Auto-height grid uses sum of allocated row heights plus gaps/insets. When stretched in a taller slot, extra height remains at bottom unless explicitly allocated by declared fr tracks. Stretch within each cell applies to child bounds, not to the track algorithm.

Worked example: three auto rows have baseline heights 60, 40, 30 and row gap 10. A child spanning rows 2–3 needs 110. Its slot initially 40+10+30=80; add 15 to each auto row. Heights become 60,55,45; total content height 180. If row 2 is fixed at 40, only row 3 grows to 60. If both are fixed, grow both by 15 and warn. A spanned child remains within its assigned area.

Fixed-height example: height 320, vertical padding 16 each, row gap 12, rows "80 1fr 2fr". Remaining tracks after insets/gaps/fixed = 320-32-24-80=184. Heights 80, 61 1/3, 122 2/3. A child spanning the last two rows has 196 units including their internal gap.

## Table width and height

A table is a first-class measured leaf, not a set of independently centered labels and not an embedded Word table. Apply supported Markdown inline formatting and column alignment, including right-aligned numeric values. Header/row/cell styles are resolved before measuring. Do not infer numeric semantics or calculate totals.

- Determine minimum and preferred width for each column as the maximum cell minimum/preferred including cell insets and relevant border space. Explicit `columns` on a table is a quoted track list with exactly the header's column count (or a count shorthand equal to that count). Use the grid width rules, with the table's cell metrics as singleton intrinsic evidence. Expand insufficient width using the recovery algorithm rather than clip.
- Default when columns omitted: content-adaptive table sizing. If available cell-track width W is below sum of minimum widths, expand the table and containing slots to that minimum and warn when this relaxes an authored constraint. Start at minimum widths. If W is between total minimum and total preferred, allocate remaining width in proportion to each column's preferred-minus-minimum slack. If W exceeds total preferred, allocate preferred widths and spread remaining width equally across columns. If all slack is zero, use the excess rule. This is a deterministic arithmetic allocation, not an iterative browser layout algorithm. Authors can choose explicit tracks for stable before/after widths. Table frame insets and measured cell padding/border are charged exactly once; adjacent cells share the chosen table-rule geometry rather than double-counting borders.
- Reflow cell text at allocated width; row height = maximum required cell height of that row. Header is a separate row. Vertically center cell contents by default, with consistent per-row/cell style choices to be specified in theme contract. Table height sums rows and any separately accounted outer frame; no automatic ellipses, dropped columns, merged-cell inference, or row splitting across figures.
- When table slot is taller than natural content, retain natural table row heights, leave surplus after last row, and use wrapper bounds separately from cell bounds. This makes later row/cell anchors possible without relying on glyph positions.

Worked example (widths include cell insets, omit outer frame for arithmetic): minima [80,70,50], preferences [160,140,100], width 300. Slack [80,70,50], total 200; excess over minima 100; widths [120,105,75]. At width 400 get [160,140,100]; at 460 get [180,160,120]; at 199 grow to 200, with widths [80,70,50] and a warning about the insufficient requested width.

## Content-preserving recovery and diagnostic policy

Owner direction, 2026-12-06: warnings by default for presentation issues, including in ordinary strict check/build. Do not require YOLO to obtain a graphic with a recoverable layout deviation. This is a new graphics-specific contract, not a change to existing DiagramForge or document failure semantics.

### Deterministic recovery

Normal sizing honors authored constraints. Only when content cannot fit:
1. Measure using the chosen font/line-breaking policy. Wrap normally; grow as required for content that cannot break. Do not silently scale typography, clip, truncate, drop rows or reorder nodes.
2. Effective minimum is at least intrinsic minimum, authored min, and any fixed requested size; a fixed dimension below required minimum expands. Relax a max below the effective minimum to that minimum. A contradictory min/max with valid positive values is recoverable; record the actual conflicting request and resolution.
3. For each axis, establish fixed/auto tracks (including non-spanning minimum requirements). Process spans with no fractional tracks in source order. Resolve positive deficit by equally growing covered auto tracks if any, otherwise covered fixed tracks. For columns, auto tracks begin at preferred sizes of singleton children; for rows, at measured heights. Then compute required fractional space using the intrinsic formula for children covering fractional tracks, preserving all authored weight ratios. Fixed tracks remain at their effective sizes. This is a deterministic monotonic sizing calculation; no repeated arbitrary relayout or graph-layout solver.
4. Propagate effective minimum through enclosing containers and expand the requested root/ancestor dimensions as necessary. Widths are solved before measuring heights. Warn for overridden fixed/max sizes and requested root expansion, not every ordinary propagation or auto-sized row. Fractional ratio preservation is preferred over forcing an impossible canvas size. Positions, element order, spans, endpoint identities and graph topology do not change; geometric coordinates necessarily do.
5. If a named presentation style is unknown, fall back to the built-in/inherited applicable style and warn; preserve text and explicit valid local overrides. An out-of-range table row/cell presentation selector is skipped with a warning (never choose a different target). Duplicate/conflicting style selectors remain invalid in the draft; selector semantics and theme resolution will be refined with the style contract.
6. Report visual issues discovered after arrangement (e.g. connector crossing unrelated content, label collision, insufficient physical readability) as nonblocking warnings when source identity and safe output remain intact. Do not silently reroute or hide connections. See the [connection design](native-graphics-connections.md) for proposed bounded routing and label placement/recovery. If a layout is imperfect, the renderer may still produce the review artifact; visible defects and any limitations should be recorded, not confused with visual approval.

### Classification

| Condition | Disposition |
|---|---|
| Ordinary wrapping, automatic content growth | Normal behavior, no warning |
| Requested dimensions/max/track too small, finite conflicting min/max | Grow/relax, warning |
| Unknown named style or nonexistent presentation selector target | Fall back/skip presentation override, warning |
| Connector or label collision, poor readability | Produce review output with warning; do not change semantic relationships |
| Duplicate IDs or anchors, unresolved connection endpoint | Error: cannot resolve authored identity/relationship without guessing |
| Ambiguous/invalid structure, overlapping explicitly occupied grid cells, unparseable/unsupported content, unknown structural directives/attributes, unsupported version | Error: cannot interpret source truthfully |
| Invalid structural/nonfinite dimension or data values, resource/geometry bounds that make safe production impossible, unsafe SVG or unexpected renderer failure | Error: cannot safely produce a truthful artifact |

The error catalog is deliberately narrow; do not elevate visual warnings into fatal errors, even in strict mode. No blanket warnings-as-errors option or mandatory author correction loop in v1. A safe, complete graphic with warnings can pass check/build. Check and build should surface the same graphics diagnostics, with stable codes, source path/line, figure and local element (where known), requested/required/effective sizes, and the actual fallback. Deduplicate propagated messages by logical issue; no additional report infrastructure is necessary if existing diagnostics can preserve this information. Output placement and commit boundaries retain the existing YADG contract; no incomplete/unsafe document artifact promotion. Fatal source interpretation still must not be silently converted into omitted graphic content. Consider a future visible placeholder policy separately if genuinely useful.

The goal is to deliver useful artifacts without forcing the planner to fix every visual issue before seeing the result. A warning is not visual acceptance. Use representative native render review at intended document scale when it matters, but do not make manual correction of every warning a renderer precondition.

## Applying to the reference graphics

- Credit contract: one spanning header card containing a row or grid with metric and properties; two equal-width stretch cards with natural tables; insert grow spacers before totals so footer baselines align. Add rows to interest table: both row heights/anchors adjust automatically.
- Interest workflow: explicit grid positions, rates card above an intentionally empty cell, full-span downstream cards. Fixed/fr tracks preserve the asymmetric composition; actual table width adaptive. Named anchors/edge labels resolved after layout. Layout must not make the empty cell disappear or rearrange the second source.
- Revision comparison: stack of two-column cards, adaptive Markdown table with styled rows/cells, then a second grid. For recurring side-by-side comparisons, choose explicit column tracks where widths must stay identical even after value changes.

These are reasoning checks, not measured output. The [connection design](native-graphics-connections.md) now proposes relative anchors and waypoints, junctions, table-row/cell endpoints, labels and collision diagnostics. Next settle typography/measurement, theme schema, complete directive parsing and reference SVGs before preparing a ready milestone. No new product authority, dependency or implementation is introduced here.
