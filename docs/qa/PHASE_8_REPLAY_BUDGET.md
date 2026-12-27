# V282 · Preserve the show under sustained load

P8-418, 1e2e50e. The real-time stand now measures its own commands between the seating pass and final atmosphere. Eight sustained overruns beyond 7 ms lower sampling from 60 to 30 Hz and thin secondary effects. Sustained draws over 14 ms can reach 20 Hz. Recovery requires 36 good draws per step. A replay starts at full sampling, respects lower user settings and restores the historical still. The clock, voices, foreground people, holders, printed cells and recorded outcome are independent of sampling.

Three isolated RU launches. Intel Mac, Radeon Pro 5300, compatibility renderer, Godot 4.7.2 .NET, 1920×1080, local plates, no fixed frame step. Purchased 340 with two of seven available. The larger figures are measured projections with seven holders, not additional sales. Frame arrays use the warmed replay. The new mix and atmosphere counters also cover the warm-up. [Recomputed counters](PHASE_8_REPLAY_BUDGET.json).

| Projected party | Frames | p95 ms | p99 ms | Worst ms | >16.67 ms | Atmosphere p95 µs | Mix control p95 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 2 | 2514 | 13.711 | 14.387 | 19.799 | 3 | 83 | 79 |
| 200 | 1259 | 13.955 | 14.295 | 14.646 | 0 | 137 | 76 |
| 600 | 1259 | 12.732 | 13.688 | 15.243 | 0 | 230 | 73 |
| 1008 | 2474 | 13.577 | 14.322 | 38.650 | 10 | 252 | 72 |

Normal runs remained at full detail. Dense median command times were 2,266 µs for the public and supporter bank and 1,398 µs for the material pass, including the respective atmosphere work. At most 2,000 B p95 traced managed allocation per normal draw, 209.29 MiB combined graphics counters and 4,720,464 B of loaded stand PCM across measured runs. Five active sources at peak. The worst dense frame coincided with the interval before the next GC counter increase (24,646 µs more cumulative pause). The three dense collections and isolated misses remain visible in the report. This is a p95 gate, not a hitch-free guarantee.

With a 1 µs diagnostic deadline, the matched Russian route traversed 60, 30 and 20 Hz. Dense redraw averaged 22.56 Hz across the transition, p95 presentation was 14.082 ms, with one miss in 838. The independent EN route used a different print (315, two of six), reached both fallback levels and retained its own terms. All six projections in each forced run retained their audience, grip positions, paid cells and cue mask. Reopening the ledger and save confirmed no simulation changes.

Run the [previous stand procedure](PHASE_8_STAND_PROFILE.md) with phase8_replay_budget.gd, TERRACE_TRACE_BENCH=1 and a fresh output directory for each run. Repeat with TERRACE_TRACE_REPLAY_US=1 for the forced path. The limit override works only in the instrumented run. Run python3.11 -B tools/qa/phase8_verify_replay_budget.py normal1 normal2 normal3 --tight forced --json result.json. The verifier applies the inherited raw sample and projection checks and tests 16.67 ms p95 overall, 1,500 µs p95 atmospheric passes, 500 µs p95 client-side mixer, 8 KiB p95 managed allocation per draw, 384 MiB graphics and 16 MiB loaded stand PCM. Peak graphics uses Godot counters, not process RSS. Dummy audio measures mix controls, not device latency or human listening.

54 focused .NET checks passed including sustained pressure, hysteresis, a single slow load and user settings. Phase 7.3 audio route and reaction probe passed in both languages including migration, reduced replay and unchanged outcomes. The prior checkpoint a7f31eb was independently restored, built and tested (424 + 1,829), Git tree, fsck and checksums verified. Its Intel internal app mac.YcIHAn passed two save/reload runs. This recovery predates the new budget.
