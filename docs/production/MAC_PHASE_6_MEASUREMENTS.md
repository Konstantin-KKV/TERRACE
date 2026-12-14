# Phase 6 · macOS measurements · 14 December 2026

For current timing see the 15 December integration section below. In the 14 December sample the long regional save took 5.45–6.09 seconds to enter play. Relationships are the slowest warm transition in that save. Profile the observer projection and graph redraw separately before changing either. The stand has a much lower draw count, but an intermittent stall still needs investigation.

The test host was an Intel iMac, Core i5-10600 at 3.30 GHz, 16 GB RAM, AMD Radeon Pro 5300, macOS 14.3.1. The native project ran in Godot 4.7.2 Mono, OpenGL 4.1 compatibility mode with the local development library. The harness used .NET 8 Debug. The visual timings and geometry census predate the expanded portrait register. They cover the editor executable running the game, with no timing claims for the exported app, Apple silicon or Windows. Evidence paths below are relative to the local `Local-TERRACE/production6/` directory.

## Recurring pilot simulation

The final harness run started on 1 July 2026 with seed 2026, two organizations and four clubs. Each horizon starts from scratch. NPCs act, player choices remain pending. These results measure growth with no player intervention. They cannot establish strategy balance.

| Years | Days | Played fixtures | Characters | Current members across both groups | History | Transactions | Combined cash | Run ms |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 5 | 1,826 | 60 | 27 | 7 | 471 | 145 | 2,755.00 | 406 |
| 10 | 3,653 | 120 | 47 | 12 | 983 | 296 | 4,510.00 | 420 |
| 25 | 9,131 | 300 | 107 | 27 | 2,557 | 759 | 10,085.00 | 1,348 |
| 50 | 18,263 | 600 | 207 | 52 | 5,212 | 1,534 | 30,962.50 | 2,612 |

At 1 July 2076, 50 seasons had closed. North Stand Collective retained 2 members and 13,000.00. Railway Terrace Group reached 50 members and 17,962.50. The simulation recorded 196 arrivals, 48 NPC admissions, 288 paid NPC matchday commitments costing 131,280.00 and 4 step-backs from office. Three of 907 events remained open. Memories rose from 19,194 at year 25 to 74,349 at year 50. Track memory growth alongside transaction growth on larger worlds.

| Years | Plain bytes | Compact bytes | Write ms, plain / compact | Load ms, plain / compact |
|---:|---:|---:|---:|---:|
| 5 | 631,925 | 106,236 | 552 / 27 | 122 / 8 |
| 10 | 1,670,236 | 261,087 | 549 / 41 | 191 / 43 |
| 25 | 7,680,758 | 1,031,644 | 1,817 / 107 | 268 / 117 |
| 50 | 27,380,555 | 3,319,125 | 698 / 265 | 495 / 403 |

Run time includes report construction and excludes saving. The harness writes plain first, then compact. Single samples include warm-up and system load. Reload compares date, ID sequence and counts of characters, fixtures, history and seasons. The 50-year managed heap sample was 28,332,408 bytes. Peak working set was unavailable.

Reproduce after building `Terrace.sln` from the repository root. See `final-horizon/*.log` and `*.metrics`. The separate one-year diagnostic uses the fixed calendar. It produced 365 days, 12 fixtures, 1 completed season, 92 history records and 24 transactions. It has no timing sample.

```bash
harness=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
dotnet "$harness" --year
for years in 5 10 25 50
do
  dotnet "$harness" --years "$years" --seed 2026 --recurring --metrics --compare-save-encoding
done
```

## Native workspace and archival navigation

`tools/qa/workspace_performance_route.gd` runs in a fresh isolated profile with `--new` or an absolute path to the benchmark snapshot. The earlier regional `Local-TERRACE/design160/reproduced/year50.json` contains 16 clubs, 14 organizations, 829 characters, 56,778 history records and 20,790 transactions on 1 July 2076. The four traces in `perf-*.log` passed. Menu time runs from engine start through the first draw, including profile setup. Entry time runs separately from New or Continue to the loaded view. Remaining columns show median milliseconds from activating each workspace to drawing it, across the last three of four cycles.

