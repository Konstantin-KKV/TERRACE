# V469 · The clipping and the table

P8-068 · 49e25256

A negative test on July 10 reproduced publication of an altered 99-99 headline in the ordinary chronicle. The newspaper now checks the public record's date, match ID, sides in order and issued score for both a pinned clipping and the latest edition. An invalid cutting is withheld. The raw campaign history is never rewritten.

- A song and a display need their own dated outcomes and the same public fixture receipt. Restricting that score withdraws those two cuttings but leaves an independent reading available. A community project needs its own organizer and outcome.
- Ownership, clearance, dated policy announcements, hearings, rulings and implementation are matched to the correct stage. Ordinary announcements still use the public history entry as their source. No additional event generator or save fields.
- A league score links the actual table by fixture membership. A friendly or cup outside a league has no such link. The headline still leads back to the original archive record.

## Verification

The build was clean. All 433 simulation tests passed, including altered score, reversed IDs, wrong date and category, unreleased, hidden and unresolved sources and positive project controls. The 13 focused storage cases covered the two editors, public credit and staged policies. The broader filtered regression passed 262 storage tests in 3m37s. The focused set overlaps that run.

Four native Godot runs of phase8_league_paper.gd used RU 1280×720 and EN 1920×1080 with the old V316 newsroom slot (news719) and a newly written slot (news1226). Each had 18 rounds on 30 December 2028. The first Gantwick Towpath report (1-2 against Quay Works) and the alternate Bram Rovers lead followed distinct story IDs, returned to the score and opened the exact Canal League 2026 season. The first UI assertion missed the link's trailing arrow. It now strips only that suffix. Evidence in studio1225 and studio1226, frames 01–05.

Baseline fb10e610 restored independently with 431 simulation and 2616 persistence tests. Bundle, movies and gallery checksums passed. Universal build mac.9J9M2I ran two save/reload cycles on Intel. The new cutting changes postdate that export.
