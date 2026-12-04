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

## Directive 4 measurement on a played 50-year save

The same 20,616,805-byte Northern Circuit fixture opens as 169,326,605 bytes of JSON. It contains 56,966 attendance stamps for 2,448 fixtures. Profiling on the development Intel Mac located 11.37–12.36 seconds in the culture restore phase. The old bulk load looked up a fixture and attendance plan by scanning their full lists for each stamp. Reusing the attendance rules against indexed fixtures, plans and trips reduced one measured culture restore to 101 ms. The resulting next-day state hash matched both independent replays. Community event validation now reuses the load-time payment/history indexes.

| Native measurement, 1280 × 720, OpenGL Compatibility, 60 FPS cap | Observed time |
|---|---:|
| Read file / inflate gzip | 15.9 / 163.3 ms |
| Deserialize / validate and materialize | 2,081.9 / 929.3 ms |
| Prepare simulator / bind loaded campaign / first UI refresh | 0.91 / 1.37 / 266.13 ms |
| Select Continue to first rendered loaded frame | 4,584 ms |
| Open archive / diary / world to first rendered frame | 111.7 / 165.9 / 66.7 ms |
| Scroll frame median in archive / diary / world | 15.85 / 16.39 / 16.25 ms |
| Select a city on the domestic map | 16.17 ms |

The earlier measurement on this fixture took 16,651 ms from Continue to the loaded frame. This run used 583 MiB of maximum resident memory and a 503 MiB peak macOS memory footprint. The new archive and diary take longer to open than in the earlier report. The timing includes layout, projection and drawing, with concurrent QA on the machine. Separate samples would be needed for stable device-level budgets.

The renderer rebuilds the room, matchday ground and world atlas on entry if their campaign data became dirty. Hidden pages can accumulate multiple changes before a single redraw. The local PNG preview cache accepts three named files, reads PNG dimensions before decoding, and limits each file to 12 MiB and three megapixels. The release build uses its bundled room/portrait imagery and procedurally generated sound.

## World density probe

A deterministic synthetic content pack added 250 countries, 1,000 cities, 1,000 venues and 1,000 clubs through the real content importer in 0.22 s wall time including process startup. A separate native `PilotAtlasView` probe opened 1,000 synthetic selectable markers at 1280 × 720 on the Intel Mac. Marker setup took 685.55 ms. From completion of setup to the second process frame took 300.39 ms. Godot reported median and p95 process deltas of 16.67 ms after warming up with a 60 FPS cap. Startup cost is visible at this density. These are rendering and import measurements, independent of the five-season simulation and the nine-club geographic directory. They do not measure label readability at worldwide density. The private evidence includes both logs and `reproduce-map-density.sh`.
