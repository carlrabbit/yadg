# Design exploration — Graphics connections v1

Status: proposed design for owner review, not implemented or rendered. 2026-12-06. Companion to [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md) and [research](native-graphics.md). Numeric coordinates and examples are design checks, not measured output.

## Purpose and invariants

Connect rich content, not just anonymous boxes: contracts to legs, workflow inputs to named ports, and actual table records/cells to related data. Keep composition and relationships independent. Resolve connections only after content-preserving layout recovery, never use edge topology to move or resize nodes. Select deterministic local paths, not a general graph layout or obstacle-routing optimizer. Recoverable visual defects are warnings in strict and YOLO; preserve explicit relationships and deliver reviewable SVG.

## Model and declarations

A graphic contains a composition tree, named anchors, geometric points, and directed connection segments. The declared graph is the set of connections, including explicit junction endpoints; it is not inferred from coordinates. No domain semantics are inferred from arrows, colors or names.

The following declarations are top-level whole lines after the root container closes. Forward references are allowed. Validate identities and references before routing; resolve against final arranged geometry. Use existing local ASCII identifier syntax; identifiers and key matches are case-sensitive.

```text
declaration = anchor | waypoint | junction | connection ;
anchor = "anchor", element-id "." anchor-id, attributes ;
waypoint = "waypoint", point-id, attributes ;
junction = "junction", point-id, attributes ;
connection = "connect", endpoint, "->", endpoint, [ attributes ] ;
element-anchor = element-id "." anchor-name ;
endpoint = element-anchor | junction-id ;
```

Element, point (waypoint/junction) and optional connection IDs share one graphic-local namespace. Anchor IDs are scoped to their element; cannot shadow implicit side anchors. Junction references are bare IDs; waypoints cannot be endpoints. Neither refers to a workspace figure. Duplicate names, missing targets and dependency cycles are errors, not guessed relationships. An explicit connection remains one independent edge; a junction and its explicit incident edges can form a shared trunk. Source order provides stable diagnostic and paint ordering, not graph traversal semantics.

## 1. Element anchors and ports

Each identified arranged element, including nested containers and table/text wrappers, exposes four implicit anchors: top, bottom, left, right. These are midpoints of actual outer bounds, not pre-recovery dimensions or the entire parent slot. The side defines the outward normal (top = up, right = right, bottom = down, left = left). Spacers may supply anchors without visible paint; their bounds need not be nonzero in both axes.

```text
anchor combine.contracts {side=top offset=25%}
anchor combine.rates {side=top offset=75% mark=dot label="rates"}
connect contracts.bottom -> combine.contracts
connect rates.bottom -> combine.rates
```

| Anchor attribute | Proposed semantics |
|---|---|
| side | required: top/right/bottom/left |
| offset | 0–100%, default 50%; left-to-right for top/bottom, top-to-bottom for left/right |
| align-to | instead of offset: project referenced element anchor's coordinate onto this side, using x for top/bottom, y for left/right |
| mark | none (default) or dot; marker stays attached to actual anchor |
| label | optional literal single-line visible port name; never inferred from ID |
| style | optional applicable named visual role |

Offset and align-to are mutually exclusive. align-to may reference an implicit or named anchor of any element, not a point or edge. Resolve finite acyclic dependencies after arrangement. If the projection is outside the chosen side, clamp to nearest endpoint and warn with requested/effective position; do not move element or switch sides. Explicit invalid offsets outside 0–100% are invalid source. Side normal is retained even at corners. Coincident anchors do not become one semantic anchor.

Prefer align-to over approximate percentages when connecting source cards to a full-span downstream card. It maintains exact alignment after changes in grid proportions or padding:

```text
anchor combine.contracts {side=top align-to=expand.bottom}
anchor combine.rates {side=top align-to=rates.bottom}
connect expand.bottom -> combine.contracts
connect rates.bottom -> combine.rates
```

