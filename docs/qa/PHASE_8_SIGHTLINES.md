
# V220 · Read the projected words

The opt-in workshop observer reuses a byte array on the real surface. It counts only the exposed non-space marks of the composed layers. It separates folded and incomplete material, crop, insufficient projected size, unsupported marks and complete rendered marks. Substitute fonts that preserve the character count as printed. A question mark replacing an unsupported glyph does not. This is a geometric indicator, not proof that a human can read a particular typeface.

46 focused simulation tests passed. Eight new native sessions in studio421 used RU 1280×720 and EN 1920×1080 with sightlines, away_run, run and font. The two original captions yielded these counts across fixed conditions. See 01-both, 02-right, 03-restored, 04-sparse and 05-crew. The guidance prioritizes wide view with a crop and suggests crew changes for absent hands. Switching back restores the original result. No draft or save changes.

| Locale | Wide | Right | One absent | Back |
| --- | --- | --- | --- | --- |
| RU, 20 marks | 7 printed, 13 folded | 7 cropped, 13 folded | 3 printed, 17 folded | 7 printed |
| EN, 15 marks | 5 printed, 10 folded | 5 cropped, 10 folded | 1 printed, 14 folded | 5 printed |

## Stand timing

[Three launches pooled](PHASE_8_SIGHTLINES.json) with phase72_verify_profiles.py on stand421a,b,c. Same Godot compatibility settings as [V208a](PHASE_8_STAND_PROFILE.md), Intel Mac, Radeon Pro 5300, 1920×1080. This profiles the live end outside the workshop. It cannot establish the cost of the rehearsal observer in isolation.

| People | Frames | p95 ms | p99 ms | Worst ms | Over 16.67 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| 2 | 2493 | 14.480 | 14.800 | 19.077 | 11 |
| 200 | 1246 | 13.888 | 14.532 | 19.728 | 1 |
| 600 | 1234 | 11.178 | 14.488 | 23.550 | 3 |
| 1008 | 2469 | 14.086 | 14.423 | 23.077 | 6 |

Dense redraw 60.14 Hz. Tail misses increased relative to the V208a sample. The dense p95 changed by 0.027 ms. No claim for other hardware.
