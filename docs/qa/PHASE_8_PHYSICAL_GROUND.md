# V440 · P8-035 · Physical stands and ticket windows

Six fictional plans reuse the existing verified camera plates. Revision 1 maps persisted venue identifiers to bank, bowl, decks, bays and seat blocks. A regional fictional ground retains its earlier illustration key. A ground with no profile or known fictional designation has no new capacity claim. Venue and date still drive daylight and weather. The locator now shares the same geometry settings as the stand view. The pitch-side and upper workshop hit regions follow the proportions of the home end within clickable limits.

Total seats equal front, centre, visiting and both long stands. The ticket exchange and display positions have separate limits. Only group admission stock can be sold to groups. Visiting issues are also bounded by the physical visiting end.

| Case | Game capacity | Separate inventory |
| --- | ---: | --- |
| North Bank, July 10 | 12,720 | 4 exchanges, 2 attended |
| Wharf Park, September 4 | 55,200 | 6 exchanges |
| Common Field, July 8 | 74,360 | no home exchange |
| Rhine, July 18 | 21,760 | 6 visitor places, 6 distinct stamps |

The remaining two physical configurations hold 8,544 and 36,720. They were checked in code. The four above ran in Godot including the Rhine sale before and after the game. The first visual pass exposed an obsolete note claiming capacity was unknown even with a plan. The corrected note is asserted on every route.

Step1124 compiled cleanly. All 427 simulation and 100 selected persistence tests passed including boundaries, translation, paid allocation, transfers, different light phases and unchanged orders. Studio1124 passed five routes in each of RU 1280×720 and EN 1920×1080 with explicit save comparison. Camera change and lamp override never changed sold stock. No new save schema or real-world capacity claim.
