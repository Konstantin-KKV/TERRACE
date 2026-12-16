# Phase 8 · First banner

## Workbench

P8-236–240 and P8-241 use the existing Workshop. Choose **First banner** for an optional exercise or **Simple** for a compact copy of the active draft. The advanced workbench remains directly available. The exercise observes a sector choice, shape, club ink, typed text, position and resize, layer order, undo and redo, stand proof, quote and finish. Arrows move the selected cut, Shift and the arrows resize it, and Escape returns to the editor. Details opens contextual guidance. The words must fit the selected sector.

The shared canvas, geometry and stand renderer draw both modes. The application session retains the ordinary layer IDs, including hidden layers, and respects locks. The existing simulation provides a read-only estimate. A practice allowance of 300 is isolated from every account. The tutorial writes an independent local checkpoint under `user://first-banner-v1.json` after committed actions, with up to 32 history entries. It can resume at Redo after reopening the game. Skip resets the lesson. Pause retains it. No game save schema change is needed.

After finishing, the user can explicitly copy a sample into an empty, unnamed draft. Copying is unavailable when an existing job is open. The ordinary Save action and separate Matchday order still govern ownership and spending. Applying a change from Simple creates one reversible edit in the main editor.

## Verification

The isolated worktree started at e207e86. Use Godot .NET with the development library or the existing fallback. The route creates a private profile. Provide a fresh capture directory for every combination.

```bash
dotnet build Terrace.sln
dotnet test tests/Terrace.Simulation.Tests --no-build --filter FullyQualifiedName~BannerSketchTests
for lang in ru en; do
  for size in 1280x720 1920x1080 2560x1440; do
    export TERRACE_CAPTURE_DIR="$out/banner-$lang-$size"
    mkdir "$TERRACE_CAPTURE_DIR" || exit 1
    "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution "$size" \
      --rendering-method gl_compatibility --audio-driver Dummy --quit-after 6500 \
      --script "$PWD/tools/qa/phase8_banner_route.gd" -- "--language=$lang" --qa-draw || exit 1
  done
done
```

Four managed cases passed. The six native runs on Intel macOS with Godot 4.7.2 .NET produced 60 dimension-checked images. The Russian sample СЕВЕР cost 49 and the English BANK cost 44 due to different text lengths. The 1 July 2026 start remained on that day through the edit. The private save compared equal before and after the exercise. The paid order used r1 and added exactly one debit at the quoted price. The route also compared the complete saved state after repeating the exercise over the existing paid order. It checked the optional skip at Text, Pause, restart, scene replacement during Undo, resume at Redo, explicit draft import, protection against overwriting that draft, Escape, the shared simple editor and undo in the advanced editor. A scene replacement exercises persisted progress without simulating an OS crash. The preview and simple-mode images were inspected at 720p. A contrast defect on the layer rail was corrected.

The earlier workshop transform route with revision comparison passed at Russian 720p and English 1080p. The English 720p fallback display route confirmed the original print and a successful replay before and after reload. These checks cover relevant parts of P8-231, 234–235, 245, 249–250, 295, 298–300 and 308–309. They do not certify every workshop operation, other tutorial modules, independent usability, or the long-term creative career.
