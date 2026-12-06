# Design exploration — Graphics visual primitives

Status: 2026-12-06. Icon direction accepted by owner; specific integration/geometry rules below remain proposals to consolidate. Other primitive candidates are not yet selected. Research, not an implementation contract or ready milestone. See [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme](native-graphics-theme.md).

## Accepted icon scope and rationale

Owner decision: Heroicons only, appropriate original copyright and license notices, no custom icon support. Accept standalone icon, card-heading convenience and inline icon (including table cell) capabilities, theme-controlled color/size, known vector geometry. No icon fonts, online lookups, external downloads at runtime or additional icon packs in initial implementation. Future custom assets belong to a separate passive SVG visual primitive (deferred); do not introduce a custom icon folder/provider/plugin mechanism now.

Observed at YADG planning baseline a39b8384bb50e1da05f73960a070423cad06197c: eng/diagramforge-pin.json pins DiagramForge cbb84ee62df8c9680a6d1b597d388b18c7b6e862. The pinned [HeroiconsProvider](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/HeroiconsProvider.cs) is public and lazily loads the [embedded JSON resource](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/IconData/heroicons.json); parsed resource has 44 keys, 17,776 characters, case-insensitive provider dictionary and 24x24 viewBox. [DiagramIcon](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge/Models/DiagramIcon.cs) exposes Pack, Name, ViewBox, SvgContent. [Pack project](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge.Icons.Heroicons/DiagramForge.Icons.Heroicons.csproj) targets net10.0 and references core and build-time MinVer; package includes DiagramForge LICENSE, not evidence that original upstream Heroicons notice is carried. Yadg.Core project references only DiagramForge core; current adapter does not explicitly register pack. Core also contains five built-in architecture icons; these remain existing DiagramForge behavior, not additional icon collection in new DSL.

