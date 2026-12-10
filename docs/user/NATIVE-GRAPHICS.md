# Native graphics

Use the `graphic` fence to describe a static technical illustration with real text, data and explicit layout. YADG measures the content, arranges the elements, routes the authored connections and renders a passive SVG picture. The illustration remains one picture in Word or PowerPoint; its internal text, table cells and shapes are not editable Office objects. Edit the Markdown source to change them.

Choose a [character-grid diagram](BOX-DIAGRAMS.md) for typed box geometry, [DiagramForge](MARKDOWN-AUTHORING.md#diagramforge-diagrams) for automatic semantic diagrams and mockups, or native graphics for data-bearing composition with authored layout and relationships. All three are independent built-in producers. Ordinary local PNG/JPEG images are a separate option.

## 1. Quickstart

Save the following complete fence in a Markdown file named `capacity.md`. The outer figure ID is `capacity`; `source` is a local element ID within this graphic.

````markdown
```graphic {#capacity caption="Illustrative capacity"}
version: 1

::: stack {width=520 gap=16}
  ::: card {#source style=accent icon=banknotes}
    ## Source

    **800 BT** market valuation

    :icon[check-circle]: Reviewed
  :::
  ::: bar {value=640 max=800}
  :::
  Eligible value: 640 of 800 BT
:::
```
````

From the directory containing the file:

```powershell
yadg graphics preview --source capacity.md --id capacity --output capacity.svg
```

Open the SVG in a local browser or viewer. The output is the graphic body, not its outer caption. No Office application, external diagram executable or workspace is needed.

In an initialized workspace, place the fence in an ordinary document source or a presentation image region. Run `yadg check` and `yadg build` to create Office artifacts. Preview uses the light preset unless a configuration is explicitly selected:

```powershell
yadg graphics preview --source capacity.md --workspace . --output capacity.svg
yadg graphics preview --source capacity.md --config authoring.yaml --output capacity.svg
```

These are alternatives, not successive mandatory operations. `--workspace` selects an existing workspace's `YADG.md` only; it does not discover sources or require valid templates. `--config` selects plain direct YAML. Do not combine them. Without either, preview never reads ambient YADG.md. Explicit source, config, workspace and output paths resolve from the caller's working directory; the theme path resolves relative to the selected configuration file. With one graphic fence, graphics preview needs no `--id`. With multiple fences, give the desired fence an explicit ID and select it with `--id`, or use a file containing just that fence. IDs are case-sensitive; the selected fence's body is rendered, while recognized fence metadata and ID uniqueness in that file are still checked. See [CLI behavior](COMMAND-LINE.md#preview-a-native-graphic).

## 2. Source grammar

- Use the exact lowercase label `graphic`, a required `{#figure-id}` and optionally `caption="Plain caption"` inside those braces. No other fence attributes. A figure ID starts with an ASCII letter followed by ASCII letters, digits, underscores or hyphens.
- First nonblank body line: `version: 1`. Exactly one root `stack`, `row`, `grid` or `card`. Root and declarations start in column zero.
- Open a directive with `::: kind {#id key=value}` and close with `:::` at the same indentation. Attributes are optional unless required by the kind. Exactly two ASCII spaces per structural nesting level; Markdown content starts at least two spaces inside its parent. Do not use tabs for structural indentation. A directive boundary is also a Markdown block boundary.
- One-line attributes only. Keys are lowercase kebab-case; no whitespace around `=`. Quote values containing spaces, for example `columns="2fr 1fr"`. In quoted values only escaped double quotes and backslashes are supported. Do not duplicate keys or IDs. Local element, point and optional edge IDs share a figure-local namespace; they do not name Office figures.
- Numbers are finite decimal logical SVG units with a decimal point, not locale-specific formatting, unit suffixes or exponential notation. Positive sizes, nonnegative spacing and signed point offsets have different constraints. Percentages are for anchor offsets and label positions, not element dimensions.
- Escape a literal structural `:::` prefix with a backslash. No comments, arbitrary expressions or nested graphics. Close the root explicitly before adding any relationship declarations.

### Element reference

| Directive | Body | Purpose |
|---|---|---|
| stack | Markdown and/or directives | Vertical composition |
| card | Markdown and/or directives | Styled vertical composition |
| row | Directives only | Horizontal composition |
| grid | Directives only | Two-dimensional tracks |
| text | Text Markdown blocks, no tables or children | Identified/styled rich text |
| table | Exactly one rectangular pipe table | Structured content and record anchors |
| spacer | Empty | Reserve space or absorb surplus height |
| icon | Empty | Fixed square Heroicons symbol |
| shape | Empty or one inline-rich paragraph | Circle, ellipse, diamond or hexagon |
| bar | Empty | Single or segmented proportional track |
| waterfall | Exactly one pipe table with columns Label, Kind, Value | Signed bridge from start balance through changes to subtotals and end |
| timeline | Exactly one pipe table with first header Lane and discrete slot headers | Lanes of explicit discrete events across categorical slots |

The following attribute groups describe the closed vocabulary. Keys not permitted on an element cannot be treated as arbitrary CSS or metadata.

| Group | Attributes |
|---|---|
| P — placement | row, column, span, row-span (direct grid children only); weight (eligible direct row child); align, valign |
| D — dimensions | width, height, min-width, max-width, min-height, max-height |
| B — box | fill, stroke, stroke-width, padding |
| F — text | font-role, font-size, font-weight, font-style, color |
| S — role | style |

| Kind | Allowed groups and additional keys |
|---|---|
| stack | P D B F S; gap, radius; root-only canvas-inset |
| card | P D B F S; gap, radius, icon; root-only canvas-inset |
| row | P D B F S; gap, radius; root-only canvas-inset |
| grid | P D B F S; gap, radius, row-gap, column-gap, columns (required), rows; root-only canvas-inset |
| text | P D B F S; radius, text-align |
| table | P D B F S; columns, cell-padding, rule-color, rule-width, row-styles, cell-styles |
| spacer | P D; grow |
| icon | P except weight; S; name (required), size, color, stroke-width |
| shape circle | P except weight; B F S; kind=circle, size (symmetric padding only) |
| shape ellipse/diamond/hexagon | P D B F S; kind (symmetric padding only) |
| bar | P D S; max (required), value or segments (exactly one), fill, track-color |
| waterfall | P D B F S; unit (optional literal string) |
| timeline | P D B F S; no additional keys |

Every directive may have a local ID. Placement attributes do not apply to the root. A fixed width (including fixed-square icons/circles) is incompatible with row weight. A table's columns attribute is a track list, not the grid column-count shorthand. See the [complete grammar](../specs/native-graphics-grammar.md) and [binding corrections](../specs/native-graphics-corrections.md) for exact attribute applicability and recovery rules.

**Canvas inset (root only).** The root directive may set `canvas-inset` to add breathing room around the finished figure. Use a scalar (`canvas-inset=8`) or a quoted space-separated list of two values (vertical, horizontal) or four values (top, right, bottom, left): `canvas-inset="8 12 16 20"`. The default is zero, so existing figures keep their geometry. A theme may set a default with the top-level `canvasInset` field; a local `canvas-inset` replaces the whole theme value. Nested use is an error. Malformed values are fatal, and an invalid theme value warns and keeps the default.

### Markdown inside graphics

Headings 1–3, paragraphs, strong/emphasis, inline code, soft/hard line breaks, ordered/unordered lists (one paragraph per item plus optional nested lists), thematic breaks, rectangular pipe tables and inline icons are supported. A soft line break is ordinary wrapping whitespace; two trailing spaces create a hard break. Escape literal Markdown punctuation as usual. Links, images, HTML, blockquotes, nested code fences, grid tables and other unsupported structures are not available inside the graphic. Inner tables and headings are drawing content, not document semantic tables or headings. Outer Markdown and template style settings do not alter this scoped language.

The body is literal: `{{value:...}}` is not expanded inside it. The outer caption can use the normal workspace value substitution rules. Numeric text and bar values are authored facts, not formulas or external data bindings.

## 3. Layout and sizing

Use containers to establish reading order and relationships before drawing arrows. `stack` and `card` preserve the interleaving of ordinary Markdown and explicit child directives. The renderer measures widths before wrapped heights; connections never move elements.

| Attribute | Meaning |
|---|---|
| width, height | Fixed positive outer size or auto/omitted. Root width defaults to 720 and cannot be auto. |
| min-width, max-width, min-height, max-height | Positive constraints; content-preserving recovery can relax insufficient sizes. |
| padding | One nonnegative number, or quoted vertical horizontal / top right bottom left values. |
| gap | Nonnegative distance between direct children or tracks. |
| row-gap, column-gap | Grid-only independent gap overrides. |
| align, valign | start, center, end, stretch within the slot, not text alignment. |
| text-align | left, center, right on text wrappers. |
| weight | Positive share of a row's remaining width; no fixed width on that child. |
| grow | Positive share of a stack/card's spare height for a direct spacer with no fixed height. |

Fixed sizes include border and padding. Ordinary wrapping is expected; unbreakable text may expand a requested size. Minima protect content rather than clip it. Cards with automatic height can stretch to the row/grid slot; a fixed-height child retains its size when feasible. Extra space stays at the end of a stack unless grow spacers consume it. Max-capped spacers redistribute available surplus to remaining eligible spacers. Icons/circles retain square geometry; valid bars default to top/start vertical alignment.

Use `columns=2` for equal grid columns, or `columns="120 auto 2fr 1fr"` for fixed, intrinsic and fractional tracks. Fractional weights divide remaining space in proportion, subject to intrinsic minima. Optional rows use a track list; fractional rows require an explicitly fixed grid height. Explicit grid placement uses one-based row and column, optional span/row-span (default 1). Do not mix explicit and implicit placement in one grid; do not overlap slots. Implicit placement follows source order. The grid doesn't infer graph layers from links.

### Worked example: unequal cards with aligned totals

The direct grow spacer is between data and footer, not at the end. Both cards occupy the same row; the shorter card's spacer absorbs the height difference.

````markdown
```graphic {#aligned-cards}
version: 1

::: row {width=640 gap=20}
  ::: card
    ## Input

    | Record | Amount |
    |---|---:|
    | A | 30 |
    | B | 20 |

    ::: spacer {grow=1}
    :::

    ---

    **Total: 50**
  :::
  ::: card
    ## Output

    | Record | Amount |
    |---|---:|
    | C | 50 |

    ::: spacer {grow=1}
    :::

    ---

    **Total: 50**
  :::
:::
```
````

### Worked example: asymmetric tracks and spanning

This reference uses a 2:1 grid, explicit placement and full-span result cards. The named ports project the upstream card centers onto the full-width calculation card, so changes in track width do not require new percentages.

````markdown
```graphic {#interest-workflow}
version: 1

::: grid {width=760 columns="2fr 1fr" gap=36}
  ::: card {#contracts row=1 column=1}
    ## Source · Contracts

    Revision R12 · 3 records

    | ID | Nominal | Rate |
    |---|---:|---|
    | K001 | 1.000 | 4 % |
    | K002 | 2.000 | BIBOR + 1 % |
    | K003 | 500 | 5 % |
  :::

  ::: card {#rates row=1 column=2}
    ## Source · Rates

    Revision R08

    # 3 %

    BIBOR
  :::

  ::: card {#expand row=2 column=1}
    ### Flat Map

    Contract → Leg → Cashflow
  :::

  ::: card {#combine row=3 column=1 span=2}
    ## Combine · Interest calculation

    | ID | Formula | Amount |
    |---|---|---:|
    | K001/Q1 | 1.000 × 4 % / 4 | 10 BT |
    | K002/Q1 | 2.000 × 4 % / 4 | 20 BT |
    | K003/Y1 | 500 × 5 % | 25 BT |

    3 cashflow records · 31.03.2027
  :::

  ::: card {#total row=4 column=1 span=2}
    ## Group Reduce

    Group key: 2027-03 / BT / Interest

    ::: text {style=metric}
      # 55 BT
    :::

    3 records → 1 result
  :::
:::

anchor combine.contracts {side=top align-to=expand.bottom}
anchor combine.rates {side=top align-to=rates.bottom}
connect contracts.bottom -> expand.top
connect expand.bottom -> combine.contracts
connect rates.bottom -> combine.rates
connect combine.bottom -> total.top {label="3 records"}
```
````

For more layout examples, see the [layout contract](../specs/native-graphics-layout.md) and the [reference corpus](../research/native-graphics-references/README.md).

## 4. Tables, quantitative bars, shapes and icons

### Tables

A bare pipe table inside stack/card is anonymous. Wrap it in `::: table {#records ...}` for positioning, styles and anchor selection. The header defines the column count; use pipe-table alignment markers for text alignment (for example `---:` for numbers on the right). With explicit `columns="1fr 2fr"`, the track count must match the header. Optional `cell-padding` uses the padding grammar. `rule-color` selects opaque color; `rule-width=0` removes rules.

Use `row-styles="2:updated,4:summary"` and `cell-styles="2.4:positive,4.4:positive"`. These are one-based data-row and column ordinals; header is excluded. No duplicate/conflicting selectors. Cell override wins over row style. An out-of-range presentation selector warns and is ignored. Author empty cells explicitly; missing trailing cells are padded with a warning, but excess cells are errors, never silently truncated. See [record connections](#5-relationships) for semantic row selectors, which differ from these presentation ordinals.

### Bars

`value=640 max=800` draws one track with the authored ratio. `max=640 segments="600:accent,40:updated"` draws ordered segments of one shared scale. Provide visible labels and a legend as ordinary text. No automatic sums, percentages, axis, legend or status classification. The maximum must be positive, values nonnegative, and their sum within the scale. Invalid finite ratios remain visible as text with a warning, not a misleading full bar. Malformed/nonfinite data fails. `height` selects track height (default 12); `fill` and `track-color` select paint; segments reference applicable bar roles.

### Waterfall and timeline

`waterfall` draws a signed bridge from an opening balance through changes to subtotals and an end balance. Each row's `Kind` is one of `start`, `change`, `subtotal` or `end`. `start`, `subtotal` and `end` are absolute balances. `change` is a signed delta. A `subtotal` or `end` must equal the running balance exactly, or the figure is rejected with the row's location. Arithmetic is exact: a running balance that cannot be represented exactly as a decimal (scale up to 28 digits, magnitude up to 79228162514264337593543950335) is rejected at its row rather than rounded. Values are plain signed decimals with no thousands separators, exponents or formulas. A change too small to draw at SVG precision keeps its exact label, is marked by a level tick, and raises a warning. Chart text follows the font role, size, weight, style and colour of its surrounding block, and a chart can set its own `font-style`, `font-weight`, `font-role` or `color`.

```graphic {#bridge caption="Bridge from opening to closing balance"}
version: 1

::: stack {width=560 padding=12 gap=16}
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
:::
```

Negative values and zero crossings are drawn on the same axis, which includes zero:

```graphic {#crossing caption="Waterfall crossing zero"}
version: 1

::: stack {width=560 padding=12 gap=16 canvas-inset="8 12 16 20"}
  ::: waterfall {#crossing unit=EUR}
    | Label | Kind | Value |
    |---|---|---:|
    | Start | start | -5 |
    | Up | change | 8 |
    | Mid | subtotal | 3 |
    | Down | change | -7 |
    | End | end | -4 |
  :::
:::
```

`timeline` shows discrete events in lanes across categorical slots. The first header is `Lane`. The other headers are slot labels, in the order you author them. Each cell is either empty (no event) or one marker label, which may be `0`. Slot headers are literal text. YADG does not parse dates, infer durations or sort slots. Neither leaf infers domain sign, status or colour; data labels preserve authored signs and event words, and no per-record or per-event colours are available.

```graphic {#payment-views caption="Discrete payment views"}
version: 1

::: stack {width=600 padding=12 gap=16}
  ::: timeline {#payment-views}
    | Lane | 31.03.2027 | 05.04.2027 | 30.04.2027 |
    |---|---|---|---|
    | Contractual | +25 | | |
    | Expected | +25 | | |
    | Delayed | | | +25 |
    | Default | 0 | | |
    | Partial payments | +10 | +15 | |
  :::
:::
```

Waterfall and timeline are composable leaves inside `stack`, `row`, `grid` or `card`. Waterfall reads one plain pipe table with exactly `Label`, `Kind`, `Value` (case-sensitive). `start`, `subtotal` and `end` are absolute balances; `change` is signed. The first row must be `start`, the last `end`, with at least one `change`. Subtotals and end must reconcile exactly; malformed or unrepresentable decimal values and balances are fatal. The common linear axis includes zero; very small intervals may be marked at their level with an exact label and warning rather than visually inflated. `timeline` reads one plain pipe table beginning with `Lane` and unique nonempty slot headers. Lanes are unique; authored slot order is preserved and spacing is equal, not proportional to elapsed time. An empty cell has no event; literal `0` is an event. Missing or extra cells are errors; there is no automatic date parsing, calculation from external data, or Gantt behavior.

Chart text uses common typography `F` properties: `font-role`, `font-size`, `font-weight`, `font-style` and `color`, with the same inheritance and override rules as other directives. Root `canvas-inset` applies only to `stack`, `row`, `grid` or `card` roots. Use `canvas-inset=16` or `canvas-inset="8 12 16 20"` for final painted-bounds clearance; theme JSON `canvasInset` accepts one number or a 2/4-element array, with a local root override replacing the theme value. The default is zero. Inset does not move nodes or change routing. At fixed Office placement more canvas may mean smaller apparent content. Inset is not root padding or page margin.

These two leaves are the only chart-like primitives in native graphics. There are no arbitrary charts, XY plots, Gantt charts or calendar axes. Arbitrary raw SVG is a separate image input, not part of the native graphics DSL.

The following illustrative examples use an authored balance reconciliation and discrete event slots:

````markdown
```graphic {#balance-bridge caption="Illustrative balance reconciliation"}
version: 1

::: stack {width=640 canvas-inset=16}
  ::: waterfall {#bridge unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Opening | start | 560 |
    | Addition A | change | +10 |
    | Addition B | change | +20 |
    | Addition C | change | +25 |
    | Discharge | change | -606 |
    | Closing | end | 9 |
  :::
:::
```
````

````markdown
```graphic {#event-slots caption="Illustrative payment scenarios"}
version: 1

::: stack {width=640 canvas-inset=16}
  ::: timeline {#payments}
    | Lane | 31 Mar | 5 Apr | 30 Apr |
    |---|---|---|---|
    | Contract | +25 | | |
    | Delayed | | | +25 |
    | Default | 0 | | |
    | Partial | +10 | +15 | |
  :::
:::
```
````

### Shapes and icons

Shapes use `kind=circle` (square size, default 48), `kind=ellipse`, `kind=diamond` or `kind=hexagon` (ordinary dimension constraints). Centered optional inline-rich paragraph; no table or nested directive. The renderer expands geometry to fit text and stroke where needed. Rectangles can be composed using decorated text, cards or containers.

Use three icon forms:

- Card heading: `::: card {icon=document-text}` prefixes the first direct heading (if absent, standalone fallback with warning).
- Standalone: `::: icon {name=circle-stack size=40 align=center}`, then its matching empty-body close. Size is fixed square, default 24; color and stroke-width may be set.
- Inline: `:icon[check-circle]: Ready`. Include both colons. Icons take the surrounding text size and can appear in table cells; they do not become independent anchors.

The built-in inventory is the 324 canonical lower-kebab names from [Heroicons v2.2.0, 24px outline](https://github.com/tailwindlabs/heroicons/tree/0435d4ca364a608cc75e2f8683d374e55abbae26/optimized/24/outline). See the [pinned name manifest](../../eng/graphics/heroicons-outline-manifest.json). Useful names include banknotes, circle-stack, document-text, check-circle, exclamation-triangle and server. Names are case-sensitive. Unknown well-formed names get visible fallback and warning. No pack prefix, custom icon registry, external downloads or runtime font installation. A code span or escaped opening colon stays literal.

### Worked example: capacity and allocation

The following example demonstrates independent bars, a segmented capacity track, explicit legend, styled metric text and a decision shape. The displayed numbers are supplied by the author.

````markdown
```graphic {#collateral-capacity caption="Illustrative collateral capacity check"}
version: 1

::: grid {width=720 columns="2fr 1fr" gap=24}
  ::: card {#capacity row=1 column=1}
    ## Don Castoro · Collateral

    Market value · 800 BT

    ::: bar {value=800 max=800 fill=$border}
    :::

    Eligible value · 640 BT

    ::: bar {value=640 max=800 style=accent}
    :::

    Requested allocation · 600 BT

    ::: bar {value=600 max=800 style=positive}
    :::

    ---

    **Eligible capacity · 640 BT**

    ::: bar {max=640 segments="600:accent,40:updated" height=20}
    :::

    Allocated: 600 BT · Remaining: 40 BT
  :::
  ::: card {#check row=1 column=2}
    ### Capacity check

    20 % haircut

    ::: shape {#decision kind=diamond width=184 height=106 style=accent align=center}
      600 ≤ 640?
    :::

    :icon[check-circle]: Yes · sufficient

    Arithmetic check only.
  :::
  ::: card {#result row=2 column=1 span=2 style=positive}
    ## Illustrative result

    ::: grid {columns=2 gap=24}
      ::: text {style=metric}
        # 600 BT

        Allocated
      :::
      ::: text {style=metric}
        # 40 BT

        Remaining eligible capacity
      :::
    :::

    Remaining capacity is not automatically available funding.
  :::
:::

anchor result.capacity {side=top align-to=check.bottom}
connect check.bottom -> result.capacity {label="Yes" style=positive}
```
````

## 5. Relationships

Declare relationships on whole lines after closing the root. A local element ID exposes `top`, `right`, `bottom`, `left` at its arranged side midpoint; shapes use their silhouette. Anchors are scoped to one element and cannot shadow these implicit names. Forward references are allowed; unresolved/ambiguous targets or cycles are fatal. Connections specify actual topology, not a hint to rearrange cards.

| Declaration | Required | Optional |
|---|---|---|
| anchor element.name | side | offset OR align-to; row OR key-column + key; column; mark; label; style |
| waypoint name | x, y | dx, dy |
| junction name | x, y | dx, dy, mark, style |
| connect source -> target | endpoint references | #id, route, via, line, start-marker, end-marker, label, label-at, label-side, label-offset, style, stroke, stroke-width, color, font-size |

Anchor side is top/right/bottom/left. Offset defaults to 50% (0–100%), left-to-right for top/bottom and top-to-bottom for left/right. Instead of offset, `align-to=other.bottom` projects an actual anchor coordinate onto that side; projection outside the side clamps and warns. Mark none (default) or dot; label is literal single-line text.

For a table wrapper, use `row=1` for first data row or `row=header`. Alternatively `key-column=1 key="K001"` selects exactly one data row by case-sensitive displayed plain text (trimmed outer whitespace, no numeric or Unicode normalization, inline icons excluded). Optional `column=2` chooses the cell in that row; otherwise use the entire row rectangle. Missing, duplicate or out-of-range endpoint selections fail rather than attach elsewhere. Prefer outer rows/cells to avoid crossing unrelated content.

A junction is an explicit shared endpoint, with dot by default (mark=none hides the dot). A waypoint is an invisible routing point, never an endpoint. Each x/y value is an element-anchor reference or a quoted pair for its coordinate midpoint; signed dx/dy add logical units. They reserve no layout space. Use gaps, empty slots or spacers to create a route corridor. Points cannot depend on other points or arbitrary absolute expressions.

| Connection option | Values |
|---|---|
| route | orthogonal (default), straight |
| via | ordered waypoint IDs, quoted if multiple |
| line | solid (default), dashed, dotted |
| start-marker, end-marker | none, arrow, open-arrow, diamond, open-diamond, circle |
| label | Literal single-line text, not Markdown |
| label-at | 0–100% along path, default 50% |
| label-side | left/right relative to path direction |
| label-offset | Nonnegative distance from stroke |
| style, stroke, stroke-width | Applicable role, opaque color, positive width |
| color, font-size | Label text color and positive size |

Start marker defaults to none; end marker defaults to arrow for element endpoints and none for junctions. Orthogonal routing selects bounded local horizontal/vertical paths; straight uses line segments through ordered waypoints. No global optimum or automatic graph layout is promised. A crossing does not create a junction. Explicit junctions and incident edges express shared trunks. Short terminal segments may reduce markers with a warning. Routes crossing protected content, unrelated labels or overlapping edges can warn; adjust the authored layout or waypoints, not the semantic target.

Declaration fragment (the named elements must exist in the root):

```text
anchor combine.contracts {side=top align-to=contracts.bottom}
junction split {x=combine.bottom y="combine.bottom result.top"}
connect contracts.bottom -> combine.contracts
connect combine.bottom -> split
connect split -> result.top {label="Approved" style=positive}
```

### Worked example: key-based record lineage

A row can be inserted or reordered without changing a key-based connection, provided the displayed key remains unique. The source and target key strings are authored independently.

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

### Worked example: explicit waypoints and cell-to-shape routing

The middle fixed-width grid track is intentionally empty except for an identified spacer. Two waypoints use its left edge and the actual endpoint coordinates. The remaining shapes are separate layout children.

````markdown
```graphic {#technical-capabilities caption="Technical capability fixture"}
version: 1

::: stack {width=760 padding=16 gap=20}
  ::: card {icon=document-text}
    ## Technical capabilities
    Explicit cell-to-shape routing
  :::
  ::: grid {columns="1fr 100 1fr" gap=12}
    ::: table {#records row=1 column=1 columns="1fr 1fr" valign=start}
      | Record | Status |
      |---|---|
      | R01 | :icon[check-circle]: Ready |
      | R02 | Pending |
    :::
    ::: spacer {#corridor row=1 column=2}
    :::
    ::: stack {row=1 column=3 gap=12}
      ::: icon {name=circle-stack size=40 align=center}
      :::
      ::: shape {#decision kind=diamond width=190 height=94 align=center}
        Review
      :::
    :::
  :::
  ::: row {gap=16}
    ::: shape {kind=circle size=68}
      01
    :::
    ::: shape {kind=ellipse height=72}
      Input
    :::
    ::: shape {kind=hexagon height=72}
      Output
    :::
  :::
:::

anchor records.status {row=1 column=2 side=right}
waypoint entry {x=corridor.left y=records.status dx=20}
waypoint exit {x=corridor.left y=decision.left dx=20}
connect records.status -> decision.left {via="entry exit"}
```
````

## 6. Themes and styles

The independent native graphics theme is selected once per configuration. Set the following in a workspace's YAML front matter, or in a plain direct YAML file named authoring.yaml:

```yaml
yadg:
  version: 1
graphics:
  theme: dark
```

Use `light` (default), `dark`, or a relative local JSON path such as `themes/technical.json`. No per-fence theme selector or automatic dark-mode detection. The light and dark presets change colors, not layout geometry. The canvas is a solid graphic background by default. A custom theme may alter typography and therefore sizes.

Use literal opaque `#RRGGBB`, `$paletteName` or `none` where fill/stroke permits. Text color and connector stroke are opaque. Font roles sans/mono, size in logical units, weight normal/bold and style normal/italic. Inherit text properties only, not card fill, border or spacing. Theme defaults for the element kind, then its applicable named role, then valid explicit attributes override the inherited text/base settings. No CSS classes or multiple roles. Headings use derived scales; inline code uses mono.

| Built-in role | Typical supported target/use |
|---|---|
| default | No patch |
| muted | Secondary text, table cells, cards, connector/icon/bar |
| metric | Emphasized text value |
| properties | Table with subdued frame/header presentation |
| summary | Summary card, data row/cell or bar |
| accent | Emphasis for card, text, table data, connection, anchor, junction, shape, bar, icon |
| positive, updated, negative, error | Authored status treatments on the same supported targets; not inferred from data |

Full target-specific patches, palettes, typography and routing defaults are in [theme reference](../specs/native-graphics-theme.md#theme-shape-and-built-in-design-values). A missing or inapplicable role warns and falls back. Row/cell styles apply as separate target-specific patches.

For a custom theme, create `themes/technical.json` relative to the direct config directory:

```json
{
  "version": 1,
  "base": "dark",
  "palette": {
    "accent": "#99C9F0",
    "accentSurface": "#263F55"
  },
  "defaults": {
    "card": { "radius": 2, "padding": 18 }
  },
  "styles": {
    "metric": { "text": { "fontSize": 22 } }
  }
}
```

Save this as `authoring.yaml` in that directory:

```yaml
yadg:
  version: 1
graphics:
  theme: themes/technical.json
```

Then preview the quickstart with `yadg graphics preview --source capacity.md --config authoring.yaml --output capacity-custom.svg`. JSON uses case-sensitive camelCase fields; required version 1, optional base, palette, canvasFill, typography, defaults, routing and styles. Valid patches merge by named entry/property; arrays replace as a whole. No theme imports, chaining, remote resources, null-removal or CSS. Invalid presentation entries fall back with warnings. Missing/invalid themes and unsafe paths recover to the applicable built-in theme without accessing an escaping path. General malformed YAML/configuration is still an error. DiagramForge uses its own separate theme and different error policy.

## 7. Word and PowerPoint placement

For DOCX the identified graphic is an ordinary figure with optional visible caption, reference/numbering and template placement rules. Inner headings and tables do not join the document's section/table registry. For PPTX place exactly one identified graphic fence in a prepared image region, just as a DiagramForge or text-grid picture. The following complete slide source uses the existing showcase template's image prototype:

````markdown
# Three ways to create an SVG figure {#image}

```graphic {#slide-native-graphics caption="Three source forms, one SVG boundary"}
version: 1

::: stack {width=960 padding=12 gap=44 font-size=20}
  ::: row {gap=20}
    ::: card {#grid-path}
      ## Character grid

      Typed geometry

      `diagram`
    :::
    ::: card {#forge-path}
      ## DiagramForge

      Native layout

      `diagramforge`
    :::
    ::: card {#native-path style=accent}
      ## Native graphics

      Data and explicit composition

      `graphic`
    :::
  :::
  ::: card {#svg-boundary style=accent}
    ## Passive SVG

    ::: row {gap=30}
      ::: text {weight=1}
        **DOCX figures**
        Captions and references
      :::
      ::: text {weight=1}
        **PPTX pictures**
        Native slide regions
      :::
    :::
  :::
:::

junction combine {x=forge-path.bottom y="forge-path.bottom svg-boundary.top"}
connect grid-path.bottom -> combine {end-marker=none}
connect forge-path.bottom -> combine {end-marker=none}
connect native-path.bottom -> combine {end-marker=none}
connect combine -> svg-boundary.top {style=accent route=straight}
```
````

Use the actual prepared template's layout and region IDs. See [presentation authoring](PRESENTATIONS.md) and [the showcase deck](../../examples/showcase/workspace/slides/overview.md). Deck figure IDs are deck-scoped; the caption is accessibility metadata, not visible slide text. In either format the picture is fitted with aspect ratio preserved. Same body, theme and resource revision produce the same preview SVG bytes used for authoring. User-supplied SVG is a separate input path with the shared passive embedding boundary described in [Markdown authoring](MARKDOWN-AUTHORING.md#file-backed-figures).

## 8. Troubleshooting and practical limits

Use preview to isolate a graphic, then check/build the actual document or deck. Both strict and YOLO report recoverable graphics presentation warnings without requiring YOLO. Fatal semantic/structural errors are not replaced with placeholders.

| Diagnostic family | Meaning and remedy |
|---|---|
| YADG-GRAPHIC-001/002 | Fence metadata/structure/unsupported Markdown or malformed attributes/data. Check exact label, ID, version, indentation and allowed vocabulary. |
| YADG-GRAPHIC-003 | Ambiguous identity, placement or endpoint. Resolve unique local ID, row/key, position and references. |
| YADG-GRAPHIC-004/005 | Geometry/render failure or unsafe/invalid SVG; do not bypass the passive validator. |
| YADG-GRAPHIC-WARN-001 | Size/constraint growth or missing trailing cells; adjust dimensions or author all cells explicitly. |
| YADG-GRAPHIC-WARN-002 | Theme, role or presentation fallback; check path and supported property/target. |
| YADG-GRAPHIC-WARN-003 | Text metric or icon fallback; use supported names and review text. |
| YADG-GRAPHIC-WARN-004 | Route, label, marker or visual-bounds recovery; reserve space and review final geometry. |
| YADG-GRAPHIC-WARN-005 | Invalid finite bar proportions; correct actual values/max. |
| YADG-GRAPHIC-WARN-010 | A waterfall interval is below SVG serialization precision; its exact label remains and a zero-thickness level tick marks it without inflating the interval. |
| YADG-GRAPHIC-CLI-001 | Preview input, selection or output error; check file extension, ID and explicit config choice. |

Normal text wraps; requested sizes may grow to preserve unbreakable text; no hidden clipping or forced font shrinking. Collisions can remain with warnings, so inspect the actual SVG at intended physical placement size. The static metric model targets English/German Latin text and common symbols; other scalars may be preserved with approximate metrics. No full Unicode shaping or host font probing; Office may substitute named fallback fonts. No font binaries are distributed. No editable inner Office shapes, auto graph layout, arbitrary SVG/CSS, remote resource fetching or computed data. Avoid packing dense detail into a small slide.

## 9. More worked sources

The accepted [reference corpus](../research/native-graphics-references/README.md) contains complete native graphics inputs covering contract branches and aligned totals, asymmetric workflows, revision comparison, record lineage, capacity and explicit geometry. Its recovery fixture intentionally exercises warnings, not a normal authoring example.

Run `yadg init --example --workspace MyExample` in an unused destination for a complete Word and PowerPoint example. Chapter 10 contains the 22 DiagramForge kinds followed by the large native graphics illustration; the deck includes a landscape companion. From the extracted workspace, run:

```powershell
yadg graphics preview --source chapters/10-diagram-atlas.md --id atlas-native-graphics --workspace . --output atlas-native-graphics.svg
```

Keep generated previews separate from authoritative input. See [the full atlas](../../examples/showcase/workspace/chapters/10-diagram-atlas.md) and [configuration](CONFIGURATION.md#native-graphics-theme). The [normative graphics specification](../specs/NATIVE-GRAPHICS.md) links the full grammar, layout, connections, theme, primitives, integration and binding corrections.
