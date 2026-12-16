# P8-107 · Returning personal away tickets

## Scope

This increment covers voluntary returns before travel, a missed first departure and giving up the second admission while already away. It reuses individual rail and express orders, paired fares, the personal calendar and the [visitor allocation](PHASE_8_GUEST_ADMISSION.md). All percentages, cutoffs and hour values are fictional game rules.

| Decision or outcome | Settlement | Calendar and admissions |
| --- | --- | --- |
| Cancel with four or more days to go | 80% of each affected debit | Release each admission and all unused travel days |
| Cancel one to three days before departure | 40% of each affected debit | Release each admission and all unused travel days |
| Outward journey prevented by actual health or time conflict | Outward payment spent, 25% of the connecting fare credited | No visit on either date, the second admission returns to the pool |
| Surrender the second stadium admission after setting out | 10% of the second fare | Earlier attendance remains. Lodging and return transit remain committed. Three hours for the second match become free. |

Before the first match either leg returns the entire pair. The first departure date controls the percentage for both legs. Credits round down to cents per ticket. The game shows the refund and retained amount before confirmation. The player can keep the booking instead. A stale preview, duplicate return or attempted new order for the same fixture cannot produce extra money or another seat. An unrelated fixture during a released stopover may be booked. A missed departure does not rewind a settled first match. A stadium access refusal alone does not establish a missed train.

The original debit and booking always remain. The return is a separate private receipt and positive cashbook line for the same character. A returned visitor place releases directly to the paid queue in order. The calendar remains independent of organization mode. Membership never turns a cancelled ticket into attendance. No change was made to organization-owned bookings, home admissions or terms already charged.

## Persistence and evidence

Only an actual ticket return needs format 52. Existing numerical outcome values keep their order. Two appended outcomes use the existing outcome reference and the original guest order's return date. The new reader accepts earlier bookings as written. Replay checks the private receipt, exact amount, credited owner, paired legs, dated cancellation, stamp exclusion and guest queue. The acceptance tests include a changed credit, missing reference, cleared return date, downgraded format and an alternative booking through the next payday.

Run the fixture builder and native command from [the guest admission checks](PHASE_8_GUEST_ADMISSION.md) with one additional argument per clean profile.

* `--guest --refund` backs out, confirms from the second ticket, loads both credits, advances through the two fixtures and verifies zero personal stamps and six first-match admissions.
* `--guest --partial` visits the first match, returns only the second admission, reloads and verifies a single personal stamp.
* `--guest --refund --keyboard` uses keyboard activation for the confirmation controls.

Use `dotnet test Terrace.sln --no-build` after building the checkout. The managed cases live in `tests/Terrace.Persistence.Tests/GuestAdmissionTests.Refunds.cs`.

## Open acceptance

A true fixture postponement with coordinated rebinding of club and venue calendars, paid schedules, guest release dates and paired travel remains open. Same-match rebooking, individual resale, and a change of destination en route remain outside this increment. A fresh booking is possible for other fixtures when time and money permit. These tests use synthetic dates in a domestic campaign.

## Focused evidence

On the isolated Godot 4.7.2 Mono build, the Russian 1280×720 pointer and 2560×1440 keyboard confirmation runs passed. Returning both tickets five days before the first departure refunded 129.05 of 161.33 and retained 32.28. Six guests still attended the first match using the released allocation. The independent character attended neither fixture. The English 1920×1080 pointer run surrendered the second admission after the first visit. The second debit of 132.01 yielded a credit of 13.20, with six return hours still reserved. The first stamp survived reload and the second fixture did not produce another one.

All 19 admission checks passed, including seven new return cases. The alternative-trip control initially tried a five-hour journey on a four-hour Sunday. Scheduling correctly refused it. The revised control uses an available Tuesday and verifies both the resulting visit and a later payday.
