# V345 · What the new ruling changes for tickets already paid for

The existing fixture evaluator now checks the booking's information against subsequent announcements, binding decisions and admission concessions. Same-day receipts use their order in history. A later notice with unchanged scope cannot take credit for the prior change. Only the controlling association gets its outstanding group bookings. The change opens the corresponding paid fixture or the source decision. Cancelled or delivered orders leave the queue. Registration, voluntary abstention, blocked travel and suspended international licensing remain separate.

In the 22 July case, an adopted replacement regulation takes effect on 5 August. A previously booked 21 August train cost 90. Leave the two supporters unregistered and both miss admission. Sponsor two credentials for 16 and both attend. Cancel early and recover 45 under the existing contract. The original transaction stays in place. Home work cannot be cancelled like a train booking. Individual tickets keep their own [dated refund system](PHASE_8_HOME_ACCESS.md).

## Duration and change

Reproduce the study with `dotnet run --project tools/qa/Terrace.AccessStudy -c Release -- <unused-directory>`. The controlled arm holds facts fixed except the filing of the first attendance report, uses seeds 0–511 per climate and repeats the draw. Each climate showed all seven rulings. Counts below are campaigns out of 512. Continuous means no suspension or repeal, even if the scope changed. These are calibration results, not estimates of real law.

| Climate | Continuous 5 y | 25 y | 50 y | 100 y | Retain only 100 y | Restored after repeal by 100 y | First ruling changed by report |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Deliberate | 457 | 389 | 328 | 223 | 34 | 22 | 20 |
| Standard | 368 | 153 | 55 | 5 | 0 | 176 | 29 |
| Volatile | 254 | 17 | 0 | 0 | 0 | 435 | 30 |

The live arm used seed 99, an actual failed admission, paid ledger and submission. At 25 years the scopes were Ground, DomesticLeague and Repealed respectively. At year 100 there were 33, 26 and 44 implemented decisions. All 15 checkpoints at years 5, 10, 25, 50 and 100 roundtripped to identical saved bytes and agreed on the next day. AccessStudy output access795 ran on the prior restored checkpoint. The new booking query changes no draw.

## Acceptance

- Clean build 796. Simulation 425 and focused persistence 28 passed (gate797). The first test incorrectly asked for credentials before transfer. It now asserts that refusal and then waits until registration opens.
- Four native studio796 routes on Russian 1280×720 and English 1920×1080. Each opened a specific dated trip, registered or cancelled, compared the ledger to its initial value, checked the original payment ID and reloaded.
- Previous 959f3b97 universal build passed two Intel Mac save and reload checks. This is separate from the current source, historical Russian competition mapping, ARM execution and commercial clearance.
