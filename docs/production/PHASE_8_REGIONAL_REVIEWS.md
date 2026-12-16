# Linked ownership and admission decisions

## Why the regional leagues were quiet

In two [observer controls](PHASE_8_PEER_INSTITUTIONS.csv), both linked worlds went 100 seasons without a transfer of club ownership or an association hearing. The original case opened only on explicit request in the domestic pilot. That pilot still exists. Its player trigger stays confined to that setting. The new route uses fictional membership trusts, cooperatives and operating partners. It makes no claim about German or Serbian ownership or entry law.

## What changes in play

After at least four completed top-flight seasons, a July 25 review can consider a club relegated again in the last six years. The actual division movement history supplies the two latest records. The simulation looks at paid home visits in the prior year and the number of repeated drops. Stronger home attendance can sustain the incumbent. Weak attendance raises pressure. A separate seeded draw by association and summer leaves room for no sale. No identity attribute or selected observer is part of the draw.

The prior trust remains in place for ten days. The new operator and the association have separate responsibilities. An ownership announcement links back to the division changes. It opens the existing independent 21-day consultation, sponsorship, voting, admission, appeal and license mechanisms. The ruling carries a further 14-day notice. Country groups can see which club actually changed hands, open the dated source, and distinguish the announcement from enforcement. Money and attendance still use the original transactions and resolved fixtures.

Only one case per country can exist at once in this model. A transfer is permanent here. The recurring decisions are about admission. Commercial valuation, later ownership changes, independent club constitutions, broader politics, real legislation and unrelated policy domains are outside this first intervention.

## Verification

- `RegionalReviewTests` advances the linked game for five years, changes the observer, pays from the correct group, tests duplicate refusal, obtains independent federation clearance, verifies the ruling and exercises four corrupted records. Format 64 is required only when this proof exists or a newer feature is used. Older linked saves keep their history. There is no retrospective transfer.
- `Terrace.CityStudy --linked DIRECTORY 99 50` generates the [50-season series](PHASE_8_REGIONAL_FIFTY.csv). Use another directory and seed 2026 for the 10-year comparison. Read the July checkpoints with `--linked-institutions` for the [paired observations](PHASE_8_REGIONAL_INSTITUTIONS.csv). The 50th year in the busy run took 10.717 s. Save took 26.215 s and load 20.236 s. The compressed file was 95,529,361 bytes.
- For the native route use `--regional-slot DIRECTORY/year-5.json.gz FRESH_PATH` from seed 99, then `python3 -B tools/qa/phase8_native.py --regional-slot FRESH_PATH --only regional hearing`. The rehearsal uses a private copy and the game commands. On the integrated host the linked file came from the earlier seed-99 control. The route checks it stays unchanged.
- At 35a804f RU 1280×720 and EN 1920×1080 passed from July 24 through August 29, 2031. There was no manual ownership action. The case showed two relegations and 15 attendances on three home bookings. The source matched the notice. The takeover became effective on August 4. The August 15 decision took effect on August 29 and survived a second reload. The original RU paid evidence case also passed.

| Seed | Years | Cases | Transfers | Hearings | Group decisions in last season | Other than dues and match reviews |
|---|---:|---:|---:|---:|---:|---:|
| 99 | 10 | 1 | 1 | 1 | 139 | 18 |
| 2026 | 10 | 1 | 1 | 2 | 132 | 13 |
| 99 | 25 | 2 | 2 | 5 | 141 | 18 |
| 99 | 50 | 2 | 2 | 12 | 119 | 16 |

The first club was the same in these two cases. Dates differed by a year, 2031 and 2032. The second world had 25 visits on five home orders. No boycott was observed in either intervention series. Late recurring choices remain concentrated. Do not equate 12 hearings with 12 reforms or count a 100-year control as a 100-year run after this intervention.
