# Guest admission and competing claims

## Scope

P8-103 to P8-106, P8-108 and P8-201 to P8-210 have a new domestic visitor allocation for registered German and Serbian city journeys. The allocation counts tickets assigned to the simulated travelling parties. Whole-stadium capacity, accessibility blocks, general public admission and season-ticket stock are outside this calculation. Home matches, cross-border matches, unsupported packs and already booked legacy fixtures keep their original treatment.

The fictional allocation follows the actual host municipality in [the city registry](PHASE_8_CITY_TRAVEL.md). Beograd, Novi Sad, Berlin, München, Dortmund, Hamburg and Frankfurt am Main receive eight places. Surdulica, Lučani, Ub, Loznica, Sinsheim, Spiesen-Elversberg and Heidenheim an der Brenz receive four. Other covered towns receive six. These are authored values for group sizes in this world. No real venue allocation or public travel service is asserted.

## Decisions and settlement

A paid transport order asks for the smaller of vehicle capacity and current travelling demand. The minimum request is one place so a group can prepay before the first individual signs up. A group must get at least one place to commit money. Earlier paid requests take priority. One place remains available for an independent buyer until the earlier of two days before the fixture and the route's reservation deadline. At release, an unclaimed place goes to the first outstanding request. Cancellation releases the group's entire claim immediately. The existing transport cancellation terms determine the refund. A place becoming available does not charge a second fare.

Passenger capacity, admissions and confirmed attendance can differ. The quote uses all three constraints, including the committee's ability to staff the trip. The group receipt shows transport capacity, issued admissions and the queue separately. An individual ticket or two-match journey checks the same inventory before any payment. The existing ticket or group fare includes entry. An independent traveller keeps their private ticket and cannot also consume a seat on a group list. A membership, payment or unconfirmed seat cannot produce a passport stamp. Access, boycott, health and calendar rules remain active. A sponsor who actually attended on a private ticket may later meet the existing shared-match condition for mentoring a fellow attendee or reviewing that match with a trainee. All other mentoring and review requirements still apply.

## Save guard

The first paid order using the new guest allocation selects format 51. A sparse per-fixture record stores the effective venue, allotment, release date and ordered requests. Each request references its original ledger debit and a dated receipt. A cancellation links back to the existing booking. Loading replays guarantees in issue order, accounts for same-day cancellation order, verifies charges and receipt ownership, and rejects duplicate attendees, excess allocations, mismatched venue terms, orphaned receipts and format downgrades. Maintain these historical terms if the allocation rules change. A fixture with earlier untracked away purchases keeps those commitments outside the new allocation.

## Verification on 16 December 2026

The detached solution built without warnings and passed 834 tests, including six guest-admission cases. They cover competing purchases, automatic promotion, same-day cancellation, a rejected two-match booking, a protected private ticket through a group return and ten altered saves. Isolated native saves produced by the preceding build in formats 25, 46 and 48 settled the original private, group and two-match journeys with no change to the original files.

Run the following from the project root using an unused directory.

```sh
dotnet test Terrace.sln --filter FullyQualifiedName~GuestAdmissionTests
dotnet run --project tools/qa/Terrace.CityStudy -- --quota-slot Local-TERRACE/guest-sample
export TERRACE_DISTANCE_FIXTURE="$PWD/Local-TERRACE/guest-sample/sample.json.gz"
export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/guest-ru"
mkdir -p "$TERRACE_CAPTURE_DIR"
TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 3200 --script "$PWD/tools/qa/phase8_itinerary_route.gd" -- --language=ru --window-size=1280x720 --qa-draw --guest
```

With a fresh capture directory, add `--release` to skip the personal purchase and watch the queue, or substitute `--desk` for `--guest` to open the competing group's receipt. The optional `--legacy FILE [FILE ...]` study accepts only private test saves predating this system. It reads them and advances in memory.

The six-place Augsburg control starts with groups of three and eight. The second group holds two places with six pending even though the vehicle has eight seats. The private buyer took the sixth place, booked the second match and later received two passport stamps in Godot 4.7.2 Mono at Russian 1280×720 and English 1920×1080 with pointer input and Russian 2560×1440 with keyboard activation. In separate Russian and English runs the unclaimed place passed to the waiting group on 16 July. Both individual offers then closed and six members travelled without a personal debit. The Russian 720p organization view showed the two admissions and the six pending requests. The dates belong to synthetic fixtures.

Open work includes a private waitlist, discretionary ticket transfers, independent ticket refunds, rescheduling, informal shared bookings and comparative balance over live seasons. These tests cover the first guest allocation, not every requirement in the linked ranges.
