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
