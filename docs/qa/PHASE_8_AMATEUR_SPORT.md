# Personal sport in the pilot

Internal implementation notes for P8-136–140 and parts of P8-141–150, 16 December 2026.

## Coached sessions

The Sport page in the personal journal lists a fortnight of local sessions at the club's registered venue. The timetable is fictional. Instructor badges represent the local staff rota. A badge has a specialty, grade, duty dates and group limit. Existing Saturday supporter gatherings still work. A recent training visit there can improve motivation, while coached football sessions grant football skill.

The two adult classes make different demands. Monday conditioning costs four base units and two hours. Wednesday football costs eight and three hours. Prices follow the local materials rate and the booking locks the quote. The player consents by booking. Only one future booking may be open. It reserves hours in the ordinary work and travel calendar. The player can withdraw free before the day, then that session is closed to rebooking. A same-day selection attends immediately.

The simulation rechecks participation at the start of the day before payroll, even from group mode. No fee or hours remain for missed or cancelled activities. Completed sessions cost personal money, time and condition. Fitness affects stamina and recovery. Rest days accelerate recovery. Time away from practice gradually reduces conditioning. Fitness, sport preference, motivation and football skill are separate. No office, membership, income, general prestige or organizational skill is granted by sport.

Every registration and result has a private receipt. My story opens the relevant session and exact payment. The personal diary, workday and cashbook reconcile with those entries. Optional save format 54 applies when a sports register exists. Earlier careers keep the prior format until registering. Loading checks the booking window, venue, adult eligibility, dated receipts, confidentiality, quoted rate, duplicate slots, locked payment and result chronology.

## Evidence

Build and import the project first. Give each run a fresh capture directory through `TERRACE_CAPTURE_DIR`.

```sh
dotnet test Terrace.sln
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_sport_route.gd" -- --language=ru --qa-draw
```

The native route uses a random user directory and starts Nikita from the menu. It attends football on 1 July, follows the payment in both directions, reserves 6 July, saves, reloads and withdraws at no cost. It then reserves 8 July, advances a week and reloads again. The two attendance receipts each carry one debit of eight units. The same route supports `--language=en --keyboard` with direct focus and Space activation. This does not measure tab order.

`PersonalCareerPersistenceTests.Sport.cs` covers elapsed and projected recovery, time held and released, roster independence, unaffordable attendance, a changed regional price, compressed save/load, old saves and broken references. Its paired 13-week pilot compares print-table practice and optional local football. This is a seasonal check, not a multi-decade acceptance test.

The pilot classes use abstract ratings and a deterministic share of publicly occupied places. There is no claim of real coaching credentials, medical guidance, public release verification, rule coverage in other sports or a complete international competitive circuit.

This increment passed 406 simulation and 563 persistence tests. The native route passed on Godot .NET 4.7.2 with Russian pointer input at 1280×720 and English keyboard activation at 1920×1080.

## Two-round local cup

The Sport calendar now includes an adult three-a-side football cup every four weeks. Two completed coached football sessions and a skill of three are required. The player chooses each round separately. Every appearance costs three hours and six base units at the local rate. A semifinal never grants the title. The following Sunday the two winners contest first place and the two other teams play for third. Skipping the second round leaves the player unranked.

Two eligible adults from the local supporter population join the player. Availability depends on a stable date-specific volunteer rota, residence and existing community commitments. Their registration and the actual participants remain distinct when a replacement is needed. The opposition consists of three fictional municipal teams with team-level results. The referee, draw and pitch closure model are fictional. Weather closure is determined on the match day from the campaign seed and venue. The simulation also rechecks time, recovery, funds, available teammates and football fixtures.

The seeded score calculation uses the previous day's earned football skill, motivation and fitness. The second pairing follows the saved semifinals. Tied games settle on penalties. A rank of one produces one sporting title in the journal. The result has no effect on votes or office. My story preserves the line-up, two scores per round, final table and exact fee. Loading reconstructs the bracket and rejects altered scores, title, partners or missing results. Existing non-sport saves and the first sport increment retain their respective formats.

The full solution passed 406 simulation and 568 persistence tests. `PersonalCareerPersistenceTests.LocalCup.cs` covers three seeded draws, a winning run, save/load between rounds, a volunteer replacement, weather closure, withdrawal, premature entry, duplicate registration and invalid result evidence. The extended native route runs the two rounds after the original class checks. It verifies the rejection before qualifying, the 12 July semifinal, 19 July placement game, both six-unit charges and the restored table. The default pilot finished fourth. The native cases used Russian pointer input at 1280×720 and focused English keyboard input at 1920×1080.

## Voluntary hosting and supervised coaching

A separate rota inside Sport schedules Tuesday organizers and Thursday assistant coaches. The player can enter either role outside a supporter group. A prior supervised class opens organizing. A volunteer or print-table day also qualifies from the next day. Assisting a coach takes two completed football classes including one with a football specialist. A local lead instructor must be on duty.

The organizer chooses a list of two adults for a local session, reserves three personal hours and contributes six base units towards the pitch. The assistant chooses a trainee, sets aside two hours and contributes three units. Fees follow the same regional price lock as player sessions. Each role advances independently after two completed shifts. From the following day an organizer may host three participants and an assistant may support two trainees. Supervisors remain responsible for the sessions.

Consent is simulated for each date. Only local, available adults can be selected. The game records the agreed roster at booking and rechecks every participant on arrival. It does not silently replace a lost participant. A failed session or withdrawal releases the hours and earns no credit or charge. Returning attendees have priority for new vacancies on the player's cup team only if they volunteer again for that date. Running a session does not increase the player's own football skill, fitness, club authority or general supporter reputation.

Optional format 54 keeps prior sports entries readable. Moving to another city after booking does not erase the original consent record. The load checks the role, grade at booking, eligible participant count, date-specific consent, personal payment and private receipt.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_court_roles_route.gd" -- --language=ru --qa-draw
```

The native route uses the same slot isolation as the cup route. It checks refusal before qualification, free withdrawal, a guest selection that survives reload, hosting on 14 July and assisting on 16 July. Both actual contributions are reached from their original records. Integration cases in `PersonalCareerPersistenceTests.CourtVolunteering.cs` additionally exercise workshop entry, lack of consent, a participant moving away, promotion, fatigue, repeated commands, unauthorized changes, an independent career and priority for returning local volunteers.

Remaining scope includes independent head-coach work, organizing a tournament series, other regulated disciplines, wider tournament tiers and individual rosters for opponents. Fatigue is abstract. No separate injury simulation has been verified here.

This worktree passed all 406 simulation and 572 persistence tests with no skips. Both Godot routes passed in Russian at 1280×720 using pointer input and in English at 1920×1080 with keyboard activation. These runs used isolated save directories and dummy audio.
