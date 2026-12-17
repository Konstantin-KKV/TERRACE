# Phase 8 · midweek shifts and away travel

P8-087, P8-103, P8-104 and P8-106. The [city travel controls](../research/PHASE_8_CITY_TRAVEL.md) create one hypothetical fixture per city pair. Wednesday is 21 days ahead, inside the 28-day sign-up window and well before any booking deadline. There are no earlier matches or other commitments. The carer starts full-time with four free weekday hours. The match takes three. Even short journeys can exceed the remaining hour. The Saturday care commitment has no effect on a Wednesday.

## One voluntary agreement

A full-time adult can request one transfer per pay week when an otherwise available domestic group trip or personal ticket fails on matchday hours alone. A fictional agreement moves one to three hours of work to the last weekday before departure, within the same Monday–Friday period. The cap matches the existing three-hour difference between full and part-time weekday availability. The earlier date must still be ahead. A staged trip leaving Tuesday puts the extra work on Monday. A Wednesday return ticket with no outbound stage puts it on Tuesday. Ordinary sign-up remains blocked until its own terms are met.

The earlier date must have room alongside existing tasks. Both travel legs must fit. An overlapping linked itinerary, inadequate health, admission restrictions, a missed group deadline or insufficient personal savings for a paid ticket still rule out the relevant choice. Travel duration, household time, training, payroll and fares retain their original rules.

Changing jobs before working the longer shift voids the agreement. Returning to the earlier hours under another contract cannot restore it. From the longer workday through matchday the accepted schedule holds, including after a refund or failed group booking. A private refund still releases its seat and returns only the amount due. The work moved between dates stays balanced.

The group option signs up for a possible place. The budget warning uses the same current fare and operating reserves as the autonomous planner. The planner makes its own decision at the deadline. The private ticket uses the player's savings and one admission immediately. Attendance and passport credit follow the settled visit. Format 70 is used only when a shift is actually moved. Validation checks the original job, private receipt, pay week, route, time, personal fare, earlier experience and overlapping commitments.

## Control results

The unchanged CityStudy output matched baseline `6e7405f` byte for byte over all 11,088 controls. The [additional availability grid](PHASE_8_AWAY_SHIFTS_GRID.csv) counts voluntary options separately.

| Synthetic Wednesday, carer | Pairs | Ordinary | Move 1 h | Move 2 h | Move 3 h | Still short |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Germany | 1,122 | 4 | 20 | 40 | 640 | 418 |
| Serbia | 110 | 0 | 2 | 20 | 88 | 0 |

The other openings and both weekend days gained no extra options. The initial domestic calendars are materially different. Seed 94 has 27 Wednesdays among 612 German club fixtures. Serbia's 194 fixtures all fall on weekends. These are the game's generated calendars.

## Booking and attendance

The [135 matched runs](PHASE_8_AWAY_SHIFTS.csv) use the first registered visiting group and first current adult member by ID in every Wednesday fixture. Each independent start follows the carer opening, attempts rest weekly and reaches seven days before the match. The same saved start then branches five ways. No money, roster or fixture edits were made. Previous club fixtures fell three days earlier in nine cases and four days earlier in 18. Two routes required one day's booking notice, eight required two and 17 required three. All sign-ups were considered before the autonomous booking deadline.

| Strategy | Signed or paid | No transport | Attended | Next Monday's wage |
| --- | ---: | ---: | ---: | ---: |
| Group, ordinary full-time schedule | 1 | 0 | 1 | 58.24 |
| Group, allow a transfer | 17 | 16 | 1 | 58.24 |
| Group, change to part-time | 26 | 25 | 1 | 33.60 |
| Cheapest feasible private ticket | 2 | 0 | 2 | 58.24 |
| Cheapest feasible private ticket allowing a transfer | 18 | 0 | 18 | 58.24 |

