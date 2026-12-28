# V422 · Who has permission to book the room?

P8-047 scoped acceptance. P8-043 and P8-046 remain partial. See also [the six event jobs](PHASE_8_EVENT_TEAM.md) and [volunteer continuity](PHASE_8_VOLUNTEER_CONTINUITY.md).

The selected group can authorize a named non-chair volunteer to book one programme date the next day. Expected attendance, scale and cost come from the usual preview. The volunteer must have the relevant skill or completed work of that kind. The simulator checks membership, age, capacity, availability, trust in both directions, the chair and unresolved political decisions. The player's character cannot be assigned. The instruction does not transfer office, allow withdrawals or touch restricted funds.

## Execution

* July 1. North Stand has two available volunteers. The open evening on July 7 needs four. Aida accepts an instruction for up to 52.50 ordinary units. No payment is made on signing.
* July 2. With explicit permission, she books the smaller event for 35. The booking goes through the ordinary community writer and treasury. Four stories enter the July 7 outcome. The strict instruction produces no booking or debit. Spending down to 5 before execution, withdrawing trust, or making a direct booking first prevents the delegated payment. A local-only order can also succeed under its original terms after switching to a personal career.
* One reply takes one hour, including an unsuccessful attempt. Two replies plus a two-hour event shift use all four hours in a rolling week, whichever is signed first. A third instruction is unavailable until sufficient time has passed. A separate same-day or duplicate order cannot be inserted via a stale quote.
* The introduction lists a proposed date and the funded programme without the private ceiling. A personal career cannot sign the order. The group receipt binds the approved date, actual date, price and payment. The first native pass showed an unrelated July 8 draft above the July 7 booking. The corrected receipt has its own planning link and return path.
* Optional format 268 ties the order, named parties, scope, next-day answer and any exact ordinary payment together. The test changes the amount, worker, fallback, outcome, reply type and version, and removes the order. The loader rejects each copy.

## Reproduction

Run Programme_order tests with TERRACE_QA_PRIORITIES_OUT set to a fresh absolute folder. Pass order.json using TERRACE_QA_CAREER_SLOT to phase8_programme_order.gd with --capacity, with and without --local. Use public.json without those flags to follow the same group as a supporter. The test activates visible controls, keeps the source slot unchanged, reloads the instruction and inspects the actual outcome.

Local evidence under Local-TERRACE/p8. The 1050 run found the visual issue. See step1051, sim1051, orders1051, booking1051 and studio1051 for the corrected build. The seven order tests are included in the wider regression set. The goal here is time-limited. Organization history without a dated source still has no verified founding year.
