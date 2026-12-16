# Civic life in the fictional pilot

P8-681–690. Tested on the isolated worktree based on `8507706884a2a0a44e8f35c203c6383aed76ba3f`. All institutional parameters and outcomes here are fictional game design. No political forecasts or personal political classifications are used.

## Entry and scope

In **Set up a new campaign**, select **Pilot · civic life** and an optional pace. The ordinary and regional starts retain their existing formats. In organization mode select **World & calendar → World chronicle** for a dated country edition and its earlier issues. In **Club access**, follow the pilot's ownership case to open an actual association consultation. Its mandate link points back to the edition available when it opened.

Both pilot countries have independent scenario draws for continuity, reform, volatility and participation. Cabinet numbers denote fictional terms. A founding edition on 1 July 2026 is followed by a first report after the opening quarter and then by annual reports on 1 October. Each uses only the closed period before publication. Inputs include local disruption days, completed or understaffed community work, culture events and printed issues, admissions and group shortfalls. They inform game indices for institutional trust, interest in culture and willingness to participate. The chronicle reports aggregate conditions. No reader gets a group's supporting documents, a person's convictions or a list of people left behind.

Stability, elapsed tenure, local conditions and independent seeded draws affect cabinet continuity, interim leadership, confirmation, turnover and gradual changes in the consultation mandate. Direction can reverse. International travel, personal convictions and player government controls are outside this model. The two-country pilot has a domestic association hearing path. Norhaven has its own public chronicle and no invented pilot hearing.

A hearing references its opening report for the entire consultation. Interim government raises the weight of retention. Ordinary administration adds continuity according to stability. Oversight favours expansion where possible. Consultation favours relief and gives submissions greater influence. Reports cannot directly impose a pass requirement, erase an agreement or alter the admission ledger. The existing association makes its own decision after 21 days. Terms take effect another 14 days later. The cabinet pace selector changes political continuity and volatility. The association has its own separate review frequency control.

The optional format 80 stores one dated series with public, linked history. Saves without this scenario keep their earlier format. Loading validates the ordered national calendars, replay of each seeded transition, recorded language-independent links, country, audience and the underlying civic inputs. A consultation binds to its original dated source. A new review arriving mid-hearing cannot change it.

## Measured comparisons

Five full campaigns used `CampaignSimulator.ForLivePilot`, standard civic pace and an ownership case opened at the start. The figures below refer to the domestic pilot. Counts are cumulative at 1 July in campaign years 10, 25 and 50. The 50-year test also checks 102 national reports per campaign, distinct trajectories, historical hearing links and a compressed save/load of seed 99.

| Seed | First cabinet change | Changes at 10 / 25 / 50 | Effective association rulings at 10 / 25 / 50 | Mandate at 50 |
| --- | --- | --- | --- | --- |
| 0 | 2027 | 1 / 8 / 17 | 7 / 16 / 24 | Consultation |
| 7 | 2030 | 1 / 2 / 3 | 6 / 9 / 16 | Administration |
| 23 | 2032 | 2 / 5 / 8 | 4 / 7 / 12 | Consultation |
| 99 | 2030 | 2 / 6 / 7 | 5 / 10 / 16 | Administration |
| 2026 | 2032 | 2 / 4 / 8 | 5 / 12 / 17 | Consultation |

A separate calibration held all six social inputs at zero across the domestic profile for seeds 0 through 127, 50 annual steps each. The 384 profile runs isolate the selector's effect. They are not additional full playable campaigns. A reversal counts the next nonzero consultation movement opposite to the previous nonzero direction.

| Pace | Total handovers | Runs with no handover | Interim reports | Reversals |
| --- | ---: | ---: | ---: | ---: |
| Stronger continuity | 353 | 28 | 104 | 1,009 |
| Standard | 872 | 3 | 461 | 1,275 |
| Greater uncertainty | 1,417 | 0 | 1,069 | 1,447 |

In the seed 2 paired test, the classic scenario retained its home-ground requirement and the group could not pay for a home banner without anyone eligible. The civic pilot heard the same initial case, repealed the requirement effective 5 August, and admitted two on the subsequent paid booking. Both had the trial in force until the effective date. Seed 99 separately checks a fanzine, a depot disruption, an intervening October report, an unchanged foreign report and the original hearing source across a reload. Without any ownership case, seed 23 kept five years of fixture results, financial transactions and identifier counts equal to the ordinary control.

## Verification

The local build completed without warnings or errors. All 414 simulation and 762 persistence tests passed. The six civic tests include malformed dates, altered mood, missing register, fabricated underlying inputs, downgraded format, wrong-country hearing evidence and invalid archive visibility.

```sh
dotnet build Terrace.sln -m:1
dotnet test Terrace.sln --no-build
dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~CivicLife --logger "console;verbosity=detailed"
```

With a pre-imported Godot 4.7.2 .NET client, the local development library and an empty capture folder per run, use this command from the project root.

```sh
TERRACE_QA_DRAIN_MANAGED_SCENES=1 TERRACE_CAPTURE_DIR="$OUT/en2" \
"$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy --quit-after 6100 \
  --script "$PWD/tools/qa/phase8_civic_route.gd" -- \
  --language=en --window-size=1280x720 --qa-draw
```

The English pointer run at 1280×720 and Russian keyboard-button run at 1600×900 (`--language=ru --keyboard`, both size arguments updated) returned `GODOT CIVIC PASS`. The script selects the startup format and seed through Godot controls. It follows the real association review, reloads during notice, buys the eligible home plan, verifies two attendees, advances to October, follows the original hearing, opens the exact new archive record and reloads again. The existing `phase8_access_route.gd` passed separately in Russian at 1280×720 on the unmodified classic start. Final local captures are in the ignored folders `Local-TERRACE/en2`, `Local-TERRACE/ru2` and `Local-TERRACE/ordinary`. The initial archive-link failure was corrected by registering the public report type and requiring the displayed archive document ID to match.

Remaining coverage includes regional packs beyond the pilot, wider policy services, interactive evaluation of long-run engagement and hardware outside this local Godot environment.
