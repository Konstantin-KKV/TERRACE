# V470 · The next division

P8-069 · 02dd2283

A reference to a league as an incoming division cannot settle its own next movement. Use the first two (finished) season IDs of a single dated filing. Check the two subsequent rosters, promoted and relegated clubs, and the pilot completion links. Preserve the final round, filing date and actual next opener as distinct facts. The previous report used any occurrence of a season ID. Unconfirmed movement, an ambiguous record, an early date or a missing club list now yields no transition link.

On 18 September 2026 Red Stars went to Foundry Division and Drawbridge Mariners went up. The former still hold their old position and 2026 score in December 2031. A direct jump to 10 July 2027 puts the former against Lamplighters Town with a relegation response. The promoted side sees the opposite effect. Neither route offers a played opener. The 22 May 2027 Liga mostova record still led to Mala liga 2027/28 in July 2029.

## Verification

- Clean build, 433 simulation and 25 targeted storage tests. A shared place preserved both lists. A test initially assumed exactly one organization per club. It now checks every group and keeps the selected one.
- Danube, Vatra, Turna and Varzea calendars reloaded in July 2029. Each move and every team's next league fixture were checked against both registered rosters. A change of division leaves the existing dated football association intact in these scenarios. No invented federation change or new save fields.
- Native phase8_filed_divisions.gd, studio1229, eight passes at RU 1280×720 and EN 1920×1080. The draft script had a multiline lambda parse error, corrected before acceptance. Checked both live moves through matchday to the original decision, the five-year archive and the regional return. No simulation edits to force outcomes during native checks.
