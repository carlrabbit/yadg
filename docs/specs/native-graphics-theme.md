# Native graphics v1 — theme

**Status:** Accepted M0024 v1 contract (merged PR #34). Read the [binding design corrections](native-graphics-corrections.md) for refined rules; they supersede conflicting wording here. Historical rationale remains in docs/research/.

## Purpose

Provide a coherent, professional visual system for static documentation graphics: dense but legible data-bearing cards, tables, hierarchy, selective emphasis and connectors. Style is presentation, not business semantics or structure. The same source can use light, dark or a custom workspace theme; the two built-in presets have identical typography, spacing and geometry defaults and differ only in palette. No need for arbitrary CSS, remote fonts, shadows, gradients, scripting, selector engines, a new UI framework or a separate theme per diagram family.

## Selection and configuration

M0024 workspace setting:

```yaml
graphics:
  theme: light
```

Allowed values: light (default), dark, or a relative local JSON file path, e.g. Themes/technical.json. Resolve file paths relative to the selected configuration file, respecting the existing workspace path boundary; never read escaping paths, URIs or wildcard resources. No per-fence theme selector, automatic dark-mode detection or template-specific theme resolution in v1. Keep DiagramForge configuration independent (existing diagrams.diagramforgeTheme unchanged). A custom JSON theme selects a built-in base (light by default), then patches its palette, typography, defaults, styles and routing dimensions. No custom theme chains, imports, expressions or remote resources. Resolve once per effective configuration; use immutable resolved settings within rendering.

JSON uses version:1 and case-sensitive camelCase fields. DSL attributes use kebab-case. Only opaque #RRGGBB and none (where fill/stroke permits) or a single $paletteName reference are accepted for color fields; no CSS color functions or URLs. Palette entries themselves are literal #RRGGBB, no aliases. All dimensions finite logical units; fonts and line metrics use the supported two-family model, not arbitrary font files. Numeric values must satisfy their declared ranges. Unknown style names, inapplicable named styles, malformed/unknown presentation-only theme entries, invalid theme field values, missing/unreadable theme files or unsupported theme versions recover to applicable defaults with warnings; do not partially apply a non-object/unparseable/unsupported-version theme. For unsafe/out-of-root path, do not access the file; fallback and warn. Existing fatal failures in general YADG config syntax/security/semantic source parsing are unchanged. Resolve valid patches property-by-property; invalid palette references fall back to previous resolved values, never inject SVG. Do not silently drop authored content. See [product integration design](native-graphics-integration.md) for explicit configuration paths, validation timing, preview and recovery.

## Style model

Style resolution is explicit and bounded:

1. Built-in common defaults + light or dark palette; selected custom theme patches these values.
2. Inherit only the resolved base text properties from the immediate parent (fontRole, fontSize, fontWeight, fontStyle, color). Root inherits global typography. Never inherit fill, stroke, padding, radius, gap, routing or table geometry.
3. Apply defaults for the actual element kind.
4. Apply the named style's patch for that kind; a named style is a map of target-specific patches, not a bag blindly applied to all kinds. Unknown/inapplicable role warns and leaves default intact.
5. Apply supported explicit local source attributes. Resolve all colors before measurement. Element font-size changes its base text size and the derived heading scale. Do not infer styling from IDs, displayed text or data values.

Markdown heading levels multiply the resolved base font size by headingScale entries and set bold; headings do not create an automatic colored header band. Plain paragraphs use base text. Strong sets bold, emphasis sets italic (combined supported); inline code switches fontRole to mono and retains size, weight, style and color. No arbitrary inline style syntax in v1. Explicit styled text wrappers allow a colored header, muted subheading, KPI, status tag or annotation; these are ordinary composition, not new rendering paths. Use a separate card/grid/stack decoration if a full-width header band is required. Table headers get their own style (see below). Text alignment within a block is distinct from alignment of its arranged element.

For tables:
- Resolve table wrapper (including table typography); its base text is inherited by cells. Table style may provide table, tableHeader and tableCell patches. Resolve header/cell kind defaults, then the table role's corresponding patch. Data-row style applies row fill and inheritable text properties to cells; cell override wins, including fill. Header excluded from row/cell selectors per grammar. For data cells: table text -> tableCell defaults and role patch -> row role (tableRow) -> cell role (tableCell) -> Markdown emphasis. Paint row fill as a single shared rectangle beneath individual cell fills. Row style must not assign tracks, widths, border radii or row identity. Row/cell selectors are ordinal presentation (key-based endpoint selectors are separate); no inferred number or state classification.
- Table alignment uses Markdown markers (default left). Numbers align right only if authored right-aligned; no locale conversion. Cell padding and rule width come from table defaults/role or explicit table overrides; border and cell rules charged exactly once per layout specification and binding rule-strip accounting. TableHeader/tableCell patches can change paint and typography but cannot override cell geometry independently in v1.
- Properties table style removes frame and header fill, not header content. Summary row style emphasizes total. No automatic calculations, color-by-value or special footers.

Named styles support one style per element or selector. No style inheritance or multiple style composition; custom roles may define or patch any supported target. A table role's additional header/cell patches are intentionally applicable even though its main target is table. Use defaults if role has only a recognized applicable subtarget. Connections, anchor labels and junctions inherit global typography, not arbitrary endpoint's text properties. Connection styles affect paint, not which relationship exists; marker and routing choices remain authored/default grammar semantics. Do not allow theme patches to change identities, ordering, tracks, alignment, endpoints, label positions, routes, marker types or visible marker presence. Spacing and typography do affect geometry, so custom themes need not retain dimensions; built-in light/dark do.

## Theme shape and built-in design values

The common baseline below is expressed as JSON field values so implementation can later use explicit defaults, not discretionary approximations. It is not a shipped theme file. Built-in light palette:

```json
{
  "canvas": "#FFFFFF",
  "surface": "#F8FAFC",
  "subtle": "#EDF2F7",
  "header": "#E2E8F0",
  "text": "#172B3E",
  "muted": "#526579",
  "border": "#8093A6",
  "rule": "#CBD5E1",
  "connector": "#526B82",
  "accent": "#245B80",
  "accentSurface": "#E5F0F7",
  "positive": "#17644D",
  "positiveSurface": "#E4F3EA",
  "updated": "#80500F",
  "updatedSurface": "#FFF0D5",
  "negative": "#9A3434",
  "negativeSurface": "#FCE8E6"
}
```

Built-in dark palette (complete replacement of light palette):

```json
{
  "canvas": "#142230",
  "surface": "#1C2A38",
  "subtle": "#243649",
  "header": "#344C65",
  "text": "#E7EFF7",
  "muted": "#B7CADC",
  "border": "#708AA3",
  "rule": "#50677E",
  "connector": "#A1B5C9",
  "accent": "#9BC8E5",
  "accentSurface": "#294459",
  "positive": "#85C8B2",
  "positiveSurface": "#29483F",
  "updated": "#F0CA8D",
  "updatedSurface": "#493C29",
  "negative": "#F0A49C",
  "negativeSurface": "#482F35"
}
```

The graphic root uses canvas as an explicit solid SVG background (not the document template background). A custom theme may set canvas fill to none via the separate canvasFill property, whose default is $canvas; transparent background can reduce contrast on unknown paper. No extra root margin; root layout container's own padding/gap applies. Root background covers final visual bounds after connector recovery. Root width default 720 remains layout contract, not theme setting.

Shared typography:

```json
{
  "fontRole": "sans",
  "fontSize": 16,
  "fontWeight": "normal",
  "fontStyle": "normal",
  "color": "$text",
  "widthAllowance": 0.05,
  "edgeAllowanceEm": 0.08,
  "lineHeight": 1.3,
  "headingScale": [
    1.65,
    1.25,
    1.1
  ],
  "paragraphGap": 8,
  "listIndent": 18,
  "listGap": 4
}
```

Shared element defaults:

```json
{
  "stack": {
    "gap": 10,
    "padding": 0
  },
  "row": {
    "gap": 16,
    "padding": 0
  },
  "grid": {
    "gap": 24,
    "padding": 0
  },
  "card": {
    "fill": "$surface",
    "stroke": "$border",
    "strokeWidth": 1,
    "padding": 16,
    "gap": 10,
    "radius": 5
  },
  "text": {
    "padding": 0
  },
  "table": {
    "fontSize": 14,
    "fill": "$surface",
    "stroke": "$border",
    "strokeWidth": 1,
    "padding": 0,
    "cellPadding": [
      6,
      8
    ],
    "ruleColor": "$rule",
    "ruleWidth": 1
  },
  "tableHeader": {
    "fill": "$header",
    "fontWeight": "bold"
  },
  "tableCell": {},
  "divider": {
    "stroke": "$rule",
    "strokeWidth": 1
  },
  "connection": {
    "stroke": "$connector",
    "strokeWidth": 1.5,
    "color": "$text",
    "fontSize": 12
  },
  "anchor": {
    "color": "$text",
    "fill": "$connector",
    "fontSize": 12
  },
  "junction": {
    "fill": "$connector"
  },
  "icon": {
    "size": 24,
    "strokeWidth": 1.5
  },
  "shape": {
    "fill": "$surface",
    "stroke": "$border",
    "strokeWidth": 1,
    "padding": 8
  },
  "bar": {
    "fill": "$accent",
    "trackColor": "$subtle",
    "height": 12
  }
}
```

Unspecified non-text visual properties are unpainted (fill/stroke none, strokeWidth/radius/padding zero); unspecified typography inherited. Layout-only containers without authored decoration remain transparent. Card gap separates its direct content blocks (do not double-charge paragraphGap); text wrapper containing multiple Markdown blocks uses paragraphGap internally. Plain stack/card Markdown leaves use parent gap; listGap separates items within a list. A divider draws one horizontal rule across allocated content width, natural height rule thickness. Lists reserve listIndent for markers and continuation lines. Text wrapper may be decorated as any layout box.

Shared routing appearance and small geometric defaults:

```json
{
  "stubLength": 8,
  "loopSize": 16,
  "markerLength": 9,
  "markerWidth": 7,
  "pointRadius": 3,
  "labelOffset": 6,
  "portLabelGap": 5,
  "dashLength": 6,
  "dashGap": 4,
  "dotLength": 1,
  "dotGap": 4
}
```

Connection label font-size 12; position from connection contract, label background none by default. Label-offset default 6; port-label gap 5. Marker geometry in logical units: arrow/open-arrow tip at endpoint, base at markerLength behind tip, width markerWidth; diamond/open-diamond tip at endpoint and second tip markerLength behind, width markerWidth at center; circle diameter markerWidth, nearest point touching endpoint; start marker uses outward-facing tangent. Marker fill/stroke uses resolved connector stroke; open markers unfilled. Stroke path is trimmed to base of filled marker (or near side of circle), not the authored endpoint; for open arrow keep centerline to tip; open diamond avoid line through interior by trimming to back tip. Marker size may be reduced proportionally if incident terminal segment too short; preserve endpoint and warn if reduced. Straight line caps butt, orthogonal joins miter with bounded miter limit; dots use round caps. Marker geometry, label boxes and strokes contribute to final visual bounds. Point marks (anchor or junction) use pointRadius. No rounding of route corners in initial version. Self-loop and stub defaults align with connection design. Do not introduce an additional routing library.

Named roles, common to both presets:

```json
{
  "muted": {
    "text": {
      "color": "$muted"
    },
    "card": {
      "color": "$muted"
    },
    "tableCell": {
      "color": "$muted"
    },
    "connection": {
      "stroke": "$border",
      "color": "$muted"
    },
    "bar": {
      "fill": "$border"
    },
    "icon": {
      "color": "$muted"
    }
  },
  "metric": {
    "text": {
      "fontSize": 20,
      "fontWeight": "bold",
      "color": "$accent"
    }
  },
  "properties": {
    "table": {
      "fill": "none",
      "stroke": "none",
      "ruleColor": "$rule"
    },
    "tableHeader": {
      "fill": "none",
      "color": "$muted"
    }
  },
  "summary": {
    "tableRow": {
      "fill": "$header",
      "fontWeight": "bold"
    },
    "tableCell": {
      "fontWeight": "bold"
    },
    "card": {
      "fill": "$header",
      "fontWeight": "bold"
    },
    "bar": {
      "fill": "$connector"
    }
  },
  "accent": {
    "card": {
      "fill": "$accentSurface",
      "stroke": "$accent"
    },
    "text": {
      "color": "$accent"
    },
    "tableRow": {
      "fill": "$accentSurface"
    },
    "tableCell": {
      "color": "$accent",
      "fontWeight": "bold"
    },
    "connection": {
      "stroke": "$accent",
      "color": "$accent",
      "strokeWidth": 2
    },
    "anchor": {
      "fill": "$accent",
      "color": "$accent"
    },
    "junction": {
      "fill": "$accent"
    },
    "shape": {
      "fill": "$accentSurface",
      "stroke": "$accent"
    },
    "bar": {
      "fill": "$accent"
    },
    "icon": {
      "color": "$accent"
    }
  },
  "positive": {
    "card": {
      "fill": "$positiveSurface",
      "stroke": "$positive"
    },
    "text": {
      "color": "$positive"
    },
    "tableRow": {
      "fill": "$positiveSurface"
    },
    "tableCell": {
      "color": "$positive",
      "fontWeight": "bold"
    },
    "connection": {
      "stroke": "$positive",
      "color": "$positive",
      "strokeWidth": 2
    },
    "anchor": {
      "fill": "$positive",
      "color": "$positive"
    },
    "junction": {
      "fill": "$positive"
    },
    "shape": {
      "fill": "$positiveSurface",
      "stroke": "$positive"
    },
    "bar": {
      "fill": "$positive"
    },
    "icon": {
      "color": "$positive"
    }
  },
  "updated": {
    "card": {
      "fill": "$updatedSurface",
      "stroke": "$updated"
    },
    "text": {
      "color": "$updated"
    },
    "tableRow": {
      "fill": "$updatedSurface"
    },
    "tableCell": {
      "color": "$updated",
      "fontWeight": "bold"
    },
    "connection": {
      "stroke": "$updated",
      "color": "$updated",
      "strokeWidth": 2
    },
    "anchor": {
      "fill": "$updated",
      "color": "$updated"
    },
    "junction": {
      "fill": "$updated"
    },
    "shape": {
      "fill": "$updatedSurface",
      "stroke": "$updated"
    },
    "bar": {
      "fill": "$updated"
    },
    "icon": {
      "color": "$updated"
    }
  },
  "negative": {
    "card": {
      "fill": "$negativeSurface",
      "stroke": "$negative"
    },
    "text": {
      "color": "$negative"
    },
    "tableRow": {
      "fill": "$negativeSurface"
    },
    "tableCell": {
      "color": "$negative",
      "fontWeight": "bold"
    },
    "connection": {
      "stroke": "$negative",
      "color": "$negative",
      "strokeWidth": 2
    },
    "anchor": {
      "fill": "$negative",
      "color": "$negative"
    },
    "junction": {
      "fill": "$negative"
    },
    "shape": {
      "fill": "$negativeSurface",
      "stroke": "$negative"
    },
    "bar": {
      "fill": "$negative"
    },
    "icon": {
      "color": "$negative"
    }
  },
  "error": {
    "card": {
      "fill": "$negativeSurface",
      "stroke": "$negative"
    },
    "text": {
      "color": "$negative"
    },
    "tableRow": {
      "fill": "$negativeSurface"
    },
    "tableCell": {
      "color": "$negative",
      "fontWeight": "bold"
    },
    "connection": {
      "stroke": "$negative",
      "color": "$negative",
      "strokeWidth": 2
    },
    "anchor": {
      "fill": "$negative",
      "color": "$negative"
    },
    "junction": {
      "fill": "$negative"
    },
    "shape": {
      "fill": "$negativeSurface",
      "stroke": "$negative"
    },
    "bar": {
      "fill": "$negative"
    },
    "icon": {
      "color": "$negative"
    }
  }
}
```

Role patches are target-specific: card, stack, row, grid, text, table, tableHeader, tableRow, tableCell, connection, anchor, junction, divider, icon, shape, bar. A missing target means no patch and inapplicable role warning, not copying a card fill into a connection. default is implicit no patch, always available. Custom styles use same target/field rules. No special alias resolution; error is a second role with identical initial patches to negative. Roles are visual conventions only; use explicit visible terms such as "Updated", "Unchanged" or numeric delta, not color alone.

## Local presentation attributes and permitted fields

The [consolidated grammar](native-graphics-grammar.md) controls source attribute applicability and recovery. Theme JSON and source map to the same resolved properties; no arbitrary SVG attribute passthrough.

| Target | Local DSL presentation | Theme patch fields |
|---|---|---|
| stack/row/grid/card | style, fill, stroke, stroke-width, radius, padding, gap (and grid axis gaps), font-role, font-size, font-weight, font-style, color | same presentation fields camelCase; axis gap only grid |
| text | style, fill, stroke, stroke-width, radius, padding, font-role, font-size, font-weight, font-style, color, text-align | same; textAlign left/center/right; no gap (uses paragraphGap) |
| table wrapper | style, fill, stroke, stroke-width, padding, font-role, font-size, font-weight, font-style, color, cell-padding, rule-color, rule-width | same; no rounded outer table frame in v1 |
| tableHeader/tableCell | via theme and existing row/cell style selectors; Markdown inline emphasis | fill, color, fontRole, fontSize, fontWeight, fontStyle |
| tableRow | via row-styles selector | fill and text fields; no geometry fields |
| divider | bare thematic separator | stroke, strokeWidth |
| connection | style, stroke, stroke-width, color, font-size (plus existing connector grammar) | stroke, strokeWidth, color, fontSize, fontRole, fontWeight, fontStyle |
| anchor | style, mark, label (plus existing position grammar) | fill, color, fontSize, fontRole, fontWeight, fontStyle |
| junction | style, mark (plus existing point grammar) | fill |
| icon | style, color, size, stroke-width | color, size, strokeWidth |
| shape | style, fill, stroke, stroke-width, padding (symmetric), font-role, font-size, font-weight, font-style, color | same paint/text/padding fields camelCase |
| bar | style, fill, track-color (height via sizing) | fill, trackColor, height |
| spacer | no presentation attributes | none |

Theme typography fontRole=sans/mono, fontWeight=normal/bold, fontStyle=normal/italic. Default font stacks are Arial, Liberation Sans, sans-serif and Courier New, Liberation Mono, monospace; metrics from selected Liberation release. No arbitrary family overrides. Source font-size positive, nonnegative widths/radii/spacing, finite. Clamp radius at paint time to half smaller box dimension (warn only if an explicit authored value is reduced, not normal rounded capsule sizing); no geometry inflation. Strokes inset within composition boxes. Color none allowed for fill/stroke, not text color or palette entries; stroke none charges zero stroke inset. Padding scalar, 2/4 values as in layout; JSON arrays, quoted numbers in DSL. Unknown structural directives/attributes still error; invalid recognized presentation override falls back and warns where safely separable from structure. Theme defaults cannot set structural fields. No silent override of authored valid local styles except documented recovery.

## Icons

Heroicons only; see [primitive design](native-graphics-primitives.md) for accepted pack scope, independent upstream resource integration and standalone/heading/inline semantics. Icon target patches: inherited color, strokeWidth (default 1.5 in 24-unit coordinates), size (default 24 for standalone). Inline size 1em, heading shorthand measured as inline icon. Theme may not supply icon identity or visibility; standalone name and heading icon authored explicitly. See consolidated grammar and primitive design for exact attributes, geometry and inline layout. No custom SVG/icon providers in v1. Defaults and applicable roles are included in the JSON above.

## Shapes and bars

See [primitive design](native-graphics-primitives.md) for complete geometry/data handling and theme defaults. Shape inherits text and accepts fill, stroke, strokeWidth, padding; default surface/border/1/8; semantic role patches reuse card fills/strokes. Bar uses fill, trackColor, height (default accent/subtle/12), semantic role colors for fills. Theme cannot assign shape kind, data, max, identity or topology. Defaults and roles are included above; consolidated grammar controls source attributes.

## Typography and measurement defaults

Retain owner-preferred precomputed advance metrics, native SVG text/tspan, no runtime dependency. Required initial numeric policy:
- font size is SVG logical units; default 16; tables 14; labels 12. h1/h2/h3 multiply effective base size by 1.65/1.25/1.1; do not add an extra size increment for inline emphasis. Metrics role sets base size 20, so a metric h1 is 33.
- Measure normalized (NFC) Unicode scalars from static face advances, including significant spaces. Preserve original display text. A run uses its specified face and size. For one candidate line reserve sum of run advances times (1+widthAllowance) plus two times edgeAllowanceEm times largest run font size. Empty line has zero text width; baseline/height remain base size. Do not apply width allowance per character or introduce letter spacing in SVG. Reserve overhang only at line edges, not between adjacent styled runs. Emit one positioned text line with tspans for styles, no artificial gaps between runs; left/center/right alignment uses SVG text-anchor start/middle/end respectively, using reserved edge inset for start/end. No textLength forced stretching.
- For each line compute maximum scaled ascent A and absolute descent D across its runs from precomputed face metrics. Include base text size/face for empty line. Natural line box = max(A+D+max scaled nonnegative lineGap, lineHeight*largest size); baseline from top = A + (boxHeight-A-D)/2. LineHeight is multiplier >=1; widthAllowance/edgeAllowanceEm nonnegative. At size 16, sans hhea A=14.484375, D=3.390625, lineGap=.5234375, 1.3em=20.8, baseline 15.946875 from line box top. Mixed runs share baseline. This is conservative estimated geometry, not ink-precise or Office guarantee. Default safety margin is a provisional design value, calibrated through real reference review; no separate native verification gate.
- Use greedy wrapping at legal whitespace breaks; preserve nonbreaking spaces as indivisible; no automatic hyphenation or arbitrary identifier splitting. Markdig soft breaks normalized to spaces and hard breaks force a new line; inline code remains an indivisible span. See consolidated grammar for whitespace, list and inline-icon layout. If token or requested slot cannot fit, use existing content-preserving growth and warnings. Unknown scalar uses 1em provisional width, original Unicode stays in SVG and warn once per distinct unsupported scalar per figure; no shaping guarantee outside supported English/German Latin text and common symbols. No host font installation or font parser at runtime. Actual font fallback remains a limitation. Static font metrics and original OFL notice are prepared; see [resource preparation](../../eng/graphics/README.md). Runtime embedding and consumer fidelity remain unverified.

## Custom theme example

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
    "source": {
      "card": { "fill": "$subtle", "stroke": "$accent" },
      "text": { "color": "$accent" }
    },
    "metric": { "text": { "fontSize": 22 } }
  }
}
```

A custom JSON document uses optional base, palette, canvasFill, typography, defaults, routing and styles (all except version optional); maps merge by named entry then property, never replace unrelated built-ins. Arrays replace as a whole. Style target must exist and property apply. Unknown fields/roles and invalid values are presentation diagnostics, not permission to change structure or read untrusted resources. Use deterministic built-in fallback. No null-removal semantics; use none for unpainted fill/stroke. For light/dark presets only palette changes; custom theme example deliberately changes geometry through padding/font-size.

```text
::: card {style=source}
  ## Contracts

  ::: text {style=muted}
    Revision R12
  :::

  ::: text {style=metric}
    # 3.500 BT
  :::
