# Northern Circuit long-run evidence

The optional Northern Circuit starts with the existing two domestic competitions and Veyland, plus Norhaven. Norhaven's four fictional clubs play six rounds each season. The starting Northport group can organize its own exchange with a domestic partner. Fixtures, attendance, exchange receipts and generated supporter intake survive the save/load boundary.

In the 25-year no-player-action harness, each of seeds 2026 and 99 resolved 1,200 fixtures and completed 100 seasons, of which 25 were Norhaven seasons. The text reports matched their respective repeat runs byte for byte. The persistence tests compare continuation bytes after reopening a played exchange and running two Norhaven seasons.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --years 25 --seed 2026 --northern-circuit --metrics
dotnet run --project tools/Terrace.SimulationHarness -- --years 25 --seed 99 --northern-circuit --metrics
```

Measured on macOS x86-64. These are observed baseline measurements for the new format, without a prior comparable four-competition result.

| Seed | Advance time | Allocated bytes | Managed heap at end | Save bytes |
|---:|---:|---:|---:|---:|
| 2026 | 7,632 ms | 560,228,464 | 56,668,720 | 50,104,664 |
| 99 | 7,578 ms | 561,492,808 | 64,373,968 | 50,719,922 |

The host did not report peak working set. Save sizes remain a profiling target. The test does not measure large-population UI responsiveness.


## 50-year Northern Circuit

Both seeds resolved 2,400 fixtures and completed 200 seasons, including 50 Norhaven seasons. The full reports for each seed matched their repeats byte for byte.

| Seed | Advance time | Allocated bytes | Managed heap at end | Plain save bytes |
|---:|---:|---:|---:|---:|
| 2026 | 48,614 ms | 2,132,688,184 | 181,530,776 | 168,688,185 |
| 99 | 46,936 ms | 2,133,745,176 | 185,562,792 | 169,689,593 |

The simulator and other local checks were running on the same development machine. Treat elapsed time as an observed workload, with save bytes as the reproducible baseline for the same seed and horizon.
