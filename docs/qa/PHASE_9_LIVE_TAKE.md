# E13.04 · Paid stand replay, continuous real-time recording

mac/phase-9 at d35621a8 with the capture harness in this change. Local private evidence in Local-TERRACE/p9/take46b. Godot 4.7.2 Mono, compatibility renderer, Radeon Pro 5300, Russian interface, 1280×720. The recording uses the native client viewport. Dummy audio throughout.

A new default pilot campaign pays 66 for revision one and 48 for the programme. On 10 July Red Stars beat White Borough 4–0. Two of three holders raise 67% of the design. The partial result limits the programme to scarves. The 61.21 second uninterrupted recording shows all nine moments from arrival to response twice, including both displays, goal reactions and the final whistle. Day and night use the review's lighting menu on the same recorded match. The client groups goals by side because the simulation has totals only. Ordinary spectators are illustrative. No crowd override, fake attendance, speed control, interpolation or edited transition. Test control uses the real menu signal and a Space key to replay. The full scenario checks the transaction, remaining material, unchanged campaign, archived record and revision on reload.

| Local evidence | SHA-256 |
|---|---|
| TERRACE-Phase9-RU.mp4 | e64e745ba49927b82bb621b0cb4b9177e15995d2c11c1a66073d77606f636c88 |
| frames.csv | e1d6e27a20a9d190d25750015253096515f65f32e05e939f7eb49285e2f645c3 |

1,626 native frame samples, 976 distinct JPEG payloads. Median gap 36.146 ms, largest 71.811 ms. Elapsed 61.210673 s from first to last post-draw sample. All 1,626 decoded frame timestamps strictly increase with at most 0.500 ms difference from the source clock. Initial default null-output verification rounded some variable-rate times to equal ticks. Explicit demuxer time base and passthrough output resolved the diagnostic on the same file. The first launch (take46) checked popup bounds before it settled and stopped before capture. The accepted launch waits four frames for layout.

## Reproduce privately

Use a fresh absolute TERRACE_CAPTURE_DIR, a native desktop and the internal art catalog. Run the following in the project root. FF points to a local FFmpeg binary supporting libx264 (tested with 9.0.2). The native capture is recorded only during real-time playback. The base journey can force draws for unrelated documentation stills.

```sh
set -eu
d="$TERRACE_CAPTURE_DIR"
mkdir "$d"
"$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 14000 --script "$PWD/tools/qa/phase9_live_take.gd" -- --language=ru --qa-draw --window-size=1280x720 --shortfall >"$d/run.log" 2>&1
python3 -B tools/qa/phase9_live_take.py "$d"
"$FF" -v error -f concat -safe 0 -i "$d/take.ffconcat" -an -fps_mode vfr -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p -movflags +faststart -n "$d/TERRACE-Phase9-RU.mp4"
"$FF" -hide_banner -xerror -i "$d/TERRACE-Phase9-RU.mp4" -vf showinfo -fps_mode passthrough -enc_time_base demux -f null - > "$d/vfr.log" 2>&1
python3 -B tools/qa/phase9_live_take.py "$d" --check-decode
```

Four verifier unit tests cover source gaps, skipped display, native light mismatch and timing generation. The [separate performance run](PHASE_9_ONE_SECTOR.md) is the relevant frame-time evidence. Independent viewing, audio, alternatives to repeated spectator silhouettes and the longer H04 journey remain open.
