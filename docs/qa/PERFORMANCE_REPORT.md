# Performance report

The four-competition model was measured across two deterministic 25-year runs. It resolved 1,200 fixtures in about 7.6 seconds with a serialized save around 50 MB on the development Mac. These are baseline observations. [Measurements and limitations](LONG_RUN_SIMULATION.md)

The history workspace projects history on opening and builds at most 80 rows per page. Searches cover every authorized page. The slot screen can read an optional bounded summary for a current save. Neither change has a matched timing comparison. The 50-year Northern Circuit produced reproducible 169 MB plain saves and resolved 2,400 fixtures per seed. Peak working set and all-screen interaction timings remain to verify.


A separate Godot headless run opened the 50-year Northern Circuit campaign for seed 2026 from a 20,515,657-byte compact slot. The load took 15,096 ms. The loading screen processed 845 frames before applying the restored campaign, with a longest observed wait-loop frame of 60 ms while the loading screen was present. This measures continued frame processing during background preparation. A repeat confirmed the restored date (1 July 2076) in the Godot toolbar and took 15,541 ms, with 869 loading frames and 466,329,600 bytes maximum resident set size for the whole Godot process. Separate measurements are still needed for the final workspace refresh and rendered performance.


## Matched save encoding measurements

The client uses gzip for campaigns with at least 50,000 combined history and memory records. The save header detects gzip or plain JSON. Reopening produces the same snapshot in either encoding.

| Seed, campaign year 50 | Plain bytes | Gzip bytes | Plain/gzip write | Plain/gzip load |
|---|---:|---:|---:|---:|
| 2026 | 168,688,185 | 20,515,657 | 1,331 / 1,206 ms | 15,044 / 14,777 ms |
| 99 | 169,689,593 | 20,637,672 | 1,267 / 1,169 ms | 15,087 / 14,696 ms |

Each seed was measured once for both encodings from the same world on the development Mac. The roughly 88% storage reduction is reproducible with the matching seed and simulation horizon. These timings do not establish a general load speed improvement.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --years 50 --seed 2026 --northern-circuit --metrics --compare-save-encoding
```
