# Taking a workshop print to another ground

P8-262, P8-265, P8-267 and P8-268. The [existing crew forecast](PHASE_8_CREW_FORECAST.md) also supports an away study. Source geometry stays on the real workshop grid, 12 × 4 or 16 × 6, with the original 34 × 12 m print specification. The ground changes the projected sightline. Printed dimensions, stadium geometry and guest admissions are separate quantities.

## Choices

Open **Away rehearsal** in Holders with a valid draft. Cycle through upcoming club away dates and, before booking, currently available fares. The study refreshes the projected image, availability, ticket information, travel cost, remaining print budget, crew, time to prepare, quality and missing material. It uses the fixture's current ground profile or an explicitly illustrative view. A pilot without an admission pool displays an unknown quota.

* Before booking, each transport quote uses the same staffed attendance, vehicle capacity, available guest places and post-fare balance as Matchday. Viewing an offer cannot reserve a place.
* A booking uses the existing receipt and the current group balance. Expected holders are limited by the eligible party, travel workload, actual vehicle seats, allocated admissions and print sector. A returned booking cannot be used. The study does not spend the fare again.
* **One absent** removes one expected holder for a hypothetical comparison and uses an illustrative 22% background crowd. Restore crew or close the sheet to leave the study. Only the holder count affects deployment and cost choices.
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
