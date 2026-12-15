# Phase 7.1 stadium rendering

## Scope and method

Measured the native matchday screen in a visible 1920 × 1080 Godot window. The embedded stand occupied 1,339 × 494 pixels. The rest of the interface, the ordinary audience, the paid print and the result remained present throughout. This test covers a dense gameplay view. A 1920 × 1080 stand filling the entire display is a separate workload.

Reference machine used here was an Intel iMac20,1, Core i5-10600 at 3.30 GHz, 16 GiB RAM, AMD Radeon Pro 5300, macOS 14.3.1 (23D60). Godot 4.7.2 .NET debug build, OpenGL 4.1 Compatibility, local art library, dummy audio, windowed, VSync off. Base revision `539c856` received the same opt-in C# timing probes as the candidate. Each run used a fresh QA campaign. The game launched with a 75 FPS cap. The primary table removes that cap only during each timed replay. The supplemental run keeps the cap.

The recorded case paid 340 and had two of seven holders. The test replays the original partial deployment twice, then stages 200, 600 and 1,008 people with seven holders at full extent. The test repeats 1,008, restores the booked party and verifies the historical record. The synthetic attendance stays outside the save. Counts in the table refer to the supporter group. Ordinary spectators are additional. For the dense repeat the final static view also shows 70 ordinary audience marks.

Each row covers one approximately 3.5 second replay. FPS counts all root post-draw intervals. Stand Hz counts the actual stage redraws over that same interval, including the first and settled draws. Frame times use nearest-rank percentiles. Misses count intervals above 16.67 ms. Draw calls are the frame peak for the whole viewport. CPU is the measured viewport render p95. Crowd and fabric are separate C# p95 command preparation times per stand redraw. Crowd includes the public bank and holder placement. Fabric includes the front rail, group cloth and deployment. The time series overlap, so adding those numbers would be misleading. Init measures projection change through its first post-draw. Texture memory and node count include the whole client.

Godot returned zero for every measured GPU timestamp on this OpenGL driver. GPU time remains unavailable. The tool preserves that raw series for inspection. Use a GPU profiler on a supported renderer before signing off GPU cost. Short visible-window trials establish neither sustained display pacing nor Apple Silicon coverage.

## Uncapped native replay

| Run | People | FPS | Stand Hz | p50 ms | p95 | p99 | Max | Misses | Calls | CPU | Crowd | Fabric | Init | MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 2 first | 506.2 | 30.6 | 1.66 | 4.55 | 8.18 | 9.26 | 0/1771 | 371 | 2.19 | 0.74 | 2.12 | 10.02 | 197.3 |
| baseline | 2 repeat | 485.1 | 30.6 | 1.66 | 4.84 | 8.19 | 13.37 | 0/1696 | 371 | 2.38 | 0.92 | 2.10 | 7.75 | 199.4 |
| baseline | 200 first | 288.2 | 30.4 | 2.27 | 15.51 | 19.74 | 21.06 | 39/1004 | 564 | 5.69 | 2.08 | 4.49 | 19.52 | 199.2 |
| baseline | 600 first | 253.5 | 29.9 | 2.41 | 17.90 | 22.51 | 26.11 | 53/889 | 588 | 6.36 | 2.92 | 4.23 | 17.93 | 199.2 |
| baseline | 1008 first | 212.0 | 30.0 | 2.61 | 20.36 | 25.06 | 26.06 | 66/741 | 622 | 7.49 | 3.80 | 4.25 | 21.43 | 199.2 |
| baseline | 1008 repeat | 210.6 | 30.1 | 2.56 | 20.95 | 24.51 | 26.19 | 68/736 | 622 | 7.73 | 3.74 | 4.40 | 20.64 | 199.1 |
| final | 2 first | 443.0 | 60.4 | 1.79 | 4.82 | 6.28 | 8.18 | 0/1547 | 325 | 2.28 | 0.82 | 1.36 | 8.19 | 201.9 |
| final | 2 repeat | 484.2 | 60.3 | 1.61 | 4.72 | 5.73 | 10.58 | 0/1694 | 325 | 2.22 | 0.77 | 0.73 | 5.88 | 201.6 |
| final | 200 first | 305.0 | 60.5 | 1.97 | 9.04 | 10.46 | 12.88 | 0/1064 | 407 | 3.48 | 2.19 | 1.56 | 11.24 | 201.5 |
| final | 600 first | 293.5 | 60.2 | 1.98 | 10.06 | 10.94 | 11.47 | 0/1029 | 421 | 3.72 | 2.22 | 1.49 | 9.03 | 201.5 |
| final | 1008 first | 198.0 | 60.5 | 2.25 | 13.24 | 14.37 | 16.19 | 0/691 | 468 | 5.50 | 3.25 | 1.53 | 13.84 | 201.4 |
| final | 1008 repeat | 196.3 | 60.5 | 2.33 | 13.00 | 14.17 | 18.92 | 1/685 | 467 | 5.24 | 3.23 | 1.45 | 14.67 | 201.3 |