| Window and data | Menu | Entry | Workshop | Matchday | Relationships | World | Records |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1280×720 new | 1,783 | 4,669 | 13.70 | 15.13 | 24.53 | 14.60 | 16.28 |
| 1280×720 regional | 1,447 | 6,090 | 16.13 | 38.15 | 112.55 | 17.93 | 41.16 |
| 1920×1080 new | 1,401 | 3,070 | 16.28 | 15.60 | 21.34 | 14.88 | 19.37 |
| 1920×1080 regional | 1,105 | 5,451 | 14.66 | 17.33 | 79.90 | 15.75 | 35.31 |

The first workshop opening on a new 720p campaign took 303.55 ms. This route measures navigation only. The eight-layer transform route exercised dragging and zooming separately without individual timings. Node counts stayed at 3,307 for new games and 3,764 for the regional sample from cycle one to cycle four. This short run cannot exclude gradual retention.

At 1080p the regional archive opened an 80-entry page. Across 40 scroll steps per view, p95 was 14.58 ms in the archive, 16.63 ms in the diary and 19.47 ms on the map. Selecting a city took 30.20 ms. In a separate 720p Russian large-type run, 287 tickets included 145 away visits. The year, season, competition, venue and event filters returned 6, 6, 287, 47 and 4 entries respectively (`l-history/run.log`).

## Stand replay and synthetic stress

`tools/qa/terrace_display_chain_route.gd` ran with `--language=en --club-print --profile-stand`, Dummy audio and a 100 fps cap. The paid partial result used two of six holders. The second workload supplied 1,008 synthetic participants directly to the rendering stage. It creates no campaign attendance. Each entry below gives first / repeat replay statistics over about 3.5 seconds per replay.

| Window | Participants | Mean frame ms | p95 frame ms | Peak draw calls per frame |
|---|---:|---:|---:|---:|
| 1280×720 | 2 | 10.01 / 10.00 | 16.76 / 16.34 | 380 |
| 1280×720 | 1,008 | 11.08 / 10.71 | 21.61 / 21.79 | 583 |
| 1920×1080 | 2 | 10.03 / 10.23 | 16.64 / 16.54 | 381 |
| 1920×1080 | 1,008 | 13.38 / 14.36 | 25.49 / 30.62 | 584 |

Navigation to first stand draw took 214.40 / 232.52 ms at 720p / 1080p (`cloth/{kcheck,kwide2}-bench/run.log`). With concurrent work, the earlier 720p dense run recorded 3,961 peak draw calls and 199.13 / 274.87 ms mean frames. The optimized run recorded 583 and 19.51 / 21.08 ms (`cloth/{hlive,klive}-bench/run.log`). System load varied. An earlier 1080p dense run recorded a 1,339.83 ms frame in `cloth/kwide-bench/run.log`. It did not recur in the repeat run. The cause remains unknown.

Separate synthetic observer tests passed with 1, 10, 50, 200 and 1,000 known contacts in RU and EN (`cloth/hst.log`). They test projection and interaction, with no latency guarantee for 1,000 contacts.

## Layout census

`matrix.csv` covers RU and EN at 100% and 125% across 1280×720, 1920×1080 and 2560×1440. The 12 profiles yielded 989 captures, 28,166 control observations, 24,787 button observations and 21,922 point checks. The counters found zero misses, horizontal overflows above two pixels, text width deficits above one pixel or missing styles. Controls recur across captures. Vertical wrapping, composition, artwork and the later cancellation and zero-turnout changes require separate review.

## Focused follow-up after portrait integration

