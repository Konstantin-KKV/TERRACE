# Phase 7.3 · Live stand performance

## Setup and controls

The prior [7.2 study](PHASE_72_PERFORMANCE.md) reported 14.227 ms p99 with 2/2,510 intervals over 1,000/60 ms for the 1,008-place bank. This pass first repeated it at `93f1fc3` and then ran the same route at `21000cd` with the full atmosphere mask. Both measurements use the renderer worktree, before integration of unrelated 7.3 changes into the main client. The design is paid once for 340. Its outcome is 2/7. Higher occupancies project 200, 600 and 1,008 people and seven holders on the same stand without overwriting the actual outcome. Each run verifies the original receipt, grips and extent after the study.

- The host was an iMac20,1, Intel Core i5-10600 at 3.30 GHz, 16 GiB, Radeon Pro 5300, macOS 14.3.1 (23D60), Godot 4.7.2 .NET debug, OpenGL 4.1 Compatibility. A visible Russian 1920 × 1080 window used default VSync, no software cap, dummy audio and the approved local development library. The stand within the full client measured 1,339 × 494.
- Independent launches warmed each occupancy before timing 3.5-second replays. Every launch sampled both the saved partial and the dense bank twice, and both intermediate sizes once. The figures pool post-draw intervals by occupancy, using nearest-rank percentiles. FPS measures the whole UI, while Hz measures stand redraws. A miss means one interval over 16.6667 ms. Window resizing and screenshot readbacks ran outside these timed series. No fixed clock, forced redraws or video encoding ran during the profiles.
- Combined trials request all eight atmosphere bits, a celebration, detail 2 and intensity 1. The inherited trace matches the actual post-draw timestamps to the earlier draw callback. The player-facing print, payment, coverage and public spectator logic remain active. Dense results include 64 deployed cells, 10 optical sites, 15 flags and 711 raised scarves. Transparency and area vary with cue progress.
- The initial `baseline-1` launch failed the existing supplemental trace check at 600 and dense repeat, by one draw in each. Timing samples still recorded 55/303 dense first and 8/356 dense repeat misses. The run is retained separately and excluded from matched aggregation. `baseline-2` through `baseline-4` passed the unchanged verifier.

## Real-time frame intervals

| Build | People | FPS | Hz | Median ms | P95 | P99 | Worst | Above 16.67 ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Reference | 2 | 119.91 | 60.24 | 6.795 | 14.021 | 14.605 | 17.531 | 1/2520 |
| Combined | 2 | 119.94 | 60.26 | 7.557 | 14.389 | 14.702 | 17.485 | 1/2520 |
| Reference | 200 | 119.89 | 60.23 | 8.294 | 13.601 | 14.425 | 14.923 | 0/1260 |
| Combined | 200 | 119.88 | 60.23 | 8.340 | 14.059 | 14.484 | 14.609 | 0/1260 |
| Reference | 600 | 119.67 | 60.12 | 8.332 | 14.146 | 14.472 | 18.065 | 1/1260 |
| Combined | 600 | 119.76 | 60.16 | 8.353 | 14.087 | 14.393 | 14.526 | 0/1260 |
| Reference | 1008 | 117.19 | 60.31 | 8.571 | 12.706 | 14.444 | 30.136 | 5/2460 |
| Combined | 1008 | 119.62 | 60.19 | 8.369 | 11.301 | 12.195 | 15.286 | 0/2516 |

## Dense replay costs

Each pair is median / p95. The frame and viewport signals overlap. The viewport exposed no usable GPU timings. Pre-draw to post-draw includes render work and potentially waiting, so it cannot isolate GPU cost.

| Measure | Reference | Combined |
|---|---:|---:|
| Main loop, ms | 3.948 / 7.199 | 3.867 / 7.355 |
| Render interval, ms | 4.644 / 8.709 | 4.386 / 8.186 |
| Viewport CPU, ms | 2.800 / 3.978 | 2.535 / 3.809 |
| Crowd and rear cues, ms | 2.202 / 2.432 | 2.502 / 2.743 |
| Rail, cloth and foreground cues, ms | 1.172 / 1.508 | 1.397 / 1.727 |
| Contact shadows, ms | 0.163 / 0.177 | 0.173 / 0.195 |
| Atlas, ms | 0.240 / 0.254 | 0.249 / 0.277 |
| Public bank, ms | 0.267 / 0.286 | 0.266 / 0.286 |
| Draw calls | 450 / 465 | 457 / 471 |
| Primitives | 14802 / 16156 | 23166 / 24474 |
| Tracked textures, MiB | 200.35 / 201.35 | 201.85 / 202.01 |
| Tracked buffers, MiB | 6.72 / 6.75 | 7.17 / 7.20 |
| Managed bytes per traced stand draw | 1808 / 2000 | 1808 / 2000 |

