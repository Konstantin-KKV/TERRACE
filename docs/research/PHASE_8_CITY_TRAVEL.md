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

## Joining the group

Signing up reserves time. Only the group's transport booking spends group cash, and a private ticket still uses the actor's own savings. A member can join a paid plan after the transport office closes. Without an existing booking, the last chance is the group's deadline for a player-managed trip, or the day before an autonomous group makes that decision. An accepted answer does not guarantee a seat. A cancelled or failed trip releases unused time when the result settles.

The full group outing reserves three hours plus the rounded-up duration of both legs together. Short journeys with a one-day deadline fit on one date or require another choice. For longer trips a common timetable tries to leave up to seven hours on matchday, four on Sunday. Any extra hours spill onto the previous and following dates within the corresponding leg lengths and the group's usual daily travel windows of ten hours on Saturday, four on Sunday and seven otherwise. Any remainder belongs to the match date. Individual shifts, a new commute, family and study obligations can still make any leg unworkable. This is a shared calendar model with no simulated hotel or real-world departure timetable.

For the Saturday Berlin control the group journey needs 21 hours across Friday (7), Saturday (10) and Sunday (4). A switch to full-time work conflicts on Friday. The lower-rent shared room also consumes a commuting hour on that date and cannot be signed after reserving the trip. The express ticket remains an independent nine-hour alternative. The diary and sign-up button show the total time. The daily agenda and ticket show the split.

New timed answers carry the origin, destination and three hour counts in format 46, with both city references in the matching private history entry. Loading verifies those references and recalculates the itinerary. Keep this formula stable for existing answers, or version the change. A receipt predating these journeys keeps its original seven hours. A new ticket, a dated access case and a timed group answer remain independent records.

## Availability study

The table counts eligible sign-ups at the start of an isolated one-member career for every ordered pair of distinct domestic cities. Each case tests a single synthetic fixture with 21, 24 or 25 days' notice on 22, 25 or 26 July 2026 respectively. Every case conserves the round trip in hours. The old baseline asks whether seven hours are free on that date only. No crowds, seat allocations, delayed wage payments or subsequent decisions enter this comparison.

| Pack | Opening | Pairs per day | Wednesday | Saturday | Sunday | Previous Wed / Sat / Sun |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| Germany | Regular | 1,122 | 1,074 | 1,074 | 1,086 | 1,122 / 1,122 / 0 |
| Germany | Trainee | 1,122 | 862 | 1,074 | 1,086 | 1,122 / 1,122 / 0 |
| Germany | Carer | 1,122 | 4 | 704 | 520 | 0 / 1,122 / 0 |
| Serbia | Regular | 110 | 110 | 110 | 100 | 110 / 110 / 0 |
| Serbia | Trainee | 110 | 110 | 110 | 100 | 110 / 110 / 0 |
| Serbia | Carer | 110 | 0 | 110 | 94 | 0 / 110 / 0 |

The 11,088 controls identify two balance risks. Carers have almost no midweek opportunities under their initial schedule. The one-day booking rule can make a short Sunday trip less accessible than a longer staged outing. Test these with real season calendars, employer changes, family support and repeated play before claiming career balance.

## Reproduction

Use an unused local fixture directory. The study imports the provided country packs directly. The second pack is available in the integrated workspace. The sample slot uses isolated German test fixtures. The native script copies it into an unused private profile and checks that the original file hash remains unchanged.

```sh
dotnet test Terrace.sln
dotnet run --project tools/qa/Terrace.CityStudy -- --grid src/Terrace.Application/Content/regional-rhine.json src/Terrace.Application/Content/regional-danube.json
dotnet run --project tools/qa/Terrace.CityStudy -- --slot Local-TERRACE/city-fixture
export TERRACE_DISTANCE_FIXTURE="$PWD/Local-TERRACE/city-fixture/sample.json.gz"
export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/city-ru"
mkdir -p "$TERRACE_CAPTURE_DIR"
TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 3200 --script "$PWD/tools/qa/phase8_group_trip_route.gd" -- --language=ru --window-size=1280x720 --qa-draw --group
```

Use a fresh capture directory per run. Omit `--group` for the express purchase. Add `--keyboard` for keyboard activation. The legacy `phase7_away_day_route.gd` route also checks the three pilot alternatives including group attendance, shift wages and family time.

The isolated Godot 4.7.2 Mono run on 16 December 2026 exercised a compressed initial load, the 21-hour sign-up, save and reload at Russian 1280×720 and English 1920×1080 with pointer input, and Russian 2560×1440 with keyboard activation. The English 1280×720 express purchase remained available. The original pilot route produced one attendance stamp for the group answer, one payment for the station shift and neither for the family choice. The native controls stop at reload for the synthetic German trip. CityTravelTests checks settlement, repeated saves, six altered records, the dated access case and the housing and employment conflicts separately.

