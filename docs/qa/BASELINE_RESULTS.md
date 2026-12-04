# Directive 3 starting baseline

The isolated worktree starts at `e1f2369`. The host is macOS x86-64 with .NET SDK 8.0.134 and Godot 4.7.2 .NET. Current campaign saves write version 16 or 17. The loader accepts versions 1 through 17 and checks version-specific data. [Save format](../architecture/SAVE_FORMAT.md)

The first fresh checkout exposed a missing import prerequisite in the native regression command. Godot had no compiled PT font resources and the workshop route did not finish. An editor import followed by a fresh run produced 305 passing .NET tests, all 33 native regression routes, both scripted strategy reports and deterministic simulation comparisons. The QA runner now carries out the import itself.

```sh
/Applications/Godot.app/Contents/MacOS/Godot --headless --path src/Terrace.Client --editor --import
GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot bash tools/qa/verify_live_campaign.sh
```

The previous visual inventory is a local set of 80 genuine client screenshots from the same commit at 1920 × 1080. The comparison includes main menu, all campaign workspaces, career and worked gameplay examples. The native screenshots for Directive 3 form a separate local atlas. [Development checkpoints](../production/DEVELOPMENT_STATE.md)

## Directive 4 starting point

Source `0e21d743f7fbb0e6d0c9bed2e1fa7b92f95123ac`, 5 December 2026. Godot 4.7.2 Mono imported the project. The debug solution build reported zero warnings and errors. The test runner passed 206 simulation tests and 132 persistence tests. All 53 entries in the native regression runner finished, including the English/Russian ticket, council, stadium editor, public archive, inaccessible observer records, cancelled away booking, campaign reload and lease flows. The runner finished with `Live pilot checks passed.` The prior native gallery contains 138 PNGs; use the route, locale, viewport and saved state to pair comparisons.

A clean archive of this exact revision produced the following September 12 snapshots after 73 live-simulator days. The three campaign names identify isolated generated fixtures.

| Campaign | Seed | Version / encoding | Organizations / fixtures / history | Bytes | SHA-256 |
|---|---:|---|---|---:|---|
| Pilot | 2026 | 16 / JSON | 2 / 12 / 41 | 65,728 | 04a1202466339051f40c5d06dcf37d34187219704eb6120bd731c16cf72d297f |
| Two divisions | 99 | 16 / JSON | 6 / 24 / 149 | 208,626 | 5756ed25bd8ec7ea4df56d6f12966ae773ac45b4f711afa9b5534b3e34f55c0f |
| Northern Circuit | 2026 | 16 / gzip | 14 / 48 / 373 | 83,246 | 52618c12e0f2ed6be84424c936396ed07ce572a2f19c4062acb0a1a0692af4e6 |

The private QA bundle stores the three inputs and baseline log under `TERRACE-Directive-4-QA/baseline`. The previous 50-year Northern Circuit benchmark remains a separate stress fixture.
