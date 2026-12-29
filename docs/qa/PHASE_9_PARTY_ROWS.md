# E10 · Registered rows for organized supporters

## Reproduction

The [ordinary gangway test](PHASE_9_GANGWAYS.md) left a separate drawing path for the gathered party of 17–96 people and the batched party from 97 onward. On 34026494 plus only the opt-in ticket probe, 4,404 of 24,216 distinct ticket positions landed outside the surveyed lower rows. Full workshop occupancy also loaded a separate rectangular strip of photographed spectators over the glass and the upper entrances. Compare private fit177/ru/full-modern-arena-1008.png and full-italian-curved-1008.png with the same files in fit179/ru.

| Plate | Ticket sites per register | Outside before | Outside after, RU / EN |
|---|---:|---:|---:|
| Compact English | 4036 | 901 | 0 / 0 |
| Modern | 4036 | 650 | 0 / 0 |
| Eastern | 4036 | 660 | 0 / 0 |
| Balkan | 4036 | 848 | 0 / 0 |
| Italian curve | 4036 | 387 | 0 / 0 |
| South American | 4036 | 958 | 0 / 0 |

## Change and scope

The same 18 by 56 logical reservation now projects onto surveyed treads for ordinary and organized spectators sharing the bank. Place rows at their local height, preserve the curve, vary positions inside the runs and split the Italian end at its diagonal stairs. Keep the special 1–16 front and paid grip positions separate. The full rehearsal now uses only the actual selected density. The archived strip remains in the art library.

Use the [gangway method](PHASE_9_GANGWAYS.md) with phase9_party_rows.gd and the --party switch of phase9_rows.py on party.csv. Each register covers six plates, seeds 11 and 72, parties of 17, 96, 97, 200, 600 and 1008 at five camera settings (360 frames). Test each position once after checking all five cameras agree to 0.2 source pixels. No pairs below 3 source pixels in either corrected register. The study has no deployed holders. The test probes pre-animation origins before camera clipping. This cannot establish full silhouette separation, visual variety, grip contact or the attendance of a real match.

| Register under Local-TERRACE/p9 | SHA-256 |
|---|---|
| fit175/party/party.csv | 2f7a13fa87e7058d62bbd142a33dccf4f2676dce253e95b1dcedb927eed0d0a5 |
| fit176/party/party.csv | 7a15d7e8d43673bf01abbed4fca7f419e4fae156f68a48d5f9e05b3150b185c1 |
| fit178/party/party.csv | cd5602fad77e45c762c8342e2b47ea549f97756d1ddc978cc92dc50e337d3598 |

The RU 1280×720 projection precedes removal of the extra rehearsal strip. The EN 1920×1080 rerun includes the final projection and the workshop fix. Ordinary positions in fit176 and fit178 also passed (0 outside in 77,095 and 77,087). Rebuild without TerraceCrowdQa for normal play. The independent phase9_rehearsal.gd route changes the real selector through empty, 80%, 100%, empty on each plate with the workshop window expanded twelve times per language. Verify that Escape restores focus and that the actual paid fixture and reload retain their own outcome.

## Ordinary client controls

Nine private runs in fit179, 92 native PNGs. Both rehearsals passed including actual outcomes of 2/7 and 2/6. Two different rail deployments, the away stamp, wear and restoration, long labels and both personal diary routes passed. 29 focused persistence, 436 simulation and 61 Python checks passed.

Repeated two of the [night profiles](PHASE_9_ONE_SECTOR.md) with full effects on the same Intel machine in stand179. Over 2,268 intervals at 1080p and 2,287 at 1440p the largest per-case p95 was 14.400 and 14.653 ms respectively. 10 and 16 intervals exceeded 16.67 ms, with a worst per-case p99 of 16.604 and 19.197 ms respectively. All eight timed cases passed the p95 target. Raw summary in matrix179.csv. These two runs do not repeat the full cross-device matrix.
