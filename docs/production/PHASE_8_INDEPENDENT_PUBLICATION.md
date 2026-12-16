# Phase 8 · Independent printed publication

## Scope and dependencies

The existing personal Press desk verifies the byline, earned stamp, actual result, editing time, payment, post, correction and any independent witness letter. The group fanzine draws money from the collective and distributes issues on a group visit. Both retain their rules. This path connects an author's own shared report to a small home-based independent zine at a rented stall. It adds one of the requested business categories.

| Requirement | Evidence in this block | Remaining scope |
| --- | --- | --- |
| P8-381, 382 | Personal proprietor, home desk, setup capital, local printer and stall, limited print publication | Printing services, photography studio, merchandise and memorabilia businesses |
| P8-383, 384 | Printer and stall quotes, dated fulfilment, regional cost and income indices, home and away fixture traffic, demand, stock, till and reputation | Supplier alternatives, broader event demand, continuing rent and credit terms |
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
- Production takes two days or four for a 40-copy batch. High material costs add a day. On delivery, stock is offered automatically. Remaining copies go on sale once more six days later. The owner may spend an hour reducing a price above 2 by one unit between stalls. The second sale records and recycles the remainder. These dated steps also run in organization mode.
- Buyer interest reflects the desk, earned correspondence, local income, fixture dates, cover price, age, reputation and recent saturation. The bounded swing comes from the authoritative report result ID, independent of price or quantity. Reloading does not reroll it.
- Gross proceeds stay in the till for a later order. The owner can draw settled funds or confirm closure. Closing early writes off the committed batch or remaining stock without a refund. The full balance is transferred exactly once. The dated private ledger links back to the original and the corresponding personal transfers. The diary, personal timeline, daily hour budget and busy workweek include the effort.

The optional ledger lives under `PersonalCareer.Press.Publication`. Only participation requires format 62. Existing saves without orders retain their earlier format. [Core rules](../../src/Terrace.Core/IndependentPublication.cs) derive the journal rows. [Validation](../../src/Terrace.Persistence/JsonCampaignStore.IndependentPrinting.cs) replays the journal after loading the regional economy and checks authoritative signed sources, dates, order, stock, cash, exact transfers, history IDs and private visibility. It rejects missed settlements, fabricated or duplicated payouts, forged quantities and incompatible versions. Local toy-market numbers are game balance assumptions.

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

All 11 publication cases passed, also included in the 139 passing focused regression cases. Client build had zero warnings and errors. The pre-existing `phase8_press_route.gd` passed in English through the witness, original fee, correction, annual review, public paper and result archive.

Native Godot 4.7.2 .NET, Intel macOS, isolated default pilot, Aida Karimova. The EN 1280×720 pointer route sold eight for 24, withdrew once, closed, and reloaded. For the RU 1600×900 keyboard route change resolution and use `--language=ru --qa-draw --overstock --keyboard`. It sold three copies for 10 after a markdown, recycled 37, closed and transferred the remaining funds. The automated comparison above uses Mikhail as the reporter. Both native routes verify the precise owner debit in the ledger and timeline, the report link and the absence of another draw or reprint after reload. Local screenshots cover estimate, delivery, ledger, closure and personal history. No public media or artwork is distributed.
