# V273 · Exchange register and receipt integrity

7c29864. The existing paid international programme already held an organiser, invited side, date, place, event fixture, paid arrangement, separate travel and actual attendance. It could formerly accept an unrelated agreement or result of the same type. The loader now binds history IDs to the exact arrangement, payment category, organiser, fixture result, dates and withdrawal if applicable. Two consecutive journeys exercise switched receipts, other game results, detached programmes and substituted dates. No new save schema is needed.

In the world exchange register the list now starts with the date and state, retaining full names in the tooltip. The selected organisation sees its own delegation. The organiser can open its agreement. Outcome and withdrawal receipts go to the corresponding original archive record. The invited view does not show the other side’s private costs or named roster.

155 targeted persistence tests passed. Studio583 ran two paths in Russian 1280×720 and English 1920×1080. The visit saved a 95 fee, 200 fare, two participants and +10 trust. The withdrawal retained both paid records, refunded 100 once, recorded no attendance and no trust increase. Godot opened the original document ID after load for the agreement, result and withdrawal.

Checkpoint d5687db was restored independently and passed 424 simulation plus 1,788 persistence tests with zero skips. Checksums verified. Its mac.Or4xmn export passed both Intel save/reload runs. That build predates the catalogue and register.
