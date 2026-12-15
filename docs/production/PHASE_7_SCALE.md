# Phase 7 · Synthetic scale measurements

## Two-season continuation · 2c11fb7

Run `dotnet tools/Terrace.SimulationHarness/bin/Release/net8.0/Terrace.SimulationHarness.dll --scale-seasons 2026 <new-directory>` after a Release build. Repeat with seed 99. These pilot groups and supporters are fictional stress data. Every year ends with cash reconciliation, membership uniqueness, fixture checks and a validated gzip save. The second year compares the continuing simulation to an independently loaded first year.

The 200-group case produced 39,304 directed recognition records. Searching the growing relationship list for every witnessed pair raised year-two CPU work sharply. The season now indexes existing directed pairs once and sorts the visitors once. A pair is processed once per season. New edges append. The index dies at the end of the seasonal pass. All eight seed 2026 full-state hashes and their replay hashes stayed identical across the change. The 99 run agreed with its own continuations.

| Groups / selected roster | Year two before, ms | Year two after, ms | Seed 99 after, ms | People at end | Paid outcomes | Stamps |
|---|---:|---:|---:|---:|---:|---:|
| 2 / 200 | 95.34 | 99.11 | 65.99 | 213 | 10 | 24 |
| 10 / 10 | 48.44 | 47.74 | 42.37 | 103 | 98 | 820 |
| 50 / 10 | 1026.43 | 427.26 | 280.59 | 503 | 538 | 4800 |
| 200 / 10 | 24483.43 | 2313.24 | 1352.28 | 2003 | 2188 | 19732 |

Single wall-clock observations under concurrent load. In the largest case the first year varied from 495 to 1,309 ms in the two seed 2026 runs. The result supports the optimization on the dense second season. It does not establish a general speed multiplier. The full-detail 200-group control still grew to 51,805 history entries and 13,663,997 compressed bytes after two years. No skipping of distant organizations is enabled by this index.

The independent ten-season Serrandia control (`--regional-pyramid-benchmark 10 1403`) started with 12 groups and 48 founders. By 2035 it had 156 supporters, 471 paid matchdays, 26 exchanges and 94 community bookings. There were ten promotion decisions. The full save matched replay. The comparison with NPC planning off retained 48 supporters and recorded no bookings. Turning off planning is a negative control and would not be a valid distant-world mode.

## Earlier 32-day measurements

The largest sample used 200 supporter organizations and 1,999 characters. In the first seed 2026 run, 32 days took a median 220 ms, a compressed save took 94 ms and a validated load took 142 ms. The two-group run with 200 selected members took 1.83 ms to simulate the same interval. These are separate workloads. The first is the stronger candidate for profiling at the next world expansion.

## Reproduce the sample

Run from the repository root with .NET 8. This opt-in harness creates its own fictional worlds. Each invocation requires a new output directory. Keep the output separate from player slots.

```sh
dotnet build tools/Terrace.SimulationHarness -c Release
tool=tools/Terrace.SimulationHarness/bin/Release/net8.0/Terrace.SimulationHarness.dll
mkdir -p Local-TERRACE
out=$(mktemp -d "$PWD/Local-TERRACE/scale.XXXXXX")
dotnet "$tool" --scale-sample 2026 "$out/first"
dotnet "$tool" --scale-sample 99 "$out/second"
dotnet "$tool" --scale-sample 2026 "$out/repeat"
```

Each invocation runs one full two-member warmup, then three fresh trials of each case. Each `g<groups>-r<roster>.json` records every timing, per-column medians, runtime, financial and attendance facts, and full SHA-256 digests. Its trial folders contain gzip checkpoints and both continuations. Compare the complete `facts` objects between the first and repeat processes on the same runtime before evaluating any optimization. The compressed digest can change with runtime or encoding. Timing is excluded from digest comparisons. An existing output directory, malformed invocation, ledger mismatch, inconsistent seating or differing repeat or replay hashes produces a nonzero exit.

## Workload

- Start with a new fictional four-club pilot on 1 July 2026. Preserve both founding groups and their finances. Add eligible regular members to North Stand Collective. In larger worlds add independent ten-person groups, each with a logistics organizer and nine regulars, 1,000 cash, and a club assigned in round-robin order. Railway Terrace Group keeps its two members. Fixed fictional IDs leave the campaign ID sequence intact.
- **Roster series** keeps two groups and varies the selected group from 2 to 200. **World series** keeps the selected group at 10 and varies total group count from 2 to 200. The 2 × 10 row belongs to both. Character counts include seven people outside these groups.
- Measure campaign creation and live pilot initialization together. Measure a selected roster projection and travel quotes as the mean of ten calls to each per trial. Council measures one complete authority query. Contacts measures one full sweep of all other groups' iceberg projections for the selected observer. These queries must leave the campaign ID sequence unchanged.
- Quote the lowest fare covering the whole selected roster, then deliberately purchase the same 90-unit rail option for each sample. Measure one uninterrupted advance of 32 days through 2 August, spanning four fixtures and one dues cycle. Check actual attendance, missed places, stamps and the payment. Reconcile every group's cash with its own signed transactions. Save using the production gzip writer and load using the production validator. The two timers include their respective disk operations.
- Advance both the loaded and original worlds through 9 August. The next match round must produce identical compressed saves. Independent trials must reproduce both the checkpoint and continuation hashes as well as all reported facts. This verification work is outside the advance, save and load timers.

