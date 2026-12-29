# Internal checkpoint at d7abcdf5

The Intel macOS package contains the gameplay through 46008248 and its Godot editor UID. An initial clean-tree packaging gate detected that UID. After committing it, the entire gate ran on the new revision. Reproduce using the [Mac export procedure](PHASE_9_MAC.md), [fixture instructions](PHASE_9_PRIVATE_START.md), [operator guide and empty forms](PHASE_9_REVIEW_RUN.md) and [rights checks](PHASE_9_RIGHTS.md). Use fresh private outputs at each step. No production saves or credentials are required.

| Local evidence below Local-TERRACE/p9 | SHA-256 |
|---|---|
| macos.r94Kzs/evidence/TERRACE-Internal-mac-d7abcdf5.zip | a2ba1a7b86e9d310c980f478a5bc1b554c9307c725c4519f4a769c14fa0a8e74 |
| human429/TERRACE-Review-mac-d7abcdf5.zip | e9d690cb75a6780b9c3a6b441a9de25c1083506322d705bd9ae8f0564f4fb41a |
| rights367/r429.csv | eff11ba7f302f035696bf7ac1cd8730ac0d4575a19e85c46cf4d7beb0de4c1c0 |

- The restored internal app contains 387 files with 271 pack entries. See verified.json beside its ZIP for six native launches, save and independent relaunch per profile in RU and EN with built-in resources plus RU with local development art. The audio driver was Dummy.
- The previous 468734f8 app also handed off a real 2 July 2026 save to this build. The digest before and after was 7b27aabda225c55dea8f660915ab880776436f49645fc59ca3db081a8129f040. See handover429/handover.json.
- The second ZIP is the isolated 146,168,070-byte review kit. The restored copy started successfully in all 26 automatic trials with zero warnings. Sixteen private and ten group launches cover p9-00 through p9-12 twice. All 13 pairs agreed on the save bytes across RU and EN. See human429/review.json. Four separate invalid requests were rejected in refused429. Keep the answer key away from participants.
- The independent source [restore record](../production/PHASE_9_RECOVERY_POINTS.md) for 46008248 has 501 simulation and 3,092 persistence passes with no skips. Use the [commit index](../production/PHASE_9_CHECKPOINTS.md) to identify later review-only changes.

Only the x86_64 Mac runtime has been checked here. Independent participants so far in this packet total zero. Actual Apple Silicon and Windows execution, headphone listening, rights clearance for the 4,590 inventory lines and human visual judgement remain open. No distribution or release approval. Never ship either private archive.
