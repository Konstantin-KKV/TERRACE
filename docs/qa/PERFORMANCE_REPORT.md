# Performance report

The four-competition model was measured across two deterministic 25-year runs. It resolved 1,200 fixtures in about 7.6 seconds with a serialized save around 50 MB on the development Mac. These are baseline observations. [Measurements and limitations](LONG_RUN_SIMULATION.md)

The history workspace projects history on opening and builds at most 80 rows per page. Searches cover every authorized page. The slot screen can read an optional bounded summary for a current save. Neither change has a matched timing comparison. The 50-year Northern Circuit produced reproducible 169 MB plain saves and resolved 2,400 fixtures per seed. The native workspace measurements below cover the main long-history views.


A separate Godot headless run opened the 50-year Northern Circuit campaign for seed 2026 from a 20,515,657-byte compact slot. The load took 15,096 ms. The loading screen processed 845 frames before applying the restored campaign, with a longest observed wait-loop frame of 60 ms while the loading screen was present. This measures continued frame processing during background preparation. A repeat confirmed the restored date (1 July 2076) in the Godot toolbar and took 15,541 ms, with 869 loading frames and 466,329,600 bytes maximum resident set size for the whole Godot process. The rendered comparison below measures a separate fixture with an existing personal diary.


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


## Native archive, diary and map

The same compact 50-year Northern Circuit campaign was opened twice with Godot 4.7.2 Mono on the Intel development Mac at 1280 × 720, OpenGL Compatibility and a 60 FPS cap. The seed 2026 fixture has 57,582 history records, 2,610 personal payments and a 20,616,805-byte gzip save. The second pass refreshes the personal workspace on entry and defers the hidden organization views until returning to them. These are individual runs, with other QA activity during the second run.

| Action | Before | After |
|---|---:|---:|
| Reopen the compact campaign | 15,548 ms | 16,651 ms |
| Open the archive to the first rendered frame | 84.4 ms | 84.6 ms |
| Enter personal mode to the first rendered diary frame | 372.8 ms | 124.6 ms |
| Switch the diary to older entries | 70.0 ms | 69.9 ms |
| Open world and calendar to the first rendered frame | 42.2 ms | 35.6 ms |
| Select a city | 22.0 ms | 23.8 ms |
| Peak process resident memory | 532.5 MiB | 515.4 MiB |

Across 12 scroll updates in each view, the final median was 15.8 ms in the archive, 16.4 ms in the diary and 15.5 ms in the map workspace. Timing includes Godot drawing the updated view. The evidence supports the improvement on diary entry. Load time and platform-wide memory requirements need separate measurements.

To repeat the test, start a career in a Northern Circuit campaign, switch to organization mode, advance 50 years and save the campaign in compact form. Run `tools/qa/workspace_performance_route.gd` in a native Godot window and pass the absolute path to the snapshot after `--`. The route copies the fixture to an isolated slot before timing the load.
