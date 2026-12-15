# Phase 7 · performance and scale

## Phase 7.1 · native stand and campaign measurements

Use [the stand report](PHASE_71_STADIUM.md) for the 1080p measured scene and the distinction between scene FPS and animated stand updates. Use [the comparison](PHASE_71_BALANCE.md) for campaign wall times, compressed sizes and checkpoint metrics. These runs do not establish end-user hardware requirements.

Measured on an Intel Mac with Godot 4.7.2 .NET and the compatibility renderer. The native logs identified a Radeon Pro 5300. These measurements do not certify another processor or a graphics driver. No renderer replacement or unprofiled cache change was made.

## Different clocks measure different work

| Work | Observation | Boundary |
|---|---|---|
| Recurring group world, 50 seasons | 2,648 ms at seed 2026 and 3,118 ms at seed 99 | The harness's internal timer, 18,263 calendar days and 600 completed fixtures per world. No player decisions |
| Two regional seasons, seed 1403 | Creation 254 ms, first interval 273 ms, save 553 ms, validated load 176 ms, second interval 164 ms | Eight clubs, eight groups and 32 founders. The independently resumed checkpoint produced the same full save |
| 18 personal campaigns over 50 years | Wall clock 9.25–52.05 s per process, maximum resident set 124.2–162.7 MiB across runs | Includes policy previews every 14 days, reporting, five compressed checkpoints, reloading and byte comparisons. Up to three workers ran alongside other QA. These are elapsed observations under load |
| 50-year personal slots | 2,649,401–3,683,846 bytes compressed | Size varies with actual history and payments. The 90-file archive includes an index for each seed |
| Windowed 2076 handover | 4,284 ms reported by the Russian continue route | One 1600×900 run covering the resumed screen. It had a long diary. This is a latency concern and a single observation |

The group-only diagnostic reported 19,484,076 and 19,626,834 save bytes and about 182.7 and 181.6 MB cumulatively allocated. It reported no peak working set. The process memory observations above come from separate timed personal runs. Compare like scenarios before drawing conclusions about overhead.

## Continuing a career

Each existing checkpoint was independently loaded, compressed, opened a second time and advanced one day on both branches. A full JSON digest comparison verified identical state. The first advance timer includes creation of the live simulator. It excludes both file loads and rendering. Values in milliseconds come from 18 separate processes per horizon.

| Years | Min | Median | Max |
|---:|---:|---:|---:|
| 1 | 43.21 | 49.94 | 72.70 |
| 5 | 55.42 | 59.20 | 83.32 |
| 10 | 54.35 | 57.44 | 81.10 |
| 25 | 53.07 | 61.47 | 169.50 |
| 50 | 53.57 | 61.28 | 66.16 |

The [synthetic test](PHASE_7_SCALE.md) separately covers 200 organizations, 1,999 people and a 200-person selected group. Large worlds remain unproven for a whole season at this density. The next performance investigation should separate disk, validation, diary queries, portrait reads and layout on the same long slot. Compare fresh processes with repeat opens before optimizing. Preserve the earlier workshop cold and warm measurements as historical controls.

## Resume profile on the same slot

An instrumented repeat used `TERRACE_LOAD_TIMINGS=1` and `TERRACE_VALIDATION_TIMINGS=1` on the same Russian handover journey. Continue to the first accessible diary control took 4,171 ms. Read and decompression took 27.3 ms, JSON deserialization 856.7 ms and validation plus materialization 571.0 ms. Initial refresh reported 1,029.65 ms. The background loader and scene setup may overlap. The numbers should not be added as independent sequential stages.

Within that refresh the membership and progression section took 172.77 ms, diary records 68.50 ms and schedule 59.74 ms. After advancing a week, an in-process reload took 752.8 ms for the store and 599.37 ms for refresh. The second world had changed, so this is not a controlled cold versus warm speedup. The route confirmed the incumbent, diary and contacts after reload. Investigate serializer startup and repeated membership projections before adding caches. No validation was bypassed.

## Personal record validation on 50-year careers

