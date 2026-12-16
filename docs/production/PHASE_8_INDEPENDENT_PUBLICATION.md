# Phase 8 · Independent printed publication

## Scope and dependencies

The existing personal Press desk verifies the byline, earned stamp, actual result, editing time, payment, post, correction and any independent witness letter. The group fanzine draws money from the collective and distributes issues on a group visit. Both retain their rules. This path connects an author's own shared report to a small home-based independent zine at a rented stall. It adds one of the requested business categories.

| Requirement | Evidence in this block | Remaining scope |
| --- | --- | --- |
| P8-381, 382 | Personal proprietor, home desk, setup capital, local printer and stall, limited print publication | Printing services, photography studio, merchandise and memorabilia businesses |
| P8-383, 384 | Three printer quotes, earned repeat terms, stall rent, dated fulfilment, regional cost and income indices, home and away fixture traffic, demand, stock, till and reputation | Broader event demand, continuing rent and credit terms |
| P8-385, 386 | No new workshop orders | Merchandise revisions, product types and production |
| P8-387, 388 | One finite run per source report, paid production lead time, unsold stock, a timed markdown, write-off and closure | Preorders, customer cancellation, refunds and ongoing product lines |
| P8-389, 390 | Signed source, private order and prepaid supplier receipts | Collaborations, agreements, approval and revenue sharing |
| P8-391, 392 | Distinct balances, manual transfers, bounded audience, effort, re-investment, matched five-season trials | Wider economy and other business strategies |
| P8-393 | Explicit closure with settlement, lost committed stock, surviving order history. A new qualifying report can reopen the desk with setup due again. | Liabilities beyond prepaid orders, restructuring, ownership transfer and succession |
| P8-394 | No product templates, imported marks, payments or exports added. Existing signed copy is shown locally. | Commercial eligibility of future templates and user content remains unverified |

## Play and accounting

In **Personal career → Press** attend a match, draft a signed report, publish it and share it. The next morning the author can quote a run at **My own zine**. No post, no order. No automatic letter or customer is awarded. The commission fee remains a one-time separate transaction. The original observation, attached correction and verified result stay in Press.

- Choose 8, 20 or 40 copies at a cover price of 2, 3 or 4 simulated units. The quote shows setup, printer, stall, expected sales, break-even, cash required from the owner, two candidate sale dates and a possible household shortfall when that forecast exists.
- A two-hour order locks one report for life. The report expires 28 days after the match. The next order requires a different story and at least 14 days since the previous order. Recently sold copies saturate demand. Only distinct witnesses who wrote in during the last 90 days contribute to the reader signal. Good sell-through cannot manufacture that signal.
- On opening, the home desk costs 4 base units. Each local print order costs 2 plus 0.85 per copy, and the prepaid stall and handling cost 2 plus 0.10 per copy. Material and transport multipliers apply. Any existing till balance pays first. Only the shortfall is debited from the proprietor. Group funds are never authorized. Orders with insufficient personal time or funds fail before recording.
- The default copy shop takes two days or four for a 40-copy batch. High material costs add a day. On delivery, stock is offered automatically. Remaining copies go on sale once more six days later. The owner may spend an hour reducing a price above 2 by one unit between stalls. The second sale records and recycles the remainder. These dated steps also run in organization mode.
- Buyer interest reflects the desk, earned correspondence, local income, fixture dates, cover price, age, reputation and recent saturation. The bounded swing comes from the authoritative report result ID, independent of price or quantity. Reloading does not reroll it.
- Gross proceeds stay in the till for a later order. The owner can draw settled funds or confirm closure. Closing early writes off the committed batch or remaining stock without a refund. The full balance is transferred exactly once. The dated private ledger links back to the original and the corresponding personal transfers. The diary, personal timeline, daily hour budget and busy workweek include the effort.

The optional ledger lives under `PersonalCareer.Press.Publication`. The local copy shop alone requires format 62. Selecting another printer without ordering adds no saved state. Placing an alternate order requires format 66. Other features can independently require later formats. [Core rules](../../src/Terrace.Core/IndependentPublication.cs) derive the journal rows. [Validation](../../src/Terrace.Persistence/JsonCampaignStore.IndependentPrinting.cs) replays the journal after loading the regional economy and checks authoritative signed sources, dates, order, stock, cash, exact transfers, history IDs and private visibility. It rejects missed settlements, fabricated or duplicated payouts, forged quantities and incompatible versions. Local toy-market numbers are game balance assumptions.

## Measured balance

These are deterministic tests of the pilot world on this branch. A paid, shared home report with one witness yielded 24 on an 8 × 3 run costing 15.60. The same reporter's 40 × 4 order with a later markdown sold two copies for 8 total, leaving 38 recycled and a net loss of 38. Following the depot disruption moved the 8-copy quote from 15.60 to 20.20 with three days to delivery instead of two. This comparison also advances the fixture calendar.

