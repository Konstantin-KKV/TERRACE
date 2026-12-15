# TERRACE · Phase 7.1 internal checkpoint · 15 December 2026

**Internal playable build verified on Intel macOS.** The simulation and recovery checks below passed. The dense frame-time target, subjective engagement and external release gates remain open. No database expansion or release operation was performed.

## Source and recovery

The comparison starts at `539c856` on `mac/phase-7`. The app and integrated window routes use `ff8f8455b20de0fd916fef35028893d4c7f35a7d`. Godot generated the service script UID captured by `a663e92`. Subsequent changes cover documentation, reports and offline verification. The local delivery directory is `Local-TERRACE/p71`. Its REVISION.txt identifies the exact final commit and CHANGES.txt lists the delta from the comparison base. SHA256SUMS covers the delivery, including the Git bundle. Exported binaries, reference art, video and campaign files remain outside Git.

Launch `Local-TERRACE/production6/mac.JJulDp/Play Internal.command` on this Mac to use the available private library. The portable internal ZIP contains the launcher, app and source identifier. It uses embedded artwork when the separate library is absent. The native run used the Intel process. The universal payload contains x86_64 and arm64. Only the former ran here.

## What changed for a player

* The same two people can respond to a past match in a new setting. A real second assignment can change a skill, and a missed task has its own record. [Event audit](PHASE_71_EVENTS.md) counts both NPC and player groups. In 20 whole campaigns the repeated-answer measure fell from 965 of 2,641 routine events to 127 of 1,820. There were 206 returns, with 64 completed lessons, 123 relationship outcomes and 19 missed assignments.
* [The organization can close or recover](PHASE_71_LIFECYCLE.md). A warning can be answered through shared work. Persistent arrears without activity can lead to a departure and failed handover. The same group can reopen with its former register and account.
* [The financial audit](PHASE_71_BALANCE.md) covers receipts, commitments, home scale, register renewal, reserves, household money and restricted balances. The conservative strategy finances 50 home matches while reducing final idle cash from 9,000 to 360. Expansion still leads at 8,740 with 57 roster places. The expanded group remains unusually stable. Two seeds alone cannot settle strategy balance.
* The first pass of the new system left 15 selected groups without an event in the last five years. [Years on the terrace](PHASE_71_SERVICE.md) now uses annual evidence to offer a printed record, passing on skills or declining. Seven of 20 still have no late triggered event, including two dissolved groups. [Matched forks](PHASE_71_FORKS.csv) show measurable consequences for lessons, treasury and trips. They do not establish that people will enjoy fifty seasons.
* [Club files and albums](PHASE_71_ART.md) cover stable ID-based portraits and visual selection. [The stadium report](PHASE_71_STADIUM.md) covers physical attachment, movement, crowd placement and 48 occupancy measurements. The three final VSync processes missed the frame budget on 159 of 1,701 dense frames. The 1080p target remains open.

## Verification ledger

| Evidence | Scope |
|---|---|
| Managed | Solution build, no warnings or errors. 380 simulation and 355 persistence tests passed. No skips. |
| Live regression | The stages of `tools/qa/verify_live_campaign.sh` ran in components. Second sweep 129/129 direct runs, nine additional prepared-slot scenarios. Extra script repeated five of the direct runs. Asset checks and multi-season strategies passed. One earlier occupied-profile failure was isolated, fixed and retested. |
| Multi-seed campaign | Ten policies, seeds 99 and 2026, 1/5/10/25/50 years. [Matched rows](PHASE_71_BALANCE.csv) cover 100 original and 100 final slots. The 100 final files matched an independent deterministic rerun byte for byte. All 100 validated and advanced one day. All 90 earlier Phase 7 files had unchanged checksums and retained the recorded following-day results. |
| Additional controls | Eight alternative 50-year careers supplied 40 further checkpoints. Two scale scenarios passed. The ten-season regional control reproduced the full save and recorded 453 paid plans, 25 exchanges and 91 community bookings with autonomous planning, each zero in the disabled control. |
| Native | Russian and English return, revival, milestone and register routes, plus the material study. A separate bilingual album walk covered 139 tickets before and after reload. The video combines five independent Russian journeys. The 1,008-person view is a test projection. Fixed-clock capture uses dummy audio and cannot measure real-time rendering. |
| Internal export | Verified signature, save and reload in two separate process pairs, fallback and external art. Extracted the internal archive and rechecked the signature and source revision. |
| External | Four Windows manifest fixtures passed on this Mac. Native Windows and native arm64, independent listening, commercial asset clearance and broader geography are outstanding. [Desktop runbook](PHASE_71_PLATFORMS.md) records the remaining steps. |

## Local evidence index

The five files prefixed `TERRACE-P71-` contain the 1,823-frame, 24 FPS gameplay MP4, 55 distinct gallery PNGs, campaign saves, test logs and internal Mac build. The gallery combines integrated shots with labelled art and renderer studies and four exported app frames. The saves ZIP contains 240 campaign checkpoints, end reloads and two ready-to-use scenarios. Its `.json` files retain native compression. Each evidence ZIP includes its own file checksums. The separate Git bundle contains the reachable history for the working branch. It does not contain ignored local assets.

Run the comparison using [the campaign driver](../../tools/qa/phase71_campaigns.py) with the harness DLL and an empty output folder. The historical control used the original engine with the same initial harness commands added for measurement. The current report reads the baseline and final trees directly, so a replay of every season is unnecessary to audit the numbers. The audit tools under `tools/qa/phase71_*` use Python 3.11 and Godot 4.7.2 .NET. Read the [matrix](PHASE_7_ACCEPTANCE_MATRIX.md) before considering expansion.