Preferred integration: expand pinned fork's existing Heroicons provider to complete selected upstream 24x24 outline set, share single embedded resource and public provider with Graphics rather than duplicate data. Follow existing fork/pin workflow for any change; don't track upstream main. Establish exact upstream release/revision, verify import and stable upstream names, retain applicable notices in source, pack and YADG distribution and address generated SVG redistribution (preserve license/copyright as nonvisible metadata for icon-bearing SVG where appropriate; confirm existing SVG validator and embedding support). [Upstream MIT license](https://github.com/tailwindlabs/heroicons/blob/master/LICENSE), [outline source](https://github.com/tailwindlabs/heroicons/tree/master/optimized/24/outline). Include actual original license verbatim for selected source, not a generic MIT assertion or just DiagramForge's notice. No requirement for visible credit in every diagram. The selected upstream version, normalization/import script and concrete notice packaging still need to be planned. Existing 44 icons are not proof of completeness or exact upstream provenance. No fork change, resource import, package change, runtime test or license-file addition has been performed by this research pass.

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

Standalone icon: empty-body leaf with positive requested square size (default 24), normal slot alignment, grid placement, ID and side anchors on arranged square. It is not stretched/distorted by a larger slot. Width/height are not separately authored in initial icon contract; size is the fixed requested dimension, included in intrinsic min/preferred width and height; ancestors grow under normal recovery if necessary. Row allocation treats its requested size as fixed width; align=start/center/end determines position, stretch falls back to centered square. Default inherits base text color; local color and stroke-width (icon coordinate units at 24x24, default 1.5) and named icon style may override; no arbitrary fill or path edit. Source path geometry stays unchanged, scale uniformly and use theme color. Preserve stroke bounds within measured square (include half-stroke overhang at icon edges using conservative fixed inset or precomputed bounds at consolidation). Only safe provider shapes/attributes; parse with safe XML, emit normalized passive geometry, replace currentColor with concrete resolved color, no untrusted raw fragment passthrough. Existing final SVG safety rules still apply. Unknown icon or invalid recognized presentation parameter: warn and render visible neutral placeholder square/question mark preserving requested size and nearby text; never silently drop icon or substitute a different semantic icon. Icon-only figures still should have meaningful caption or text; icons do not infer semantic meaning.

Theme additions to consolidate: icon default size 24, strokeWidth 1.5, inlineSizeEm 1, inherited color; icon target patch fields color, strokeWidth, size (standalone default); card icon presence/name structural authored only, never automatic based on role. Exact per-target allowed attributes, parser and extent calculation must be finalized before implementation. This is a fixed geometry leaf, not a new layout engine.

## Other primitives — proposals for owner review

Favor a small set of new capabilities, not a collection of specialized diagram renderers. Each primitive should be a measured leaf or an explicit use of existing layout. Preserve explicit information, no graph auto-layout or hidden data transformations.

### 1. Basic geometric shapes

Candidate `shape` leaf for simple symbolic elements: ellipse/circle, diamond, optionally hexagon, with optional short Markdown text. Rectangles/rounded rectangles already covered by card or decorated text; no need to duplicate them unless a uniform shape syntax improves authoring. Example:

```markdown
::: shape {#valid kind=diamond width=180 height=96 style=accent}
  Valid?
:::
```

Useful for decision/state markers and small symbols in mixed rich-content graphics. Shape has ordinary outer-box sizing, explicit four side anchors at true cardinal boundary points, no arbitrary path/rotation/freeform coordinate system. Content must fit a conservative inscribed rectangle (not entire shape bounding box), grow with warning instead of clipping. For diamond use centered box half outer width/height; ellipse inscribed centered rectangle width/height 1/sqrt(2) of inner dimensions; exact stroke/padding and natural/fixed sizing interactions need design before adoption. Keep to a short text leaf rather than arbitrary tables/nested content within nonrectangular shapes. For standalone unlabeled symbol body may be empty; meaningful information belongs in nearby text/label. Dedicated shape candidate is not yet a binding vocabulary addition.

### 2. Quantitative horizontal bars

A compact measured `bar` leaf expresses proportional length, useful inside dashboard cards and comparison rows. Proposal:

```markdown
::: bar {value=600 max=640 style=accent height=12}
:::
```

This fills 600/640 = 93.75% of a common track. Author supplies units/label using ordinary adjacent text; renderer must not infer percentage from nearby labels. Values finite and nonnegative; max strictly positive. Common explicit max and same arranged track width required for comparisons; author owns scale. Do not silently clamp an out-of-range value or draw a misleading ratio; preserve visible numeric value and issue warning with explicit overflow treatment (e.g. overflow mark plus original value), design exact policy before adoption. Negative/signed bars and axes, auto scales, pie charts, plot legends not in this candidate. Segment stacks could be later small extension of same bar model if concrete use requires; avoid separate chart DSL now. Proposed bar role styles supply foreground and track colors, height and padding only; data and domain meaning never from theme. No implicit calculation of collateral values, deltas or other financial numbers beyond drawing ratio supplied by author.

Example motivation: collateral limit 640 BT, allocated 600 BT, remaining 40 BT, each from authored example. A pair of horizontal bars using common 800 BT scale can depict valuation vs eligible/allocated; keep numeric labels and distinguish quantities explicitly. Do not infer collateral eligibility, haircut or funds availability. A comparative bar within table cell may require a new inline/block content model and is not included in the initial leaf proposal; row/grid composition already provides adjacent labels and values.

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

### Deferred explicitly

General charts (axes, scales, series, legends, signed/stacked data), automatic date axes, arbitrary drawing canvas/overlays, freeform paths, SVG asset primitive, custom icon packs, bitmap images, interactive widgets, external data binding and computed business values are not initial primitive requirements. Revisit only when concrete reference graphics justify capability. Reference samples should include actual data and meaningful distinctions, not gratuitous visual complexity. The baseline implementer should not invent geometry or numerical error policy; if shapes/bars accepted, planner finalizes their rules before ready milestone.

## Status

Owner-approved icon scope, proposed single shared provider integration and specific icon syntax/defaults; other primitives are options for review. No change to product authority or existing DiagramForge behavior. Next decide shapes/bars scope, consolidate grammar and theme fields, construct exact reference SVGs and preview/integration plan. No runtime font/graphics/icon library dependency added.
