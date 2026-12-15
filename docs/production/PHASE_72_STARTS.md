# Phase 7.2 · Starting conditions and generational turnover

## What the age comparison caught

At seed 99, North Stand Collective began with two ordinary pilot founders and ten fictional regulars. Giving those ten supporters ages 18–27, 33–42 or 58–67 produced exactly 9,455 cumulative visits and 6,540 cash in each run at fifty years. The oldest opening still listed seven of those ten as regular matchgoers at ages 108–117. Their chair could hand over leadership, while the other supporters had no equivalent way to relinquish ordinary duties.

The [NPC season review](../../src/Terrace.Simulation/AutonomousElders.cs) now follows the same two steps as management. From 65 a regular, active member or organizer can pass on away travel after attending at least two paid fixtures in a completed league season. Someone under 65 on the remaining roster must also have attended. A veteran from age 75 can withdraw from regular attendance following a paid home visit, leaving at least three eligible people. A new mentor cannot retire again that day. Both changes leave a private minute, an individual memory and a link to the actual fixture and season. The player, their group, the incumbent, sponsors of pending bids and groups with pending votes, disputes or unfinished trips and displays are protected. A mentor from this review gives up away seats including international away days. The group can still hire transport. No past visit or identity is discarded.

The [four regression cases](../../tests/Terrace.Persistence.Tests/AutonomousElderTests.cs) reproduce both domestic and regional handovers, compare resumed and uninterrupted history IDs, reject a false proof from another season and check a small group's continued travel. Simply advancing an unbooked player group grants no handover. The regional test initially caught a mentor still travelling abroad. Resolving the venue from the group's perspective fixed the error. All four passed together with three management cases in `Local-TERRACE/p72-starts/fix/test-c.log`.

## Matched openings

[StartGrid](../../tools/qa/Terrace.StartGrid/Program.cs) starts every pilot arm on 1 July 2026. Each run selects Railway, begins Elena Sokolova's ordinary career, leaves North autonomous and issues no further commands. The comparison uses seeds 99 and 2026. The original North founders are Mikhail Orlov and Aida Karimova. The standard test adds ten regulars aged 33–42 with alternating logistics and cultural skills, starting with logistics. The [receipt check](../../tools/qa/Terrace.StartGrid/check.py) compares the entire opening saves after masking only the ten synthetic dates of birth. The age forks preserve every other field.

Other forks change the standard opening by putting Aida in charge instead of Mikhail, lowering opening cash from 1,000 to 90, renting through the ordinary command, or renting and ordering the fit-out on day one. The room costs 120 deposit and 15 for the first week. A fit-out costs another 90, raising indoor capacity from 30 to 42 after one week. The two premises arms keep the actual payments and terms. A simple headcount comparison with the original opening also varies the available skills.

### Year 50 · seed 99

Visits and missed places are sums over settled plans. Missed places count all entries in `LeftBehind`, including access restrictions. Registered membership includes inactive supporters and candidates. The chair column records who ended in office.

| Opening | Registered | Inactive | Veterans | Cash | Indoor seats | Plans | Visits | Missed | Chair |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Original two | 46 | 2 | 3 | 4,982.5 | 12 | 275 | 6,347 | 159 | Polina Nazarova |
| Standard twelve | 57 | 9 | 5 | 4,877.5 | 12 | 288 | 8,493 | 251 | Polina Nazarova |
| Younger | 57 | 4 | 10 | 4,842.5 | 12 | 289 | 9,111 | 224 | Polina Nazarova |
| Older | 57 | 10 | 5 | 4,515 | 12 | 278 | 7,352 | 231 | Polina Nazarova |
| Aida chairs | 57 | 9 | 5 | 4,605 | 12 | 291 | 8,594 | 252 | Polina Nazarova |
| Cash 90 | 57 | 9 | 5 | 4,880 | 12 | 284 | 8,454 | 242 | Polina Nazarova |
| Rented | 22 | 2 | 2 | 1,357.5 | 30 | 192 | 2,196 | 695 | Polina Nazarova |
| Fitted | 10 | 3 | 2 | 152.5 | 12 | 164 | 1,430 | 633 | Darya Davydova |

### Progress across eight openings · seed 99

Cells show minimum, median and maximum. The same eight careers continue across the rows.

