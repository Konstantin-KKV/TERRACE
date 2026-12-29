# A volunteer has only one week

The old paid-travel desk remembered recent unconfirmed names, training, shared trips and disputes. It ignored the same organizer's paid community shifts. The diagnostic ran through admissions, a real appointment, a food drive, work, boarding and a restored visit. Nikita's three-hour dispatch duty three days before departure had left all four extra calls and every joint list available.

## Pilot decision

The existing four volunteer hours supply the limit. On each departure, take account of named event roles and programme or financial review hours in the seven days ending that day. One free hour lets an assistant check one pair. Another hour is needed to take a second list. The existing ceiling on extra names is two, or four with logistics training, with outstanding calls taking priority. The eight council places remain. Volunteer assignments take precedence over discretionary coordination. The simulation assesses spare capacity on the day, not general paid employment or a permanent loss of skill. Historical delivery does not become a newly billed shift.

The named worker can still attend. A different free coordinator may take over. Previews and seat resolution share the calculation. The native shift form explains the changed estimate before charging. The council shows committed hours, current contacts, actual ticket limit and vacancies. A new private RotaOnShift minute opts the save into v314 only when work actually prevents the extra list. Reopening checks the appointment, paid journey, named worker, other work and audience. No retroactive changes to old visits or charges.

## Evidence

[Long campaigns](PHASE_9_DELEGATION.csv) · [Paired departure branches](PHASE_9_TRAVEL_SHIFTS.csv) · [Office handover](PHASE_9_CHAIR.md) · [Personal weekly controls](PHASE_9_RECOVERY_WEEK.md).

With seed 99 the broad intake run without an appointee took 2,141 passenger journeys over 50 years. Automatic delegation took 3,159. Appointing for shortfalls took 3,447 but required 69 appointments rather than two. The selective policy recorded zero departures lost to pending calls, compared with 32 under automatic delegation. It still left 1,118 unseated across the season records. A limited intake with an assigned coordinator left only 189, with fewer paid journeys and a smaller group. Departures, roster size and budget differ. These counts do not measure enjoyment. The roll includes candidates and inactive members, the adjacent column excludes both. Left out includes vehicle constraints. Uncovered counts only actual shortages of confirmed paid seats.

All 40 unperturbed compressed saves matched byte for byte before and after the change, including the 1/5/10/25/50-year checkpoints. This does not test a simultaneous named shift. For those cases the harness takes the prior 5/10/25/50-year worlds with three management policies, books one service, then branches over three-hour delivery, a two-hour table shift, delivery seven days before departure and another consenting skilled worker. Two of 24 starting states lacked a full-group quotation. Ten early dates were unavailable, leaving 78 matched cases.

| Assignment | Cases | Passenger journeys before | After |
|---|---:|---:|---:|
| Dispatch three days before travel | 22 | 448 | 332 |
| Staff a table instead | 22 | 448 | 428 |
| Dispatch seven days earlier than departure | 12 | 252 | 252 |
| Ask another skilled volunteer | 22 | 448 | 436 |

32 pairs changed attendance. No pair changed its fare, seats, closing cash or worker attendance. The 22 affected deliveries ended with a private notice. In a nine-person group the ordinary committee still covers everyone. With 17 members on 24 July 2036 a three-hour shift for Nikita limits the list to 14. Choosing the table or transferring coordination to Irina restores all 17 at the same charter price. Another volunteer can also be a helper, so changing the worker does not always avoid a loss.

Build clean. 453 simulation and 290 selected persistence tests passed including four rolling-week checks and the false late minute. Six studio256b native cases at 125 percent (RU 720p and EN 1080p) used phase9_rota.gd with --capacity, with and without --table or --relief. Each reads a pre-assignment copy, pays for supplies, saves, reloads and compares the office forecast. The handover verifies no further expense. Source slots remain intact.

## Reproduction

Use the simulation harness in the 283f6c4a restore for --group-horizon with seeds 99 and 2026 in SEED-POLICY folders. Keep expansion, controlled, targeted under groups253 and decentralized under groups253b. Repeat all four with the new engine under groups256. Run tools/qa/phase9_rota.py groups253 groups256 NEW.csv --delegation groups253b. For the shift comparison use the pre-change harness probe and the final one against the same groups253 input, with --travel-week groups253 NEW_DIRECTORY and console output alongside as NEW_DIRECTORY.log. Pre-change probe lacks the optional review save and pending-shift preview assertion. Compare tw253 and tw255 via tools/qa/phase9_rota.py tw253 tw255 NEW.csv. The new review slot is 99-expansion-10-review.json. Raw files remain private in Local-TERRACE/p9. Other volunteer tasks, mixed strategies and human review remain outside this sample.
