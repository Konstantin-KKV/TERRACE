# B03.04 · The last scene can be resumed

Reproduce the original issue with the unmodified d7abcdf5 client, phase9_last_beat.gd and --shortfall --prior. Open the recorded 4–0 review, move through eight next buttons to the last reaction. Play went back to Arrival because the client equated the last scene index with a completed replay. See fit439/ru/05-last-seek.png and 05b-restart.png under Local-TERRACE/p9. No save edit is necessary.

The full-screen view now shows the elapsed and total duration of this exact sequence. The top line differentiates the final score from the position in the replay. A rehearsal has no score and uses its own duration. The existing sequence only knows goals by side. Goal minutes, a running football score and relative goal order cannot be inferred. No time state was added to saves. Durations use one cumulative offset array per opened review. The label only updates on second boundaries. At the end keep the original final illustration. Only a natural end sets the restart flag. A seek or a paused attendance check keeps the scene available.

Run the original Godot command from [MONTH](PHASE_9_MONTH.md) with phase9_last_beat.gd and --qa-draw --check-preview plus the flags below, recording in a fresh directory for each. The native regression uses the actual paid revision and buttons. A 2.8 + 2.5 + 6 second rehearsal shows 00:08 / 00:12 after a seek 48% into the display. The home sequence is 30 seconds. A seek 48% into Response shows 00:27 / 00:30. Press Play, pause for more than a second, resume and wait to finish. Confirm 00:30 / 00:30. Play restarts at zero. Next seeks to the entrance at four seconds. The score and timer do not overlap. The original slot must be identical after closing, including the paid edition and order. The inherited archive check then opens the actual review again.

| Directory under fit441 | Native window | Flags and resulting work |
|---|---|---|
| en | 1920×1080 | --wave-eight, complete, 40 + 48 |
| en-zoom | 1280×720 | --shortfall --workshop-zoom, partial, 66 + 48 |
| ru-zoom (fit442) | 1280×720 | --wave-eight --workshop-zoom, complete, 40 + 48 |
| ru | 1280×720 | --shortfall, partial, 66 + 48 |

The old assertion in fit441/ru-zoom expected all 255 bits after reload despite the reduced motion profile disabling glow and lamps. Preserve the error log. The fresh fit442/ru-zoom run checks 190 (255 minus 1 and 64) and quality zero, plus the active effects and reload. The other three rows passed in fit441.

The earlier fit440 pass covered the partial states in RU. The two English trials there omitted both work options. That created the 66 order while their archive assertion expected a complete order. They are excluded. The paired fixtures above keep the original assertions. Separately, the client compiled without warnings or errors, all 501 simulation tests and 292 focused persistence tests passed. No runtime or schema change in those two projects. This checks a replay and rehearsal, with the original memory and gate actions retained. It does not evaluate how players feel about pacing.
