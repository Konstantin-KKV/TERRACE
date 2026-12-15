# Phase 7.2 · Economic scenarios

Section 14 uses 20 cases in [Phase72EconomyTests](../../tests/Terrace.Persistence.Tests/Phase72EconomyTests.cs). The pilot cases use real command handlers, ledger entries, calendar advancement and compressed saves. The roster fixtures isolate payer counts. The existing `AssociationPressureTests` also exercise actual walkouts, dissolution and revival.

| Exposure | Observed result and boundary |
|---|---|
| Income loss, membership decline | With 18 in cash, two payers yield 20 in dues or 12 during disruption. One yields 10 or 6. Only the two-payer cases can print a 30-unit issue. |
| Maintenance shock | An injected one-unit emergency expense leaves 14 against rent of 15. The group receives an at-risk forecast, loses the room and forfeits its deposit. No autonomous maintenance incident was found. |
| Relocation | Paying the last 15 and voluntarily moving to an informal address returns 120 once. After the waiting period this group can rent again without its old improvements. The evicted group cannot yet afford it. City relocation remains uncovered. |
| Temporary closure | A 35-unit borrowed room is available for one evening and expires without rent or refund. No independent venue shutdown and reopening was found. |
| Regional and travel prices | Rail rises from 90 to 135 and a new banner costs 100. At 209 cash the group can book rail outright. Paying 120 for mutual aid leaves 89 against the discounted 90 fare. At 210 both fit. An existing booking keeps its price. |
| Fundraising, failed appeals | Zero eligible donors block a collection. Two voters raise 30, short of a 60-unit drive. Day 27 remains locked and day 28 permits the second 30. Changing purpose cannot reset the clock. Collections use fixed rates. There is no separate donor refusal roll. |
| Community projects | Fully financing the drive still leaves two participants for three places. The effort fails without reimbursement. Restricted spending contributes zero to ordinary annual work. The completed cash-funded evening contributes 35. |
| Materials, publications | With one unit less than the combined quote, buying either the home display or a print run blocks the other across reload. Reprinting immediately is refused. |
| Merchandise | No standalone inventory and sales loop was found. Print runs and collectibles have separate coverage. |
| Constrained personal finances | In live pilot mode the employed trainee pays 10. After unemployment and study the share is waived. The forecast, wallet, group receipt and restricted balance reconcile after switching modes and reloading. |

With two days' notice, the old rail fare returns 45 once. One day gives zero and the resolved trip cannot be cancelled. Reload rejects a forged 46-unit receipt. Cancellation and pending bookings cannot inflate the annual work figure. Rejected spending commands preserve cash, fund balances and movement counts, transaction and history counts, and the identifier sequence.

## Reproduce

Run from the repository root with .NET 8.

```sh
dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~Phase72EconomyTests
```

In an isolated source snapshot, 20/20 passed. A combined run passed 69/69 with regional economy and purchasing power, headquarters, association pressure, community events, branch finance, fanzines and readership, operating costs and season office tests. The full persistence suite on that snapshot passed 384/384. The counts overlap. These are deterministic simulator checks. Human understanding of forecasts and long-term balance require separate evidence.

### Integrated correction

The first automated balanced policy requested gifts every June, regardless of programme funding. Seed 99 collected 20,280 and spent 6,545 from this source in 50 years, leaving 13,735 unavailable for general use. This was an incentive and planning error despite a correct ledger. The existing cooldown still applies across purposes. Once it expires, the same purpose can ask again when its open donated balance is below the higher of its last twelve months of actual programme spending and its largest single order. A last contribution can overshoot that need. Historical balances remain intact. Off-purpose transfers cannot raise the annual target.

The reserve calculation now adds card renewal and unpaid outgoing obligations due within a year to the higher of ordinary programme spending over a rolling year and twelve dues calls. Another six calls provide the pause margin. A booked trip is counted on settlement, never as an unpaid liability. Rent and branches keep collections open. A stable low-spending budget can still cycle when it buys materials over several seasons. The budget tooltip shows both thresholds and the two inputs. The integrated suite includes three additional office tests including repeated appeals after the cooldown and reopening after a genuine purchase.
