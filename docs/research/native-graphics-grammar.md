# Design exploration — YADG Graphics grammar v1

Status: proposal for discussion, not implemented, not an accepted specification or a ready milestone. 2026-12-06. [Motivation and evidence](native-graphics.md). See [composition and layout design](native-graphics-layout.md) for the refined sizing and element rules; it elaborates this draft. See [connection design](native-graphics-connections.md) for anchors, points, routing and reference D.

## Language direction

Extend Markdown with a small declarative composition vocabulary. Do not extend Mermaid or DiagramForge. A graphics source describes a composition tree plus a separate set of connections, not an automatically laid-out graph. It produces one static figure. The examples below are proposed valid inputs once the grammar is implemented; no actual render or parser validation has been performed.

The language must express the rich credit contract, record-bearing interest workflow and revision comparison without handwritten SVG, hardcoded text coordinates, or domain-specific diagram types. Further extensions should be judged by those graphics and other real authoring use cases.

## Proposed document grammar

Use the existing explicit figure fence shape: lower-case `graphic {#figure-id caption="Optional caption"}`. Figure ID mandatory and workspace-wide; no automatic detection. Internal IDs are case-sensitive and unique per graphic. They are not document references. A required `version: 1` line is the first nonblank body line; one root layout container follows; then optional anchor, waypoint, junction and connection declarations. Proposed root width is 720 logical SVG units unless specified; height is content-driven unless fixed. Width is not a page or slide measurement.

```text
graphic-body = version-line, root-container, { declaration };
version-line = "version: 1";
root-container = stack | row | grid | card;
directive = ":::", kind, [ attributes ], newline,
            body, newline, ":::";
attributes = "{", { id | key "=" value }, "}";
id = "#", identifier;
identifier = letter, { letter | digit | "_" | "-" };
value = bare-token | double-quoted-string;
declaration = anchor | waypoint | junction | connection;
anchor = "anchor", element-id "." port-id, attributes;
waypoint = "waypoint", point-id, attributes;
junction = "junction", point-id, attributes;
connection = "connect", endpoint, "->", endpoint, [ attributes ];
element-anchor = element-id "." anchor-name;
endpoint = element-anchor | junction-id;
```

This is a schematic production grammar; literal token separation, quoted escapes and Markdown block integration are elaborated below. Horizontal spaces separate tokens. Keys/kinds/enum tokens are lower-case kebab-case; IDs match existing YADG ASCII ID grammar. Quoted strings may contain spaces and use \\" and \\ escapes (only quote and backslash); no arbitrary expressions. Numbers use invariant decimal syntax, finite values only. Duplicate or unknown keys and unsupported versions fail. Blank lines allowed. Structural lines match whole lines, not prefixes of ordinary prose.

### Nesting and Markdown boundaries

Use two spaces per nesting level for directives and content. Closing `:::` matches the opener's indentation. Strip the current directive's body indentation before handing Markdown to Markdig; retain relative list indentation. Tabs in structural indentation, mismatched closers and unclosed blocks are errors. No indentation-based code blocks or fenced code inside v1. A directive marker at the beginning of a Markdown paragraph can be escaped as literal text; do not scan inside table cells or inline code. Top-level anchor/waypoint/junction/connect declarations occur only after the root closes. Nested declarations are invalid. Use a focused structural parser and the existing Markdown AST for supported content; exact integration approach remains a design/implementation investigation. Do not build a second general Markdown parser or reuse the ordinary document-table ID requirement inside graphics.

## Layout vocabulary

| Directive | Body / semantics |
|---|---|
| `stack` | Ordered children, vertical layout. Markdown blocks or child directives. |
| `row` | Ordered child directives, horizontal layout. No implicit wrapping/reflow. |
| `grid` | Child directives in explicitly chosen cells or row-major order. Supports spans. |
| `card` | Styled stack/container; any supported content, not a fixed title/body/footer schema. |
| `text` | One or more supported Markdown text blocks (not tables); allows a local style, dimensions, ID or grid placement. |
| `table` | Exactly one Markdown pipe table; explicit wrapper for table ID, grid placement, style or highlights. Plain pipe tables in stacks/cards also work. |
| `spacer` | Empty body; explicit reserved space, can have ID/anchors; no visible paint. |
| `icon` | Empty-body fixed-square leaf, Heroicons outline only; see [primitive design](native-graphics-primitives.md) for standalone/heading/inline proposals. |
| `shape` | Circle/ellipse/diamond/hexagon, empty or one inline-rich paragraph. |
| `bar` | Empty-body proportional track, single value or explicit segments. |

