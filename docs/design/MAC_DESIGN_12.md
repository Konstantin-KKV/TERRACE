# Mac campaign review after the four-screen pass

The numbered Mac plan ends at wave 9. This pass continues the design review in [MAC_DESIGN_06](MAC_DESIGN_06.md). The last three review groups below describe work done on this branch. They do not change production milestones or approve a release.

| Review group | What changed or was exercised | Relevant source and routes |
| --- | --- | --- |
| 5 | The observer’s register explains the difference between depth and tier. Search uses published club names and the cities already in the directory. A city offers a dossier only for a group with a visible network node. | RelationshipNetwork, WorldAtlas, RelationshipIcebergPersistenceTests, world_atlas_route |
| 6 | Distinguish duplicate names within a filtered roster. Open a passport or diary from the owner’s page. Show the refund today and the last half-refund date. Inspect cash movements by month and open the original posting. | MainScene, PersonalCareer, MatchdayPlan, CashbookOpening, international_exchange_route |
| 7 | Review the museum and fanzine. Show dated attendance stamps on the workshop passport. Navigate the week book by month. Mark days with multiple commitments. Use explicit ink and paper for the settings dialog. | TerraceCulture, DatedCalendar, PresentationSettingsDialog, campaign_folios_route, cashbook_museum_route |
| 8 | Index parties and fixtures once per passport projection. Rebuild only the current diary page when paging. Exercise new and historical saves, slot recovery and scene transitions. | Passports, PersonalCareer, workspace_performance_route, save_slots_route |
| 9 | Render primary views in two languages, three native sizes and two library modes. Compare graph, cashbook, passport and dated archive navigation after reload. | verify_design_views.py, screen_catalogue, terrace_display_chain_route, dated_receipt_route |
| 10 | Verify the isolated display mode. Give the drawn stand a roof, perimeter and pitch tied to its camera. Exercise the same wide view and paid artwork as the kit mode. | StandSectionProof, WorkshopEditing, MatchdayPlan |
| 11 | Test the edits in context, including a closed agenda, the two passport presentations, focus on return to a filtered receipt, cancellation and profile replacement. | GovernanceTable, ArchiveDesk, CareerBiography, matchday_pointer_route |
| 12 | Review original PNGs, record actual timings and generate small galleries and a verified local source backup. | External review directory beside the checkout |

## Repeat the visual matrix

Use Godot .NET with a real display, Python 3.10 or later and the local library described in the first review. Run from a built checkout. Choose a fresh output directory to keep previous captures intact.

```sh
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
export TERRACE_DEV_LIBRARY="$(cd ../package/dev-library && pwd -P)"
python3 tools/qa/verify_design_views.py ../new-view-matrix --jobs 2
```

The runner launches isolated campaigns. It checks the exit code, expected marker, absence of runtime errors, private catalog state and actual PNG dimensions. The CSV lists the 216 primary frames and their SHA-256 hashes. Fourteen states come from the menu and campaign tour. Four come from a separate workshop order. Extra checkpoints such as the workshop wide preview stay beside their route logs.

## What was measured

The optional setting `TERRACE_LOAD_TIMINGS=1` adds per-section career timings. Run `workspace_performance_route.gd` on a real display with one argument after Godot's `--` separator. Use `--new` or the absolute path to the historical career fixture. A benchmark uses an isolated copy. The scroll sample has 40 frames per view. The resident node and Godot static allocation figures cover five initial workspace visits and fifteen repeat visits. They do not measure total OS memory.

On this Mac, five 1280 × 720 launches of the historical format 16 fixture gave a median 4,982 ms from Continue to the first ready frame. The median for entering the career was 207 ms. The diary page change took 15.7 ms. The largest measured scroll p95 was 15.2 ms. The first two results exceed the proposed 3,500 ms and 200 ms targets. The initial benchmark of this pass measured 331 ms for the passport portion of career construction. Its median after indexing was 31.9 ms. These timings describe this fixture and machine.

## Boundaries

The paired-world test changes a private obligation, then compares the observer's serialized dossiers and visible history before and after reload. It does not prove that every possible hidden change is invisible in every control. The map uses the existing geography. Multiple commitments on one day are a planning cue, not an asserted scheduling conflict. A month in the cashbook groups recorded postings by their payment date. Restricted movements are excluded from the spendable figures. The travel-refund column contains only refunds linked to the group's cancelled journeys.

The original art stays external. The generated stock view has no real venue identity. The photographic interiors still retain the original props and colours. Ledger and career subpages remain dense at 720p. Independent art approval, listening tests with a human reviewer and Windows-specific file-lock tests remain separate from this Mac run.