The separate 1280×720 transform runs at 125% with the real viewport and Dummy audio recorded two pointer pulls in each language. Press, drag and release with three process-frame waits took 33.369 and 19.939 ms in RU and 29.261 and 32.852 ms in EN. Dispatching the zoom selection took 202 and 207 microseconds respectively. The zoom times exclude presentation. The runs overlapped other checks and are samples, not a frame-time budget. See t-edit-ru and t-edit-en.

On the same regional 50-year file, Railway Terrace Group's 50-row index opened in 31.55 ms of action time and 48.74 ms through settling in RU. EN took 40.01 and 65.87 ms. These are individual samples. Every list texture matched its detail portrait. There were 36 unique photographic regions and 14 name marks. The full-screen census predates this final index correction, so separate RU and EN checks cover the four newly inspected member rows, all 50 selections, empty query results and clearing the filter.

## Relationship follow-up on the same regional save

A follow-up isolated the navigation handler from presentation using the same regional file, OpenGL, Dummy audio and a 100 fps cap. The handler previously rebuilt every observable organization projection on each return to the page. A scene now retains the observer-safe rows only until an iceberg refresh, a different simulator, an observer switch or a language change. The inspector, filters and chart still update. Loading, time advancement and meetings invalidate the rows even with a folded chart. No serialized cache is involved.

| Pass | First activation through draw | Subsequent draw times, ms | Median return, ms | Median synchronous action, ms |
|---|---:|---|---:|---:|
| 1280×720 before, rel-base.log | 73.711 | 55.761, 65.693, 43.250 | 55.761 | 49.793 |
| 1280×720 after, rel-new.log | 71.450 | 11.687, 10.792, 11.063 | 11.063 | 4.579 |
| 1920×1080 after, rel-wide.log | 75.876 | 11.615, 11.618, 10.635 | 11.615 | 4.416 |

Only the two new 720p runs form a directly paired comparison. Each row is a single process with three warm returns. The first activation still pays for the observer projection. Investigate indexing of source events for that first load before considering additional caching. The earlier unpaired table remains as historical evidence.

## Integration on 15 December 2026 · 7adbc03

The following measurements supersede the opening estimates for this checkpoint. Same Intel iMac, AMD Radeon Pro 5300, Godot 4.7.2 Mono, compatibility renderer and internal library. The frame limit was 100 FPS. Audio used the Dummy driver. Each workspace trace started in a fresh process with a disposable copy of the regional year-50 save. Times below are milliseconds from Local-TERRACE/addendum15. They describe this machine and workload.

| Window | Menu | Continue to ready | Archive scroll p95 | Diary scroll p95 | Map scroll p95 | First workshop frame | First relationships frame | Three later relationships frames |
|---|---:|---:|---:|---:|---:|---:|---:|---|
| 1280 × 720 | 1,060 | 4,674 | 14.86 | 14.53 | 16.70 | 333.51 | 67.96 | 13.33 / 16.32 / 10.45 |
| 1920 × 1080 | 1,047 | 4,573 | 14.77 | 16.90 | 17.20 | 316.00 | 71.82 | 26.28 / 9.94 / 16.68 |

The first editor frame is still costly. The first workshop command itself consumed 1.28 and 0.80 ms. Measure layout and texture work before changing data retrieval. The first relationship command took 51.84 and 56.33 ms. The latter three activations in each trace cost 4.30–6.10 ms for the command alone. Each trace ran 20 workspace switches. The node count rose from 3,677 to 3,835 and stayed there after warm-up. Godot memory ended near 165 and 153 MB respectively. This small sample does not settle long-run memory behavior.

| Window | Open to stand | First stress p95 | Repeat stress p95 | Worst stress frame | Highest stage gap | Peak draw calls |
|---|---:|---:|---:|---:|---:|---:|
| 1280 × 720 | 200.63 | 21.50 | 19.97 | 30.00 | 50.06 | 587 |
| 1920 × 1080 | 205.52 | 20.87 | 20.53 | 28.13 | 63.98 | 589 |

