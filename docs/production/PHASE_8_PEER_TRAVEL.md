# Phase 8 · A turn on a full away vehicle

## Scope and evidence

This is narrow progress on P8-076, P8-100, P8-104 and P8-203. The simulation covers registered Rhine and Danube NPC groups. The controls use the linked start at `2128a623b8c10fe276e0176578bc43c1d05f3c1a`. The two seeds give limited evidence about participation. They do not establish long-term retention, enjoyment, global balance or full acceptance of those requirements.

The final place used to fall to a stable identifier when ordinary members had exactly the same rank. Now a peer still waiting after two documented full vehicles can have a turn. Both earlier trips must be in the preceding year, on different dates, after that person's last paid away attendance for the group. The peer who waits today must have actually ridden on both trips and have no later vehicle refusal. A peer with recorded refusals in two seasons within the current five-year review window keeps their place. This guards against creating the third season that can trigger the existing exit review.

Only one exchange can occur. The order among everyone else, access checks, ticket claims, seats, fare and confirmation stay intact. The travel contact, leader, organizers, veterans and people who stepped back are protected. Negative trust with the leader or between the two peers rules the exchange out. Player-controlled clubs, the career member's group, outstanding mandates, the established travel rota, a live leadership issue or dispute, and a volunteer offer or refusal keep their existing rules. The exchange creates no artificial withdrawal, resignation, trust change, membership, cash or extra seat.

The preview and settlement use the same allocator. Settlement records a private `NpcAwayPeerTurn` only after the actual passenger list and current vehicle exclusion. The six references identify the group, matchday outcome, rider, waiting peer and two previous shortage records. The deterministic receipt uses no campaign random draw. Existing private shortage validation checks the full paid vehicles. Loading checks the exchange against those records and rejects a repeated witness or an intervening paid ride. The campaign format is unchanged and old histories gain no invented evidence.

## Matched linked campaigns

The existing `CircuitHorizon` starts with Niš and alternates the selected group with Dresden each July. Both runs include 48 registered German and 19 registered Serbian groups. The final window runs after 1 July 2035 through 1 July 2036 inclusive. A pair means one person in one group. Denials count only named passengers in private vehicle shortage records. Riders count paid away attendees. The ratio's numerator counts pairs with two or more denials and zero rides in the window. Its denominator counts all pairs with at least one denial. Turn and shortage exit counts cover all ten years. Each arm had zero groups with nonpositive cash at year ten.

| Seed | Version | Paid rides | Distinct rider pairs | Denials | Repeatedly denied without a ride | Turns | Shortage exits |
|---|---|---:|---:|---:|---:|---:|---:|
| 99 | Control | 459 | 228 | 467 | 70 / 221 | 0 | 219 |
| 99 | Protected turn | 477 | 234 | 447 | 59 / 211 | 69 | 217 |
| 2026 | Control | 433 | 197 | 427 | 60 / 201 | 0 | 210 |
| 2026 | Protected turn | 456 | 201 | 438 | 59 / 207 | 60 | 214 |

An initial variant without the two-season protection yielded 65 / 215 and 55 / 209, with 220 and 213 exits. The protected version reduced the pooled rate from the control's 130 / 422 (30.8%) to 118 / 418 (28.2%). Seed 2026 still had 11 more denials and four more exits than its control. Across both seeds cumulative exits rose from 429 to 431. Two different simulated seasons can produce different bookings and turnover. A smaller unserved group does not imply a uniform improvement or eliminated scarcity.

## Reproduction

Build the study on the control revision and this revision separately. Use an unused absolute directory in each checkout and a different value of `ARM` for each revision. The protected build reads all four checkpoints with the same measurement code.

```sh
dotnet build tools/qa/Terrace.CityStudy -m:1 -c Release
study=tools/qa/Terrace.CityStudy/bin/Release/net8.0/Terrace.CityStudy.dll
for seed in 99 2026
do
  dotnet "$study" --linked "$OUT/$ARM-$seed" "$seed" 10
done

dotnet "$study" --peer-study "$CONTROL/control-99/year-10.json.gz" "$CONTROL/control-2026/year-10.json.gz" \
  "$OUT/protected-99/year-10.json.gz" "$OUT/protected-2026/year-10.json.gz"
dotnet "$study" --peer-slot "$OUT/protected-99/year-5.json.gz" "$OUT/protected-peer.json"
dotnet test Terrace.sln --no-restore -m:1
```

All 406 simulation and 551 persistence tests passed on this branch. `PeerTravelTests` checks the actual private allocations, paid outcomes, passport stamps, the protection for prior denials, round trip and rejection of a repeated witness even with a recomputed event identity. The linked study loads and verifies years 1, 5 and 10. The new reader accepted both old year-10 control slots.

## Native inspection

Build the .NET client and import the project first. Set `TERRACE_DEV_LIBRARY` to the local production library. Run with `lang=en` and `size=1440x900`, then `lang=ru` and `size=1280x720`.

```sh
mkdir -p "$OUT/final-$lang"
TERRACE_QA_CAREER_SLOT="$OUT/protected-peer.json" TERRACE_CAPTURE_DIR="$OUT/final-$lang" \
  TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed \
  --max-fps 75 --rendering-method gl_compatibility --resolution "$size" --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_peer_route.gd" --quit-after 3200 -- "--language=$lang" --qa-draw --capacity
```

The study switches only the selected organization on a new copy of the real year-five checkpoint. Godot 4.7.2 .NET passed both routes. The private Mlinari 12 archive shows Jelena Tomić missing out on 9 November 2030 and 25 January 2031. The link opens Šest Lukova against Zeleni Točak on 24 May 2031. Jelena travelled and Jasna Rajković stayed home. Three of five attended for 65.99, with three tickets issued from a guest allocation of eight. Both localized captures `01-peer.png` and `02-match.png` were visually checked. In-game save and reload preserved the date, ledger, plans and full history. The source copy's hash remained unchanged.
