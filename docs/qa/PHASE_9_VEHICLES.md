# E12 · Match programme and vehicle audio

## Source review

Rechecked the Phase 6 asset register, staged selection receipts, file hashes, the export allowlist, and the actual streams of a restored July 2026 pilot. The only approved **development-only** recordings found remain the three mono PCM16, 44.1 kHz files in the [audio source report](../production/PHASE_73_AUDIO_REPORT.md). Keep the 51 other historical entries classified as unavailable. No public or commercial rights were added. The existing recording brief still applies. The client can run without this directory.

| Staged item | Seconds | RMS dBFS | Peak dBFS | SHA-256 |
|---|---:|---:|---:|---|
| room.wav | 9.95 | −17.63 | −2.85 | c269530eba7a5877fc7a99c1cee127fe10922da32e69c72b12ba00019363afdc |
| small_active.wav | 11.95 | −17.33 | −2.85 | f17a86f6c7705b8fa81d2c8864f3183600f2eaa59f8f71ccfd85eada27dd3cb9 |
| train.wav | 9.95 | −15.81 | −2.85 | 63c302b0afc1d0045dbe877786a9297a6880ea0b50258667692fdce9bbb90100 |

No full-scale samples in these source files. Reproduce with phase73_audio_meter.py --library and check_release_assets.py --check-library as in [the baseline](PHASE_9_CONTROL.md). All 688 internal records and the export allowlist passed. No source WAVs in Git.

## Two defects

On the original client (23f0771e), a 280 charter opened the stadium bed on the coach spread. A second fixture link in the Yekaterinburg file activated the recorded train even though no ticket was paid. Both reproduced in private studio347b. Discard studio347, where the fixture probe assumed the optional cancellation field existed.

JourneyProgramme classifies the lead vehicle from the recorded option. It also supplies the illustration category at headquarters and on the match programme. A combined contract always has a road component. Original rail blocks stay on the receipt. Travel audio requires an open programme with a real, standing, away booking and no result or outcome. The city file uses paper and room noise even when it offers a shortcut. Offering a bus or an empty ticket alone doesn't play a vehicle.

A coach uses original filtered tyre and underbody noise, with a single lateral passing sound. It shares the Travel fader, async preparation, caching, crossfade and level limits with rail. No new recordings or songs. Paper, the stadium, rail and the UI retain their existing sources. No economic change or save migration.

## Verification

- Build the solution. Run Travel_bed_ in Terrace.Persistence.Tests with TERRACE_QA_PRIORITIES_OUT pointing at a fresh absolute folder. The four isolated round trips give coach, rail, unpaid and cancelled. Recheck after settlement. The coach debit is 280, the rail debit is 90. Preserve both the cancellation and the original transaction. 494 simulation tests and 146 targeted persistence tests passed.
- Launch phase9_road_audio.gd with --capacity --large-ui and TERRACE_QA_CAREER_SLOT set to each generated JSON. The restored date is 10 July 2026. Godot 4.7.2 .NET, compatibility GL, Dummy. Each arm opens the match programme, closes it, opens the atlas and returns to HQ twice with a save and reload. The city shortcut is visible and the map now reads Archive on Environment. The train uses the staged loop on Travel, the coach uses the generated stereo loop on Travel. No vehicle at an unpaid or cancelled match. Check the programme, payments, day and same source PCM on return.
- Repeat coach and rail using phase9_road_fader.gd --capacity --procedural-audio at default scale. Keyboard changes to Travel go 80 → mute → 100. At mute the source stops. Other faders stay enabled. Read back the applied setting from disk. Record only native procedural feeds at 22,050 Hz and the Master path through AudioEffectRecord, stereo PCM16 at 44,100 Hz. Private studio348, studio349 and studio350.

| Source or transition | RU seconds | EN seconds | RU peak dBFS | EN peak dBFS |
|---|---:|---:|---:|---:|
| Road loop | 12 | 12 | −4.95 | −4.95 |
| Rail loop | 12 | 12 | −6.06 | −6.06 |
| Road route | 13.932 | 13.932 | −12.03 | −13.43 |
| Rail route | 13.839 | 14.303 | −12.69 | −12.78 |

Each vehicle loop was byte-identical across RU and EN. For the road, the left and right sample differences at the join are 597 and 797 versus within-loop 99th percentiles 2,763 and 2,806. Rail 82 versus 292. No full-scale samples in the two loops or four mixed captures. These are digital checks. Independent listening, hardware output, weather and broader scene coverage remain open.
