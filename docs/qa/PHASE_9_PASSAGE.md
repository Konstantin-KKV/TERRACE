# D01 · Filing before the last service

Two new examples reproduced a silent loss on the previous simulation. In the Northport exchange an application for 15 July had to be filed by 10 July, but the journal announced 14 July. A regular trip for 11 July offered rail through 9 July, but the journal stopped on 10 July. The same-day scan also ignored matches five days away. A stop on the tenth would be too late to preserve rail in the second case.

The personal journal now considers the actual available fares and reads their booking deadlines, including the full permit window. It shows the earliest deadline for one affordable offer per game, preferring the cheaper one on a tie. A protected advance recomputes offers each day and on re-entry. An explicit day step can leave a decision behind. A later service only reappears if still available. No booking, disclosure of group finances, payment or extra stored decision results from reading. The trip command still checks access, available hours and funds. The existing day, week and next-world-fixture shortcuts remain explicit skips.

## Evidence

- Original failing tests in private border38.log, corrected runs border39 and border40. Four regression cases include both interrupted runs, repeated decision after load, a skipped fare, an expired permit and a trainee with too little cash. Solution build clean. 436 simulation tests and 21 focused persistence cases passed including existing itinerary and crossing coverage.
- Use `TERRACE_QA_PRIORITIES_OUT` with the Passage_clock test filter in an empty private directory, then supply copies through `TERRACE_QA_CAREER_SLOT` to `phase9_passage_clock.gd`. Native results in studio40, RU 720p and EN 1080p for each of the three routes, six passes. Receipt and settlement were reopened after save. The private source file digest was unchanged each time.
- before-Application with a home ticket. The result on 10 July did not suppress the permit stop. Filed for two hours and 62, with 78 available before purchase. The competing express cost 93 and was unavailable.
- before-Partnership with a home ticket and --rail. Decision on 9 July, rail 56 and one filing hour. In both runs another protected advance on the same day after reload consumed zero days.
- rail-only with --rail --express and both fares available. Declined on 9 July by explicit day step. On 10 July the clock showed express 87 for one hour, with rail disabled. Each settlement recorded individual attendance without enrolling the group. One debit and the actual filing hours survived reload.
- This covers personal passage filing. Paired itineraries, separate group booking windows and advance warnings on the explicit shortcuts require separate cases.