## Observations

Release, .NET 8.0.34 X64, first seed 2026 process. Timings are milliseconds. Allocations cover the simulation thread during the 32-day advance, in KiB. They measure cumulative allocations, separate from resident or peak memory.

| Groups | Selected | People | Create | Eligibility | Council | Contacts | Advance | Alloc KiB | Save | Load | Gzip bytes |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | 2 | 11 | 0.14 | 0.018 | 0.045 | 0.047 | 0.78 | 182 | 20.37 | 1.33 | 8,720 |
| 2 | 10 | 19 | 0.15 | 0.259 | 0.069 | 0.053 | 1.06 | 201 | 21.96 | 4.00 | 10,585 |
| 2 | 50 | 59 | 0.17 | 0.839 | 0.171 | 0.056 | 0.99 | 292 | 20.33 | 2.21 | 18,496 |
| 2 | 200 | 209 | 0.26 | 1.058 | 0.573 | 0.060 | 1.83 | 630 | 22.45 | 4.91 | 45,670 |
| 10 | 10 | 99 | 0.20 | 0.209 | 0.063 | 0.153 | 6.05 | 2,128 | 23.18 | 6.04 | 50,742 |
| 50 | 10 | 499 | 0.66 | 0.361 | 0.093 | 0.693 | 41.29 | 11,889 | 38.95 | 36.38 | 242,229 |
| 200 | 10 | 1,999 | 2.11 | 0.291 | 0.097 | 7.087 | 219.68 | 48,850 | 93.53 | 142.22 | 952,755 |

Both seeds gave the following membership and cash results. Membership counts stayed constant through this short window. Each selected member appeared in the authority query. The full fare column records the cheapest quoted full journey and whether the opening balance covered it. The selected group started with 1,000 cash. Plans and stamps include NPC groups.

| Groups | Selected | Total members | Full fare | Attended / missed | Selected cash after | World cash before → after | Plans | Stamps |
|---:|---:|---:|---|---:|---:|---:|---:|---:|
| 2 | 2 | 4 | 90 yes | 2 / 0 | 930 | 1,620 → 1,400 | 3 | 6 |
| 2 | 10 | 12 | 370 yes | 3 / 7 | 1,010 | 1,620 → 1,480 | 3 | 7 |
| 2 | 50 | 52 | 1,370 no | 3 / 47 | 1,410 | 1,620 → 1,880 | 3 | 7 |
| 2 | 200 | 202 | 5,000 no | 3 / 197 | 2,910 | 1,620 → 3,380 | 3 | 7 |
| 10 | 10 | 92 | 370 yes | 3 / 7 | 1,010 | 9,620 → 6,520 | 19 | 167 |
| 50 | 10 | 492 | 370 yes | 3 / 7 | 1,010 | 49,620 → 31,720 | 99 | 967 |
| 200 | 10 | 1,992 | 370 yes | 3 / 7 | 1,010 | 199,620 → 126,220 | 399 | 3,967 |

All 63 measured trials across three processes passed replay checks. Seed 99 at 200 groups gave medians of 244.23 ms for advance, 97.18 ms for save and 142.65 ms for load. A separate seed 2026 process matched all seven original fact sets, including both digests. Its corresponding times were 209.69, 85.10 and 162.64 ms. Small timing differences are unsuitable as acceptance thresholds.

## Limits and next checks

This samples backend work in a short pilot interval. The synthetic population shares four clubs and has sparse social ties. The tool does not exercise a larger geography, season-close succession and contacts, branch splits, multi-year retention, or a full 200-passenger trip. The fixed rail choice isolates seat pressure and cannot establish strategy balance. The measured drop in aggregate cash warrants comparing full seasons and different travel choices before drawing conclusions about solvency.

Godot startup, drawing, visible row counts, input latency, audio and native architecture checks remain separate. The run isolates the highest-cost stages but cannot attribute their costs to individual methods. Profile NPC settlement, memory allocation and load validation on the same seed before changing them. Keep these samples alongside the regional benchmark and long campaign controls for D2, G2 and K2.

## Remote attendance · cf2eef8

[SeasonWitnesses](../../src/Terrace.Simulation/SeasonWitnesses.cs) summarizes the intersections of paid journeys for organizations outside the current player and affiliate circle. Selection and membership are read for each season. The complete receipts stay available for promotion into the active group, other questions and later saves. The [takeover test](../../tests/Terrace.Simulation.Tests/RemoteSeasonTests.cs) puts both sections in the background, then selects Railway in the next season. The earlier memories and four plans survive, and only the other group automatically increases its familiarity.

The same two-season command produced 16 new group/year rows. All 32 files, including the resumed versions, matched the full-detail controls byte for byte. At 200 groups the second year took 1,347.19 ms in seed 2026 and 1,610.99 ms in seed 99, against 2,313.24 and 1,352.28 ms with only the relationship index. Under shared load the change went in different directions. Treat equivalence and the bounded number of witness IDs as established. The timing sample cannot support a universal speed claim. In Serrandia all ten promotions and the aggregate totals above were preserved with an independently resumed campaign.

The cost reduction applies only to seasonal recognition. The simulator still handles paid plans, sensitive event dates, leader eligibility and balances at full detail. Expand aggregation only where a comparable replay control exists.
