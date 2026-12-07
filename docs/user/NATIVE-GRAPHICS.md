# Native graphics

The `graphic` fence describes a static composition that YADG measures and renders as passive SVG. Use it for data-bearing technical figures with authored layout and relationships. Use [DiagramForge](BOX-DIAGRAMS.md) for ordinary semantic diagrams and mockups. Both producers remain available.

````markdown
```graphic {#capacity caption="Illustrative capacity"}
version: 1

::: stack {width=520 gap=16}
  ::: card {#source style=accent}
    ## Source
    :icon[banknotes] **800 BT** market valuation
  :::
  ::: bar {value=640 max=800}
  :::
:::
```
````

The fence needs a unique figure ID. A caption is optional. Its body starts with `version: 1` and one `stack`, `row`, `grid` or `card` root. The ten v1 directives are `stack`, `row`, `grid`, `card`, `text`, `table`, `spacer`, `icon`, `shape` and `bar`. Markdown headings, paragraphs, emphasis, inline code, line breaks and pipe tables are supported inside applicable directives. Grid placement, fixed/automatic/fractional tracks, named anchors, junctions, waypoints, connectors and the built-in Heroicons outline set are available.

Preview one graphic from a Markdown file without building an Office document:

```powershell
yadg graphics preview --source content.md --id capacity --output capacity.svg
```

Omit `--id` only when the file contains one graphic. `--config authoring.yaml` loads an explicit direct configuration, or `--workspace C:\work\project` loads that workspace's `YADG.md`; do not pass both. Configure the built-in palette with `graphics: { theme: light }` or `dark`. A relative JSON theme path is resolved from the selected configuration file and cannot escape its directory.

The renderer preserves authored text and data. Unbreakable text may expand an authored size; unknown icons use a visible placeholder; invalid bar proportions remain visible as text with a warning. Malformed structure, unsafe SVG content and ambiguous references fail. SVG is static and passive. It does not create editable Office shapes, perform automatic graph layout, fetch remote resources, distribute fonts, or provide full Unicode shaping. Office may substitute the named fallback fonts. Review rendered figures at their intended placement size.
