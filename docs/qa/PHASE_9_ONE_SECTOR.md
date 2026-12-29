# E13 · One-sector timing matrix

Measured from the verified restoration of 1994d4fb on 29 December 2026. Godot 4.7.2 .NET compatibility, OpenGL 4.1 ATI-5.2.5, Radeon Pro 5300, i5-10600 on AC, macOS 14.3.1, Dummy audio. Native windows, no forced game step or recording. RU pilot default seed 2026. Presets cover full effects, reduced smoke and still crowd, day and night. The separate night control disables effect cues. The [full interval summary](PHASE_9_ONE_SECTOR.csv) has raw log hashes and per-case timing, texture dimensions, scene counts and memory samples. The native window size and render texture are separate columns.

## Method and scope

19 independent launches, each with a paid 340 order, two holders out of seven and a partial outcome. 200, 600 and 1,008 people are renderer stress projections of this result. The replay and saved game must preserve original turnout and money. The dense projection is not a populated real match. Each population gets an unmeasured warm deployment. Timed runs include a repeat for the smallest and largest projections. See [settings and instrumentation](PHASE_9_ROOF.md). Use phase9_stand.py with --full and the 19 completed launch directories. Phase 9 partial-payment proof is in [the hem report](PHASE_9_HEM.md).

| Window | Cases | Intervals | Above 1000/60 | Above 16.67 | Max p95 ms | Max p99 ms | Worst ms | Min 1% low FPS |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1280×720 | 24 | 14,212 | 48 | 48 | 14.468 | 19.487 | 33.961 | 34.911 |
| 1920×1080 | 24 | 13,882 | 47 | 47 | 14.723 | 25.560 | 35.440 | 34.266 |
| 2560×1440 | 24 | 14,204 | 60 | 59 | 14.664 | 24.378 | 35.571 | 35.662 |
| 1080p night without cues | 4 | 2,497 | 2 | 2 | 14.201 | 14.308 | 19.824 | 66.306 |

All 76 per-case p95 values met 16.7 ms. 157 of 44,795 intervals exceeded 1000/60 ms. Sparse tails and dense night spikes still matter. The largest observed navigation-to-first-draw interval was 413.97 ms and the slowest initial projection was 17.966 ms. These are separate from steady playback.

## Integrity limits

The validator rejected a first run of the no-cue control, with 418 intervals but 210 observed probe changes versus 211 stage callbacks in the opening series. The rejected log remains in private stand39/1920x1080-q2-night-dry, SHA-256 20cff62e49706a918cfec069b1b088404a3181633ca293e51d394a93559136d8. A single fresh complete launch in stand39r passed the same strict validator. The accepted matrix combines stand35, stand38, the six 1440 windows in stand39 and that replacement. No sample was repaired. Identify why callbacks can diverge at frame boundaries before depending on unattended benchmark runs.

This measured one sector on one computer. Two-sector timing, longer repeated navigation, resize trials, end-to-end video and independent visual, audio and hardware checks remain separate. The p95 result alone does not establish smoothness or commercial acceptance.
