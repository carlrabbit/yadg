# Diagrams and themes {#diagrams}

YADG has three built-in SVG producers: the text-grid engine uses typed character geometry, DiagramForge interprets semantic diagram descriptions and computes layout, and native graphics composes data, text and explicit layout directives. You can also supply your own SVG separately. SVG figures are pictures; surrounding DOCX content and PPTX text, tables and regions remain native and editable.

## The character grid

With auto-detection enabled, a strong complete box in an exact text fence can be recognized as a figure. Its meaning is the typed geometry.

```text {#detected-workspace caption="Auto-detected text-grid containment"}
┌──────────────────┐
│ Workspace        │
│ ┌──────────────┐ │
│ │   Sources    │ │
│ └──────────────┘ │
└──────────────────┘
```

The recognized figure [@detected-workspace] uses the same placement and reference mechanics as an explicit identified text-grid diagram. Weak punctuation or ordinary prose is not enough to qualify. A source may also contain an anonymous detected diagram, without a public figure ID or numeric reference.

## Native DiagramForge

DiagramForge accepts a subset of Mermaid-compatible descriptions and its own conceptual and wireframe languages. The active fence label is diagramforge. The retired external Mermaid fence is not an alias.

The appendix contains one meaningful example of each of the 22 native kinds at the pinned dependency revision. A wireframe in that appendix is a hypothetical design illustration, not an implemented interface.

The corporate theme is selected in the workspace configuration. Monochrome, dark and presentation alternatives are supplied as native JSON. A native source theme takes precedence over that workspace choice, as the following small figure illustrates.

```diagramforge {#theme-override caption="Native neutral theme override"}
---
theme: neutral
---
flowchart LR
  A[Source] --> B[Build]
  B --> C[Result]
```

The default theme and a source override can look different while expressing identical semantics. Theme colors do not guarantee readability of every possible graph. Keep labels short, use adequate figure space and inspect actual rendered results. Source-specific Venn styles and native ring colors may differ from the ordinary node palette.

## Native graphics

The native graphics language combines Markdown text, tables, icons, shapes, quantitative bars and routed connections into a static SVG. Its workspace theme is independent of `diagrams.diagramforgeTheme`; this example explicitly selects the built-in light graphics theme.

The [three-path atlas illustration](#atlas-native-graphics-topic) shows how character-grid, DiagramForge and native-graphics sources meet at the shared SVG boundary before DOCX figure or PPTX picture placement. It is an authored example, not a usage or performance comparison.

To preview the atlas figure from the extracted example workspace:

```powershell
yadg graphics preview --source chapters/10-diagram-atlas.md --id atlas-native-graphics --workspace . --output atlas-native-graphics.svg
```

The output SVG is a picture in the Office artifact. Native text and other surrounding content remain editable.

The [diagram atlas](#diagram-atlas) includes 22 DiagramForge kinds and one native-graphics figure. It is an illustrated reference, not a compatibility or performance matrix.

## User SVG and quantitative compositions

YADG has three built-in SVG producers: text-grid diagrams, DiagramForge and native graphics. You can also supply your own SVG as an identified lowercase `svg` fence or a local `.svg` image. The source is embedded as a vector picture, not editable Office shapes. You own its graphic content, complexity, visual quality and compatibility with the chosen Office consumer. YADG checks the existing passive embedding boundary (well-formed XML, no DTD, active content, external resources or `xml:base`) and requires positive finite intrinsic width and height in SVG user units or px and a valid `viewBox`. Local paths are source-relative, within the effective workspace root, without linked path components; SVG files use UTF-8. Invalid or missing SVG is fatal even in YOLO. Fenced bodies are literal, not value-substituted. PNG and JPEG support is unchanged.

```svg {#authored-vector caption="User-authored vector example"}
<svg xmlns="http://www.w3.org/2000/svg" width="360" height="100" viewBox="0 0 360 100">
  <rect x="2" y="2" width="356" height="96" rx="8" fill="#F2F6FA" stroke="#607D98"/>
  <path d="M24 50h58m-10-10 10 10-10 10" fill="none" stroke="#244B70" stroke-width="3"/>
  <text x="100" y="57" font-family="sans-serif" font-size="18" fill="#244B70">Authored SVG</text>
</svg>
```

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
