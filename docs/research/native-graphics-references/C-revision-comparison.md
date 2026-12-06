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
