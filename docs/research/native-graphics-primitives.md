# Design exploration — Graphics visual primitives

Status: 2026-12-06. Icon, shape and bar scope accepted by owner; specific integration/geometry rules below remain proposals to consolidate. Research, not an implementation contract or ready milestone. See [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme](native-graphics-theme.md).

## Accepted icon scope and rationale

Owner decision: Heroicons only, appropriate original copyright and license notices, no custom icon support. Accept standalone icon, card-heading convenience and inline icon (including table cell) capabilities, theme-controlled color/size, known vector geometry. No icon fonts, online lookups, external downloads at runtime or additional icon packs in initial implementation. Future custom assets belong to a separate passive SVG visual primitive (deferred); do not introduce a custom icon folder/provider/plugin mechanism now.

Observed at YADG planning baseline a39b8384bb50e1da05f73960a070423cad06197c: eng/diagramforge-pin.json pins DiagramForge cbb84ee62df8c9680a6d1b597d388b18c7b6e862. The pinned [HeroiconsProvider](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/HeroiconsProvider.cs) is public and lazily loads the [embedded JSON resource](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/IconData/heroicons.json); parsed resource has 44 keys, 17,776 characters, case-insensitive provider dictionary and 24x24 viewBox. [DiagramIcon](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge/Models/DiagramIcon.cs) exposes Pack, Name, ViewBox, SvgContent. [Pack project](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/DiagramForge.Icons.Heroicons.csproj) targets net10.0 and references core and build-time MinVer; package includes DiagramForge LICENSE, not evidence that original upstream Heroicons notice is carried. Yadg.Core project references only DiagramForge core; current adapter does not explicitly register pack. Core also contains five built-in architecture icons; these remain existing DiagramForge behavior, not additional icon collection in new DSL.