:::

connect contracts.bottom -> combine.contracts {style=updated}
```

The source fragment illustrates custom role use; the connection needs actual named endpoints in a full graphic. With a built-in theme lacking source role, card falls back with warning. Local fill/color/stroke overrides remain possible (literal colors or palette references).

## Quality and review

The following contrast ratios are computed from the proposed literal sRGB palette pairs using the standard relative luminance ratio formula; this is a design check, not a certification of all style combinations or actual rendered text.

| Foreground / background | Light ratio | Dark ratio |
|---|---:|---:|
| text / canvas | 14.47 | 13.90 |
| text / surface | 13.83 | 12.58 |
| text / header | 11.74 | 7.64 |
| muted / surface | 5.74 | 8.69 |
| accent / accentSurface | 6.29 | 5.71 |
| positive / positiveSurface | 6.17 | 5.21 |
| updated / updatedSurface | 6.08 | 6.90 |
| negative / negativeSurface | 6.12 | 6.05 |
| text / updatedSurface | 12.87 | 9.22 |
| text / positiveSurface | 12.61 | 8.64 |
| text / negativeSurface | 12.28 | 10.43 |

Do not impose a new contrast validator or warnings-as-errors gate for custom styles in v1. Review visual hierarchy, physical text size and readability in representative reference outputs. Use status labels/values in addition to colors; no auto classification by role. Two presets should produce identical measured geometry for identical source if only palette differs and stroke presence is unchanged. No obligation to test every combination or every generated graphic manually. The built-in values are the M0024 target contract; rendered evidence remains required during implementation.

## Canvas inset (M0027)

- Top-level `canvasInset` is an optional theme field. It takes a finite, nonnegative number (all sides), or a 2-value array (vertical, horizontal) or 4-value array (top, right, bottom, left). The default is `[0, 0, 0, 0]` in both built-in palettes.
- A root `canvas-inset` attribute replaces the theme value for that figure. Invalid theme values warn with the existing theme-diagnostic code and keep the default.
- Inset applies after existing bounds recovery, which includes paths, labels, strokes and markers. The viewBox, intrinsic size and background rectangle (including `fill="none"`) all use the inset bounds. Zero inset preserves the previous geometry and bytes where possible. Inset never moves the root, reroutes connectors or changes layout constraints.
