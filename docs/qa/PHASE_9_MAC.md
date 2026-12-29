# Phase 9 · Private Mac package gate

Run bash tools/qa/package_phase9.sh on a clean revision on the internal Mac. The script checks the development library, exports a local universal debug app without PDBs, verifies the ad-hoc signature, checks both executable architectures, hashes every file, archives only the app and restores into a folder with spaces. It compares all paths and file hashes after extraction and after launch. This is the internal QA preset. The optional profile harness is only compiled into that build and never reads an ordinary game save.

For the owner on this Mac, check the hash in the evidence directory with shasum -a 256 -c TERRACE-Internal-mac-<short>.zip.sha256 using the actual filename. Use the already restored Clean install/TERRACE.app or extract into a new folder. Double-click the app to play. No game source, developer launcher or asset path is required for the built-in visuals. This internal preset shares the existing TERRACE-Internal-Phase6 save directory in ordinary play. Use a fresh slot for a new campaign. Automated checks always select separate random profiles. Retain the original archive and verification JSON together, locally. Do not redistribute.

## Checks and boundaries

- Internal test changes on top of ef784b33. mac111/empty is the instrumented trial, excluded from revision acceptance. All 49 Phase 9 Python checks passed including rejection of changed transformed data, unexpected sources, loose data, unsafe paths and missing runtimes. The initial mac110 export contained ten debug symbol files. Disabling symbol generation on the package command removed those files.
- Six native launches from a restored app. RU with the local library disabled, EN through the normal importer with an empty catalog directory, RU with the private review library. Godot receives Enter on the focused menu command and pointer events on advance day and save. Another process presses Enter on Continue. All four commands must fire. The viewport and digest are recorded on both sides. Input is injected into the Godot window, independent of OS desktop automation.
- app.json covers every app file. pack.json records the virtual paths and SHA-256 digests enumerated inside the exported app. source-assets.json links the 14 allowlisted records. Four font resources, three room/register textures and the outline map are compared to their actual imported bytes and original source digests. Four licence texts are byte comparisons. The two generated scenes have separate source and packed hashes. The validator checks their unique exported targets, without assuming compiled scenes equal their sources. Other entries are Godot metadata, resource redirects and one-newline C# stubs only.
- Ad-hoc signing, Intel runtime on the development Mac, a clean extracted directory, controlled profiles, a dummy sound driver and internal assets. Independent clean hardware, Apple Silicon native execution, Windows launch, audible output, direct migration in the exported app, independent evaluation and legal distribution rights are separate. No release entitlement, public upload or notarization.

## Accepted Intel Mac run · 468734f8

The wrapper verified the exact packaging inputs at 468734f893fc627d8f2e1b2ddbb00c1ac6718b58 before export, after Godot import and after all launches. The app is archived in Local-TERRACE/p9/macos.31bQTE/evidence, private112.log records the wrapper. The separate save-conflict test being developed outside the export inputs is absent from this build. This revision predates the subsequent manual-save hardening.

| Local file | SHA-256 |
|---|---|
| TERRACE-Internal-mac-468734f8.zip | 1fb66d0cc08a6db7c8cdab2873cd45670849c9da4ad081028ab44f3d01bd0edb |
| app.json | 5291496ec1a84eaa5f79c5e4c7094e9d6b655b7d1375dba38ae385ac13d957f4 |
| pack.json | 6a50720ef2b29e135c3ebc46e30bbbc0ad380802b645ff38baab65fc161e9ae6 |
| source-assets.json | 0549e9c81c90900a1801dcdef22c7a2a66a58b480790bc1da61bd4bd3d407233 |
| verified.json | 7a2955d4e1c837ae0545a8f0a6144e4d738360724190c7d2803d4eee7a4363da |

144,411,364 archive bytes. Independent shasum check passed. All 387 files survived extraction, all 268 virtual files were identical across launches. Fourteen source mappings passed. Native x86_64, six starts from the extracted directory, identical July 2 save SHA-256 7b27aabda225c55dea8f660915ab880776436f49645fc59ca3db081a8129f040. This also matches the fresh [route and no-browse control](PHASE_9_ROUTES.md). For different graphic settings see the [two-sector control](PHASE_9_PAIR_NATIVE.md). No runtime claims on other hardware.

## Private export and two-build continuation · 867c9a6c

After the registered mixer check and Godot UID correction, package_phase9.sh completed on an Intel Mac. All 387 application files survived ZIP extraction and ad-hoc verification. The two slices exist, only x86_64 ran. All 269 virtual files matched across launches, including one more compiled-script stub than the older pack (MainScene.ClubMaterials.cs). The 14 source mappings are unchanged. The restored app made three routed save and resume pairs, in RU without a kit, EN with an empty catalogue, and RU with the review library. All six launches produced the same 2 July digest as the earlier app. The test uses Dummy audio.

| File | SHA-256 |
|---|---|
| TERRACE-Internal-mac-867c9a6c.zip | cece3eb705c8c387bb1a5ad2549e04d790031b1f28f2adacf002e131a7160246 |
| app.json | e77b908e9a400c10825d95fa9d76a1ef1a68d9062c35d3e5f72a63ffd07db856 |
| pack.json | 71e50d9efee08b99426d48d4e8e565ee1570239b196788b1c13211b07283b21d |
| source-assets.json | 0549e9c81c90900a1801dcdef22c7a2a66a58b480790bc1da61bd4bd3d407233 |
| verified.json | 7a15a3bf34fe8f04ca2904f6738a7889b084bbbe75c13ac24ae3faf471c936bb |

144,646,372 bytes. Verified again with shasum -c. For an internal test extract the ZIP, keep TERRACE.app intact and run locally on the test Mac. No bundled private development library. No public installer, notarization, commercial clearance, listening, Windows or Apple Silicon runtime claim.

A separate handover ran twice in independent QA profiles. The prior 468734f8 executable created and wrote the campaign with Enter, day and save. The 867c9a6c executable loaded that exact slot with Continue. Each pack matched its own inventory. Both profiles retained 7b27aabda225c55dea8f660915ab880776436f49645fc59ca3db081a8129f040. The prior manifest rejection and five other Mac QA tests passed. This checks a first-day continuation. A mature migrated campaign and a write on the newer executable are separate checks.

Reproduce with verified evidence directories and a new output directory. Dollar variables below refer to local QA paths from the two builds.

```sh
PYTHONPATH=tools/qa python3 -B -c 'from phase9_macos import handover,Path;import sys;handover(*map(Path,sys.argv[1:]))' "$prior" "$new" "$out"
```

## Internal Intel refresh · e302f2f3

Clean build, relocation and load passed on this Intel Mac at e302f2f3efd00032b6901e60b3f842f5355fb17e. The 144,694,436-byte TERRACE-Internal-mac-e302f2f3.zip in macos.eM7NDd/evidence has SHA-256 9029ed02033b72eae3547115bb81187ab17e1fe55908a595730b0cf428cc918f. Its inventory retained 387 app files, 269 pack entries and 14 mapped source assets. The six scripted keyboard and pointer launches under both locales with built-in art plus RU with internal art produced one identical second-day save. One additional pair in handover365 loaded 468734f8's 2 July 2026 slot with the new executable, preserving SHA-256 7b27aabda225c55dea8f660915ab880776436f49645fc59ca3db081a8129f040. This verifies one specific handover. See [the review sessions](PHASE_9_REVIEW_RUN.md) for separate testing of larger fixture writes. No team outside this workspace received these archives. The Intel runtime checks used Dummy audio.
