# Kalinovka and the depot timetable

## Conditional work placement · 917f9a8

A fictional minibus bookkeeper can take a temporary post on the club's match buses after four weeks without service. He lives in Moscow during the assignment. A paid shared journey covering his club lets him commute. A successful hearing restores local shifts before the job begins. Neither path adds money, a skill, a belief, an affiliation or a relationship. A player already controlling Timur or a member already committed to a group is excluded from automatic assignment.

Open World → Economy. Follow the depot on 1 July 2026. Compare paying 120 with no transport agreement. The shutdown begins 3 July, hearing 22 July, temporary work 31 July, reduced service 12 August, full service 2 September on the ordinary timetable. Check the first dated dispatch, its link and the founders list. Return after full service for the second linked entry. Version 91 is only selected by an actual relocation. Existing saved crises past their decision day do not reconstruct an imaginary departure.

- Run DepotPlacementTests and RegionalEconomyPersistenceTests. Eight focused tests passed. With Vera approved on Aida's recommendation the same three people could found immediately after the favourable decision or the shared contract. Without either only two were available on 31 July. The actual founding failed and the second attempt after return succeeded. Compressed round trips, forged dates, false town, reversed source links and missing return checked.
- The full suite passed 416 simulation and 828 persistence tests. All 15 observer tests passed. Run tools/qa/phase8_native.py --only posting shuttle. Four Intel native runs with 22 images cover both languages, actual navigation to the founders, selected record IDs, payment, move count, repeated save and reload. These UI runs stop short of founding. Founding and petition success are automated simulation checks.
- The first visual check showed two expired prompts after the hearing. The fixed version removes them and offers a direct route from the dispatch to the council. A fresh check rejects surviving prompts. Across six recorded batches 52 native logs and 324 captures passed their own checks. This includes earlier revisions.

This is a specific person's fixed-term arrangement and a real change in local availability. It does not simulate national population stocks, employment markets, intergenerational identity or an international diaspora. Keep those requirements open.

## Moving by choice · 4b1dc6e

In a personal pilot choose Vera Antonova on 1 July 2026 and buy a home ticket. Wait five weeks until the first household bill has settled. On 5 August sign a room near work. When the contract starts, a home appearance in the last 90 days makes moving possible. The room alone never changes the address. Check the link on the otherwise empty local programme and compare current savings, four hours and the forecast after Monday's bill. The fare is 25 at ordinary rates or 37.50 during a full transport disruption.

The control leaves the offer untouched through expiry. The second player pays personally on 12 August, checks the exact debit and lease through My story and attends a Wednesday print meeting previously unavailable in Kalinovka. After 13 more weeks a family visit opens a 28-day opportunity to move back. Move the next day and follow the earlier receipt. Check the old city visit and passport after saving and reloading. The club, membership, remembered matches and other people's wallets are separate from the address.

- Six .NET cases in PersonalCareerPersistenceTests.HouseholdMoves cover both prices, actual meeting eligibility, expired terms, absent family, forged evidence, overlapping time and insufficient personal cash. The initial QA setup tried to lease before the first bill. The correction waits in the live calendar.
- The full run passed 416 simulation and 834 persistence tests. All 15 observer tests passed. Run tools/qa/phase8_native.py --only newtown staying posting shuttle. Eight native runs on Intel with 42 images. Both languages verified the two paid moves totalling 50 and the control with zero moves. The observer checked both receipt links, the precise debit, the host session and the reloaded state. A recheck of six batches covered 56 distinct language and route combinations with 344 images.
- Version 92 is selected by an actual private move. Only the Kalinovka to Moscow corridor is covered. No invented wages, automatic household move, foreign residence or change of club. The room term and the address have separate end rules. A supporter remains in the city after expiry until they choose a return.

## Registered residents · 65fe898

World → Groups map layer → Moscow → select Kalinovka. This rail town is fictional. It has no invented map coordinates. The second selector filters recorded journeys by calendar year. Current residents always describe the current day. Names, charges and personal reasons are absent. An ordinary trip, a room agreement or a new young supporter is not a relocation. An actual outward and return journey in one year count separately. A December departure and a February return count in different years. Unknown places stay outside the assigned count. A duplicated club fixture is suppressed on this layer when the season card already carries the same fixture ID.

The standalone ResidenceRegisterTests advanced two independent civic pilots. Each experienced one normal shutdown without intervention and two address changes. Saving, reloading and resuming at years 1, 5, 10, 25, 50 and 100 preserved every count and the history size. These checks cover the player-visible population of the small comparison world. They do not model anonymous national populations.

| Seed | Years | Characters | Historical entries | Compressed bytes | Last interval ms | Summary ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 7 | 1 | 11 | 73 | 18007 | 11.92 | 0.0080 |
| 7 | 5 | 27 | 298 | 72106 | 21.39 | 0.0109 |
| 7 | 10 | 47 | 622 | 178226 | 30.49 | 0.0193 |
| 7 | 25 | 107 | 1554 | 616116 | 146.48 | 0.0453 |
| 7 | 50 | 207 | 3181 | 2057447 | 520.85 | 0.0954 |
| 7 | 100 | 407 | 6141 | 5866770 | 1447.67 | 0.2075 |
| 99 | 1 | 11 | 73 | 17958 | 231.50 | 0.0125 |
| 99 | 5 | 27 | 298 | 72088 | 168.79 | 0.0253 |
| 99 | 10 | 47 | 622 | 177826 | 107.09 | 0.0315 |
| 99 | 25 | 107 | 1554 | 615518 | 282.42 | 0.0682 |
| 99 | 50 | 207 | 3181 | 2058141 | 1001.38 | 0.1446 |
| 99 | 100 | 407 | 6186 | 6047076 | 1698.52 | 0.2310 |

Elapsed interval advances from the preceding row for that seed. Summary is the mean of 32 in-process reads, excluding file I/O and UI rendering. No separate cache, periodic task, RNG draw or save field is created for the summary. All 1,253 automated cases passed. The 15 observer tests and four native runs passed, including a return to the ordinary city ticket. Rechecked 56 distinct archived runs with 348 images, using the new versions for the four updated routes. The two century runs retain just two groups and one depot episode. They are evidence for continuity and counts, not sufficient for an assessment of strategic variety.
