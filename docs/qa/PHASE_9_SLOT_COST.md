# Phase 9 · Cost of protecting a large campaign

Reproduce on the [Intel Mac control](PHASE_9_CONTROL.md) with dotnet run --project tools/qa/Terrace.SlotStudy -- INPUT NEW_DIRECTORY. Use the private QA travel-1 and travel-50 controls from control/h99travel, created on the Phase 8 baseline, seed 99. Only use generated campaigns. The study retains its input and creates separate test copies. It checks every payment in order and the full serialized digest including histories, commitments, memberships and references. In each format it also replaces a byte in a separate disposable copy, restores its timestamp and verifies rejection without leftover staging files. No user slots, summary migration or format changes.

A discovery run at slots115 compared the earlier 48f3d51d writer without stored-byte checking against the first [complete guard](PHASE_9_WRITERS.md). Median manual save on a large plain file rose from 85.20 to 191.73 ms. The compact case went from 166.60 to 179.16 ms. Removing the guard would reintroduce a reproducible overwrite. The current version overlaps the two independent digest reads on multicore machines when each file is at least 1 MiB. The simulation remains on its original thread. Both reads finish before replacement or cleanup. File metadata is checked again. Simultaneous external writers still require separate coordination.

## Paired run, milliseconds

[Raw results](PHASE_9_SLOT_COST.csv) use the same benchmark executable and two pairs of Debug net8.0 dependencies. Serial is 2183ffd8. Concurrent is step 116. Order was concurrent A, serial A, serial B, concurrent B. Each process runs one world, compact then plain. Six passes per format, 96 total. Median of ten per cell after excluding iteration zero from each run. No other Godot route or regression was scheduled during these measurements.

| Years | Format and bytes | Load serial → concurrent | Save serial → concurrent | Preview serial → concurrent |
|---|---|---|---|---|
| 1 | compact 34,527 | 4.58 → 5.12 | 23.09 → 23.06 | 0.093 → 0.113 |
| 1 | plain 175,860 | 4.90 → 4.98 | 23.33 → 23.56 | 0.097 → 0.096 |
| 50 | compact 2,899,224 | 403.32 → 401.20 | 186.63 → 180.90 | 0.126 → 0.106 |
| 50 | plain 21,703,827 | 444.31 → 434.18 | 194.93 → 147.70 | 0.128 → 0.136 |

The large plain case fell by 24%. The small compact change is close enough to run variability to avoid a speed claim. This particular career has 48,288 memories plus 6,474 history records, above the 50,000 cutoff for automatic compression of a manual save. Small files use the serial path. The preview remains a cheap optional hint. Full validation runs on actual load.

Native archive116 opened the compact file in RU 720p and the plain file in EN 1080p. Cold in-engine load phase counters read 3,471 and 2,582 ms respectively. These include startup effects and different languages. Do not equate them with the warmed harness or claim a cold-start improvement. The [diary traversal](PHASE_9_REOPEN.md) retained its exact 2,291 ordered IDs, 29 pages and 2026–2076 span. Both saves matched the original campaign after reading, including 7,799 transactions. All 436 simulation and 45 focused persistence tests passed. The cohort covers one pilot strategy, without generalizing to all regions or worst-case campaigns.
