# TERRACE 7.2 · Internal handoff

The Intel macOS build is suitable for internal scenario testing. The campaign now distinguishes the number of people on the books from the people who can deliver a trip. A leadership appointment, a booking and a completed journey have separate effects. The main open gameplay question is whether a player still wants to continue the career after repeated seasons.

## Revisions and checks

* Starting commit 2c74cc6 on mac/phase-7. The [control](PHASE_72_BALANCE_BASELINE.md) describes the checks performed before changes.
* 25fefaf contains career work. 27b2dc6 integrates season reviews. 0678ed2 provides the common comparison harness. 05d4328 corrects regional dues and the council total. The executable is **2a47089**. Later commits add tests, reports and handoff records. The delivery directory supplies the exact final commit separately to avoid self-referential hashes.
* 381 simulation and 393 persistence tests passed with no skips in two final runs. The base live sweep passed 129 direct cases plus nine distinct prepared scenarios. The extra runner also repeats five. A targeted sweep rechecked 22 affected cases. These counts do not include the new windowed routes. Four Windows packaging tests ran on macOS, with no Windows launch.
* On a stale incremental build a retiring supporter boarded an international away trip. Comparing source digests in the debug symbols exposed the stale build. Recompiling the simulation produced four passing elder cases including the regional test. The complete suite and the [supplemental age and regional comparison](PHASE_72_STARTS.md) use the corrected logic.
* [Primary comparison](PHASE_72_BALANCE.md) covers 60 manager and 18 career trajectories through year 50 plus 16 shorter career starts. All 390 long-grid snapshots survived compact save/load/save and two matching next days. The earlier regional build was corrected separately. On the final runtime six selected full campaigns reproduced 27 of 30 compressed snapshots byte for byte. The other three matched after correcting only the English singular in a match receipt. All 30 packaged saves replayed after extraction.
* All 100 original 7.1 checkpoints passed deterministic advancement. The 70 group saves matched the original next-day digests. The 30 personal saves convert to evidence-based recognition on the first new day. Restoring only the old reputation and absent version in an isolated memory copy reproduced the original hashes for every one. A displayed score can drop from 100 to 40. Cash, history and documents survive unchanged.
* The app package passed the allowlist check, architecture inspection, two exported save/reload process pairs, archive extraction and deep signature verification. Only Intel execution was observed. Optional external art remains outside the executable. Launching with no development library uses the fallback. The recording uses local studies and dummy audio.

## What was played

| Journey | Live action and evidence |
|---|---|
| Join | phase7_decision_route starts a nonmember, crosses admission, a paid away choice, promotion and reload. |
| Work outside office | phase72_career_route publishes a signed edition, checks the receipt and goals, then reloads. |
| Work and housing | The same carer signs one of two leases. The following bill is 30 or 42. The personal account pays. |
| Design and deploy | terrace_display_chain_route revises the design, reserves the material lot, plays the fixture and verifies usage, grips and historical revision. |
| Multi-season travel | phase71_return_route starts with earlier paid history and compares training and partnership on a later trip. The ten-year office case checks another paid trip. Travelclub provides a 50-year comparison. |
| Growth | phase72_office_route observes a 12/13 passenger projection on a 20-seat booking. A coordinator gets the thirteenth traveller to the match. |
| Succession | The same route with --handover completes the April 2063 vacancy and finds the published appointment after reload. |
| Decline and revival | phase71_revival_route starts on the closed rebuild-5 checkpoint and restores the group. Neglect stays closed. |
| Mentor | veteran_story_route links an old paid visit to a younger learner, a skill, two memories and a blocked repeat. The tenth-season invitation separately tests a lesson vs printing. |
| Change course | phase72_office_recall changes responsibility via keyboard, verifies four linked decisions and finds Irina's outcome. The player changes from centralized work to delegation in the established campaign. Consolidate, studio and pivot exercise further policy changes in the harness. |

## Delivery and reproduction

Open the [acceptance matrix](PHASE_72_ACCEPTANCE_MATRIX.md) and [trade-offs](PHASE_72_PHASE_8_READINESS.md) together. Local artifacts are in Local-TERRACE/p72/delivery. The 1920×1080 film contains nine chapters, 3,338 frames at 24 fps and no audio. The full gallery contains 181 distinct images, with 13 selected for the smaller preview. Visual material spans the documented test revisions. The test archive contains runner output, traces, per-run times and digest evidence. Save archives include a setup guide. The source bundle is independent of test media and optional art.

Use a new empty QA output path. Use the actual 7.1 reference logs and saves for the migration check. The compact checker will fail on a changed next-day digest outside the two explicit migration fields.

```sh
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
h=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
python3 -B tools/qa/phase72_campaigns.py "$h" "$out/groups"
python3 -B tools/qa/phase72_campaigns.py "$h" "$out/careers" --grid personal
dotnet run --project tools/qa/Terrace.Continuity -- --grid "$out/groups" "$out/day-groups"
dotnet run --project tools/qa/Terrace.Continuity -- --grid "$out/careers" "$out/day-careers"
dotnet run --project tools/qa/Terrace.Continuity -- Local-TERRACE/p71/final Local-TERRACE/p71/final-replay.log "$out/legacy"
dotnet "$h" --office-slot "$out/groups/seed99/expansion/expansion-10.json" "$out/growth.json" travel
dotnet "$h" --office-slot "$out/groups/seed99/expansion/expansion-25.json" "$out/handover.json" handover
```

The trial harness uses actual commands after the supplied opening state. Injected age, cash and trust cases are controls. The reported wall times include concurrent activity. Performance claims use the separate matched frame traces.
