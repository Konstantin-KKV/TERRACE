
# V208a · Combined stand timing

Build 383, 07f5ab2, Intel Mac with AMD Radeon Pro 5300 OpenGL, Godot 4.7.2 .NET compatibility, 1920×1080 with a 1339×494 stage, local kit, full effects, RU, Dummy audio. Three separate live launches, no fixed frame step. Purchased run cost 340 with two of seven holders. Counts 200, 600 and 1008 are labelled projections in the running client, never attendance records.

| People | Frames | p50 ms | p95 ms | p99 ms | Worst ms | Over 16.67 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 2 | 2519 | 6.367 | 14.112 | 14.459 | 17.282 | 1 |
| 200 | 1259 | 8.331 | 13.926 | 14.377 | 14.846 | 0 |
| 600 | 1256 | 8.364 | 13.575 | 14.218 | 14.839 | 0 |
| 1008 | 2453 | 8.900 | 14.059 | 14.369 | 17.848 | 2 |

The [pooled counters](PHASE_8_STAND_PROFILE.json) are recomputed by phase72_verify_profiles.py across stand384, stand385 and stand386. Dense stage redraw 60.23 Hz, median traced allocation 1,808 bytes, zero GC collections. Both over-budget intervals included a redraw. Same-thread render, no supported GPU timer. Dense p95 within 0.02 ms of the [reference](../production/PHASE_8_BALANCE_AND_PERFORMANCE.md), insufficient to infer a speedup. Comparable on this hardware only.

Time from advancing the match to the first recorded stage draw was 318.792, 293.926 and 308.683 ms, including simulation. Attach to draw took 53.005, 51.834 and 51.769 ms. First dense projection before its warm-up, on an already opened stage, took 10.385, 10.638 and 10.198 ms. The frame distributions above cover warmed replay intervals. These measurements do not measure uncached OS startup.

For reproduction set TERRACE_TRACE_BENCH=1 and a fresh TERRACE_CAPTURE_DIR, then use tools/qa/phase8_stand_profile.gd with --language=ru --profile-stand --club-print --expanded-end --unfurl --keep-cap via the 7.3 launch procedure. Run three times in isolation. Add --resize-study --resize-1440 in a separate launch. In resize387 first swap times in ms were 63.540 at 720p, 65.029 at 900p, 32.710 at 1080p, 55.099 at 1440p, 37.863 returning to 1080p. Native PNG dimensions, 1,008 people, 64 cells, the recorded replay, positions and unchanged ledger were checked.
