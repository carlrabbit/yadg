# Native graphics v1 — primitives

**Status:** M0024 target contract, subject to milestone acceptance; not implemented. Read the [binding design corrections](native-graphics-corrections.md) for refined rules; they supersede conflicting wording here. Historical rationale remains in docs/research/.

## Accepted icon scope and rationale

Owner decision: Heroicons only, appropriate original copyright and license notices, no custom icon support. Accept standalone icon, card-heading convenience and inline icon (including table cell) capabilities, theme-controlled color/size, known vector geometry. No icon fonts, online lookups, external downloads at runtime or additional icon packs in initial implementation. Future custom assets belong to a separate passive SVG visual primitive (deferred); do not introduce a custom icon folder/provider/plugin mechanism now.

Observed at YADG planning baseline a39b8384bb50e1da05f73960a070423cad06197c: eng/diagramforge-pin.json pins DiagramForge cbb84ee62df8c9680a6d1b597d388b18c7b6e862. The pinned [HeroiconsProvider](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/HeroiconsProvider.cs) is public and lazily loads the [embedded JSON resource](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/IconData/heroicons.json); parsed resource has 44 keys, 17,776 characters, case-insensitive provider dictionary and 24x24 viewBox. [DiagramIcon](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge/Models/DiagramIcon.cs) exposes Pack, Name, ViewBox, SvgContent. [Pack project](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/DiagramForge.Icons.Heroicons.csproj) targets net10.0 and references core and build-time MinVer; package includes DiagramForge LICENSE, not evidence that original upstream Heroicons notice is carried. Yadg.Core project references only DiagramForge core; current adapter does not explicitly register pack. Core also contains five built-in architecture icons; these remain existing DiagramForge behavior, not additional icon collection in new DSL.

Owner clarified 2026-12-06: Graphics must not rely on DiagramForge. Its icon data is imported directly from original upstream Heroicons v2.2.0 commit 0435d4ca364a608cc75e2f8683d374e55abbae26 (324 outline assets); independent name-to-path lookup, no provider/assembly reference, no fork update or shared resource format. Prior inspection of DiagramForge is historical evidence only. Preserve original Tailwind Labs copyright and MIT license in source, packaged tool and nonvisible SVG metadata; no custom icon mechanism. See [resource preparation](../../eng/graphics/README.md) for exact file manifest, license and offline importer. The implementer retrieved and verified all 324 source assets; initial import exposed the `bold.svg` default butt cap. Planner refined unpublished resource schema v1 and importer to retain exact path `d` plus effective `strokeLinecap` per path. Complete import accepted at f372a47c: all 324 icons, 337 paths, exact pinned inventory and original MIT notice. See resource preparation for independent sample review and reported full-source comparison. No runtime change or new dependency.

### Deferred alternatives