At reference B's nominal width 760 and tracks 2fr 1fr with gap 36, no outer insets, left and right centers are 241 1/3 and 639 1/3. Both projected anchors land on the corresponding x values exactly. Recovered dimensions change all anchor positions consistently.

## 2. Anchors on structured table content

A table wrapper with an ID allows named anchors on individual rows and cells. Address actual arranged row/cell rectangles, excluding wrapper padding and unused surplus height. Use the same side, offset, align-to, mark and label semantics as ordinary anchors. The selected rectangle supplies anchor position and normal.

```text
anchor inputs.k002 {row=2 side=right}
anchor outputs.k002 {key-column=1 key="K002/Q1" side=left}
anchor outputs.k002-amount {key-column=1 key="K002/Q1" column=3 side=right}
connect inputs.k002 -> outputs.k002 {style=updated}
```

Selection rules:
- With no row/key selection, anchor belongs to the whole table wrapper.
- row=N selects 1-based data row N; row=header selects header explicitly. Header is not data row 1.
- Alternatively key-column=N and key="literal" select exactly one data row by case-sensitive ordinal equality against displayed plain text of the specified cell, after trimming outer whitespace. Derive text from supported inline Markdown AST (decoded literal content, emphasis delimiters removed, inline code text retained, inline icons omitted from key text, soft/hard breaks normalized to one space); no locale/numeric conversion, Unicode normalization, substring matching or regex. Both key attributes required together; mutually exclusive with row.
- Optional column=N (1-based) selects one cell in chosen row. Without column the row rectangle spans all actual table columns. column without row/key is invalid. No selector attributes on non-table elements.
- Missing/out-of-range row/cell, no matching key or multiple matching keys are errors because this is an endpoint, not merely a presentation selector. Do not silently attach to a neighboring row. An invalid styling selector remains a warning per layout contract.
- Key selection supports stable references when rows are inserted/reordered. Ordinal selection remains useful for small fixed examples; the renderer never infers business keys.

All four sides allowed. Prefer row.left/right or outside edge of an outermost cell to avoid crossing unrelated cells. Interior cell endpoints may traverse neighboring cells; this is a visual collision, not a license to attach at table boundary instead. Explicit markup of interior endpoints stays meaningful and warnings identify affected cells.

## 3. Relative points, junctions and waypoints

A waypoint is an invisible intermediate routing point. A junction is an explicit shared endpoint, optionally marked with a dot. Neither participates in layout, reserves space or creates a card. Reserve free space using layout gaps, empty cells or spacers. All point coordinates are computed after anchor resolution.

```text
junction split {x=contract.bottom y="contract.bottom interest.top"}
waypoint bend-a {x=route-space.right y=source.bottom dy=16}
waypoint bend-b {x=route-space.right y=target.top dy=-16}
connect contract.bottom -> split
connect split -> interest.top
connect split -> principal.top
connect source.bottom -> target.top {via="bend-a bend-b"}
```

| Point attribute | Meaning |
|---|---|
| x, y | required: one element-anchor reference, or two whitespace-separated element-anchor references in a quoted value |
| dx, dy | optional signed finite logical-unit offset, default zero |
| mark | junction only: dot (default), none |
| style | junction only: named visual role |

A single reference projects its coordinate onto the requested axis. Two references take the arithmetic midpoint of their coordinates on that axis. Then add dx/dy. Example: contract.bottom at (360,140), interest.top at (171,176); split is (360,158). On growth to bottom y=164 and child top y=200 it becomes (360,182), preserving the gap midpoint. This is a fixed coordinate selection operation, not a general expression language. Point attributes reference element anchors only, never another point or edge; no recursive evaluation or absolute canvas in v1.

via is an ordered, whitespace-separated list of waypoint IDs (quote if multiple). A straight edge with via produces a straight-segment polyline, an orthogonal edge honors each waypoint in order. Never ignore, reorder or relocate authored waypoints to avoid collision. A junction must be connected as an endpoint, not via; a crossing or passing through the same coordinate never implicitly creates a junction.

