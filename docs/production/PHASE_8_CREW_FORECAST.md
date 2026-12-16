# Rehearsing a print with the current crew

P8-269, with supporting work for P8-263, P8-264, P8-267, P8-270, P8-271 and P8-272. This slice covers existing one-sector workshop projects and their receipted matchday orders.

## Player route

In Workshop, pick a valid draft with a future home fixture and open **Rehearse with this crew** under Holders. The estimate uses the selected sector, current group cash, days to the fixture and projected eligible members, capped by the sector. It assumes solo production. Compare the stand, the placement map and each visible layer. A cross marks an expected gap. The partial fill at a cloth edge uses the same deployment fraction as the stadium. The crowd remains illustrative.

* **As drawn** keeps the draft intact.
* **Lower material cost** replaces eligible material only where a compatible, cheaper stock exists. Total coverage can stay the same even when material, movement and quality change.
* **Fit the crew** tries up to 255 subsets of visible unlocked cuts if neither full composition can be completed. Each trial recomposes overlaps and checks crew, cash and preparation time. It keeps existing materials where affordable and tries compatible lower-cost materials if necessary. It favours exposed lettering, retained visible positions, estimated quality, unchanged layers and finally lower cost. No option is offered if no subset fits.

Changes require review followed by an explicit apply. The selected design, fixture, date, crew count, funds, layer contents, sector and locks are checked again. Hidden or locked cuts stay untouched. An omitted layer remains in place with its identity and hidden flag. Returning from review or closing the forecast leaves the draft unchanged. A single undo reverses all changes. The forecast neither creates a print nor debits an account.

Save and authorize through the existing purchase flow. On Matchday, **Forecast this print** offers a read-only estimate for the exact receipted revision of a reserved order, including both payers and eligible rosters for a joint purchase. Both observers see the total cost. The full blueprint remains available. The forecast closes when custody changes. The same attendance adjustment determines projected and final quality. Matchday attendance can still change before resolution.

## Scope

No new save version, distribution path, item duplication, inventory mutation or automatic order. Multi-sector coordination, per-piece manufacturing delays, cross-venue adaptation, away allocation and independent client commissions remain separate work. Preset layouts without receipted design cuts have no material rehearsal. Previewing a draft does not grant permission to purchase it.

## Verification

Run the native command in [the Workshop note](PHASE_8_WORKSHOP.md) with `tools/qa/phase8_run_route.gd` and a fresh private capture directory. The default route reviews the reduced draft and purchases it. Add `--keep-original` to the user arguments to buy the original after undo. Both runs exercise keyboard and pointer input, disabled options in review, cancel, replacement of two unlocked materials, one-step undo, handling of the fixed cut, reversible omissions, absence of unrequested campaign writes, saving, exactly one charge, the read-only ticket, design and order IDs, and a load from the saved campaign.

The sampled home fixture has two available members. All three options retain the locked top row.

| Arrangement | Cost | Crew needed | Preparation | Open seats | Expected quality | With full crew |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Original three card cuts | 60 | 3 | 2 days | 20 of 30 | 32 | 48 |
| Two cuts on paper | 40 | 3 | 2 days | 20 of 30 | 31 | 46 |
| Hide one unlocked cut | 40 | 2 | 1 day | 20 of 20 | 41 | 41 |

`WorkshopRunTests` checks the maximum eight-layer search, overlap, lettering priority, a fractional cloth seam, cost and timing limits, lock and hidden-state preservation, old revision custody and cancellation. Solo and joint runs advance to the fixture and compare the paid forecast, participants, total cost and quality with the actual recorded outcome. Both payers see a common projection in the joint case.

The isolated build with Godot 4.7.2 .NET on Intel macOS reported zero warnings or errors. All 406 simulation and 415 persistence tests passed, including seven new forecast cases. The native route passed at 1280×720, 1920×1080 and 2560×1440 in Russian and English. It also passed with the opposite order choice at 720p per language. The Russian review and both reserved tickets and the English paper stock estimate were visually inspected at 720p.

The private PNG import and draft recovery routes passed again in both languages at 720p. Across these twelve runs all sixty captures matched the target dimensions. This evidence covers the stated pilot scenarios and excludes other platforms.
