# E12.02 · Match reactions and stand music

The stand used two different faders for applause and the whistle, neither independent of drumming or material effects. The music fader previously scaled individual players. Both group controls now reach native Godot buses. The same Music fader keeps the old settings key and gates manual playback too.

| Send | Comes from | Default % | Feeds |
|---|---|---:|---|
| Music | Chants and Percussion | 100 | Master |
| Interface | Buttons, page, stamp, till and print | 60 | Master |
| Environment | Room, council, archive, workshop | 80 | Master |
| Stadium | Ground, home and away spectators | 100 | Master |
| Travel | Rail and charter | 80 | Master |
| Chants | Voice tracks and personal playback | 85 | Music |
| Percussion | Drums | 75 | Music |
| Atmosphere | Air, paper and cloth | 65 | Master |
| Reactions | Applause and final whistle | 65 | Master |

Keep Master at the player's previous choice. Preserve every individual gain even under a muted parent. Zero stops the affected sources. A missed final whistle cannot play on unmute. If an old profile lacks reactions_volume, inherit the quieter of its two old sends so that no previously silenced signal returns by accident. This can lower an old reaction until the user chooses the new slider. The current file format is still v3.

## Source and signal audit

Full mixer before (7e23684a) f75f3a8d4f13a8b2c92cf8228a913b6c64d59da35736fefc19232a81715709b2. Routing and single gain application changed the file to ca6436df3b76ff8ff7894634a61507f91077af0bf174203a3b8ab6f2472ab02c. The complete renderer from RenderStem onward matches byte for byte, SHA-256 06c6a5bd8ccb91c344457df4006f47afdcc40ae69bc2fa23b79bb4c2a7746c21. Reaction targets also unchanged. [Ten live PCM feeds](PHASE_9_AUDIO_BUSES.csv) agree exactly by bytes, rate and SHA-256 across the previous client and both new locales. Only Applause and Whistle changed their immediate output. Updated the registered mixer digest after this comparison. Both motifs remain unchanged, internal with commercial review pending. No change to source checks, pattern approval, usage or credits. The 688 internal records, export allowlist and 17 inventory tests passed.

## Native proof

Godot 4.7.2 .NET, compatibility GL with Dummy audio, procedural fallback. All captures private in Local-TERRACE/p9. No listening verdict.

- The first setup (fit351) stopped on the inherited continuity assertion. The old check assumed a position increasing forever. The same original client in fit351b/prior rolled from 6.507 to 0.158 seconds on the same seven-second playback handle. Now verify that handle and wrapped elapsed time along with both end levels. The corrected original and fit352/split-ru passed, with 14.396 and 14.489 seconds recorded.
- phase9_bus_profile.gd in fit353 covered eight launches including defaults, old silent stadium, muted percussion or atmosphere, partial gains, explicit reactions and muted Master. Confirmed each bus and send, actual slider and persisted values. No real player settings used.
- phase9_stand_mix.gd --procedural-audio --music-probe --layer-probe --independent in fit354. RU 1280×720 and EN 1920×1080 paid, advanced, played, reloaded and compared authoritative records. Synthetic phase changes exercise just the existing playback bridge after the actual fixture. These are engineering captures. The 50% music setting left source levels unchanged. Music mute stopped drums and singing while keeping claps and air. Muting reactions kept air, voices and drums. No whistle replay after unmute. With atmosphere and percussion muted, applause and the whistle both played. Master captures 29.071 and 29.257 s at 44,100 Hz stereo PCM16. Peaks −8.30 and −8.16 dBFS, no full-scale samples. 494 simulation tests and 146 targeted persistence checks passed.
- Separate travel evidence in [Vehicles](PHASE_9_VEHICLES.md). Phase locking, broader accessibility and external playback still need their own evidence.
