# S19 · Paid sectors under normal frame scheduling

The [earlier control](PHASE_9_PAIR.md) includes capped runs, matched cache comparisons and the two-sector procedure. For the [native grid](PHASE_9_PAIR_NATIVE.csv) on the same [Intel Mac](PHASE_9_ONE_SECTOR.md) use 434ab20f, phase9_pair_study.gd, no --max-fps, no --qa-draw and no profiler flag. Launch each Godot process separately with private TERRACE_CAPTURE_DIR and TERRACE_QA_DRAIN_MANAGED_SCENES=1, windowed compatibility, Dummy audio, matching --resolution and --window-size. Presets in ascending order were --still-crowd, --reduced-smoke and --all-effects. Languages at 720p and 1440p were RU, EN, RU and at 1080p EN, RU, EN. Use --large-ui at 720p. Add --soak to 1080p high and to the tenth run, RU high at 720p with --without-local-kit and empty TERRACE_DEV_LIBRARY. All ten campaigns made actual payments, played both sectors and reloaded the archive. The day/night replays share the resize and reopen sample within each process.

| Asset set | Post-warmup intervals | Above 16.67 ms | Highest p95 / p99 / individual ms | Reopens | Slowest reopen / resize ms |
|---|---:|---:|---|---:|---|
| Local library, nine settings | 6,354 | 64 | 15.405 / 29.534 / 31.880 | 72 | 80.894 / 97.587 |
| Fallback, one setting | 666 | 19 | 15.788 / 31.436 / 31.824 | 24 | 77.682 / 91.464 |

The post-warmup p95 criterion was met in each measured replay. Averages conceal individual frames near 32 ms. No claim of perfectly regular frames, a universal device target or perceptual approval. Resizes and opening include input and redraw, separately from steady motion. The different scheduling and cache revisions preclude treating the entire control difference as a cache gain.

No retained panels or increase in the sampled texture byte counter within any of the ten repeated-open sequences. All twenty rows share the normalized campaign SHA-256 `1f26619c53f3d48ee1ac0b4bd5a79408fa7692705ebdfedf6556e8f5034df4d3` observed in the earlier runs. Normalization is described in [the first group route](PHASE_9_FIRST_GROUP.md). Distinct raw hashes remain in the table. The missing-library run uses the ordinary fallback and has no illustrative public seats. No performance inference for a full audience without assets.

Recheck the private originals with `python3 -B tools/qa/phase9_pair_study.py "$OUT/paired53/"* --full --csv "$OUT/pair53-recheck.csv"`. Twenty traces from ten launches passed, 7,020 intervals in total. Additional hardware, overlays and discretionary effects remain open under E13.
