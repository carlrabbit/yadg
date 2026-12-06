```graphic {#contract-k001 caption="Castoro's investment loan"}
version: 1

::: grid {width=720 columns=2 gap=36}
  ::: card {#contract span=2}
    ## K001 · Castoro Holzwerke

    Investment loan

    ::: row {gap=24}
      ::: text {style=metric weight=1}
        # 1.000 BT
      :::
      ::: table {weight=2 style=properties}
        | Property | Value |
        |---|---:|
        | Rate | 4 % fixed |
        | Maturity | 31.12.2027 |
        | Amortization | Bullet |
      :::
    :::
  :::

  ::: card {#interest}
    ### Interest Leg

    | Date | Amount |
    |---|---:|
    | 31.03. | 10 BT |
    | 30.06. | 10 BT |
    | 30.09. | 10 BT |
    | 31.12. | 10 BT |

    ::: spacer {grow=1}
    :::

    ---

    **Total: 40 BT**
  :::

  ::: card {#principal}
    ### Principal Leg

    | Date | Amount |
    |---|---:|
    | 31.12. | 1.000 BT |

    ::: spacer {grow=1}
    :::

    ---

    **Total: 1.000 BT**
  :::
:::

junction split {x=contract.bottom y="contract.bottom interest.top"}
connect contract.bottom -> split
connect split -> interest.top
connect split -> principal.top
```
