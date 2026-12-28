# V389 · Two places or a chance at three

P8-105 and 106 · d95dfe25. Extend the existing train quote, ticket pool, staffing limit, group cash and cancellation flow. The optional two-person ticket is offered on mapped domestic rail routes when exactly two travellers are ready or exactly two group places remain. It needs two eligible, staffed travellers and two places available now. It cannot be booked from personal mode, on bus-only corridors or in lieu of an international fare. An individual may still use the separate personal ticket. The queue display now checks which group would actually pick up an unsold place.

The controlled Munich–Augsburg game has six visitor places. Three went to another paid order. Before 16 July the last ticket is protected for an individual. Compare on 13 July for 18 July.

| Choice | Payment | Issued immediately | Group entries if private place sold | If unsold |
| --- | ---: | ---: | ---: | ---: |
| Two on the train | 72.79 | 2 | 2 | 2 |
| Ordinary rail block | 80.35 | 2 and one waiting | 2 | 3 |

Same distance, currency and booking cutoff. The pair retains the fixed departure cost and buys less capacity at a higher fare per seat. It has no third claim. A cancellation refunds by the original notice rule and yields zero entries. Late or unaffordable purchases and stale eligibility still use the regular guards. Format 247 only on purchase verifies the dated rate, number of places, route, order and payment. The existing [home pass](PHASE_8_HOME_BOOK.md), [home sections](PHASE_8_HOME_SECTION.md), [entry changes](PHASE_8_HOME_ACCESS.md), [named visitors](PHASE_8_GUEST_NAMES.md) and [host review](PHASE_8_GUEST_PETITION.md) remain separate. A paid reservation is never an attendance stamp.

Build 941 exposed two legacy conversation failures. Automatic travel had silently bought a pair, waiving the older queue and changing the save version. Restricting that waiver to explicit group management restored both unchanged tests. Build 942 passed six Godot branches. Removed a repeated queue explanation after visual review. Build 943 clean, 427 simulation and 122 focused persistence passes, including previous home pass, exchange and access cases. Ten final Godot runs in studio943, RU 1280×720 and EN 1920×1080. Pair, ordinary and cancellation compare deposits, tickets and actual admissions after reload. The two existing Várzea votes also pass in both languages, one requested place costs 3 and yields seven entries, two cost 5 and yield six. No public distribution.
