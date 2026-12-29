# Phase 9 · An organized away trip on hold

Follow the [opening routes](PHASE_9_DEPARTURES.md) to Minsk in tools/qa/phase9_departure.gd with --berezina. The calendar now explains the council pause in place of a false group deadline. The trip sheet retains comparison prices and maximum seats as reference only. The separate personal ticket quota keeps its own closing date. No group expense, balance after payment, waiting list, seat promise or review action is promised during the pause. A genuine zero eligible roster also no longer receives the general seats-for-everyone message. No simulation or save field changed.

| Stop | Observation |
|---|---|
| fit104/hold-ru/04-hold.png | Reference failure. 0 of 0, enough places, projected balance and a prospective group deadline. |
| fit105/hold-ru/05-minute.png | The route reached the minutes but the dated decision was above the visible area. The original node-existence test missed this. |
| fit106b/trace | The first focus correction passed at 1080p. RU 720p at 125% showed the decision at y = −122 when the visible scroll area started at 113. Focus updated the bar before the sheet moved. |
| fit107/hold-ru and hold-en | The new test checks clipping of the verdict, current status and disclosure, keyboard focus, unchanged save, no payment and reload. The decision starts at 121 with the clip starting at 113 in both. See 03-atlas, 04-hold, 05-minute. |

The full phase8_circuit_route.gd --berezina --minutes scenario exercises the existing two meetings and return to organized activity. Step 105 also repeated Niš and Dresden rail purchases, one charge and restart, plus travel_capacity_route from 3 to 200 travellers. Step 107 builds with zero warnings and passes all 436 simulation and 189 selected persistence tests covering the compact, booking, origin and travel. Internal Mac, real Godot viewport, synthetic profile. This does not certify every political choice or all local-language coverage.
