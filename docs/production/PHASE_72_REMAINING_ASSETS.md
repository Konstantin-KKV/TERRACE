# TERRACE 7.2 · Portraits, audio and clearance

**Internal founder coverage is 48 of 48 with the complete private library.** Public use of the optional portraits and sound recordings remains unresolved. No visual or audio registry was promoted to commercial status.

## What changed

The previous [7.1 review](PHASE_71_ART.md) covered the staged selection. Its eight global portraits did not exhaust the source. The supplied Production Kit 1.0 contains `libraries/TERRACE_Portraits_Regional_v0.3.zip` with SHA-256 `1378ee6fda4be9db2697c9e7bead17191658379eef60ae5290ba8c08def39e93`. Its registry lists 832 fictional portraits including 72 with worldwide eligibility. The supplied README describes upscaled crops and leaves visual review pending. Collection labels are art catalog terms. They do not establish a person's nationality.

I inspected the 72 global pictures and the remaining contact sheet. Six global files matched earlier named studies byte for byte. Numbers 008, 017, 020, 021, 025 and 028 stay reserved. The 24 missing founder positions now use 13 unclaimed cells on sheet 15 and 11 separately reviewed worldwide plates. These are fixed editorial choices. Different framing, face visibility, legible small prints and preservation of old identities guided the selection. The lookup never uses the current roster order, name, job, geography, appearance, beliefs or achievements.

All 24 previously cast regional founders keep their original coordinates. Earlier file photographs remain labelled and undated. The register does not simulate aging by swapping people. The old 845 positions plus 48 regional founders give 893 distinct active assignments per tested seed, including all 50 annual cohorts of 16. The 22 pilot retakes retain their own reservations. No save schema changed.

### Exact new assignments

Read each four-digit suffix after `30000000-0000-0005-0000-00000000`. S numbers are zero-based cells on `register-v15.png`. G numbers identify `portraits/global/global_NNN.png` in the supplied kit. The original source SHA-256 values for the 11 individual files are pinned in the [founder index](../../src/Terrace.Application/Content/regional-founder-photos.json). Their development copies remain byte-identical. The client converts the display copy to monochrome once and shares that texture across the roster, profile, council and minutes.

| Organization | Founder and source | Founder and source |
|---|---|---|
| The Customs House Stand | Ileana Ortúzar · `0064` · S21 | Inés Calderón · `0066` · G030 |
| Orchard Hill Collective | Pilar Arrieta · `00c8` · S24 | Andrea Osorio · `00ca` · G026 |
| The Lockkeepers | Odile Ferrand · `012c` · S30 | Pauline Harel · `012e` · G041 |
| Vineyard Road End | Élise Varnier · `0190` · S39 | Claire Perret · `0192` · G046 |
| Workshop Gate Assembly | Camilo Valdés · `01f4` · S31 | Mariela Navas · `01f6` · G058 |
| Kiln Road Neighbours | Alma Acosta · `0258` · S40 | Violeta Tobar · `025a` · G068 |
| The Last Tram | Noémie Roussel · `02bc` · S44 | Sabine Leroux · `02be` · G054 |
| Meadow Gate Circle | Marcel Royer · `0320` · S47 | Florian Desmet · `0322` · S48 |
| Los del Andén | Amalia Rojas · `0384` · S56 | Lucía Pino · `0386` · G032 |
| La Loma | Noelia Sáez · `03e8` · S58 | Carla Valdés · `03ea` · G013 |
| Taller del Norte | Luz Molina · `044c` · S60 | Beatriz Rivas · `044e` · G044 |
| El Mercado | Sofía Antúnez · `04b0` · S62 | Alicia Leal · `04b2` · G035 |

To stage the new plates, use an existing **external** development catalog with `interface-v2` and the original kit. The [staging helper](../../tools/qa/stage_founder_portraits.py) verifies the nested library, metadata and source bytes, then writes only the selected PNGs under `portraits/founders`. Re-running with identical files checks them without replacing them. A mismatched existing file is rejected. Missing, disabled or changed files use the member's initials. The game never searches the source ZIP at launch.

