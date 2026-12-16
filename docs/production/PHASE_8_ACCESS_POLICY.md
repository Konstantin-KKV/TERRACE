# P8 · Stadium access in the fictional pilot

## Scope and checks

This increment covers parts of P8-631–650 and the policy calibration in P8-671–680. It extends the existing domestic ownership case. The [historical scope note](../research/PHASE_8_STADIUM_ACCESS.md) records separate research for Russia. None of the simulated outcomes are forecasts or real decisions.

In **World & calendar → Club access**, select the review climate before following the ownership transfer. A hearing opens at announcement. After three days, the ground trial starts. A group can submit its latest settled paid attendance shortfall when a member lacked the required identification within the past year. One report is accepted per organization per hearing. NPC leaders may file on the last day. Names of affected individuals stay out of public coverage. The authority considers paid group attendance, unmet demand, settled outlay, protest participation and reports from the jurisdiction. Unmet demand can include capacity pressure. Group expenditure is distinct from ticket revenue.

The first decision is dated 21 days after notice and enters force 14 days later. The eligibility test uses the fixture date. The independent association may retain, narrow, expand, suspend, repeal, replace or restore the requirement. Replacements and restorations carry successor IDs. Delayed reviews reflect the chosen climate, inertia and pressure. A suspended policy always returns for review within one year. Other rules have no programmed expiration year. A local boycott cannot revoke the association's decision. A vote made moot by repeal or suspension releases pledges without charging standing. National friendlies remain outside this case. International competition licensing follows its own hearing.

NPCs blocked by a binding policy can sponsor a willing delegation through the same payment path as the player. They reserve ordinary dues, hospitality and onward travel before paying. Conscientious objectors and the playable character do not get automatically registered. A fee never grants a free match plan. Earlier paid records remain dated. Voluntary paid group materials carry their original expense even when nobody attends. Existing paid editions retain their own permission and settlement rules.

## Persistence

Version 41 is selected for consultation data. Saves using later feature versions must validate the same docket when present. Reading an older transfer leaves dates and history alone. A first post-migration hearing opens on the next active day. The validator checks age and provenance of evidence, country, chronology, one filing per group, exact links to history, deterministic decisions, application dates and vote outcomes. A save cannot remove the docket while leaving a v41 claim or orphan history. Earlier chronology and decisions must remain reproducible, so changes to the calibration require preserving this version of the resolver.

## Reproduction

Run in a private workspace after building the normal client. Supply an unused study directory.

```sh
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
dotnet run --project tools/qa/Terrace.AccessStudy -- Local-TERRACE/access-sample
```

For native input use the existing Godot Mono QA environment with the local production library, a writable capture directory and an isolated profile. Set GODOT_BIN to the local executable. Run each size with a fresh capture directory. Replace the language flag with en for English, and add --keyboard for the focused keyboard path.

```sh
mkdir -p Local-TERRACE/access-ru
TERRACE_QA_DRAIN_MANAGED_SCENES=1 TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/access-ru" \
  "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy --quit-after 3200 \
  --script "$PWD/tools/qa/phase8_access_route.gd" -- --language=ru --window-size=1280x720 --qa-draw
```

The native route books a home banner, triggers the local trial, observes two unserved supporters, submits the paid evidence, saves and reloads, crosses adoption and implementation, saves and reloads again and opens the exact ruling in the archive. The default opening displayed suspension effective 5 August 2026. Godot 4.7.2 Mono passed pointer runs at 1280×720, 1920×1080 and 2560×1440 in Russian and English, plus keyboard activation in Russian at 1280×720. One earlier pointer run missed Save during a refresh. The script now waits for the receipt to settle before the save action. The detached build passed all 387 simulation and 416 persistence tests.

## Measured policy behavior

The controlled arm uses seeds 0–511 per climate over 100 years. The first consultation uses an illustrative paid shortfall of two, expenditure of 80, zero attendees and one report. Later hearings receive empty evidence. Each trajectory is repeated. The paired comparison removes the first submission while keeping the paid shortfall and random quantile. A preliminary modulo implementation changed the first ruling on 241, 344 and 387 of 512 paired cases. Keeping the same quantile when weights change reduced this sensitivity substantially.

| Climate | Paired first rulings changed | Unchanged scope through year 50 | Never suspended or repealed by year 100 | Ever repealed by year 100 | Restored after repeal by year 100 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Deliberate | 20 | 123 | 223 | 212 | 22 |
| Standard | 29 | 1 | 5 | 476 | 176 |
| Volatile | 30 | 0 | 0 | 512 | 435 |

All seven outcomes appeared in each controlled arm. Every volatile trajectory in this sample experienced a repeal within 100 years. That skew needs review against representative gameplay before treating the setting as balanced. The controlled files record cumulative deferrals scheduled by decisions through the cutoff, including deferrals for the next hearing.

The live arm uses the interactive simulator, seed 99, the same opening action and autonomous later decisions. It checks full compressed save and next-day replay digests at years 5, 10, 25, 50 and 100. All 15 checkpoints preserved the original payment, outcome and filed evidence. Each run resolved 1,200 fixtures. Before NPC sponsorship, the standard arm stalled at 21 paid plans at years 10 and 25. After the fix it reached 42 and 102. The full results below show cumulative totals at year 100.

| Climate | Implemented rulings | Reports | NPC credentials | Paid plans | History records |
| --- | ---: | ---: | ---: | ---: | ---: |
| Deliberate | 33 | 16 | 26 | 498 | 5,339 |
| Standard | 26 | 11 | 1 | 520 | 5,509 |
| Volatile | 45 | 15 | 48 | 559 | 5,964 |

## Open acceptance

Preserve P8-641 for a verified playable Russian competition and start-date mapping. The pilot offers a single authority and local trial per domestic case. Other institutions, regional competition exceptions, ordinary ticket revenue, subscription amendments and refunds, targeted notifications to each affected character, and the broader public-attitude model remain open. No automatic revival or dissolution occurs on policy change. Verify player-led recovery, dormant and dissolved cohorts separately across more seeds. One live seed and a controlled policy grid cannot establish long-term campaign engagement.
