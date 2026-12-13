# TERRACE · Mac visual pass 57–80

Baseline [wave 56](MAC_DESIGN_56.md) at `a71579a`. Source studies remain in the private development library. The inventory reads every top-level entry of the three kits, checks staged SHA-256 values and matches run traces by asset key. An absent trace does not prove a file is unused. Phase 5, fonts and sounds have separate loaders.

| Screen | Composition reference | Check in the client |
| --- | --- | --- |
| HQ | prod_hq and the four Phase 5 interiors | A legible room, a real budget and the next binding choice |
| Council, roster | prod_map_council_museum and membership_card | Seats and names on the table, a separate register |
| Relationships | prod_relationships | Depth means knowledge. A visible grade describes affinity |
| World, trip | prod_map_council_museum, world_station_hall, ticket | Show known geography, distinguish the journey from the itinerary |
| Stand | prod_matchday, venue studies | Participants, material, actual cost and outcome |
| Workshop | prod_tifo, material_cloth | A usable drawing surface, occupied rows and coverage |
| Career | prod_career, passport | A named supporter, actual activities and visits |
| Museum, issue | gallery, fanzine, museum_label | Provenance, print, original text and conservation |
| Cashbook, calendar | receipt, document | Searchable records and due dates |
| Menu, settings | ref02 and control skins | Baseline navigation, focus and fallbacks |

## 57–60

The horizontal chapter strip preserves the full width of the stand and the keyboard order. The selected section gets a paper tab. Collapse the file commands to make space for the group name and restore them with the same button. The scroll thumb keeps its hit width. Chapter strips use the club inks.

## 61–64 · people and place

The HQ caption lives on the room photograph. The contact strip links the current members, collection and archive to their records. Upgrade choices still belong to the campaign. The council uses the positions speakers have declared. The register gives the selected member more space. On the iceberg the observer owns the badge. The ink for the tier and the position in the water answer different questions. Keep uncertain evidence separate from public facts.

## 65–68 · clubs and journeys

The pilot badge details remain available with the library. Other clubs draw from eight outlines, ten devices and four fields. They can coincide. The map shows residents and distinguishes prospective journeys from booked ones with dashed and solid lines. The selected ground comes from the venue assignment. The departure hall and stadium share a ticket. The six binding patterns follow existing ground families on tickets and passports. No city coordinates, club histories or cultural facts were generated.

## 69–72 · the stand

After a paid display, offer a short reconstruction from the recorded deployment and attendance. It stops at the achieved coverage. This is a visual replay of an outcome, with no simulation clock or second payment. The report shows participants from the player's group. Reduced motion disables the replay, including after changing settings with the report open.

## 73–76 · the workshop and archive

Use cloth seams on the proof and registration marks at the drawing surface. Illustrated covers rotate through three layouts by issue sequence. Switching to reading view keeps the saved text. The museum shelf opens up to four recent objects, with conservation and custody still available. The passport mounts the photograph, carries the home binding and distinguishes visits with stamps.

## 77–80 · handling, layout and verification

Reuse crowd textures within the stand, open the scrapbook on demand and add a short synthesized cloth cue. At larger font sizes shorten the masthead where needed and preserve the chapter name on its tab. Keep the plot independent of the selected city's text and draw the lines beneath the place labels. A city swap used to change the plot width by 86 px in a 720p test.

Use the [wave 56 command](MAC_DESIGN_56.md#repeatable-checks) with the following routes. Set TERRACE_CAPTURE_DIR to a fresh absolute output directory for each run. Run the atlas check in both languages with and without the large scale flag.

| Route | Additional options after the language and draw flags |
| --- | --- |
| screen_catalogue | --primary --atlas-reflow, optionally --large-ui |
| screen_catalogue | No options for the 75-view walkthrough |
| document_reading_route | --objects --shelf |
| document_reading_route | --room-proof --covers |
| matchday_pointer_route | --expect-window --design-review --require-kit-visuals |
| matchday_pointer_route | --expect-window --career-check |
| terrace_display_chain_route | --club-print --linked --studies --drill --unfurl |

The paid test used 340 and two of seven holders. The route compares saved state before and after the replay. Run the image matrix with the local library configured via TERRACE_DEV_LIBRARY and the engine via GODOT_BIN.

```sh
python3 tools/qa/verify_design_views.py "$OUTPUT" --jobs 4 --extended
```

The matrix covers 18 views, two languages, two scales, five sizes and both library modes. Visual review uses a sample. Pointer tests inject events into Godot. Dummy audio checks event handling only. The opening compositions, calendar and ledger need a further design pass. Current portraits do not age. Weather and a minute-by-minute account cannot be inferred from a deployment record.

### Local timing

Two separate debug runs in a 1280 × 720 window used the same historical format 16 save. The 50-year campaign reached a ready frame in 3968 and 3783 ms. Career took 207 and 195 ms. The workshop took 165 and 160 ms on first opening and 66–90 ms thereafter. The respective targets of 3500, 150, 120 and 60 ms remain open. In the second run, deserialization took 2338 ms and validation and materialization took 800 ms. These timings vary between launches. The route checks completion and does not enforce the budgets. The save format, campaign rules and export allowlist are unchanged.

### Local verification

Godot 4.7.2 .NET produced 720 decodable, nonblank images in the final matrix. SHA-256, dimensions and distinct images within each configuration were checked. The comparison gallery uses a 720p sample. The four atlas geometry runs passed at 100 and 125 percent in RU and EN. The expanded Russian walkthrough reached 75 captures. Both language variants of the payment and restart check passed during the pass. The final .NET run passed 420 tests. Repeated 50-year simulation runs matched for seeds 2026 and 99. None of these checks assigns an art-direction score or certifies audio quality.
