# V492 · Sixteen openings under the same spending rule

**P8-580 · 67762918**. Compare two independent samples. A deterministic test takes the first listed group at seed 99 in every pack. The native run uses the named local protagonists and groups already covered by the individual routes. Their accounts and fees are separate. All figures below are simulated. No claim of historical accuracy.

## Same decision

On the opening day find the first away match. Compare all legal fares, order by cost then by option ID, confirm the cheapest, reload before the journey, advance and reload after it. Match the exact transaction, club, date and price. Balance is recorded at booking, turnout is actual. The rules column reproduces the shipped top roster / split / down / up / top date count fields. Distance is one way in game km. Days are the booking lead.

| Pack | Native route | Rules | Match | km/days | Legal | Mode | Before | Paid | Balance | Present |
| --- | --- | --- | --- | --- | ---: | --- | ---: | ---: | ---: | ---: |
| rhine | fleetroom | 18/0/2/2/34 | 2026-09-05 | 360/3 | 1 | away-rail | 375 | 211.9 | 163.1 | 3 |
| danube | tramproof | 14/6/4/2/33 | 2026-07-25 | 60/1 | 2 | away-rail | 460 | 65.99 | 394.01 | 3 |
| firth | bags | 12/6/1/1/38 | 2026-08-08 | 25/1 | 2 | away-rail | 390 | 64.38 | 325.62 | 3 |
| lough | leaves | 12/6/1/1/38 | 2026-08-15 | 35/1 | 2 | away-rail | 355 | 62.68 | 292.32 | 3 |
| berezina | indexstate | 8/0/1/1/14 | 2026-07-18 | 270/3 | 0 | held | 410 | 0 | 410 | 0 |
| neretva | twovoices | 10/0/2/2/36 | 2026-08-15 | 235/2 | 2 | away-rail | 355 | 132.2 | 222.8 | 3 |
| ibai | ballcard | 12/0/2/2/22 | 2026-09-13 | 525/3 | 1 | away-rail | 360 | 297.36 | 62.64 | 3 |
| drini | fieldproof | 10/0/2/2/36 | 2026-08-22 | 30/1 | 2 | away-rail | 380 | 53.57 | 326.43 | 3 |
| lana | postproof | 10/6/1/1/37 | 2026-08-29 | 85/1 | 2 | away-rail | 410 | 87.16 | 322.84 | 3 |
| mesaoria | timekeeper | 14/6/3/3/36 | 2026-09-05 | 20/1 | 2 | shared-bus | 465 | 41.18 | 423.82 | 4 |
| turna | songbook | 18/0/3/3/34 | 2026-08-23 | 1055/3 | 1 | shared-bus | 570 | 359.31 | 210.69 | 4 |
| vatra | kitloan | 16/0/2/2/30 | 2026-08-08 | 925/3 | 1 | away-rail | 480 | 338.13 | 141.87 | 3 |
| filigrana | twojars | 20/0/3/3/38 | 2026-08-30 | 640/3 | 1 | away-rail | 615 | 326.35 | 288.65 | 3 |
| carmel | passing | 14/6/2/2/36 | 2026-08-29 | 10/1 | 2 | shared-bus | 655 | 36.52 | 618.48 | 4 |
| varzea | twoplaces | 20/0/4/4/19 | 2026-07-26 | 1775/3 | 1 | shared-bus | 1080 | 551.07 | 528.93 | 4 |
| zellij | bookstrip | 16/0/2/2/30 | 2026-09-06 | 110/2 | 2 | shared-bus | 1060 | 54.61 | 1005.39 | 4 |

Initially the test read the original organization record after a payment, then assumed every group had a mandate. It now reads the updated account and tests an explicit refusal. The Berezina council barred **every** group fare even with 410 available against a 137.81 rail quote. The failed order added no transaction, booked no places and stayed absent after the match. Private travel is separate. Even where league sizes coincide the opportunities differ. The Firth and Lough starts play their first away game one week apart. The Turna party can only take the scheduled bus, while the Rhine group takes rail. The 15 successful bookings varied from 36.52 to 551.07. Distances and opening rosters affect the result.

## Different decisions

- Fleetroom requires local and visiting desks, the hall entry cost 48 with 23 local and five attending. In Slutsk an initially refused edition can instead secure a payment of 12. Belgrade requires two originals and two readers for a personal debit of 2.
- Firth and Lough charge 3 and 6 for separate city editions. In Neretva a visit, shift and copy are all recorded. Ibai retains parallel transcripts. The Drini reading together costs 5 while the Lana proof costs 2. Turna and Zellij share the 5-unit option, under different calendars and travel costs.
- Mesaoria joins a rotating table to a two-person cup performance. Vatra takes a 3-unit personal contribution plus 125 in group activity. Two boot loans reach the tournament and remain on the museum label after reload. Filigrana records four parcels, a letter and a drive. Carmel links the two-hour drill to 65 from the group and third place. Várzea preserves both authors of the 4-unit issue.

## Reproduce

Run the persistence filter CircuitFare, Berezina, Turna_ and StandTerms (31 passed). Run `python3 -B tools/qa/phase8_regions.py` for the native command, then pass the resulting directory as the sole argument. The checker reads the pack at the run's source revision, validates the matrix, native result markers, capture stages, log digests and PNG chunks. It writes regions.csv and regions.sha256 and checks both on a second invocation. Missing, duplicated, exchanged and damaged evidence have negative controls. The 24 native runner tests plus two region checker tests passed.

Local run native/run-75vjjxba at 2280e096 passed 32 of 32 native RU 1280×720 and EN 1920×1080 routes, 450 images, 485 checksums. Two verifier passes and a separate checksum pass. Spot-checked the RU boot-loan archive. The image integrity check cannot judge appearance. These routes exercise the specialised starts. They do not establish completeness of other countries or commercial clearance.
