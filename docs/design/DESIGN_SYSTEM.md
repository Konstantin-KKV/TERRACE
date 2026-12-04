# Directive 3 design system

The installed Godot client uses `TerracePresentation` for the campaign frame. Graphite is the navigation and toolbar surface. The command frame uses warm text and an amber focus border. Light stock is reserved for records, agendas and financial calculations. The active navigation entry has a left rule in addition to its selected styling. Each of the sixteen pilot clubs has an authored accent. Modded or unlisted clubs use neutral ink. The measured contrast of the authored accents against the graphite base is at least 6.17 to 1.

The Directive 3 tokens name IBM Plex Sans for reading and controls and Roboto Condensed for display. Godot loads both, with PT Serif for editorial titles and printed details. All font licenses ship with the project. The review route checks the fonts for Cyrillic including Ё and Й, digits, and the minus sign.

## Campaign tasks

- Headquarters keeps the live stand or travel plan together with the recorded meeting place. The leadership shortcut opens the selected group's real roster profile. The Assembly shortcut opens the active dispute or pending decision.
- Council links the funding decision to the exact archive entry, personal positions, and the next eligible home fixture.
- Matchday carries a dated ticket and a separate stand plan. The workshop opens from that ticket and returns to bookings for the same fixture.
- The stand editor keeps draft-only edit history. A saved revision retains its own layers and can be selected in the fixture planner.
- Matchday results name actual attendance and distinguish it from the minimum required. Display quality uses the selected interface language.

## Native headquarters comparison

Launch with Godot user arguments `--hq-room=people` or `--hq-room=space` to compare with the default editorial room. All three group rooms run the same simulation commands. At 1280×720 the editorial room places the deadline, both options, required people, prices and next trip in the first viewport. The people variant gives names and availability priority. The spatial variant gives the photograph, tenancy and room equipment priority and has its own three-column cash statement. Concept 06 remains the default because the shortfall on the stand and the next financial commitment can be read together.

## Review evidence

Run `python3 tools/qa/review_design.py <outside-directory> --godot <executable>` for screenshots of both languages at 1280×720, 1920×1080 and 2560×1440. Each comparison starts on 1 July 2026 with seed 2026. The runner compares date, observer, group balances and fixture count. Additional interactive routes at 1920×1080 exercise saved issues, the passport, the museum banner and the archived travel withdrawal. The full campaign regression command is `bash tools/qa/verify_live_campaign.sh` with `GODOT_BIN` set to the Mono engine.

The external kit selection contains 29 sources from nine libraries. In a debug session with the selection staged, the two example stadium geometries and two fictional club badges are available in Godot. Rooms and pilot portraits in the game are new fictional art. Print, museum, ticket and passport compositions draw their content from the campaign. Tifo layers and map points remain interactive controls. The kit contact sheet supports local audition of the three sound references. Distribution review is recorded in [the asset register](../assets/LEGAL_REVIEW_STATUS.md).
