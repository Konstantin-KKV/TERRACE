# Phase 7.2 stadium performance

## Decision and setup

**Keep the shadow optimization.** All four occupancies met the 16.67 ms p99 goal in the matched 1080p trials. At 1,008 projected members, p99 fell from 17.229 to 14.227 ms and the fraction over budget from 1.18% to 0.08%. Individual dense replays had p99 values of 12.456–14.444 ms after the change. There were two longer frames. This establishes warm replay performance on one quiet reference machine.

[Phase 7.1](PHASE_71_STADIUM.md) reported 159/1,701 dense intervals above budget and p99 28.056 ms. Recomputing the three original traces reproduced those values. This pass uses a fresh matched reference because machine load and warming affect the result.

The reference was 2c74cc6 with timing probes only. The candidate changed contact shadows in `StandSectionProof`. Both ran in an isolated checkout on an iMac20,1, Intel Core i5-10600 at 3.30 GHz, 16 GiB RAM, AMD Radeon Pro 5300, macOS 14.3.1 (23D60), Godot 4.7.2 .NET debug, OpenGL 4.1 Compatibility. A visible 1920 × 1080 window used default VSync, no software cap, dummy audio, Russian and the local art library. No forced frames, fixed clock or video encoding ran in the timed passes.

Each build had three launches in reserved quiet periods. The existing display route pays 340 for the actual four-layer design, plays the fixture and checks the ledger. The matchday stand occupies 1,339 × 494 inside the full interface. The first pair replays the saved 2/7 partial outcome. The larger cases exercise the same renderer with 200, 600 and 1,008 projected members, seven holders and full extent. Their attendance stays outside the save. Each occupancy gets an untimed warm replay. The recorded and densest cases then run twice per launch, the others once. Each replay lasts about 3.5 s. A return to the recorded outcome checks that the original receipt, paid cells and holder positions survive.

## Real-time frame intervals

Nearest-rank percentiles pool individual post-draw intervals per occupancy. FPS describes throughput of the whole client. Hz measures actual stand redraws, including opening and settling. Misses count intervals longer than 1,000/60 ms.

| Run | Members | FPS | Hz | Median ms | P95 | P99 | Worst | Misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Reference | 2 | 119.93 | 60.32 | 8.001 | 13.945 | 14.582 | 17.789 | 1/2517 |
| Candidate | 2 | 119.86 | 60.22 | 6.919 | 14.049 | 14.515 | 18.491 | 1/2520 |
| Reference | 200 | 118.68 | 60.24 | 8.414 | 14.191 | 14.615 | 29.649 | 2/1247 |
| Candidate | 200 | 119.58 | 60.12 | 8.342 | 13.913 | 14.466 | 19.372 | 1/1259 |
| Reference | 600 | 119.55 | 60.11 | 8.399 | 14.259 | 14.449 | 15.007 | 0/1259 |
| Candidate | 600 | 119.60 | 60.28 | 8.337 | 11.117 | 12.099 | 23.419 | 1/1256 |
| Reference | 1008 | 96.73 | 60.04 | 11.383 | 14.753 | 17.229 | 31.492 | 24/2035 |
| Candidate | 1008 | 119.50 | 60.27 | 8.382 | 13.051 | 14.227 | 22.988 | 2/2510 |

## What changed

Every moving rank rebuilt twelve vertices and ten triangles per contact shadow. On the baseline this cost a median 1.321 ms of 3.072 ms in crowd preparation. The candidate rasterizes the same twelve-sided outline once per stand into a 96 × 96 alpha mask. It still moves and scales every shadow with its wearer and respects rank order and the original size cutoff. Godot can batch consecutive rectangles sharing this texture. The audience, camera, garment atlas, movement rate, flags, scarves, fabric, saved designs and simulation code remain unchanged.

Dense medians and p95 below are in milliseconds unless a unit is given. Process-frame to pre-draw covers the main-loop work between those signals. Pre-draw to post-draw is elapsed render time and may include waiting. Godot's render callback and the managed draw probe reported the main thread ID. The renderer provided viewport CPU time and zero usable GPU samples. These measurements overlap. They cannot isolate GPU execution or presentation latency.

| Metric at 1,008 | Reference median / p95 | Candidate median / p95 |
|---|---:|---:|
| Main-loop interval | 6.199 / 8.739 | 3.482 / 7.138 |
| Render interval | 4.923 / 10.849 | 4.686 / 8.588 |
| Render setup | 0.004 / 0.006 | 0.004 / 0.005 |
| Viewport CPU | 3.706 / 5.715 | 2.851 / 4.028 |
| Crowd | 3.072 / 3.318 | 2.193 / 2.468 |
| Foot shadows | 1.321 / 1.434 | 0.166 / 0.188 |
| Atlas figures | 0.232 / 0.262 | 0.243 / 0.261 |
| Public audience | 0.677 / 0.770 | 0.259 / 0.289 |
| Material and rail | 1.163 / 1.486 | 1.170 / 1.512 |
| Managed bytes per redraw | 1808 / 2000 | 1808 / 2000 |
| Rendered primitives | 23100 / 24772 | 14846 / 16156 |
| Draw calls | 449 / 465 | 451 / 465 |
| Whole client textures, MiB | 200.468 / 201.676 | 201.181 / 201.181 |
| Whole client buffers, MiB | 6.929 / 6.973 | 6.717 / 6.751 |

