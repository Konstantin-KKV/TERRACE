# North Bank · reopening the reading room

P8-742, with partial coverage of P8-344–345. This is a community facility at the original stadium of the fictional Red Stars. A [community seat](PHASE_8_CLUB_TRUST.md) grants the founding group a right to apply. A club's routine licence, an individual subscription alone and an unsuccessful ballot do not convey that right.

## Decisions and evidence

- From **Club rules → North Bank · reading room**, file at least 30 days before the pilot's 1 July season boundary. The survey costs 8. The group places another 42 in a restricted works account. A late application must wait for the next window. Taking no action leaves the prior game and format unchanged.
- Complete an ordinary story evening booked after the filing. A member of the founding roll must attend. The action on the project uses the existing event calendar, costs 35 and competes with club fixtures and other bookings. An eligible ordinary event organised through the community desk also counts. The commission checks only paid member dues received after the filing date and before 1 July. It does not award extra cash for meeting the 40 threshold.
- On 1 July an active group with a witnessed evening and enough dues gets the room. The cooperative pays the 42 to the contractor. Otherwise the payer recovers 42, even if a meeting was paid for. No survey refund is due. There is only one decision. A missing witness and insufficient dues give distinct reasons.
- The six-place room allows two local story evenings per season at 18 each. The booking consumes the existing community calendar slot, with a genuine receipt, actual participants, the usual staffing requirement, memories, programme and tradition rules. Scheduling an ordinary evening elsewhere still costs 35. A pre-existing headquarters lease cannot silently move an agreed room booking. Football moving away from North Bank does not move this community address.

## Reproduction

Run `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~ReadingRoom`. The nine tests include five matched five-season trials, both dispositions, old events, late filing and insufficient dues. Save format 86 retains the mandate, payments and specific community events. A changed season, missing mandate, modified settlement or detached booking must fail validation. The late control applied on 28 May, had a qualifying witness but only 20 eligible dues and recovered 42 exactly once through the next season boundary.

Run `python3 -B tools/qa/phase8_native.py --only roomstudy roombare` in the prepared Godot environment. Both languages start from the career chooser, obtain the seat, file on 11 July 2026, advance 50 weeks and reload on 26 June 2027. Advance one week and inspect the decision dated 1 July. With the evening, pay 18 and require at least two participants and a distinct programme. Without the evening, check the refund and absence of the room booking action. Trace the ruling through the archive, reload and verify the booking count.

## Balance

The paired controls use seeds 0, 7, 23, 99 and 2026, each with a fresh mandate, the same opening evening and identical subsequent dates. For each season from 2027–28 to 2030–31, place two bookings and reopen both campaigns from compressed saves. Finish on 1 July 2031.

| Additional evenings | Ordinary hire | Renovate and use | Saving from renovation |
| ---: | ---: | ---: | ---: |
| 0 | 0 | 50 | −50 |
| 2 | 70 | 86 | −16 |
| 3 | 105 | 104 | 1 |
| 4 | 140 | 122 | 18 |
| 8 | 280 | 194 | 86 |

Both arms also paid the same 35 for the evidence evening, excluded above. If it is an extra booking solely for the project, subtract 35 from each saving. Five uses then break even. Neither approval nor savings are guaranteed.

Each of the five paired runs ended with 1,160 versus 1,074 in the group account, 220 eligible dues in the first year, 16 versus 16 visits across the eight bookings, and identical private balances within each pair. The fixed two-person pilot isolates price effects. It shows no difference in attendance across seeds. Retest larger groups, alternative calendar choices and founder departures before generalizing the result. The ordinary room remains important for more than six participants or more than two meetings per season.