## Two-match journeys · P8-103, P8-104 and P8-106

From the first away fixture in the existing personal calendar, choose another away match for the same club one to eight nights later. The home base and both grounds must belong to one covered country. The quote uses their actual assigned municipalities. A short transfer within one city uses the existing 10 km estimate. The offer is unavailable when either admission fails, the booking deadline passes, a stage has insufficient time or the actor lacks enough savings to pay the whole fare. The deadline uses the longer advance requirement of the outward and transfer legs. An applicant needs 52 health to allow for the first visit and still meet the next rail threshold. Attendance is checked separately on each date.

The simulated private fare consists of two 24-unit admissions and 0.045 per kilometre travelled, at the transport index. The return ticket includes the transfer and lodging. Accommodation costs five units a night and an extra two per intermediate weekday, at the local materials index. This differs from a pair of unrelated return journeys. A single booking checks affordability before touching funds and writes two linked payments. Existing personal tickets and group commitments are left in place. The group cannot also allocate the traveller a seat.

Each match reserves four hours plus one per started 150 km of its corresponding outward or homeward leg. A one-night stop adds the inter-city transfer to the second day. A longer stay distributes the transfer time over the intervening dates with one hour per day for accommodation. Classes, duties, family visits, other commitments and reserved travel can rule out a stopover. While away, the intervening dates are unavailable for local day actions. The daily agenda and the paired receipts reflect this. These rules model a packaged trip. They do not model employer leave or a real lodging market.

Format 48 is selected when a career has linked tickets. The new `AwayFirst` and `AwayReturn` travel values append to the existing enum. Earlier formats retain their ticket values and cannot contain these new entries. The loader checks the pair in order, dates, transport and lodging rates on the purchase date, hours, both ledger entries, private history references to both tickets and the three cities, and overlapping reservations. Independent older receipts keep their original price and hours. Version the formula or preserve a historical tariff if these constants change.

The scheduled journey is explicitly sold as non-refundable. A later work change may prevent one attendance without undoing the other or creating a false passport stamp. Fixture postponements, paid ticket exchanges and cancellation refunds, shared informal parties and a general admission inventory remain separate work. There is no public travel purchase or live service.

### Acceptance

Run `dotnet test Terrace.sln --filter FullyQualifiedName~ItineraryTests`. The controls include two dated fixtures, a same-city transfer, a late application, an unaffordable second ticket, a pre-existing independent ticket, a prior group departure in format 46, blocked household and study dates, a missed second match after changing employment, and seven malformed save variants.

Generate the isolated German sample as above, then substitute `tools/qa/phase8_itinerary_route.gd` for the native script and omit `--group`. The synthetic München → Augsburg → Berlin → München route covers 1,290 km. The visible price is 114.53 in transport and tickets plus 46.80 for seven nights. Savings move from 167.20 to 5.87. The first match requires five hours, the second nine. After booking, save and reload, check both tickets, advance to 18 July, reload on the 19 July stop, then advance past the other club's 24 July fixture to 25 July. The final save must contain two independent passport stamps and exactly two matching payments. Reopen the match diary and check the original sample hash.

On 16 December 2026 the detached build passed all 828 managed tests. The full itinerary route reached both stamps and both debits in Godot 4.7.2 Mono at Russian 1280×720 and English 1920×1080 with pointer input, and Russian 2560×1440 with keyboard activation. The source slot was unchanged in all three cases. These controls are independent of the historical league calendar.

## Belarus

Twelve settlement centres rounded to 0.01 degree from [GeoNames BY](https://download.geonames.org/export/dump/BY.zip), checked 17 December 2026 under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). BY.zip SHA-256 is `110c57222e31650c5147788e009e19ecefe1ae2b7582dda48c28df8c5fb62c61`. Preserve attribution for this adaptation. Game distance, time and prices are estimates. See [Berezina](PHASE_8_BELARUS.md) for city selection.

## Bosnia and Herzegovina

Twelve settlement centres were adapted from the [GeoNames BA country file](https://download.geonames.org/export/dump/BA.zip), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), reviewed 17 December 2026. SHA-256 `7dd9bbf49af05c4072e5a50420b387363bad6b05fc037a1c7fa8bc0b0f090733`. Coordinates were rounded to 0.01 degree. Identifiers distinguish the city of Doboj from other settlements of the same name. Distances, intracity transfers, lead times and prices are game estimates. Carry attribution with any export.

## Ibai

Fifteen more city centres rounded to 0.01 degree from the [GeoNames ES extract](https://download.geonames.org/export/dump/ES.zip), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). See [scope, pin and fictional boundaries](PHASE_8_IBAI.md). The additional 225 ordered domestic pairs include same-city trips. Existing cross-country restrictions still apply. Earlier checks of other packs remain historical samples.
