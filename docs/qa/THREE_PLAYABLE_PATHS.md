# Career, archive and regional pyramid acceptance

The starting checkpoint was `d6f6293`. These changes extend the internal game on `codex/directive-4-campaign`. The desktop build and captures are under `~/Desktop/TERRACE-Three-Points-QA`.

## Where to play

| Goal | Entry point | What to look for |
|---|---|---|
| Work for the group as an individual | Personal career → Group duties | Choose an eligible group. Arrange a paid away booking, sign and print an issue, or take an eligible council duty. Availability depends on the person's membership, experience and time. The spending account and attribution remain distinct. |
| Anticipate a cash shortfall | Ledger & archive | Spendable and restricted funds are shown separately. Select an upcoming rent or repayment to open its own agreement. Inspect the date and available balance before committing cash. |
| Make a first exhibit | Museum → first intake | Open the offered workshop task and make the first banner. A scheduled eligible community evening can produce a programme. A group short of money can see what prevents acquisition. |
| Find an old document | Ledger & archive → search | Enter an ISO date, press Enter to move to the results, and Enter again to open the selected document. Escape returns to the list and then to search. |
| Trace a known connection | Relationships → Known connections | Search, press Enter, use the arrows or Home/End and select with Enter. The canvas keeps the focused node in view. With many nodes it inks the inspected edges. The known-list view remains available. |
| Start in a lower division | New campaign → Serrandia · two divisions | The start in Cerro Aliso has away bookings along a fictional rail corridor. Standings change the two leagues' next-season rosters. Older Regional Circuit campaigns retain their recorded competitions. |

## Long archive and relationship graph

The native route uses a working copy of a 2076 campaign with fifty years of actual simulated records. A fixture generator adds 24 same-club peer groups and one different-club control to that copy so that the chart can be exercised at a known density. These groups are synthetic test data. Search for the founding date, open the dated record, then return using the keyboard. In the graph select the last offscreen match and return to the first. Searching for the control must yield zero results. These actions passed at 1280 × 720 in Russian and English. The dated page and both keyboard selections are in the desktop `late` directory.

To repeat, use `python3 tools/qa/prepare_dense_iceberg.py <long-campaign-slot> <new-qa-slot>` with a campaign that has records beginning on 2026-07-01. Supply the new absolute path as `TERRACE_QA_DENSE_SLOT`. Run Godot .NET with `--path src/Terrace.Client --resolution 1280x720 --script "$PWD/tools/qa/late_archive_iceberg_route.gd" -- --language=ru` or `--language=en`. Set `TERRACE_CAPTURE_DIR` to an existing directory to collect native images.

## Three careers from one save

Using one starting save per seed, the organizer, editor and council member each played three seasons, took a break and returned to their duties. Each path finished identically before and after a checkpoint reload. The editor's issue takes group funds. Organizers and individual travellers pay from different accounts. An eligible council member can settle a question through a vote. The independent-human evaluation of balance remains open. [Both seeds, role outcomes, costs and opportunities](CAREER_MULTI_SEASON.md)

## Five seasons in Serrandia

The new start adds a four-club inland division to the existing four-club coastal division. After both calendars finish, the table can change membership for the next season. The national rail corridor provides actual in-game origin, destination, distance, duration and booking deadlines. A native route in both languages books the 58 km away trip for 81.84, checks the paid ticket and remaining cash of 328.16, then reopens the season outcome. The accelerator and the normal calendar use the same domain rules.

With seed 2026 the full simulated world played 435 fixtures over five seasons. Five paired division changes were recorded in Serrandia. An independently resumed checkpoint produced the same complete final save bytes. [Yearly outcomes and the control run](LONG_RUN_SIMULATION.md#serrandia-two-division-campaign-20262030)

## What is in the build

Three dated pilot saves from before these changes passed the compact-save and next-day replay check. The new pyramid requires format 27 and a recorded personal group duty requires format 28. Existing fixed-roster campaigns have their existing league rules. Local gallery screenshots come from the running game. The long archive/graph cohort is described above. The standard local Intel Mac app uses a separate QA save directory.

## Executable checkpoint

The game revision is `12e39cd`. The final test suite passed 223 simulation tests and 181 persistence tests. The live runner exercises 72 Godot runs across its routes, languages and state variants. The separate late-career route passed in both languages. The gallery contains 38 native captures. The Mac export passed ad-hoc signature and ZIP integrity checks, and the ordinary app rendered its launcher on Intel. The separately instrumented Mac export ran the paid Serrandia trip and reopened the season in both languages. Packaged Windows and Linux jobs also exercised the pyramid. [Windows job](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47453672265) · [Linux job](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47453672292)

A supplemental five-season run on seed 99 finished with 11 group bookings for the organizer, 24 signed issues for the editor and ten council settlements. The compact-checkpoint and uninterrupted states agreed. A separate seed-2026 sensitivity run preferred the least-met eligible supporter whenever a personal meeting was available. All three paths still reached one distinct regular contact. The local receipts include both runs.