| Pack | Evidence and possible future value | Disposition |
|---|---|---|
| [Lucide](https://lucide.dev/icons/) | Broad consistent outline set, [license](https://github.com/lucide-icons/lucide/blob/main/LICENSE) ISC plus MIT for listed Feather-derived icons | Research candidate only; revisit if Heroicons lacks material concepts, verify chosen revision and applicable notices |
| [Tabler Icons](https://tabler.io/icons) | Broad technical outline set, [repository and MIT license](https://github.com/tabler/tabler-icons) | Research candidate only, same conditions |
| Custom SVG graphics | User-specific artwork, company logos, bespoke symbols | Future separate primitive; no custom icon registry, directory or external import for v1 |

## Icon contract

Use upstream 24px outline names such as circle-stack (database), server, document-text, calculator, building-library, banknotes, arrow-path, check-circle, exclamation-triangle. Bare canonical names; exact lower-kebab names at DSL boundary and independent case-sensitive lookup. No pack prefix needed with one pack.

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

Standalone icon: empty-body leaf with positive requested square size (default 24), normal slot alignment, grid placement, ID and side anchors on arranged square. It is not stretched/distorted by a larger slot. Width/height are not separately authored in initial icon contract; size is the fixed requested dimension, included in intrinsic min/preferred width and height; ancestors grow under normal recovery if necessary. Row allocation treats its requested size as fixed width; align=start/center/end determines position, stretch falls back to centered square. Default inherits base text color; local color and stroke-width (icon coordinate units at 24x24, default 1.5) and named icon style may override; no arbitrary fill or path edit. Source path geometry stays unchanged, scale uniformly and use theme color. Normalize the selected 24-unit outline asset to geometry contained in [0,24] on both axes at import (verify asset coordinates/paint bounds, no unsafe raw XML). For render, emit each recorded path cap (`round` or `butt`) and round joins, and reserve half resolved stroke width on every edge by scaling the icon's 24-unit coordinate system to the inner size: scale = requestedSize/(24+strokeWidth), translate by scale*strokeWidth/2 on both axes. Outer stroke stays in measured square assuming geometry within viewBox. If an asset exceeds that assumption, use a visible placeholder with warning; do not mutate pinned data; do not clip. Use only prepared pinned path data (`d`, `strokeLinecap`), emit typed passive path elements with concrete resolved color and recorded cap, no untrusted raw fragment passthrough. Safe XML parsing belongs to the offline importer. Existing final SVG safety rules still apply. Unknown icon: warn and render visible neutral placeholder square/question mark preserving resolved size and nearby text. Invalid recognized presentation parameters warn and use the applicable resolved fallback; never silently drop icon or substitute a different semantic icon. Icon-only figures still should have meaningful caption or text; icons do not infer semantic meaning.

Theme additions to consolidate: icon default size 24, strokeWidth 1.5, inlineSizeEm 1, inherited color; icon target patch fields color, strokeWidth, size (standalone default); card icon presence/name structural authored only, never automatic based on role. See consolidated grammar for exact attribute and parser boundary, including inline icons in measured chunks. This is a fixed geometry leaf, not a new layout engine.

## Agreed final primitive scope — shape and bar

Owner accepted both additions on 2026-12-06. Ten directive kinds are the v1 design boundary; no more specialized primitives without an identified reference need. The following rules define the v1 target contract.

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

Use an outer bounding rectangle (W,H), stroke width s (zero if stroke none), centered similar shape drawn on bounds reduced by s with round joins, so stroke stays within outer bounds. Compute conservative centered inscription rectangle within the stroke-centerline shape: multiply its width/height by factors (ellipse/circle 1/sqrt(2),1/sqrt(2); diamond 1/2,1/2; hexagon 1/2,1). Then subtract 2s and symmetric padding (scalar, or two values vertical/horizontal), clamped to nonnegative text area. This is intentionally conservative; derive required outer width by inverting the same equation, and height likewise after wrapping. Geometry: ellipse axes half the stroke-centerline bounds; diamond vertices at four cardinal midpoints; hexagon horizontal top/bottom edges from quarter to three-quarter width, points centered left/right. No rotation or custom paths. For circle use same factor as ellipse with equal dimensions. Radius does not apply. Text is centered in safe rectangle; grow instead of clip/shrink. Stroke and fill resolved from theme. Empty shapes still measure finite positive size under the stroke floor in design corrections.

Implicit top/bottom/left/right use actual cardinal boundary (outer nominal silhouette); named anchor offset/align-to uses its ordinary axis coordinate, then intersects the corresponding half of the nominal shape boundary, not the bounding-box corner. Keep cardinal outward normal as routing direction. Projection/clamping uses actual outer bounds; at extreme positions, shared corner contacts allowed. For ellipse use y=centerY±(H/2)*sqrt(1-((x-centerX)/(W/2))^2) and symmetric x formula; diamond/hexagon use piecewise linear interpolation. Tiny stroke/round-join deviations from nominal boundary are accepted approximations. Protect bounding rectangle conservatively in routing. No additional geometry solver.

### Bars

```markdown
::: bar {value=600 max=800 height=12 style=accent}
:::
::: bar {max=640 segments="600:accent,40:updated" height=20}
:::
```

Empty body, exactly one value or segments, required max. All finite invariant-decimal values. Segments comma-separated value:style pairs; ordered, nonnegative, style must be a named bar role (unknown style uses default color with warning). Allow repeated styles; zero value segments paint no width. Max strictly positive. A bar is one measured outer track with ordinary width/height, alignment, grid placement, ID and side anchors; no segment anchors or text in segment. Default natural height is the resolved theme height (12 by default), subject to bounds; vertical alignment defaults to start, horizontal to stretch. Minimum width 48, preferred width 160 unless explicit width. See binding corrections for fixed height and explicit stretch. No padding, radius, border, axis, labels, auto-scale, stacking beyond the supplied ordered values. Explicit height is track height. Use normalized cumulative fractions and finite checks in binding corrections. Single bar starts at left; multiple segments accumulate fractions, leaving unfilled track for unused capacity. Common comparison scales/widths are authored, not inferred. Adjacent labels and legends use existing text/layout; no automatic domain values or unit interpretation. Color and track-color are resolved via theme; segment role changes fill only, not track or size. Source fill and track-color may be opaque hex or palette reference. Single bar style controls fill/track defaults; segment style overrides individual fills. Do not silently clamp negative values or overflows: for max<=0, negative value/segment, or normalized total > 1+1e-9 per binding corrections, render a visible text fallback instead of a proportional track, preserving all authored numeric values and scale (e.g. "Out of range: 700 / 640" or "Out of range: 600 + 80 / 640"). Warn; use ordinary base text sizing and growth to fit, retain element ID and anchors on fallback rectangle. No misleading saturated ratio, invented scale or omission. Nonfinite/unparseable numbers and missing/ambiguous data attributes remain semantic source errors. Normal bars keep labels authored separately; for segments use explicit legend, not color alone.

### Theme additions

Shape default fill=$surface, stroke=$border, strokeWidth=1, padding=8, inherited base text; same card semantic fills/strokes for accent/positive/updated/negative/error (text color inherited). Bar defaults fill=$accent, trackColor=$subtle, height=12; role fill palette accent/positive/updated/negative (error same negative), muted=$border, summary=$connector. Theme can patch shape paint/text/padding and bar fill/trackColor/height; not shape kind, circle size, data or max. Shape local style/fill/stroke/stroke-width/padding/font-role/font-size/font-weight/font-style/color; bar local style/fill/track-color and structural sizing. Resolve defaults before measurement. Built-in palettes share geometry. Preserve earlier warning policy. No new dedicated badge, timeline or annotation primitive.
