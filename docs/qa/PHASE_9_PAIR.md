# E13 · Paired sectors, replay timing and resource lifetime

On the [one-sector host](PHASE_9_ONE_SECTOR.md), default live pilot campaign, real club funds. The existing two-sector route pays 20 for the first sector and 40 for two extra copies. The actual result gives each sector a different holder, one extra copy is raised and one is retained. The campaign shows ten cells on each panel. The paired view has 353 and 376 illustrative spectators in the private library configuration. Without the local venue art the fallback has no illustrative public seats. Day and night are lighting studies. The scene does not offer a projected 1,008-person second crew or an independent particle order.

## Reproduction and integrity

Run tools/qa/phase9_pair_study.gd with --window-size matching --resolution. Use a fresh private TERRACE_CAPTURE_DIR per case. Presets correspond to --still-crowd, --reduced-smoke and --all-effects. These request the actual preferences. No injected effects. Add --large-ui for 720p. Start each process windowed in Godot 4.7.2 .NET compatibility with Dummy audio. The runlong harness uses --max-fps 75 and --qa-draw for screenshots outside measured loops. Each process warms the paid pair once, samples live frame_post_draw ticks through a daytime and a nighttime replay, resizes to 720p, 1440p, 1366×768 and the original size, then closes and opens six times (24 with --soak). Half of those closings interrupt live motion. Check weak references after close, nodes, orphan count, resources and observed GDScript signal counts, then read the archive and confirm full save equality. No forced collections.

Read the [measurements](PHASE_9_PAIR.csv). Before = 48bc9a1e runtime, paired50 and paired50r in private storage. For the latter use 1280x720-q0 and fallback. The first low run lacked a retained save. The first fallback probe read a missing ordinary-crowd marker and emitted errors. The repeated cases require a separate fallback flag and retained save. Removing the library override and using --without-local-kit produces expected missing art warnings. Inspect PNG dimensions directly because logical texture sizes differ from the final image. The low 720p replacement overlapped the tail of a targeted test launch. The controls are diagnostics.

All accepted paid campaigns share the same [comparison](PHASE_9_FIRST_GROUP.md) after aliasing only the bilingual authored title and fresh editor layer IDs. The validator checks the raw JSON hash, full parity, active lighting, replay length, population and native completion. Four timing validator tests exercise short runs, unexpected fallback, rising subscriptions and warmup exclusion. Originals are private.

## Findings and change

The initial capped nine-case grid had 434 of 4,663 intervals above 1000/60 ms. Worst p95 was 23.406 ms. The two diagnostic 720p launches compare identical settings and the profile harness with TERRACE_TRACE_BENCH=1. The limiter contributed to inconsistent pacing. Diagnostic command preparation of both stands combined had median 3.06/3.16 ms with the cap, 2.89/3.03 ms without it. The p95s of the interval between a post-draw and the next process start were 9.23/8.55 ms capped and 0.23/0.21 ms uncapped. No GPU timer was available.

| 720p medium | Day p95 ms | Night p95 ms | Intervals over 1000/60 |
|---|---:|---:|---:|
| Test cap at 75 | 19.233 | 19.940 | 60 / 515 |
| No explicit cap | 14.541 | 14.776 | 5 / 728 |

The paired view regenerated the two mipmapped fallback sheets once per stage. Six closed-window samples in fallback rose from 56,135,053 to 114,024,893 texture bytes. The procedural colour cache now shares at most two fallback liveries and the colour-independent contact mask across stages. Root exit drops the references, with no change to simulation, selection or motion.

| Same capped setting | Windows before / after | Texture byte range before | Texture byte range after | Median reopen ms before / after |
|---|---:|---|---|---|
| 720p RU fallback | 6 / 24 | 56,135,053–114,024,893 | 44,010,965–44,010,965 | 106.68 / 82.09 |
| 1080p EN full assets | 24 / 24 | 191,642,518–192,821,974 | 191,495,086–191,495,086 | 77.06 / 78.15 |

Reopen measures command through first visible post-draw, including keyboard dispatch. The 1080p case showed no speed gain. Original and changed screenshots at 07-played, resize-1366x768 and resize-2560x1440 were byte-identical in both configurations. Paired52 contains the changed runs. All 48 samples passed the ownership checks. Texture counters alone cannot prove absence of all leaks, or smoothness on other systems. The cache's capped runs still had 88 misses in 1,032 intervals.
