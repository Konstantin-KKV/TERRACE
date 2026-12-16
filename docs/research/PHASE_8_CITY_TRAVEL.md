# P8 · Domestic travel in Germany and Serbia

## Evidence and transformation

Approximate settlement coordinates are adapted from [GeoNames](https://www.geonames.org/export/) under [Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/). The [German](https://download.geonames.org/export/dump/DE.zip) and [Serbian](https://download.geonames.org/export/dump/RS.zip) country extracts were checked on 16 December 2026. Preserve attribution when redistributing the adapted data. These daily archives can change. SHA-256 checksums identify the samples used.

| Extract | SHA-256 | Selected places |
| --- | --- | ---: |
| DE | 69c79784f40de9e60f45272f2452c5ab9a93726a6fd0abd59a74833a375f4c4a | 34 |
| RS | 5455c36151f1023d2aa141fb61853bd6e046e85d032a45fc11b08adb619cacdd | 11 |

Every row in [CityJourneyRegistry](../../src/Terrace.Core/CityJourneyRegistry.cs) retains its GeoNames feature ID and city ID. WGS84 latitude and longitude were rounded to two decimal degrees. Match by actual municipality and country. For example, [Fürth in Bavaria](https://www.geonames.org/2923544/) differs from its [Hessian namesake](https://www.geonames.org/2923543/). [Freiburg im Breisgau](https://www.geonames.org/2925177/) appears as Freiburg in the source. [Lučani](https://www.geonames.org/788452/) is the administrative settlement. [Belgrade](https://www.geonames.org/792680/) maps to Beograd. No precise stadium, home or assembly coordinates are used.

## Simulation assumptions

The registry returns one domestic estimate per ordered pair of known city IDs. It follows the visiting club's base ground and the actual host venue assigned to the fixture. The player-facing city labels can be localized separately. A same-city match uses a nominal 10 km and 30 minutes per direction. For distinct settlements the game uses a spherical distance with a 6,371 km radius, a fictional detour factor of 1.22 and rounding to the nearest 5 km, with a 10 km minimum. Time is 20 minutes plus distance at 75 km/h rounded up to five-minute increments. These are comparison values for gameplay. They do not describe actual services or routes.

The pre-existing group fare formula applies in game units. Rail starts at 45 and adds 0.42 per kilometre. Charter starts at 130 and adds 0.95 per kilometre. Existing economy multipliers, fleet options, capacity checks and the booking ledger still apply. The reserve deadline is one day below 110 km, two from 110 km and three from 250 km. Autonomous groups evaluate commitments on the same deadlines. Existing Serrandia station distances remain authoritative there. Unknown and cross-border pairs receive no invented domestic route.

| Sample | One-way km | One-way minutes | Days to reserve |
| --- | ---: | ---: | ---: |
| Beograd to Pančevo | 20 | 40 | 1 |
| Beograd to Surdulica | 330 | 285 | 3 |
| Lučani to Ub | 80 | 85 | 1 |
| Hamburg to another ground in Hamburg | 10 | 30 | 1 |
| Freiburg im Breisgau to Sinsheim | 195 | 180 | 2 |
| München to Berlin | 615 | 515 | 3 |
| Fürth to Nürnberg | 10 | 30 | 1 |

## Verification

Run the CityTravelTests in Terrace.Persistence.Tests. They exercise all 1,277 domestic pairs, exclude 748 cross-border pairs, check named near and far journeys, load all 34 German cities by ID, redirect a fixture to another venue, settle a booking after compressed reload, and compare the NPC reservation date with a player's last permitted day. The detached pilot workspace does not contain the new league scheduler. Integrated league and native acceptance remain separate checks.

## Independent personal tickets

For a known domestic away fixture, a rail ticket costs 24 plus 0.09 per one-way kilometre. An express ticket costs 36 plus 0.14 per one-way kilometre. Apply the existing local transport multiplier once. These simulated personal fares cover both legs. Rail blocks four hours for the match and planning plus an hour per started 75 km. The established travel routine saves one planning hour. Express blocks three hours plus an hour per started 120 km. These time budgets express a choice of quicker service or lower price. They make no promise of real express service between the settlements.

The ticket uses personal savings and free time. The actor can wait for wages, change plans, or decline. Reopening a paid ticket returns the recorded expense and hours even if the price environment or supporter routine changes. Uncovered pilot routes retain the old 46/75 tariffs and 7/4-hour starting budgets.

A private test slot imported the German pack with a supporter from München, two test Saturday fixtures at Augsburg and Berlin, and two paydays. On 13 July 2026 the menu showed 70 km to Augsburg with rail at 32.72 for five hours, and 615 km to Berlin with rail at 85.70 for thirteen hours. A ten-hour Saturday blocked the longer rail option. Express required nine hours and 131.87 from 167.20 in savings. Godot 4.7.2 Mono passed the purchase and reload in Russian 1280×720 and English 1920×1080 with pointer input, and Russian 2560×1440 using keyboard activation. These are isolated fixtures for checking tariffs, independent of the historical season calendar.
