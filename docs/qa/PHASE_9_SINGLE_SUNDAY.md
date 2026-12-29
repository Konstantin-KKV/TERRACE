# A Sunday before the return trip

The German away decision for 15 August 2026 has a journey home on Sunday 16 August. In the previous [Home road](PHASE_9_HOME_ROAD.md) case, that return blocks all four prepaid family visits starting on 9 August. The player can now pay for 9 August alone. Committing to the journey first or the short visit first leads to the same calendar. A three-hour local visit cannot be added on the day of the return.

## Contract

- A single visit takes an hour of preparation and five personal units now. It reserves three hours on the next Sunday and adds up to 15 support only then. It cannot overlap a four-Sunday arrangement. Both options require the first bill. The familiar same-day visit is unchanged.
- The next household forecast credits the actual covered date. A carer with 48 due before booking saw 27 after booking and 35 the next week. No phantom coverage in intervening weeks. Simulated settlement survives a mode change, retains the private receipt, and cannot use the same debit twice. The single visit requires format 311. Earlier campaigns keep their own lowest compatible format until the new action is recorded.
- Build 201. 447 simulation and 275 selected persistence checks passed including four single-visit cases and mutations of the amount, action, visit, version and privacy. 68 Python tests passed. The restored 42d0d774 total is an earlier baseline.
- studio201, phase9_single_sunday.gd. Actual RU and EN controls at 125%, private fixtures from SingleSunday via TERRACE_QA_PRIORITIES_OUT. One-road keyboard case, support 75 to 90 with the coach trip retained. One-care pointer case, support 0 to 15 on 4 October, another Sunday offered. Both debited five only once and reloaded before and after the visit. The shorter right page ran out of visible content when scrolling to these actions. Follow-up in the work and match spread.

## Matched weekly runs

[Results](PHASE_9_SINGLE_SUNDAY.csv). Reproduce --regional-budget 5 SLOT 99 ROUTE in a new directory for each of the five [baseline](PHASE_9_REGIONAL_BUDGET.md) slots with road, family and sunday. Use phase9_regional_budget.py NEW_ROOT NEW.csv --family --against OLD_ROOT. All 30 one- and five-year endpoints verified. All 20 incumbent saves matched the original bytes. No unpaid household week. The two family policies both wait for support below 55 and keep an essentials reserve.

| Start | Road only home / away | Four Sundays home / away | Single Sundays home / away |
|---|---|---|---|
| 101 | 41 / 15 | 31 / 18 | 37 / 14 |
| 201 | 80 / 13 | 78 / 15 | 78 / 14 |
| 301 | 25 / 11 | 27 / 8 | 23 / 9 |
| 1501 | 59 / 7 | 54 / 5 | 55 / 11 |
| 1521 | 65 / 1 | 58 / 0 | 60 / 0 |

All five road controls finished at support zero, with 123 of 261 weekly observations at zero each. All five single-visit policies finished at 59 and never sampled zero, making 28 separate arrangements each. The four-Sunday policy needed only eight arrangements and finished at 76–89. The same final support across single-visit runs reflects this particular threshold and cadence. Attendance and remaining cash varied. This establishes situational value and a time cost. A single policy and seed do not settle long-run balance.
