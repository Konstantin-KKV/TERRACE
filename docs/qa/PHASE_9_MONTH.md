# July at North Bank · continuous Russian playthrough

Start from the actual native menu with a new isolated profile. No campaign seed file, clock overrides, artificial step rate, fabricated outcomes, calls to simulation setters, cuts between visits or still-image montage. Keyboard presses are automated through the real controls with directed focus. The number 42 in the log counts confirmed button and menu actions, including explicit saves and closing the stand. It excludes text, cursor steps and focus changes. This is a scripted demonstration, unsuitable for estimating new player effort.

The path is a single campaign.

- The council settles club support for materials. The chosen design «Город у ворот» mixes three cuts. The quote explains why this specific order stays with the group. The account pays 66 then another 48. Two available holders for three required produce a partial display instead of the full programme. The home result is 4–0.
- Switch to Aida Karimova. Study costs 12 and three hours. Aida separately reserves time for 24 July. Only then does the player return to group control, review the programme and spend 90 on collective rail. Match, personal decision, participant and stamp must match the paid receipt. On 24 July both travellers appear in the album and the result is 2–1 for the hosts.
- Load through the campaign menu, wait for the real status and issue another explicit save. The complete parsed campaign must equal the preceding save.

Earlier private probes remain available separately. In month433 Aida did not sign up. Its album.png shows the matchday receipt with Mikhail alone despite paying the same rail price. Compare month435/album.png for the two-person case. Misnamed controls and reading the domain field in place of its serialized name caused earlier automation errors. The two early recording attempts in month436 and month437 failed menu selection. This route now checks the open popup's actual keyboard selection at confirmation.

## Timed source and decode

Private evidence under Local-TERRACE/p9/month438 from the d7abcdf5 client, before the final-scene playback patch. Godot 4.7.2 x86_64 on macOS, Radeon Pro 5300, GL Compatibility, local art. The embedded viewport is 1280×720. The Dummy driver was used throughout. The video is silent. The [separate listening packet](PHASE_9_SOUND_PACKET.md) still needs headphone review. See the [original pairs and contact sheets](PHASE_9_CONTACT.md) and [stand-only take](PHASE_9_LIVE_TAKE.md).

| File | SHA-256 |
|---|---|
| TERRACE-Phase9-Month-RU.mp4 | 9fb857d9d2b01b3e0cee5503f98abdd0c2ab9d0528c23b3caf38a999f3a5541d |
| frames.csv | fc53cf54bee0f760035d713198a7f56a4af8f6615879614823c3f673441b8fe9 |
| run.log | ce4facf815fe56fc0db6e3457014329706795a1d0bb959dc2285e8498ab4469d |

| Time | Marker |
|---|---|
| 00:00 | Empty profile |
| 00:09 | Headquarters |
| 00:18 | Council agreement |
| 00:36 | Workshop |
| 00:58 | Bill |
| 01:17 | Home result and replay |
| 01:51 | Aida |
| 02:07 | Personal day |
| 02:16 | Away signup |
| 02:29 | Group travel |
| 02:47 | Rail booked |
| 03:00 | Album |
| 03:09 | Restored |

The 9,291,265-byte MP4 has 4,064 timed frames spanning 194.305078 seconds. Median sample interval 42.188 ms. 385 distinct samples during the continuous nine-beat stand playback. All decoded times agree within 500 microseconds. The sampler limits capture frequency to avoid disk saturation. Eleven captured gaps exceeded 250 ms, none during the stand chapter. The two longest were 3.887 s at launch and 1.340 s near the first manual save. These include observer overhead. Keep both in the movie and profile them separately before attributing cost.

## Reproduction

Use an empty local output folder and installed Godot .NET plus FFmpeg. Set TERRACE_DEV_LIBRARY to the existing internal library. Run from the repository root, with the current client built beforehand. No --qa-draw or fixed simulation framerate.

~~~sh
export TERRACE_CAPTURE_DIR="$d" TERRACE_QA_DRAIN_MANAGED_SCENES=1
"$GODOT_BIN" --path src/Terrace.Client --windowed --always-on-top --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 20000 --script "$PWD/tools/qa/phase9_month.gd" -- --language=ru --window-size=1280x720 --shortfall >"$d/run.log" 2>&1
python3 -B tools/qa/phase9_month.py "$d"
"$FF" -v error -f concat -safe 0 -i "$d/take.ffconcat" -an -fps_mode vfr -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p -movflags +faststart -n "$d/TERRACE-Phase9-Month-RU.mp4"
"$FF" -hide_banner -xerror -i "$d/TERRACE-Phase9-Month-RU.mp4" -vf showinfo -fps_mode passthrough -enc_time_base demux -f null - > "$d/vfr.log" 2>&1
python3 -B tools/qa/phase9_month.py "$d" --check-decode
~~~

The time check uses integer decoder PTS and the declared rational time base. The previous 1,626-frame stand take still verifies. The complete Phase 9 Python suite passed 122 checks, including tests for missing travel, missing beat, failed route, retained delay and decoder drift after 100 seconds.
