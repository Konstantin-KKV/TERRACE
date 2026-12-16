# P8-750 · Funding a display for another section

Base `af50f826b536cc3c236cd1ea6bbcc6170bd28e56`. This pilot uses the existing North sporting society. Groups with no supported society, personal mode, goods templates and the sandbox have no group section desk. Browsing dates leaves the save format unchanged.

## Play

In group mode open Workshop → Projects. Choose a saved stand edition, then Other sections. The current desk offers local hockey, basketball, volleyball and handball dates two to 35 days ahead. Select a date and a member. The exact saved revision, delegate, seat, paper, group treasury, football allowance, remaining margin, required majority and current support are shown before payment. Archived or imported image editions cannot start new orders. Later editing or filing leaves paid artwork intact.

A reproduction costs one per visible card and the ticket uses the section's own price. Funding comes from ordinary group cash. The football figure is a forecast at the time of approval. It protects the next unbooked event and any distinct outstanding group travel pledge, without debiting that money. Planners and finance members require an additional materials allowance. An eligible leader, settled mandate and the current governance threshold are required. Submission checks the entire offer again.

A local adult member with relevant skills is committed to that date. Football, a full venue, conflicting assignments, community events and a gap of less than a week between group section jobs prevent booking. The group cannot assign the player character. If the delegate becomes unavailable, a football game intervenes or the group closes, the expense remains and the receipt gives the reason the display failed. No personal attendance, souvenir or player reward is granted.

Each event has a distinct payment. Reopen Other sections and select a paid date to inspect its edition and outcome. From Ledger & archive search for “Displayed in the hall” or “Показ в зале состоялся”. The report links to its debit, which links to the original order. Only the owning group can read the two records. The group show remains an abstract result in this pilot. It does not alter scores or simulate individual spectators.

## Verification

- Optional v76 register. Load rechecks edition identity, cost, venue, ticket, dates, vote, unique payment, report, disclosure scope and overlapping duties. Evidence IDs link records and detect inconsistent edits. They do not authenticate external files.
- Tests in `PersonalCareerPersistenceTests.SectionPrints.cs` exercise live approvals, insufficient funds, stale plans, three governance rules, a player takeover, archival, two distinct charges, limited print capacity, compressed saves and tampered receipts.
- Native script `tools/qa/phase8_section_prints_route.gd` inherits the dedicated test save directory guard. It starts an ordinary campaign, draws a card layer and visits the real project register. It checks a hockey conflict, pays for volleyball, reloads twice, checks the settled edition and follows the translated report through the ledger back to the order. The native run uses keyboard and pointer input. Its five captures are `01-football.png`, `02-terms.png`, `03-paid.png`, `04-outcome.png` and `05-ledger.png`.


## Local evidence

Godot 4.7.2 .NET, desktop GL compatibility, Dummy audio. Controls in the project window fit the checked bounds. Both routes recorded the 4 July volleyball display on revision 1. The 10 July hockey date conflicted with football. The group paid 10 for paper and 6 for the seat, taking cash from 1000 to 984. The football forecast was 80. The game settled 3–1 in the RU run. The two local folders below are relative to the worktree and excluded from Git.

| Folder | Resolution | Native result | SHA-256 prefixes of captures 01 to 05 |
| --- | --- | --- | --- |
| `Local-TERRACE/section/en3` | 1920 × 1080 | EN passed | `c242dd056a5bda 7cb83e262c6f10 c656ad5988e0f6 0b0d819cf3d403 fb35b28f035c23` |
| `Local-TERRACE/section/ru3` | 1280 × 720 | RU passed | `b42fb15c41f897 20ddf14787fd0f 49e68a5629cfb4 01fcb42e2cb6f6 e07b24de73e00e` |

Both logs contain `GODOT SECTION PRINT PASS` and `football=blocked paid=16.0 revision=1 shown=1 reload=2 ledger=linked`.

`dotnet build Terrace.sln --no-restore` succeeded without warnings. `dotnet test Terrace.sln --no-build` passed 412 simulation and 731 persistence cases, including all six targeted section cases. The previous RU 1280 × 720 `phase8_workshop_projects_route.gd` regression also passed with three drawings, two drafts, a 40-unit order and six copies received.
