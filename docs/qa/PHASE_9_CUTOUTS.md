# P9-E10.04 • Repeated figures at the away end

The return to White Borough Oval in [the July career](PHASE_9_RETURN_STAMP.md) made nearby repetitions conspicuous. This pass addresses the same underlying person recurring at close range. The starting atlas still has a finite repertoire. A coat, mirror or different exposure never counts as a new silhouette. No new art or simulation data.

## Controlled comparison

The input was the actual proof draw in Godot on this Intel Mac, six plates, seeds 11 and 72, parties of 0, 3 and 200, sector and wide cameras, 0%, 22% and 100% illustrative density. No crowd-study module is in a regular build. Each register has 216 frames plus a repeat after closure. Count each unordered pair whose projected feet lie closer than 1.25 times the mean of the two figure heights. Compare within each bank, regardless of facing or garment. Feet and sizes are in source coordinates rounded to 0.01 and 0.001 respectively. Multiple draws and lenses may show the same person. These are pairs in rendered samples, never a count of unique visitors. The two-height comparison guards against moving the repeats just beyond the first threshold.

| Bank and study setting | Draws | Near before | First pass | Final | Same pose, coat and facing before → final | Within two heights before → final |
|---|---:|---:|---:|---:|---:|---:|
| Lower 22% | 13,734 | 342 | 88 | 16 | 182 → 4 | 2,675 → 1,709 |
| Lower 100% | 51,596 | 4,849 | 1,412 | 376 | 2,265 → 175 | 32,756 → 21,657 |
| Gallery 22% | 2,478 | 30 | 0 | 0 | 12 → 0 | 276 → 33 |
| Gallery 100% | 9,282 | 165 | 0 | 0 | 63 → 0 | 3,057 → 540 |

See [all banks](PHASE_9_CUTOUTS.csv). The old three-row reservation left visible diagonals. The first trial reserved 19 neighbours. The final implementation keeps four rows behind each seat, checking two further rings while there are remaining bodies in the season palette. It can use the second seated cutout before falling back to standing. The ordinary audience is dressed before occupancy and camera culling. It keeps its identity as the bank fills. The narrower holder and legacy palettes keep their original exclusion rules. The scratch buffer grows by 2,048 bytes per proof. No per-person lists in production.

## Verification notes

Start from 679dec3d with the extended measurement hooks alone for fit407. The initial QA build 406 had a field-name collision, corrected before measurement. Trial fit408, final fit409. Build with dotnet build src/Terrace.Client --no-restore -p:TerraceCrowdQa=1. Use [the native row protocol](PHASE_9_GANGWAYS.md) in RU 1280×720. Run python3 -B tools/qa/phase9_cutouts.py CONTROL/study TRIAL/study --csv PATH. The tool also verifies the gangway survey, exact points, sizes, counts and identity through thinning.

The July trial fit410 uses --july. It had 4 and 248 near pairs in the two lower samples and zero in both gallery samples. This is a separate summer observation. The paired comparison above uses the cold palette in both arms. Distinct underlying bodies visible across the full cold register stayed at 23. Seated draws changed from 2,996 to 2,590. Summer had 25 bodies and 2,538 seated draws. A quieter audience and the mix of seated and standing people still need visual review.

The SHA-256 of ordinary.csv in fit407, fit409 and fit410 is c571d08922d1b1a957c2b700791abe2b1436dd336f4b6d9874509a9da73ee20a. The pose registers are d76da371c85c4a6f0b8efd3712359c02c7ae5804a0f1ff8d2e54e07bcfcd0a2f, 62f993a586484a400833a4814b2b00a3e9e9d618a6566761a2a080c6077a0ef5 and b3037934d65f2a3855682ad71f09534dbe8eef5b2b07647bb6e4a9be594c18e9 respectively. Fit410/party passed all 360 camera frames and 24,216 positions, no surveyed overlap or gangway failure. Each native study returned to the billed club project. The Python Phase 9 suite passed 114 tests.

The regular 411 solution built cleanly. In studio411, the same saved July party and paid spectator followed both diary links in RU and EN. Compare studio405 and studio411 under party-replay-ru/01b-gate.png. Four passes, no change to the recorded results. Movement, perception across whole campaigns and independent human review remain outside this specific comparison.

## Night frame intervals

Two attempts (stand411 and stand412) missed the workshop button at 720p before any frame sample. In stand413 the motion immediately hit design-club-print despite the unfocused window, and the next frame still reported a valid hover. Its 2,150 intervals included 17 above 16.67 ms. OS event interference remains a hypothesis. The driver now checks the native hit synchronously with motion, before yielding for the button press and release. It still requires a genuine pressed signal and the actual order.

[Final 12 cases and source log hashes](PHASE_9_CUTOUT_TIMING.csv) with the [existing night protocol](PHASE_9_SPECTACLE.md), Radeon Pro 5300. Compare historical stand345 with stand414. Two actual people, then projections at 200, 600, 1,008. The texture report differs from the window size in the first and last runs. Retain the engine values.

| Window | Intervals earlier / now | Above 16.67 ms | Worst case p95 ms | Worst case p99 ms |
|---|---:|---:|---:|---:|
| 1280×720 | 2,129 / 2,141 | 13 / 13 | 14.927 / 14.973 | 26.779 / 16.929 |
| 1920×1080 | 2,325 / 2,183 | 8 / 1 | 14.507 / 14.562 | 16.951 / 15.617 |
| 2560×1440 | 2,321 / 2,240 | 11 / 13 | 14.791 / 14.433 | 19.366 / 20.937 |

All 12 final cases passed the p95 target. 27 of 6,564 individual intervals exceeded 16.67 ms. At 1440p the 200-person case still reached 20.937 ms p99. These historical comparisons include other intervening changes. They cannot establish a speedup or a constant frame rate.
