# Personal ticket gifts to group museums

This route extends P8-354, 359, 361, 362, 364 and 365 for one physical item type. It keeps the charity auction available as a competing choice. No group cash, personal money or restricted balance moves when a member makes a gift.

## Journey

1. Buy and use a personal admission. Open the stub from the personal passport or the ticket auction page.
2. Select a local museum. The person must be an adult, have one free hour and hold a joined, active membership at an existing local group of their club. Candidates and inactive or former members cannot submit gifts. A retired player cannot submit one either.
3. Review the recipient, match date, date of transfer, privacy and absence of payment. Keep the stub to leave the game state unchanged, or irrevocably donate it. A pending auction or sale excludes a gift. A failed auction allows immediate donation even during the waiting period for relisting.
4. The career retains the order, attendance stamp, private caption and one-hour receipt. The donor can open the same stub as a former owner. There is no second transfer. Later resignation leaves the museum's title intact.
5. The group receives the same item ID in its existing museum shelf, year index and exhibition workflow. Its accession is anonymous. A group user can inspect the fixture, current condition, dated intake condition, admission evidence and illustration, open the archive record and return, or revisit the original matchday. Opening and closing a show moves the same item between display and storage. The existing city exhibition preview understands the new object type.

## Data and checks

The transfer is recorded once under optional format 61. The private receipt includes the donor's authority at signing and exact evidence. The internal museum record links the group, stub and fixture only. It exposes no private trip, caption, payment, donor identifier or former auction details. The museum projection uses a separate restricted set of fields. Ordinary souvenirs still require a completed community event. No event, group attendance, exchange letter or collectible is fabricated for the gift.

The loader checks the two adjacent receipts, previous attendance and ownership, eligible status, dated group lifecycle, auction chronology, display ownership, duplicate items and matching privacy scopes. Historical permission relies on the recorded status and receipt because the game has no complete retrospective address or daily membership register.

Run `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~Ticket_gift` for preconditions and ownership conflicts, a real member and later resignation, open and closed exhibition round trips, unsold donation, compressed saves and tamper rejection. The native script starts from a fresh isolated local menu slot.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_ticket_gift_route.gd" -- --language=ru --qa-draw
```

The same journey uses `--language=en --keyboard` at 1920×1080. The native pilot uses Aida Karimova with a personal 10 July order and no group reservation. On 15 July she reviews the gift, keeps it once, confirms, opens the private record and reloads. North Stand Collective receives the ticket, opens its archive record, displays it once, closes the exhibition and revisits the correct match. The group still has zero attendance stamps for the visit.

Verification on this isolated tree passed 406 simulation tests and 579 persistence tests with zero skips. The build had zero warnings and errors. Godot 4.7.2 .NET on Intel macOS passed both museum journeys plus a Russian funded auction and an English unmet reserve. Audio used the dummy driver.

This does not add direct person-to-person gifts, exchanges, inheritance, group resale, HQ display cases, general collection search, specialist authentication or new item categories. The match image uses the existing ground illustration.
