# E10.02 · E10.04 · Keep the public out of the gangways

Follow-up to [front-row mapping](PHASE_9_FRONT.md) and [physical rails](PHASE_9_RAILS.md). The supporter beside a flag and the unrecorded public behind them have different projections. In the actual July away replay, the lower group stayed clear of the stair but the ordinary audience appeared on the fascia and entrances. Compare private fit102/away/05-wide-party.png and fit174/away/05-wide-party.png. The result remains 2–1, the three passengers retain their sites and the anonymous audience remains explicitly illustrative.

## Measurement

For the isolated instrumented client only, build with dotnet build src/Terrace.Client --no-restore -p:TerraceCrowdQa=1. Use phase9_rows.gd in place of phase9_front.gd in the native club print route with --club-print --expanded-end --empty-plates --profile-stand --unfurl. The opt-in partial records actual public draw calls at their feet, inverting the current camera scale and crop into the 1672×941 source plate. The marker stream ends before drawing the organized party. The test removes its forced crowd before proceeding to the billed and reloaded club order. Neither the setter nor measurement storage is compiled in an ordinary build.

Run python3 -B tools/qa/phase9_rows.py on the resulting ordinary.csv. Each register contains six individually verified image keys, seeds 11 and 72, parties of 0, 3 and 200, two cameras and three public settings (closed, 22%, 100%). The percentage is the study driver input. Bank gradients and gallery sampling still apply. The test also repeats each 100% frame after closure. It compares all positions, checks the 22% sample is a strict subset and verifies that the closed venue is empty. Duplicated positions, missing cases and invalid geometry are failures.

The validator uses independently surveyed exclusion bands. The renderer leaves wider margins at painted rails, walls and entryways. The English bank and Balkan terrace both need explicit top and bottom stops. The raked gangways on the other banks require both angle and depth limits. Three galleries have their own upper courses. Projecting the lower end's curve onto them used to place the last rows below the balcony. The middle side section in the South American print is not counted as another upper end.

| Plate | Original lower errors / marks | Original upper errors / marks | Corrected lower + upper at 720p |
|---|---:|---:|---:|
| Compact English | 1842 / 8681 | — | 6302 |
| Modern arena | 1035 / 14762 | 153 / 3927 | 12996 + 3861 |
| Eastern Europe | 278 / 11491 | — | 10479 |
| Balkan terrace | 1724 / 7890 | — | 5807 |
| Italian curve | 153 / 8222 | 1404 / 3684 | 9316 + 3672 |
| South American | 1814 / 13362 | 210 / 4536 | 10345 + 4227 |

From dd9ca1b3 with probes only, fit171/study reproduces 8613 public foot positions in excluded regions out of 76555. After correction fit172/study (RU 1280×720) has zero in 67005, fit173/study (EN 1920×1080) zero in 67004. At the second size one fewer lower Italian mark is visible. Positions count repeated projections and have no attendance or financial meaning. The full route retained separate paid rehearsal outcomes of 340 and 315 with two available helpers in each.

Camera-wide outlines are approximate. These tests cover foot origins, not complete silhouettes, flag clearance, dense organized membership or all lighting and material states. Visual review and actual turnstile coverage remain independent.

## Ordinary client

Rebuild the client without TerraceCrowdQa. In fit174 all nine native routes passed, including 480 party/camera checks per language, one and two deployed cloths, paid flag repair, a real passenger's return from the away game and independent home tickets with a witnessed phase and a private note. The simulation suite passed 436 cases. Python passed 59 cases including four exercising the audit. No count in the projection was written to a save.
