# Phase 8 · Native checks for section activity, chapters, symbols and handover

Use a built, imported Godot .NET client with the local development art library. Set `GODOT_BIN` to the Godot executable. Run from the repository root. The command creates a new, empty directory for synthetic handover saves.

```sh
python3 -B tools/qa/test_phase8_native.py
mkdir -p Local-TERRACE/p8
handover=$(mktemp -d "$PWD/Local-TERRACE/p8/handovers.XXXXXX")
TERRACE_QA_HANDOVER_OUT="$handover" dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~StandHandover
python3 -B tools/qa/phase8_native.py --handover-dir "$handover" --only \
  sectionfriend sectionprints chapter chaptergift chapterskip symboloptions \
  apprentice apprenticepass apprenticefree apprenticeadmit
```

The first six cases also run without the handover directory. The gate uses separate random Godot saves for each run. Each handover reads a fresh copy and verifies the input digest on exit. The local portrait catalog is needed for the admission framing check. The runner writes its output directory on the first line when `--only` is used. Inspect `results.csv`, the Godot logs and the images under that directory.

| Case | Prepared input | Required branch |
| --- | --- | --- |
| sectionfriend | New campaign | Journal, source payment, two visits and a joint shift |
| sectionprints | New campaign | Paid group print, outcome and linked cashbook receipt |
| chapter | New campaign | Private memory waiting for a later season |
| chaptergift | New campaign | Transfer, exhibition and return to the original object |
| chapterskip | New campaign | Miss the visit, leave the album and decline another proposal |
| symboloptions | New campaign | Neutral and original images, cancellation, unchanged campaign and two private covers |
| apprentice | home-lesson.json | Teach and request a later contact |
| apprenticepass | gathering-lesson.json | Keep the notes private |
| apprenticefree | gathering-review.json | Stay independent |
| apprenticeadmit | home-review.json | Check the selected portrait and controls with `--retake`, then obtain the mentor's endorsement and admit the applicant with `--admit` |

The runner checks the exact completion lines in order, the language, full-size PNG files for every stage and a clean engine exit. The native assertions verify the gameplay paths. This test does not rate visual quality, sound or long-term engagement.

Local verification used base `66b18c4` with the symbol option changes from `53695de`. The client built without warnings. The first headless asset import exited with code 139, then import with `--single-threaded-scene` succeeded. The 15 gate unit tests and 11 handover fixture tests passed. Godot 4.7.2 .NET with desktop GL and Dummy audio passed all 20 new runs, ten each in Russian at 1280 × 720 and English at 1920 × 1080. The output under `Local-TERRACE/p8/native/run-bpi4c0xs` contains 80 PNGs. Rechecking the logs against their recorded digests and applying the verdicts again passed. The results CSV SHA-256 is `7dff9d692e4eafd61a771185ddc20ee28fcd1709772b6501363caed1a2ae1bca`.

## Integrated follow-up

Include signedvote, signednote, shirts and civic at the end of the --only arguments above. The two artwork runs require separate charter and programme markers. The former follows the actual vote. The latter follows the payment confirmation. The shirt path requires both an inconclusive register and a restored paid item. The civic path requires the two admissions and the consultation link.

The integrated series began at 585a3ef with the gate edits. It exposed a null SectionPrints key in the Russian starter before the first payment. That run failed and is retained in the log. Corrected serialization during the series in c1a809c. The original matrix contained 27 successful rows and 137 full frames. A new Russian sectionprints run passed with five frames. Independent rechecks of the 28 final outcomes validated each byte digest, native marker sequence and capture requirements. This composite series is not a clean single-revision replay. The 15 Python observer tests and 11 fixture tests passed. See the production ledger for subsequent evidence.
