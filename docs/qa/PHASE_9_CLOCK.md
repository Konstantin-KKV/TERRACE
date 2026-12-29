# Personal fixture strip

## Reproduction on 8b59fdb8

An isolated new career at 1280×720 RU 125% with reduced motion, default opening, casual path, Nikita Lebedev, restored July 1 record and Life filter reproduces the review. The previous profiles suite passed the page bounds yet the 136-unit fixture strip allocated 42 to the countdown and date (102 and 67 required) and 82 to the 208-unit match. Old evidence in Local-TERRACE/p9/clock-before/02-proof.png and run.log. The red assertion for missing expansion is expected on that version.

## Correction

The personal clock now fits the actual fixture to the shared file/clock row. It prioritizes a full date and the opponent before adding both clubs and the countdown when they fit. A readable details label replaces unusually long rivals. Full fixture, place, competition, date and countdown are available inline and via assistive description. The badge and supporter name retain a separate identity. Opening the detail never changes the date or the current entry. Escape on the trigger collapses in place. A campaign switch discards the previous summary. Group calendar and match links remain distinct.

Use `tools/qa/phase9_clock.gd` with `--direct --casual --access-profile` and the standard isolated Godot arguments in [control](PHASE_9_CONTROL.md). Private evidence in Local-TERRACE/p9/clock1, child folders by language and resolution. Compare 02-proof.png with 03-expanded.png. Each case checks actual string width, date and opponent, expanded report, focus on Escape, unchanged saved state and a return trip to group mode.

| Language | Resolution | Scale | Input | Width | Result |
|---|---|---|---|---|---|
| RU | 1280×720 | 125% | pointer | 232 | pass |
| EN | 1280×720 | 125% | keyboard | 278 | pass |
| RU | 1920×1080 | 100% | keyboard | 470 | pass |
| EN | 2560×1440 | 100% | pointer | 516 | pass |

Build step1 passed with zero warnings or errors. Wider coverage of names, deadlines, empty calendars and live resizing remains open. This test exercises the calendar only. The sparse personal journal on the same screen remains a separate B04/D01 task.
