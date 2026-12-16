# Phase 8 · museum register and the headquarters case

P8-360 and P8-361. The group can search the objects it owns by inventory number, title, acquisition date, place and fixture. The register combines its existing shelf and year controls with object type, ticket origin, condition and location. Unassessed event souvenirs stay separate from graded objects. Donor names and personal receipts are outside the search index. The displayed number is a convenience prefix. Actions resolve the full object ID.

One small object can occupy the case in an active, fully fitted rented room. The selected association can place its own ticket gift or earned event souvenir there, inspect it from the room and front desk, and return it to museum storage. The existing public exhibition and the case exclude each other. The owner, member's attendance evidence, cashbooks and object ID stay the same. Banners keep their own wall, maintenance and matchday rules.

The case uses group-restricted history entries with the original acquisition, tenancy and paid fit-out. A return also identifies the specific placement. Ending a lease, losing a room for arrears or dissolving the group releases the case. A fresh lease starts empty. A save with case history requires format 63 so older builds cannot ignore the physical location. Earlier saves without case activity keep their previous format. On load the chronology is checked against actual purchases, accessions, endings and exhibition records.

## Evidence on the isolated campaign branch

- Build with no warnings. Full solution tests passed with 406 simulation and 582 persistence tests, including wrong owner, missing fit-out, stale tenancy, forged source, conflicting exhibits, compressed saves, same-day moves, loss and re-rental.
- Native Godot 4.7.2 Mono, fresh slots. Run `tools/qa/phase8_ticket_gift_route.gd` with `--hq-case`, `--qa-draw` and the language and size options after the Godot argument separator. RU pointer 1280×720 and EN keyboard 1920×1080 passed. Search uses the native edit and selector signals. The route buys and uses a ticket, donates it, rents and fits a room, checks the register, opens the case receipt and HQ link, reloads, removes the same object and exhibits it. Both routes checked that no private balance changed. The original gift route also passed in RU without the case flag.
- Local captures under `Local-TERRACE/ruCase1` and `Local-TERRACE/enCase1` include the register, case, headquarters and exhibition. Native checks use dummy audio. No audio acceptance is implied.

This pass covers a single small-object case. An acquisition wishlist is separate from the current inventory and the exhibition draft.
