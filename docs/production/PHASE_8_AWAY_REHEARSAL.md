# Taking a workshop print to another ground

P8-262, P8-265, P8-267 and P8-268. The [existing crew forecast](PHASE_8_CREW_FORECAST.md) also supports an away study. Source geometry stays on the real workshop grid, 12 × 4 or 16 × 6, with the original 34 × 12 m print specification. The ground changes the projected sightline. Printed dimensions, stadium geometry and guest admissions are separate quantities.

## Choices

Open **Away rehearsal** in Holders with a valid draft. Cycle through upcoming club away dates and, before booking, currently available fares. The study refreshes the projected image, availability, ticket information, travel cost, remaining print budget, crew, time to prepare, quality and missing material. It uses the fixture's current ground profile or an explicitly illustrative view. A pilot without an admission pool displays an unknown quota.

* Before booking, each transport quote uses the same staffed attendance, vehicle capacity, available guest places and post-fare balance as Matchday. Viewing an offer cannot reserve a place.
* A booking uses the existing receipt and the current group balance. Expected holders are limited by the eligible party, travel workload, actual vehicle seats, allocated admissions and print sector. A returned booking cannot be used. The study does not spend the fare again.
* **Try one fewer** removes one expected holder for a hypothetical comparison and uses an illustrative 22% background crowd. The strip shows the current rehearsal count against the expected party. Select **Bring one back** or close the sheet to leave the study. Only the holder count affects deployment and cost choices.
* **Centre print** offers a rigid translation when an affordable and timely composition can gain room at its edges. It uses the complete original first, then the cheaper material choice or the reviewed crew fit if necessary. Unchanged dimensions, holder demand and cost of the chosen fit are required. Visible locks prevent movement. Hidden pieces stay stored. The print cannot move outside its sector. Review checks each changed material, omission and new position before a single undoable draft edit.
* The camera reports free grid margins, cropped raised cells, the minimum on-screen side height of fully framed cells and fully framed, fully raised non-space letters. The camera reads the same four material corners rendered for each piece. A partially clipped cell counts as cropped. This geometric warning covers visibility only. Reading comfort still depends on the viewer. Switch to wide view to see missing edges, or a detail lens to inspect lettering.

Save the adaptation as an ordinary revision. A separate stadium assignment, binding away order and physical copy are outside this slice. Paid design deployment remains restricted to home matches by the existing simulator. No game save format changes or changes to paid travel. Multi-sector composition, independently manufactured pieces and surveyed ground dimensions remain open.

## Verification

Run the native command in [the Workshop note](PHASE_8_WORKSHOP.md) with `tools/qa/phase8_away_run_route.gd` and fresh capture directories. The default route compares two authored stadium profiles, visible lettering, a right-side inspection crop and the wide view. It switches fares, simulates a missing holder, reviews a move from (1,1) to (4,2) on the second ground and checks undo, redo, a second saved revision and reload. Both the original revision and the cut's identity and dimensions survive. No additional payments, travel or choreography orders appear.

For the quota route, use the existing private fixture maker. Supply an unused output path in `$out/quota`.

```bash
dotnet run --project tools/qa/Terrace.CityStudy -- --quota-slot "$out/quota"
export TERRACE_DISTANCE_FIXTURE="$out/quota/sample.json.gz"
```

Append `--quota` to the Godot user arguments. The route copies that fixture into a new private profile and checks the source digest afterwards. The sample party has eight paid coach seats, two admissions and six waiting. Two holders open 20 of 30 positions. With one absent they open 10 of 30. The reviewed alternative hides two layers, retains the third cut, centres it intact and prices the new print at 20 with all 10 positions open. Undo restores the original and the saved campaign remains identical.

The build had zero warnings and errors. All 406 simulation tests and 537 persistence tests passed in this isolated worktree. The four new cases in `GuestAdmissionTests.Rehearsal.cs` exercise an actual ticket release from two to three after loading, final issued attendance, transport and print budget separation, sold-out and cancelled trips, and rigid translation on both grid sizes with locks, invisible cuts and physical dimensions checked.

Both native routes passed in Russian and English at 1280×720, 1920×1080 and 2560×1440 with Godot 4.7.2 .NET on Intel macOS. The existing original and reduced home-purchase routes passed again at 720p. Across the fourteen runs, all 76 captures matched their target dimensions. Visual inspection included the right-hand crop at White Borough Oval, the sparse Russian lettering and the reviewed guest fit at Sportplatz am Webstuhl. The latter uses a labelled illustrative ground image. Other platforms and physical attendance at an away choreography remain unverified.

## Suspended cards under sparse attendance

A row or stack of hanging panels now shows an upright at each end of its shared top line. Both feet are projected onto the local bank below the lowest card and ties connect the outer cards. The existing raised-arm cutout and measured palm positions stay responsible for the hand contact. The pose reference is the bottom row of the existing local v2 study. No art was added.

In the sparse rehearsal only, already queued anonymous spectators may gather on an open part of the same tread under the cards. The pass preserves their clothing, pose, scale and depth order, checks aisles and holder clearance, skips seated spectators and does not add a spectator or turn one into a holder. This is separate from the recorded match audience.

Use the quota route above with `tools/qa/phase8_panel_contact_route.gd` and `TERRACE_TRACE_BENCH=1` for the fixed camera probe. The optional `--reference` argument is for the earlier renderer that lacks post counters. Measurements below compare the same Russian screen at 244c4a0 and after the change on Intel macOS with Godot 4.7.2 .NET. Ten warmup redraws precede 96 forced draws of the actual one-holder rehearsal. Times are CPU microseconds for the existing stand counters. They exclude the rest of the interface, GPU and frame pacing.

| Resolution | Version | Crowd median / p95 | Material median / p95 | Managed bytes median / p95 |
| --- | --- | ---: | ---: | ---: |
| 1280x720 | Before | 356 / 384 | 623 / 827 | 1328 / 1328 |
| 1280x720 | After | 593 / 752 | 1201 / 1499 | 1328 / 1328 |
| 1280x720 | After, repeat | 369 / 390 | 702 / 781 | 1328 / 1328 |
| 1920x1080 | Before | 357 / 409 | 641 / 831 | 1328 / 1328 |
| 1920x1080 | After | 564 / 607 | 1157 / 1422 | 1328 / 1328 |
| 1920x1080 | After, repeat | 371 / 399 | 720 / 803 | 1328 / 1328 |

Both post-change timings are included because the first run was markedly slower. The repeated run added 79 µs to median material draw time at both resolutions, with no change to measured managed bytes. Host load was uncontrolled. The fixed camera test passed in both languages at 720p, 1080p and 1440p. The centred case retained one holder, two visible hands, ten suspended panels and 68 anonymous figures. Four of those figures moved within their rows. The raw before and after counts also matched on the original quota and one-absent previews.

Ten final native runs including the two repeats produced 52 size-checked captures. The English multi-ground away route passed again. The Russian mixed-material route with `--grip-study --venues` projected 96, 97, 200 and 1008 people, restored the four original hands and verified the paid order on reload. No artwork, simulation quantities or save fields changed.
