# Phase 8 · Workshop and onboarding

## Workbench

P8-236–240 and P8-241 use the existing Workshop. Choose **First banner** for an optional exercise or **Simple** for a compact copy of the active draft. The advanced workbench remains directly available. The exercise observes a sector choice, shape, club ink, typed text, position and resize, layer order, undo and redo, stand proof, quote and finish. Arrows move the selected cut, Shift and the arrows resize it, and Escape returns to the editor. Details opens contextual guidance. The words must fit the selected sector.

The shared canvas, geometry and stand renderer draw both modes. The application session retains the ordinary layer IDs, including hidden layers, and respects locks. The existing simulation provides a read-only estimate. A practice allowance of 300 is isolated from every account. The tutorial writes an independent local checkpoint under `user://first-banner-v1.json` after committed actions, with up to 32 history entries. It can resume at Redo after reopening the game. Skip resets the lesson. Pause retains it. No game save schema change is needed.

After finishing, the user can explicitly copy a sample into an empty, unnamed draft. Copying is unavailable when an existing job is open. The ordinary Save action and separate Matchday order still govern ownership and spending. Applying a change from Simple creates one reversible edit in the main editor.

## Verification

The isolated worktree started at e207e86. Use Godot .NET with the development library or the existing fallback. The route creates a private profile. Provide a fresh capture directory for every combination.

```bash
dotnet build Terrace.sln
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
dotnet test tests/Terrace.Simulation.Tests --no-build --filter FullyQualifiedName~BannerSketchTests
for lang in ru en; do
  for size in 1280x720 1920x1080 2560x1440; do
    export TERRACE_CAPTURE_DIR="$out/banner-$lang-$size"
    mkdir "$TERRACE_CAPTURE_DIR" || exit 1
    "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution "$size" \
      --rendering-method gl_compatibility --audio-driver Dummy --quit-after 6500 \
      --script "$PWD/tools/qa/phase8_banner_route.gd" -- "--language=$lang" --qa-draw "--window-size=$size" || exit 1
  done
done
```

Four managed cases passed. The six native runs on Intel macOS with Godot 4.7.2 .NET produced 60 dimension-checked images. The Russian sample СЕВЕР cost 49 and the English BANK cost 44 due to different text lengths. The 1 July 2026 start remained on that day through the edit. The private save compared equal before and after the exercise. The paid order used r1 and added exactly one debit at the quoted price. The route also compared the complete saved state after repeating the exercise over the existing paid order. It checked the optional skip at Text, Pause, restart, scene replacement during Undo, resume at Redo, explicit draft import, protection against overwriting that draft, Escape, the shared simple editor and undo in the advanced editor. A scene replacement exercises persisted progress without simulating an OS crash. The preview and simple-mode images were inspected at 720p. A contrast defect on the layer rail was corrected.

The earlier workshop transform route with revision comparison passed at Russian 720p and English 1080p. The English 720p fallback display route confirmed the original print and a successful replay before and after reload. These checks cover relevant parts of P8-231, 234–235, 245, 249–250, 295, 298–300 and 308–309. They do not certify every workshop operation, other tutorial modules, independent usability, or the long-term creative career.

## Contextual handbook

P8-294 now has a native bilingual reference from the campaign tools or F1. Fifteen topics in three sections cover the group, personal diary, print workflow, material custody, matches, travel and history. Search ranks headings ahead of aliases and prose, accepts multiple terms and treats Russian е and ё as equivalent. Press Enter to focus the results. Follow a related term, toggle a practical example or open the linked workspace. A user reading the handbook in personal mode stays in personal mode.

A hovered disabled button takes priority over keyboard focus when opening F1. The handbook shows its actual unavailable reason on the relevant page. In the studio this can explain an unnamed design. **Current screen** restores the original article. Esc or F1 closes the handbook and restores focus. Opening a related article never triggers a purchase, changes a pending draft, or moves the game clock.

