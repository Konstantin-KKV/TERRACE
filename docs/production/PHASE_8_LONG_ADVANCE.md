# Phase 8 · Advancing a mature linked campaign

P8-730 has one additional matched control for performance and determinism. A 51st season in one linked world cannot establish independent hundred-year evolution, demographic balance or player enjoyment. These measurements concern the existing living organizations and attendance. P8-729 macro simulation remains separate.

## Diagnosis

The read-only input was the linked seed 99 synthetic `peer100/year-50.json.gz` on 2076-07-01. It carries format 51, 40,161 fixtures, 28,320 matchday plans, 209,326 history records, 1,554,756 memories and 3,117 people. The compressed input SHA-256 was `6963a758bd55e8b30cc491aed5ddf92f292b6ad99203886b3cffced1df55e807`.

Local stopwatch probes in an isolated Release build of `dd393d9` measured 29.07 s in NPC matchday planning during a 42.04 s annual advance. The quote, seat limit, booking and final settlement paths all need an accurate roster. A separate nested 92-day probe measured 1,439 calls to the veteran's latest service lookup taking 6.40 s within 10.50 s of total advance time. These intervals overlap and must not be added. In the same probe 306 checks for a pre-inventory away commitment scanned the full plan list and took 0.43 s.

The existing per-advance evidence reader now records the latest service minute for each organization and person in append order. This also handles a missed lookup followed by a new review during the same command. Entry and exit, paid commitments, standing down and personal availability still use the same domain rules. Guest admission and post-match service now consult the existing per-fixture positions, including new bookings and replacements. Nothing is stored in the save. The index is discarded in the existing finally block after advancing. Smaller campaigns and calls outside a live advance keep the direct search.

## Matched timing and state checks

One process at a time loaded the same input and used `CampaignSimulator.ForLivePilot` with no choices, no organization switch and a single `AdvanceTo`. Timings exclude loading and writing. Each pair used the same stopwatch placements. The desktop had concurrent activity, so these single runs indicate scale rather than a repeatable latency guarantee. Load and write times varied substantially.

| Days | Results | Final history | Wall seconds before → after | Process CPU seconds before → after | NPC planning seconds before → after |
|---|---:|---:|---:|---:|---:|
| 92 | 174 | 210,573 | 9.22 → 3.85 | 9.93 → 4.72 | 5.78 → 0.50 |
| 365 | 786 | 213,399 | 42.04 → 23.24 | 40.29 → 17.41 | 29.07 → 3.51 |

Both pairs had byte-identical compressed files under `cmp`. Each digest below covers the entire uncompressed JSON stream including decisions, receipts, pending events, commitments, relationships and identifiers.

| Days | File bytes, gzip | SHA-256 of JSON on both runs |
|---|---:|---|
| 92 | 94,696,833 | `59B99C013B6541B77A9EA53223EFB29EDBD9C205FFBC4F02AD3A600DA76C3085` |
| 365 | 95,972,377 | `7B5E642B39C3C262A84192B2181B815BD719143B1B24BAFE8D70FD80A991121F` |

The annual managed allocations on the advancing thread stayed near 1.51 GB. Annual load times were 24.72 and 34.51 s. Annual write times were 5.1 and 19.1 s. The remaining largest measured stages were matchday settlement, planning, NPC introductions and the season review. I/O and memory usage still need separate investigation.

## Reproduction and safeguards

Use a fresh output directory for each build. Commit `1de0248` adds the uninstrumented replay command over the original implementation. The following performance commit uses the same command. Supply the verified synthetic file as `SLOT` and an unused scratch directory as `OUT`. The replay rejects an existing destination, verifies the fixture-result count and emits an independent stream digest. Wall timings vary and the command omits profiling overhead.

```sh
export DOTNET_gcServer=0 DOTNET_GCHeapHardLimit=C0000000
mkdir "$OUT"
dotnet build tools/qa/Terrace.CityStudy -m:1 -c Release
study=tools/qa/Terrace.CityStudy/bin/Release/net8.0/Terrace.CityStudy.dll
for days in 92 365; do
  dotnet "$study" --advance-study "$SLOT" "$days" "$OUT/day-$days.json.gz"
done
dotnet test tests/Terrace.Persistence.Tests -m:1 --filter 'FullyQualifiedName~AutonomousElderTests|FullyQualifiedName~GuestAdmissionTests|FullyQualifiedName~GroupServiceTests|FullyQualifiedName~SeasonOfficeTests|FullyQualifiedName~PeerTravelTests'
```

