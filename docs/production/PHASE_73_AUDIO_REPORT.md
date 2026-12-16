# TERRACE 7.3 · Audio and reduced effects

**Internal engineering evidence only.** The measurements below cover the sound worktree at `b7736db` on top of `93f1fc3`, with the native journey and meter from `178b156`. They precede integration of the new stadium visuals. The integrated stadium journey must cover the visible effect changes. Independent listening, hardware coverage and commercial permissions remain open.

## Inventory and rights

The [kit audit](../assets/ASSET_AUDIT.md) records 54 PCM files, including 26 loops. The [manifest](../assets/ASSET_MANIFEST.json) counts 56 files in the audio category including supporting files. Only three recordings were present in the supplied development library for this run. Their SHA-256 digests matched both the staged selection and the [production registry](PHASE_6_ASSETS.csv). The [release allowlist](../assets/RUNTIME_EXPORT_ALLOWLIST.json) contains no recorded audio. The project tracks no WAV, Ogg or MP3 music or effects.

| Recording | Existing editor route | PCM16 mono at 44.1 kHz | Sample RMS | Status |
| --- | --- | ---: | ---: | --- |
| hq/room.wav | Headquarters | 9.95 s | −17.63 dBFS | Development only |
| transport/train.wav | Rail travel | 9.95 s | −15.81 dBFS | Development only |
| stadium/small_active.wav | Stadium bed | 11.95 s | −17.33 dBFS | Development only |

There was no additional staged recording to activate. The other 51 WAV entries were unavailable for inspection or playback in this installation. The existing editor-only loader checks the selection receipt and file digest before crossfading loop edges. Exported games and the `--procedural-audio` override use generated sounds. No recording, purchased sound, sampled performance, identifiable song or new external dependency was added. The original, synthesized patterns can be built from source. They serve as provisional sounds pending listening. No commercial permission is asserted for recordings, music, identities or artwork. See [rights review](../assets/LEGAL_REVIEW_STATUS.md).

## What the mixer does

The persistent audio host keeps its two crossfading bed players and paper, till, cloth and navigation cues. The new stand players share Master with the existing channels. Stand stems render in background tasks on first use and cache only inside the presentation host. Transitions change gains and tempo. A shared clock lets percussion or singing rejoin the current pulse after a mute.

| Control | Content |
| --- | --- |
| Master | Global level and mute |
| Interface | Short material and navigation cues |
| Environment | Headquarters room, council pencil and chairs, workshop rollers, publications folding and binding, archive or museum paper |
| Travel | Carriage and track ambience on the existing rail and atlas routes |
| Stadium | Central crowd with two independently mixed stereo ends, panned towards opposite sides |
| Chants | Performed chant playback and collective nonverbal responses |
| Percussion | Drum phrases and applause |
| Atmosphere | Abstract air, paper and cloth layers plus the full-time whistle |

There is no approved music asset. No music channel is exposed. The independent background mute leaves interface cues and deliberately requested chant playback available. Legacy settings that muted the old stand bus also mute newly separated stand channels during migration. The existing individual chant volume and mute still apply.

The fixture supplies venue side, attendance or display participants, performance, motif, intensity, display outcome and the result from the supported club's point of view. A scheduled fixture can produce anticipation. An unresolved score cannot trigger a recorded victory. A selected result can produce a restrained or celebratory crowd. The replay supplies mood and progress for arrival, cheering, applause, setbacks, quiet intervals and the final whistle. The sound layer creates no match events or timestamps. The North Bank pulse and Two Ends echo share their accents and rests with the visual score. The vocal renderer varies entry timing, voice count, pitch, stress and resonance. Background responses require a recorded chant and participants.

The existing display dialog now exposes independent flash, lighting, smoke, crowd and camera preferences beside the faders. Reduced motion also suppresses flashes and camera shake and requests a calmer crowd. Individual choices survive when the combined option is switched off. Applying the dialog writes `user://presentation.cfg` version 3 and checks readback. The campaign schema is unchanged.

## Native checks and evidence

Godot 4.7.2 .NET, Intel macOS, OpenGL compatibility rendering, AMD Radeon Pro 5300 and Dummy audio output. AudioEffectRecord recorded Master directly. No microphone, sound card or listening result is implied. The client Debug build succeeded with zero warnings and errors. The pre-existing settings and pair rehearsal accessibility routes passed in Russian at 1280×720. The existing headless rooms route loaded the staged headquarters bed and distinct generated workshop and archive beds.

Journey 14 uses native pointer events for the campaign and keyboard events for the embedded dialog. It starts with a muted version 2 configuration, checks migration, changes faders, toggles individual controls and checks reduced-motion overrides. It visits headquarters, council, archive, publications and workshop, books a home banner, rehearses the pulse, advances to a played fixture and measures a real mix. Muting percussion stops its player while chants and the opposite end continue. After reducing effects and muting ambience, the route reloads the match, checks the readable chant and disabled motion replay, reopens settings and compares date, chant plans, attendance plans, fixtures and transactions across saves.

