# Phase 7.1 · desktop verification

This is an internal test procedure. Record the runtime commit, source status, OS version, processor, GPU, renderer, SDK and engine versions for each run. Keep evidence for each target separately. An empty evidence cell stays open.

| Target | Evidence available when preparing the procedure | Still required |
|---|---|---|
| Intel macOS | The 7.1 development routes in [Events](PHASE_71_EVENTS.md) opened real windows in both languages and verified different archived outcomes. | Bind the final exported app, save checks and gallery to their exact revision in the [acceptance matrix](PHASE_7_ACCEPTANCE_MATRIX.md). |
| Apple Silicon macOS | No native arm64 host available here. | Execute the shared routes and the exported app on Apple hardware with native processes. Binary slices alone establish packaging only. |
| Windows x64 | Four manifest fixture tests passed on the Intel Mac. [Older CI results](../qa/PLATFORM_VERIFICATION.md) describe earlier code. | Run the current executable in Windows, perform the save transfer and native journeys, retain results. |

## Shared source and save check

Use a fresh QA account and the same clean Git revision on each desktop. Keep real profiles and original checkpoints untouched. Install .NET 8 SDK, Python 3, Git, Godot 4.7.2 .NET and the matching Mono export templates for the target. Use Bash on macOS and Git Bash on Windows. The commands require `python3` on PATH. Set `GODOT_BIN` to an absolute native path. Windows needs the editor ending in `_console.exe`, using forward slashes such as `C:/Godot/Godot_v4.7.2-stable_mono_win64_console.exe`. Run from the repository root in one shell with a visible desktop.

```bash
set -euo pipefail
test -z "$(git rev-parse --show-prefix)"
test -f Terrace.sln
if test "$(uname -s)" = Darwin; then
    export GODOT_BIN="${GODOT_BIN:-/Applications/Godot.app/Contents/MacOS/Godot}"
fi
: "${GODOT_BIN:?Set GODOT_BIN to the .NET editor}"
mkdir -p Local-TERRACE
out="$(mktemp -d "$PWD/Local-TERRACE/platform.XXXXXX")"
echo "$out"
{
    git rev-parse HEAD
    git status --short
    uname -sm
    dotnet --info
    "$GODOT_BIN" --version
} | tee "$out/host.log"
"$GODOT_BIN" --headless --path src/Terrace.Client --editor --import 2>&1 | tee "$out/import.log"
dotnet build Terrace.sln 2>&1 | tee "$out/build.log"
dotnet test Terrace.sln --no-build 2>&1 | tee "$out/tests.log"
python3 -B tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json
harness=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
dotnet "$harness" --return-slot "$out/return.json"
```

For transfer testing, supply copies of the same four campaign files under `Local-TERRACE/p71/{baseline,final}/seed99/council/council-{1,50}.json`. Keep the original compressed bytes even when the extension is `.json`. Record their hashes on the originating host and compare on receipt. Missing historical checkpoints leave the transfer check open. The fresh invitation and playable routes can still run independently.

```bash
for slot in "$out/return.json" Local-TERRACE/p71/{baseline,final}/seed99/council/council-{1,50}.json
do
    test -s "$slot"
    python3 -c 'import hashlib,sys; print(hashlib.sha256(open(sys.argv[1],"rb").read()).hexdigest(),sys.argv[1])' "$slot"
    dotnet "$harness" --replay-save "$slot"
done | tee "$out/replay.log"
test "$(grep -c '^SAVE REPLAY PASS ' "$out/replay.log")" = 5
```

For each matching input hash compare the next date and digest across machines using the same game revision. [SaveReplay](../../tools/Terrace.SimulationHarness/SaveReplay.cs) loads each original and a compressed round trip, advances both by one day and checks equality. Distinct balance revisions may change next-day outcomes. Keep differing images, save hashes and logs for investigation. Timing does not enter the digest.

## Two native journeys on every desktop

This source route uses a random profile for each branch. The editor must run windowed. The command below uses native paths inside Python on both platforms. Keep the two PNGs per language and inspect the invitation, names, focus, clipping and selected archive entry.