The scene tree stayed at 3,441 nodes in every trial. The first navigation to a played fixture took 265.33 ms on the baseline and 242.03 ms on the candidate. Their corresponding stage attachment to first draw times were 50.14 and 46.66 ms. Each is one fresh process sample including the existing workshop route. These observations cannot establish a typical startup improvement.

## Dense replay with pacing enabled

The 75 rows retain the explicit QA limiter and VSync off. The remaining rows used the client defaults for both settings. The driver reported VSync enabled and the engine reported no software cap.

| Run | People | FPS | Stand Hz | p50 ms | p95 | p99 | Max | Misses | Calls | CPU | Crowd | Fabric | Init | MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| old 75 | 1008 first | 75.1 | 25.5 | 7.51 | 32.58 | 36.33 | 40.17 | 87/262 | 622 | 8.62 | 3.91 | 4.27 | 25.84 | 200.7 |
| old 75 | 1008 repeat | 75.2 | 25.5 | 8.25 | 31.99 | 35.63 | 35.91 | 87/262 | 622 | 8.29 | 3.72 | 4.21 | 20.18 | 201.3 |
| new 75 | 1008 first | 75.0 | 60.2 | 12.19 | 25.96 | 27.72 | 28.46 | 57/263 | 467 | 5.65 | 3.46 | 1.46 | 17.73 | 200.5 |
| new 75 | 1008 repeat | 75.1 | 60.2 | 12.79 | 25.12 | 26.90 | 27.15 | 54/263 | 467 | 5.69 | 3.40 | 1.46 | 13.52 | 200.5 |
| new VSync | 1008 first | 89.3 | 60.4 | 11.72 | 14.77 | 15.77 | 27.24 | 2/312 | 468 | 5.57 | 3.42 | 1.49 | 12.49 | 201.0 |
| new VSync | 1008 repeat | 89.9 | 60.2 | 11.51 | 14.92 | 15.84 | 16.84 | 1/315 | 467 | 5.57 | 3.39 | 1.48 | 12.13 | 201.0 |

## Final integrated check · three fresh VSync processes

**The stable 60 FPS target is open.** Use this series for the current assessment. The instrumented client used the same Godot renderer, native 1920 × 1080 window and test route, after the campaign batch and recording finished. It used the driver default with no software limit. Each process measured two small, two intermediate and two dense projections of the same paid fixture. The dense cases are deliberately synthetic loads. They do not represent the two-person save as a 1,008-person actual booking.

| Run | FPS | Stand Hz | p50 ms | p95 | p99 | Max | Misses | Calls | CPU | Crowd | Fabric | Init | MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| vsync1 first | 80.9 | 60.3 | 12.02 | 17.94 | 31.69 | 31.98 | 23/283 | 468 | 6.74 | 4.49 | 1.78 | 12.11 | 200.3 |
| vsync1 repeat | 75.7 | 59.7 | 13.10 | 19.23 | 29.27 | 31.43 | 30/265 | 468 | 7.13 | 4.87 | 2.19 | 14.66 | 200.2 |
| vsync2 first | 81.2 | 59.8 | 12.44 | 17.60 | 28.06 | 31.94 | 21/285 | 468 | 7.19 | 4.57 | 1.68 | 11.64 | 201.7 |
| vsync2 repeat | 80.9 | 59.9 | 12.22 | 19.00 | 28.95 | 32.02 | 29/285 | 468 | 6.83 | 4.31 | 2.28 | 11.37 | 201.6 |
| vsync3 first | 82.4 | 60.2 | 12.31 | 18.36 | 20.25 | 20.87 | 28/289 | 466 | 6.99 | 4.79 | 1.73 | 11.90 | 200.6 |
| vsync3 repeat | 83.8 | 59.9 | 12.46 | 18.11 | 27.98 | 30.64 | 28/294 | 468 | 7.43 | 4.53 | 1.85 | 12.98 | 200.6 |

Pooling the six dense intervals gives 80.83 FPS, p50 12.43 ms, p95 18.42 ms, p99 28.06 ms and maximum 32.02 ms. **159 out of 1,701 frames** exceeded 16.67 ms (9.35%). Actual replay updates stayed near 60 Hz. The earlier, shorter VSync sample below underestimates stalls. The two-person set missed 6 of 2,510 intervals, the 200-person set 16 of 1,146 and the 600-person set 11 of 1,082. These measurements do not identify a GPU bottleneck. The backend supplied zero GPU timing samples of use. No extrapolation to Windows or arm64 is warranted.