The 3,441 client nodes stayed constant. Public attendance changes with the composition of the terrace. Projected members plus ordinary spectators submitted 240, 761, 869 and 1,078 figures per redraw at the four test sizes on both builds. Visibility clipping, suspension of off-screen ambient animation and the explicit 60 Hz replay clock remain in place. The dense bank reused its positions on 1,263/1,263 reference and 1,266/1,266 candidate redraws. No warm sorts were observed. Median Stage request through the next processed draw in the dense run fell from 12.079 to 9.348 ms.

Allocations cover managed work on the drawing thread from deck to rail. The meter excludes the subsequent metadata write, native allocations and the rest of the client. No generation 0, 1 or 2 collections or change in cumulative pause time occurred between dense samples within replays. Texture memory totals stayed constant within each dense replay. Buffer totals changed between adjacent frames 929 times before and 782 after. These counters do not measure upload traffic. First-use creation of the 36 KiB texture is outside the warm timing. The timing probes are enabled only by `TERRACE_TRACE_BENCH=1`. The legacy draw signal sees the preceding command times. The verifier checks overlapping samples one draw apart and uses the post-draw probes for current costs.

## Slow frames and limits

The three slowest reference frames spent 22.76–22.87 ms from pre-draw to post-draw. Both candidate misses were redraws. The 22.988 ms interval opened a replay and spent 19.349 ms between the render signals. The 19.005 ms interval spent 8.005 ms in the main loop and 10.845 ms between the render signals. Neither coincided with a managed collection or sort. The largest single 600-member interval rose despite a lower p99. Keep checking individual hitches and collect a driver trace on hardware with GPU timestamps before changing further geometry or animation.

One exploratory run during other host activity (`contact`) recorded 82/571 dense intervals over budget and p99 34.311 ms. Its frame series passed the original timing checks but the new verifier rejected the supplemental trace because callbacks and recorded redraws differed. A subsequent rehearsal gave 2/833 misses and p99 14.559 ms. Neither contributed to the three scheduled trials. These results provide no assurance for background contention, other hardware, a stand filling the viewport, long sessions or commercial builds.

## Pixel comparison

Each build reproduced its two settled screenshots byte-for-byte across the three launches. Comparing decoded 1920 × 1080 RGB pixels between builds, 907 pixels changed in the saved partial scene and 447 in the dense projection. Changes stayed inside the stand. Mean absolute channel differences were 0.00193 and 0.00078 on a 0–255 scale, maxima 32 and 37. The rasterized shadow edges therefore differ slightly. The checks cover two settled frames and the projection invariants below.

## Projection and resize checks

- The measured native replay returned to the paid 340 design. Each dense run retained 32 poses, seven hands along the hem, 64 active cells, 1,008 projected members and 70 public figures.
- Outside the timings the Russian 1080p design route selected the second revision, verified the material lot before and after the fixture, exercised six venues, low light, foil, flags and suspended panels, then reloaded the two-holder outcome. A 720p English fallback without the local library also ran. Both exercised the 96/97 transition, 200 and 1,008 crowd and grip projections.
- The English 1440p cloth run exercised a 315 design with two of six holders. English 720p withdrawal retained the single 66 payment and reloaded the cancelled state. For a separate absence test, the simulator booked a joint display, made each participating member inactive through commands, advanced the fixture and recorded zero participants. The history ID survived serialization and the native attendance route loaded the failed display without adding supporters.
- Resizes ran separately. Request to first post-draw with matching window size at 1280 × 720, 1600 × 900 and 1920 × 1080 took 80.016 / 70.700 / 38.317 ms on the reference and 59.607 / 62.811 / 32.487 ms on the candidate. A later pixel readback verified all three image sizes and the same 1,008 members and 64 cells. Resize stalls exceed one frame. These single observations cannot establish a resize speedup.

## Reproduction

Build the Godot .NET client and import project assets as usual. From the repository root, use a fresh output directory for each of three launches per build. Run without other foreground loads. To measure resizing separately append `--resize-study` after the other user arguments. The timing route ignores screenshot readback outside its sampling windows.

```bash
export TERRACE_DEV_LIBRARY="$PWD/Local-TERRACE/package/dev-library"
export TERRACE_TRACE_BENCH=1
root="$PWD/Local-TERRACE/p72-stand"
for n in 1 2 3
do
  export TERRACE_CAPTURE_DIR="$root/repeat-$n"
  mkdir -p "$root" && mkdir "$TERRACE_CAPTURE_DIR" || exit 1
  /Applications/Godot.app/Contents/MacOS/Godot --path src/Terrace.Client \
    --windowed --resolution 1920x1080 --rendering-method gl_compatibility \
    --audio-driver Dummy --quit-after 20000 --script "$PWD/tools/qa/phase72_stand_profile.gd" \
    -- --language=ru --profile-stand --club-print --expanded-end --unfurl --keep-cap \
    > "$TERRACE_CAPTURE_DIR/run.log" 2>&1 || exit 1
done
python3.11 -B tools/qa/phase72_verify_profiles.py "$root"/repeat-{1,2,3} --json "$root/recomputed.json"
```

Local evidence in `Local-TERRACE/p72-stand` includes the instrumented reference file in `timed-base`, official launches in `base-{1,2,3}` and `final-{1,2,3}`, summaries `base.json` and `final.json`, and the separate `resize0`, `resize1`, `mixed`, `fallback`, `cloth`, `withdrawn` and `unshown` checks. The verifier recomputes the original sample statistics and matches new timing probes to actual draw callbacks before pooling.