In the first five-year trials the small batch sold 240 of 240 on both seeds. After limiting reputation by witnessed correspondence and counting recent sales, the same full-time reporter used the first available lawful travel offer, rested below 78 health when possible, filed an eligible column after each attended match, shared it and ordered the following day if eligible. Each row below is a fresh campaign. The owner kept the proceeds in the business, never marked down and settled at five years. Weekly employment paid 13,572 in every arm. Net here is strictly sales minus publication costs. Reporting fees, travel, wages and household bills remain separate.

| Seed | Run × price | Orders / reports | Copies sold | Recycled | Costs | Sales | Net |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 99 | 8 × 3 | 30 / 30 | 228 | 12 | 352 | 684 | +332 |
| 2026 | 8 × 3 | 30 / 30 | 217 | 23 | 352 | 651 | +299 |
| 99 | 20 × 2 | 30 / 30 | 297 | 303 | 694 | 594 | −100 |
| 2026 | 20 × 2 | 30 / 30 | 286 | 314 | 694 | 572 | −122 |
| 99 | 40 × 4 | 29 / 30 | 32 | 1,128 | 1,222 | 128 | −1,094 |
| 2026 | 40 × 4 | 30 / 30 | 29 | 1,171 | 1,264 | 116 | −1,148 |

One large run on seed 99 failed the personal capital gate. Small runs were consistently preferable for this low-reach reporter. The large batch has severe downside here. These six trajectories do not establish that all sizes have a viable audience across regions. They do show that sales can fail and a small operation can supplement wages. Larger runs, higher readership and other professions still need wider tuning.

## Reproduction

```sh
dotnet test tests/Terrace.Persistence.Tests -m:1 --filter "FullyQualifiedName~IndependentPress" --logger "console;verbosity=detailed"
dotnet test tests/Terrace.Persistence.Tests -m:1 --filter "FullyQualifiedName~PersonalCareerPersistenceTests|FullyQualifiedName~CampaignFormatGuardTests|FullyQualifiedName~FanzinePersistenceTests|FullyQualifiedName~FanzineReadershipTests|FullyQualifiedName~RegionalEconomyPersistenceTests"
dotnet build src/Terrace.Client -m:1
TERRACE_CAPTURE_DIR="$OUT" TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility --resolution 1280x720 --audio-driver Dummy --script "$PWD/tools/qa/phase8_publication_route.gd" --quit-after 6800 -- --language=en --qa-draw
```

At the original checkpoint, all 11 publication cases passed, also included in the 139 passing focused regression cases. Client build had zero warnings and errors. The pre-existing `phase8_press_route.gd` passed in English through the witness, original fee, correction, annual review, public paper and result archive.

Native Godot 4.7.2 .NET, Intel macOS, isolated default pilot, Aida Karimova. The EN 1280×720 pointer route sold eight for 24, withdrew once, closed, and reloaded. For the RU 1600×900 keyboard route change resolution and use `--language=ru --qa-draw --overstock --keyboard`. It sold three copies for 10 after a markdown, recycled 37, closed and transferred the remaining funds. The automated comparison above uses Mikhail as the reporter. Both native routes verify the precise owner debit in the ledger and timeline, the report link and the absence of another draw or reprint after reload. Local screenshots cover estimate, delivery, ledger, closure and personal history. No public media or artwork is distributed.

## Supplier choice · P8-383, 384, 388 and 392

In the existing personal Press desk the printer list compares total cost and first sale date for the selected run. The signed dispatch, cover, readership and result stay fixed when comparing offers. All routes prepay on order. Delivery dates determine the fixture traffic and freshness at the two stalls. Later price changes cannot reprice paid contracts.

- The original copy shop keeps its existing charges and dates. It is the fallback for every earlier order.
- Express handles up to 20 copies. The printing fee is 2 plus 1 per copy at local materials rates, plus 1.5 at transport rates. Delivery takes one day, or two if transport exceeds 1.30.
- The co-op pools orders. Its fee is 4.5 plus 0.4 per copy at materials rates, plus 1.5 at transport rates. Delivery takes five days. Materials above 1.15 add one day and transport above 1.15 adds two. With the pilot disruption the 40-copy total rises from 32 to 41.87 and the lead grows to eight days.
- Delivery at the same alternate printer in the previous 90 days earns a repeat fee reduction of 1 transport unit for express or 2 materials units for the co-op. A quote, a different supplier or a first order closed before delivery earns nothing. A qualifying order links the actual earlier opening receipt in private history. The benefit never compounds.

