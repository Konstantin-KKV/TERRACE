# B02 · The date stub and the group's next decision

The original 125% layout clipped the agenda at 1280×720. The real uppercase face needed 72 logical units for Решения with 59 available, and 66 for Pending with 51 available. The same issue persisted while resizing between 16:9 windows, which keep nearly identical logical widths. Reproduction in private fit41. A complete label in accessibility metadata did not make the caption readable.

The marked date now discloses the live group's full date, fixture, location, competition, booking or order and agenda. The match date still goes directly to the week and the opponent to matchday. The new disclosure uses the personal summary's space and Escape behavior. Changing actor or refreshing the campaign clears the other report. Reduced labels use actual type metrics, retaining full text for details and assistive access. The date offered for booking now comes only from currently eligible options. A temporarily blocked window and a permanently closed one are separate states.

## Native checks

Use phase9_group_clock.gd with --direct --casual --access-profile. Toggle --large-ui and --keyboard. Use a fresh isolated start and the local library. Each process resizes through 1280×720, 1366×768, 1920×1080, 2560×1440 and back to the starting size, measuring all visible fixture labels after layout. Both calendar and match links must still respond. No browsing change is allowed in the serialized campaign.

- In fit42 RU pointer and EN keyboard at 125%, agenda captions now require 40 of 57 and 44 of 49 units. The dates and opponent still fit. In fit42b both input methods were reversed for group runs at 100%. All four passed, including returning focus with Escape, booking once for 80, verifying the receipt replaced the deadline and switching back to personal mode without a group summary or personal trip.
- A clean solution build and 20 focused booking, decision, household, sponsorship and crossing tests passed. The journal's backend and command routing remain separate from the header.
- Longer opponents, multiple unavailable options, empty schedules, year boundaries and external visual review still need separate acceptance. The initial RU and EN scenarios do not prove all group rosters or countries.
