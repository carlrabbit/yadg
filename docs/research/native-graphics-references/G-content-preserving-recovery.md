# Technical reference — recoverable source

Normal-mode success with warnings. Long identifier forces width recovery; missing trailing cell warns (R02 explicitly empty does not); unknown style and icon visibly recover; tiny-scale overflow shows original values; thick empty shape remains positive; coincident self-edge is visible.

```graphic {#content-recovery caption="Content-preserving recovery"}
version: 1

::: stack {width=240 padding=12 gap=18}
  ::: card {style=unknown-role}
    ## Recovery
    PreserveThisUnbreakableTechnicalIdentifierWithoutTruncation
    :icon[not-an-upstream-icon]: Unknown icon
  :::
  ::: table {columns="1fr 1fr"}
    | Record | Status |
    |---|---|
    | R01 |
    | R02 | |
  :::
  ::: bar {value=0.000000000002 max=0.000000000001}
  :::
  ::: shape {#loop kind=ellipse width=2 height=2 stroke-width=8 align=center}
  :::
:::

connect loop.top -> loop.top
```

Fatal contrast: replace R01 row with `| R01 | Ready | Unexpected data |`; reject, preserve prior output, never discard excess cell. Separate zero-height test: stack gap=0 padding=0 with only empty spacer and no connections -> positive intrinsic SVG height 1.
