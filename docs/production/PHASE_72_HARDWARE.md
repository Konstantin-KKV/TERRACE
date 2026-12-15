# TERRACE 7.2 · Desktop checklist

Record a result per target and revision. Save the original manifest independently of the transferred archive. Keep the executable, source revision, dependencies, input checkpoints and external library version identifiable by hash. Work in a fresh QA account with copies of saves. Never replace a player's real slots.

| Target | Current founder-route evidence | Remaining evidence |
|---|---|---|
| Intel macOS | Windowed Godot 4.7.2 Mono on macOS 14.3.1 x86_64, AMD Radeon Pro 5300, OpenGL compatibility and dummy audio. [Art results](PHASE_72_REMAINING_ASSETS.md) | Check the [acceptance matrix](PHASE_72_ACCEPTANCE_MATRIX.md) for the actual packaged revision. Human listening is separate. |
| Apple Silicon macOS | External pending | Run a native arm64 terminal, .NET SDK, Godot and game. Confirm the game process is Apple in Activity Monitor. Record translated runs separately. |
| Windows x64 | External pending | Launch the current executable on Windows, confirm an x64 process and repeat this checklist. Retain the verified transfer manifest and OS build. |

## Run on each available machine

Use the [desktop runbook](PHASE_71_PLATFORMS.md) for SDK setup, two-process Mac checks, Windows commands and checkpoint transfer. Use the actual 7.2 revision, a fresh output directory and 7.2 test saves. Include an older 7.1 save to test compatibility. Store a screenshot, log, checksum or reproduction steps beside each marked result.

1. **Validate transfer and export.** Check the trusted archive hash before extraction and verify the extracted package. On Mac use `build_macos_internal.sh` and `verify_macos_internal.sh`. On Windows use `export_windows_qa.sh` and `verify_windows_export.py`. Confirm that the executable launches from a copied directory with spaces and non-ASCII characters, without depending on the checkout. Check signatures, architecture, pack and managed files separately from launch results.
2. **Verify assets and type.** Check the built-in version first. Only the editor and explicitly marked internal editions should consult the private library. Verify Cyrillic, accents, numbers and dates. Inspect Inés Calderón and Ileana Ortúzar in the membership register. Check legible initials when the kit is disabled. Compare one intact and one deliberately damaged image in an isolated copy of the library.
3. **Exercise saves.** Record the resolved QA save directory, slot number, date, seed and visible organization. Create two distinct slots. Advance, replace one through the game and confirm that the other keeps its original digest. Restart the process, reload each slot and inspect the same meeting record, ledger, attendance and memberships. Run `--replay-save` on identical checkpoint copies using the same game revision. Compare next-day dates and digests, including compressed input. Keep both versions on any mismatch.
4. **Check controls and rendering.** Test English and Russian at 1280×720, 1920×1080 and 2560×1440. Record OS scale, actual frame dimensions, display refresh rate, renderer and device. Open a council file, navigate by keyboard, return by pointer, open the agenda, raise a motion and read its minutes. Check focus after returning, long names, scroll reach, clipping and modal input. In the stadium inspect a full display and an empty stand. Keep frame times from a normal run separately from screenshots.
5. **Listen.** Use a real audio output and the [listening sheet](PHASE_72_REMAINING_ASSETS.md). Record the output device, driver, playback mode and any interruption or level jump. Silent captures and dummy audio runs cannot verify sound.
6. **Hand off.** Repeat the [late-game handoff](PHASE_72_PLAYTEST_GUIDE.md) from a working copy. Record one reproduced failure or one completed journey with the user-facing result and evidence. Mark inaccessible targets, missing files and unavailable devices as pending.

## Repeat the native founder route from a prepared source build

Set `GODOT_BIN` to an absolute path for the native Godot .NET editor, and `TERRACE_DEV_LIBRARY` to the external catalog containing the 11 checked founder files. Use Bash or Git Bash at repository root after import and build. The editor must have access to a graphical desktop.

```bash
set -euo pipefail
out="$(mktemp -d "$PWD/Local-TERRACE/founders.XXXXXX")"
for size in 1280x720 1920x1080 2560x1440; do
  for lang in en ru; do
    dest="$out/$lang-$size"
    mkdir "$dest"
    TERRACE_CAPTURE_DIR="$dest" "$GODOT_BIN" --windowed --path src/Terrace.Client \
      --rendering-method gl_compatibility --resolution "$size" --max-fps 75 \
      --audio-driver Dummy --quit-after 4400 --script "$PWD/tools/qa/phase72_founders_route.gd" \
      -- --language="$lang" --qa-draw > "$dest/run.log" 2>&1
    grep 'GODOT FOUNDERS PASS .*48 photos .*11 singles' "$dest/run.log"
    if grep -Eq 'ERROR:|Unhandled exception|Missing interface key:' "$dest/run.log"; then exit 1; fi
  done
done
```

Record the reported window dimensions and inspect the PNGs. For a built-in fallback run add `--without-local-kit` after the argument separator. Expect 48 stable identities with initials, zero regional photographs and zero singles. Keep a separate result for the exported game.

| Build hash | Target and process architecture | OS, GPU, scale | Save and input hashes | Action | Result or pending reason | Evidence | Reviewer and date |
|---|---|---|---|---|---|---|---|
| | | | | | | | |
