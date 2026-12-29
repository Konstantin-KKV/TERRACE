# A05 / F11 · Calendar exposure and the two travel policies

The unmodified pilot at c223eb4e reproduced **413 / 652** for travel in years 26–50, seed 99. Crew produced **412 / 652**. These are visits where the harness could not pursue a first-choice activity. They do not measure an empty interface. At the same cadence both profiles had other tested activities on every one of those visits.

## Method

The instrumented harness on the e5cdf558 game observes each calendar day, including days when the player does nothing. Only a scheduled visit may change employment, execute an activity or spend time on home life. The visit counter, including the policy's print interval, advances only on a visit. Off-day selection is hypothetical with existing employment. Day values answer whether the sampled player could make that choice in the observed state. They do not estimate the remainder of an alternative career.

Use the machine in [control](PHASE_9_CONTROL.md) and a fresh output directory per run. In a shell set `d` to an unused path and `h` to the built Debug/net8.0/Terrace.SimulationHarness.dll.

```sh
/usr/bin/time -lp dotnet "$h" --career-cadence 50 99 "$d" travel fortnight >"$d.log" 2>&1
python3 -B tools/qa/phase9_cadence.py "$d" --control "$reference"
python3 -B tools/qa/test_phase9_cadence.py
```

Generate each uninstrumented reference separately on c223eb4e with `--career-horizon 50 99 "$reference" travel` or crew. The comparison applies to fortnight runs. Week starts the same day and visits every seven days. Offset starts three days later and repeats fortnightly. Fixture visits occur seven days before any unbooked personal fixture or 14 days since the previous visit, whichever comes first. The harness limits **its own** ticket search to 28 days. This is not a game-wide booking rule. A personally paid ticket differs from going with the group or helping on matchday.

## Measured intervals

[Checkpoint CSV](PHASE_9_CADENCE.csv) covers twenty completed runs, including nine through 50 years, nine through 25 and two through 10, reload consistency and elapsed time. All ten fortnight files matched their separately restored controls byte for byte. Checks include date, character, ledger, source seed, compressed hash and reserialization. Each of the original four daily traces contains 18,263 observations. Direct negative tests rejected invalid scheduling and simultaneous contribution overrides before creating a folder. Five Python tests cover gaps, skipped observations, damaged files, off-visit choices and control drift.

| Years 26–50, 9,132 days | No preferred / visits | No primary | No match within 28d at misses | Preferred days | Ticket days | Median / longest quiet days | Personal trips booked |
|---|---:|---:|---:|---:|---:|---:|---:|
| Travel fortnight | 413 / 652 | 0 | 408 | 2,355 | 1,211 | 9 / 149 | 149 |
| Travel weekly | 1,013 / 1,304 | 0 | 897 | 1,493 | 608 | 11 / 151 | 149 |
| Travel +3 days | 411 / 653 | 0 | 410 | 2,427 | 1,374 | 9 / 146 | 150 |
| Travel fixture | 410 / 654 | 2 | 408 | 2,298 | 1,188 | 11 / 151 | 150 |
| Crew fortnight | 412 / 652 | 0 | 408 | 2,375 | 1,144 | 10 / 145 | 72 |
| Crew weekly | 1,016 / 1,304 | 1 | 896 | 1,429 | 587 | 11 / 150 | 75 |
| Crew +3 days | 412 / 653 | 0 | 406 | 2,230 | 1,043 | 11 / 147 | 72 |
| Crew fixture | 406 / 675 | 0 | 393 | 2,414 | 1,119 | 7 / 119 | 76 |
| Council fortnight | 180 / 652 | 0 | 180 | 8,606 | 2,342 | 6 / 6 | 31 |

Daily gaps count consecutive days with no eligible preferred kind. Intervals are clipped at checkpoints. The CSV median is the upper middle duration. Policy skips count separately. All four late windows had no retired days. For fortnight travel, 6,087 of 6,777 quiet days lacked a match inside the search horizon, 687 had only already-booked ticket reasons and three had other blocks. Increasing visit frequency reduced unbooked availability but did not change travel bookings. Weekly crew had an empty primary sample on 18 September 2058, 295 days to the next listed fixture. Its tested set omits ordinary local meetings, rest and family. Show a real remaining opportunity and the next date when relevant. Do not generate replacement invitations or move kickoffs to suit the probe.

Elapsed milliseconds include observation, decision evaluation and persistence across the run. The two clean horizon controls took 36.56 s and 27.69 s wall time respectively. Daily diagnostics ran concurrently with tests. The slowest of these four instrumented runs took 349.94 s wall time. Peak resident bytes come from macOS time for the process. A zero from the optional managed peak counter on this host means unavailable. Event definitions are per interval, repeated instances are not necessarily identical stories. No engagement or full regional acceptance follows from this sample. Raw daily ledger, cost and timing data remain in the private campaign QA folder.

## Expanded sample after 05ae2d5c

The 87 verified intervals contain 253,852 day records and 22,149 visits. They include travel and crew under four cadences, a regular supporter and a council career. Seed 99 council used fortnight and 2026 used fixture alignment. Both completed after the personal vote [load correction](PHASE_9_BALLOT.md) in a900f77f. Keep the failed pre-fix run out of totals. The other eighteen ran with the original instrumented harness. Process times are cumulative per run. Do not sum checkpoint durations.

For the comparison use the private cad7 trace directory and the two corrected council12 runs. Regeneration checks the underlying logs, dates, selection subsets, slot digests and run parameters. Run the separate paired test with Python 3.

```sh
python3 -B tools/qa/phase9_cadence.py cad7/{99,2026}-{travel,crew}-{fortnight,week,offset,fixture} cad7/{99-regular-fortnight,2026-regular-fixture} council12/{99-council-fortnight,2026-council-fixture}
python3 -B tools/qa/phase9_seed_pairs.py cad7
python3 -B tools/qa/test_phase9_seed_pairs.py
```

[Eight paired comparisons](PHASE_9_PAIRS.csv) have equal dates, clubs and identities for all 312 scheduled fixtures per pair. Of 300 played, **283 scorelines differ** per pair. All 9,131 daily records per pair match across the two seeds, including available actions, selections, cash and blocked ticket reasons. The travel policies select by upcoming date, existing commitments and affordability. The observed score variation did not change those opportunities. These policies cannot establish equality of all social histories or regional careers. Preserve random streams.

The two empty fixture-aligned travel observations are 21 August 2072 (booked, time and funding constraints) and 18 September 2072 (295 days until next match). All 180 council misses still offered the issue action, which the script takes only every third visit. Report these as policy skips. Frequency alone would misdiagnose both paths.

For matching active profiles flag any full season with no reachable relevant choice and no explained constraint, verify the displayed reason and next reachable alternative in the playable diary, and compare the daily gap distribution before and after each intervention. Inspect retired and inactive players separately. This establishes a review rule. Evaluating it in regional careers, measuring contact continuity and checking player comprehension are still open.
