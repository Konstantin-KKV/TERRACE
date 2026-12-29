# A05 · Navigation cost on a long career

Follow-up to [the route census](PHASE_9_ROUTES.md). On the Intel Mac and Godot mono configuration from [control](PHASE_9_CONTROL.md), Debug build, OpenGL compatibility, 75 frame limit, RU 1280×720, keyboard, dummy audio, real private development library. No concurrent simulation or build in the paired sample. Before and after use the same phase timers. Source revision d877d8c4 plus instrumentation, then the bounded story list. Two independent processes per target per version, five entries each, twenty settling frames after each command, no timed PNG writes. [Observations](PHASE_9_REOPEN.csv) retain the source digests and raw microseconds. Values below are medians of the longest frame interval in each entry window. These are first-visit and return pauses in a running game. They cannot establish steady gameplay FPS.

| Target | First before, ms | First after, ms | Return before, ms | Return after, ms |
|---|---:|---:|---:|---:|
| My story, 1 July 2076 | 211.25 | 132.64 | 130.01 | 56.14 |
| Matchday, 1 July 2026 | 195.04 | 192.06 | 15.37 | 15.39 |

Median reported static memory on story returns fell from 377,945,373 to 357,840,169 bytes. The entire visible history is still derived from authorized records. Only 80 rows at a time are handed to the native list for shaping. Selection, filters, source links and cross-page keyboard navigation retain the original record IDs. Cold entry remains perceptible. Matchday first entry still needs investigation across spread creation, ground survey and rendering. Its small timing change does not demonstrate a speedup.

## Reproduction

- Run `phase9_reopen.gd` under `tools/qa` with `TERRACE_LOAD_TIMINGS=1`, private capture directories, `--keyboard --language=ru --qa-draw`, and the separately restored travel-50 control set via TERRACE_QA_CAREER_SLOT. Run again with `--fresh` on a new profile for group. Place the logs in long and group respectively. Compare via `python3 -B tools/qa/phase9_reopen.py repeat{19,20}/ru-{1,2}`. The reader rejects missing or out-of-order visits, missing captures, mixed source or screen settings and changed save bytes.
- Run `phase9_story.gd --baseline` on the unpaged version and the same 2076 campaign. Pass the original ordered ID digest in TERRACE_QA_DIARY_DIGEST on the changed version without that flag. RU 720p keyboard and EN 1080p pointer traversed 29 pages. All 2,291 identities in original order hashed to `a7ddb5f3df58a86717bf35894d3f071bf69bcf06a9b61e9fe0bd3d9a1e5e56e4`. Check first and last, bidirectional arrow seam, leave and return, match filter, first and last biography year and save equality. Local evidence under story19 and story20.
- Full independent restore of **a900f77f**, before subsequent menu and diary changes, passed 433 simulation and 2,805 persistence tests, no failures or skips in 754.51 s. Bundle SHA-256 `993ac751cbb052c73b8d6c951cdeef491e651756a699a46f7c23c6cb21a37ffa`. This is a staged test result.
