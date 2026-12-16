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
