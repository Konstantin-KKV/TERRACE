# V297 · Work and an invitation

The V287 sign-up is still based on two actual visits, compatible acquaintances, interests, local residence and the duty calendar. The V296 introduction still conveys uncertainty. Residents now also use their own road experience. A notice cannot pay a wage or establish a friendship.

At roll call, someone still free weighs a six-week allowance (10, or 12 with finance experience, scaled by household income) against personal incidentals (6 per actual away visit at the local transport rate, 5 with logistics experience). Excess spending triggers an extra shift. The shift contributes 6 times the income rate through day 42. A resident packs more economically for up to 731 days after that experience. This bounded allowance models incidentals only. Neither player money nor the crew's prepaid fare is used. It is not a full household payroll. No national or demographic preference enters this choice.

The board reports a change of plans. It does not expose a worker's budget. A shift excludes participation and blocks competing calls, mentoring and the other local bookings on that date. The first build emitted format 211 with work evidence. V298 restores normal format selection and reads those interim saves. Receipt order, actual away stamps, the earlier shift when applicable, private scope, the invitation, date and result are linked. The original prices are preserved. Old roll calls without shifts retain their old identities.

## Evidence

- Build 661, clean compile. 19 focused checks in shift661solo. Lost or edited shift, wrong trip, public evidence, interim format, duplicate booking, reserve expiry and day 731/732 boundaries are covered. An initial test fixture altered historical pay after the fact. The existing payroll check correctly rejected it. Paired controls now vary incidentals while keeping wages unchanged.
- studio661, native Russian 1280×720 and English 1920×1080, two isolated fixtures each. At transport 1.65 all three attended. At 1.75 two worked, one arrived and no follow-up was offered. The original inputs were saved before settlement and reloaded after it. Use phase8_resident_shift.gd with reserve-165 and reserve-175 (--tight). Generate both with TERRACE_QA_SHIFT_OUT and the Resident_shifts test.
- Run the passive career horizon and tools/qa/check_city_outings.py for each seed. Both campaigns checked years 1, 5, 10, 25 and 50. The tool now also checks dated journeys, prior work, private scope, nonattendance and prefix retention. No forced absences in these runs.

| Seed | Baseline held / lapsed | Now held / lapsed | Workers / shifts | Unique line-ups before → now | Consecutive topic repeats before → now |
| --- | --- | --- | --- | --- | --- |
| 2026 | 84 / 0 | 74 / 9 | 7 / 27 | 31 → 24 | 13 → 2 |
| 99 | 84 / 0 | 76 / 7 | 7 / 25 | 32 → 28 | 12 → 1 |

The first trial repeated subjects 22 and 17 times. The final choice uses actual recent events in the town, even when the people change. Cancellations still cluster around similar seasons, fewer line-ups meet and there are 83 notices in each new trajectory. Two runs do not establish player engagement.

Separate restore of 7967adf passed 424 simulation and 1,904 persistence tests, Git verification and file checksums. That restore predates introductions and resident shifts.
