# D01 · E20 · F10 · A night on either side of the match

The [regional week study](PHASE_9_REGIONAL_WEEKS.md) found a misleading 95-hour day ticket. This block keeps the original fictional timetable, distance and fares. It adds a separate purchase for an adult travelling between grounds in one circuit country when an ordinary day would need more than ten hours. No itinerary is invented for the 4,100 km case. Cross-border permits, through fares, local shuttles, group seats and second-club travel keep their own terms.

| Seed 99, nonleader | Match in 2026 | Mode | km one way | Out, match, return hours | Travel | Two nights | One debit |
|---|---|---|---:|---|---:|---:|---:|
| Germany 201 | 19 Sep | Rail | 490 | 4 / 3 / 4 | 73.55 | 12.48 | 86.03 |
| Brazil 1501 | 23 Aug | Bus | 520 | 6 / 3 / 6 | 41.81 | 9.30 | 51.11 |
| Brazil 1501 | 9 Aug | Express | 940 | 4 / 3 / 4 | 130.73 | 9.30 | 140.03 |

The desk reserves the actual day before the match and the day after it. Travel time survives in full. Three hours are the match minimum. Time that does not fit the two end days has to fit on matchday. Route windows, individual hours, access, health, guest places, work and family plans all matter. The current quote expires on a date change or a material change to the terms. The review stop opens terms, never a payment. Refusing group travel on 15 September still leaves the room decision on 16 September. Skipping again leaves an ordinary 112.97 express. The household forecast remains an estimate.

One personal transaction funds one guest order and a private itemised record. The group pays nothing. The pass is stamped at the fixture only. Voluntary returns follow the personal ticket policy measured against departure, including both nights. The German example credits 68.82 early or 34.41 late, truncated to cents. All three dates are released. No return at departure. A disallowed full shift in Brazil would leave two hours missing on Monday 24 August. Release the trip or wait until the traveller is home.

Save v309 is required with the first overnight order, even after refund. Restore replays the historical route, fare, experience, room terms, schedule, booking and provenance. Tests cover stripped and altered evidence, a downgraded schema, a stale offer, repeated payment, conflicts with Sunday plans in both directions, dated entry, cancellation and reload. The original slot stays on its compatible format until purchase.

## Proof

- In stayred155 a new full-time job was allowed despite the return shortfall. In studio154 the large price still showed the base fare beside the full debit. Both fixed and covered.
- Clean build, 436 simulation tests, 483 filtered persistence tests including the overnight filter (14 matches), 51 Phase 9 tool tests. Later household red tests are outside this commit.
- Local p9/studio155, 18/18 native runs, 46 captures. Run tools/qa/phase9_overnight.gd from fixture slots written via TERRACE_QA_PRIORITIES_OUT and loaded as TERRACE_QA_CAREER_SLOT. RU 1280×720 and EN 1920×1080 with standard and enlarged UI. Use night-201-AwayRail for the trip and --refund, deadline for --deadline with and without --skip, family for --family, night-1501-AwayBus for --bus and --bus --work, night-1501-AwayExpress for --express, RegionalWeeks road-1521 for --bus --far. Prices compared against debits, paid hours against all three dates, restarts against the persisted state. Inspect deadline-ru/01-stop.png and shift-ru/03-work.png.
- Scoped internal scenarios. No claim for real-world timetables, full regional coverage, independent usability, all altered fixtures or long-run economic balance. Pre-existing issues in [the crew desk](PHASE_9_CREW.md) and [the regional study](PHASE_9_REGIONAL_WEEKS.md) remain tracked separately.
