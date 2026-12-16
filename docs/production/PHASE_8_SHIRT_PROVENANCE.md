# P8-353 and P8-358 · Match shirt provenance

## Playable scope

Personal career → attend a match on a paid individual admission → Ticket auction → Shirts. A booking, cancelled order, group outing or written keepsake alone does not qualify. The Shirts journal tab also opens the rack. Each fixture has one serial per seller claim. A selector changes matches when the supporter has several stamps. An item in the personal collection opens its exact ticket and serial. The shelf is paged three at a time and can show items lacking supporting records.

The fictional Turnstile dealer advertises replicas, player issues, match-worn shirts, prototypes and period originals. A diagram carries the advertised season, number and club colours. A separate photograph illustrates the ground. The attendance record establishes a link to the match. It cannot certify a shirt. The maker code, wear and asking price are fixed independently of the player's next action. The supplier register is a deterministic fictional ledger keyed by serial. Its distribution varies by stock type. A charge never rerolls the result.

* Search before buying. The personal account pays three units and the diary spends an hour even if no record survives. A conflicting retail invoice withdraws an unsold claim. An equipment issue alone leaves a match-worn claim open.
* Buy first. The supporter pays the quoted amount and spends an hour. No evidence arrives with title. Later research may contradict the seller and leaves ownership and the original debit intact. There is no buyback.
* The guide uses documented batches, condition, age, a close match and the latest completed charity sale of the original ticket. An unsuccessful reserve can lower the guide. Neither the guide nor a purported vintage season gives the buyer any income. Selling or donating the ticket leaves the shirt in the personal collection.
* Both actions have a cancellable review and reject changed dates, balances, hours, previous actions, unavailable shops, inactive careers and invalid identities. Private diary links open the exact object and cashbook posting. Group funds, charity receipts, museum custody and personal debits remain separate.

## Persistence and boundaries

The optional version 79 ledger records the physical piece, supporter, ticket, date, charge and private event on each action. Only a paid search records a source sheet. Validation recomputes the original stock, source, debit, action order, available wallet balance and private match links, including the original passport stamp. Browsing an older career leaves its bytes unchanged.

This is specialist shirt stock. The prior ticket charity and museum flows remain ticket-specific. Shirt exchange, resale, donation, inheritance, museum display, wishlists and broader types remain outside this slice of SPEC 351–365. The supplier archive is generated in game. It does not identify any real athlete, assert a historical kit design or provide a real-world appraisal.

## Verification on the isolated 0b348b3 base

`dotnet build Terrace.sln --no-restore -m:1` succeeded without warnings or errors. The following serial selection passed 255 tests, including six new shirt cases. It covers the actual weekly time budget, an away fare competing for savings, abandoned or stale reviews, repeat charges, supported and contradictory records, an issued shirt without evidence of use, successful and failed ticket auctions, a museum transfer, plain and compressed restoration and edited receipts.

```sh
dotnet test Terrace.sln --no-build -m:1 --filter "FullyQualifiedName~PersonalCareerPersistenceTests|FullyQualifiedName~CampaignFormatGuardTests|FullyQualifiedName~WorkshopGoods|FullyQualifiedName~Ticket"
```

Godot 4.7.2 Mono, OpenGL compatibility renderer, local 110-member art catalog. Each run of `tools/qa/phase8_shirt_route.gd` creates a fresh custom profile. English pointer 1920×1080 and Russian keyboard 1280×720 passed. A first Russian review revealed a date wrapping character by character. The corrected heading has an explicit wrapping rule and the route checks its occupied height.

The default pilot admission opened the dealer after 10 July 2026. A cancelled purchase left the save unchanged by the shop. The 2016 claim E8E5B2E9 conflicted with a 2026 retail invoice. The seller withdrew it. For C358799C the search returned no surviving ledger. The supporter bought it anyway. The wallet recorded two fees of 3 and a purchase of 23. Both history links led to the exact cashbook receipts. The ticket later sold for 16. The shirt guide moved from 2–12 to 5–15. After reload the unresolved collection filter reopened C358799C and all three receipts remained unchanged. Reproducible captures include `03-contradiction.png`, `05-inconclusive.png`, `06b-debit.png` and `08-reloaded.png` when `TERRACE_CAPTURE_DIR` is set.

Two existing native routes also passed on fresh 1280×720 profiles. `phase8_ticket_gift_route.gd` covered the English donor, archive, museum, exhibition and fixture. `phase8_ticket_charity_route.gd --keyboard --high` covered the Russian unsold and relisting path. The native shirt run used a single match and one owned item. Multiple pages of owned shirts and very long collection histories still merit separate runtime coverage.

## Transfer to the Turnstile dealer · v84

The second-hand table operates on Wednesday and Saturday, one appointment a day. It buys from a local owner who presents both the purchase and the archive trace, starting the day after acquisition. A contradicted claim is refused. An inconclusive piece can sell at a discount. No second buyer or second inventory entry is created. The transfer consumes one available hour and pays the private account. The linked search, purchase, auction evidence where available, transfer and credit survive reload. A previous owner may read those records but cannot sell or buy the same issue again.

The table starts with 14 and earns 8 the day after a completed home club game, plus a third of each primary shirt price rounded down from the following day. It pays up to 4 a month for the pitch, without borrowing during closure. Earlier purchases reduce the reserve. A shortfall blocks a bid. The independent book is reconstructed from dated evidence. These are pilot simulation values. There is no real marketplace.

Run the two `Resale_` checks and the combined `Overlap84_` checks. For native reproduction use `tools/qa/phase8_shirt_route.gd` with `--sell` in English at 1920×1080 and add `--keyboard` in Russian at 1280×720. The scripted seller sees the table closed on Thursday 23 July. On Saturday 25 July the worn claim acquired for 23 returns 4. Check the original receipt and personal income after loading. Require both `GODOT RESALE PASS` and `GODOT SHIRT PROVENANCE PASS`, including 09-offer, 10-title and 11-credit.

Remaining cases include third-party sales, restocking the same issue, storage costs, inheritance and museum custody for a shirt. This table is one independent buyer. It is not a full district business lifecycle.
