# Architecture Overview

TERRACE uses a platform-independent C# simulation core. Godot provides rendering, input, UI, audio, and scene management only.

## Assemblies
- `Terrace.Core`: domain types and stable identifiers
- `Terrace.Simulation`: deterministic scheduling and match simulation
- `Terrace.Persistence`: JSON campaign persistence
- `Terrace.Application`: future commands and use cases
- `Terrace.Client`: Godot .NET presentation

## Initial daily order
For each calendar date crossed by an advance command, including the target date:
1. Advance the campaign date.
2. Resolve scheduled fixtures and record their historical results.
3. On the first day of a month, credit membership dues and record the ledger and history entries.

Recruitment and governance changes are explicit player commands in the first playable slice. Time advancement does not silently recruit members. Simulation rules and balance updates live in `Terrace.Simulation`; Godot only presents commands and state.
