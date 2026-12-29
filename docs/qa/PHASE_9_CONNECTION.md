# D01 / E20 · The transfer closes before the first departure

Two linked domestic away fixtures were bookable on 13 July. The familiar visitor decision for 18 July was due on 16 July, but travelling on to Berlin required booking by 15 July. The old clock omitted that date. Reproduced in private link42.log before changing the simulator. No calendar data or fare was edited to force a result.

The diary and journal now use the same pairs and quote. A viable connection can interrupt protected time before an ordinary ticket. An unavailable connection still explains the conflict on the ticket desk, without creating an interruption. The journal identifies both dates, the destination and combined price. The stop targets the terms and leaves payment to a separate input. Both existing tickets, lodging, attendance and refunds continue through their original commands and format. No group spend.

## Checks

- Five new tests around ItineraryTests.SetUp. A cheaper single journey remains available after expiry. Too few hours, classes at home and insufficient funds suppress the stop. Verified identical decision after restoring the 15 July slot, unchanged treasury, one pair of receipts and both actual visits. Solution compiled without warnings. All 436 simulation and 35 targeted persistence cases passed.
- Reproduce with the Linked_clock filter and TERRACE_QA_RETURN_OUT pointing to an empty private folder. Use its connection.json as TERRACE_QA_CAREER_SLOT with phase9_connection_clock.gd. In studio43 RU 1280×720 and EN 1920×1080 passed both the pointer purchase and keyboard --decline route.
- The clock moved from 13 to 15 July, stopped again after reload without advancing or paying. Private fares 29.32 and 132.01, total 161.33. Stamps for Augsburg on the 18th and Berlin on the 25th after a midweek reload on the 22nd. Two distinct fixtures and two debits. On the other branch, 16 July disabled the through ticket with an independent express still available. No booking was created.
- Synthetic fictional timing, existing regional model. See [filing](PHASE_9_PASSAGE.md) for the other deadline failure. Reduced capacity, disruption, cancellation, refunds and broader regional coverage still need comparison.