Default target marker is an arrow for an element endpoint, none for a junction. Explicit marker attributes override. A shared trunk therefore needs only three connections for a two-way split. Branch merging, fan-in, and relationship networks work with the same model. Junction dot communicates intentional branching; crossings do not acquire a dot. If an unrelated line passes through a junction mark, warn rather than infer an incident edge.

## 4. Connection attributes

| Attribute | Proposed values and defaults |
|---|---|
| #id | optional stable local ID for diagnostic targeting; otherwise identify by endpoints and source line |
| route | orthogonal (default), straight |
| via | ordered waypoint IDs; omitted means no intermediate points |
| line | solid (default), dashed, dotted |
| start-marker | none (default), arrow, open-arrow, diamond, open-diamond, circle |
| end-marker | same values, default arrow at element / none at junction |
| label | optional literal single-line text |
| label-at | 0–100% of rendered polyline arc length, default 50% |
| label-side | left or right relative to direction of travel, default left |
| label-offset | nonnegative logical units; distance from line to label bounds, theme default |
| style | optional applicable named connection role |
| stroke, stroke-width, color, font-size | bounded local line/label presentation overrides, resolved before routing |

Use one connection per line. Arrow direction is source to target; start marker points outward from path start and end marker along arrival direction. Marker geometry must not hide endpoint or shorten visible connection incorrectly. Straight and orthogonal routes have sharp corners in v1. No Bezier, bundling algorithm, arbitrary path syntax, arrowhead SVG injection or automatic reverse edge. Earlier draft start-arrow/end-arrow terminology is superseded by start-marker/end-marker (not a published compatibility surface). See the [theme design](native-graphics-theme.md) for proposed marker sizes, trimming, short-segment recovery and paint defaults.

## 5. Deterministic local routing

### Straight

Join source, explicit waypoints and target in declaration order. Remove adjacent duplicate points and same-direction collinear intermediate vertices (preserve passage through authored points); do not remove reversals. Straight mode does not enforce perpendicular departure/arrival. If segment penetrates endpoint rectangle instead of departing/arriving from selected side, warn. Do not silently switch to orthogonal.

### Orthogonal

Resolve endpoints and waypoints first; honor every authored point. Use a simple bounded candidate algorithm, not a search over arbitrary scene or dynamic node movement.

1. For a route with no via, aligned endpoints with compatible normals may use a direct horizontal/vertical path (junctions impose no normal). If both endpoints have normals, direct path must leave source outward and approach target from exterior. Evaluate direct path for collisions too.
2. Otherwise attach an outward stub to every element endpoint (nominal 8 logical units, later theme/routing default). For facing parallel normals with positive separation along their normal axis, cap stub length at half that separation; junctions have no stub. With via, additionally cap a stub when first/last waypoint lies outward in its normal direction closer than nominal length. Stubs are part of path, not separate graph edges.
3. For each leg between stub tips, waypoints or junctions, enumerate bounded candidates in order: direct (if aligned), horizontal-then-vertical, vertical-then-horizontal, via midpoint x (H-V-H), via midpoint y (V-H-V). Use exact midpoint arithmetic. Candidates are orthogonal; remove duplicate vertices, merge consecutive same-direction collinear segments. Preserve passage through points. Zero-length leg is allowed; do not invent a bend. Allow reversal only as warned fallback. No automatic search for new waypoints or outer channels.
4. Choose combination minimizing, in order: number of endpoint-normal violations/reversals, number of unintended obstacle intersections, total Manhattan length, bends, stable candidate enumeration order. Bounded dynamic programming over each leg and previous last direction (at most four directions plus initial no-direction state) suffices to account for joins; do not enumerate a Cartesian product. Count intersected obstacle/segment pairs on unmerged leg geometry, consistently in every candidate; include fixed stub collisions. For no-via direct candidate compare against chosen stub route using same score. Collision-free means no intersected unrelated protected region; not a promise of globally optimal obstacle avoidance. Retain winning path if collisions remain and report warning(s). Selection of documented candidate is normal routing, not deviation from authored waypoint.
5. For coincident endpoints with no nonzero route, preserve edge with visible orthogonal loop: use source outward normal (or +x for junction), perpendicular clockwise direction, nominal 16-unit square loop returning to same point. Straight request becomes loop only as explicit warning fallback. If equal endpoint coordinates but different identities, retain both references; warn about coincident endpoints and potential visual ambiguity. Same-endpoint self-links permitted; authors can supply via for deliberate loop geometry. Never omit edge solely because endpoints coincide.

