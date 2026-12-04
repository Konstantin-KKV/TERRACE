# Directive 3 starting baseline

The isolated worktree starts at `e1f2369`. The host is macOS x86-64 with .NET SDK 8.0.134 and Godot 4.7.2 .NET. Current campaign saves write version 16 or 17. The loader accepts versions 1 through 17 and checks version-specific data. [Save format](../architecture/SAVE_FORMAT.md)

The first fresh checkout exposed a missing import prerequisite in the native regression command. Godot had no compiled PT font resources and the workshop route did not finish. An editor import followed by a fresh run produced 305 passing .NET tests, all 33 native regression routes, both scripted strategy reports and deterministic simulation comparisons. The QA runner now carries out the import itself.

```sh
/Applications/Godot.app/Contents/MacOS/Godot --headless --path src/Terrace.Client --editor --import
GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot bash tools/qa/verify_live_campaign.sh
```

The previous visual inventory is a local set of 80 genuine client screenshots from the same commit at 1920 × 1080. The comparison includes main menu, all campaign workspaces, career and worked gameplay examples. The native screenshots for Directive 3 form a separate local atlas. [Development checkpoints](../production/DEVELOPMENT_STATE.md)
