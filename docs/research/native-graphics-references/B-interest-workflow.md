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
