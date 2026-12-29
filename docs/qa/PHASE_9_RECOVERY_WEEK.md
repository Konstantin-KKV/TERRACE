# D01 · Recovery on a different day

A supporter can set aside two hours in My week for a date one to six days ahead. One active reservation, no standing order. Cancel before the day. Current availability is rechecked before accepting. A paid journey can occupy the same date only if the hours fit. Job changes and lease proposals see the commitment. Actual recovery happens on the day, after the morning routine, before admission. The ordinary rest rule remains capped at 100. A displaced reservation consumes no time and awards nothing. A completed one is a single private activity consuming two hours. The weekly shift forecast accounts for the booking. Cancellation restores the exposure to fatigue.

v310 is required on the first reservation. Each private receipt binds the date, owner, ordinal and result. The ordinary journal links back to the date booked and shows condition before and after. Pending and cancelled records never grant recovery. A resulting rest cannot be reused as a manual repeat. Other supporters do not see the receipt. Older careers need no conversion on read.

## Same player, three policies

Follow-up to [Regional budgets](PHASE_9_REGIONAL_BUDGET.md). From each of the same starting points, full shifts and the same reserve threshold, one decision visit every Wednesday. Work tries to cook before resting. Work-first tries immediate rest below 70 before cooking. Work-rest keeps cooking first, but books Thursday when that Wednesday leaves less than two hours. One match opportunity per week as before. No change to wages, baseline fatigue, costs, rest yield or entitlement to attendance.

| Five years | Personal tickets used, Work / First / Planned | Thursdays completed | Cash First / Planned | Health First / Planned |
|---|---:|---:|---:|---:|
| Serbia 101 | 40 / 106 / 106 | 90 | 3185.79 / 3998.79 | 67 / 75 |
| Germany 201 | 46 / 150 / 150 | 101 | 1476.36 / 2442.36 | 70 / 74 |
| Belarus 301 | 35 / 61 / 61 | 71 | 3718.48 / 4515.48 | 78 / 76 |
| Brazil 1501 | 46 / 140 / 144 | 84 | 351.35 / 688.31 | 53 / 65 |
| Brazil 1521 | 58 / 92 / 92 | 68 | 3650.28 / 4254.28 | 59 / 71 |

[All endpoints](PHASE_9_RECOVERY_WEEK.csv) include both years 1 and 5. All ten Work saves are byte-identical to their pre-feature controls. Under both alternatives there were zero Wednesdays starting below 40. Reordering the same-day actions alone explained most of the attendance gain. Scheduling protected the other commitment too. All five planned paths cooked on 128 weeks against 42–64 in the First paths. Activity hours in the file count immediate commands. Add two hours per recovered booking for the full cost. For example in Germany this is 750 hours versus 504 with immediate rest first. All five paths still ended with zero family support. This sample isolates one scheduling effect at one seed. It cannot establish an ideal job, calendar, strategy or level of challenge.

## Checks and limitations

Run Terrace.SimulationHarness --regional-budget 5 SLOT 99 ROUTE fresh-root/SLOT-99-ROUTE for work, work-first and work-rest. Run tools/qa/phase9_regional_budget.py fresh-root new.csv --against original-root. Local p9/economy162 covers 30 restored checkpoints. The verifier traces 414 delivered bookings across the five endpoints back to the reserved hour blocks, private records, dates and unpaid activities. No early recovery, duplicate or unaccounted transactions found. Test suite for tools 55 passed.

Build clean, 436 simulation tests, 599 related persistence tests and a final six-case PlannedRest filter including a new end-to-end admission case. Earlier complete restore at e5551e53 is [recorded separately](../production/PHASE_9_RECOVERY_POINTS.md).

Use the busy slot from the PlannedRest tests via TERRACE_QA_PRIORITIES_OUT and phase9_planned_rest.gd with --keyboard --large-ui or --cancel. In studio161 the probe compared the entire world ledger across a day in which two unrelated transactions occurred. Corrected to inspect the actual personal account. In studio163 the gate check used a type-sensitive integer array for a JSON number. The same saved result was 0.0 with one stamp. Corrected to numeric equality. RU 1280×720 and EN 1920×1080 passed in studio162 for release and delivery and studio164 for entry. Nikita had one free hour after housework. Releasing Thursday kept him at 8 and the 22 ticket unavailable. Taking it restored 8 → 26, recorded the two hours in his diary, opened Friday's ticket, charged once, admitted once, then left 21 after the match. The real home fixture and stamp survived reload. The displaced state is defensive and has no reproduced native route yet.
