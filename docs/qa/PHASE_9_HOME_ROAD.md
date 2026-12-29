# Phase 9 · A Sunday in two places

The [planner](PHASE_9_PLANNER.md) already held time for prepaid family visits and the sports calendar recognized a group journey. Two new red tests in red126 reproduced a location conflict. A supporter could pay for four Sundays after reserving the return trip on 16 August 2026 or fit a local family activity into spare hours aboard the coach.

Local family time, workshop volunteering, housework and in-person conversations now check the same transit dates as the city. Rest remains possible. Sunday booking identifies the conflicting travel date before charging anything. In the reverse order a reserved Sunday blocks the overlapping travel leg. If a trip falls through the released return day follows the existing travel outcome. No new fields, synthetic history or retrospective changes to old bookings.

## Verification

- Use the existing regional ShiftStart test world with a 15 August fixture and a real multi-day route. The synthetic organizer is a test fixture. It carries no claim of regional characterization. Run the HomeRoad tests with TERRACE_QA_PRIORITIES_OUT pointing to an empty absolute directory. Both previously failing scenarios passed, along with checks of the reverse order, date release, duplicate family payment and next available activity. Step 127 passed 85 targeted persistence and 436 simulation tests.
- Run phase9_home_road.gd with TERRACE_QA_CAREER_SLOT as home-road.json, home-first.json --home, and road.json --road --keyboard --large-ui. Six native runs passed in studio127 at RU 1280×720 and EN 1920×1080. The travel leg used 125% scale. Reopened the unpaid and prepaid cases with identical data. On 14 August rest remained available, all three local actions explained the restriction, and a paid family visit worked again on the 17th after actual travel. No earlier purchase was changed on inspection.
- Keep the comparison separate from real pilot family spending and from full manual acceptance. The rule covers multi-day transit as represented by the calendar. No new assumptions about proximity on ordinary same-day match travel were made.