Use the same native command as above with `tools/qa/phase8_handbook_route.gd` and new output directories. The route checks real key and mouse events against the menu, a disabled Save under the pointer, related terms from draft through stock, empty results and recovery, bilingual queries, a keyboard category selection, explicit navigation to Matchday, a still-unsaved layer on return, keyboard context on the HQ cashbook, the archive search destination, focus restoration and restrictions in the personal journal. It compares the full private save before and after the route.

The solution built with zero warnings or errors. Six native runs passed on Intel macOS with the same Godot build, 36 captures confirmed at their target sizes. The Russian category and blocked Save pages and the English personal article were inspected at 720p. This contributes to P8-295–297 and 301–305 for the covered controls. F1 uses the existing command reason when available. Coverage of specialized modal dialogs, additional subject matter, human usability and universal tooltip wording remains open.

## Walking around HQ

P8-292 uses the actual cashbook, history and agenda points in the environment room. Press F1 at HQ and choose **Show me around HQ**. A guide locates each object in the current room and explains its purpose using that point’s live name and description. Click the object or press Space. The guide checks the real destination or agenda focus after the usual point handler runs. Clicking a chapter shortcut alone earns no credit. The tour costs nothing, requires no lease, and uses no purchase or simulation command.

The optional strip has Locate, Hints, Restart, Pause and Skip. Progress and hint preference use `user://hq-walk-v1.cfg`. Pause and reopening the scene retain the next point. Skip resets the tour. Completion permits replay. Personal mode dismisses the group guide. If the agenda is unavailable the player can pause until a decision exists. Alternate HQ prototypes without these room points do not offer the tour.

Use `tools/qa/phase8_hq_guide_route.gd` with the native invocation above. The route checks lack of credit for ordinary navigation, actual keyboard and pointer presses, scene reload with hints hidden, restart, completion, replay, skip, transition to personal mode and equality of private campaign saves. Inspection caught a displaced agenda after the room header relaid out. The guide now centres the object across the initial layout passes while it retains focus. The route also checks the position of each point before activating it.

Following the layout fix all six native tour runs passed at the target RU and EN sizes on the same Intel macOS installation. Two 720p handbook regressions also passed. All 30 tour and 12 regression captures had the correct dimensions. The English 720p agenda was visually checked after the fix. This exercises the HQ portions of P8-297–301 and P8-308. The full personal, governance and matchday modules remain separate.

## Production draft recovery

P8-246 adds an explicit **Recover draft** action below the design selector. A valid edit writes a local checkpoint under `user://workshop-v1/`. The scope is save slot, campaign seed, organization, design ID and exact base revision. After a reload, open the blank studio for an unfinished new design or choose a saved parent for an unfinished revision. The offer gives the campaign date, title and layer count. It never replaces work automatically. Saving through the regular simulation command retires the corresponding checkpoint. Deliberate revisions, orders and money stay exclusively in the campaign.

The local record includes layer IDs and order, source stencils, transformations, selected layer, locks, linked marks, title and sector. Checkpoints use a bounded, typed payload and atomic file replacement. A drag writes when the gesture ends. Invalid intermediate geometry retains the previous usable cut. The editor also restores the title and sector during an in-place language change. Undo history begins anew after an interrupted session. The last valid checkpoint wins within its scope, including a fresh game reusing an identical slot, seed and organization. The explicit recovery offer is important in that case.

Use the native command above with `tools/qa/phase8_draft_route.gd` and fresh capture directories. The managed filter `FullyQualifiedName~WorkshopDraftTests|FullyQualifiedName~BannerSketchTests` passed six cases. These include stale origin and revision rejection, malformed and oversized input, invalid transformations and cut marks, preserving a usable checkpoint and retirement. The native route compares the actual layer thumbnail hashes, quoted price, selected cut, lock and link marks before interruption and after recovery. It switches language twice, saves the first revision, pays for an order, transforms another layer, reloads the campaign, explicitly restores onto r1, saves r2 and reloads again. The old revision, order and all payments must remain identical.

