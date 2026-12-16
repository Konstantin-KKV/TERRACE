# P8-535, P8-539 and P8-540 · Optional imagery and dated records

Base `0b348b394cc075ff44bdfa3b68fdceac06b6591a`. Scope is the existing fictional symbol registry. This change uses no new imagery, production or deployment decisions, campaign flags or save migration.

## Reading the record

Display and sound → Accessibility → Text in place of symbol thumbnails is available from the menu and the campaign. In Russian use Экран и звук → Доступность → Текст вместо миниатюр символов. Apply stores a local integer in `user://presentation.cfg` under `presentation/neutral_symbols`. A missing key preserves the usual images. Cancel discards the choice.

Text controls replace optional country, association and personal samples and covers. The workshop motif menu retains names in the same order. The setting affects these thumbnails and the register image only. The live artwork, layer editor, match presentation and archived proof still show the actual design. The setting does not remove a layer, clear a preference or grant an approval.

Use the info control or its text replacement to inspect an edition. The date comes from the relevant directory opening, current campaign day or closed yearbook date. The record distinguishes country identification, union use, archive, creative availability, local workshop access and private cover eligibility. It explains the fictional motif in its own historical context without attributing a political view to its user. It identifies the source and internal review scope. Selecting a source does not authorize public display. Group, venue and competition checks belong to the fixture. The registry makes no assertion of commercial clearance.

In the group workshop the selector also lists actual dated source revisions and paid uses. It distinguishes a saved edition from an order, cancellation, full, partial or failed display. A source credit means a visible layer referenced that plate. The display result belongs to the design as a whole. A later overlapping layer may obscure a detail. Private covers never enter group history. The workshop reads existing immutable design and choreography records. No synthetic supporters or historical events are added.

## Evidence

The focused `SymbolRegistry` tests cover the two-cap edition's cutover on 1 January 2028, the retired quay, a different region, held artwork, a real paid display, a changed second revision, dated lookup before the result, reload, private choices and tampering. The source revision and outcome stay paired across the cutover. A booking has no result before the actual game.

Run `tools/qa/phase8_symbol_options_route.gd` under the same isolated Godot desktop configuration as the existing symbols route. It selects a country and association by keyboard, checks translated facts at both sizes, saves a real layer while thumbnails are off, cancels and applies changes, and compares complete campaign snapshots. It then selects two personal covers, reloads and checks identities, absence of optional textures, yearbook context and unchanged saved data.

## Local runs

The solution built with no warnings. The full automated run passed 412 simulation and 745 persistence cases. All four focused symbol tests passed again after the final UI adjustments. The previous Russian symbols route also passed in the course of development. Godot 4.7.2 .NET used GL compatibility and Dummy audio. The final native logs contain `GODOT SYMBOL OPTIONS PASS` and `official=1 union=1 historic=1 cancel=1 immutable=1 covers=2 reload=1`. Russian at 1280 × 720 used keyboard input. English at 1920 × 1080 used pointer and keyboard input.

The following SHA-256 prefixes identify the local captures under `Local-TERRACE/draw`. Images stay outside Git.

| Image | en6 | ru6 |
| --- | --- | --- |
| `01-preference.png` | `bd405eb4f5e10d` | `1612bb9b52f648` |
| `02-country.png` | `83834d49acb3e8` | `a471923eb831eb` |
| `03-association.png` | `1f347c351f1dd8` | `f338783500a433` |
| `04-history.png` | `a2f514ed2dfa7e` | `d839db01cd582d` |
| `05-original.png` | `91c9be1abb56e0` | `c1269cb4f0e489` |
| `06-notebook.png` | `efae4bcc619a10` | `dbeafe50ba65a6` |
| `07-yearbook.png` | `b44468febc4d82` | `20d7eb64ee58e3` |
