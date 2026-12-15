# Phase 7.1 · Club files and match albums

Internal review on 15 December 2026 against `539c856` with the art changes isolated. No save schema, simulation state, content pack, gameplay rule or artwork file changed. Existing campaigns get the new editorial selection when opening their albums. Match evidence and the saved roster stay intact.

## Portrait audit

The built-in contact sheet has eight positions. The 14 optional 8×8 sheets in `assets/illustrations/register-v2.png` through `register-v15.png` provide 896 more. All 14 SHA-256 values matched `PHASE_6_ASSETS.csv`, and the staged development copies were byte-identical. The separate 1.0 selection manifest names eight generic global portraits from `TERRACE_Portraits_Regional_v0.3.zip`. Those entries carry no character mapping and have release permission disabled. Loose character studies were also left outside the register.

The two authored regional rosters have 48 founders in 12 organizations. All 48 previously missed the register because their permanent IDs lie outside the original founder ranges. The explicit regional table now covers 24. It preserves every one of the existing 845 positions per seed, including all 50 annual cohorts of 16. The 22 pilot retake positions stay reserved even when another seed uses the originals. Of the 904 available positions, 891 are therefore reserved across seeds and 13 remain free. The counts measure cell assignments, not perceptual uniqueness.

The file key is permanent character ID plus the pre-existing pilot retake policy. Sheet 15 has an authored age direction of 20–24 in `REGISTER_ART.md`. Twelve new assignments fit that age range on opening day. Twelve older founders receive a clearly labelled undated earlier portrait. The remaining 24 keep their initials. Missing optional art, unknown IDs and unsupported later cohorts never borrow another identity. The intake year identifies a file cohort. No capture date is invented. Geography, name, appearance, current job, politics, personality and performance never enter the lookup. No demographic or behavioral attributes were inferred from artwork. A full catalogue of commissioned portraits and commercial likeness clearance remain outstanding.

## Historical selection

The album uses the original ticket key with the venue, date, linked season and recorded attendance. The key already includes fixture, organization, score and display outcome. Filters, translated words, ordering and the number of earlier visits have no influence. The fixture supplies the correct side of the result. International fixtures favor a mapped ground. Close-ups are occasional, with extra weight on decisive results. Travel requires a paid, matching, attended, uncancelled journey. A shortfall favors the actual booked legs. Flag details require a completed display and a visible flags layer on its committed revision. An unmapped ground gets no invented stadium. A tournament victory and a recorded tradition can change a museum illustration. Every photograph remains labelled as an illustration.

Existing `ref01` art supplies two result details. Large sources support six framings. The three 378×250 gate and rail plates pan left or right at full height or keep the central view. Small result plates stay intact. The optional-art fallback uses internal club rooms instead of the full portrait sheet. No new artwork was imported.

## Comparison

Eight original 50-year checkpoints in the local Phase 7 mandate set supplied 880 organization passport entries. The old selector and new selector ran on the same saved entries in reverse date order. The table counts distinct print keys, treating mapped stadiums separately, merging unmapped ground with the gate and collapsing small result plates to a single frame. The 378×250 sources had one possible cut before the change and have three now. A crop is a framing of an existing illustration. The second measure counts adjacent equal print keys within the same album.

| Seed | Path | Visits | Distinct before → after | Adjacent repeats before → after |
| --- | --- | ---: | ---: | ---: |
| 2026 | Travel | 139 | 22 → 34 | 20 → 8 |
| 99 | Travel | 139 | 20 → 35 | 28 → 4 |
| 2026 | Crew | 141 | 25 → 34 | 18 → 6 |
| 99 | Crew | 141 | 25 → 40 | 24 → 3 |
| 2026 | Press | 14 | 8 → 11 | 1 → 1 |
| 99 | Press | 14 | 8 → 12 | 0 → 0 |
| 2026 | Passive | 146 | 25 → 32 | 14 → 5 |
| 99 | Passive | 146 | 27 → 37 | 7 → 5 |

Adjacent repeats declined from 112 to 32 over 872 adjacent pairs. The most frequent print in the two passive careers dropped from 44 to 12 uses and from 29 to 10. The short press careers lost one subject each, from seven to six, while offering more framings. A new ticket never changes an existing image to enforce visual alternation.

## Verification

- The isolated .NET 8 client build completed with zero warnings and errors. The test filter covering `ArtContinuityTests`, `SupporterRegisterTests` and `VisitArchiveTests` passed 13 of 13 cases.
- Godot 4.7.2 Mono ran in a native 1600×900 compatibility window on Intel macOS with dummy audio. `tools/qa/phase71_art_route.gd` launched the regional campaign in English and Russian. The four list icons matched their file textures and stayed distinct through save and reload. The Russian route also passed with `--without-local-kit`.
- With `TERRACE_QA_CAREER_SLOT` pointing to the seed 99 travel checkpoint at 50 years, `--album-check --album-all` inspected all 139 tickets in each language and repeated the selections after saving and loading. Both runs saw eight subject categories and 35 distinct texture hashes. Every texture matched its original fixture after reload. Including four different mapped stadiums, those 35 framings use 11 distinct source views. The original slot hash was checked after each run. The route clicks navigation controls and uses selection signals for the list rows. Screenshots go to `TERRACE_CAPTURE_DIR`.
- Local evidence lives in `Local-TERRACE/p71-art/` under `v2-regional-ru`, `v2-regional-en`, `v2-regional-bare`, `v3-full-ru` and `v3-full-en`. Logs include `build-v3.log`, `managed-v3.log` and `census-v3.log`. Commercial clearance, Apple Silicon behavior and audio were outside this check.
