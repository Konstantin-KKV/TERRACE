# Phase 7.3 · From the council to the stand

## What the player can change

A group chooses attendance, commits transport or a home budget, prepares a print and can add one artistic programme. A rehearsal uses the selected paid revision and checks permission and cash without placing another order. Changing the workshop master does not replace the print. The quote, cashbook, programme, album and historical record distinguish the base order from the supplementary debit. The ticket gives the total. The individual career does not gain access to group funds.

| Supplement | Additional cost | On a full approved performance |
|---|---:|---|
| Colours | 12 | Scarves and flags |
| Paper | 24 | Colours with confetti and streamers |
| Lights | 30 | Scarves and soft illumination |
| Panorama | 48 | All eight artistic layers, including coloured glow, haze and smoke |

The original print works independently. An extra edition requires a cancellable solo print and the group's mandate. Joint and already settled orders retain their earlier rules. The player can leave the supplement out, choose a simpler permitted treatment or cancel the display. Costs already paid stay on the books. An order reserves no right to attend.

The venue profile controls paper and colour treatments. Panorama also requires a club fixture, acceptable relations with the administration and no applicable identification restriction. An approved boycott blocks an order. Permission is checked again on the day. Withdrawal suppresses the extra effects, a partial deployment retains only the scarf cue from the supplement, and no display means no supplement on screen. Base print coverage always comes from the actual deployment. A successful programme earns one credit, with at most two prior credits counted towards later approval. The credit can offset prior losses of standing. There is no random incident roll or invented press reaction. The visible audience reaction is a projection.

## What the player can see

The original simulator supplies the fixture, club perspective, score, participants, chant and print. The same stage moves into a full-window review. The player can pause, step between scenes, choose a scene, change lighting or crop and return to the match. The paid flag preset keeps its poles and cloth movement. Card stripes and workshop layers retain their material. Seeking sets the reveal of the material as well as the atmospheric cues.

An unplayed match stops after arrival, entrance and any planned display. A played match adds play, interval, tension, the supported side's and opponents' goal reactions when applicable, whistle and response. Goal groups are highlights. The database supplies totals without an event clock. A goalless game has no goal scene. There is no inferred chronology, player injury or goal minute.

Context uses approved boycotts, non-club fixtures, points within reach in the last two rounds, repeated anniversary dates, joint work, shared cities and the previous meeting. The table excludes the current match and all later results. The pilot has no authoritative derby, cup-round or European knockout tagging. A shared city is a cue for local interest. Neither weather nor background spectator counts are attendance records. The group roster and seats remain separate from this explicitly illustrative crowd. The model has no individual gate timestamps.

## Evidence

| Native case | Result |
|---|---|
| Home, 10 July 2026 | Council, original print, later revision, return to r1, 40 + 48, 2 of 2 holders, 4–0. Review and reload use r1. |
| Short crew | 60 + 48, 2 of 3 holders, reduced outcome retained through reload. |
| 24 July 2051 | Home anniversary, 32 attending, 3–3. Paper combination, both goal groups. |
| 7 August 2051 | Away, 3 attending and 29 left out. A 1–4 home score is a win for this travelling group. |
| 21 August 2026 | Away, 2 attending, sparse bank, 4–0 defeat. |
| 4 September 2052 | Title pressure, 32 attending, dense public study, all eight cues, 0–3. A full show can accompany a loss. |

The workshop test follows the order ID through material consumption, the original transaction and the report. The cancellation route checks both debits and the withdrawn order. Historical validation checks dated permission, receipt identity, signed costs, participants against memories and the report day. The optional edition uses format 40. The earlier opening migration is restricted to its own version. Existing saves without an edition do not acquire a fictional order.

## Repeating the checks

Build the solution and import the client into Godot .NET with the local library configured. Use fresh output directories. Each route uses isolated profiles. The final matrix expects the ground cases under grounds-final/draw-1, the native balance and sound runs under integrated and the workshop runs under matrix-final.

```bash
dotnet build Terrace.sln --no-restore
dotnet test Terrace.sln --no-build
bash tools/qa/phase73_matchday_matrix.sh "$out/matrix-final"
bash tools/qa/phase73_matchday_matrix.sh "$out/no-kit" fallback
bash tools/qa/phase73_matchday_matrix.sh "$out/record-final" film
python3 -B tools/qa/phase73_audio_meter.py "$out/record-final/film/movie.avi"
python3 -B tools/qa/phase73_acceptance.py "$out" "$out/journeys.json"
```

See the [balance study](PHASE_73_GAMEPLAY_BALANCE.md), [audio study](PHASE_73_AUDIO_REPORT.md), [stand study](PHASE_73_ATMOSPHERE_REPORT.md) and [frame timing](PHASE_73_PERFORMANCE_REPORT.md). For an independent session start with the [playtest guide](PHASE_73_PLAYTEST_GUIDE.md).
