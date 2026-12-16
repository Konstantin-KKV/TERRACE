# Phase 8 · When the same people lose paid places

Scope includes P8-044, 100, 116, 117, 120 and 781 in recurring council play. The comparison starts at `9f4af69` and uses the [existing matched pilot](PHASE_8_STRATEGY_BALANCE.md). No new save fields, annual exit targets, or random departure rolls were added.

## Evidence and remedy

The previous council review treated one away visit as sufficient support for the whole season. In the seed 99 expansion history one member had more missed paid places than visits in 27 consecutive seasons. In 2075 alone 38 members each had one confirmed visit and two missed paid places. None had raised a case. In the simulated NPC review, repeatedly missing more trips than a person could take already mattered.

The player group now uses the same three-season threshold over five years for an individual with some attendance but a shortfall. Each season contributes at most once. The count uses paid away receipts from the same competition and names on the corresponding staffing shortfalls. A sold-out vehicle, an unbooked game and an access refusal cannot create a paid shortfall. A full season with no away visit and a named paid shortfall keeps its earlier route.

An unresolved request gives the council a season to restore coverage. If another year ends with more missed places than visits, an ordinary member can take a break. A completed repair or return clears previous complaints from the next assessment. The existing two-season rule for leaving after an unsupported break still applies. History and archived visits survive. The membership register filters active requests and people on leave, links the individual file to its exact paid shortfall, and explains how support can recover.

Two issues surfaced in the recovery experiment.

- When several riders had the same latest journey, static ordering gave some a third turn before others had a second. Equal dates now prefer fewer actual paid trips in this competition season, after the existing staffing and waiting priorities.
- Two sold-out rail allocations could show zero missed **paid** places while leaving most of the group behind. Conversely, one missing name could block every return. A trusted ally and complete attendance on at least two paid away bookings remain recovery routes. Rotation is also credible after at least three paid trips if no affected rider missed more than they took and every exclusion was a documented staffing shortage. One ordinary regular who attended every trip can share one repeat turn. Returning requires enough distinct such turns for at least half the fixtures. This estimates room for a return without promising a ticket or changing any past receipt.

### Reproduce

```bash
dotnet build Terrace.sln
h=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
python3 -B tools/qa/phase8_strategy_balance.py "$h" Local-TERRACE/retention --strict
python3 -B tools/qa/phase8_retention_check.py Local-TERRACE/retention
```

The first command after building runs two campaigns at a time in a fresh directory. The independent check reads each compressed checkpoint and compares the SHA-256 digest, season, member, confirmed passenger lists, unconfirmed names, previous case and outcome. The before columns come from the prior grid's `after` rows. The [checkpoint extract](PHASE_8_RETENTION.csv) records the 160 observed checkpoints, including individual save digests.

### Case checks

The managed simulation and persistence test plays forward from an ordinary seed 99 campaign. It takes a private fork after the first real pause. The original course results in a resignation. Two cheap rail allocations on a copy leave the member on a break. Appointing a coordinator and spreading confirmed places across the same group lets the member return while the recovered group's paid receipts still include some shortages. The test checks the actual named member, reloads each branch and rejects a complaint whose source was replaced by a different season's receipt.

The native route uses `TERRACE_QA_CAREER_SLOT` pointing to the absolute path of `seed99/expansion/expansion-25.json` in the fresh grid. Use `--script "$PWD/tools/qa/phase8_retention_route.gd" -- --language=ru --qa-draw --capacity` with the native Godot client. Add `--leave --keyboard` for the second member. The fixture contains six open requests and three people on a break. The route toggles the filter, searches a named member, verifies the paid evidence against the file, opens the exact archive receipt and confirms that looking it up and reloading did not change membership, transactions or history.

### Replayed outcomes

All 32 campaigns passed byte-identical save/load and both independent checks at years 1, 5, 10, 25 and 50. Cash, total visits, paid shortfalls, active membership and departures were unchanged at all three checkpoints through year 10. The tie correction changes some individual passengers earlier, so only 40 of the 160 files matched the previous build byte for byte.

| Policy | Starts | Exits before → after | Active at 50 | Requests / repaired | Cash at 50 | Visits by 50 |
|---|---:|---|---:|---|---:|---:|
| Council expansion | 10 | 0 → 17 | 35 | 76 / 59 | 3,025–3,355 | 5,642–5,677 |
| Standing delegate | 10 | 0 → 2 | 50 | 56 / 50 | 6,980–7,190 | 7,787 |
| Targeted handovers | 2 | 0 → 0 | 50 | 20 / 11 | 6,675 | 8,045 |
| Controlled growth | 2 | 0 → 0 | 29 | 0 / 0 | 2,625–2,645 | 5,434–5,435 |
| Balanced | 2 | 0 → 0 | 26 | 0 / 0 | 3,765–3,785 | 4,487–4,519 |

Of 1,360 named issues, 1,112 were repaired, 194 led to breaks and 54 remained open. The 190 departures followed the required waiting period. The last two targeted campaigns ended with two people on leave each. The fixed policies produced no returns before year 50. The fork test independently demonstrates a return after changing course. This leaves an important playtest question about whether players notice and respond to the risk early enough.

The ten expansion pairs still match on candidates and match results. Once people leave, the group can choose smaller transport bundles and buy fewer materials. Real order terms and agenda histories diverged in all ten pairs. The cash gap does not isolate a pure staffing effect. The two targeted starts recorded more visits but less cash than their standing-delegate counterparts. The three non-recruiting comparison policies each still had two active members. Broader retention, asset identity, regional behavior and generational variety remain separate acceptance work.

The final build passed with no warnings. Scoped .NET tests passed 110 simulation and 99 persistence cases. Godot 4.7.2 passed four named receipt checks, including Russian 1280×720 and English 1920×1080 with the active request by pointer and the break by keyboard. The previous paid slot still confirmed 24 after a switch and 16 with a busy lead in two further native runs.
