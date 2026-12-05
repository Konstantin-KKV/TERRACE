# Campaign screen review

The visual reference is an art-directed picture of a specific situation. At runtime the group, dates, eligibility, paid amounts, artwork layers and archives belong to the save. The reference number is the index of the Design 2.0 plate in the pinned art catalog.

| Screen | Visual anchor and material | Decision to preserve in Godot | Check in the build |
| --- | --- | --- | --- |
| Start / resume | Flare photograph and distressed masthead from 02. Dark margin for the career controls. | Read the selected slot and start or resume that campaign. | Empty, occupied and older slots, Cyrillic and Latin, keyboard start. |
| Campaign shell | Narrow club stripe, dark stock and compact controls from 04. Club / name, date, and next fixture have distinct type sizes. | Read which side owns the next club fixture. Calendar controls advance simulation and file controls act on the save. | Check the next world fixture tooltip in a multi-club league and switch to a supporter's diary. |
| Headquarters | Informal people around the table from 12, Expansion room for a tenancy. The physical objects lead to the relevant workspace. | Read the week's due decision, its deadline, cost and competing claim on funds. | Newly founded group, paid rent, loss of a room, return from a trip. |
| Workshop | Stand image from 13, editable cell grid and a printed comparison of revisions. 07 and 15 supply the composition reference. | Choose a sector, compare two saved versions, then identify the one actually carried at a match. | Change a saved design and compare seats altered, cost and outcome. |
| Matchday | Terrace print from Production. Trip records use the original station platform, hall and ground gate inside the Production world library. | Read the home display or away booking. Identify who paid, what can change and what happened. | Open, paid, cancelled with refund, played and arrival. |
| Assembly / personal career | Meeting table from 05, individual portrait and signed papers. | See whether the member can vote, has spoken or has an attributable record. | Empty and populated minutes, a signed edition and its separate printing expense. |
| Relationships | Iceberg, depth bands and waterline from the visual brief for 08. Text and known markers are separate from image pixels. | Select only a known group and inspect observable evidence. | Initial view, multiple depths, selection, return and keyboard paging on a dense fixture. |
| Cash / archive | Desk photograph from 03, paper, receipt and folder surfaces. | Read spendable balance and next commitment. Follow a payment to its dated entry and return to the same selection. | Payment, refund, print order, multiple years and paginated search. |
| Fanzine / museum | Physical pages, cover stock, printed photograph from 13 and the Production museum cabinet. | Distinguish editing a proof, printing an issue, accessioning an object and consulting the source record. | Short and long copy, issue number, print run, signed copy, accession and return. |
| World / calendar | Map composition from 09 and 17. Fictional routes are drawn from campaign geography. Photos identify the type of place. | Locate a club or ground, open the relevant fixture, recover the completed season's table and movement. | Pilot and regional campaigns, completed seasons, a paid rail journey and return to the group. |

## Source and handoff

The archive digests and private installation command are in [the asset usage matrix](ASSET_USAGE_MATRIX.md). The runtime loader verifies both the catalog and each decoded image. The three city originals live in Production 1.0 at `libraries/TERRACE_World_Assets_v0.2_legal_review.zip`.

| Runtime key | Original member | Treatment |
| --- | --- | --- |
| `world_station_platform` | `assets/city/row1_01.png` | Platform and train, for the travel dispatch. |
| `world_station_hall` | `assets/city/row3_02.png` | Covered hall, for a different stage of the same journey. |
| `world_ground_gate` | `assets/city/row2_01.png` | Arrival at the entrance. The fixture supplies the displayed ground. |

Group and navigation text use IBM Plex Sans, condensed display type uses Roboto Condensed, and longer editorial text uses PT Serif. Keep functional information outside bitmap crops. Use the background fallback when the private library is unavailable.

The gameplay routes `campaign_months_walk.gd`, `supporters_week_route.gd`, `document_reading_route.gd`, `late_archive_iceberg_route.gd` and `terrace_display_chain_route.gd` exercise these decisions. The first route advances a new save five weeks or plays through two complete seasons. The busy-week route creates its own lease, booked travel and subsequent changes. Both start from the career menu with an isolated user directory. The dense relationship specimen is a separate stress fixture.