The group still funded one trip. All 16 additional sign-ups had a current shortfall warning. In 15 of these the group's gross cash the day before its booking deadline was below the rail quote. In the remaining case cash exceeded the quote but the group did not book. The warning is a forecast. The group that did travel also had a warning a week ahead, then its cash rose from 67.65 to 119.15 before booking a 53.14 trip. The comparison retains that uncertainty. In the CSV `sign_up` and `short_at_signup` concern the group offer in every branch, and the shortfall is assessed only for an ordinary or shift-eligible sign-up. `decision` and `result` describe the actual approach taken.

Personal purchases with a transfer cost 26.89–105.41 per traveller. Eight used rail and ten express. Nine fixtures still lacked a workable personal ticket. The five strategies share a single seed and weekly rest habit. The comparison isolates each opportunity. It cannot establish repeated affordability or demand across a whole career. Group financing and lean-season travel remain open balance questions.

## Verification

Build `Terrace.sln` and run `dotnet test Terrace.sln --no-build`. All 406 simulation and 613 persistence cases passed with no build warnings. Fifteen new cases cover paid and unfunded journeys, unaffordable or missing offers, earlier tickets, linked trips in both booking orders, contract changes, duplicated requests, refunds, calendar limits, reloading and altered evidence.

Build the existing `tools/qa/Terrace.CityStudy` and the separate `tools/qa/Terrace.ShiftStudy` with `dotnet build -c Release`. Use a fresh output directory for each generated slot.

```sh
dotnet tools/qa/Terrace.CityStudy/bin/Release/net8.0/Terrace.CityStudy.dll --grid src/Terrace.Application/Content/regional-{rhine,danube}.json
study=tools/qa/Terrace.ShiftStudy/bin/Release/net8.0/Terrace.ShiftStudy.dll
dotnet "$study" --grid
dotnet "$study" --season
dotnet "$study" --compare "$OUT/comparison"
dotnet "$study" --slot "$OUT/opening"
```

Godot 4.7.2 Mono ran `tools/qa/phase8_away_shift_route.gd` with a separate `TERRACE_CAPTURE_DIR` per run and the absolute source file in `TERRACE_QA_CAREER_SLOT`. Each route cloned its source, interacted with the native controls, saved, reloaded and checked the original digest.

- The `--league` slot is `comparison/8d000000-0001-0002-07ea-000000000089.json.gz`. RU 1280×720 with `--personal` paid 43.90 on 6 January, moved three work hours to 12 January and earned one stamp on 13 January 2027. EN 1920×1080 with `--keyboard` chose group sign-up, moved work to 11 January and recorded no transport or stamp. Captures in `Local-TERRACE/ruLeague2` and `Local-TERRACE/enLeague2`.
- The synthetic `opening/shift.json.gz` slot uses a 22 July 2026 trip from München to Augsburg. RU 1280×720 checked a two-hour longer shift, a locked job change and one group debit and stamp. EN 1920×1080 with `--keyboard --new-job` changed contracts and returned to full-time hours, then confirmed a missed trip with no debit or stamp. Captures in `Local-TERRACE/ruFlex3` and `Local-TERRACE/enFlex3`.

# Civilian posts and prior commitments

Aida, 1 July 2026. A dated four-week job begins the following Monday. On 8 July the same three hours of lessons and two hours at the print table leave zero hours on the parcel counter route or four at the library. Only the latter allows another three-hour visit. No advance payment. Monday 13 July shows 38 or 24, compared with the base 30. Check the receipt after reload and normal availability on 5 August after four payments. Actual work days control pay if the employment schedule changes. The prospect of a new post cannot cancel an existing trip.

The original synthetic senior check missed the existing limit on recovery after long separation. Replayed a second year as Mira Tadić in Banja Luka, with and without a family visit. The preview now includes age and household constraints. The local rate yields 36.10 for the parcel job. Also corrected a translated label that implied Monday's availability applied to all weekdays.

Full solution passed 419 + 1,118 with zero skips. Six final Godot scenarios per language (parcel, library, shift, newjob, pledge, rail), 40 frames, 16 observer checks. Offline revalidation of the cumulative 300 case/language records and 2,160 frames includes earlier versions. No claim of replaying all on this revision.