The solution built with no warnings or errors. Six native RU and EN runs passed at the three target sizes with two more 720p first-banner regressions. All 50 images were checked for dimensions. Inspection of the Russian recovery offer led to a separate date line, verified at 720p for the original revision. The isolated pilot design in this route was `151dbf3a-626a-a21c-8565-62edc2ec155f` on 1 July 2026. A scene replacement and native campaign reload exercise the recovery mechanism. Destructive power-loss testing and simultaneous writers remain unverified.

## Lettering proof

P8-255 adds optional **Check lettering** advice in the Workshop material rail. It follows current visibility, cell coverage, transforms, overlaps, foreground colour and zoom. It distinguishes missing coverage from a higher cut obscuring text. It can suggest one cell of space at the outer edge, a higher layer, a different colour or a larger preview. Thresholds of 4.5 for lettering contrast and 16 output pixels for the small-size prompt are local heuristics. Neither blocks an edit, quote, save or order. The canvas and checker share ink and glyph-size rules. The check flags unavailable glyphs in the current face. Full language, fallback and additional script coverage under P8-254 remains open.

Use the native command with `tools/qa/phase8_lettering_route.gd` and fresh capture directories. The route edits an ordinary bilingual stencil through native keyboard controls. It checks an orange text layer, reduced coverage, undo, nudging to and away from the edge, a covering cut, hiding that cut, changes to projected glyph size and an ordinary five-layer save without billing. The managed filter with `FullyQualifiedName~LetteringProofTests` added to the earlier filters passed eight cases. These include mirrored and rotated text, an unavailable glyph, hidden and covered cuts, spacing and invalid geometry.

The solution built with no warnings or errors. Six native lettering runs and two 720p draft regressions passed. The centre sector sample at 60% zoom reported 15, 23 and 31 output pixels at 720p, 1080p and 1440p respectively in both languages. All 34 capture dimensions were checked. The Russian contrast view and English compact zoom view were visually inspected. Actual audience readability and the effect of monitor distance still need human review.

## Spacing and guide controls

P8-248 extends the registration drawer with independent snap and one-cell margin switches. Both start off. Dragging or nudging a cut near the centre or either edge can move one additional seat towards the guide. Nudging away always works. A dashed margin changes the targets for alignment, spacing and snapping. Toggling a guide alone never moves or resizes an element, and guides do not appear in the saved print. Placement remains on the existing seat grid.

Mark two or more layers to distribute them across the sector or vertically. The calculation preserves the layer order, dimensions and relative spatial order. Gaps differ by at most one seat. The action explains a locked or hidden cut, insufficient space, too few marks or an already distributed selection. A group move creates a single undo step.

Use `tools/qa/phase8_spacing_route.gd` with fresh capture directories. The route compares keyboard and pointer snapping, checks that a partial drag stays out of recovery, switches snapping off, aligns to the inset and checks group spacing in both directions. It exercises a lock, an invalid vertical fit, undo, redo, matching campaign state and the actual saved geometry. The managed filter with `FullyQualifiedName~CutSpacingTests` added to the earlier filters passed ten cases.

The solution built with no warnings or errors. Six native spacing runs passed, together with two RU and EN 720p runs of the existing workshop transform route with revision comparison. All 44 capture dimensions matched. Inspection of the Russian margin view prompted a change to explicit switches so guide state is legible, also checked on the combined layout desk.

## Named layers and drag order

P8-243 adds optional names and pointer reordering to the existing layer list. Each layer retains its stable ID. A drag cannot cross a locked row and follows the same ordering and undo path as the keyboard controls. A single line of up to 32 characters can label the layer independently of its printed lettering. Clearing the name restores the ordinary label.

An actual name in any revision selects campaign format 47, even if a later revision drops that name. Unnamed layers omit the property and retain the prior format selection. Existing paid editions keep the original revision, transaction and displayed pattern. Lock and selection marks remain editing state in the local recovery copy. This does not add permanent nested groups.