Each alternate order stores only its printer, prior receipt if earned and discount on the original journal row. The load check reconstructs terms from dated rates and preceding deliveries, including for a closed publication. It rejects forged discounts, receipt IDs, invented suppliers, altered format pins and contracts attached to sale rows. The original shop omits the extension. A synthetic Mikhail pilot saved with commit `9f07ce2` after a 40 × 4 order and markdown still rewrote byte-for-byte identically (SHA-256 `063117be4cce8748ce5d7927f1a69f03fded60edf36d29c729cd3867ee46bf5c`). Advancing nine days produced four rows, cost 46, revenue 8 and 38 recycled copies.

### Matched supplier trials

Use the same commands and reporters above. All alternate five-year routes produced 30 orders from 30 reports and 25 earned discounts. Each receipt was checked for the 90-day limit. Returning after the season break incurred the full charge.

| Seed | Printer | Run × price | Sold | Recycled | Costs | Sales | Net | Original shop net |
| ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 99 | Express | 8 × 3 | 228 | 12 | 408 | 684 | +276 | +332 |
| 2026 | Express | 8 × 3 | 217 | 23 | 408 | 651 | +243 | +299 |
| 99 | Co-op | 20 × 2 | 173 | 427 | 494 | 346 | −148 | −100 |
| 2026 | Co-op | 20 × 2 | 169 | 431 | 494 | 338 | −156 | −122 |
| 99 | Co-op | 40 × 4 | 17 | 1,183 | 794 | 68 | −726 | −1,094 |
| 2026 | Co-op | 40 × 4 | 17 | 1,183 | 794 | 68 | −726 | −1,148 |

The co-op cut costs for both larger batches. On 20 copies the lost sales exceeded the fee savings. On 40 copies the co-op reduced the loss and could fund one order the original shop missed on seed 99. These fixed strategies remain poor for a low-reach reporter. No new business category or independent supplier solvency simulation is implied.

For a single 20 × 3 run after Mikhail's first home report, the original shop earned 6 and express earned 1.50 if ordered at the first opportunity. Waiting two extra days missed the original shop's home traffic window. That shop lost 12, while express still earned 1.50. These matched closures use the same result and pricing. Neither supplier consistently won.

The expanded client build passed without warnings. All 22 publication tests and 150 focused regression tests passed (the latter include the former). Repeat the native route with the following options after the Godot argument separator. The harness selects actual OptionButton items through their signals. It uses pointer or keyboard input for actions, saves and reloads the issued contract, and checks its localized printer receipt.

| Language and window | Options | First order expense | Final sales | Stock written off |
| --- | --- | ---: | ---: | ---: |
| EN 1280×720 | `--language=en --qa-draw` | 15.60 | 24 | 0 |
| EN 1280×720 | `--language=en --qa-draw --express` | 18.30 | 24 | 0 |
| RU 1600×900 | `--language=ru --qa-draw --keyboard --overstock --co-op` | 32 | 10 | 37 |

The express route first verifies that 40 copies disables ordering. The co-op route includes an actual markdown. Local captures cover the quote, delivery, issue account, closure and history on each run.

The integrated check also covers the small co-op run in Russian at 1600×900. The opening sale on 16 July sold four at three apiece. A first version of the observer incorrectly assumed immediate settlement. The revised check requires the four outstanding copies, locked proceeds and a second load before 22 July. Two more copies sold and two were written off. Final receipts of 18 less the original 16 left 2. The large co-op run lost 22 against 36 at the local shop. Both sizes and the express route include a return from career history to the correct capital transfer and report.

## Joint issue from the stand

An artist who attends the actual fixture, signs a report and posts it can opt into a collaboration after the first letters. The client must have staged the exact accepted first revision with its paid collaborator present and achieved a complete display. A different revision, incomplete production or a missing co-author closes this offer. The preview, active issue and receipt reuse the cells of the staged design. Later edits cannot repaint the record.

The returning crew add at most three to opening demand, with no free sales. One quarter of actual gross receipts (including markdown sales) goes to the co-author on each sale, before the owner can withdraw their balance. The owner still funds printing and stall hire and bears the loss on unsold copies. The break-even forecast and net result include the split. Original orders remain available on their existing terms. Saves require v71 only when joint receipts exist. Replay checks the brief, live performance, quoted reach, stock and each payment in sequence.

Four JointCoverTests cover the three suppliers, actual money movements, missing display, repeated withdrawals and corrupted provenance. In the native phase8_joint_cover_route (RU 1280×720 and EN 1920×1080), Yuri accepted a shared brief, revised it, bought a personal ticket, and watched the group present it. The article and next-day order survived reload. Eight copies at 3 yielded 24, of which Aida received 6. The owner withdrew 18 once, leaving a 2.40 margin over the original cost of 15.60. The 720p build caught a narrow credit wrapping vertically. The test now checks the measured label. A separate ordinary co-op order still sold six and recycled two. This collaboration does not implement staff payroll, circulation territories or general artwork licensing.
