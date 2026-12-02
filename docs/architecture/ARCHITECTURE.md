# Architecture Overview

TERRACE uses a platform-independent C# simulation core. Godot provides rendering, input, UI, audio, and scene management only.

## Assemblies
- `Terrace.Core`: domain types and stable identifiers
- `Terrace.Simulation`: deterministic scheduling and match simulation
- `Terrace.Persistence`: JSON campaign persistence
- `Terrace.Application`: future commands and use cases
- `Terrace.Client`: Godot .NET presentation

## Initial daily order
1. Calendar advance
2. Scheduled fixture resolution
3. Historical event recording
4. Monthly membership income transactions
5. Monday recruitment processing

This order is deterministic and will be expanded and documented as systems grow.
