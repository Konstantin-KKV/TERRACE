# TERRACE · Mac visual pass 81–160

Baseline [wave 80](MAC_DESIGN_80.md) at `c6d487a`. The wave numbers group related design work. They do not measure artistic completeness. The three supplied kits remain local. The runtime keeps its original export allowlist.

## What to inspect

| Waves | Surface | Interaction and evidence |
| --- | --- | --- |
| 81–88 | Printed matter | View paper, cloth bindings, section numbers and a captioned photograph. Hover, focus by keyboard and open the caption. The caption and its target belong to the same control. |
| 89–96 | Navigation | Use Alt+1 through Alt+8 to switch group chapters. The date opens the calendar and the fixture opens the match. The accent follows the active club. Check the pointer hit area after changing text scale. |
| 97–104 | Headquarters | Open a member from the strip under the room. Open the collection and exhibition records. A portrait comes from the current roster. A vacant room and a cultural centre use different interiors. |
| 105–112 | Council and contacts | Compare declared positions and the register. On the iceberg read the counts and dated sources separately from the grade. A missing source stays unknown. |
| 113–120 | Map and departure | Compare prior visits, the selected destination and a paid journey. Follow the dated link back to an earlier trip. A station photograph is illustrative. The map uses campaign data. |
| 121–128 | Matchday | Compare the rehearsal, paid design and partial deployment. A small display gets a closer crop. The caption and meter stop at the recorded share. The replay has no payment or second result. |
| 129–136 | Workshop and press | Move the selected cut, read its measurements, compare material quantities and check the mock-up. Open a short issue and a long issue, then read the archived copy. |
| 137–144 | Diary and museum | Open the passport from the stadium photograph. Compare an empty book with one containing visits. Jump by year. Open the first issue from an empty collection and follow an accession through restoration. |
| 145–152 | Accounts and calendar | Select a day with both rent and deposit. Follow a chosen posting to its receipt. Open a week without a fixture and check the next match's actual date. Compare the campaign covers. |
| 153–160 | Presentation and long saves | Check the audio sliders, stamp cue and paper masthead. The group passport builds on opening. The press date must stay on one line. The Russian succession report uses published text and preserves its original wording in the archive. |

## Reproduce the native reviews

Run from the checkout using .NET 8 and Godot 4.7.2 .NET with a desktop display. Use a new directory each time. The primary matrix expects a configured local art library. It also starts a second set of campaigns with that library disabled.

```sh
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
export TERRACE_DEV_LIBRARY="$PWD/Local-TERRACE/package/dev-library"
out="$(mktemp -d "$PWD/Local-TERRACE/review160.XXXXXX")"
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
dotnet run --project tools/qa/SeasonSnapshots -- "$out/saves"
python3 -B tools/qa/verify_season_views.py "$out/saves" "$out/seasons" --jobs 2
python3 -B tools/qa/verify_design_views.py "$out/primary" --extended --jobs 2
python3 -B tools/qa/test_release_assets.py
python3 -B tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json
```

The snapshot generator starts the Northern Circuit campaign in 2026, retains a named supporter, returns to group mode and advances the same simulation by date. Each save is reloaded and checked. The catalogue uses a copy in a new isolated user directory. The four dates are 1 July 2026, 2031, 2046 and 2076. The last save contains 2,448 fixtures, including future fixtures. The simulation makes no manual purchases on behalf of the reviewer.

The season matrix covers 31 views × four dates × two languages × two UI scales × five resolutions. The primary matrix covers 18 views × two art modes × two languages × two UI scales × five resolutions. The counts include repeated states. The CSV files contain paths and SHA-256 digests. The routes check navigation and captures. Visual review still needs a person to judge the hierarchy, illustration and small type.

For the additional interaction checks, pass these user arguments after the Godot `--` separator. Use the same window and capture environment as the primary matrix, with a separate empty capture directory per route.

| Route in tools/qa | Arguments |
| --- | --- |
| matchday_pointer_route.gd | `--language=ru --expect-window --field-print --qa-draw` |
| matchday_pointer_route.gd | `--language=en --expect-window --field-print --keyboard --qa-draw` |
| document_reading_route.gd | `--language=ru --daily --covers --room-proof --qa-draw` |
| document_reading_route.gd | `--language=en --daily --qa-draw` |

## Limits

The existing photos and venue families repeat. The library has limited named portraits. People without pictures keep a placeholder. The map has no complete railway or road network. The cloth effect replays recorded coverage. It does not simulate weather or individual fabric physics. The pass adds no new merchandise economy, independent local culture model or portrait ageing. Some archive events retain source-language text. The release assets, saved game format and rules of the simulation are unchanged.

Budget checks on a 50-year debug save remain separate from visual acceptance. Use `workspace_performance_route.gd` without concurrent capture jobs. Targets are 3500 ms for load, 150 ms for career, 120 ms for the first workshop opening and 60 ms on repeat. A successful route reports completion even if a budget is exceeded. The capture scripts use Dummy audio, so the sound mix still needs listening on hardware.
