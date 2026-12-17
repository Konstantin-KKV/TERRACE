# P8-377 · Rhine and Danube illustrations

## Internal coverage

The supplied Production Kit 1.0 portrait library has 832 fictional records. All declare worldwide eligibility. Collection labels are catalog terms. No collection is a biographical assertion. The archive, originals and pictures stay outside the repository. Neither this review nor the kit's pending metadata establishes commercial clearance, likeness consent or authenticity as photographs.

The [assignment index](../../src/Terrace.Application/Content/regional-circuit-portraits.json) links 207 German and 57 Serbian starting members to 264 distinct internal illustrations by permanent founder ID. The same address works on either single-country start and either linked start. Sheet 17 does not claim a date, an intake or an earlier photograph. Older sheets 1–16 and pilot retakes retain their positions. The index is separate from signed simulation content and adds no simulation or save fields.

Selection used the following checks.

- Reserved all global prints, including known repeats. Inspected 18 supplied source sheets of 32 portraits, retaining 371 candidates after screening for visible flags, distracting insignia, obstructions and similar compositions.
- Compared coarse image composition against prior sheets (904 positions), global prints and other candidates. The selection used 16×16 block luminance correlation to favor distinct compositions. Maximum recorded correlation for the 264 selected images against one another and the reserved references was 0.768 rounded. This is a screening heuristic. It cannot certify unique likenesses.
- Assigned the selected prints once, prioritizing different compositions and source sheets within each founding group. Only the permanent synthetic IDs and group sizes entered the assignment. Names, occupations, appearance text, affiliations, geography, ancestry and citizenship were not selection criteria. No cast changes occur on sorting, aging or gaining office.
- Each founding group has distinct source collections on its opening roster. The runtime verifies each individual PNG against its assigned digest before displaying it. The English and Russian dossier credits and accessibility labels distinguish fictional illustrations from photographs. Missing, disabled or mismatched art falls back to the same person's initials.

## Local verification

Use an external working development catalog and the original private kit. The switch stages only this circuit. The pre-existing default stages only the original 11 founder files.

```sh
python3 -B tools/qa/stage_founder_portraits.py --circuit "$TERRACE_PRODUCTION_KIT" "$TERRACE_DEV_LIBRARY"
dotnet test tests/Terrace.Simulation.Tests -m:1 --filter "FullyQualifiedName~ArtContinuityTests|FullyQualifiedName~SupporterRegisterTests|FullyQualifiedName~RegionalPortrait"
dotnet build src/Terrace.Client -m:1
TERRACE_CAPTURE_DIR="$OUT" TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility --resolution 1600x900 --audio-driver Dummy --script "$PWD/tools/qa/phase8_circuit_portraits_route.gd" --quit-after 14000 -- --language=ru --qa-draw --all-circuit
```

Staging checked the original nested library digest, source coordinates, eligibility, hashes and exact founder coverage. First installation wrote 264 new files. A second wrote zero. The original mode wrote its eleven. In a separate temporary library containing P-002 at the P-001 path, the installer refused to overwrite it. The client build succeeded and 13 focused tests passed.

Godot 4.7.2 .NET, macOS Intel, seed 99, isolated new slots. The route checks list and card texture identity, matching council portraits, credits and unique decoded image hashes. It saves and reloads, revisits every selected row by keyboard and compares the rendered image hash.

| Native route | Distinct members read twice | Illustrations | Initials |
| --- | ---: | ---: | ---: |
| RU, 1600×900, all 67 starting groups | 264 | 264 | 0 |
| EN, 1280×720, two groups | 7 | 7 | 0 |
| EN, 1280×720, P-002 at P-001 in a separate catalog, `--damaged-circuit` | 7 | 6 | 1 |
| RU, 1280×720, `--without-local-kit` | 7 | 0 | 7 |

Without `--all-circuit` the route checks Peta skela and Die Spanschachtel. It writes four local register screenshots to the capture directory. The wrong-file test logged the expected art warning for position 17/1. No source artwork or private captures are distributed.

**Outstanding review.** The supplied plates share a terrace viewpoint and some faces have a similar pose. Fixed illustrations may not fit the player's interpretation of a person. The neutral credits, original private appearance text and local fallback preserve this distinction. P8-377 also asks for appearance options. The fixed baseline alone does not close that requirement. Commercial review and coverage of future casts remain separate.

## Personal profile choices