| Year | Registered | Cumulative visits | Cash |
|---|---|---|---|
| 1 | 2 / 12 / 12 | 12 / 50.5 / 54 | 685 / 1,313.75 / 1,327.5 |
| 5 | 6 / 12 / 14 | 82 / 261 / 314 | 662.5 / 1,116.25 / 1,322.5 |
| 10 | 7 / 17 / 18 | 212 / 563.5 / 683 | 572.5 / 1,470 / 1,852.5 |
| 25 | 14 / 32 / 33 | 791 / 2,368 / 2,809 | 877.5 / 3,140 / 3,977.5 |
| 50 | 10 / 57 / 57 | 1,430 / 7,903 / 9,111 | 152.5 / 4,723.75 / 4,982.5 |

**The same roll now covers different levels of participation.** Eight of the ten initial older regulars remained recorded as inactive and two had left. The older cohort made 1,759 fewer cumulative visits than the younger group despite both finishing with 57 registered members. The fitted room initially added twelve seats. In this unattended scenario its recurring bills continued until the room was lost on 29 April 2076. The room-only group paid 39,270 over the campaign and retained its tenancy. This leaves an open strategic question about timely withdrawal from an unaffordable room.

**Seed sensitivity remains modest.** The second seed produced the same year-50 visits and registration counts in all eight arms. Seven ended with Ulyana Krylova in office and the fitted opening with Yaroslav Sorokin. That group finished with 307.5 cash. A named successor and some financial outcomes differed. These few scripted starts cannot establish general campaign variety or human interest.

## Regional comparison

The pyramid comparison at seed 2026 followed all twelve installed regional groups through the same five horizons. The table keeps each club in its **founding** cohort across promotion and relegation. Only the eleven autonomous groups are included below. These are three cohorts in one world.

| Initial league | Groups | Initial cash | Year 50 cash | Registered | Inactive | Visits | Missed |
|---|---:|---:|---:|---:|---:|---:|---:|
| Lorvenne Valley | 4 | 1,925 | 4,392.10 | 70 | 4 | 11,352 | 2,597 |
| Serrandia Coast | 4 | 1,845 | 4,625.68 | 111 | 4 | 12,161 | 4,392 |
| Serrandia Inland | 3 | 1,325 | 3,242.22 | 67 | 5 | 8,701 | 2,753 |

**The unattended regional comparison exposed an uncapped dues stream.** Los del Andén, the fourth Inland group and the player selection, stayed at four members with no bookings. Its treasury reconciled. The issue came from collecting every month even with no expenses. The original gate excluded every regional competition.

The [regional pause](../../src/Terrace.Simulation/AssociationPressure.cs) now counts distinct completed seasons across promotions. The group finished in the Inland Division in 2026 and 2027, then on the coast in September 2028. Its first 26 calls at 36.80 added 956.80 to opening cash of 410. On 1 October 2028 it recorded a single private decision suspending further calls. Two [new regression cases](../../tests/Terrace.Persistence.Tests/RegionalDuesTests.cs) start with and without the pyramid. Both spend down to the reserve, verify no call at the floor, then spend one more unit and find one new call and one restart minute. Those cases and 31 related checks passed in `dues/test.log`. Dues for remote groups follow their existing rules.

Across the sixteen North starts and one regional start, all 102 checkpoint pairs passed the [independent check](../../tools/qa/Terrace.StartGrid/check.py), including the seventeen openings. The North batches took 39.70 seconds at seed 99 and 57.09 seconds at seed 2026. The regional control took 289.28 seconds. Its final compressed save was 23,835,709 bytes. The last 25-year interval alone took 241.90 seconds under concurrent load. Timing is a diagnostic on this host. See `final/audit.log`, `final/founders{99,2026}.csv` and `final/regions2026.csv`.

**The matched rerun closed that gap.** The opening and year-one saves were byte-identical across the two runs. All 66 rows for the other eleven groups matched on the reported gameplay metrics through year 50. That comparison excludes the file hashes, lengths and elapsed times. The six additional regional receipt pairs bring the verified total to 108 pairs. The corrected run took 310.43 seconds and its final slot occupied 23,762,414 bytes.

| Selected group | Opening | 1 year | 5 years | 10 years | 25 years | 50 years |
|---|---:|---:|---:|---:|---:|---:|
| Original dues | 410 | 851.60 | 2,618 | 4,826 | 11,450 | 22,490 |
| With reserve review | 410 | 851.60 | 1,366.80 | 1,366.80 | 1,366.80 | 1,366.80 |

The owner still has the same four registered members and no orders. The test isolates unattended collection. Wider conclusions about regional growth under active management require other strategies. The paired receipts and metrics are in `dues/audit.log` and `dues/regions2026.csv`.

