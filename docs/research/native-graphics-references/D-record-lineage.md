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
