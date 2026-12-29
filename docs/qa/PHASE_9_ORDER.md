# B02 / E02 · Workshop checkout

The original 720p practice view showed a red 80 banner purchase above the 72 saved card order. Both were valid charges. Entering from the workshop now isolates the revision purchase and leaves All bookings as a separate explicit route. Returning to the ground, changing dates or opening a fare restores general booking controls.

**Preview in the stand** runs the existing stand forecast on the currently offered, unpaid revision with its holder capacity, projected attendance, preparation days and quoted share total. It can neither change draft layers nor reserve stock. The source distinguishes an unpaid quote, a mutable draft and a receipted print. The renderer and simulation share the existing deployment calculation.

## Evidence after 46313cd1

- Debug solution built without errors or warnings. All 434 simulation tests and 33 filtered persistence tests passed. The added test saves a 72 design, then a different revision costing 24. It reopens the older version, rejects unknown and invalid selections, compares the projected cells against the eventual reserved print and checks the stable ledger and history.
- Run `phase9_order.gd` under tools/qa in RU 1280×720 and EN 1920×1080 with reduced motion and manual archive in EN. Ensure a single price in direct review, locate the correct payment, inspect the preview before purchase, verify no order and no Apply command. Return to ordinary booking, defer, exit and resume. The practice bank has no pending order, ticket or debit. Pay 72 once for 36 cells after returning. Two holders of three raise 24 as projected. Inspect the actual outcome, resume, replay and deliberately miss the order window. The protected slot remains unchanged.
- Replay `phase8_run_route.gd` EN 720p through locked artwork, draft changes, undo/redo, a reserved run costing 40 with two holders and reload. All three native routes passed.
- Local comparison under guidance21/match and guidance22/{order,order-en,draft}. At 720p the unpaid forecast can cover the practice hint while open. Short crew alternatives still require returning to the editor. Further work covers clearer remedies, smaller quotes, joint orders and historical fidelity in the museum.
