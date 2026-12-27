# V298 · Local detail and linked circuits

The existing monthly summary for an inactive league still compresses only routine news. Identified participants keep actual visits, work, duties, results, disputes and booked commitments in both countries. Changing the followed group or personal perspective changes which league has daily reports. No idle resident now needs an individual daily income update. The budget calculation runs for a real outing candidate.

The temporary calendar index now holds the positions of fixtures on each date in insertion order. It reads the current fixture from that position, appends new entries on demand and dies on interruption or completion. Campaigns below 384 fixtures keep a direct scan. Resident work, invitations and gatherings share the existing history index. The longest poster lookup covers 400 days of meetings, seven days' notice and 90 days of source visits.

## Repeatable profile

Run Terrace.SimulationHarness --resident-profile <new directory> 5. The same Artur Thiele in Dresden, seed 99, advances twelve months. Discard the first pair and alternate execution order. Each measurement has 240 sets of bulletin, free hours and progression reads. Save, validate and serialize again outside the timer. Fail every repeat whose bytes change. The table gives medians across the five measured runs, with concurrent testing on this Intel Mac. These are elapsed times on this machine, not promises for other hardware.

| Campaign | Residents / groups | Completed games / visits | Year before → after, ms | Query p95 before → after, ms |
| --- | --- | --- | --- | --- |
| Germany | 218 / 50 | 624 / 1,332 | 424.35 → 339.90 | 0.4965 → 0.6019 |
| Germany + Serbia | 275 / 69 | 861 / 1,741 | 620.93 → 492.07 | 0.7409 → 0.7248 |

The year fell by about one fifth in both cases. Read latency did not consistently improve. The linked case retained 130 held sessions, five cancellations and seven shifts. Both saves were identical with and without the index (profile661base and profile662a). The later writer correction changed only FormatVersion when comparing decoded saves from profile663fixed. Three more repetitions per case checked stable output.

## Regression and native checks

- The wider V297 run exposed regional version failures when the first resident shift forced every campaign to format 211. Commit 00163d8 reads the interim journal but saves using the ordinary feature version. The two samples returned to versions 51 and 136. Receipt validation is independent of the enclosing version. No regional test expectation was relaxed.
- shift663 passed 80 checks and shift663b passed 37, with overlapping coverage. The complete clean restore is tracked separately.
- studio663 passed eight native routes in Russian (1280×720) and English (1920×1080). Load both interim campaigns, visit the membership and town pages, advance seven days and reload. Earlier visits and history must remain exact prefixes. Both road-cost controls were also repeated. Use phase8_resident_profile.gd with --linked for the second save.
- Scope is the two connected editions. No extrapolation to all countries running concurrently or external hardware.
