# Two matches on one away journey

The personal passport previously showed the two stamps but did not let its reader trace the journey or open the exact debit. The new Entry and fare link uses attendance and the existing paired itinerary record. It opens inside the passport and can follow the other attended leg or focus the original posting in the personal cashbook. The match count remains the number of stamped fixtures. Only a pair of linked independent away entries counts as one journey. A booking, a missing second entry or a refunded leg adds no stamp. A visit with the party stays a party entry even with a separate personal ticket. The group cannot browse these private charges.

The drawer is built only on inspection, without another saved model. It counts unique personal payments behind the stamps. This excludes unstamped reservations, fees unrelated to the booking and group expenses. A home book links to its full original purchase. The same receipt is counted once across the grounds it covers. A shuttle and extra night have their own payment IDs. A missing original or country is reported as unknown. The next ground image on an empty page is explicitly an illustration when available. Moving ground leaves the old stamp intact.

## Verification

Warning-free solution build, 453 simulation and 235 selected persistence cases passed. These include two cities vs one, an incomplete journey, a returned second ticket, extra lodging, original and replacement grounds, a prepaid shuttle visit, a Brazilian season purchase and admission with and without a separate personal ticket. No save format change.

Produce transfer and return with the Stamp_ledger tests and TERRACE_QA_RETURN_OUT, season, party and both with TERRACE_QA_VOICE_OUT. MorningReturn produces night for a kept return and the Wharf crossing tests produce shuttle with TERRACE_QA_ENDS_OUT. Use distinct empty review folders. Run phase9_stamp_ledger.gd --large-ui with each review slot, with --pair for both two-match routes, --pair --extra, --season, --shuttle, --party or --both. The route checks a clicked source, focused cashbook or companion stamp, unchanged serialized state and restart.

| Native case | Result in RU 1280×720 and EN 1920×1080 at 125% |
|---|---|
| Augsburg then Berlin | One journey, two matches, two grounds, two payments. Second debit 132.01. |
| Return to the same ground | One journey, two matches, one ground. Second debit 76.61. |
| Return next morning | Third debit 7.28 goes to the lodging entry. |
| Home book | Two admissions, one original purchase of 120.90. |
| Changed ground | Existing season ticket and separate shuttle cost of 4. |
| With the group | No personal charge for the party bill. |
| Party and individual booking | One attendance with the separate 22 debit still visible. |

One earlier layout control in studio312. Fourteen native checks in studio313, studio313b, studio314 and studio315. The atlas controls filed alongside the latter two reproduce a separate open issue. In a ten-year pilot the group map collapses repeated calendar days across years. Those controls are not passport passes. The atlas and wider historical coverage remain to be checked separately.