The windowed press continuation spent 417–515 ms in personal validation across six loads. The loader scanned the whole history and ledger for each activity and ticket. It now reuses the existing per-load indexes for history, transactions and fixtures. Each lookup still considers all rows with the same identifier. Checks for date, owner, amount, record type and references remain in place.

For each archived seed 2026 checkpoint from 1 July 2076, three pairs of fresh harness processes ran `--replay-save` with both timing variables above. The middle pair ran the indexed variant first. Only the persistence assembly differed between the two executable directories. Each process loaded the original checkpoint, saved it compressed and reloaded that copy. The table shows median milliseconds before and after the change.

| Career | Personal validation on first load | Entire first load | Entire repeat load |
|---|---|---|---|
| Press | 351.52 → 15.68 | 1,972.9 → 1,702.1 | 967.2 → 839.5 |
| Handover | 204.67 → 21.73 | 1,631.2 → 1,412.3 | 785.3 → 463.1 |

All 12 runs advanced both restored worlds to 2 July. The full JSON digests matched within each run and across both variants for each career. The store timers include file access, decompression, deserialization, validation and materialization. They exclude scene construction, rendering and the advance itself. OS file caches were left intact. Three pairs per career give a local comparison under concurrent development load. Timing logs are in `Local-TERRACE/pacing-master/profile/{before,after}-{press,handover}-{1,2,3}.log`.

## Integrated campaigns · 15 December 2026

Eighteen 50-year careers ran with up to three workers. Per-process wall time ranged from 6.07 to 52.00 seconds, median 35.23. Maximum resident size per process ranged from 127.75 to 168.16 MiB. The final compressed slots measured 2,603,355–3,557,825 bytes. Source measurements are the 18 `seed*/*.time` files in the test archive and the corresponding year-50 saves. This includes harness work and checkpoint writing. It is not a frame-time budget.

The windowed Russian veteran route logged 4,570 ms for Continue on the current late slot, then checked intake dates, paged contacts, the diary, a week of play and reload. This single run included display work under concurrent load. Keep it separate from the paired store measurements above. See [season controls](PHASE_7_SCALE.md) for the measured cost of increasing organizational density.

## Stand deployment · 9ae6e53 through d3df976

The isolated client used the `9ae6e53` renderer on `92ed565`. The renderer was unchanged at `d3df976`. Godot 4.7.2 .NET ran in OpenGL compatibility mode on a Radeon Pro 5300 at 1600 × 900 with a 75 fps cap. The first stand draw took 292.461 ms from fixture navigation, including 48.177 ms from stage attachment. Each replay ran for about 3.5 seconds on a 1339 × 494 stage.

| Fabric replay | Frames, first / repeat | p95 frame interval, first / repeat (ms) |
|---|---:|---:|
| Paid order, 2 of 7 holders, 28.57% coverage | 254 / 263 | 15.645 / 15.325 |
| Synthetic crowd of 1,008, 7 holders, full coverage | 237 / 233 | 27.204 / 26.498 |

The dense case exceeded the 16.67 ms budget for 60 fps at p95. The route restored the recorded attendance and checked the save. Atlas preparation and first visible texture creation took 277 / 17.442 ms before the wardrobe change, 331 / 21.075 ms on the revised mixed display and 359 / 22.348 ms on revised fabric. Both timings rose in these single samples under concurrent load. A controlled comparison is still needed. Workshop opening times are measured separately. Logs are in `Local-TERRACE/p7-stand-native/{before,final,fabric}/run.log`.

## Current career and density runs · 4e743b4

Eighteen 50-year harness processes including snapshots took 7.15 to 63.23 seconds each, median 36.25 seconds, with up to three horizon jobs running alongside other checks. These are elapsed batch times under load. In the 200-group case the second simulated year measured 2,498.64 ms and 2,365.22 ms. Both reached 2,003 people, 1,993 members, 2,188 plans and 51,805 history entries. Independent compressed saves matched at every measured density. The ten-season regional control measured 534 ms to save and 174 ms to load its first checkpoint. These measurements do not measure workshop startup or predict real-time frame rates.
