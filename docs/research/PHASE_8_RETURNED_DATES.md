# P8-107, P8-108 and P8-110 · After the journey

## A date released by a ticket return

The match page keeps the [refund receipt](PHASE_8_PERSONAL_RETURNS.md) visible. Within the normal 28-day window it can also offer a family day or a local station shift. The usual age, health, time, household and wage rules apply. Nothing is paid in advance. The personal decision journal offers the local choice until the day before the match and keeps the selected commitment afterwards.

A pre-departure return frees both dates. A missed outward connection frees the later date. A traveller already away still has lodging and a journey home, so surrendering only the second admission cannot also book a shift or family day back home. None of the returned dates can become a group place for the same person. A local choice never stamps a passport, removes a refund, or earns an away visit.

A replacement decision cites the existing private return receipt. Loading verifies that the surrender came first, including on the same day. The earlier guard on overlapping travel remains in force. The change uses the existing format 52, with no fields added. A prior build cannot interpret a local replacement for a returned booking.

## The private meeting record

From **My story → Groups → After the trip**, the owner can inspect the meeting, visit date, town and ground, open the exact personal stamp and return to the same entry. The link uses [the meeting's recorded evidence](PHASE_8_GUEST_CONVERSATIONS.md), including both stamps and any source for a later conversation. It exposes no other traveller's stamp or private album caption. A booking, a different character's evidence or an unrelated history entry cannot supply the link.

## Reproduction

Use the isolated slot and command in [the admission study](PHASE_8_GUEST_ADMISSION.md). Choose a fresh capture directory for each run of `tools/qa/phase8_itinerary_route.gd`.

| Arguments | Checks |
| --- | --- |
| `--guest --refund --local` | First date worked, second spent with family. The shift paid once. Six guests still travelled, with no personal stamp. Both receipts remain after save and reload. |
| `--guest --partial` | The return trip stays booked and local alternatives remain closed. |
| `--guest --introductions` | The private receipt opens the correct personal stamp, then restores the selected event and keyboard focus. |

The controls passed on Godot 4.7.2 Mono in Russian at 1280×720 and English at 1920×1080 with pointer and keyboard activation across the two routes. The partial return passed at Russian 2560×1440. A first automation run reloaded before saving the two local decisions. The route now saves and checks them before loading. Run `dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~GuestAdmissionTests` to check the admission, local decision, stale evidence, history order and private lookup controls.