```bash
python3 - "$out" <<'PY'
import hashlib, os, pathlib, subprocess, sys
root = pathlib.Path.cwd()
out = pathlib.Path(sys.argv[1]).resolve()
slot = out / 'return.json'
digest = hashlib.sha256(slot.read_bytes()).digest()
for lang, size, result, flags in [
    ('ru', '1600x900', 'RU lead-route 2027-08-21', []),
    ('en', '1280x720', 'EN keep-pair 2027-07-24', ['--partners'])
]:
    dest = out / lang
    dest.mkdir()
    env = dict(os.environ, TERRACE_QA_RETURN_SLOT=slot.as_posix(), TERRACE_CAPTURE_DIR=dest.as_posix())
    command = [env['GODOT_BIN'], '--path', 'src/Terrace.Client', '--windowed',
               '--resolution', size, '--max-fps', '75', '--audio-driver', 'Dummy',
               '--rendering-method', 'gl_compatibility', '--quit-after', '1200',
               '--script', (root / 'tools/qa/phase71_return_route.gd').as_posix(),
               '--', '--language=' + lang, '--qa-draw', *flags]
    log = dest / 'run.log'
    with log.open('xb') as stream:
        subprocess.run(command, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=120)
    output = log.read_text(encoding='utf-8', errors='replace')
    if 'GODOT RETURN PASS ' + result not in output or any(
            error in output for error in ('ERROR:', 'Unhandled exception', 'Missing interface key:')):
        raise SystemExit('Inspect ' + str(log))
    for image in ('01-invitation.png', '02-result.png'):
        if (dest / image).stat().st_size == 0:
            raise SystemExit(image)
    if hashlib.sha256(slot.read_bytes()).digest() != digest:
        raise SystemExit('Original offer changed')
    print(result)
PY
```

The [route](../../tools/qa/phase71_return_route.gd) follows Continue → Council → invitation → decision → save/load → weeks → save/load → archive search. The six-week route must grant Aida logistics once. After two weeks the partnership route must preserve her previous skills. Headless results cannot substitute for window evidence.

## Intel and Apple Silicon macOS

Run the following on each physical host. Record `x86_64` and an Intel CPU on Intel. On Apple Silicon require `arm64`, a native arm64 SDK and a native terminal. A translated shell or game is a separate compatibility observation. During the manual run record the game’s Kind in Activity Monitor as Apple or Intel.

```bash
sw_vers
uname -m
sysctl -n machdep.cpu.brand_string
sysctl -in sysctl.proc_translated
bash tools/qa/build_macos_internal.sh | tee "$out/export.log"
appdir="$(sed -n 's/^Internal build in //p' "$out/export.log")"
test -x "$appdir/TERRACE.app/Contents/MacOS/TERRACE"
bash tools/qa/verify_macos_internal.sh "$appdir" | tee "$out/export-check.log"
```

The builder checks the ad-hoc signature, resource pack, two CPU slices and both managed payloads. The verifier requires the private library at `Local-TERRACE/package/dev-library` or an authorized `TERRACE_DEV_LIBRARY`. In its absence record the art pass as blocked and run the manual scenario with built-in resources. The verifier creates two isolated profiles and starts two processes per profile. Require matching save/reload digests for 2 July 2026 in each mode, four frames and the expected catalog checks in `$appdir/check.*`. For cross-host transfer also run the verifier against the **same** extracted app and adjacent launcher after checking the trusted archive hash. A rebuild alone cannot validate that transfer.

## Windows x64

Use a Windows x64 machine with a graphical session. Record the OS build and native CPU architecture. From the prepared Git Bash shell, export to the fresh evidence directory. Keep the trusted manifest separate from the game folder. Verify it again after copying to the target, without regenerating it.

```bash
python3 -B tools/qa/test_windows_export.py
dotnet restore src/Terrace.Client/Terrace.Client.csproj --runtime win-x64
bash tools/qa/export_windows_qa.sh "$out/windows" 2>&1 | tee "$out/export.log"
python3 -B tools/qa/verify_windows_export.py "$out/windows" "$out/windows.sha256.json"
```

Require `GODOT PACK PASS`, a successful manifest check and a real executable run. The four fixture tests cover exact transfer and exclusive manifest creation, pack tampering, missing runtime and extra files. The [Windows workflow](../../.github/workflows/windows-qa.yml) uses a separate instrumented checkout for packaged season checks. Its test main loop and the editor route do not belong in the ordinary executable.

## Manual packaged acceptance on each target

Use only a fresh local QA account. Launch `"$appdir/Play Internal.command" --windowed --resolution 1280x720` on macOS or `"$out/windows/TERRACE.exe" --windowed --resolution 1280x720 --rendering-method gl_compatibility` on Windows. Repeat with the other language at 1600 × 900 in an unused profile.

1. Begin in North Stand Collective. Open the workshop, edit a banner, preview the stand, return and verify the draft. Record initial and repeat opening time separately.
2. Confirm one affordable match plan. Record its opponent, date, charge, group balance and participants. Save, exit the process, relaunch and Continue. Check the same plan, balance and one receipt.
3. Advance to the fixture. Verify attendance, choreography when deployed, match result and archive search. Save and reopen again. Check that the charge, match and history each appear once.
4. Record screenshots and any failed pointer, keyboard, text or scaling checks. A timeout, script error, missing asset, changed input slot or replay mismatch fails the affected check. Retain the last good checkpoint and the failing evidence.

Dummy audio leaves independent listening open. These checks cover private internal builds. Commercial rights, signing for distribution, storefront publication and sustained human play remain separate.