Example: source.bottom=(100,80), target.top=(180,140), no via, stubs (100,88)/(180,132). In absence of obstacles, path (100,80),(100,88),(180,88),(180,140) is a valid candidate; selection follows scoring/tie order. With source.bottom=(100,80), target.top=(100,100) aligned and unobstructed, direct vertical segment has length 20 and wins. With an unrelated obstacle across every candidate, render least-conflicting path and warn. Authored route corridor can fix it without changing semantic topology.

### Protected geometry and intersection diagnostics

Use axis-aligned arranged bounds as conservative collision geometry. Account for stroke half-width, marker and label bounds where measurable. No claim of glyph-precise collision detection.
- Visible cards and decorated containers are protected outer rectangles. Endpoint may touch selected rectangle boundary; entering its interior is a collision except endpoint marker termination. For nested endpoints strict enclosing container rectangles do not count as obstacles on that edge; otherwise internal relations could never leave a card. Other descendants remain protected.
- Unpainted layout-only containers and invisible spacers are not solid obstacles. Visible content blocks (text, table cells) are protected. A table used as row/cell endpoint permits crossing wrapper boundary, but unrelated rows/cells remain protected. Whole-table endpoint uses wrapper as solid rectangle; row endpoint uses selected row as solid rectangle, cell endpoint uses selected cell. For unrelated tables use outer bounds to avoid double counting. Avoid duplicate parent/child warnings for same unrelated decorated subtree (maximal applicable obstacle bounds). Warn for actual path entry into protected interior (including departure into endpoint's own rectangle); permitted endpoint contact is not collision.
- Edge crossings permissible; no implicit graph merge, bridge or crossover mark. Collinear overlap of distinct edges beyond common endpoint is visual ambiguity warning; author can use explicit junction trunk or separate lanes. Unrelated paths through junction dot warn. These edge-edge checks occur after independent routing, not as global router objective.
- Labels and port marks evaluated against protected content and other labels/markers; crossings of connector with unrelated labels warn. Use consistent source order to avoid nondeterministic diagnostics.

Routing cannot move, rescale or reorder composition elements. Any path or label extending outside original arranged root contributes to final visual bounds. Expand final SVG viewBox and corresponding width/height to include it (allow negative origin or translate all primitives together), warn if authored canvas bounds exceeded. No clipping and no second layout pass based on edges. Figure fitting remains external YADG behavior. Do not count ordinary in-canvas connector geometry as overflow.

## 6. Labels and paint order

Connection labels are plain literal text, not Markdown, and remain horizontal for readability. Resolve style and measure with same text metrics as composition. Locate requested arc-length fraction on final path; at vertex choose outgoing nonzero segment except at end use incoming. For unit tangent (tx,ty) in screen coordinates, left normal = (ty,-tx), right = (-ty,tx). Center label on selected point shifted along normal by label-offset plus half projected extent along normal (abs(nx)*w/2 + abs(ny)*h/2). Thus downward edge's left label appears to its right on screen. Authors may change label-at, side, offset, route. No automatic rotation, truncation or arbitrary label search.

Named port label also literal single-line text. Place its box outward from anchor along side normal by theme port-label gap (plus half projected extent), then shift along positive side tangent (right for top/bottom, down for left/right) by enough to clear dot/stroke and normal stem using its tangential half extent plus gap. It is not a semantic field in node's Markdown body. The theme draft proposes exact gaps; explicit card text can provide richer descriptions. Warn if label intersects content or another label.

Keep output readable and truthful under warnings. Paint in stable layers: container and cell backgrounds first; connection strokes next; content rules, borders and content text above them; endpoint markers/junction dots above borders; labels in their own measured positions. Optional label backing must not obscure unrelated authored text: draw backing only if rectangle does not intersect protected content; on collision keep label text visible with warning and no opaque backing. Actual visual overlap can still remain; a warning is not visual approval. No dropping labels/edges or arbitrary font shrinking. Exact SVG primitives and theme palette will be decided alongside font policy and reference SVGs.

## 7. Reference D — Record-level lineage

````markdown
```graphic {#cashflow-lineage caption="Contracts to interest cashflows"}
version: 1

::: grid {width=760 columns="1fr 1fr" gap=80}
  ::: card {#source}
    ## Input · Contracts

    Revision R12

    ::: table {#inputs columns="1fr 1fr"}
      | Contract | Nominal BT |
      |---|---:|
      | K001 | 1.000 |
      | K002 | 2.000 |
      | K003 | 500 |
    :::
  :::

  ::: card {#target}
    ## Output · Cashflows

    Generation G2

    ::: table {#outputs columns="1fr 1fr" row-styles="2:updated"}
      | Cashflow | Amount BT |
      |---|---:|
      | K001/Q1 | 10 |
      | K002/Q1 | 25 |
      | K003/Y1 | 25 |
    :::
  :::
:::

anchor inputs.k001 {key-column=1 key="K001" side=right}
anchor inputs.k002 {key-column=1 key="K002" side=right}
anchor inputs.k003 {key-column=1 key="K003" side=right}
anchor outputs.k001 {key-column=1 key="K001/Q1" side=left}
anchor outputs.k002 {key-column=1 key="K002/Q1" side=left}
anchor outputs.k003 {key-column=1 key="K003/Y1" side=left}

connect inputs.k001 -> outputs.k001
connect inputs.k002 -> outputs.k002 {style=updated}
connect inputs.k003 -> outputs.k003
```
````

Both tables have matching authored column ratios but content may wrap differently. Connections must track actual selected row even if center moves; no assumption of fixed row height. Named key selection keeps relationships stable when rows are inserted (row-styles is still ordinal presentation and must be adjusted independently if necessary). Values follow simplified G2 interest example; no claim that this is complete workflow or that renderer calculates cashflows.

## 8. Design checks and verification implications

These cases help planner refine exact reference SVGs and later define focused implementation tests, not required exhaustive matrix or separate gate for each case.

| Case | Expected discriminator |
|---|---|
| Reference A split | One trunk ends at explicit gap-midpoint junction; two independent branches start there; no inferred branch at other crossings. |
| Reference B projected ports | Source bottom and named target top share actual x even after width recovery; second source uses authored empty corridor; no topology change. |
| Reference C highlighted edge | Named visual style changes paint, not endpoint identities or data semantics. |
| Reference D inserted/reordered input row | Key-selected anchors still connect intended records; ordinal selector moves as authored; ambiguous/missing key is semantic error. |
| Explicit waypoint around unrelated box | Path passes through every waypoint in order; no edge-driven node movement; collision warnings if route insufficient. |
| Overlapping paths and labels | Preserve complete safe SVG and nonblocking diagnostics in normal mode. Crossings alone do not add junctions. |
| Unknown endpoint vs invalid presentation selector | Endpoint error; presentation fallback warning. |
| Extra route bounds | ViewBox includes outside path/marker/label, preserving composition coordinates; warning if bounds grew. |

No rendered evidence yet. Font metrics, marker sizes, styling, source parser integration, complete reference SVGs and final milestone verification remain open. Scope excludes auto graph layout, unrestricted obstacle routing, interactive editing and arbitrary expressions. Existing DiagramForge, text-diagram and YADG output contracts unchanged until agreed design is promoted into normal project authority.
