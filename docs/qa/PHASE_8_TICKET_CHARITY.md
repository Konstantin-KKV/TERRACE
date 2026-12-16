# Personal ticket auction and local court fund

This is one playable route for P8-052 and P8-363, with supporting work on P8-351–359, 362, 364 and 365. Everything takes place within the fictional campaign. No money or information leaves the game.

## Ownership and the offer

The personal passport links to a used-stub box once an individually paid trip earns its own stamp. A ticket is derived from the exact order, receipt, fixture and witnessed attendance. A deterministic ID keeps the same paper in an older save and through unsuccessful listings. The player's private text, stamp and access to the order always stay with the original holder. Group stamps, unused orders, returned tickets, missed trips and self-authored captions confer no physical ticket.

The inspection shows a ground illustration, match and score, usage date, condition, evidence and ownership. An away package proves the trip while leaving the issuing desk uncertain. There is no claim of an authenticated collectible. Wear, elapsed years, an away stub's local scarcity, type of receipt, a first visit and a one-goal match influence the guide. Browsing and pricing neither mutate the career nor draw from the live random sequence.

An adult at the local venue can spend one free hour and pledge the stub to a three-day auction. Choose a low, estimated or higher reserve before offering. A single active lot prevents overlapping commitments. Local adult supporters eligible at registration form the invited circle, excluding the seller. Invitations are recorded at listing so later moves do not rewrite old sales. Each invitee may decline or submit a dated offer subject to a finite monthly collector allowance. Settlement chooses the highest qualifying amount, then earliest date and a stable ID for ties. An unmet reserve leaves the owner unchanged with a seven-day relisting delay. A paid transfer permanently blocks sale by the former owner.

## Restricted purpose

The beneficiary is an independent local court project tied to the home venue. Its ledger is separate from ordinary club, branch and career balances. The entire winning amount posts to the project. It can only pay for an actual spare supervised football or fitness place at the prevailing materials rate. A personal booking has priority. The timetable accounts for the sponsored attendee. Staff, fixture clashes, available seats, local residence, adult consent, community obligations and a 28-day interval between grants to one resident are checked before any charge. Unspent money stays restricted. There is no general expense, redesignation or payout command.

Format 59 is selected only at the first listing. Loading replays the ticket evidence, dated bids, allowance, eligibility, owner, listing order, restricted money movements, empty seats and linked private records. Missing registers, duplicate sales, forged buyers, diverted credits and unattached debit entries are rejected. Historical locality is evidenced by the recorded invitation or grant. This subsystem has no independent address-history service.

## Reproduction

Run `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~Ticket_charity`. The tests cover old-format inspection, group and missed attendance, a refunded trip, active and unsold reloads, relisting, a sale while controlling a group, multiple tickets and collector allowances, grant priority and tampering.

After a Godot .NET import and `dotnet build Terrace.sln`, use a fresh capture directory for each native route.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_ticket_charity_route.gd" -- --language=ru --qa-draw
```

With the default pilot, Nikita buys and uses a home ticket. The 15 July listing transfers on 18 July. The optional `--high` route waits another day before offering, producing an unmet reserve and later relisting eligibility. Use `--language=en --keyboard` for focused keyboard activation. The script starts at the main menu and uses an isolated save path.

## Verified checkpoint

On this worktree the solution built without warnings and passed all 406 simulation and 576 persistence tests. Godot 4.7.2 .NET on Intel macOS passed both journeys in Russian at 1280×720 and in English at 1920×1080 with keyboard activation. The successful run credited 18 fictional units. Three attended places cost 8, 4 and 4, leaving a restricted balance of 2. In the high-reserve run five bids topped out at 16 against a minimum of 17. The seller kept the stub and could relist on 26 July. Audio used the dummy driver.

## Limits

Only individual ticket stubs and one municipal purpose are supported here. The inspection uses the approved ground illustration as its fallback image. Collector allowances are simulated monthly spending limits, separate from a complete NPC household economy. Player-side bidding, commercial sales, specialist markets, gifts, inheritance, other physical objects, provenance disputes, extended search, wishlists and display cases require further work.
