# YADG Graphics v1 — consolidated language draft

Status: 2026-12-06. Consolidated design for review, not operative specification or implementation handoff. Owner approved the ten-element vocabulary, nonblocking visual recovery, native SVG text with precomputed metrics and Heroicons-only policy. This document consolidates the syntax and parsing contract; the linked [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme](native-graphics-theme.md), [primitives](native-graphics-primitives.md) and [typography](native-graphics-typography.md) drafts supply the corresponding algorithms and defaults. Where earlier exploratory examples differ, use this consolidated grammar. [Motivation and evidence](native-graphics.md).

## 1. Parser integration and evidence

Observed at YADG revision `7078badda844567ec9893ac6481b19c7d1ef29e7`: [Yadg.Core project](https://github.com/carlrabbit/yadg/blob/7078badda844567ec9893ac6481b19c7d1ef29e7/src/Yadg.Core/Yadg.Core.csproj) pins Markdig 0.38.0. [MarkdownDocumentParser](https://github.com/carlrabbit/yadg/blob/7078badda844567ec9893ac6481b19c7d1ef29e7/src/Yadg.Core/MarkdownDocumentParser.cs) enables pipe/grid tables, generic attributes, strike emphasis and task lists. [PresentationMarkdownParser](https://github.com/carlrabbit/yadg/blob/7078badda844567ec9893ac6481b19c7d1ef29e7/src/Yadg.Presentation/PresentationMarkdownParser.cs) enables pipe tables, generic attributes and strike emphasis. Both already interpret FencedCodeBlock, read raw opening metadata and preserve native DiagramForge body. Neither enables custom containers. Existing outer YADG parsing and table/figure IDs, captions, template styles, producer behavior and ordinary Markdown policy remain unchanged.

Markdig already provides headings, paragraphs, emphasis, code, lists, thematic breaks, line breaks, pipe-table AST and alignments. Its [custom-container documentation](https://xoofx.github.io/markdig/docs/extensions/custom-containers/) demonstrates nesting by different colon counts; generic attributes are HTML-oriented and not a typed DSL validator. The documented extension is similar but not a proven match for the proposed fixed-colon indentation semantics, exact close validation and specialized declarations. Do not enable all extensions or rely on undocumented behavior of our pinned version. The current public docs describe the library, not executed tests of 0.38.0; no package upgrade needed for this proposal.

Proposed boundary:
1. Existing outer Markdown parser recognizes explicit graphic fence and passes literal body, ID, caption and source location to one shared Office-independent producer; both Word and PPTX use it. No autodetection or workspace substitution of body. Outer parsing must not inspect inner headings, tables, code markers or icons as ordinary document content (including existing PPTX YOLO inline-code pre-scan). Existing caption substitution and identity registry remain applicable.
2. A small graphics structural parser handles version, indentation-scoped directive tree, typed attribute tokens and top-level declarations. It segments direct Markdown runs, not Markdown inline syntax, tables or lists. No change to ordinary Markdown pipeline. Prefer an explicit stack/recursive descent, not a regex-only parser for nested grammar.
3. Dedicated graphics Markdig pipeline using 0.38.0: common Markdown + UsePipeTables() + a focused InlineParser for icon token. Do not enable CustomContainers, GenericAttributes, GridTables, TaskLists or EmphasisExtras here merely because normal documents enable them. Keep HTML recognizable to reject HTML AST nodes (never render HTML); no generic attribute stripping. Parse each contiguous direct Markdown run once after removing structural indentation; preserve source line mapping. Walk supported AST to native graphics content; no intermediate HTML, no Office template-style resolution, no second Markdown parser. InlineParser matches exact icon token at colon before ordinary literal fallback, respecting code and escape handling through Markdig. A custom Markdig extension class is optional packaging; no global parser registration. Verify actual AST shape/ordering against pinned library during implementation. No need for a separate experiment milestone.
4. Resolve semantic model, styles, measure/arrange, anchors/routes, safe SVG and existing embedding boundary. See [product integration design](native-graphics-integration.md) for proposed producer discriminator, shared dispatch, preview and existing DOCX/PPTX embedding. Current GeneratedSource handling assumes DiagramForge; do not send graphic body to that adapter. Reuse shared validation without changing existing contracts.

## 2. Source and lexical grammar

Outer fence: three or more matching backticks or tildes as supported by outer Markdig. Exact lower-case label graphic and existing figure metadata form:

````markdown
```graphic {#capacity caption="Illustrative collateral capacity"}
version: 1

::: stack {width=720}
  ::: card {#source icon=circle-stack}
    ## Collateral
    **800 BT** market valuation
  :::
  ::: bar {value=640 max=800}
  :::
:::
```
````

Required unique outer figure ID using existing ASCII ID pattern; optional existing caption (same escaping limitations as current figure metadata parser, not new inner attribute grammar). No other fence options. Version first nonblank line, exactly version: 1. Exactly one root stack/row/grid/card; declarations only after root. Default root width 720; no auto root width. Units logical SVG units.

```text
body          = version-line, root-container, { declaration };
directive     = opener, body-lines, closer;
opener        = indent, ":::", SP, kind, [ SP, attributes ], EOL;
closer        = indent, ":::", EOL;
attributes    = "{", [ token, { SP, token } ], "}";
token         = "#" identifier | key "=" value;
identifier    = ASCII-letter, { ASCII-letter | ASCII-digit | "_" | "-" };
name          = lower-case letter, { lower-case letter | digit | "-" };
value         = bare-token | quoted-string;
declaration   = anchor | waypoint | junction | connection;
anchor        = "anchor", SP, element-anchor, SP, attributes;
waypoint      = "waypoint", SP, identifier, SP, attributes;
junction      = "junction", SP, identifier, SP, attributes;
connection    = "connect", SP, endpoint, SP, "->", SP, endpoint,
                [ SP, attributes ];
element-anchor = identifier, ".", identifier;
endpoint      = element-anchor | identifier;
```

SP = one or more ASCII spaces/tabs between tokens (not structural indentation). EOL = LF after newline normalization (CRLF and CR -> LF). Final line may end at EOF. Ignore trailing horizontal whitespace on structural lines; do not strip Markdown trailing spaces used for hard breaks. Attributes on one logical line; no multiline openers, continuation syntax or comments in v1. Whitespace permitted after opening/before closing brace; no whitespace around equals. Empty attribute set valid. At most one #id token in permitted target; order immaterial. Values case-sensitive except hex digits. Bare token is a nonempty sequence without whitespace, braces, quote, backslash or control characters; permits colon, percent, dollar, hash, period and comma as used by typed values. Quoted values accept literal spaces/Unicode and only two escapes: backslash followed by double quote, or backslash followed by backslash. No unescaped newline or control characters. Unknown escape, duplicate token/key, unbalanced brace/quote, stray trailing token or malformed structural line is an error. Numeric lexical form: optional minus, digits, optional decimal point and one or more digits; no exponent, thousands separator, unit suffix or locale decimal comma. Positive/nonnegative or signed constraints enforced by typed field. Integer requires digits only; percentages append %. Fractions append fr to positive decimal. Reject nonfinite or unrepresentable numbers. No evaluation/substitution.

Indent is exactly two ASCII spaces per directive nesting level; root and declarations at column zero, matching closer exactly opener indent. Nonblank direct Markdown body lines require at least opener indent + two spaces; strip exactly that prefix, retaining list-relative indentation. Empty/whitespace-only lines allowed and retained within runs. A directive opener or closer is reserved only at the expected direct structural indentation (or an ancestor's matching indentation for its closer); inside additional Markdown indentation do not reinterpret as a child. At direct level, lines starting with ::: must be a complete known opener or matching closer; escape a literal prefix with backslash (\:::), leave escape to Markdig. Flush pending direct Markdown before a child opener or closer, parse runs separately. A directive boundary is always a block boundary; a list/table cannot continue across it. Tabs in required leading structural spaces, unexpected dedent, unmatched/unclosed directive, unsupported nesting, or nonblank text outside root/declarations error. A pipe table row or inline code token is never scanned for directive delimiters; fenced/indented code blocks inside graphics are unsupported. Closing outer fence does not implicitly close inner directives.

## 3. Element body and attribute reference

| Kind | Body |
|---|---|
| stack, card | One or more supported Markdown blocks and/or directives |
| row, grid | One or more directives only |
| text | One or more supported text blocks (no table or directive) |
| table | Exactly one rectangular Markdown pipe table |
| spacer, icon, bar | Empty (blank lines allowed) |
| shape | Empty or one paragraph with supported inlines |

A bare table or paragraph in stack/card is an anonymous internal leaf; no ordinary document table ID/caption. Explicit wrapper needed for identity, selectors and positioning. Root must be container. No nested graphic fences, arbitrary SVG inclusion, external data or additional directive kinds.

Attribute groups (closed vocabulary, no pass-through):
- P: row, column, span, row-span (positive integer, only direct grid child); weight (positive decimal, only direct row child without fixed width or effective fixed-square size); align, valign (start/center/end/stretch). Placement row/column must occur together; spans default 1. align/valign are slot alignment, not text alignment. P allowed on all nonroot elements except weight restrictions below.
- D: width, height (positive decimal or auto); min-width, max-width, min-height, max-height (positive decimal). Missing/auto derives layout. Root width fixed positive/default720. Explicit fixed sizes are requested, recovered if insufficient. No percentage dimensions.
- B: fill, stroke (hex #RRGGBB, $paletteName or none), stroke-width (nonnegative), padding (nonnegative scalar or quoted 2/4 numbers). radius (nonnegative) only where specified. No paint properties on spacer.
- F: font-role sans/mono, font-size positive, font-weight normal/bold, font-style normal/italic, color (opaque hex or palette reference).
- S: style (named role), no multi-role or CSS class syntax. Role names use lower-kebab names; palette keys case-sensitive camelCase. ID permitted on every directive. Root no P; use explicit root padding/gap for inset.

| Kind | Allowed groups and additional keys |
|---|---|
| stack | P D B F S; gap, radius |
| card | P D B F S; gap, radius, icon (canonical Heroicons name) |
| row | P D B F S; gap, radius |
| grid | P D B F S; gap, radius, row-gap, column-gap, columns (required), rows |
| text | P D B F S; radius, text-align (left/center/right) |
| table | P D B F S; columns (track list only), cell-padding, rule-color, rule-width, row-styles, cell-styles |
| spacer | P D; grow (only direct stack/card child without fixed height); no style or padding |
| icon | P except weight; S, name (required), size, color, stroke-width; no D, fixed square |
| shape circle | P except weight; B F S; kind=circle, size; padding symmetric scalar/2 values only; no D |
| shape other | P D B F S; kind=ellipse/diamond/hexagon; padding symmetric scalar/2 values only |
| bar | P D S; value or segments (exactly one), max (required), fill, track-color |

gap, row-gap, column-gap, rule-width nonnegative. cell-padding same grammar as padding. rule-color opaque (no none; rule-width=0 removes rule). size positive; default icon24/circle48. icon and circle do not stretch, center in a stretch slot. Shape text centered; no shape text-align. Grid columns positive integer count (equal fr) or quoted whitespace-separated track list; rows optional track list. A single track token may be bare; distinguish integer grid column count from fixed one-track width by quoting track list (e.g. columns="120"). Table columns only track list; count must match header. Tracks positive fixed, auto, positive fr. Fractional grid rows require explicit fixed height. Grid placements either all explicit or all implicit, no mixing. Row weights allocate remaining width after fixed widths. See layout draft for allocation and recovery.

Table selectors: row-styles="2:updated,4:summary", cell-styles="2.4:positive,4.4:positive", data row and column indices 1-based, header excluded; optional ASCII whitespace around comma/colon separators; nonempty list, no trailing comma. Duplicate/conflicting selectors error; out-of-range presentation selector skipped with warning. No selector changes track identity. Bar segments="600:accent,40:updated" follows same comma/colon whitespace rules; numeric values and role names required, repeated styles legal. Valid proportions and visible fallback in primitive design.

## 4. Markdown and inline contract

Supported Markdig AST subset: heading levels 1–3 (ATX or Setext if AST represents supported level), paragraphs, literal text, strong/emphasis, inline code, entities (decoded by Markdig), soft/hard line breaks, ordered/unordered lists, thematic breaks, rectangular pipe tables and custom IconInline. Do not interpret links, images, HTML, raw code blocks, blockquotes, nested graphics, grid tables or other unsupported blocks/inlines. Fail unsupported content rather than silently erase or transform it. This is separate from ordinary Markdown support and template settings. Literal characters properly escaped in Markdown stay literal. Headerless/ragged tables that Markdig normalizes are not automatically valid: enforce header and uniform AST cell coverage; if parser discarded or padded source cells, detect via focused source-span validation or explicitly document Markdig's normalization during final implementation planning; no handwritten replacement table parser. Column alignments from Table.ColumnDefinitions, default left. Cells contain one paragraph of supported inlines; no merged/spanned cells. Preserve AST table semantics, numeric labels as text and all meaningful data.

Lists: one paragraph per item plus optional nested lists; ordered start index from AST, increment by one in source order; unordered bullet U+2022. Nested depth adds listIndent per level. Marker column width max measured marker width across that list plus 6 units, at least listIndent; continuation lines aligned with text, nested lists begin at item's text origin. Item gap listGap, no extra paragraphGap; do not infer task state. Maximum nine nested list levels initially (existing Word constraint reused as bounded policy, not Office dependence). Multi-paragraph or other item blocks unsupported. Heading styles and text spacing from theme, separators are divider leaves.

Text wrapping: collapse ordinary ASCII whitespace (space/tab/soft break) runs to single space across adjacent styled runs; trim line-start/end ordinary spaces; hard break forces newline (including blank line). Preserve nonbreaking space U+00A0/U+202F, other Unicode literals and inline code's Markdig-normalized literal content; no hyphenation or arbitrary token split. Treat inline code as indivisible; a word split by style boundaries remains one word. Greedy break at collapsed ASCII space; line measures total advances, safety margins, icon squares. Preserve original Unicode display text, NFC only for measurement. Explicit unbreakable text causes layout growth, warning if requested constraint relaxed. Use XML escaping, xml:space="preserve" for significant whitespace, explicit baseline per line. No automatic glyph shrinking.

Inline icon lexical form `:icon[lower-kebab-name]:` (nonempty valid name token), e.g. `:icon[check-circle]: Validated`. Recognize well-formed tokens even if name unknown; unknown names warn and visible placeholder. Malformed tokens remain ordinary text, not partial matches. Escaped opening colon or code span remains literal. Do not expand inside links/HTML or plain connector labels; unsupported outer AST still error. Resolve heading shorthand into first direct heading's icon plus space; if no direct heading insert standalone icon and warn as previously designed. Icons have no inline identity. Keep icon and next word in same breakable group if separated by a single ordinary space (no hard break); otherwise normal word rules. Size 1em in current effective face; bottom at baseline plus font descent. Include icon extent in ascent/descent and line box. Inline icons require positioned SVG groups, not SVG text content. For a line containing icons, split into consecutive text chunks separated by icon squares. Reserve each chunk's summed advance times (1+widthAllowance) plus 2*edgeAllowanceEm*largest chunk size; reserve icon exactly its measured size. Arrange chunks and icons sequentially in a measured line box, align the whole line left/center/right, emit native text/tspan per chunk at explicit start x plus edge inset, same baseline, then icon geometry at assigned x/y. Do not use text-anchor across separate SVG groups; conservative extra space at icon boundaries is acceptable. For lines without icons, existing single text/tspan and text-anchor policy remains. Inline key matching uses plain text of cell with icon omitted (icon is visual, not key); normalize line breaks to spaces and trim outer whitespace, no case/numeric/Unicode normalization. If duplicate keys result, semantic error.

## 5. Declaration reference

Definitions case-sensitive. Element, point and optional edge IDs share figure-local namespace. Anchor IDs scoped to element, cannot shadow implicit top/right/bottom/left. Forward references valid; no dependency cycles. Anchor coordinates refer to arranged actual bounds, not pre-recovery requested dimensions. Table selectors locate real row/cell rectangles; shape anchors use nominal silhouette intersection. See connection and primitive designs for exact geometry.

| Declaration | Required attributes | Optional attributes |
|---|---|---|
| anchor element.name | side (top/right/bottom/left) | offset (0–100%, default50%) OR align-to (element-anchor); row (positive data index/header) OR key-column + key (exact cell text); column (positive, with row/key only); mark none/dot; label literal; style |
| waypoint name | x, y (each anchor ref or two refs for midpoint) | dx, dy signed finite units |
| junction name | x, y (same) | dx, dy, mark dot/none, style |
| connect source -> target | endpoint references in declaration | #id, route orthogonal/straight, via (ordered waypoint list), line solid/dashed/dotted, start-marker, end-marker, label, label-at (0–100%, default50%), label-side left/right, label-offset nonnegative, style, stroke, stroke-width, color, font-size |

Anchor row/key selection only on table wrapper; key-column/key pair inseparable, header explicit only, unique exact match. offset vs align-to exclusive. x/y point values reference element anchors only; one or two tokens (quoted when two), dx/dy default0. Waypoints cannot be endpoints; junction cannot be via. No point cycles or absolute arbitrary expressions. Connection endpoints either named/implicit element anchor or bare junction. Marker values none, arrow, open-arrow, diamond, open-diamond, circle; start default none, target default arrow unless junction. label is literal single-line, not Markdown. Default orthogonal, solid. Connector stroke must be opaque color (none not permitted for semantic edge; invalid presentation value falls back/warns); positive stroke-width, not zero. No theme may suppress edge or change endpoints. See bounded local routing and warning policy in connection draft. Shape route collision uses conservative bounding box but ignore the empty corners of its own endpoint box for the initial/final outward cardinal path; actual nominal silhouette entry is the endpoint violation. Other shape obstacles conservatively rectangular. Avoid false warning for every noncentral shape anchor.

## 6. Styling, measurement and recovery

[Theme design](native-graphics-theme.md) supplies complete default palettes, typography and roles. Only text inherits. Named role patch then valid explicit overrides. Shapes/bars/icons defined in primitive design. Standalone icon uses normalized 24-unit geometry, conservative inset as defined there. All geometry solved before connections, no graph-driven layout.

Classification: unknown/inapplicable structural key or kind, malformed grammar, duplicate IDs/keys, unsupported version/body, missing/ambiguous semantic targets, invalid track/placement/data syntax, unrepresentable geometry or unsafe SVG -> error. Recognized presentation-only fields with invalid finite/range/enum/color value or inapplicable to kind (e.g. radius on table) -> warn and ignore that field, default applies. A recognized structural field used on wrong target (e.g. value on card, weight on fixed circle) -> error. Unknown key cannot be assumed cosmetic -> error. For ambiguous classification, closed groups above determine structural vs presentation: P, D, kind, name/icon identity, required data/tracks/selectors, references, route/via/side/offset/align-to and marker/mark selection are structural; B/F/S, visual gaps, size (icon/circle requested size), label style/offset/at/side and table visual selector roles are presentation (malformed selector syntax/duplicate remains error). Nonfinite/unparseable dimension/data syntax remains error; finite conflicting size bounds recovered under layout policy. Unknown well-formed icon name -> placeholder; unknown style -> fallback. Invalid numeric relationship on bar with syntactically valid finite data -> visible value fallback. Collision and approximate font limitations warn, no hidden loss. No extra strictness switch. Check/build share diagnostics. Do not turn normal wrapping into warning. See [product integration design](native-graphics-integration.md) for proposed diagnostics, configuration, preview and consumer boundaries.

## 7. Reference corpus and remaining work

Use [paired SVG and Markdown references A–E](native-graphics-references/README.md) as canonical complete authored examples, not duplicated in this document. They are independent design targets, not renderer results. Additional focused cases for parser isolation, escaped delimiters/icon tokens, row/column selectors, waypoint routing, standalone/heading icon and recovery; no separate full native application matrix per capability. No new element kinds in v1; full charts, quantitative timelines, arbitrary canvas, reusable parameterized components, local data binding, custom SVG and custom icon packs deferred.

This consolidation chooses a narrow graphics-only parsing boundary and explicit grammar. No .NET compilation/Markdig AST execution or native YADG rendering performed. See proposed [product integration design](native-graphics-integration.md). Need focused validation of exact Markdig AST (especially pipe-table normalization), resolved defaults, prepared icon/metric resources and executor-feasible milestone planning before promotion to project authority. Existing YADG contracts remain unchanged.
