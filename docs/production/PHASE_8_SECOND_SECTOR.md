# Two home sectors on one match

P8-263 and P8-264 now share a playable pilot path with P8-262, P8-265, P8-266 and P8-269/270. The earlier rehearsal remains available for away allocations and material choices.

## Playing the composition

Pay for a solo home workshop print. In Matchday use **Add a second sector** or in Workshop open a saved design and choose **Second sector**. The first path uses the original artwork by default. The second offers the selected workshop artwork for the earliest pending eligible match. The date appears on the button. Switching drawings, quantities, camera and lighting spends nothing.

The priority sector keeps its existing artwork, revision and coordinates. Assign any saved revision belonging to this group to the other sector. The lower block has 12 × 4 cells and 8 crew places. The centre has 16 × 6 and 20 places. Choose row, column, quarter-turn and one to three physical copies across the rail. The workshop removes blank outer margins and preserves cut dimensions, holes, lettering, mirroring, hidden layers and relative placement. Overhang disables payment.

The second order uses the selected revision's material budget and minimum crew per copy. Lead time adds one day for each further copy. Review shows price, remaining cash, ready date and the expected reserve. Payment requests a fresh quote and rejects a changed offer. Changing the original afterwards keeps both paid versions intact. The optional v56 record stores separate serials, issue history, placement, owner-linked debit and receipt. No second order means no added JSON field or save-version requirement.

## Matchday and archive

The original order takes priority up to its minimum. Remaining real participants can crew whole extra copies. Any remaining eligible holders can join the original up to capacity. No holder joins both crews. Forecast uses projected membership. Settlement uses actual participants. A late absence can leave another copy in storage. The key on the second view crosses out precisely the unraised cells. Only supported copies appear on the stand.

The Matchday ticket opens both actual views together and offers a synchronized replay. The combined result can be partial even when the priority print succeeded. The report lists issued and retained serials, named holders and links to the separate debits. A combined total does not create another transaction. Withdrawal preserves the paid materials and original receipts.

The two views use the established native renderer and match clock. This is a comparison of the pilot home surfaces with illustrative spectators. It does not model a surveyed stadium or add a free-form animation editor. Extra copies stay with one order. No transferable stock, away-sector purchase or partner entitlement is implied. The primary scene, group attendance and programme remain distinct from the second print.

## Verification

- `tests/Terrace.Persistence.Tests/SecondSectorTests.cs` covers independent artwork, quarter turns, concealed layers, bad geometry, stale quotes, cash and deadlines, full/partial/empty allocation, late absences, coexistence with a programme, withdrawal, compressed reload, historical revisions, older formats and tampered links. The focused run including workshop, choreography, persistence guards and terrace culture passed 57 simulation and 59 persistence cases.
- `tools/qa/phase8_second_sector_route.gd` runs through the native game in a separate random profile. It drives keyboard and pointer input, selects the same artwork twice, moves its second placement to row 2 column 4 and rotates it 90°. It tries an overflow, changes the lighting and framing, backs out and compares saves. It then orders two copies for 40 in addition to the 20 priority print, saves revision 2 and reloads the still-reserved revision 1. One distinct holder at each view raises ten cells each. Ten more cells are crossed out. After synchronized playback the script follows the report, ledger, receipt and fixture and verifies an unchanged save.
- `tools/qa/phase8_run_route.gd` also passed the ordinary single-sector order in English at 1280 × 720 with `--keep-original` and Russian at 1920 × 1080 with the reversible cut.
- Pass `--withdraw` to the same native route for cancellation. The confirmation explains that 60 remains paid. Reload preserves two empty views, the 20 unraised cells and both linked receipts. The signed withdrawal record and ledger agree.
- The two surfaces share the fixture, density and day or night setting. Each uses its own deterministic seating sample. The test compares the fixture IDs, event samples, density, source IDs, visible outlines, stage bounds and real holders.

## Running the native route

Build the .NET client and import the project first. Set `TERRACE_DEV_LIBRARY` to the approved local developer art and `TERRACE_CAPTURE_DIR` to a new empty directory for each run. From the repository root use the native Godot .NET executable in `GODOT_BIN`.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_second_sector_route.gd" -- \
  --language=ru --qa-draw --window-size=1280x720
```

Change both sizes together and choose `en` or `ru`. The QA run creates its own isolated save. Output includes the paired desk, overflow and day/night captures, then either the replay and document links or the retained prints and withdrawal. Local screenshots are separate from source control.

## Observed matrix

Native Godot .NET 4.7.2, OpenGL compatibility renderer, dummy audio, 110 local art members. These are isolated internal QA runs. The checks do not establish external hardware or commercial acceptance.

| Route at e83580e | English | Russian |
| --- | --- | --- |
| Partial showing, replay and records | 1920 × 1080 and 2560 × 1440 | 1280 × 720 and 2560 × 1440 |
| Withdraw and reload | 1280 × 720 | 1920 × 1080 |

The local evidence directory for this matrix is `Local-TERRACE/confirmed-{language}-{width}x{height}/` in the sectors worktree. Relevant captures include `01-double.png`, `03-night.png`, `07-played.png`, `09-archive.png`, `10-ledger.png` and `08-cancelled.png`.

The follow-up guard binds an offer to the original order ID and exact remaining cash, including changes that would leave enough funds to pay. The reverse centre-to-lower placement test accepts a 10 × 2 cut exactly against the lower edge and rejects a one-column overhang. Both languages passed the showing and archive route again at 1280 × 720 with the guard enabled. Captures are in the corresponding `Local-TERRACE/quote-{language}-1280x720/` directories.
