# Handoff

Work from `/Users/konstantinkopenkin/Desktop/Terrace-directive-3` on `codex/directive-3`. The branch starts from Directive 2 baseline `e1f2369`. Verify the working tree and remote tip before new edits. The original workspace is `/Users/konstantinkopenkin/Desktop/Terrace`.

Run the regression suite from repository root with `GODOT_BIN` set to the installed Godot Mono binary.

```sh
bash tools/qa/verify_live_campaign.sh
python3 tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json
```

The status matrix and roadmap are the entry points for the next implementation block. Use the actual runtime for review. The local evidence bundle identifies captures by screen, locale and size. Production Kit files, raw asset inventories and assistant session logs stay local.

[Campaign state](CAMPAIGN_STATE.md) · [Requirements](REQUIREMENT_MATRIX.md) · [Roadmap](DEVELOPMENT_ROADMAP.md) · [Screen atlas](../design/SCREEN_ATLAS.md)


Current evidence covers both interface languages. Matchday includes a selected fictional home sector, a saved stand design and its live outcome. The rented headquarters opens the calendar, assembly, archive, banner inventory, stand workshop and atlas directly. Its activity line links to the group’s record. Voluntary retirement and return are saved as separate career commitments. Main grounded work still includes broader campaign progression, wider economy and diplomacy, documentary art integration and independent closed-alpha playthroughs.

Use [platform verification](../qa/PLATFORM_VERIFICATION.md) for the latest fully observed platform checks. The Godot Mono shutdown issue was intermittent on Linux after successful gameplay assertions. Linux debug QA drains pending managed finalizers before the engine shuts down. [Godot issue 119984](https://github.com/godotengine/godot/issues/119984)