```bash
python3 -B tools/qa/stage_founder_portraits.py "$TERRACE_PRODUCTION_KIT" "$TERRACE_DEV_LIBRARY"
```

**Outstanding artwork request.** No new input is needed for internal coverage. For public distribution, supply documented commercial permission for all 48 regional assignments or replacement originals keyed to the same permanent IDs. The 37 locations on sheet 15 include the 13 S entries above and the 24 earlier positions in [SupporterRegister](../../src/Terrace.Application/SupporterRegister.cs). This sheet also serves other characters. Preserve all those addresses if replacing it. The sheet is a 1254×1254 grayscale contact sheet of eight rows and eight columns. The eleven G entries need 256×256 square PNGs with a clear face, no embedded labels and no club marks. Deliver author, source, permission for game distribution and monochrome display, attribution, likeness review and per-file hashes. No request for an alternate younger version of an existing character is implied.

## Verification and limits

Isolated source check based on `334cd1c` plus this implementation. The client build had zero warnings and errors. The two test classes `SupporterRegisterTests` and `ArtContinuityTests` passed 10 of 10 cases. The installer wrote 11 missing files, verified all 11 again with zero writes, then refused an intentional collision in a test library. No private images entered the Godot source folder.

The [native route](../../tools/qa/phase72_founders_route.gd) opened a pyramid campaign, used setup selector signals, clicked the register and visited the four actual profiles of each of the 12 groups by keyboard. It checked the displayed identity, texture, kind, archived marker and distinct photograph hashes. It opened empty minutes, tabled a materials motion, checked all four images in its open record, saved, loaded and visited all 48 identities again. The open motion is evidence of a recorded proposal. This route does not settle a vote. The language and resolution matrix produced 42 PNGs at the specified pixel dimensions.

| Window | EN frame p50 / p95, ms | RU frame p50 / p95, ms | EN / RU photos after reload |
|---|---:|---:|---:|
| 1280×720 | 13.25 / 14.29 | 13.31 / 14.27 | 48 / 48 |
| 1920×1080 | 13.26 / 14.30 | 13.31 / 14.46 | 48 / 48 |
| 2560×1440 | 13.32 / 14.38 | 13.25 / 14.30 | 48 / 48 |

Each window measured 360 process-frame intervals across 72 arrow selections including key delivery and three settling frames. The cap was 75 fps on an Intel Mac with compatibility rendering and dummy audio. These figures describe keyboard selection in four-person registers. They cannot establish dense-roster, stadium or end-to-end input latency. The English and Russian source runs and timing logs are under `Local-TERRACE/p72-art/matrix-{en,ru}-{720,1080,1440}`. See the [hardware checklist](PHASE_72_HARDWARE.md) to reproduce them.

The older Phase 7.1 assemblies generated a compressed seed 99 pyramid save. Its SHA-256 was `4a8e50b5e8173186aea99136c556cf129aec896b3529f0d00c640e97dd18c4ab`. The English 1920×1080 route used `--legacy-founders` with `TERRACE_QA_FOUNDER_SLOT` pointing to that file. All 48 images survived the new motion and the next save/load round trip. The original slot hash was unchanged. This check covers the initial regional roster.

| Additional isolated route | Portraits | Initials | Outcome |
|---|---:|---:|---|
| Catalog with sheets but no founder singles | 37 | 11 | All original cells preserved |
| Test copy with deliberately bad `global_030.png` | 47 | 1 | Only Inés Calderón falls back |
| Private kit disabled | 0 | 48 | All 48 IDs survived reload |

The reduced catalogs intentionally omitted unrelated phase 5 environments. Godot reported missing optional art in those runs. The older 7.1 register route passed both the installed catalog in English and built-in fallback in Russian after correcting a test-script type inference error. The runtime export allowlist check and its four Python tests passed.