| Language and window | Native route | Master WAV duration | Sample peak | Left / right RMS in dBFS |
| --- | --- | ---: | ---: | ---: |
| English 1280×720 | Pass | 4.087 s | −8.48 dBFS | −24.77 / −25.36 |
| English 1920×1080 | Pass | 4.365 s | −8.07 dBFS | −24.98 / −25.61 |
| English 2560×1440 | Pass | 4.644 s | −8.35 dBFS | −25.32 / −25.95 |
| Russian 1280×720 | Pass | 4.272 s | −8.69 dBFS | −24.91 / −25.54 |
| Russian 1920×1080 | Pass | 4.365 s | −8.16 dBFS | −25.19 / −25.76 |
| Russian 2560×1440 | Pass | 4.830 s | −8.20 dBFS | −25.54 / −26.09 |

All six uncompressed 44.1 kHz captures contained different left and right PCM samples and zero full-scale samples. These are sample peaks and RMS levels, with no loudness or true-peak certification. The extra `--layer-probe` run exercised synthetic reaction inputs at the replay bridge on the same real fixture. It verified air, paper, cloth, applause, opposing end dominance, uninterrupted bed playback, a quiet interval, returning visitors and a single whistle. Its 9.474 s WAV peaked at −8.06 dBFS. This probe tests routing and transitions only.

A separate native Movie Maker run of this journey produced 695 MJPEG frames at 1920×1080 and 24 fps with 28.958 s of matching PCM16 stereo at 48 kHz. The sample peak was −8.12 dBFS. The AVI header, actual packet count and PCM length agreed. The engine console reported a smaller frame count, so inspect the container. The headless dummy renderer crashed on the initial movie probe. Use a rendered window for Movie Maker. Movie Maker time must be excluded from real-time performance results.

The local evidence root in this task's sound worktree is `Local-TERRACE/qa`. Each `matrix-{en,ru}-{1280x720,1920x1080,2560x1440}` folder contains the run log, the performance, settings and reduced-mode screenshots, a native WAV and a playable campaign copy. The `probe` and `movie` folders contain separate technical runs. `audio-meter.jsonl` contains the numeric checks. No recordings or playtest saves enter Git.

### Reproduce a playable save and capture

Build the client and import the project first. Set GODOT_BIN to a Godot .NET executable and TERRACE_DEV_LIBRARY to the existing approved internal art selection. Use a fresh output directory for each run. The script creates an isolated user directory, saves and reloads through the game, then copies the resulting slot to the capture folder. The sample is a July 2026 home result with a confirmed banner and coordinated chant.

```sh
export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/qa/stand-ru-720"
mkdir -p "$TERRACE_CAPTURE_DIR"
"$GODOT_BIN" --rendering-method gl_compatibility --audio-driver Dummy \
  --path src/Terrace.Client --resolution 1280x720 \
  --script "$PWD/tools/qa/phase73_audio_route.gd" -- \
  --language=ru --window-size=1280x720 --procedural-audio
python3 tools/qa/phase73_audio_meter.py --library "$TERRACE_DEV_LIBRARY" \
  "$TERRACE_CAPTURE_DIR/native.wav"
```

For the independent mixer probe, append `--layer-probe` to the user arguments. For a movie, include `--write-movie "$TERRACE_CAPTURE_DIR/stand.avi" --fixed-fps 24` before `--script` and pass the AVI to the same meter. A microphone or access to the operating system mixer is unnecessary.

## Owner production brief and listening gate

Use original recordings with written performer, venue, editing, synchronization and distribution rights. Deliver uncompressed 24-bit / 48 kHz WAV masters without limiting, with clean heads and tails, a cue sheet, channel map, recording dates, contributor credits, permissions and SHA-256 for each edit. Keep source masters external until approved. Supply reviewed PCM16 derivatives and explicit routing and loop metadata before enabling any new file in the loader.

| Requested material | Duration and variants | Integration |
| --- | --- | --- |
| Nonverbal open-vowel groups | Two original pulse patterns, small and large groups, loose and tight timing, three takes each. Eight beats per bar, 0.36 s per beat, four bars per 11.52 s phrase plus one bar of handles at either end | Isolated dry mono calls and separate answers on Chants, matching the printed rests. Include a clean 2.88 s one-shot edit and seamless longer loops |
| Home bowl and visiting end | Separate stereo perspectives, three densities, at least two 60–90 s takes per condition with 3 s handles | Independent Stadium beds, decorrelated ambience with marked loop seams and no identifiable music |
| Applause, drum and reaction tails | Dry hand and drum stems matching the chant grid, three 11.52 s variants. Four 2–6 s reactions each for cheers, disappointment and release | Loop only rhythmic stems. Play reactions once on the associated transition |
| Cloth, folded paper and room texture | At least four isolated 1–4 s edits per material, stereo rooms of 45–60 s each | Non-looping display accents, subtle seamless backgrounds for council, press and archive |

For human acceptance, log device, driver, output, revision, sound mode and channel settings. Compare headphones and speakers at comfortable levels. Check the three development loops over three boundaries, the generated fallback, crowd balance, rhythmic clarity, repeated visits, full-time transition, mute and long-session fatigue. Preserve the [7.2 listening checklist](PHASE_72_REMAINING_ASSETS.md) until independent evidence is available.
