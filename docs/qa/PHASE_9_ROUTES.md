# Route census and deterministic replay · e5cdf558 client

Godot 4.7.2 mono on the Intel Mac [control](PHASE_9_CONTROL.md), gl_compatibility, windowed, 100%, dummy audio, 75 frame cap, local kit. Private slots only. Six complete sweeps covered 148 captures. Three separate controls advanced the corresponding source without a sweep. RU used key activation after programmatic focus at 1280×720. EN used pointer activation at 1920×1080. Each full sweep then changed language twice through the selector signal and toggled reduced motion through the settings dialog. It verified the stored preference, checked the complete parsed save against the opening data, reloaded and advanced one day. The replay file matched its control byte for byte in both languages.

| World | Date after advance | Result SHA-256 |
|---|---|---|
| Fresh default campaign v16 | 2026-07-02 | 7b27aabda225c55dea8f660915ab880776436f49645fc59ca3db081a8129f040 |
| Phase 8 prior-applied v16 | 2026-07-03 | ef65cd7e5435b7963fe11b40b7cd6ed191e65bef18971232be8195ae056115a7 |
| Restored c223eb4e travel, 50 years, seed 99 v303 | 2076-07-02 | 51f6b6e113484fc77c3aa1704b89cccf490d12922d5b2f00782e215ae4b2e5d4 |

Both group campaigns visited all eight main destinations plus 22 reading or transition controls. Museum register and display have dedicated identifiers. The first attempt failed on an incorrect probe name after opening the register. Corrected both the selector and the coverage in the repeat. Exhibition and bound-issue tabs were not offered in these states. Fourteen personal pages were available on the long career. See [recovery](PHASE_9_RECOVERY.md) for a separate actual upgrade on vote. Opening the prior file alone keeps its supported format.

## Observations

Intervals in ms between scene tree process frames during navigation and 20 settling frames per page. Excludes screenshot encoding. Open times start with the QA script and include menu, wait and initial slot handling. Values include shared CPU load from the suite and horizon experiments. These are diagnostic samples, unsuitable for release performance guarantees or attributing a difference to language.

| Source | Open s | Frames | p50 | p95 | p99 | Maximum | Largest stall |
|---|---:|---:|---:|---:|---:|---:|---|
| Fresh RU | 6.32 | 690 | 13.32 | 19.09 | 72.84 | 217.09 | Matchday |
| Fresh EN | 5.73 | 750 | 13.32 | 18.20 | 52.33 | 194.95 | Matchday |
| Prior RU | 6.17 | 690 | 13.34 | 18.45 | 71.53 | 269.82 | Matchday |
| Prior EN | 6.39 | 750 | 13.32 | 18.43 | 62.81 | 256.59 | Matchday |
| Long RU | 6.75 | 322 | 13.35 | 18.74 | 92.71 | 220.43 | My story |
| Long EN | 6.58 | 350 | 13.30 | 18.13 | 92.64 | 213.02 | My story |

Reproduce with tools/qa/phase9_routes.gd and a fresh TERRACE_CAPTURE_DIR per case. Pass --fresh for new, --capacity for group with TERRACE_QA_CAREER_SLOT, or just that absolute fixture path for personal. Pass --control to skip browsing. Use --language=ru --keyboard or --language=en. Compare via `python3 -B tools/qa/phase9_routes.py CONTROL RU EN`. The reader rejects errors, missing pages, inconsistent language routes, wrong PNG dimensions or mismatched dates or bytes. The local run folders are routes7b/{ff,fresh,freshEN}, routes7b/{of,oldRU,old} and routes7b/lf, routes7/long, routes7b/long. Logs include the exact seed source hash and per-route memory readings.

Open findings on travel-50, 2076-07-01, RU 720p. Read My story (01-read-career-path.png) shows 147 / 2 completed away trips. Read Work and match (02-read-day.png) repeats free hours and buries today's actions below work selections. The open page refresh cost in the first table needs dedicated profiling. This census does not cover conditional forms, every focus chain, every text string, every region or all stream isolation.
