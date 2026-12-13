# TERRACE on Mac · campaign design review 41–56

This pass starts at `78f84c2` on `mac/phase-6` and continues [waves 25–40](MAC_DESIGN_40.md). The client reads the existing campaign, public records and staged artwork. The save schema, settlement rules and export allowlist are unchanged.

## 41–44 · wayfinding and club print

Compare the Production 1.0 type and colour tokens, Design 2.0 screen plates and Expansion 3.0 references with the running client. The private library stays separate. Check the same scenes with the library disabled. The six groups below cover the 18 views in the comparison set.

| Views | What to check |
| --- | --- |
| Menu, settings | Baseline controls, focus and type fallback. The opening compositions are unchanged. |
| Headquarters, council, roster, iceberg | Room photograph and objects, voices and slips, a readable register and dated evidence. Early campaigns have sparse records. |
| Map, calendar, cash and archive | Date stub, selected section and legible amounts. The map can be sparse at the start. |
| Museum, fanzine, away trip | Material, paper and ticket views have distinct labels and links to the source records. |
| Career, passport | Club mark follows the supporter. Check the folded account and actual charges after opening. |
| Workshop, paid order, stand, match result | Compare the illustrated rehearsal to the saved number of holders, amount paid and recorded result. |

The compact navigation uses the display face where available. A perforated calendar stub distinguishes the date from file controls. The two pilot clubs use staged badge details 01 and 16. The other clubs use a stable selection of outlines and motifs in club colours. These combinations can repeat. The same mark follows a club from the header to its programme. Long labels can truncate at 720p. Test the tooltip and scrolling at 125 percent.

## 45–48 · people and group history

* Inspect available funds after the next rent, then follow the cashbook link. Check a wall clipping after publication or a trip.
* Focus different members around the table. The speaking marker follows focus. Only declared positions receive a stance. Check portrait bounds inside the rotated seat.
* Inspect a member's skills, service, recorded change of role and recent grounds. Portraits use the existing atlas. There are no age variants.
* Open an iceberg file and follow the source and date. The index is limited to the observer's projection. A report remains a report. Historical tiers cannot be reconstructed from current relations.

## 49–52 · match and travel

* Inspect the two emblems and previous results on a club fixture, including a first meeting with no prior record. National team fixtures omit club badges.
* Rehearse all five cloth positions and three crowd poses. Check the flag, scarf and cloth motion, then select reduced motion. The rehearsal is illustrative. The paid display uses the actual participants and coverage.
* Lock, duplicate and undo linked layers. Check cost and holder requirements against the unchanged order. No cash or attendance changes during rehearsal.
* Read the ticket, paid amount, route and previous visits. The line diagram is schematic. The fixture data cannot designate cup ties.

## 53–56 · publications, objects and verification

* Compare the two title treatments and the photographic screen on archive jackets. Open the saved article again in either reading layout. The jacket is a display layer. It does not become part of the published text.
* Inspect the maker, condition and restoration entry against the object history. Cloth wear and repair stitching derive from that item.
* Page cues cover opening a file or turning a cover. The folded cashbook builds entries when it becomes visible. The diary and weekly schedule share a filtered payment list. Cloth drawing reuses polygon buffers.
* Check the 18 views in each language, art mode, UI scale and window size. Small labels and the density of lists still warrant human review.

### Repeatable checks

Use a Godot 4.7.2 .NET build with the local library configured in the environment. From the project root run `dotnet build Terrace.sln` and `dotnet test Terrace.sln --no-build`. Run each row separately with the following command and the corresponding route name and arguments.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/$route.gd" -- --language=ru --qa-draw "$@"
```

| Route | Arguments |
| --- | --- |
| matchday_pointer_route | `--expect-window --club-files` |
| matchday_pointer_route | `--expect-window --observer-file` |
| matchday_pointer_route | `--expect-window --career-check` |
| matchday_pointer_route | `--expect-window --assembly` |
| document_reading_route | `--room-proof --covers` |
| document_reading_route | `--objects` |
| terrace_display_chain_route | `--club-print --linked --studies --drill` |
| terrace_display_chain_route | `--venues --compare-revisions` |

Club switching uses the multi-club campaign. The observer test starts in the pilot with a known contact. Pointer journeys inject mouse events in Godot windows. Dummy audio checks event handling only.

### Mac checkpoint

The matrix produced 720 decodable, nonblank PNGs across 40 configurations before the final startup and cashbook fixes. Hashes and dimensions were checked for every file. Visual inspection was by sample. Three failures in the 87-scenario run led to a visibility fix for the cashbook and transformed seat bounds in QA. All three passed on retry and in a final 19-scenario subset. Both languages passed native career and payment persistence checks. The .NET suite passed 420 tests. Repeated 50-year runs matched at seeds 2026 and 99.

Two debug runs on the historical format 16 save took 3,727 and 3,781 ms to reach a ready frame. Skipping the first refresh took 4,194 ms in an experiment and was reverted. Career opened in 200.0 and 203.8 ms. The first workshop visit took 176.5 and 158.6 ms. Later visits took 68–91 ms. The targets of 3,500, 200 and 150 ms respectively remain open. No release-build benchmark was performed.
