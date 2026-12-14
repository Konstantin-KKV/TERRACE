# TERRACE · A match, a room and a season

This pass starts at [wave 400](MAC_DESIGN_400.md), commit `b6f8fdd`. The ranges describe review themes. Screens and campaign states overlap.

## Review route

| Waves | Inspect | Player action and evidence |
| --- | --- | --- |
| 401–430 | Chapter navigation | Compare the production HQ, match, career and relationship references with the running campaign. A graphite rail separates chapter links from the paper being read. Selected ink, focus outline and the return link have different states. Titles and controls stay native in both languages. |
| 431–460 | Room | Compare an informal meeting place with the leased room. Open the cash projection, wall banner, latest clipping and last visits. Inspect the same room in daylight and evening light. The balance is a projection for one rent payment or move-in. |
| 461–490 | Identity and history | Compare group colours on the chronicle, personal membership, printed jacket, programme and album. The chronicle uses the observer's visible proposals, direct questions and obligations. No undisclosed relationship score is queried. |
| 491–520 | Matchday | Open the programme before paying. Compare prices, expected attendance and available cash. Travel by rail and check the receipt. At full time compare actual visitors and display holders. A group passport supplies the ticket and first-visit sticker. |
| 521–550 | Season book | Open from the world, programme or accounts. Select a league season and a cash month independently. Match buttons show the home score first. Select a posting to inspect its transaction. The cash chart covers twelve calendar months ending in the selected month. |
| 551–575 | Input and sound | Inspect paper and register cues, the entrance of the score stamp, keyboard focus, motion preferences and the home stand replay. Leave and revisit the book. Check the selected month, season and visit. |
| 576–600 | Regression | Play two completed league seasons and inspect the next schedule. Exercise the first visit, failed booking, low cash, underfilled display, long edition, room objects, archive filters and save recovery. |

## Data and rendering

- `MainScene.GroupColours.cs` uses the club palette, existing crest and a deterministic stripe repeat from the group name. The same group keeps its identity across the printed surfaces. Different groups can share a club crest.
- `MainScene.Scrapbook.cs` projects the existing attendance passport. The sticker for each city and ground opens its first recorded visit in the current filter. Booking alone adds no stamp. The pictures illustrate the setting. They are drawn from the existing kit and do not document a particular stadium.
- `MainScene.MatchProgramme.cs` uses the current fixture, existing previews and recorded orders. It calls the existing payment, calendar and museum views. The three photographs group the origin, ground and result. The stadium replay uses the recorded chant motif, voices and intensity. It does not invent a minute-by-minute match log.
- `MainScene.SeasonComparison.cs` uses the projected league standings and each season's fixture IDs. A match counts once for group attendance. Individual visits sum the party sizes. Calendar cash periods use the existing spendable cash effect of each transaction, with restricted movements excluded. A month without postings contributes zero net recorded movement. These periods are independent of the league season.
- The book selection, filter, page and presentation changes are transient. There is no save migration, new item economy or simulation rule. The private library stays outside Git. Without it, the application uses its bundled rendering paths.

## Reproduction

Run from the repository root with Godot .NET configured in `GODOT_BIN`. Native matrix checks require the local art catalogue and a new destination directory. The live campaign script also runs harness checks beyond the individual Godot scenarios.

```sh
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
python3 -B tools/qa/verify_design_views.py Local-TERRACE/trip-check --journey --resolution 1280x720 --jobs 2
python3 -B tools/qa/verify_design_views.py Local-TERRACE/pages-check-600 --pages --resolution 1280x720 --jobs 2
python3 -B tools/qa/verify_design_views.py Local-TERRACE/inner-check-600 --inner --resolution 1280x720 --jobs 2
```

The journey matrix checks 13 named states per case, including a separate chant replay and home result. Use one window for mouse testing. Concurrent visible windows can interfere with pointer focus. The keyboard matrix uses both locales, both text scales and both artwork modes.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 --audio-driver Dummy \
  --script "$PWD/tools/qa/matchday_pointer_route.gd" -- --match-journey --language=ru --verify-motion
```

Use `document_reading_route.gd` with `--room-proof --covers --shelf` for the correspondence between the wall objects and archived issues. Use `season_continuation_route.gd` for the comparison across seasons. Each run creates an isolated profile. Frame counts are counts of states. Resolution and hash checks do not replace inspection for readability or art direction.