These 1,008-person cases are synthetic rendering stress, independent of the two participants in the normal scenario. Each playback is about 3.5 seconds. Stage redraws have their own cadence. No stall comparable to the prior isolated outlier was observed in these short runs. Keep other hardware and longer playback under review.

### Simulation and persistence

The live comparison covered domestic, Veyland, the Northern Circuit and three Northern seasons with seeds 2026 and 99. All four reports ended with zero rejected commands and zero consistency findings. This does not establish strategy balance. Both 50-season recurring runs and both five-year two-division runs matched their own repeat output byte for byte. The regional two-season replay matched its independent checkpoint and yielded 49 paid matchdays, four exchanges and twelve community bookings with NPC planning. Active personal paths were compared over three seasons.

For the diagnostic beginning 1 July 2026, the pilot advanced 18,263 days through 1 July 2076 with player actions left pending. It produced 600 results, 50 completed seasons and 907 triggered events with 904 resolved. See horizon/1.log for the separate one-year deterministic run. The remaining figures are single harness samples, subject to concurrent work. The harness could not report peak working set.

| Years | Advance ms | Plain bytes | Compact bytes | Write plain / compact ms | Read plain / compact ms |
|---:|---:|---:|---:|---:|---:|
| 5 | 551 | 631,925 | 106,236 | 792 / 28 | 186 / 12 |
| 10 | 642 | 1,684,767 | 262,363 | 773 / 64 | 197 / 54 |
| 25 | 1,586 | 7,742,591 | 1,033,676 | 849 / 152 | 362 / 210 |
| 50 | 3,843 | 27,645,298 | 3,329,404 | 1,119 / 464 | 855 / 479 |

Compare the harness read times only with other harness loads. The visible Continue action also constructs the native interface and uses a different, populated regional save.

## Internal closure · 15 December 2026

Same Intel host and local kit as the integration sample. A fresh Godot 4.7.2 Mono process on OpenGL, Dummy audio and a 100 FPS cap loaded a disposable copy of the same regional 50-year fixture for each run. tools/qa/workspace_performance_route.gd opens the archive, career and map before the workshop. The first workshop view is cold relative to this process. The filesystem cache was not flushed. Two launches per size per version produced two first-frame and six return samples per row.

| Window | Code | First open median ms | Return median ms | Continue to ready median ms |
|---|---|---:|---:|---:|
| 1280 × 720 | b1f7bc8 | 327.83 | 11.04 | 4656.5 |
| 1280 × 720 | 265b080 workbench | 57.09 | 10.90 | 4929.0 |
| 1920 × 1080 | b1f7bc8 | 324.74 | 10.24 | 4749.0 |
| 1920 × 1080 | 265b080 workbench | 56.03 | 10.43 | 4766.5 |

A separate instrumented pre-change process measured 327.501 ms from dispatch to first workshop frame. Dispatch itself took 0.934 ms. Crowd texture preparation took 284.252 ms. Reading the two sheets consumed 42.624 and 72.697 ms, dye 12.745 ms, edge repair 142.661 ms and mipmap creation plus upload 13.524 ms. The first attempt warmed the temporary world instead of the selected save. That attempt still took 316–326 ms and was rejected.

The selected club now prepares a verified CPU-only image in the background. It retains edge repair, the original palette and mip levels. The main thread uploads the result, with a synchronous fallback when opened immediately. In the four measured processes preparation took 267–292 ms off the draw path. Visible transfer took 17.07–18.81 ms. First entry improved by about 83% at each size. The Continue samples rose by 272.5 and 17.5 ms respectively. The samples are too few to attribute the difference or claim a startup improvement. Later crowd contact refinements were checked separately, outside this paired sample.

Local evidence is in Local-TERRACE/close6/profile and timings.csv. Set TERRACE_TRACE_BENCH=1 for preparation and first-visible timing. Retain the same fixture, screen sequence and frame limiter for comparisons.
