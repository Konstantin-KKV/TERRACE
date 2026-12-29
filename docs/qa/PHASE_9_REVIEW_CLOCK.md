# E12.05 · A saved match owns its play clock

## Reproduction

The visual review advanced through Play for 3.2 seconds. Singing and drumming inherited the ambient room clock, even after jumping into the middle of a recorded game. The two clocks had unrelated origins. In the initial RU trace (studio355), compare stream time against the approximate first rendered frame or the 48% seek plus elapsed wall time at source speed. Median errors for echo / unison, in seconds, were 1.83 / 1.82 from the start, 4.50 / 4.54 on seek and 5.36 / 5.52 after a pause. The control reported no voice in the silent arm.

## Change

Only the actual Play passage now carries the fixture ID into the mixer. Start, seek and resume take the source position from the recorded playhead and the same intensity-dependent speed as the spectator gestures. A running source crosses into the passage once. Late or unmuted sources start from its current time. Other rooms keep their own clocks. The sampler follows the active passage each frame, refreshing on playhead changes and scene exit. No file or game record stores the mixer state.

The first instrumented echo run (studio356) observed no Play frames. It failed and is excluded. We added explicit moment markers and kept only the isolated review window on top. A subsequent timed trial (studio357/cloth-ru) exposed a real interaction. On a fast performance both hands remained occupied until the first response had already ended. A holder now finishes folding before the exchange, reserving at least the last three quarters of one beat for their own movement. A slow or absent call retains the usual 42% fold. The visual probe requires no voice gesture under a raised display.

## Reproduction and limits

Use the five [private scenario saves](PHASE_9_CHORUS.md), with echo also used under --still. Set TERRACE_TRACE_BENCH=1, TERRACE_QA_CAREER_SLOT and a fresh TERRACE_CAPTURE_DIR per run. Use phase9_review_sound.gd --capacity --procedural-audio. The inherited keyboard route checks identity, voices, actual grip, handoff, rest, archive and saved receipts. It seeks 48%, plays, pauses, waits for silence and resumes before exit. The review exits back to the same records. The verifier compares sampled player position directly with in-game seconds multiplied by source pitch. No correction for audio hardware or callback latency. This is a more precise reference than the control's wall clock.

Run phase9_review_clock.py with --full and the twelve run directories. Local regression limits are 180 ms at p95 (half a source beat), under 360 ms maximum and under 120 ms p95 between the two feeds. These thresholds detect playhead loss. Independent listening still matters.

## Results

[Complete run table](PHASE_9_REVIEW_CLOCK.csv). Godot 4.7.2 .NET, compatibility GL, Dummy. Private studio359 holds RU 1280×720 and EN 1920×1080 at default scale. Each language had echo, pulse, cloth, broken, reduced crowd and no song. 12 successful runs, 3,943 samples, including 3,312 at which the recorded voice was playing. No invented lead in the two no-song cases.

| Passage | Samples | Highest median ms | Worst p95 ms | Peak error ms | Worst paired p95 ms |
|---|---:|---:|---:|---:|---:|
| From the start | 2,807 | 80.65 | 155.19 | 182.72 | 0.00 |
| After a seek | 561 | 42.60 | 84.66 | 111.32 | 0.00 |
| After a pause | 575 | 49.21 | 98.59 | 104.45 | 0.00 |

The original fixed order, gesture and response checks passed again. Rendered audio and visible motion do not have sample-accurate synchrony. Dummy mixer update intervals can be about 93 ms. Measure perceptual latency separately on actual hardware. The highest mixed sample peak was −13.23 dBFS with no full-scale samples in these sessions.

The mixer clock now has full-file digest 5cac9e9a003bbe030f1bcb71fc3fcbae6c1168b6af12da58c21da2fda783a60c. Compared the routing control from d6c17357/fit354 to fit358. All [ten input streams](PHASE_9_AUDIO_BUSES.csv), rates, PCM checksums and buses matched. Target function through the end of the source file remained byte-identical (2e5b588509ae31dbec8aa1fdea8a96742206ce66f26ef37d78ba21d96450d7ac). Reviewed the changed source clock, then updated the mixer digest and verified the same 688 internal assets. No permissions changed. Build clean, 501 simulation tests, 146 selected persistence checks and seven clock verifier tests passed.
