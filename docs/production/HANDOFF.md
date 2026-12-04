# Handoff

Work from `/Users/konstantinkopenkin/Desktop/Terrace-directive-3` on `codex/directive-3`. The branch starts from Directive 2 baseline `e1f2369`. Verify the working tree and remote tip before new edits. The original workspace is `/Users/konstantinkopenkin/Desktop/Terrace`.

Run the regression suite from repository root with `GODOT_BIN` set to the installed Godot Mono binary.

```sh
bash tools/qa/verify_live_campaign.sh
python3 tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json
```

The status matrix and roadmap are the entry points for the next implementation block. Use the actual runtime for review. The local evidence bundle identifies captures by screen, locale and size. Production Kit files, raw asset inventories and assistant session logs stay local.

[Campaign state](CAMPAIGN_STATE.md) · [Requirements](REQUIREMENT_MATRIX.md) · [Roadmap](DEVELOPMENT_ROADMAP.md) · [Screen atlas](../design/SCREEN_ATLAS.md)
