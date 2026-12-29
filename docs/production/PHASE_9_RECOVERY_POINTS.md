# Phase 9 · Verified local restore points

Local private source bundles under Local-TERRACE/p9/checkpoint/<short>/TERRACE-<short>.bundle contain mac/phase-9 history. For the Phase 8 base use Local-TERRACE/p8/checkpoint/c223eb4e and mac/phase-8. Each listed archive passed Git bundle verification and a clean clone with matching HEAD and full Git object check. The hashes identify the local files, not a hosted attachment. The repository excludes local assets, private evidence and real game profiles.

| Short ID | SHA-256 | Simulation + persistence tests on restored source | Whole test step in seconds |
|---|---|---|---:|
| c223eb4e | ab646ddd9842c72715dd55601727309ac75cb06d8bc83c92d07f53d0485632a8 | 433 + 2783 | 765.85 |
| e5cdf558 | caa0b19436c676559f08aaaaf37a78ed30fe6131e8fbd1a408297d0d19a1475b | 433 + 2799 | 773.21 |
| a900f77f | 993ac751cbb052c73b8d6c951cdeef491e651756a699a46f7c23c6cb21a37ffa | 433 + 2805 | 754.51 |
| 3899f94a | c8964ef2a6bd6614d5154c8edc9d376cd4bd1349667be4dd7b4ae141d6696aa0 | 433 + 2809 | 769.44 |
| 47a6f295 | 655cece4b47064a6d0e8385b338e0ff25a7ec9b9b273628c0b7a4e53ab610276 | 434 + 2809 | 760.17 |
| 1994d4fb | af3713f51ecf5cecd66bde509558d51a5e807c2397168fdbb39983055a151e1c | Clean build and native stand profiles only | — |
| 7547eada | 37980f143f5982438f710f3d0d1e4eaed2b817f8e91bfdebb6d6426293ada261 | Restore, full object check and exact HEAD only | — |
| d35621a8 | 618f65bf3c85ac903f71ef074b79df13ccfb2cb75e514ebeee0e712790bc1a87 | 436 + 2830 | 752.00 |
| d3657e2f | a6dc3c6c3b0aa607d18d92c0afde5154a08f967621132609ffc8a7d8620f05cf | 436 + 2834 | 781.13 |
| 7a154334 | ac5a8568c145bd12c76449c02fc2f11cc661e0900c545ae49ae5f362201600ba | 436 + 2851 | 764.14 |
| 96f91479 | 6e5caa480df61e8e97b3f22882f9243e1d368f32751badb399139033b1c92086 | 436 + 2854 | 884.32 |
| 2eac1dda | adb3103c178f5ce2c51ee16b27e51a224de0d0977b978c5db5b93f5a9c498b99 | 436 + 2861 | 910.00 |
| 7f2595dc | 1de21998b4bc9f225072441d4a123fecfdfa192c880875a15486b83f6c1f7cb8 | 436 + 2867 | 790.16 |
| a2dd48f1 | b482f1b63c86e8831c55f404b19a0ac277f19372f34fbe50cde621699eb04d7d | 436 + 2869 | 823.90 |
| 48f3d51d | 541c69616e09f52115e12c8cda89a9ae819f5b255fcfed2428fa22b9c4dd2d58 | 436 + 2869 | 772.60 |
| e5ec2f12 | bb973fe7e32250a1933d9067681b6a44de5206ec0cf61be9ad0ae8156e839fc5 | 436 + 2889 | 779.06 |
| bf1664d5 | afa57a4535c61111053f15228508cb0fb293fb224af358f3a099f4135909d4b1 | 436 + 2902 | 762.75 |
| ba3710c1 | 329b75ab7437ab5e3ee83f813a845285c83fc1abdbcf0f61788160cf4ce6eb52 | 436 + 2910 | 764.80 |
| 59de65f5 | 77ec5ae32ad9b94d7f62b23544a58f42b7ebe7dc754de89cb46fc48b03ca2357 | 436 + 2921 | 776.58 |
| e5551e53 | 6328677ac7450d8b0fcd8a02f1bc8a1a771329bbb984f125c35d07a188aecbdd | 436 + 2946 | 766.05 |
| 86c50949 | c5c9a23272bb1de807e8408fe9e98d0604fadc556f3b79560dcf3f6fa4a66a3e | 436 + 2956 | 774.78 |
| 10d5b788 | 2f04dcc4ad3b8e7f8570df8c8ce2d272910b7de41f4f3e2f5b6a8d1e5edd0d63 | 436 + 2956 | 789.10 |
| 42d0d774 | c301033b2a3e08a81c57fd097e2253b0033a6a98971433be851b2780ec62aba5 | 447 + 2961 | 783.22 |
| a83bd79b | 6ee92cf64ceca32f23112d74bb0561eda82da295ed1be1102d97784cee537d89 | 447 + 2967 | 778.82 |
| 89b90b19 | cc1c3a376dcc23ad8b8d411d550bac9ab4a0015db5cb57b3a3645919792a41e0 | 449 + 2971 | 788.60 |
| de054a65 | 7111778d415bc53e3c333c4d1ec6e095305083e99739732da7de6475a94ba341 | 449 + 2974 | 897.30 |
| c19bd018 | ed7e9181262a0171b753ca6c1fc204504b2629b46151b6bb6c15d41cff506f79 | 453 + 2974 | 847.74 |
| 283f6c4a | f70107c23a4d3bb37ba8aae69a1028290e95cfd12129e1b280cb119c6ee0745c | 453 + 2979 | 880.83 |
| 291ae954 | d99a958ff090346bfe6d88618d875fe84644f5877766bb5ca0f4c74d4bc15e92 | 453 + 2983 | 863.90 |
| 854de4ec | f01f97c8ad0ce6e1af61f5dca01b604b3afdbc06dadf3d07f16042fc27c95bea | 453 + 2987 | 828.04 |
| e2c49089 | 84dbb81cab2031e23bfb21d63ad463478471b946082ca841fceaa732e5cd8fbb | 453 + 2996 | 813.66 |
| e6cad52d | fe7963ac34274950d8688042aa1c15b07c6d6c8fd7ce00b177607c635c74f039 | 453 + 3012 | 835.21 |
| 1f2d8fd3 | 128c48cbed42957fa2a4adb5f21c828d309ef87668b89c3a4961f6b7c0048991 | 476 + 3018 | 808.19 |
| d6c17357 | 99ed90ba8f023478aa6dc2b416a143799a8b5a51026cee64d97a84b962b1fbc3 | 494 + 3028 | 878.13 |
| 0274a62b | 20c51e41e701f3b1ca036bb000eb816aba6094764db57fc3c087d21a6eafea61 | 501 + 3028 | 857.38 |
| 89b4daf8 | 876862fb5a520cd14619e64098aa0d0ef27c59489e041a61b4d73fd63643915b | 501 + 3039 | 840.56 |
| 5f9c06a5 | 1ad9f9a9d4001cf5c5b6c5de9e426ce1763d547d113e61943b9fdb8599129db5 | 501 + 3058 | 837.80 |
| 46008248 | 51058dab315c41c787234f351e23de42924d5388d3ddcb7cd6e1adb940206aa0 | 501 + 3092 | 827.82 |

The thirty-five complete runs had zero failures and zero skipped tests. Do not extrapolate their counts to later revisions. For local recovery use the installed .NET SDK, Godot .NET and approved internal library described in [control](../qa/PHASE_9_CONTROL.md). Never use a user's slot as an input to QA.

```sh
set -eu
h=7a154334
d="$PWD/Local-TERRACE/p9/checkpoint/$h"
bundle="$d/TERRACE-$h.bundle"
(cd "$d" && shasum -a 256 -c sha256.txt)
git bundle verify "$bundle"
target=$(mktemp -d "$d/verify.XXXXXX")
git clone -b mac/phase-9 "$bundle" "$target/tree"
cd "$target/tree"
git fsck --full
test "$(git rev-parse --short=8 HEAD)" = "$h"
dotnet restore --ignore-failed-sources Terrace.sln
dotnet build Terrace.sln --no-restore
dotnet test Terrace.sln --no-restore --no-build
```

Generate the [source index](PHASE_9_CHECKPOINTS.md) and its CSV after committing source with python3 -B tools/qa/phase9_checkpoints.py --write. Run without --write to verify the indexed range and report later commits. The range excludes later edits, including updates to the index itself.
