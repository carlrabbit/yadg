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
