# Phase 7.2 events and social history

**16 of 76 surviving groups received no invitation in years 46–50.** 28 had no invitation apart from possible service milestones. 2 dissolved endpoints are excluded. The comparison uses one verified 50-year save per trajectory in the [balance grid](PHASE_72_BALANCE.csv). Short starts cannot establish late activity.

## Late activity

For the [Phase 7.1](PHASE_71_BALANCE.md) comparison only, use the same ten policies, seeds 99 and 2026 and dates after 1 July 2071 through 1 July 2076. The prior 5/18 quiet and 13/18 quiet without service invitations compare with 4/18 and 12/18 here. The wider grid changes the policy mix.

| Mode | Live | Quiet | Quiet excl. service | Active seasons | Quiet active | Triggers | Service | Dues | Fixture | Leadership | Returns | Archive |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| group | 58 | 0 | 12 | 290 | 57 | 597 | 56 | 316 | 86 | 102 | 37 | 0 |
| personal | 18 | 16 | 16 | 90 | 81 | 10 | 0 | 0 | 6 | 0 | 4 | 0 |

Elsewhere the last five years cover July 2071 through June 2076. A quiet active season has no selected-group trigger but contains a visit, publication, exhibition, community project or deployment. Across 16 quiet surviving runs the group still recorded 286 person-visits and 262 publication, exhibition or project records. Their peers recorded 20672 person-visits. The 16 quiet personal runs logged 284 duties and 290 commitments. These counts can overlap. They describe activity, without estimating how many decisions were interesting or freely chosen.

## Why gaps persist

- [Routine meetings](../../src/Terrace.Simulation/RoutineMeetings.cs) leave the first 31 days alone. Later dues reviews need at least two eligible members. For unchanged eligibility a 90-day gap, one introductory follow-up and then a changed receipt or new dispute constrain repeated reviews. Settled two-way ties, paused collections and outstanding prompts also limit opportunities.
- Paid fixture reflections need two eligible attendees including a previously unheard supporter. A stable two-person group can run out of new witnesses. A larger roster creates opportunities only when new people actually attend.
- [Service](../../src/Terrace.Simulation/GroupServiceDecisions.cs) is limited to player-controlled groups and documented 10, 25, 40 and 50 year thresholds. Personal careers cannot rely on these invitations. A tradition or old programme needs an eligible gathering and witnesses. Each of these two chains can open once per organization. These gates explain possible gaps. The saves contain no count of each rule's rejected opportunities.

## Consequences across both organizations

| Mode | All | Routine | Repeat | Returns | Trained | Closer | Missed practice | Archive | Taught | Missed lesson |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| group | 7376 | 6115 | 921 | 584 | 241 | 269 | 74 | 52 | 40 | 0 |
| personal | 2256 | 1917 | 186 | 218 | 79 | 130 | 9 | 18 | 18 | 0 |

A repeated routine has the same ordered eligible list and answer as the preceding occurrence for that group and kind. The [pair audit](../../tools/qa/phase71_events.py) traces the earlier answer, same witnesses, two paid visits, change of venue and result, and three-season spacing. A partnership can settle after 14 days. Training requires a third paid attendance and a retained skill after 42 days. An invitation can also lapse or be declined.

The archive decisions included 0 purchases, 58 oral lessons, 0 decisions to file the programme and 12 unanswered offers. The verifier links the original collectible and shared witness to a cultural gathering at least 25 years later and a new participant. It checks the seven-day choice window, any 35-unit receipt and the 21-day result including the taught skill. Zero counts leave a branch unobserved by this grid.

## Autonomous peer

| Mode | Admissions | Seat exits | Successions | Roles | Elders | Retired | Traditions | Dissolved | Revived | Projects | Visits |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| group | 939 | 102 | 100 | 1091 | 52 | 87 | 60 | 0 | 0 | 1885 | 124245 |
| personal | 781 | 53 | 51 | 845 | 35 | 34 | 18 | 0 | 0 | 772 | 106217 |

Peer means the other pilot group, including when both councils are autonomous. At year 50 peer roster sizes ranged over 2–44 and cash over 120.0–5460.0. Elder and retirement records must name an attendee, a paid visit in the completed season, the correct age and a home match for retirement. Retiring from duties keeps the registration. Travel pledges kept / missed were 50 / 0.

Peer witnesses recognized a returning contingent 366 times across two shared fixtures. The report verifies both delegations and the private source. 12 later records show a witness travelling in two seasons with no shared fixture. Peer history contained 27000 private minutes. At the endpoint 29 of 3671 directed ties between people on peer registers were marked unknown. Peers held 0 open grievance facts. Familiarity and visibility alone do not measure hostility or cooperation. These same-club starts provide limited evidence for competing clubs, poaching organizers, rumours or sustained intergroup grievances.

## Reproduction

```sh
python3.11 -B tools/qa/phase72_events.py docs/production/PHASE_72_BALANCE.csv
```
