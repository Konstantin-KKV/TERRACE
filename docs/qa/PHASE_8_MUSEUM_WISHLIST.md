# Phase 8 · museum ticket wishlist

P8-360. In group mode, open Museum → Register → Ticket wishlist. The museum can keep up to three active targets from its own club's fixtures, starting 42 days before kickoff. A new search can begin until the day before the collection deadline. The museum accepts a matching gift through day 14 after the fixture, inclusive. These are pilot balance choices. Ending a request is final for that fixture.

Only an actual member gift with the right receiving organization, fixture ID and timely accession closes the search successfully. The register opens that object's record and the underlying request. A late donation is still an accession, while the collecting deadline remains missed. The group cannot see an individual's private order, travel plans or available tickets through the list. There are no new purchase, approval or payment actions.

Requests and withdrawals are association-only entries in the existing history format. Their replay follows record order on the same day. The loader checks chronology, fixture, club, uniqueness, request capacity, recipient visibility, prior gifts and the exact opening record on withdrawal. No new save fields or version. Closed and disbanded requests retain their dates and never create inventory.

## Verification

- Five new tests cover eligibility, access, capacity, competing fixtures, exact deadline and late donations, preventing retroactive claims, valid and corrupted save history. Solution tests on the isolated worktree passed with 406 simulation and 587 persistence tests.
- Godot 4.7.2 Mono, `tools/qa/phase8_ticket_gift_route.gd` with `--wishlist` and `--qa-draw`. In a clean slot, the museum marked both July meetings between Red Stars and White Borough. Aida used the July 10 ticket and donated it on July 15. The July 24 target expired after August 7. A save on August 12 retained exactly one donation, two distinct outcomes and the archive link to the original object. Tests use native pointer or keyboard button events and the selector's native selection signal.
- Corrected an early test that loaded the last July save without saving the August state. A separate simultaneous-window run missed one pointer activation at gift review. The completed isolated run started in a fresh slot. Use separate runs for input checks.
- Current scope is group ticket collecting. No solicitation, external messaging, automatic gifts, wishlists for arbitrary goods or personal buying agents.

Final RU pointer 1280×720 and EN keyboard 1920×1080 runs passed on the rebuilt client. Local evidence is in `Local-TERRACE/ruWish6` and `Local-TERRACE/enWish6`. The item link on the HQ front also uses its match or accession photograph while the object is in storage. The former leader portrait could suggest a donor identity.