The [optional second set](../../src/Terrace.Application/Content/regional-circuit-alternatives.json) contains 48 further fictional prints from 15 of the screened collections. Their maximum recorded luminance correlation against reserved and selected art, including each other, was 0.816 rounded. Source metadata and raw SHA-256 checks remain mandatory. No collection name is exposed in the profile. The extra set can be staged separately after the base set.

```sh
python3 -B tools/qa/stage_founder_portraits.py --choices "$TERRACE_PRODUCTION_KIT" "$TERRACE_DEV_LIBRARY"
dotnet test tests/Terrace.Simulation.Tests -m:1 --filter "FullyQualifiedName~ArtContinuityTests|FullyQualifiedName~SupporterRegisterTests|FullyQualifiedName~RegionalPortrait|FullyQualifiedName~CircuitPortrait"
```

Open **Personal career → Profile → Choose a portrait** or **Личная карьера → Профиль → Выбрать портрет** as any of the 264 circuit founders. Browsing four prints at a time leaves the current image intact. Picking a thumbnail reserves it for this character. **Restore original** clears that override and releases the alternative. The neutral appearance text is still an independent, optional profile field. Portrait selection preserves unsaved fields.

Only the permanent ID and alternate plate number go into the local Godot preference file `user://circuit-portraits-v1.cfg`. The selection follows that person across campaigns on this device. The device holds at most 48 concurrent alternate assignments. Every default remains reserved. The selector hides when no choices or override exist. Lost or damaged art falls back to initials. Invalid or conflicting preferences do not take effect and the UI refuses to overwrite the conflict. Changes to the staged catalog take effect on a fresh game launch. Save files travel without the device preference.

The first run installed 48 new files. A second verified all 48 without replacement. Both older modes still verified their 264 and 11 entries. The client compiled cleanly and 14 focused tests passed. The native route above supports these alternatives to `--all-circuit`.

| Options and locale | Observed |
| --- | --- |
| `--portrait-choice`, EN 1280×720 pointer | P-059 → P-267 → P-059. Preserved draft citizenship and appearance while editing. After reload, only the portrait had changed. Card, list and reset agreed. |
| `--portrait-choice --keyboard`, RU 1600×900 | Same route, activated controls by keyboard. |
| `--portrait-choice --stored-choice`, EN 1280×720 | Loaded P-267 from an isolated synthetic preference on cold start. |
| `--portrait-choice --conflicting-choice`, RU 1280×720 | Rejected P-267 claimed by two founders. Verified the conflicting file's SHA-256 stayed unchanged. |

The choice route captures the selected profile, membership register and restored profile locally. The wrong-file and disabled-kit routes passed again with the optional feature enabled. No other character populations or save versions changed. This provides a local choice for the linked circuit cast. Other populations and broader appearance editing remain outside this evidence.

## Optional choices for edited and later careers

A fictional local founder or a simulated seasonal entrant can use the same 48 optional spare illustrations in their personal profile. Their device key uses the stable person ID, club ID and seed. The key is independent of name, language, ancestry, citizenship and appearance fields. Existing circuit choices still follow the permanent founder. Different editions of a local project with the same seed and unchanged local IDs intentionally share the choice. No local plate is assigned to two owners. The optional local catalog is required to see alternatives. A missing file leaves the default photograph or initials.

RU 1280×720 and EN 1920×1080 passed the local route. Selecting P-267 retained the unsaved scarf description. The parsed campaign before and after the change matched. Reload retained the chosen illustration and Restore returned to initials. RU circuit control restored P-059 and the EN absent-library control returned seven sets of initials twice. A new simulation test separates two seeds for the same founder and transfers a released plate to the following intake. Default older intake photographs still need subjective review. Choosing an illustration does not verify a likeness or grant distribution rights.

## Berezina assignments · 0aca01a

The [additional index](../../src/Terrace.Application/Content/regional-berezina-portraits.json) supplies P-313 to P-360 for the 48 new fictional founders. Numbers 1–264 and 265–312 keep their original assignments and optional status respectively. Run the existing private installer with the additional flag `--berezina` on a local internal library. The staging run added 48 original files. The second pass and the previous two packs added zero. No image bytes are included in Git or the exported app. The kit's review flag remains pending. With the library missing the same identity displays its initials.

The local visual review inspected all 424 remaining non-global candidates with pending metadata and compared 12×12 luminance samples against 904 earlier sheet positions, 72 global prints and 312 circuit and alternative illustrations. The highest sampled correlation is approximately 0.85 against the prior pool and 0.82 within this set. Every opening group uses four collections. Similar camera angles persist. Hash uniqueness cannot certify a unique likeness or commercial clearance. Artwork never supplies a nationality, vote, political view or biographical property.