All containers nest; row/grid children are explicit directives so a paragraph never accidentally becomes an extra grid cell. Stack/card children may mix ordinary headings, paragraphs, lists, pipe tables, dividers and nested directives. All leaves can be wrapped in an identified directive when a connection or explicit placement is needed. `card` is a convenience container style; a separate properties or metric primitive is not required initially (two-column table or styled heading/text). Ordinary leaf body content must not contain directives. Empty containers are invalid; spacer, icon and bar are empty-body leaves; shape may be empty. No chart engine, generic shapes canvas or UI controls in the initial grammar. Basic shape and bar leaves are owner-approved scope; see primitive design.

### Common layout attributes (proposal)

| Attribute | Accepted form |
|---|---|
| `width`, `height` | positive logical units or `auto`; omitted = parent sizing rules. Root has a finite width; fixed height is a constraint, never clip silently. |
| `min-width`, `max-width`, `min-height`, `max-height` | optional finite positive bounds; conflicting finite positive bounds are relaxed with warnings |
| `padding`, `gap` | nonnegative logical units; padding also accepts quoted 2/4-value shorthand; gap for layout containers |
| `row-gap`, `column-gap` | grid-only overrides for individual axes |
| `grow` | direct stack/card spacer only: positive share of spare height |
| `align` | start/center/end/stretch on horizontal axis |
| `valign` | start/center/end/stretch on vertical axis |
| `style` | named theme role |
| `fill`, `stroke`, `color` | supported local color overrides; hex colors, palette references (or none for fill/stroke) |
| `font-size` | positive logical units where applicable |

See the theme design for proposed per-kind presentation vocabulary. Unknown structural directives/attributes fail; invalid recognized presentation-only values warn and fall back when safely separable. Defaults come from the theme, not a CSS cascade. Theme styles do not assign grid positions or alter identities. An explicit size that cannot contain measured content is relaxed by deterministic growth with a warning; no implicit font shrinking or clipping. See the layout draft for content-preserving recovery.

### Grid and row

- `grid {columns=2}` means two equal proportional tracks. Explicit track list: `columns="2fr 1fr"`, or a mix of fixed logical widths, `auto` and positive fractions. Optional `rows` uses the same track notation (auto/content-height by default); only permit fractional height tracks when the grid has a finite height. Track allocation and worked arithmetic are defined in the companion layout draft: fixed and intrinsic auto tracks first, then strict proportional fr tracks; spanning widths consume allocated tracks in the normal case; insufficient minima grow tracks/ancestors with warnings, retaining fractional ratios; row spans can increase auto row heights. A grid with fractional row tracks requires explicit fixed height.
- Direct children accept `row`, `column`, `span` (column span) and `row-span`. All positions are 1-based. Use either implicit non-backfilling row-major first-fit placement for all children (with spans), or explicit row/column for all children; no mixing within one grid. Reject overlaps, out-of-range spans and incomplete position pairs. Unoccupied cells are intentionally blank.
- Row children are placed in source order. `weight` allows positive proportional allocation of remaining width (default 1). Fixed widths allocate first; omitted/auto widths share the remainder. For natural-width columns use grid auto tracks.
- Layout measures content and solves sizes within constraints, then arranges. Connections do not participate in measurement and must not shift nodes. Reserve gaps/spacers for connector labels and routes. No graph auto-layout, automatic edge-driven node movement or general collision-avoidance rearrangement.
- Recoverable overflow is a warning in normal strict and YOLO: expand effective dimensions and preserve information, not implicit shrink/clipping. Intentional nesting is not an overlap. No arbitrary overlay in v1. Ambiguous source structure, missing semantic targets and unsafe output remain errors. Text break policy and connector clearance remain to be finalized.

## Text and tables

Initial Markdown subset: headings #–###, paragraphs, strong/emphasis, inline code, ordinary unordered/ordered lists, thematic separators, hard/soft line breaks, rectangular pipe tables with standard column alignment. Preserve Unicode, spaces required by Markdown and line breaks according to the AST. Plain text must be escaped in SVG output. Reject unsupported HTML, links/images, nested code, nested graphics, unsupported blocks and table shapes instead of silently approximating them. No workspace value substitution in the initial body; evaluate a safe literal-binding mechanism separately (caption follows ordinary YADG figure rules).

