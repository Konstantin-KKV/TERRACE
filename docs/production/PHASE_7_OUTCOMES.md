# Phase 7 · Career outcomes

## Current comparison · 4e743b4

The [July 2076 comparison](PHASE_7_MANDATES.md) and [36 before and after rows](PHASE_7_HOST_CONTROL.csv) are current. All 18 runs retained career continuity. North’s 39 declines all recovered. Both groups ended larger than at year one in every run. Teaching produced 86 new hosts including 41 lessons given by earlier learners.

## Earlier comparison

Elena Sokolova at Railway, 1 July 2026 to 1 July 2076. The player policy runs every 14 days. Arrows compare the previous verified run with the current run. Pairs list seed 2026 then 99. Equal results appear once. Family low is the minimum **observed** at years 1, 5, 10, 25 and 50. Values between checkpoints are unknown.

| Policy | Health | Savings | Family low | Family at year 50 | Visits | Railway members | North members |
|---|---|---|---|---|---|---|---|
| passive | 80 → 80 | 274 → 274 | 0 | 0 | 75 | 3 | 47 |
| travel | 100 → 87 | 204 → 185 | 54 | 55 | 297 | 3 | 47 |
| council | 100 → 94 / 90 | 1349.8 / 1334.8 → 406.8 / 434.3 | 48 / 46 | 63 / 50 | 160 / 165 | 34 / 40 | 18 / 12 |
| handover | 100 → 82 / 87 | 828.8 / 917.8 → 410.8 / 400.8 | 48 / 46 | 60 / 53 | 171 / 178 | 36 / 42 | 15 / 9 |
| defer | 100 → 83 / 97 | 760.8 / 803.8 → 409.3 / 422.3 | 48 / 46 | 60 / 69 | 171 / 179 | 36 / 42 | 15 / 9 |
| crew | 100 → 97 | 443 → 195 | 42 | 65 | 240 | 3 | 47 |
| household | 100 → 70 / 81 | 4159.8 / 4225.8 → 1474.8 / 1488.3 | 40 | 50 / 58 | 142 | 47 / 45 | 5 / 7 |
| press | 100 → 79 | 4396.4 → 533.9 | 29 | 29 | 245 | 3 | 47 |
| recovery | 97 → 78 / 86 | 366 → 389.7 / 379.5 | 0 | 15 / 0 | 160 / 158 | 37 / 35 | 15 / 17 |

Full health fell from 14 to 0 of 18 endpoints. Family support reached zero at a checkpoint in 4 runs and ended there in 3. Low support remains a risk even when bills are affordable.

## What changed for the player

* In the seed 2026 press career, 3629.5 more went to household essentials, 143 more to home help and 145 more to fares. Spending on family visits fell by 55. Rest sessions rose from 4 to 216. The ledger explains the savings difference. Several systems changed together.
* Both carer runs had 5 underfunded weeks in year one, leaving 160 of needs unmet. Later intervals had 0 short weeks. Family support ended at 15 / 0.
* Handover produced 31 / 36 historical lessons against 0 when deferred. The two policies finished with the same Railway roster size in each seed. The household route worked 69 / 68 station shifts. Its savings were highest despite the lowest endpoint health in seed 2026.

## Growth can hide years of decline

From year one, each admission and departure in the history was applied to the headcount and checked at each later checkpoint. North fell below its previous peak 71 times and regained that headcount 71 times. Railway had 0 such declines. At year 50, 36 of 36 group histories ended above their year-one size. Repeated histories across policies count separately.

The longest completed decline was North under household, seed 99. Membership fell below 6 on 2038-09-18, reached 4 and recovered to 6 on 2058-07-10. It ended at 7.

* 2038-09-18 · Aida Karimova left North Stand Collective after missing out on away seats in 3 seasons.

* 2040-09-18 · Nikita Lebedev left North Stand Collective after missing out on away seats in 3 seasons.

* 2047-07-10 · Alina Frolova was admitted to North Stand Collective on the recommendation of Mikhail Orlov.

* 2052-10-13 · Mikhail Orlov helped Alina Frolova learn mentorship from the old programme.

* 2058-07-10 · Darya Krylova was admitted to North Stand Collective on the recommendation of Mikhail Orlov.

North ended with Polina Davydova in charge. Railway finished with 45 members and 8790 in the treasury, compared with 46 members and 8810 previously. The same seed under passive play left North with Polina Nazarova and 47 members. Restoring headcount does not establish restored trust. The two-group pilot leaves sustained decline, financial collapse and player engagement in larger worlds open.

Reproduce with `python3 -B tools/qa/phase7_outcomes.py` from the repository root. The default inputs are `Local-TERRACE/phase7-verified` and `Local-TERRACE/p7-closure`. Each needs both seed folders, comparison CSVs, logs and compressed checkpoints.