**Existing cash remains intact.** A separate incoming-save check loaded the old July 2031 and July 2076 regional slots. The new simulation kept the accumulated 2,618 and 22,490, paused once on 1 August of each respective year and added no membership dues. Each copy loaded again and both source hashes remained unchanged. The log and local reproduction source are in `dues/incoming`.

## Independent controls

- The existing `--organization-contrast` at seeds 99 and 2026 produced the same 28 rows before and after the change. Seven openings per seed each ran to years 2 and 10. At 99 the unendorsed challenge kept Mikhail Orlov. The otherwise identical endorsed challenge put Aida Karimova in office. Removing the founder's community skill prevented the depot drive. Starting at 90 reduced paid plans at year two from twelve to four. These are opening counterfactuals.
- On the incoming build `--scale-seasons 99` exercised two groups with 200 in the selected roster and runs with 10, 50 and 200 organizations. In the latter three the selected group and extra groups each began with ten. The existing second group remained small in every case. At the second July checkpoint the densest run had 1,993 registered members and 2,188 settled plans. Replay, cash and unique membership checks passed. This is a two-season control. Its synthetic age mix does not test retirement.
- With `--regional-pyramid-benchmark 2 2026` the integrated runtime recorded 68 regional matchday bookings, six exchanges and 19 community bookings, compared with zero in all three categories when NPC planning was disabled. The second year reproduced the uninterrupted save from the previous checkpoint.
- Twenty incoming slots passed the independent next-day replay check. Sixteen are unmodified Phase 7.1 year-one and year-fifty slots for council, household, passive and expansion at seeds 99 and 2026. Four are the incoming older and fitted year-fifty arms. Reload grants no retroactive changes to prior identities or trips.

## Reproduction and evidence

The local root is `Local-TERRACE/p72-starts`. The control used the integrated Phase 7.2 snapshot from the working tree after `ec07288`. The final run used the tree after `25fefaf` with the economy, season office and elder changes subsequently recorded in `a64eb38` and `27b2dc6`. The incoming and final binary manifests are `revision.sha256` and `final/revision.sha256`. The simulation SHA-256 values begin `b2aebb16fc55` and `f654b016c11f` respectively. The corrective regional build used `0678ed2` plus the new regional dues rule recorded in `05d4328`. Its exact simulation hash starts `6a657b1f1816` in `dues/revision.sha256`. The binaries, CSV receipts, compressed checkpoints, replay pairs, logs and process times are local. The intermediate `fix` and `after` runs diagnose the travel exception and are excluded from final counts.

The [standalone checker](../../tools/qa/Terrace.StartGrid/Terrace.StartGrid.csproj) binds to the same compiled DLLs as the harness. From a fresh checkout use Bash from the project root. Retain the output folder. Reusing an existing run directory is rejected.

```bash
set -eu
mkdir -p Local-TERRACE
out="$(mktemp -d "$PWD/Local-TERRACE/start-grid.XXXXXX")"
dotnet build tools/Terrace.SimulationHarness
bin="$PWD/tools/Terrace.SimulationHarness/bin/Debug/net8.0"
h="$bin/Terrace.SimulationHarness.dll"
dotnet build tools/qa/Terrace.StartGrid -p:TerraceSnapshot="$bin" --artifacts-path "$out/build"
grid="$out/build/bin/Terrace.StartGrid/debug/Terrace.StartGrid.dll"
for seed in 99 2026; do
  dotnet "$grid" "$seed" founders "$out/founders$seed" > "$out/founders$seed.csv"
done
dotnet "$grid" 2026 regions "$out/regions2026" > "$out/regions2026.csv"
python3 -B tools/qa/Terrace.StartGrid/check.py "$out"
dotnet "$h" --organization-contrast "$out/contrast" > "$out/contrast.log"
dotnet "$h" --regional-pyramid-benchmark 2 2026
dotnet "$h" --scale-seasons 99 "$out/scale"
dotnet test tests/Terrace.Persistence.Tests --filter 'FullyQualifiedName~AutonomousElderTests|FullyQualifiedName~SeasonOfficeTests|FullyQualifiedName~RegionalDuesTests'
```

To repeat the paired audit against the local evidence, run `python3 -B tools/qa/Terrace.StartGrid/check.py Local-TERRACE/p72-starts/final --corrected Local-TERRACE/p72-starts/dues`.

The checker writes an opening and five dated checkpoints per run. It balances ordinary cash against receipts, verifies the player-control boundary for each North comparison, checks for reported intake or planning errors and requires a byte-identical compressed save upon reload. Each subsequent interval starts from that loaded state. CSV timings cover only the advance since the previous checkpoint. Process durations in `.seconds` include all saves and loads under concurrent test load.