Table header is distinct from data rows. Numeric column alignment is authored by standard pipe-table alignment markers, not inferred from contents. Table columns must measure contents, wrap within available width and preserve all text. Default widths are content-adaptive from measured minimum/preferred sizes; explicit `columns` permits authored track widths. See the layout draft for allocation arithmetic. Wrapper may use `row-styles="2:updated"` and `cell-styles="2.4:positive"`; comma-separated selector:style entries, 1-based data rows and columns, header excluded from selectors. Reject duplicate/conflicting selectors. Out-of-range presentation selectors are skipped with a warning, and unknown named styles use the applicable fallback with a warning. Cell style overrides row style for matching properties; typography inside a cell uses supported Markdown emphasis. A semantic highlight is presentation, not a computed comparison. Do not auto-calculate numbers, totals or deltas.

## Anchors and connectors

See the [connection design](native-graphics-connections.md) for refined grammar, endpoint selectors, relative points, local routing algorithm, labels, warnings and complete record-lineage reference. All connections resolve after layout recovery; they never move composition elements. Element sides expose implicit midpoint anchors. Named anchors select side/offset or project another anchor via align-to. Table anchors may select a data row by ordinal or unique exact key, optionally a cell. Junctions are explicit shared endpoints; waypoints are intermediate routing points. Both use anchor-derived axis coordinates rather than handwritten absolute coordinates.

```text
anchor combine.contracts {side=top align-to=expand.bottom}
anchor combine.rates {side=top align-to=rates.bottom}
connect expand.bottom -> combine.contracts
connect rates.bottom -> combine.rates
connect combine.bottom -> total.top {label="3 records"}
```

Connection attributes: route (orthogonal default, straight), via, line, start-marker, end-marker, label, label-at, label-side, label-offset, style, bounded local line/label overrides and optional local ID. Markers include arrow/diamond/circle variants; no Bezier in v1. A target junction has no arrow by default. Relative point references and named row/cell anchors are part of proposed v1. Unresolved/ambiguous semantic targets are errors; routing conflicts and label overlaps are ordinary nonblocking warnings. No silent edge omission or graph topology changes.

## Themes

See the [theme design](native-graphics-theme.md) for proposed versioned JSON, independent graphics.theme configuration, two built-in palettes with identical geometry, default values, per-target named style patches, inheritance/override precedence, typography estimates and bounded local styling. Resolve before measuring. Only base text properties inherit; no CSS cascade, arbitrary font families or structural changes from themes. Valid local overrides win. Unknown/inapplicable named styles and separable presentation failures warn with fallback. Structural syntax/semantic ambiguity remains an error. Reference sources use built-in metric, properties, updated, summary and positive roles. SVG native text/tspan and precomputed sans/mono metrics remain the selected direction.

## Reference source A — Contract

````markdown
```graphic {#contract-k001 caption="Castoro's investment loan"}
version: 1

::: grid {width=720 columns=2 gap=36}
  ::: card {#contract span=2}
    ## K001 · Castoro Holzwerke

    Investment loan

    ::: row {gap=24}
      ::: text {style=metric weight=1}
        # 1.000 BT
      :::
      ::: table {weight=2 style=properties}
        | Property | Value |
        |---|---:|
        | Rate | 4 % fixed |
        | Maturity | 31.12.2027 |
        | Amortization | Bullet |
      :::
    :::
  :::

  ::: card {#interest}
    ### Interest Leg

    | Date | Amount |
    |---|---:|
    | 31.03. | 10 BT |
    | 30.06. | 10 BT |
    | 30.09. | 10 BT |
    | 31.12. | 10 BT |

    ::: spacer {grow=1}
    :::

    ---

    **Total: 40 BT**
  :::

  ::: card {#principal}
    ### Principal Leg

    | Date | Amount |
    |---|---:|
    | 31.12. | 1.000 BT |

    ::: spacer {grow=1}
    :::

    ---

    **Total: 1.000 BT**
  :::
:::

junction split {x=contract.bottom y="contract.bottom interest.top"}
connect contract.bottom -> split
connect split -> interest.top
connect split -> principal.top
```
````

