# TERRACE · Department pages, waves 261–400

Starting point: [wave 260](MAC_DESIGN_260.md) plus the world supplements at `710314e`. Open a department and select a title in the second row. The first button returns to the long view. Escape also returns when the current field or dialog has no pending input to dismiss. World pages return to the map.

## Review by player action

The last column identifies captures in the `--pages` route. Several captures show different states of one page. The two proof images share number 32.

| Waves | Department | What to try | Frames |
| --- | --- | --- | --- |
| 261–280 | Council | Check the charter and voting roll. Compare applications and branches. Raise a motion and read its terms next to the leadership record. | 01–04, 36 |
| 281–300 | Relationships | Select a group on the iceberg. Review its tier, public sources, private claims and internal decisions separately. | 05–08 |
| 301–320 | Workshop | Change between the five tools. Check the coming matches in an empty attendance passport. Read an event alongside the collection and assign tiers next to the ranking board. Compare the proof with the printed edition. | 09–15, 32, 32-proof-printed |
| 321–340 | Personal career | Switch from the journal to work, duties, cash, travel, membership or diary. Choose a match from the passport. Leave a draft, switch pages, return and print it. | 25–31 |
| 341–360 | Accounts and archive | Start with no transactions, find the budget and open the newspaper. Return after paying for a print run. Check the receipt and history, preserve a search across pages, clear it and use Escape. | 16–19, 34–35 |
| 361–380 | Museum | Make a banner, review its accession, pick it and open an exhibition. Print a fanzine and check the new edition in the archive. | 20–22, 33 |
| 381–400 | World and system windows | Read a week and explore the ground directory in their own views. Return to the map. Inspect the sound and display preview, dated slot menu and overwrite confirmation in the screen catalogue. | 23–24 and catalogue |

## Implementation notes

`MainScene.ReadingDesk.cs` owns the index, return target, scroll position and a stack of restoration actions. A temporary page borrows the department's existing controls. Restore their parents and layout before clearing the temporary page. Keep the network chart in its original tree because it owns shaped text for its lifetime. A personal career refresh rebuilds its journal, so reopen by page key when the same journal is active.

The world supplement keeps its own map return path. Its week and directory reuse the original foldouts and restore their position and fold state. The personal and group passports share fixture rows but use separate schedules and booking destinations. All links use the existing simulation commands and save format.

## Reproduce

Use the Godot .NET executable and a configured local art catalogue for the native matrix. The output directories must be new.

```sh
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
python3 -B tools/qa/verify_design_views.py Local-TERRACE/pages-check --pages --resolution 1280x720 --jobs 2
python3 -B tools/qa/verify_design_views.py Local-TERRACE/inner-check --inner --resolution 1280x720 --jobs 2
```

The first matrix checks 37 states in both languages, both UI scales and both art modes. It checks filenames, resolution, distinct hashes within a run, the selected art mode and Godot's completion marker. Use `--extended` without `--resolution` to cover all five desktop sizes. The existing `--inner` path still checks the long views and the older world supplements.

`tools/qa/verify_live_campaign.sh` includes the keyboard document tour and the mouse route `matchday_pointer_route.gd --desk-pointer`. The latter exercises 19 links and six returns using input events. The screen catalogue includes the week and grounds selectors. Inspect actual captures for legibility and scrolling. A passing hash check cannot establish visual quality.

## Scope

The art catalogue stays local. A clean checkout uses the built-in artwork unless the local library is configured. Empty collections and registers depend on campaign progress. Long histories and enlarged text can require scrolling. This pass covers campaign UI, without changes to release packaging, simulation balance or publishing.
