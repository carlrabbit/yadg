# Native graphics v1

**Status:** Accepted M0024 v1 contract (merged PR #34).

New built-in passive SVG producer, separate from DiagramForge and character-grid text diagrams. Author owns composition, topology, content and semantic endpoints; renderer owns measured geometry and content-preserving presentation recovery. Exactly ten directive kinds. No new dependency, external data, computed values, arbitrary SVG/CSS or auto graph layout.

Read together: [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme and typography](native-graphics-theme.md), [primitives](native-graphics-primitives.md), [integration and resources](native-graphics-integration.md), and [binding design corrections](native-graphics-corrections.md). The last document supersedes conflicting earlier wording. The existing ordinary Markdown, DiagramForge, text diagrams, template placement, rendering/publishing and CLI contracts remain applicable except for explicit M0024 extensions. Historical research is not operative.

[Reference corpus](../research/native-graphics-references/README.md) contains design inputs; actual output quality must be verified, not inferred from manually authored SVGs.

## User-authored SVG figures (M0026)

Markdown may contain a passive user-authored SVG figure:

````text
```svg {#figure-id caption="Optional caption"}
<svg xmlns="http://www.w3.org/2000/svg" width="240" height="100" viewBox="0 0 240 100">...</svg>
```
````

The language is exact lowercase `svg`. The ID is required and follows the stable figure-ID grammar; the caption is optional. Metadata is read from the actual opening fence line. The body is preserved literally and is not subject to workspace value substitution or rendering. It is embedded as native SVG in DOCX and PPTX using ordinary figure placement and dimensions. PPTX uses the caption or ID as accessibility text and does not add a visible caption.

User-authored SVG is accepted only within this bounded passive subset: strict UTF-8 with optional BOM and matching XML declaration; at most 2 MiB, XML depth 64, 20,000 elements, intrinsic width/height 16,384 px each, and viewBox origin/extents at absolute values no greater than 1,000,000. DTDs, processing instructions, foreign elements/attributes, `xml:base`, styles/CSS, scripts, event handlers, links, images, animation, `foreignObject`, `use`, filters, patterns, embedded fonts, and unsupported XML are rejected without stripping or rewriting.

Allowed SVG elements are `svg` (root only), `g`, `defs`, `title`, `desc`, `rect`, `circle`, `ellipse`, `line`, `polyline`, `polygon`, `path`, `text`, `tspan`, `linearGradient`, `radialGradient`, `stop`, `clipPath`, and `marker`. Allowed unqualified attributes are `id`, `x`, `y`, `x1`, `y1`, `x2`, `y2`, `cx`, `cy`, `r`, `rx`, `ry`, `fx`, `fy`, `fr`, `width`, `height`, `viewBox`, `preserveAspectRatio`, `d`, `points`, `transform`, `fill`, `fill-opacity`, `fill-rule`, `stroke`, `stroke-width`, `stroke-opacity`, `stroke-linecap`, `stroke-linejoin`, `stroke-miterlimit`, `stroke-dasharray`, `stroke-dashoffset`, `opacity`, `font-family`, `font-size`, `font-weight`, `font-style`, `text-anchor`, `dominant-baseline`, `alignment-baseline`, `dx`, `dy`, `rotate`, `textLength`, `lengthAdjust`, `offset`, `stop-color`, `stop-opacity`, `gradientUnits`, `gradientTransform`, `spreadMethod`, `clip-path`, `clip-rule`, `clipPathUnits`, `marker-start`, `marker-mid`, `marker-end`, `markerWidth`, `markerHeight`, `markerUnits`, `refX`, `refY`, `orient`, and `overflow`. `xml:space` and `xml:lang` are the only other attributes. IDs must be unique and match `[A-Za-z_][A-Za-z0-9_.-]*`.

Attribute values reject backslashes, CSS comments, control characters, and URI schemes. Paint values are literal paint/color values or exact local `url(#ID)` references; clip and marker values are `none` or exact local references. References must resolve to the matching gradient, clipPath or marker kind, and definition references cannot be cyclic. No external resource is fetched. This subset does not change validation or accepted inputs for YADG-generated SVG producers.

An ordinary Markdown image may also refer to a local `.svg` file. Its path follows source-relative workspace containment rules and may not traverse reparse points. Its bytes are bounded, read once, validated and reused for native embedding. PPTX uses image alt text as accessible text and does not require an SVG file ID. SVG is fatal when missing or unsafe in both strict and YOLO authoring; existing PNG/JPEG recovery behavior is unchanged.