Run [the profile checker](../../tools/qa/phase71_verify_profiles.py) under Python 3.11 on `Local-TERRACE/p71/vsync{1,2,3}`. It recomputes percentiles, rates, frame counts and misses from the raw arrays. It also checked the earlier five directories separately. Preserve the final frame-budget distribution when evaluating alternatives. Recheck dense scheduling and draw submission on a target with GPU trace access. Require comparable idle and loaded trials before changing default visual quality.

## Earlier isolated assessment

At 1,008 people the uncapped repeat dropped from 622 to 467 peak calls, the p95 interval from 20.95 to 13.00 ms and material preparation from 4.40 to 1.45 ms at p95. The engine completed fewer total frames per second in this case while drawing the animated stand twice as frequently. The default VSync trials both achieved a p99 below 16.67 ms, with three longer intervals across 627 frames. The worst was 27.24 ms. **Sustained 60 FPS remains open.** The explicit 75 FPS limiter still produces short and long frames. Under concurrent work an additional uncapped candidate run reached 17.38 ms p95 and 24.52 ms p99 on the dense repeat. The next check should include a longer run on the target display, frame presentation and GPU timing, and a full-window stand. Do not use the uncapped average to certify stable delivery.

## Implementation and visual checks

- The existing atlas, photographic plates, colour variants, culling, foot shadows and sparse rail view remain in use. A trial replacing each atlas row with a CPU-built triangle mesh left 622 peak calls and increased dense crowd p95 preparation to 6.18 ms. The shipped path keeps atlas draws in row order. Instancing would require preserving row overlap, poles, two-sided ink and mirrored cutouts. No per-person nodes or lower-quality substitutes were introduced.
- A deterministic fixture order fills adjoining short runs before the wings and keeps the aisles for overflow. Depth follows curved treads and row pitch. Seated cutouts join the standing bank when appropriate. The dense settled view changed from 30 to 32 distinct poses. Small cohorts move together with individual offsets. The final frame restores the same visible pose count and holder feet. Some repeated faces remain apparent at close range.
- The large bank reuses projected positions and pose choices while the fixture, camera, scale, crowd, grips and gesture inputs match. Public arrivals, moving supporters and holder contacts remain live. Replay scheduling carries fractional time forward to target 60 Hz. Idle visibility and reduced motion retain their existing gates.
- Contiguous sewn runs share reusable vertex and index storage for up to 96 cells. Colour and weave each submit together. Seams, lettering, ties and the opening roll follow. Loose flags and panels interrupt the batch. The lower cloth edge sags between supports according to material weight. Cards rise in small groups and briefly overshoot before settling. Original cut lists, deployment order and historical extent remain authoritative.
- The visible route checks the paid partial print, fixture camera, live replay and unchanged save. The additional RU 1920 × 1080 mixed-material run checked six venue plates, lighting, flag sockets, suspended panels, revisions and a paid 32-cell lot through reload. The EN 1280 × 720 run passed without the private art library. Both crossed 96, 97, 200 and 1,008 supporters, then restored the real holders. Forced draws were used only in those functional checks.
- Local evidence under `Local-TERRACE/p71-stadium/` includes raw sample arrays and logs in `baseline`, `final`, `before`, `final75` and `native`. The real paid view is `final/03-match.png`, its partial animation is `final/replay.png`, and the labelled synthetic view is `native/dense-full.png`. Mixed and fallback captures are in `mixed-full` and `fallback`. Local art and screenshots stay outside Git.

## Reproduce from a built checkout on this Mac

Use a fresh capture directory for each run. Keep the viewport visible. The route creates its own isolated user directory.

```sh
export TERRACE_DEV_LIBRARY="$PWD/Local-TERRACE/package/dev-library"
export TERRACE_TRACE_BENCH=1
export TERRACE_CAPTURE_DIR="$(mktemp -d "$PWD/Local-TERRACE/stand-profile.XXXXXX")"
/Applications/Godot.app/Contents/MacOS/Godot \
  --path src/Terrace.Client --windowed --resolution 1920x1080 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --max-fps 75 --disable-vsync --quit-after 20000 \
  --script "$PWD/tools/qa/phase71_stand_profile.gd" -- \
  --language=ru --profile-stand --club-print --expanded-end --unfurl \
  > "$TERRACE_CAPTURE_DIR/run.log" 2>&1
```

Append `--keep-cap` to preserve the test limiter. To measure the default VSync path, append `--keep-cap` and omit both `--max-fps 75` and `--disable-vsync`. Require six `STAND BENCH` summaries and `GODOT CLUB PRINT PASS` with no engine errors. Each series summary records p50, p95, p99 and maximum in order.
