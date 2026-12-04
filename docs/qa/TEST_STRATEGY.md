# Test Strategy

## Automated
- .NET domain and simulation tests
- JSON save/load round trips
- Fixture and calendar determinism
- Membership and transaction behavior
- No-action golden baselines: `tests/Terrace.Simulation.Tests/Baselines/harness{month,year,season}.txt` hold the harness output captured under the invariant culture before the Relationship Iceberg milestone (commit 6f37e6f). `HarnessBaselineTests` (in `BaselineCapture.cs`) fails if a campaign with no player action changes. Regenerate the files only for an intended change to no-action outcomes, and record why.
- Information visibility: player-facing projections (iceberg view, visible history, decision grounds) are rendered to text and checked for hidden-truth fragments and for other organizations' claims

## Runtime
- Headless .NET simulation harness
- Godot headless scene startup
- Future visual verification at 1920×1080 and 1280×720

A passing build is not treated as visual verification.


## Northern Circuit balance diagnostic

Run `dotnet run --project tools/Terrace.SimulationHarness -- --strategy-season --northern-circuit`. It compares the same four strategies across two seeds, using Northport Stand Assembly and the cash-poorest group, Brow End.

| Group | Host and prepare | Away and international | Community and culture |
|---|---:|---:|---:|
| Northport, ending cash | 35 | 85 | 240 |
| Brow End, ending cash | 65 | 25 | 40 |

Northport's hospitality produced eight appearances and +13 outgoing trust. Away travel produced six appearances and +10 outgoing trust. Community and culture produced 36 community impact. Brow End spent almost all of its cash on away travel and recorded six appearances. Its community strategy generated 70 community impact with a different schedule. The 16 runs had zero rejected commands and reconciled with the ledger. Outcomes in those measured columns repeated across seeds, although football scorelines changed with seed. These are one-season observations of the current economic rules.
