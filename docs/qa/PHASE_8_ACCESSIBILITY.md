# Household notices and stadium preferences · 9f1121d

Intel Mac, Godot 4.7.2 .NET, compatibility renderer and local art. Each run created a separate disposable profile. Russian used 1280×720 and English used 1920×1080.

- Run `python3 -B tools/qa/phase8_native.py --only brief pantry pantryhold match still` after building Terrace.sln. Ten runs, 72 captures. On 24 August Vera spent 19 against a household bill of 27. Holding the collection left health at 95. Supplying groceries kept it at 100. In the first branch, choose brief notices, cancel a reversal, return to the menu, continue and switch back. Compare the save, dates, deficits and displayed health and support costs. Brief notices are an optional presentation preference. A missing key retains the detailed view.
- Use the command below twice per language with and without `--shortfall` in a fresh capture folder each time. It buys an actual revision and an edition. The first run before the fix still rendered mask 255 at detail 2 after reducing smoke. The fixed path shows 125 at 1, 60 at 1 and 60 at 0. Cancelling leaves the reduced mask intact. Flash suppression alone leaves 190 at 2. Restoring shows 255 at 2. Inspect 03c and 03d. The stage instance and paid snapshot stay identical. Only the original permitted layers can be restored.
- Four display runs reached the post-match and reloaded reviews, including day, night, goal and whistle. Two actual holders for two required, cost 40 plus 48, quality 33. With three required the same two holders gave a partial result, cost 60 plus 48, quality 23. The latter replay retained scarves only, mask 16. An earlier diagnostic omitted the two-revision recipe and expected a complete display for a three-person order. The scenario now explicitly uses the matching setup.
- Run the same engine command with `phase73_audio_route.gd` and replace the final `--wave-eight` with `--layer-probe`. Two runs exercised legacy v2 mute, independent channels, reduced motion overrides, keyboard, replay and save. Both dummy driver recordings were 10.031 s at 44.1 kHz. No human listening or other platform claim. The mixer probe uses synthetic cues. The separate display route uses actual matches.

```sh
export TERRACE_CAPTURE_DIR="$(mktemp -d "$PWD/Local-TERRACE/p8/review.XXXXXX")"
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
lang=ru
size=1280x720
"$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution "$size" \
  --rendering-method gl_compatibility --audio-driver Dummy --quit-after 14000 \
  --script "$PWD/tools/qa/phase8_live_effects_route.gd" -- --language="$lang" \
  --qa-draw --window-size="$size" --wave-eight
```

416 simulation and 883 persistence tests passed with no skips. All 15 observer tests passed. Replaying the result checker over stored log hashes and capture inventories covered 92 distinct case and language pairs with 580 images across revisions. This last number is historical coverage. Universal scene coverage, human assessment, physical speaker output and other hardware remain open.
