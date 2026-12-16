# Phase 7.3 · Atmosphere and crowd

## Boundary

The baseline at `93f1fc3` already had the approved six fictional venue plates, weather and light studies, 36 supporter silhouettes and a streetwear strip, crew grips, layered artwork, rail cloth, flags, the chant pulse and a final-score reaction. The earlier haze was part of the overhead light beams. The stand had no independent coloured smoke, projected light cues, falling paper or paper streamers. The existing paid display, outcome, ticket and museum paths retain ownership of the historical facts.

The native client now composes these projections on the same `StandSectionProof`. The presentation accepts resolved cues, mood, progress, detail and intensity. A zero mask shows no new optical or paper effect. Negative progress samples the existing rehearsal or deployment clock. A value from 0 to 1 exposes a specific cue instant, including the optical fade at the end. Passing `PresentAtmosphere(0,0,-1,2)` restores ordinary behaviour. The caller supplies payment, permission, participation, cancellation and restriction decisions. Nothing in the renderer authorizes a display or writes a save.

| Mask | Projected material |
|---:|---|
| 1 | Local club-coloured light and warm core |
| 2 | Layered coloured smoke |
| 4 | Turning paper pieces |
| 8 | Curled paper strips |
| 16 | Coordinated scarves |
| 32 | Coordinated flags |
| 64 | Soft, non-pyrotechnic lighting |
| 128 | Dispersed haze |

## What changes in the image

- A common monochrome atlas combines three independent warped noise fields with a light falloff. The CPU work runs once during artwork preparation. Texture creation and drawing stay on the main thread. Club dye, weather, elapsed time, perspective and the local positions of occupied ranks govern appearance.
- The plume widens, curls, desaturates and dissipates in overlapping translucent slices. A separate fringe softly colours nearby people and the ground. Opaque cloth, the rail and the group banner cover the cores. A weaker reflected highlight reaches the front. Paper is drawn in the foreground. Captions and controls are drawn afterwards.
- Coordinated scarves use the existing raised-arm silhouettes and measured left/right hand locations. Hands already holding cloth or poles stay occupied. The horizontal knit has sag, alternating trim and swinging ends. Flags use one ten-fold mesh with the existing grip, UV field and wind response. Each rank keeps its depth order. Small flags and individual scarves can still appear in ordinary attendance.
- The visual vocabulary covers anticipation, ordinary attendance, cheering, applause, scarves, flags, disappointment, quiet, celebration and the final whistle. Stable seat seeds determine participation and nearby cohorts. The atlas changes at cue boundaries and keeps its silhouettes through each cue. The final score drives only the full-time response where a result exists. Ordinary spectators react more weakly than the organized bank.
- A party contributes at most 1,008 projected member places. The larger background retains its own stable, explicitly illustrative home or away density where actual public occupancy is unknown. A known fraction overrides that estimate and a closed public sector suppresses the public bank. Group attendance and recorded grips still come from the separate stage input. Background marks vary with the crop and cannot be interpreted as turnstile counts.
- Full quality uses nine billows per source and up to 37 pieces of paper and two streamers. Economy quality uses five, 17 and one. The reduced-effects projection suppresses bright cores, wind-driven plumes and cue motion, with muted spill, a thin haze and sparse paper at a fixed instant. The existing reduced-motion preference also stops the deployment replay. The visual system has no physical-device model.

## Reproduction

Build and import the client as described in the [timing report](PHASE_73_PERFORMANCE_REPORT.md). Use the same command with `tools/qa/phase73_stand_gallery.gd` as the script and a fresh capture directory. The route uses actual workshop venue selections, a four-layer club print, its single paid order and its played partial result. The subsequent labelled projections vary attendance, lighting, colour and cues directly on the control. The adjacent receipt keeps its original values. A snapshot check after restoring the stage guards the saved ledger and outcome.

## Native evidence

The final `Local-TERRACE/qa/gallery4` in the timing worktree contains 40 original 1920 × 1080 captures and the log. This is a projection matrix inside an actual running UI. The test deliberately overrides stand inputs independently of the adjacent receipt. It cannot certify affordability, the number of people willing to attend any particular match, or permission to combine these effects.

- `projection-empty` reported zero public marks, zero members, zero sites and zero deployed cells. With 360 organized members, public fractions 0, 0.4, 1 and restored automatic yielded 0, 292, 612 and 446 visible public marks. The restored neutral frame matched the original hash.
- `projection-pair` and `projection-pair-day` exercise the two-person forecast with one flag, one worn display scarf and a single plume. The first close-up had the flag and the light overlap the second viewer. The final close-up turns the flag outwards, limits its height against the camera crop and keeps the light to the side. `projection-pair-held` instead reserves both sets of hands for the cloth. `projection-partial` exposes 20 cells of the paid print with two holders.
- `projection-night`, `projection-reduced`, `projection-palette`, `projection-sector`, `projection-wide`, `projection-late` and `projection-cleared` compare the 600-person projection. A red-to-blue palette study exercises the existing garment cache too. A new dye can still incur an appreciable first-use CPU cost. The unmeasured gallery logged 326,553 µs preparing and uploading the second dye on demand. Warm replay measurements exclude this first-use work.
- `projection-day`, `projection-evening` and `projection-rain` retain the 1,008-person bank. The six `venue-*` captures use the workshop's actual selector. They are illustrative plates and do not add real-world venues.
- `mood-00` through `mood-09` yielded ten distinct hashes below the label. With the same 360-person state, each of eight individual visual masks and the neutral image produced nine distinct hashes. Detail 0 produced the same stand at progress 0.17 and 0.87. Both detail 1 and 2 changed at those instants. These are rendering checks, with human recognition and comfort still to assess.
