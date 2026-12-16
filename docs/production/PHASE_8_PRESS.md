# Phase 8 · Personal press and supporter correspondence

## Player route and boundaries

In a personal career, open **Press** (RU **Пресса**). A ticket reservation is insufficient. Attend a match, select the passport stamp, pick a desk, file an observation and agree to sign it. Each desk checks the public result and the author's attendance. It pays the person exactly once. An independent supporter can earn this credit without controlling an organization. Existing group printing, print costs and circulation continue separately.

| Desk | Filing window from match | Personal time | Fee |
|---|---|---|---|
| Final Score · После свистка | Through day +2 | One hour drafting and one editing | 4 |
| In the End · С сектора | Through day +7 | One hour drafting and two editing | 7 |

These are pilot simulation values. The two desks have separate rolling allowances of two commissions per 28 days. On the final day the player must have time to finish. An expired draft stays private. A publication earns ordinary capped press recognition. A reply grants no automatic authority, attendance, membership, cash or friendship.

The first signed text is preserved. Within seven days the author may spend one more hour on a dated clarification. Sharing to the local board is explicit. On the following day another attendee may write once, depending on personal interest, connections and availability. A silent outcome is valid. Both the original and the clarification appear with a linked official result in **The terrace paper** under the group's records. A personal cashbook link highlights the exact fee. The personal timeline links back to the article and the passport supplies a separate witness record.

## Coverage against the master requirements

| IDs | Evidence and remaining scope |
|---|---|
| P8-311, P8-312, P8-314–316 | Two perspectives on actual public results. The local column compares the previous meeting from the reader's club perspective. National and regional coverage, institutional staffing and the full range of editorial formats remain open. |
| P8-319 | Paid individual reporting competes with attendance, duties, work and rest. Photographer, publisher and editorial recruitment paths remain open. |
| P8-322–324 | Dated byline, immutable original, amendment, follow preferences, distinct attributed opinion, private proof and verified scores. The digest shows four recent clips. Full outlet histories and a disputed-rumour system remain open. |
| P8-325, P8-327–328, P8-330–335 | Offline voluntary report sharing, independent witness or silence, contextual voice, corrections, career portfolio and a restricted personal trail. Broader profile types, muting, conversation threads, audience evolution and moderation remain open. |
| P8-337 | Bounded public page, explicit offset and capped witness work. Collection storage still scales with authored editions. Large-world archive compression and a wider social load test remain open. |

Evidence comes from `PressBook.cs`, `Reporting.cs`, `PressEdition.cs`, `JsonCampaignStore.Press.cs`, `MainScene.Reporting.cs` and the existing career and newspaper views. Reporting remains optional. A save containing it requires at least format 42. A file with newer independent systems may omit it. Private receipts use deterministic IDs without consuming calendar draws. Validation checks dates, event references, result, direct witness, private visibility, byline snapshots, comment parent, commission windows and transfers. Source data is local, with the existing stadium art and missing-kit fallback. No new external service or asset license is involved.

## Reproduction and evidence

Run from the repository root with a built .NET Godot client. Point `GODOT_BIN` to the Godot .NET executable and set `TERRACE_DEV_LIBRARY` to the local development library when available.

```sh
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~Press_career --logger 'console;verbosity=detailed'

export TERRACE_QA_DRAIN_MANAGED_SCENES=1
for size in 1280x720 1920x1080 2560x1440
do
  for lang in en ru
  do
    export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/matrix/$lang-$size"
    mkdir -p "$TERRACE_CAPTURE_DIR"
    "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility \
      --resolution "$size" --audio-driver Dummy --script "$PWD/tools/qa/phase8_press_route.gd" \
      --quit-after 2300 -- "--language=$lang" --qa-draw
  done
done
```

Look for `GODOT PHASE8 PRESS PASS` on each run. Additional EN 1280×720 checks used `--keyboard` and `--without-local-kit` separately after `--qa-draw`. These use isolated profiles. Button activation and text input are exercised inside the engine. Candidate selection is scripted. Seven images per run cover opening, pitch, draft, portfolio, personal receipt, shared edition and the linked source. Captures are local evidence outside Git.

The 8 native runs passed on Intel macOS 14.3.1, Godot 4.7.2 .NET, OpenGL compatibility, Radeon Pro 5300. All 56 image dimensions matched the requested sizes. The pilot run recorded Aida Karimova, witness Mikhail Orlov, a single fee of 7 and public result `69621b97-a954-f609-cdbd-0de7ff254dad`. The route checks private and corrected reloads, a persisted unsubscribe and both texts on the group newspaper. Manual review caught narrow vertical lettering in the first title and posted line. Both were fixed before this matrix.

## Five pilot years

The test `Press_career_retains_signed_reports_and_bounded_pages_through_five_years` runs the live pilot, books eligible tickets, reserves rest when tired, files real dispatches after matches and compares all pages after save and reload. A full-time worker with weekly recovery checks filed 26 reports in five years across a schedule of 72 world fixtures. A preliminary part-time run stopped affording tickets after nine bylines. An earlier full-time route with three-week gaps between rest checks managed six bylines. This is a strategy sensitivity seen on one pilot seed. Broader balance and demand remain open.

An isolated Debug test run on the above host produced 680 historical events and 858,888 bytes of whole-world JSON. The simulated career loop took 469.6 ms. One save took 560.3 ms and one load took 230.1 ms, including initial serializer work. After an initial read, 100 four-clip queries took 6.09 ms total and allocated 1,726,400 bytes on the calling thread. This is a managed timing sample. It cannot establish native frame rates or performance on another device.

`PersonalCareerPersistenceTests.Press.cs` covers independent and group attendance, no-shows, false or private evidence, day and identity mismatches, bad fees, overdue copy, limited time, rolling funding, resumption before and after the letter, subscriptions, repeat submissions and the five-year portfolio.

The complete managed solution passed 387 simulation and 415 persistence tests in the isolated implementation tree, with zero skipped. The baseline had 387 and 408.
