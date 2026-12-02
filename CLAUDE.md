# TERRACE — Development Instructions

## Project
- Repository: `/Users/konstantinkopenkin/Desktop/Terrace`
- Platform: macOS development; Windows first commercial target; Linux where practical
- Engine: Godot 4.7.2 .NET
- SDK: .NET 8.0.134
- Primary architecture: platform-independent C# simulation core with Godot presentation

## Rules
- Treat `docs/product/MASTER_SPECIFICATION.md` as the authoritative product specification.
- Keep gameplay state and rules in `Terrace.Core` / `Terrace.Simulation`, never in Godot scene nodes.
- Use stable typed IDs and controlled seeded randomness.
- Preserve historical events; never overwrite their records.
- Distinguish verified data, unverified research, and fictional placeholder data.
- Do not claim a feature implemented, tested, or visually verified until evidence exists.
- Run focused tests and the headless harness for every milestone.
- Preserve unrelated working-tree changes and never perform destructive Git operations without authorization.

## Repository map
- `src/Terrace.Core`: domain types and invariants
- `src/Terrace.Simulation`: deterministic campaign scheduling and events
- `src/Terrace.Persistence`: save/load (to be expanded)
- `src/Terrace.Application`: use cases and commands
- `tests/`: automated tests
- `docs/`: product, architecture, design, research, and QA records

## Validation commands
- `dotnet test Terrace.sln`
- `dotnet run --project tools/Terrace.SimulationHarness` (after it is created)