## Interpretation and boundaries

The controlled combined projection met the 16.67 ms p99 goal at all four occupancies. Individual dense runs measured 11.70–12.32 ms p99. Dense median crowd and material times increased by 0.300 and 0.225 ms respectively. The 200-person median crowd cost rose from 0.859 to 1.561 ms. These measurements confirm headroom here. VSync, system load and the distribution of callbacks can move the tails, and this comparison cannot attribute a speedup to the new effects.

The stand reuses its contact shadows and cached seating. A supporter flag now submits a ten-fold mesh in a single call instead of individually triangulating ten polygons. Each rank batches knits and the foreground batches paper. One image atlas is shared for light and smoke. Dense replays reused seat geometry on all 1,266 traced redraws, with no observed managed collection during these windows. The allocation probe covers managed work between the start of the deck and end of foreground drawing. Texture and buffer readings are engine monitors. These measurements exclude total application RSS and other native allocations.

The only combined miss, 17.485 ms in `after-3/profile-0002-first.json`, spent 1.593 ms in the main loop and 15.792 ms between the render signals. No concurrent increase in the managed collection or pause counters was observed. Sparse p99 rose 0.097 ms. The combined resize run took 74.054, 64.036 and 38.456 ms to the first post-draw with matching window size at 1280 × 720, 1600 × 900 and 1920 × 1080. Pixel readback confirmed each requested size, 1,008 projected members and 64 active cells. Resizing can still exceed one frame.

The reference is one Intel Mac. The measurements cover warm, in-page stand replays, with no claim about GPU-only time, builds on other hardware, the final integrated application, full-viewport scenes or unrelated system load. The later camera change is limited to the rail close-up with no deployed cloth and 1–16 participants. None of these measured projections use that branch.

## Reproduction

Run in separate checkouts at the revisions above. Build the client, import the project and set `TERRACE_DEV_LIBRARY` to the verified development library. The baseline uses `phase72_stand_profile.gd` and the candidate `phase73_stand_profile.gd`. Launch from the chosen checkout root with fresh output directories. Append `--resize-study` after the user arguments for the separate resize run, or `--low-atmosphere` for economy quality.

```bash
export TERRACE_TRACE_BENCH=1
export LC_ALL=en_US.UTF-8 LANG=en_US.UTF-8
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
profile=phase73_stand_profile.gd
out="$PWD/Local-TERRACE/qa"
mkdir -p "$out"
dotnet restore src/Terrace.Client
"$GODOT_BIN" --headless --path src/Terrace.Client --import
dotnet build src/Terrace.Client --no-restore
for n in 1 2 3
do
  export TERRACE_CAPTURE_DIR="$out/trial-$n"
  mkdir "$TERRACE_CAPTURE_DIR" || exit 1
  "$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1920x1080 \
    --rendering-method gl_compatibility --audio-driver Dummy --quit-after 20000 \
    --script "$PWD/tools/qa/$profile" -- --language=ru --profile-stand \
    --club-print --expanded-end --unfurl --keep-cap > "$TERRACE_CAPTURE_DIR/run.log" 2>&1 || exit 1
done
python3.11 -B tools/qa/phase72_verify_profiles.py "$out"/trial-{1,2,3} --json "$out/recomputed.json"
```

The captured run used `/Users/konstantinkopenkin/Desktop/Terrace/Local-TERRACE/package/dev-library` and the detached worktree `/Users/konstantinkopenkin/Desktop/Terrace/Local-TERRACE/p73/stand`. Raw traces, screenshots, logs and verifier outputs live under that worktree's `Local-TERRACE/qa`. Use `baseline-{2,3,4}` and `before.json` for the reference, `after-{1,2,3}` and `after.json` for the combined run and `resize` for the separate window study. The unpooled initial trace is `baseline-1`. The unpooled early implementation trial is `dev1`.
