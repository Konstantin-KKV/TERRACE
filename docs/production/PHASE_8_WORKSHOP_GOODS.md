# Local goods from a saved design

## Playable scope

P8-282 is playable on four product types. P8-271–275, 283, 284, 286, 288, 289 and 290 have focused coverage along the same path. This is a private campaign simulation. No shop server, export, public rights clearance, payment service or outside transaction is involved.

In the Workshop, save an original design, then choose **Club goods**. The four templates share its immutable revision. The initial band uses a prominent artwork colour. The live proof fits the drawing proportionally, keeps its original holes and lettering, and uses the existing paper, cloth and graphite textures. Pick colours, change the inscription, choose a size, set a quantity and sign the adaptation with a current member. A change to the proof clears local-use approval. Leaving the preview spends nothing.

| Form | Standard in mm | Large in mm | Source |
| --- | --- | --- | --- |
| Postcard | 105 × 148 | 148 × 210 | Optional played match of the actual club, with score and fixture link |
| Patch | 75 × 75 | 100 × 100 | Saved motif with stitched edge, group and inscription |
| Scarf | 1300 × 160 | 1550 × 190 | Repeated motif, yarn bands and inscription |
| Jacket | 148 × 210 | 210 × 297 | A separate cover for an already printed fanzine, linked by issue ID |

A jacket does not reprint a single issue. **Fanzines** links to the latest active or delivered jacket order for the selected edition. Other runs remain available in **Orders and stock**. Match postcards and issue jackets return to the source from the stock sheet.

## Orders, receipts and ownership

- The printer handles one active order per group. The pilot rates and finite daily capacity are fictional. Setup, material, labour, quantity, end date and resulting cash are visible before confirmation. Payment rechecks the owner, active maker, artwork, available ordinary cash, existing job and quote. Personal mode cannot authorize group spending.
- Calendar advances create dated lots and stable serials. Paused and resumed production retains the same item IDs. Stopping a run refunds the unmade units only. Setup and finished units stay paid. Every delivery, stop and transfer is filed privately against the original order.
- A current member in personal career can open **Member counter** from the journal, review the personal budget and buy one copy from each available run at material and labour cost. The two signed entries debit the supporter and credit the group exactly once. The item leaves group stock. The supporter keeps the receipt and copy after departure. The adaptation credit and original rights do not change.
- Optional save version 58 applies only to actual orders. Loading checks private visibility, owner and source dates, actual issue or fixture, rate, capacity, proof, charge, batch dates, serials, return, transfer and both accounts. Earlier saves omit the new field.
- These goods have condition at issue only. The game records receipt and transfer, without wear, conservation, event deployment or resale of these new items. There is one active personal career per campaign. No independent NPC market is simulated. Proof edits last until the window closes. Paid records remain durable. A group can use saved art locally, including unexported art, subject to private-use confirmation. General identity charter approvals, commercial clearances and specialist briefs remain separate requirements.

## Verification

Run the native Godot .NET client with the approved art directory in `TERRACE_DEV_LIBRARY` and a fresh `TERRACE_CAPTURE_DIR` per scenario. The script creates an isolated profile, checks the directory and exercises keyboard and pointer input.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_workshop_goods_route.gd" -- \
  --language=ru --qa-draw --window-size=1280x720
```

Append `--jacket` to print three jackets, reload and follow the two-way issue link. Append `--postcard` instead to select a real played match and follow the printed card back to its fixture. Use `--language=en` for English. The default route compares a rehearsal against the baseline, prints six small patches for 28, revises the design, receives three copies and refunds 12 after reloading. The supporter pays 4 and the group receives 4. Two copies remain with the organization. The first serial, source revision 1 and maker survive both reloads. The archive and ledger links are exercised in both directions.

### Recorded local checks

- Godot .NET 4.7.2, OpenGL compatibility renderer and 110 approved local art members. Partial delivery, stop, member purchase and restored personal ownership passed RU 1280 × 720, RU 2560 × 1440 and EN 1920 × 1080. The independent jacket check passed EN 1280 × 720 and RU 1920 × 1080. The commemorative postcard passed RU 1280 × 720 and EN 1920 × 1080 for the in-game match on 10 July 2026. A separate two-sector order, replay and archive regression passed EN 1920 × 1080.
- The first visual review found a narrow link on the fanzine shelf. It now fills the row. The revised test verifies the bounds and clicks the link in both languages.
- Captures and logs in the sectors worktree are under `Local-TERRACE/sale3-*` for goods and jackets, `Local-TERRACE/card1-*` for postcards and `Local-TERRACE/kept-en-1920x1080` for the two-sector regression. Artifacts remain local.
- The filtered solution run passed 18 simulation and 156 persistence tests. The 12 new `WorkshopGoodsTests` cases include both sizes, older-format omission, stale approvals, foreign viewers, changed personal balance, retention after leaving, early and partial stop, receipt tampering, serial reuse, private usage, historical source protection and deterministic reload. This is a focused suite.
