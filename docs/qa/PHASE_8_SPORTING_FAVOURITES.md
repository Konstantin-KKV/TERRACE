# Phase 8 · Players and coaches in my sporting history

## P8-054

In a personal career, attend a supervised class or play a local cup game. **Sport → Teammates and coaches / Спорт → Игроки и тренеры** then opens the list of participants with whom the supporter has a recorded sporting connection. An independent career works without organization membership.

* A named three-a-side teammate comes from the actual match report. Substitutes are eligible. A reservation, withdrawal or missed game grants no entry. A semifinal appearance alone gives no credit for a final.
* Each coach uses the existing venue and staff badge. The same badge at a different venue is a different instructor.
* Choose a person and one of the shared games or classes. A short personal memory is optional. Revisions and withdrawals remain readable in the private career journal. Each entry opens the dated source, including the table and payment where applicable.
* The timetable marks eligible upcoming sessions involving favourites. The yearbook’s local edition lets the supporter revisit that year's shared results. A later change of preferences leaves each closed year as it was on December 31.
* The list grants no extra fitness, influence, money or playing advantage. The organization’s existing tier boards remain independent.

### Validation

The opt-in format is 72. Restore validates the original court ledger first. It then verifies each personal choice against a preceding settled receipt, the actual role, chronological order, content and private evidence. An old campaign without choices keeps its existing format. The owner index includes private sporting records and the earlier private symbol register.

Run the persistence test filter `FullyQualifiedName~SportingFavourites` and the solution tests. Paired seeds 11, 99 and 2026 compare cup offers, players, scores, regular fixtures and costs. Checks include past-season preservation, note revision, withdrawal, compressed saves, rejection of foreign or false sources, edited notes, altered access and version changes.

The native route `tools/qa/phase8_sporting_favourites_route.gd` inherits the two supervised classes, cancelled reservation and local cup. It selects a placement-game teammate, writes a personal memory, reloads, follows the annual result and journal entry back to the game, removes the favourite and reloads again. The test uses an isolated random profile, the existing production scene and the existing Godot .NET QA environment.

### Scope

The records concern simulated local football players and municipal instructors. No real identities, professional line-ups or biographies have been invented. A future professional player register would need its own stable IDs and dated appearances.

### Observed in the isolated worktree

Godot 4.7.2 .NET passed the route in English at 1920×1080 with pointer activation and Russian at 1280×720 with keyboard activation. Both campaigns preserved the placement match and its transactions. The first run exposed an owner-index omission that stopped the notebook link opening a private entry. The corrected owner index was exercised through the biography, result, yearbook, reloading and removal. Local visual evidence includes `12-sports-book.png`, `13-annual.png` and `14-memory.png` in each language.

The final solution build had zero warnings and zero errors. All 411 simulation and 676 persistence tests passed.
