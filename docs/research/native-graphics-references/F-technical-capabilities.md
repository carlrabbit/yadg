# Technical reference — explicit geometry

Normal-case fixture. Heading and standalone icons, exact outermost data-cell anchor, ordered waypoints in reserved corridor, all four shapes. Preserve content and waypoints; no expected presentation fallback.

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
