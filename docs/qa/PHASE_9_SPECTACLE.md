# E10.07 · End the recorded cue

The short replay inherited the static illustration's mid-show glow after the last frame. With the quieter crowd preference, a fixed pose could also freeze a manually sampled effect at half time. The artwork, people and result must stay visible after the light ends.

## Native reproduction and change

Use the real paid sequence from terrace_display_chain_route through phase9_cue_boundary.gd with --wave-eight and optionally --shortfall. The --prior switch captures the old fault with the pre-change client. Fixed clock samples on the paid proof and elapsed match replays are separate observations.

- Prior client, fixed samples at 0, 48% and 100% in still crowd mode yielded 1, 1, 1 occupied sources. Actual replay with motion ended with a live source on both sides of reload (258/258 and 245/245 lit samples, private fit338/boundary). The old scene kept its red haze. See 06-at-rest.png there and in fit344/full-ru.
- StandCueFrame separates pose and cue lifetime. A static illustration keeps its single pose. An explicit timeline fades in and out even in the still setting. Finishing the short playback holds the end until a new staging or another replay. The full review can visit earlier moments without reactivating a finished short replay on exit.
- Only a qualifying occupied place can carry a light. Up to ten places, at most four soft moving marks per place on the full moving preset. Their deterministic path shares the recorded progress and the existing light behind the cloth. No separate animation, timer, paid action or save field. Reduced smoke, calm crowd and disabled bright cues all suppress these marks. Test both movement states at 1,001 equally spaced instants, plus negative, zero and saturated inputs.

## Results

Godot 4.7.2 .NET, RU 1280×720 and EN 1920×1080 with isolated saves, private fit344 and fit346. On the paid proof the samples now give 0, 1, 0. Toggling presentation options produced 255 → 125 → 60 → cancel → 190 → 255 masks. Full motion produced four moving marks at one occupied place. Samples at both timeline boundaries contain none.

| Actual short replay | Active samples / observed | After loading | Final sources | Result |
|---|---:|---:|---:|---|
| Full RU | 252 / 253 | 244 / 245 | 0 both | 2/2, quality 33 |
| Full EN | 258 / 259 | 246 / 247 | 0 both | 2/2, quality 33 |
| Partial RU | 0 / 261 | 0 / 247 | 0 both | 2/3, quality 23 |
| Partial EN | 0 / 262 | 0 / 260 | 0 both | 2/3, quality 23 |

The paid sheet (40 or 60) and edition (48) remain on the books. Cloth alone has no effect after adjudication. Each route also opened the review, sought 2→3→2, waited while paused and returned to an unlit bank. The save and payment ID remained unchanged. Two additional access routes passed before and after reload, one full RU and one short EN. Simulation tests 479 and selected persistence checks 55 passed.

## Measured frame intervals

[Cases, rates, timings and source log hashes](PHASE_9_SPECTACLE.csv). Same [one-sector protocol](PHASE_9_ONE_SECTOR.md), night, paid two of seven order, projected densities 2, 200, 600, 1,008, full preset. The scripted projection requests mask 255 even on this partial receipt to stress rendering. The real shortfall above uses the recorded outcome. No frame cap in the benchmark. Standalone runs on the same Intel Mac and Radeon Pro 5300, compatibility GL. This revisits a subset of the earlier 44,795 intervals. It does not duplicate that grid.

| Native window | Before / after intervals | Above 16.67 ms | Worst case p95 ms | Worst case p99 ms |
|---|---:|---:|---:|---:|
| 1280×720 | 2,101 / 2,129 | 13 / 13 | 14.680 / 14.927 | 16.185 / 26.779 |
| 1920×1080 | 2,142 / 2,325 | 17 / 8 | 14.707 / 14.507 | 19.358 / 16.951 |
| 2560×1440 | 2,170 / 2,321 | 17 / 11 | 14.753 / 14.791 | 19.898 / 19.366 |

Private prior runs stand342 (720p), stand343 (1080p and 1440p), current stand345. An earlier 1080p setup missed a button behind a pinned bar and stopped before timing. The pointer driver now scrolls clear of the strip, verifies the hover recipient and sends the held mask. All updated profiles ran with the QA window kept above other windows to avoid obscured draw waits. Preserve the 720p tail regression observed at 600 people.

One further 720p rerun (stand345b, all four densities) recorded 10 of 2,127 intervals above 16.67 ms, worst case p95 14.984, p99 18.403, maximum 28.091. The 600 projection itself had 0/315 over and p99 14.478. Seven misses came from the maximum projection. No stable improvement or uniform 60 Hz claim. The first 720p window reported a smaller render texture (854×480), retained in the table for each launch. Human comfort, perceptual colour and visual sign-off are outstanding.