Use the native command with `tools/qa/phase8_layers_route.gd` and fresh capture directories. The route enters Cyrillic and Latin names, undoes and redoes a whole name, tries to drag across a lock, unlocks, reorders, samples the actual overlap colour on the canvas and undoes the order. It then recovers the local draft after replacing the scene, saves format 47, restores through the ordinary campaign loader and checks the snapshot and row order. The solution built with no warnings or errors. All six native RU and EN runs passed at the three target sizes. Six additional 720p runs passed across the transform, draft and first-banner routes. All 68 capture dimensions matched. The English drag and Russian restored artwork were visually inspected.

The ten focused simulation checks passed. The persistence filter `FullyQualifiedName~LayerNameTests|FullyQualifiedName~TerraceCulturePersistenceTests|FullyQualifiedName~CampaignFormatGuardTests|FullyQualifiedName~ChoreographyPersistenceTests` passed 45 cases. These include byte comparison of legacy and identified unnamed elements, a format 29 save with an explicit null name, malformed input, a downgraded format and an existing paid edition.

## Stencil search and club colours

P8-251, P8-252 and P8-257 now cover the eight existing editable cuts in the advanced workbench. Search matches mixed English and Russian motif aliases, visible material and colour names, availability and the selected club palette. The family list narrows the rack to shapes, cards or flags. The default keeps original colours. The second palette uses the current club's workshop ink. The live thumbnail and inserted layer use the same cut. Changing the palette leaves existing artwork and the official club record untouched.

The rack draws thumbnails when visible and regenerates them only when their colours or geometry change. Each inserted cut gets its own ID and retains the original stencil family through changes to its ink. The tooltip names the TERRACE source, dimensions and material. Controls explain the eight-layer limit. The originals are procedural. This check covers neither external resource decoding nor commercial clearance of the separate development library. A wider library and full template attribution history remain open.

Use `tools/qa/phase8_stencils_route.gd` with fresh capture directories. The route checks empty results, categories, availability, material, bilingual motif search, actual thumbnail data, two independent instances, colour editing, undo and redo, source IDs, persistence, full capacity and recovery from the limit. Format 29 was retained for this pilot design. The solution built cleanly. All 397 simulation and 411 persistence tests passed in the isolated Workshop branch. All six native RU and EN stencil runs and four 720p name and transform regressions passed. The English library and Russian filtered view were visually inspected and all 50 final capture sizes matched.

## Reusing colours and coverage

P8-256 uses the existing layer name and design history as the source of editable swatches. Name a layer and save the design. **Colours from saved designs** offers the current group's latest named layers with a preview, design title and revision. Applying a combination transfers the ink and coverage in one undo step. Only flags and cards take a second ink. A single-colour source keeps a two-colour target's existing accent. Locks still prevent changes. Club identity, material, text, dimensions, stencil and layer IDs remain independent.

A later source revision changes the available swatch. Previously applied colours remain in the destination design. Removing the name in a new revision retires that swatch. The original source history is unchanged. The scope is the existing print colours and seat coverage. Arbitrary RGB values and continuous alpha blending are outside the current print model.

Use `tools/qa/phase8_presets_route.gd` with fresh capture directories. The route creates a named white and red card pattern at 75% coverage, saves it, reloads and applies the swatch to a separate cloth flag design. It checks lock protection, changed thumbnails and price, undo and redo, source integrity, independent IDs, no new transactions and a second load. The pilot material estimate changed from 38 to 30. A visual check at 720p exposed a clipped coverage description. The inspector now brings it into view with the keyboard. The route asserts that the full line fits before and after the edit.

The solution built with no warnings or errors. All 399 simulation and 411 persistence tests passed in this worktree. The six native preset runs passed in RU and EN at 1280×720, 1920×1080 and 2560×1440. Four additional 720p runs passed for the stencil and named layer routes. All 32 images matched the requested dimensions. Both the English source and Russian transferred palette were inspected.

Across these nine Workshop and onboarding checkpoints the isolated worktree recorded 79 passing native runs including regressions. All 462 captures were checked for dimensions and indexed by SHA-256 in the local QA output. These counts include earlier checkpoints. Other branches, other platforms and a complete launch review require separate verification.
