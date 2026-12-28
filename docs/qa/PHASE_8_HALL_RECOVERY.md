# V406 · Recovery through an actual schedule

P8-148 · 259586d7. After two completed visits to the same discipline the player may add an assessment. It takes an extra hour and requires a fresh confirmation. The player can keep the ordinary session for the same fee. A completed attempt starts a 28-day interval in that discipline. A withdrawal restores the time and has no assessment result.

The fictional examiner uses sport progress, the supervisor grade, attended load over ten days and the seeded date. A crowded programme can cause a non-graphic injury. Spaced attempts cannot produce the setback. The eight-day break applies to the hall, volunteer shifts, the pitch and local training. The player may book a later date. A personal certificate or a deferral has no supporter effect. A dated result survives reload. Format 255 is written only with a recorded assessment.

## Reproduction

Run Hall_assessment_replays_voluntary_attention_to_workload_and_the_exact_return_date with TERRACE_QA_PRIORITIES_OUT pointing at a new empty directory. Use tools/qa/phase8_hall_assessment.gd and a copy of each resulting career via TERRACE_QA_CAREER_SLOT.

| Source | Seed | Judo date and decision flags | Earlier load | Outcome |
| --- | --- | --- | --- | --- |
| Strain | 5 | --date=20260814 --decision=2 | 14 | Break through 21 August, return 22 August |
| Qualified | 1 | --date=20261016 --decision=0 | 0 | Certificate |
| Deferred | 2 | --date=20261016 --decision=1 | 0 | Deferred |

Every route has matching ordinary and withdrawn automated branches, exact cost and time, compressed continuation where applicable, plus refusal of forged results, loads and downgraded versions. An ordinary visit earns the same training credit without an assessment or a break.

427 simulation tests and 112 focused tests passed. Six native RU and EN runs passed in studio992. The first UI assertion could observe a disabled consent gate on the next eligible date. Tightened the test, selected 21 August explicitly and verified the recovery reason, then checked 22 August was open. Two further passes in studio993. Dates and workload values are campaign parameters.
