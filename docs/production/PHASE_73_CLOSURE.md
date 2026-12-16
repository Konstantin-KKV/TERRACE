# TERRACE · 7.3 internal checkpoint · 16 December 2026

**Ready for an internal human playtest of the pilot.** Phase 8 and commercial distribution remain separate decisions. The branch is mac/phase-7. The starting revision was 93f1fc3d85d4f322914884b92ef4bff69ea791a7. The app and final native journeys use 27fc7c80b9eef01586e4dcf5f3ef2bbf423e5e3b. Later commits add verification and documentation.

## What changed

- [Matchday](PHASE_73_MATCHDAY_REPORT.md) connects council, funding, travel, the paid print, stand composition, the result, historical receipts and review. A full show, a shortage and withdrawal have different consequences. The game keeps the original print and both debits after reload.
- [Atmosphere](PHASE_73_ATMOSPHERE_REPORT.md) uses the existing venue studies, gestures, cloth and spectator projection. The new lighting, drifting colour, paper, banners, flags and scarves share the same review. The anonymous background remains illustrative. The existing final score supplies reactions without invented minutes.
- [Audio](PHASE_73_AUDIO_REPORT.md) adds stereo ends, group responses, rhythmic variation and adjustable sensory effects. The final six captured master streams had sample peaks from −8.48 to −8.22 dBFS and no full-scale samples. Capture duration varied with runtime load. These are signal tests.
- [Staffing and career](PHASE_73_GAMEPLAY_BALANCE.md) replace repeated exclusion with rotation and cap the benefit of one coordinator. In ten paired expansion starts both policies retained 57 registrations. Delegation still increased person-visits by 1,101 at seed 99. A real paid list reached 26/32 after delegation. During the last five years of eighteen personal controls, twelve saw a request and fourteen could initiate work. These populations overlap. The original selected-group measure remained quiet for sixteen. The new paths consume two hours and rely on a named learner and a documented trip, issue or visit.

## Checks and boundaries

| Area | Evidence |
|---|---|
| Managed | Final solution build with no warnings or errors. 387 simulation and 408 persistence passes, zero skips. |
| Existing Godot suite | 129 direct plus 14 prepared launches including five repeats, giving 138 distinct cases. This sweep ran on 6354947 before the final preset correction and export launcher. |
| Final [native matrix](PHASE_73_ACCEPTANCE_MATRIX.md) | 14 observations × 2 languages × 3 sizes. All 84 passed on the playable revision. The flag preset check requires the flag material. A separate English 720p route completed without the development kit. |
| Persistence | 390 old saves across 60 organization and 18 personal runs, years 1, 5, 10, 25 and 50. Source bytes and deterministic next day checked. Separate focused study of 120 organizational and 120 personal checkpoints. Eleven scenario saves replayed and opened from the recovered application. |
| [Frame measurements](PHASE_73_PERFORMANCE_REPORT.md) | Matched warm in-page trials at 1080p, 1,008 projected members. P99 was 14.444 ms before and 12.195 ms with the full combination, with 5/2,460 and 0/2,516 over budget respectively. The stand updated at 60.19 Hz in the combined run. The first unmatched reference trace with missed frames is retained separately. No independent GPU time or full-window guarantee. |
| Internal export | Allowlist, local signature, both application architectures present. Intel execution with and without local plates, save and reload, ZIP extraction, signed contents and eleven Continue cases. Direct menu input also opened case 4. |

The initial migration guard incorrectly covered later formats. Preset flags could use the generic paper rendering path in review. A trial package also used an incorrect launcher filename. These were fixed and the affected paths were verified again. First use of a new dye and window resizing can still hitch. Uneven artwork variety, repetitive opportunities and subjective sound quality deserve independent review. See [assets](PHASE_73_ASSET_REQUIREMENTS.md) and [external gates](PHASE_73_PHASE_8_READINESS.md).

## Handoff

Use only Local-TERRACE/p73/release for handoff files. Local-TERRACE/p73/TERRACE-Internal is the extracted, checked copy for this computer. Follow the [Russian testing guide](PHASE_73_PLAYTEST_GUIDE.md). The optional development library is excluded from distribution. A machine without it gets simpler visuals.

- TERRACE-P73-mac.zip includes all 11 starting saves. TERRACE-P73-saves.zip carries the same cases separately.
- TERRACE-P73-gameplay.mp4 is one continuous rendered Godot run with the procedural runtime mix. The decoded stream has 2,139 frames at 24 fps, 1920×1080, 89.125 seconds, 48 kHz stereo. The source PCM sample peak is −11.56 dBFS with zero full-scale samples. The engine console undercounts frames. The AVI packet check and MP4 decode agree. This fixed-clock capture is excluded from profiling.
- TERRACE-P73-preview.zip contains eight 720p PNGs. TERRACE-P73-gallery.zip contains 89 original images, separating renderer studies from game outcomes. NATIVE_SCREENSHOTS.tsv indexes the underlying local pool.
- TERRACE-P73-tests.zip contains logs, native evidence indexes, audio samples, profile traces, balance checks and reports. The rejected first performance trace is retained.
- REVISION.txt identifies the repository snapshot in the Git bundle. PLAYABLE.txt identifies the exported code. COMMITS.txt and CHANGES.txt cover the delta from 7.2. SHA256SUMS covers the handoff files. Verify it from the release directory with `shasum -a 256 -c SHA256SUMS`. Restore the bundle into a fresh location using `git clone --branch mac/phase-7 <bundle> <new-directory>`.

This checkpoint has no native Windows or Apple Silicon play result, independent listening approval, human enjoyment verdict, commercial clearance or external release approval.
