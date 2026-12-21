
# V213 · What actually left the workshop

ReadRevisionUse joins a saved drawing and exact revision to the existing order, appearance, settlement and item records. A booking is not a display. Only partial and complete deployments count, once per fixture even across two sectors. Withdrawals do not count as bookings or displays. Failed and undelivered print runs add no issued copies. Stopping after a partial delivery keeps the received quantity. A sold piece moves out of stock. Revisions and duplicates do not inherit deliveries.

The group project register shows the totals. The creator sees the latest recorded display and editions visible under existing member counter rules. Only a live management session for the owner gets the private totals. Commission credit on the first print links the approved contributor to the right edition. Drawing and looking at a proof cannot increase artist standing. The read paths add no ledger, replicated stock or new save payload.

## Verification

Debug build clean. 89 persistence tests in DesignCommission, WorkshopGoods, GoodsDeposit, SecondSector and ChoreographyPersistence. Native Godot runs under Local-TERRACE/p8/studio402 (RU 1280×720 and EN 1920×1080) and studio403 (decline and late respectively).

- phase8_design_commissions_route verifies payment of 12 and 4 after three hours, approval before display, both names on the goods proof, one actual display and no private counter access. Decline pays zero, deadline releases 16.
- phase8_workshop_projects_route retains 3 drawings, 2 drafts and a 40-unit order, then reads 6 received pieces from the original edition after filing.
- phase8_workshop_goods_route checks zero before delivery, three delivered, 12 returned, one purchase at 4 and two left in stock. The other edition stays empty.

Scope is the local workshop and existing save chain. External rights and broader cross-border exhibition rules are separate.
