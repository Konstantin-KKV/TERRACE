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

[Checkpoint CSV](PHASE_9_CADENCE.csv) covers four completed runs, all five horizons, reload consistency and elapsed time. All ten fortnight files matched their separately restored controls byte for byte. Checks include date, character, ledger, source seed, compressed hash and reserialization. All four daily traces contain 18,263 observations. Direct negative tests rejected invalid scheduling and simultaneous contribution overrides before creating a folder. Five Python tests cover gaps, skipped observations, damaged files, off-visit choices and control drift.

| Years 26–50, 9,132 days | No preferred / visits | No primary | No match within 28d at misses | Preferred days | Ticket days | Median / longest quiet days | Personal trips booked |
|---|---:|---:|---:|---:|---:|---:|---:|
| Travel fortnight | 413 / 652 | 0 | 408 | 2,355 | 1,211 | 9 / 149 | 149 |
| Travel weekly | 1,013 / 1,304 | 0 | 897 | 1,493 | 608 | 11 / 151 | 149 |
| Crew fortnight | 412 / 652 | 0 | 408 | 2,375 | 1,144 | 10 / 145 | 72 |
| Crew weekly | 1,016 / 1,304 | 1 | 896 | 1,429 | 587 | 11 / 150 | 75 |

Daily gaps count consecutive days with no eligible preferred kind. Intervals are clipped at checkpoints. The CSV median is the upper middle duration. Policy skips count separately. All four late windows had no retired days. For fortnight travel, 6,087 of 6,777 quiet days lacked a match inside the search horizon, 687 had only already-booked ticket reasons and three had other blocks. Increasing visit frequency reduced unbooked availability but did not change travel bookings. Weekly crew had an empty primary sample on 18 September 2058, 295 days to the next listed fixture. Its tested set omits ordinary local meetings, rest and family. Show a real remaining opportunity and the next date when relevant. Do not generate replacement invitations or move kickoffs to suit the probe.

Elapsed milliseconds include observation, decision evaluation and persistence across the run. The two clean horizon controls took 36.56 s and 27.69 s wall time respectively. Daily diagnostics ran concurrently with tests. The slowest of these four instrumented runs took 349.94 s wall time. Peak resident bytes come from macOS time for the process. A zero from the optional managed peak counter on this host means unavailable. Event definitions are per interval, repeated instances are not necessarily identical stories. No engagement or full regional acceptance follows from this sample. Raw daily ledger, cost and timing data remain in the private campaign QA folder.
