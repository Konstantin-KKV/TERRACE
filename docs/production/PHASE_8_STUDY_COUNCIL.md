# Phase 8 · Council decisions and group finances practice

## Scope

Two P8-291 lessons use the shared practice menu, bilingual hints, separate progress files and the normal Classic seed 99 simulator. They also exercise P8-299, P8-300 and part of P8-308. These lessons depend on the shared study framework. They add no buttons to the game workspaces, pre-written outcomes, simulation rules, or gameplay save fields. They do not establish coverage for the other lessons or independent player usability.

## What to try

**Council decisions.** Elena Sokolova already belongs to Railway Terrace Group. Open Group duties and table the question about club financing of materials. Exit practice and resume. Allow seven days of discussion. Vote for funding to split the two seats. After another week vote against it to agree on self-funding. Switch to Organization mode, open Council → Minutes, follow the decision into the archive, then inspect Ledger & archive → Receipts. The vote itself never credits the group.

The lesson checks the personal proposal against the actual group and question, the elapsed discussion time and the filed ballot. It follows the real rules for an immediate majority, another round or a lapse. A settlement needs the recorded policy and its adopted principle. A lapse closes the question without adopting a new position. The archive must show the exact linked record and the receipt book must display the group's actual cash.

**Group finances.** Open Ledger & archive as North Stand Collective. Exclude the away quote from the estimate. The forecast rises from 850 to 940 and spendable cash stays at 1,000. Rent the room in HQ. Exit practice and resume. Search Receipts for 120, open the filed lease and inspect the linked rent receipt for 15. The deposit and rent are two posted debits with the same lease record. The lesson verifies the linked transactions, the selected receipt, the route through the archive and the final rent receipt. The group has 865 left. Neither receipt lookup nor reload charges it again.

## Verification

The native harness creates a new user directory, makes a regular campaign save through the menu and checks its SHA-256 after every practice exit. It reloads each lesson after a consequential action, follows actual GUI controls, checks the active practice bank and reads the saved results. Finally it returns to the original campaign and checks that no study bar is present. It never writes artificial campaign data.

Build the integrated .NET client, run the usual Godot import and set the local art library. Use a fresh capture folder per run.

```sh
mkdir -p "$OUT"
TERRACE_CAPTURE_DIR="$OUT" TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" \
  --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility \
  --resolution 1280x720 --audio-driver Dummy --script "$PWD/tools/qa/phase8_study_council_route.gd" \
  --quit-after 3800 -- --language=en --qa-draw --abandon
dotnet test Terrace.sln --no-restore -m:1 --filter 'FullyQualifiedName~PersonalDutyPersistenceTests|FullyQualifiedName~PersonalCareerPersistenceTests|FullyQualifiedName~CashbookPaymentTests|FullyQualifiedName~HeadquartersPersistenceTests'
```

Look for both `COUNCIL PASSED` and `GODOT PHASE8 STUDY PASS`. The latter follows the return to the ordinary slot. Use `--keyboard` to replace pointer button presses with focus and Space. Option pickers always use Space, arrows and Enter. The default route tests two ballots. Use `--straight` to reject the proposal immediately or `--lapse` to split three ballots. `--abandon` also starts a fresh finance replay, leaves through the normal unsaved-exit confirmation and compares the saved lessons. The capture set follows the motion, ballot, minutes, decision, estimate, lease and rent receipt.

The integrated test build produced no warnings or errors. The focused run passed 3 simulation tests and 127 persistence tests. Godot 4.7.2 .NET on Intel macOS passed keyboard runs in Russian at 1280×720 and in English at 2560×1440 (one ballot), plus a pointer run in English at 1920×1080 (lapse). Inspection of the lapsed record led to a wording correction to explain that the previous rule stays in force.

After the hint correction, a Russian 1920×1080 keyboard run confirmed the lapsed outcome. An English 1280×720 pointer run completed both lessons and abandoned a fresh replay without replacing either saved lesson. The original slot hash matched on return. The Russian lapse archive heading still fell back to English during this pass.

The archive now uses “Motion lapsed” or “Вопрос снят” for the same receipt. The native harness checks the displayed paper title when the third split ballot closes the motion. Final English 1280×720 pointer and Russian 2560×1440 keyboard runs passed this check, completed both modules and continued the original slot without a study bar.