All 53 focused tests passed. The added test compares an ordinary calendar with the same world augmented by future fixtures to activate indexing. It checks a handover and retirement across a single uninterrupted advance, exact transaction and history order, group isolation, no away attendance after the member steps back, a real round trip and rejection of missing links in a retirement record.

A separate `--linked` five-season control on seed 99 verified the year-1 and year-5 round trips. The new `--advance-study` smoke run from year 1 processed 786 fixtures through 2028-06-30 and the resulting file reopened under `--peer-study`. The client build and Release study build reported zero warnings or errors.

In Godot 4.7.2 .NET the existing `tools/qa/phase8_peer_route.gd` route passed in Russian at 1280×720 on a copy made by `--peer-slot` from that year-5 control. The history link from 2031-05-24 opened the correct match at Belgrade. The paid train carried three of five people including Jelena Tomić after two prior refusals. Jasna Rajković remained home. Saving and reopening preserved all transactions, plans, records and the date. Local evidence is in `Local-TERRACE/native-ru-1280x720-fastpeer/01-peer.png` and `02-match.png`. The native run did not load the 50-year file.

Final branch regression using `DOTNET_PROCESSOR_COUNT=3 dotnet test Terrace.sln --no-restore -m:1` passed 406 simulation and 563 persistence tests with zero failures or skips.

## Integrated control at fbd9879

An independent run on the seed-99 year-50 input from the earlier 2128a62 series advanced from 2076-07-01 through 2077-07-01. It loaded in 31,374.9 ms and advanced in 19,370.2 ms (16,801.6 ms CPU, 1,514,007,344 allocated bytes). The 786 results, 213,399 events and uncompressed JSON SHA-256 `7B5E642B39C3C262A84192B2181B815BD719143B1B24BAFE8D70FD80A991121F` matched the pre-index run. These are individual observations on the development machine. The separate [century](PHASE_8_PEER_CENTURY.csv) uses another baseline.

## Calendar and event loading at a5cd031

The original loader rebuilt the fixture directory for every season. Several validators searched the complete history for each service, tradition, archive and return decision, and matched visit receipts linearly. One temporary calendar index now validates existing records and the entire incoming set before adding any seasons. Per-load lookups retain record order and duplicates. Event ownership also checks the inverse link so two meetings cannot claim one object. No persistent cache or format migration.

Run Release Terrace.CityStudy with `TERRACE_LOAD_TIMINGS=1 TERRACE_VALIDATION_TIMINGS=1` and `--advance-study INPUT 1 FRESH_OUTPUT` in a fresh process for each branch. These inputs are from the [peer 99 series](PHASE_8_PEER_CENTURY.csv). Each pair was run in order on a busy Intel Mac. Units are milliseconds. These single observations do not establish percentiles or isolated CPU gains.

| Year and revision | Calendar | Community checks | Institutions | All verification and materialization | Total load |
|---|---:|---:|---:|---:|---:|
| 25 before | 780.63 | 1660.74 | 748.48 | 4807.9 | 8245.2 |
| 25 calendar and objects | 40.99 | 1534.66 | 721.79 | 4027.3 | 7694.1 |
| 25 including minutes | 38.89 | 161.52 | 248.30 | 2122.9 | 5431.8 |
| 50 before | 6678.90 | 5297.86 | 2776.66 | 19676.8 | 27862.7 |
| 50 including minutes | 73.48 | 394.67 | 907.87 | 6887.1 | 14824.0 |

After advancing to July 2, the uncompressed digests were identical within each year. Year 25 SHA-256 `58BF3335A7733341D5FED4491CBED282FC98F3BA187EFE7358DECFF7ABA697B4`. Year 50 SHA-256 `FDF180D0F3FAF6DD20CEC22EE1A88CC6A1021E224CB44B67E3EE780857D7F40B`. The latter compressed pair also matched byte for byte. Neither single day contained a match. Further work remains on calendar schedule replay and JSON allocation in late careers.
