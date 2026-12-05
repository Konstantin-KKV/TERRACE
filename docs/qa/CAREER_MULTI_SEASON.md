# Three careers from one save

Elena Sokolova starts as an active member of the Railway Terrace Group in the two-division campaign on 1 July 2026. Each seed produces one starting save. The travel organizer, fanzine editor and council member each load those exact bytes twice. They use personal-mode commands and advance the live simulator one day at a time. One playthrough continues uninterrupted and its twin reloads after the first season. Each pair must finish with identical complete save-file SHA-256 digests, checkpoint digests and annual observations.

Run `dotnet run --project tools/Terrace.SimulationHarness -- --career-comparison 3 2026` and repeat with seed `99`. The output ends with `CAREER COMPARISON PASS`. Seed 2026 starts from `246dcf5e19cb0d7ed38ff8fdf3c241ee579c9d4b6fe59e0f4c5736bc81ef0cc6` and seed 99 from `a5246ea98b1e86c12a3ebe291761d511f45fc6d90bae611cd05f926c06f2711e`.

## At the end of the third season

| Seed | Decisions Elena took | Recorded group outcome | Personal / group cash | Personal match stamps / away | Hours on group duties |
|---|---|---|---:|---:|---:|
| 2026 | Learn logistics, book available group rail, buy personal away tickets | 8 group bookings, 14 recorded passenger attendances | 4,330 / 60 | 12 / 9 | 16 |
| 2026 | Use her cultural skill to print signed issues | 16 issues, 350 copies | 4,780 / 0 | 6 / 3 | 48 |
| 2026 | Table policy, speak at assemblies, vote and review real payments | 6 motions settled, 11 payments reviewed | 4,464 / 100 | 14 / 6 | 23 |
| 99 | Organize travel | 8 group bookings, 14 passenger attendances | 4,284 / 60 | 12 / 9 | 16 |
| 99 | Edit issues | 16 issues, 350 copies | 4,780 / 0 | 6 / 3 | 48 |
| 99 | Serve on the council | 6 motions settled, 10 payments reviewed | 4,464 / 170 | 13 / 6 | 22 |

The editor chose 50 copies when the group had at least 500 units, otherwise 20. Sixteen print orders used 510 units from the group account across each three-year run. The editor kept the largest personal balance and ended every season with an empty group till. The travel organizer paid for a logistics course from personal savings before qualifying. Available group bookings competed with the group's autonomous plans, and the passenger count includes repeat journeys by the same people. A participant who cares about away attendance, a signed archive or working cash therefore faces different trade-offs.

Without a member ballot, the council path could raise one question and then only review accounts. A council seat can now bring an open question to a decision after a week's discussion. A democratic assembly requires more than half of all eligible members. A collective council requires two thirds of its seats. A tied or insufficient vote leaves the question open for a later ballot. The six successful motions in each comparison cover **two distinct subjects**, each considered three times across the campaign. The council retained self-funding and opened admissions. Its minutes and principles record the decisions. Neither scenario required Elena to take office.

## Relationships, opportunities and recovery

In seed 2026, the travel organizer met Pavel Morozov five times in the first year. His recorded trust in Elena ended at 87. The editor met him seven times and the council member thirteen times, bringing his trust to 100. By year three, trust reached 100 in all three paths. These runs cover one regular peer, so they show differences in time spent building the relationship but cannot rank the roles by long-term social reach. The ballot uses a member's stated position, their own stance, and for undecided members can draw on a trusted supporter's public statement. Only the aggregate vote is recorded.

The harness samples feasible trips, print orders, motions and ballots every seven days **before** the role acts. For example, seed 2026 offered the travel organizer an affordable unbooked away fixture on four first-year sample dates, and the council member an eligible ballot on eight. The editor could afford a 20-copy order on 22 first-year sample dates but on none of the third-year sample dates. Four issues still printed that year on intervening dates. These are counts of sampled dates, distinct from numbers of transactions and unique subjects.

Every path voluntarily stepped back on day 155. A voting member in retirement could do none of these jobs. On day 162 each returned through the normal personal choice. Travel duties resumed three times, press duties eleven times and council duties seventeen times in seed 2026 (sixteen for the council in seed 99). All three paths completed three club seasons. These two seeds and six strategies/playthrough pairs cover one starting character and group.

## Native checks

Run `dotnet build src/Terrace.Client/Terrace.Client.csproj`, then Godot .NET with `--path src/Terrace.Client --resolution 1280x720 --script "$PWD/tools/qa/career_duties_route.gd" -- --language=ru`; repeat using `--language=en`. Set `TERRACE_CAPTURE_DIR` to an existing absolute directory for captures. The route edits and prints an issue, tables the question, learns logistics, books the paid train and casts two ballots. After the initial tied vote, Elena casts her next ballot against taking club money. The recorded tally is two against, zero for and zero abstentions. Save/load preserves every personal receipt in format 28 and retains the actual publication, paid booking and council settlement. The marker is `GODOT CAREER DUTIES PASS`.

The six cases in `PersonalDutyPersistenceTests` cover actor/group authority, personal hours versus group cash, repeated spending, the actual council electorate and threshold, a tied and later binding ballot, annual review, retained history and rejection of altered receipts. Use `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~PersonalDutyPersistenceTests`.