Target: wide contract header, two aligned child cards, proper table columns, totals and visible connectors in the gap. An explicit gap-midpoint junction represents the shared branch; this is a design check, not a promised result.

## Reference source B — Interest workflow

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

Target: intentionally asymmetric layout with second source bypassing the first transformation through unoccupied space. Table alignment, text sizing, multi-source connections and connection labels must work without automatic graph layout. Financial assumptions: simplified annual/quarterly interest, K003's annual payment due 31 March, no principal payments in this slice. This is a pedagogical calculation, not a product workflow contract.

## Reference source C — Revision comparison

````markdown
```graphic {#rates-correction}
version: 1

::: stack {width=720 gap=32}
  ::: grid {columns=2 gap=24}
    ::: card {#before}
      ## G1

      Rates · R08

      # 3 %
    :::
    ::: card {#after style=updated}
      ## G2

      Rates · R09

      # 4 %
    :::
  :::

  ::: table {#delta row-styles="2:updated,4:summary" cell-styles="2.4:positive,4.4:positive"}
    | Record | G1 | G2 | Delta |
    |---|---:|---:|---:|
    | K001/Q1 | 10 | 10 | — |
    | K002/Q1 | 20 | 25 | +5 |
    | K003/Y1 | 25 | 25 | — |
    | Total | 55 | 60 | +5 |
  :::

  ::: grid {columns=2 gap=32}
    ::: card {#contracts}
      ### Contracts · R12

      Unchanged · reuse
    :::
    ::: card {#rates style=updated}
      ### Rates · R08 → R09

      1 updated record
    :::
    ::: card {#combine span=2 style=updated}
      ### Combine

      0 Create / 1 Update / 0 Delete
    :::
    ::: card {#total span=2}
      ### Group Reduce

      # 60 BT

      +5 BT compared with G1
    :::
  :::
:::

anchor combine.contracts {side=top align-to=contracts.bottom}
anchor combine.rates {side=top align-to=rates.bottom}
connect contracts.bottom -> combine.contracts
connect rates.bottom -> combine.rates {style=updated}
connect combine.bottom -> total.top {label="1 update"}
```
````

Target: visually stable before/after cards, explicit row/cell emphasis, shared workflow shape. This example presumes a correction to the relevant reference-rate input before the final fixing and unchanged other execution inputs. No automatic delta computation or semantics inferred from the style names.

## Extension roadmap and decision surface

| Capability | Disposition |
|---|---|
| Nested layout, rich Markdown, styles, table alignment and selective highlighting | Core to the desired graphics. |
| Anchors, explicit routing and labels, reserved whitespace | Core; proposed contract in connection design. |
| Relative waypoints, explicit junctions, row/cell anchors including key selectors | Proposed v1; reference D exercises record lineage. |
| Reusable cards/components and parameterized layouts | Later; expand into the same ordinary tree without introducing a second renderer. |
| External data binding, expressions, conditional rendering | Separate decision; no arbitrary execution, loops or network in core. |
| Heroicons outline icons (standalone, heading shorthand, inline) | Owner-approved v1 direction; [primitive design](native-graphics-primitives.md) defines proposed integration. |
| Basic shape and quantitative bar leaves | Owner-approved v1 scope, proposed concrete rules in primitive design. |
| Full charts, quantitative timelines, images | Later, driven by examples. |
| Absolute-position canvas, overlays, arbitrary SVG inclusion | Separate decision, not a requirement for reference graphics. |
| Custom SVG visual primitive / direct SVG file support | Deferred separate capability; no custom icon mechanism. |

## Next design work

Create exact designer-authored reference SVGs and compare the candidate grammar against them. Review the proposed [layout semantics](native-graphics-layout.md), review the proposed [connection rules](native-graphics-connections.md), decide text measurement library and fonts, theme schema, Markdown boundary parsing and compatibility tests before issuing a ready milestone. Distinguish structural/layout correctness from visual quality at actual DOCX/PPTX scale. New native SVG features may warrant focused consumer verification; don't impose a blanket full Office test matrix on every change.

The proposed architecture and grammar must be promoted to an explicit project specification/accepted milestone when agreed. Existing figure, failure, output-commit and Office-independent core boundaries remain unchanged until then. No implementation handoff is authorized by this draft.
