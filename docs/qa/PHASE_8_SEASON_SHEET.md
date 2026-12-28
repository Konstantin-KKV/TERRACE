# V431 · Club print calendar

P8-067. The existing workshop offers the normal two shifts alongside an optional supplement. It checks the group's real season or signed international programme on the proposed evening. A club can order a particular edition once. The artist pays for materials through the existing group invoice. Only completed work with the artist present contributes the extra stories.

| Evening in 2026 | Editorial opportunity | Added cost | Stories with ordinary shifts → with supplement |
| --- | --- | ---: | ---: |
| 5 July, Belgrade | Within 35 days before the opener on 18 July | 5 | 9 → 12 |
| 18 October, Belfast | Between rounds on 17 and 20 October, at most four days apart | 11 | 10 → 13 |
| 24 December, Belgrade | Between 12 December and 6 February, at least three weeks apart | 4 | 9 → 13 |
| 5 July, Moscow | A signed international game within five days, excluding match day | 9 | 8 → 13 |
| 23 September, Moscow | First 28 days after a recorded completion | 8 | 8 → 14 |

Each comparison kept the fixtures and actual participants equal. An ordinary fortnight had no window. The order remains charged if the artist leaves. Zero impact in the failed evening. Tight funds after commitments, a duplicate order during the winter gap, changed dates, version, theme, source and season were tested. Format 275 applies only with the new order. Earlier orders were unchanged after two more seasons.

427 simulation tests and 115 selected persistence tests passed, including eight dedicated checks. Recreate with TERRACE_QA_PRIORITIES_OUT and the SeasonSheet filter. Run phase8_season_sheet.gd with --capacity and one of --Opening, --DoubleRound, --Break, --International, --Review on each corresponding input. Ten final Godot runs in studio1090 passed in RU at 1280×720 and EN at 1920×1080 with a save before resolution, reload, seven days, another reload and a source link. The route now handles a null second match and checks the selected fixture on away pages. Manual inspection also caught a doubled plus in the quote, corrected before the final run. The previously restored 731f5ac3 baseline passed 427 + 2,448 tests independently.
