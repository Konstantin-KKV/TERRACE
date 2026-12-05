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

## Active strategy comparison

The three-season comparison ran four active strategies and a no-discretionary-spending control. Each used seeds 2026 and 99 and the same two starting groups, Northport Stand Assembly with 520 units and Brow End with 370. Each run reopened a compact slot after season one. Reports matched their repeats byte for byte. The three- and five-season comparisons both ended with zero rejected commands and zero consistency problems.

| Three-season decision | Northport | Brow End |
|---|---:|---:|
| Travel attendance under away priority | 18 | 21 |
| Stories and other community impact under culture priority | 127 | 170 |
| Headquarters rent paid | 540 | 330 |
| Headquarters fit-outs | 1 | 3 |
| Fanzines under headquarters priority | 3 | 3 |
| Ordinary cash remaining under headquarters priority | 325 | 345 |

For these starting budgets, the headquarters strategy paid for the extra capacity and documents its decisions through fanzines. The culture strategy produced more community impact. The headquarters strategy returned rooms voluntarily before default in these runs. The fit-out grants two additional recorded stories at a completed cultural evening, including for groups too small to use the extra capacity. These scripted policies give measured tradeoffs for the tested groups and seeds. Human preference and play patterns remain outside the experiment.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --strategy-years 3 --northern-circuit
dotnet run --project tools/Terrace.SimulationHarness -- --strategy-years 5 --northern-circuit
```

## Regional circuit, 2026–2030

The fifth launcher format adds the Serrandia Coast League and the Lorvenne Valley League to the four existing competitions. Each new league has four fictional clubs, four grounds, four supporter groups and sixteen named founding members. Its clubs play a twelve-match double round robin each season. The starting group is the Customs House Stand in Puerto Calandra. The same save can follow another group.

Run the simulation from the repository root with these commands.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --regional-benchmark 2 1403
dotnet run --project tools/Terrace.SimulationHarness -- --regional-benchmark 5 2026
```

Each run starts on 1 July 2026, saves a compressed checkpoint on 31 December and reloads it into an independent simulator. Both copies advance to the same final date. The harness compares their entire uncompressed saves byte for byte and checks the seasonal scheduler and supporter intake. A third copy with the same seed advances with recurring seasons enabled and discretionary NPC routines disabled.

| Observed result | 2 seasons, seed 1403 | 5 seasons, seed 2026 |
|---|---:|---:|
| Regional clubs / groups / founding supporters | 8 / 8 / 32 | 8 / 8 / 32 |
| Whole-world matches resolved | 148 | 370 |
| Whole-world competitions completed | 12 | 30 |
| Paid matchday plans by regional groups | 49 | 134 |
| International programs initiated by regional groups | 4 | 10 |
| Community bookings by regional groups | 12 | 28 |
| Supporters of regional clubs at the end | 40 | 64 |
| Checkpoint bytes, gzip | 193,875 | 193,908 |
| Creation / checkpoint save / load, ms | 223 / 665 / 158 | 262 / 540 / 137 |
| Calendar advancement by year, ms | 219, 153 | 228, 154, 129, 192, 298 |
| Final replay comparison | Identical | Identical |

The first calendar segment covers 183 days. Subsequent segments cover complete calendar years. Both comparisons without discretionary planning ended with 32 regional supporters and zero regional matchday plans, exchanges or community bookings. Timings are local observations from individual runs. The counts measure simulation outcomes and the replay check covers state fidelity.

The leagues use independent calendars, stable club rosters and reproducible season and fixture identifiers. Fixtures in these leagues and their cultural or economic settings are authored game content. The separate public ground directory supplies verified geography. Catalog validation, season rollover and save replay have additional regression coverage for seeds 99 and 2026 in `RegionalCircuitTests`.

## Serrandia two-division campaign, 2026–2030

`dotnet run --project tools/Terrace.SimulationHarness -- --regional-pyramid-benchmark 5 2026` starts the sixth launcher format and independently replays a checkpoint made after the first season. Across the three regional leagues it created 12 clubs, 12 groups and 48 founding supporters. The whole world completed 87 matches and seven competitions in each of the five seasons. Every season produced the following dated decision.

| Season | Promoted to the coast league | Relegated to the inland division |
|---|---|---|
| 2026 | Paso Teja Unión | Santa Oriela Sporting |
| 2027 | Aliso Molino | Villa Quillara United |
| 2028 | Remanso Ferroviario | Aliso Molino |
| 2029 | Villa Quillara United | Paso Teja Unión |
| 2030 | Aliso Molino | Puerto Calandra Athletic |

The live run produced 192 paid regional matchday plans, 15 regional exchanges, 47 community bookings and 96 regional supporters by the end of 2030. With discretionary NPC planning disabled, those counts were 0, 0, 0 and 48. The independently resumed final save matched the uninterrupted save byte for byte. An observed local run took 222 ms to create the campaign, 227/145/189/268/366 ms to advance each calendar segment, and 486/139 ms to save/load the 226,604-byte compressed checkpoint.

The earlier regional circuit still uses fixed rosters and its original country-level travel fares. The six-format launcher opts new worlds into a second Serrandian tier. The switch is persisted by its founding season, with save format 27 or later. Each tier plays 12 matches over six rounds. A new pair of calendars can open only after both previous calendars finish. A shared place after all table criteria keeps the two clubs in place. The tests check column membership, fixture-date conflicts, club IDs through promotion and relegation, saved paid travel, replay and rejection of overlapping saved rosters.