Preferred integration: expand pinned fork's existing Heroicons provider to complete selected upstream 24x24 outline set, share single embedded resource and public provider with Graphics rather than duplicate data. Follow existing fork/pin workflow for any change; don't track upstream main. Establish exact upstream release/revision, verify import and stable upstream names, retain applicable notices in source, pack and YADG distribution and address generated SVG redistribution (preserve license/copyright as nonvisible metadata for icon-bearing SVG where appropriate; confirm existing SVG validator and embedding support). [Upstream MIT license](https://github.com/tailwindlabs/heroicons/blob/master/LICENSE), [outline source](https://github.com/tailwindlabs/heroicons/tree/master/optimized/24/outline). Include actual original license verbatim for selected source, not a generic MIT assertion or just DiagramForge's notice. No requirement for visible credit in every diagram. See [product integration design](native-graphics-integration.md): proposed exact Heroicons v2.2.0 commit 0435d4ca364a608cc75e2f8683d374e55abbae26, 324 outline assets, all existing 44 names present. Exact normalized import, legacy geometry provenance and concrete notice packaging still require preparation/review. Existing 44 icons are not proof of completeness or exact upstream provenance. No fork change, resource import, package change, runtime test or license-file addition has been performed by this research pass.

### Deferred alternatives

| Pack | Evidence and possible future value | Disposition |
|---|---|---|
| [Lucide](https://lucide.dev/icons/) | Broad consistent outline set, [license](https://github.com/lucide-icons/lucide/blob/main/LICENSE) ISC plus MIT for listed Feather-derived icons | Research candidate only; revisit if Heroicons lacks material concepts, verify chosen revision and applicable notices |
| [Tabler Icons](https://tabler.io/icons) | Broad technical outline set, [repository and MIT license](https://github.com/tabler/tabler-icons) | Research candidate only, same conditions |
| Custom SVG graphics | User-specific artwork, company logos, bespoke symbols | Future separate primitive; no custom icon registry, directory or external import for v1 |

## Proposed icon contract

Use upstream 24px outline names such as circle-stack (database), server, document-text, calculator, building-library, banknotes, arrow-path, check-circle, exclamation-triangle. Bare canonical names; exact lower-kebab names at DSL boundary regardless of provider case-insensitive lookup. No pack prefix needed with one pack.

```markdown
::: card {icon=circle-stack}
  ## Contract Repository

  Revision R12
:::
```

```markdown
::: icon {#repository name=circle-stack size=48 align=center}
:::
```

Inline: `:icon[check-circle]: Validated` and in table cells; token grammar recognizes only supported canonical name form, outside code spans/escaped text. A deliberately escaped marker remains literal. Do not apply across entire Markdown document or inside plain connector labels; scope graphics Markdown only. Inline icon participates in line metrics and wrapping, not a separate connection endpoint; it has no local ID. Whitespace between icon and next word is authored normally. Keep icon+following first word together when feasible. Default inline size 1em, bottom aligned to baseline plus scaled descent (so actual square fits line ascent/descent); expand line box to accommodate. Heading shorthand is equivalent to prefixing first direct heading with an inline icon, followed by space, using heading-relative sizing; if no direct heading, insert standalone icon before content and warn, no silent omission. Explicit first-heading inline icon and card icon are both authored; do not deduplicate automatically.

Standalone icon: empty-body leaf with positive requested square size (default 24), normal slot alignment, grid placement, ID and side anchors on arranged square. It is not stretched/distorted by a larger slot. Width/height are not separately authored in initial icon contract; size is the fixed requested dimension, included in intrinsic min/preferred width and height; ancestors grow under normal recovery if necessary. Row allocation treats its requested size as fixed width; align=start/center/end determines position, stretch falls back to centered square. Default inherits base text color; local color and stroke-width (icon coordinate units at 24x24, default 1.5) and named icon style may override; no arbitrary fill or path edit. Source path geometry stays unchanged, scale uniformly and use theme color. Normalize the selected 24-unit outline asset to geometry contained in [0,24] on both axes at import (verify asset coordinates/paint bounds, no unsafe raw XML). For render, use round caps/joins and reserve half resolved stroke width on every edge by scaling the icon's 24-unit coordinate system to the inner size: scale = requestedSize/(24+strokeWidth), translate by scale*strokeWidth/2 on both axes. Outer stroke stays in measured square assuming geometry within viewBox. If an asset exceeds that assumption, normalize at import or use visible placeholder with warning; do not clip. Only safe provider shapes/attributes; parse with safe XML, emit normalized passive geometry, replace currentColor with concrete resolved color, no untrusted raw fragment passthrough. Existing final SVG safety rules still apply. Unknown icon or invalid recognized presentation parameter: warn and render visible neutral placeholder square/question mark preserving requested size and nearby text; never silently drop icon or substitute a different semantic icon. Icon-only figures still should have meaningful caption or text; icons do not infer semantic meaning.

Theme additions to consolidate: icon default size 24, strokeWidth 1.5, inlineSizeEm 1, inherited color; icon target patch fields color, strokeWidth, size (standalone default); card icon presence/name structural authored only, never automatic based on role. See consolidated grammar for exact attribute and parser boundary, including inline icons in measured chunks. This is a fixed geometry leaf, not a new layout engine.

## Agreed final primitive scope — shape and bar

Owner accepted both additions on 2026-12-06. Ten directive kinds are the v1 design boundary; no more specialized primitives without an identified reference need. The following concrete rules are proposed planner decisions, to review/consolidate before handoff.

### Shapes

```markdown
::: shape {#decision kind=diamond width=180 height=96 style=accent}
  Valid?
:::
::: shape {kind=circle size=48}
  **01**
:::
```

Kind is required: circle, ellipse, diamond, hexagon. Rectangular and rounded elements already exist as decorated text/card; no duplicate kind needed. Body empty or one Markdown paragraph with supported inline text (including emphasis and icons); no nested blocks, tables or directives. Text centered horizontally and vertically. A labelled shape is a measured leaf, not a container. All shapes have ordinary local ID, grid placement, slot alignment, and style. Circle uses size (default 48) instead of width/height; fixed requested square, no stretch. Measure the natural unwrapped paragraph (hard breaks retained) first, choose diameter at least the requested size and sufficient for its inscribed text rectangle on both axes. Grow/warn on insufficient size; no width-height feedback loop. Treat its resulting square as fixed-width in row allocation. No authored min/max or weight on circle; use size and alignment. Ellipse, diamond and hexagon use ordinary width/height/min/max and weight; unlabelled default preferred/minimum 48 on both axes unless explicit size smaller. Labelled shapes derive intrinsic widths and natural height from text, including padding. For noncircle the height is measured after width allocation, width never depends on measured height.

Use an outer bounding rectangle (W,H), stroke width s (zero if stroke none), centered similar shape drawn on bounds reduced by s with round joins, so stroke stays within outer bounds. Compute conservative centered inscription rectangle within the stroke-centerline shape: multiply its width/height by factors (ellipse/circle 1/sqrt(2),1/sqrt(2); diamond 1/2,1/2; hexagon 1/2,1). Then subtract 2s and symmetric padding (scalar, or two values vertical/horizontal), clamped to nonnegative text area. This is intentionally conservative; derive required outer width by inverting the same equation, and height likewise after wrapping. Geometry: ellipse axes half the stroke-centerline bounds; diamond vertices at four cardinal midpoints; hexagon horizontal top/bottom edges from quarter to three-quarter width, points centered left/right. No rotation or custom paths. For circle use same factor as ellipse with equal dimensions. Radius does not apply. Text is centered in safe rectangle; grow instead of clip/shrink. Stroke and fill resolved from theme. Empty shapes still measure finite positive size.

Implicit top/bottom/left/right use actual cardinal boundary (outer nominal silhouette); named anchor offset/align-to uses its ordinary axis coordinate, then intersects the corresponding half of the nominal shape boundary, not the bounding-box corner. Keep cardinal outward normal as routing direction. Projection/clamping uses actual outer bounds; at extreme positions, shared corner contacts allowed. For ellipse use y=centerY±(H/2)*sqrt(1-((x-centerX)/(W/2))^2) and symmetric x formula; diamond/hexagon use piecewise linear interpolation. Tiny stroke/round-join deviations from nominal boundary are accepted approximations. Protect bounding rectangle conservatively in routing. No additional geometry solver.

### Bars

```markdown
::: bar {value=600 max=800 height=12 style=accent}
:::
::: bar {max=640 segments="600:accent,40:updated" height=20}
:::
```

Empty body, exactly one value or segments, required max. All finite invariant-decimal values. Segments comma-separated value:style pairs; ordered, nonnegative, style must be a named bar role (unknown style uses default color with warning). Allow repeated styles; zero value segments paint no width. Max strictly positive. A bar is one measured outer track with ordinary width/height, alignment, grid placement, ID and side anchors; no segment anchors or text in segment. Default height 12, minimum width 48, preferred width 160 (unless authored explicit width); default horizontal stretch. No padding, radius, border, axis, labels, auto-scale, stacking beyond the supplied ordered values. Explicit height is track height. Fill segment width = trackWidth * value/max. Single bar starts at left; multiple segments accumulate exact full-precision fractions, leaving unfilled track for unused capacity. Common comparison scales/widths are authored, not inferred. Adjacent labels and legends use existing text/layout; no automatic domain values or unit interpretation. Color and track-color are resolved via theme; segment role changes fill only, not track or size. Source fill and track-color may be opaque hex or palette reference. Single bar style controls fill/track defaults; segment style overrides individual fills. Do not silently clamp negative values or overflows: for max<=0, negative value/segment, or total>max (with numeric comparison tolerance 1e-9 * max(1,abs(max),abs(total))), render a visible text fallback instead of a proportional track, preserving all authored numeric values and scale (e.g. "Out of range: 700 / 640" or "Out of range: 600 + 80 / 640"). Warn; use ordinary base text sizing and growth to fit, retain element ID and anchors on fallback rectangle. No misleading saturated ratio, invented scale or omission. Nonfinite/unparseable numbers and missing/ambiguous data attributes remain semantic source errors. Normal bars keep labels authored separately; for segments use explicit legend, not color alone.

### Theme additions

Shape default fill=$surface, stroke=$border, strokeWidth=1, padding=8, inherited base text; same card semantic fills/strokes for accent/positive/updated/negative/error (text color inherited). Bar defaults fill=$accent, trackColor=$subtle, height=12; role fill palette accent/positive/updated/negative (error same negative), muted=$border, summary=$connector. Theme can patch shape paint/text/padding and bar fill/trackColor/height; not shape kind, circle size, data or max. Shape local style/fill/stroke/stroke-width/padding/font-role/font-size/font-weight/font-style/color; bar local style/fill/track-color and structural sizing. Resolve defaults before measurement. Built-in palettes share geometry. Preserve earlier warning policy. No new dedicated badge, timeline or annotation primitive.

## Reference graphics

See [reference design catalog](native-graphics-references/README.md) for paired complete source and manually authored SVG design targets, including collateral allocation. These are independent design artifacts, not renderer-generated golden snapshots. Review information fidelity, layout and legibility; no requirement to match exact designer coordinates. No implementation/runtime/font/icon changes yet.

### 3. Badges, callouts and annotations — compose rather than create new primitives

A styled text leaf with padding, fill, border/radius and alignment suffices for status badges, compact tags, numbered markers, callouts and captions. Add reusable named roles to theme after concrete examples, not renderer kinds for status semantics. Use existing connections for pointer/callout relationship, existing inline icon for marker, existing card/grid for richer notes. Example:

```markdown
::: text {style=updated padding="3 8" radius=10 align=start}
  **Updated**
:::
```

Current updated role applies color (not background) to text; a filled tag needs explicit fill=$updatedSurface or a new targeted badge style. No new badge parsing, status inference, floating overlay or annotation layer needed. If desired, propose dedicated reusable theme role for tag later; use ordinary style and layout.

### 4. Timelines, matrices, swimlanes and flow sequences — compose first

Ordered event cards connected through named anchors, relative waypoints and junctions in a row/grid cover qualitative timelines and process sequences. Header cells and intentional empty cells cover comparison matrices, column/row swimlanes, layered architectures. Do not pretend equal-spaced event cards represent actual date intervals; a quantitatively scaled time axis would be a distinct future capability requiring domain and tick semantics. Avoid special-case diagram types when plain grid/table/card already expresses the needed content. DiagramForge remains useful for conventional diagrams and mockups.

## Deferred explicitly

Full charts, time-scaled axes, arbitrary drawing canvas/overlays, custom SVG visual primitive, custom icon packs, bitmap images, interactive widgets, external data binding and computed business values are deferred. Compose qualitative timelines, badges and callouts. No product changes in this research.
