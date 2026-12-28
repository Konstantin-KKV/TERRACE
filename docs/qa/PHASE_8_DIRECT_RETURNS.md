# V398 · What the applicant saw

P8-044, P8-120 · 87b1e2da. [Paired 50-year observations](PHASE_8_DIRECT_RETURNS.csv). Run tools/qa/phase8_open_stand.py with the V396 synthetic fixture folder, the current folder and a fresh CSV path. Both sets use OpenStand with the same commands and seeds. Deferrals are answers shared by a pair, so count them once per seed. First plan counts ordering by booking ID, not event time. Longest gap counts complete opening seasons without autonomous admission from 2027 through 2075.

Seed 17 had 111 shared home games with order 53 to 58. North had 29 solo dates to Railway's one. All eleven contested choices went to North by recent sponsor attendance, despite five later personal encounters at Railway. General match presence can occur without the applicant.

For equal nonnegative trust and two verified introductions on each side, a unique latest personal return within 365 days takes priority over general attendance. The actual host must be the proposed sponsor. Older or simultaneous returns fall through to ordinary rules. No protected calendar, block or promise was waived. Only a group’s own links appear. The specific new receipt activates format 253, without relabeling historical answers. Loading checks the host, arrival, dates, booked home debits, audience, applicant and signed nomination. A naming collision with version 161 was corrected before the build passed.

| Seed | Admissions before N/R | After N/R | Direct choices | Longest Railway gap before/after |
|---|---|---|---:|---|
| 17 | 38 / 13 | 33 / 17 | 3 | 8 / 6 |
| 99 | 32 / 19 | 28 / 23 | 1 | 5 / 8 |
| 2026 | 33 / 15 | 34 / 16 | 1 | 6 / 6 |

The gap narrowed twice and was unchanged once. A longer Railway drought in seed 99 is a remaining quality issue. No balancing by organization ID. No general conclusion on strategy dominance.

Kirill Nazarov deferred on 9 July 2037 in the earlier seed 99 campaign. This time he chose Railway after seeing Pavel again on 10 July 2036. His second North meeting was 21 August 2035. The ordinary admission took place the following day. Tested the 365/366-day boundary, simultaneous and missing dates, reversed input, reload at nomination, corrupted dates, host, audience and version. The other group cannot open the determining visit.

Build passed with no warnings. Simulation passed 427. Focused persistence passed 22, and the runner's 20 setup tests overlap. All 26 exported inputs matched across two preparations. Runner tests passed 23. Four direct native passes and 14 native regression passes covered RU 1280×720 and EN 1920×1080 with five 2076 observers plus both 2037 councils. Checked all 77 manifest entries. The V397 runner now has 22 membership scenarios. Run the seven changed cases with `python3 -B tools/qa/phase8_native.py --only hostfirst hostreturn hostother hostwait hoststand recentrail recentnorth`.
