# Conversations after away matches

## Coverage and decisions

This increment addresses P8-108 in the two city networks covered by [guest admissions](PHASE_8_GUEST_ADMISSION.md). The actors and trip outcomes in the controls are fictional. All durations, thresholds and consequences here are game rules.

A shared booking by itself grants no acquaintance. The travel desk uses the same staffed attendance estimate and visitor limit whether an organization pays directly or its member takes a delegated duty. A private buyer may attend alongside that group without claiming a second place. Both characters need actual away passport stamps for the same fixture in the guest allocation. The witness needs a group stamp and a current voting role. The personal career can have a private or group stamp.

In **Group and people**, choose the group whose members travelled. An organizer leading the group or a community volunteer may offer an introduction after the first visit. Other regulars wait until they know the traveller by sight from two shared trips. The invitation opens the day after the match and lasts through day 14. It requires the same home town, willingness on both sides, no conflicting attendance or completed community engagement that day and two hours in the personal calendar. The person can decline. Existing mutual acquaintances retain their ordinary interaction.

Accepting introduces the two people. Existing trust and affinity remain intact. A later conversation needs another trip after that meeting and evidence relevant to it. An organizer who personally arranged the transport can hear from someone who used it. If that trip carried everyone, the witness can gain up to three trust points based on attendance. If anyone was left behind, this conversation earns no bonus. In the absence of that duty, the traveller can share an entry from this match in their own album. People with logistics experience respond to travel notes or ticket collections. People with cultural experience respond to match memories or reports. Shared interests can add two affinity points in the witness's direction only. An unrelated entry has no such effect. A single visit cannot be repeated for points. Nobody automatically joins a group, pays, makes friends or loses club loyalty.

## Persistence and bounds

The personal commitment uses the existing meeting type and stores the fixture as its subject. Every receipt links the actor, organization, guest, fixture, both stamp records and, for subsequent meetings, the dated duty or album record. An empty audience keeps the record out of the public archive. The private caption itself stays in the album. Reload checks the ordered links, record identifier, two hours, eligible dates, earlier encounter and any source before accepting the record. The commitment exists only for trips with a version 51 visitor allocation. Existing saves without introductions do not need a rewrite. A build predating this update cannot interpret the new meeting receipt.

The invitation models consent through travel history, roles, ties, locality and recorded commitments. It does not simulate a complete NPC hourly calendar. People who travelled purely independently cannot currently offer an invitation to one another. Meeting after a shared match grants no rights over the other person's work, membership or personal finances. The creative link here covers sharing an earned album entry. Independent editorial commissions and a fuller personal history of club attachment remain separate acceptance work.

## Reproduction

Run the following inside the project with Godot Mono and the private development library configured. Use a fresh capture directory for independent evidence.

```sh
dotnet build Terrace.sln
dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~GuestAdmissionTests
dotnet run --project tools/qa/Terrace.CityStudy -- --quota-slot Local-TERRACE/conversation-sample
export TERRACE_DISTANCE_FIXTURE="$PWD/Local-TERRACE/conversation-sample/sample.json.gz"
export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/conversation-ru"
mkdir "$TERRACE_CAPTURE_DIR"
TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 3200 --script "$PWD/tools/qa/phase8_itinerary_route.gd" -- --language=ru --window-size=1280x720 --qa-draw --guest --introductions
```

The native route uses an isolated profile. It buys two tickets, visits Augsburg and Berlin, checks both stamped visits, opens the membership journal, accepts a time-limited invitation, checks the private receipt and absence of an extra debit, then reloads the meeting.

The isolated development build passed 387 simulation and 453 persistence checks, including successful and oversubscribed delegated journeys, mismatched and matching album interests, refusal, expiry and changed receipts. Godot 4.7.2 Mono passed this route in Russian at 1280×720 and English at 1920×1080 with pointer activation, plus Russian at 2560×1440 with keyboard activation of the invitation. The test selects the group using the native option signal. The isolated control uses the atlas fallback for German city names. Localized aliases require the integrated regional packs.
