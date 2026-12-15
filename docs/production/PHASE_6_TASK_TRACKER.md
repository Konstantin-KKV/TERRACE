# Phase 6 task tracker

Current integration on `mac/phase-6` is the exported client at `7adbc03`. See [the review](GALLERY_121_REVIEW.md) and [measurements](MAC_PHASE_6_MEASUREMENTS.md). The historical approvals for B01–04 and C01–02 describe the original scope. Follow-up visual reviews remain open under J02. Task IDs and original dependencies are retained. The Mac supplement has its own acceptance boundary.

Statuses: NOT STARTED, IN PROGRESS, IMPLEMENTED, UNDER REVIEW, REJECTED, VERIFIED, BLOCKED. Only independent evidence permits VERIFIED. The initial rejection remains in the audit after rework begins.

| ID | Task | Status | Requires | Owner |
|---|---|---|---|---|
| A01 | Freeze rejected baseline and audit sources | VERIFIED | - | C |
| A02 | Render controlling reference | VERIFIED | A01 | C |
| A03 | Protect production inputs | UNDER REVIEW | A01 | A |
| A04 | Define campaign order and authority | VERIFIED | A02 | C |
| B01 | Correct shell hierarchy | VERIFIED | A04 | A |
| B02 | Set typography and surface system | VERIFIED | B01 | A |
| B03 | Complete interaction components | VERIFIED | B02 | A |
| B04 | Enforce shared visual gate | VERIFIED | B03 | C |
| C01 | Make HQ spatial | VERIFIED | B04 | A |
| C02 | Prove persistent progression | VERIFIED | C01 | A |
| C03 | Unify persistent identities | UNDER REVIEW | B04 | A |
| C04 | Compose the meeting | UNDER REVIEW | C02 C03 | A |
| C05 | Prove political consequences | UNDER REVIEW | C04 | A |
| D01 | Audit and complete artwork persistence | UNDER REVIEW | B04 | A |
| D02 | Define physical constraints | UNDER REVIEW | D01 | A |
| D03 | Build workshop composition | UNDER REVIEW | D02 | A |
| D04 | Integrate graphical library | UNDER REVIEW | D03 A03 | A |
| D05 | Unify production funding | UNDER REVIEW | D04 C05 | A |
| D06 | Author venue geometry | UNDER REVIEW | B04 A03 | A |
| D07 | Render attendance and atmosphere | UNDER REVIEW | D06 | A |
| D08 | Project actual paid artwork | UNDER REVIEW | D05 D07 | A |
| E01 | Integrate matchday timeline | UNDER REVIEW | D08 | A |
| E02 | Freeze historical outcomes | UNDER REVIEW | E01 | A |
| E03 | Exercise full 25-step slice | UNDER REVIEW | E02 | C |
| F01 | Enforce observer projections | UNDER REVIEW | E03 | A |
| F02 | Compose iceberg graph | UNDER REVIEW | F01 | A |
| F03 | Verify geography | IN PROGRESS | F01 | A |
| F04 | Implement map exploration | UNDER REVIEW | F03 | A |
| G01 | Present the player career | UNDER REVIEW | F02 | A |
| G02 | Support roster and recruitment | UNDER REVIEW | G01 | A |
| G03 | Connect travel and passport | UNDER REVIEW | F04 G02 | A |
| G04 | Reconcile organization finances | UNDER REVIEW | G03 | A |
| H01 | Curate heritage | UNDER REVIEW | G04 A03 | A |
| H02 | Publish supporter media | UNDER REVIEW | H01 | A |
| H03 | Make season calendar actionable | UNDER REVIEW | G04 | A |
| H04 | Complete entry and settings | UNDER REVIEW | H03 | A |
| H05 | Mix licensed audio | IN PROGRESS | H04 A03 | A |
| I01 | Qualify persistence | UNDER REVIEW | H02 H05 | A |
| I02 | Profile actual workloads | UNDER REVIEW | I01 | A |
| I03 | Prove long campaigns | UNDER REVIEW | I02 | C |
| J01 | Run final regression | UNDER REVIEW | I03 | C |
| J02 | Independently accept visual set | IN PROGRESS | J01 | C |
| J03 | Close defects and rerun | IN PROGRESS | J02 | A |
| K01 | Build internal Windows release candidate | UNDER REVIEW | J03 A03 | A |
| K02 | Transfer and recover | UNDER REVIEW | K01 | C |
| K03 | Publish authorized development refs when available | UNDER REVIEW | K02 | C |

## Continuation from e5e958d · mac/phase-6

Production lead C assumes the inherited A assignments. The new priority order and review dependencies are in the master plan. D07 and D08 visual acceptance is reopened by the 36-frame review. Existing functional outcomes remain recorded. K03 network limitation is historical for this branch. Publishing the full development ref set remains outside this checkpoint.

| ID | Task | Status | Requires | Owner |
|---|---|---|---|---|
| P6M01 | Assemble and verify isolated internal macOS build | VERIFIED | A03 I01 J01 | C |

### Review split · 14 December 2026

* E03 passed in two languages, including financial receipts and process restart. D06–08 still need the independent visual gate. The eight-layer and no-show fixes have dedicated reproductions.
* F03 is active for additional verified geography. H05 remains active for listening and rights. J01 is the integration run, J02 is independent visual review, J03 tracks defects. These gates stay separate.
* K01 needs a Windows test host. K02 has a successful Git restore and Mac build check, with Windows-specific recovery outstanding. K03 has a confirmed remote hash for mac/phase-6 only. The older 403 concerned an earlier attempt. No other ref was published.
* P6M01 passed its Mac-only criteria. Its acceptance does not decide the Windows, licensing, editorial, or public distribution gates.

### 15 December 2026 · progress since 15df0eb

* The additive scope has been integrated. D03–08, E01–03, F01–04, G01–04 and H01–03 have new native evidence. Keep independent and hardware-specific criteria open as detailed in the [updated matrix](PHASE_6_ACCEPTANCE_MATRIX.md).
* J01 has passing simulation, persistence, release-boundary, native interaction, saved-campaign and rendered cases. J02 and J03 retain review of stadium motion, generated identities, repetitive historical plates and cold UI entry. P6M01 was rechecked with both art modes.
* K01 moved from BLOCKED to UNDER REVIEW after [Windows QA run 49414125173](https://github.com/Konstantin-KKV/TERRACE/actions/runs/49414125173). The hosted job ran the test-enabled exported executable and a windowed editor client. K02 now includes a fresh 197-file transfer check and a one-byte rejection case. The exact locally transferred executable still needs a normal Windows desktop launch. K03 covers only the requested development branch.
* A03, F03 and H05 await asset clearance, geographic source expansion and listening. A successful internal QA check confers no distribution approval.

### Phase 6 internal acceptance

Internal development checkpoint accepted for the Phase 7 transition. Code 0feef79 follows the audited baseline b1f7bc8. The 46 historical IDs and P6M01 keep their original, wider criteria. Prior UNDER REVIEW and IN PROGRESS rows retain external, independent or extended-scope work. The separate internal decision is recorded in the [matrix](PHASE_6_ACCEPTANCE_MATRIX.md). No commercial or publishing approval is inferred.

#### Post-transition follow-up

D05 now has traceable allocated print quantities and C05 has roster-sensitive classic pilot supplies in mac/phase-7. The [matrix](PHASE_6_ACCEPTANCE_MATRIX.md) separates verified order custody from the proposed generic warehouse. The protected Phase 6 checkpoint is unchanged.