## Asset clearance inventory

| Surface | Evidence and current boundary | Before public use |
|---|---|---|
| Built-in resources | The [runtime allowlist](../assets/RUNTIME_EXPORT_ALLOWLIST.json) contains 14 matching hashes. The older [descriptive manifest](../assets/ASSET_MANIFEST.json) lists 13. The additional file is `art/world-land.svg`, the Natural Earth land outline with source version recorded in the allowlist. | Reconcile the descriptive index with the release candidate, preserve source and font notices, verify packaged payload and distribution terms separately. |
| Development files | The unchanged [Phase 6 inventory](PHASE_6_ASSETS.csv) has 183 matched entries and 150 unique digests. Every row is development-only, marked pending for clearance and requiring attribution review. The eleven new singles bring this combined inventory to 194 entries and 161 distinct digests. The larger source kit is separate. | Obtain item-level source, owner, commercial-use terms, permitted changes and exact credits. Exclude unresolved files. Duplicate hashes cannot be licensed by renaming them. |
| Portraits, stadium and rooms | The inventory includes generated artwork with [production notes](REGISTER_ART.md), supplied picture plates, contact sheets and references. The extra portrait index has release permission disabled. | Review likeness, provenance, reuse, modifications, recognizable clothing, badges and background logos. Record the decision against the exact hash. |
| Identity and references | Club badges, flags, banners, fan art, signage, prototype imagery and third-party material can contain protected or sensitive symbols. | Review actual visible symbols and contexts. Replace or remove unresolved marks. Treat reference access and release permissions separately. |
| Fonts and map | Built-in PT, IBM Plex Sans and Roboto Condensed files have bundled OFL notices. Development font subsets and kit geography have separate sources. | Match each shipped face and weight, including any Oswald subsets, to its license and required notice. Retain the data source and transformation record for each map layer. |
| Recordings | The [kit audit](../assets/ASSET_AUDIT.md) lists 54 PCM files and 26 loops. The staged receipt identifies three ambience recordings. All three SHA-256 values matched. Release permission is disabled. | Verify original recording, performers, samples, voices, chants, music, modification rights, credits and distribution permission. Resolve missing provenance or replace the recording. |

A file hash proves identity only. A disclaimer is insufficient. Keep the private catalog out of the public package. Record clearance with the exact source member, rightsholder, evidence reference, platforms, territories, attribution, expiry, reviewer and date. Leave missing evidence pending.

## Independent listening sheet

Status is open. No independent listener is recorded by the automated runs. Use a real audio output and note the device, driver, channel levels, game revision, scene and whether the recording or procedural mode played. Test on headphones and speakers at comfortable levels.

- [ ] Listen to at least three loop boundaries each in HQ (`hq/room.wav`), travel (`transport/train.wav`) and stadium (`stadium/small_active.wav`). Note exact times for clicks, pumping, abrupt tails or distracting repetition.
- [ ] Move from HQ to workshop, archive, trip and match. Repeat quickly and slowly. Check fades, silence, incorrect carryover, accumulated tracks and the relative crowd level.
- [ ] Compare a quiet stand with an active one. Play the chant and its visual equivalent. Check speech or chant clarity, crowd masking and fatigue during repeated use.
- [ ] Check press, toggle, unavailable, confirm, cancel, page, cloth, stamp, till and print sounds. Confirm that each corresponds to the visible action and does not double-trigger.
- [ ] Adjust Interface, Environment, Stadium and Travel separately. Check minimum, mute and restoration. Change focus, save, reload, restart the process and confirm the intended levels persist.
- [ ] Repeat with `--procedural-audio` and with the private kit absent. Confirm the transition remains usable without the recordings. Verify the muted experience still exposes essential outcomes visually.

| Listener and date | Build, device, mode | Scene and cue | Time and reproduction | Perceived result | Issue or acceptance |
|---|---|---|---|---|---|
| | | | | | |
