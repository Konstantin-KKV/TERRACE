# F10 · F11 · Household trade-offs across five starts

Same nonleader within a slot, 1 July 2026 start, seed 99, Home goal, same seven-day cadence and ordinary player commands. Six policies in each slot. [Cumulative data](PHASE_9_REGIONAL_BUDGET.csv) at one and five years. No daily opportunity estimates from weekly observations.

| Slot | Quiet cash / unpaid weeks | Notice cash / unpaid weeks | Local home stamps | Road home / away | Family home / away / final support | Work cash / final health / weeks seen below 40 |
|---|---:|---:|---:|---:|---:|---:|
| Serbia 101 | 4.80 / 29 | 920.20 / 0 | 54 | 41 / 15 | 31 / 18 / 83 | 5591.46 / 29 / 252 |
| Germany 201 | 1189.60 / 0 | 2329.60 / 0 | 85 | 80 / 13 | 78 / 15 / 83 | 7495.92 / 24 / 250 |
| Belarus 301 | 1.20 / 39 | 685.30 / 0 | 32 | 25 / 11 | 27 / 8 / 86 | 5070.70 / 68 / 221 |
| Brazil 1501 | 2.40 / 37 | 763.60 / 0 | 67 | 59 / 7 | 54 / 5 / 76 | 4609.59 / 16 / 250 |
| Brazil 1521 | 2.40 / 37 | 763.60 / 0 | 63 | 65 / 1 | 58 / 0 / 89 | 5021.97 / 14 / 222 |

Quiet spends no player hours. Notice helps on 57 sampled weeks flagged by the [household forecast](PHASE_9_LAST_DAY.md) and buys no tickets. Neither sustains family support. In the other four paths the supporter tries to cook every second Wednesday or in a flagged week, then rests below 70 if two hours remain. There is one attempt at the next match in the following seven days. Ordinary tickets and [two nights](PHASE_9_OVERNIGHT.md) compete on total cost, time and availability. Leave at least 27 in both current cash and forecast cash after the next bill. Unavailable includes all official blocks including insufficient immediate funds. Unaffordable counts additional rejections by the reserve policy.

Local considers home only. Road considers either venue. Family also buys four Sundays below 55 support if the reserve allows. Work changes only Road's initial job to full time. The table counts every actual stamp. Across the 30 five-year endpoints there were 1,088 personal tickets, including 19 overnight, all attended. Of those 357 were shared with a group. Another 327 stamps have no personal ticket. The weekly strategy selected unusually safe tickets. It did not test disruptions. An unpaid week is a shortfall at settlement, with no new debt instrument.

Full-time pay wins on cash. A fixed Wednesday under full shifts cannot fit three hours of housework and two hours of rest. Health below 40 was observed on 221 to 252 of the 261 Wednesdays before acting. Missed recovery is a scheduling problem worth testing directly. A different day, a different rest priority or a lower travel load may change the result. No new penalty or wage adjustment follows from this one seed. Two Brazilian bases share the same quiet household economics and differ sharply on access to away grounds.

## Reproduce

Run the built Terrace.SimulationHarness with --regional-budget 5 SLOT 99 ROUTE fresh-root/SLOT-99-ROUTE for each slot and quiet, notice, family, local, road, work. tools/qa/phase9_regional_budget.py fresh-root new.csv reopens each pair, verifies its digest and compressed bytes, reconciles personal cash, dated commands, both rooms, paid hours, prepaid Sundays, ticket and passport records. Phase 9 tool suite 54 passed including negative controls. Local p9/economy160 has 30 campaigns, 60 identical reloads, raw logs and weekly traces. [Native work and travel](PHASE_9_OVERNIGHT.md) and [household choices](PHASE_9_LAST_DAY.md) exercise the underlying commands in both languages. These 30 campaigns used the actual simulation API. Human evaluation and the broader organizational policy matrix remain open.
