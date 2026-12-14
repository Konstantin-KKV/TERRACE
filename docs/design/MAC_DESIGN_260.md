# TERRACE · Mac visual pass 161–260

The starting point is [wave 160](MAC_DESIGN_160.md) at `19281e3`. The ranges below group work by player activity. A screenshot may show part of a page, a different selection or the result of an action. Counts of captures and source identifiers should never be used as counts of unique screens.

## Inspection map

| Waves | Start here | What to check | Evidence |
| --- | --- | --- | --- |
| 161–170 | Source index and campaign catalogue | Find named controls, nested tabs, builders, lists and dialogs. Cross-check their containing method and actual route. | `index_client_views.py`, `screen_catalogue.gd` |
| 171–180 | Council → administration | Expand voter eligibility. Read contributions by member, then compare the prospect file with the roster. Open a leadership question to see terms, uncertainty and the ballot. | Inner 01–02, 18–19 |
| 181–190 | Relationships → iceberg | Compare the evidence count, disclosed grounds, dated list and selected source. Select a different relationship. Unknown ties must stay unknown. | Catalogue, iceberg route in both languages |
| 191–200 | World → calendar supplements | Compare the club line with the competition table. Check exchange funds, club requirements and regional costs. Open both notices and check that the follow controls disappear. | Inner 04–07, 20–21 |
| 201–210 | Workshop → chants and community | Switch motif. The title and eight accents follow the rehearsal pattern including rests. Check the programme date, venue and permitted actions. | Inner 10–11, community and audio routes |
| 211–220 | Workshop → banners and fanzines | Inspect the cloth before production. Select a tariff and verify that the print order quantity and quote follow. Inspect printed copies separately. | Inner 12, 14 and document route |
| 221–230 | Personal career → membership and duties | Start as Elena, sign an issue, go from an empty ballot to the agenda, propose a question, book travel, vote and reload. Check the cash review and work register. | Career duties route and catalogue |
| 231–240 | Branches, accounts and archive | Inspect eligible local leaders and the share going to headquarters. Check restricted funds, budget review and related payment papers. Search for a missing date, reset the filters and verify keyboard focus. | Inner 03, 09, 13 and document route |
| 241–250 | Collection, exhibition and decisions | Make the first banner. Follow its record back to the same object. Select it, open the exhibition and close it. Check the cancellation button on return, replacement and match decisions. | Inner 08–09, 14–17, slots and match routes |
| 251–260 | Render and navigation regression | Check the same actions at both text scales, in both languages, with local art present and absent. Inspect a selection at native size for clipping and visual hierarchy. | Inner matrix and live campaign Godot routes |

## Reproduce

Build the .NET solution and use a Godot .NET executable in `GODOT_BIN`. Set `TERRACE_DEV_LIBRARY` to the local development library for the kit cases. Use a fresh output directory for each run.

```sh
python3 -B tools/qa/index_client_views.py > views.csv
python3 -B tools/qa/verify_design_views.py /path/to/new-output --inner --jobs 3
```

The source index uses line patterns. Dynamic controls can be absent or appear as templates. The two headless inner routes in `verify_live_campaign.sh` work without the library. The windowed matrix requires it for half the cases. Its 21 numbered frames cover three resolutions (1280×720, 1920×1080, 2560×1440), RU and EN, 100% and 125%, and two art modes. Each route checks the action results, log marker, expected image names, PNG dimensions and duplicate hashes within that run. Use `frames.csv` to locate the images. Add `--extended` for two intermediate desktop sizes.

## Limits

The pilot exercises one opening campaign. Other constitutions, rejected applications, branch independence, multi-season changes of owner and long player-written text need separate examples. Several uncommon simulation messages can still fall back to English. Some adjacent controls, including the stadium directory and sector editing, retain the previous layout. Automated capture cannot judge readability, artistic quality or audio balance. Development art and generated review materials stay outside the release assets.
