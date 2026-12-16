# Optional goals from match and museum records

P8-788 and P8-789, first connected routes. Base `af50f826b536cc3c236cd1ea6bbcc6170bd28e56`.

## Where to play

* In a personal career, open **My story → My match album**. The first suggestion uses a real upcoming club fixture with an identified ground. Carers favour home games. Choosing a new ground or a return in the direction picker filters by that supporter's stamped visits. Archive interest accepts either. Choosing an unrelated direction suppresses further album suggestions. A project already started remains yours to finish or leave.
* Skip a proposed fixture, leave a project unfinished or pause it. Time and normal match rules continue during a pause. A missed visit stays missed. Only a genuine stamp can lead to writing a private match memory, at the ordinary cost of one free hour. Returning to the same ground in a later July–June season and writing again can bind both original entries. A further visit may become possible only after the next calendar is drawn.
* Instead of waiting for another season the holder can inspect a gift to an eligible museum. The existing donation review still requires ownership, local membership, eligibility, time and confirmation. A sale, a pending auction, a booking alone or attendance by someone else cannot provide the donor's receipt. The passport and any private captions stay with the person.
* In organization mode open **Museum → Object in focus**. An actual accession can supply a suggestion even without a career. A souvenir earned by an autonomous group also works. The association can decline, aim for a museum display through its existing exhibition controls, or inspect the object for placement in a fitted headquarters. The room lease, preparation, custody and exclusive display rules remain in force. A show that predates the goal does not count. A subsequent closed show or a returned case item keeps its historical evidence. Filing is always explicit.
* Selecting a personal entry shows the original fixture and passport evidence. The association sees its acquisition and display records. Private captions and personal donation receipts are excluded from the group project. Filing never awards money, skill, attendance, authority or a campaign victory.

## Save contract

`LifeChapter` reads the existing history in insertion order. Each start or refusal names the owner, fixture or object and dated source. A subsequent decision cites both the start and the last decision. A filed record also names the dated stamps and notes, or the appropriate donation or exhibition evidence. Decision IDs are deterministic hashes of their own content. They do not consume the campaign identifier sequence. The loader checks transitions, audience, ordering, source and completion evidence against the underlying registers.

Format 77 is selected only when a decision exists. Merely viewing a suggestion preserves the older save format. Preserve this guard when combining newer features. Earlier readers must refuse these saves. This is linkage validation, not a cryptographic guarantee against coordinated rewrites of a save.

## Verification

Run `dotnet build Terrace.sln -m:1` and `dotnet test Terrace.sln --no-build`. The six focused cases in `PersonalCareerPersistenceTests.Chapters.cs` can also be selected with `--filter FullyQualifiedName~Chapter_`.

* Aida's July 2026 start, real booking and attendance, pause, compressed reload, a second signed visit in the following season, then play through 31 December 2037. Both private memories and the original filed record survived a second compressed load. Future proposals remained available.
* A missed fixture, unfinished project, changed personal interest and stale proposals. A separate refusal on a new-ground suggestion followed by a return to a visited ground. No free time or payments for making the decision.
* The same member's donation followed independently by a show or a paid and fitted office display. Both variants check visibility, past and later exhibits, closure or return, reload and rejection of altered audience, old format and substituted links, including an incorrectly sourced receipt with a recomputed decision ID.
* An ordinary association-only campaign through 25 September 2026. A second group acquired a souvenir independently. The selected owner paused work, exhibited and closed the show, then resumed and filed it. A different group could not act on its behalf.

Use an imported Godot .NET client with the project's local art library. Each route creates a fresh isolated slot. Set `TERRACE_CAPTURE_DIR` to an empty local output folder and `TERRACE_QA_DRAIN_MANAGED_SCENES=1`. Example from the repository root.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy --quit-after 3900 \
  --script "$PWD/tools/qa/phase8_chapter_route.gd" -- \
  --language=ru --window-size=1280x720 --qa-draw --museum
```

Check for `GODOT CHAPTER PASS` and absence of script or engine errors. Use `--miss` instead of `--museum` for leaving an unvisited page and declining another proposal. Omit both flags to write, pause, save, reload and resume the private route. Set both resolution arguments together. Use `--keyboard` to activate buttons by keyboard. Candidate selection and note entry are driven by Godot controls.

## Results on this worktree

The final build reported zero warnings and zero errors. All 412 simulation and 731 persistence cases passed, including all six focused cases. Godot 4.7.2 .NET on the local Mac passed Russian pointer donation, private receipt, exhibition and archive return at 1280×720. English keyboard activation passed the private route at 1920×1080. The English pointer route at 1280×720 passed the missed visit, abandonment and refusal checks. Each reloaded an actual save. The three runs produced 12 local screenshots in the ignored capture folders `Local-TERRACE/ruFinal`, `Local-TERRACE/enFinal` and `Local-TERRACE/enFinalMiss`.

## Scope

These paths cover the ordinary pilot and eligible groups. The scenario catalogue, historic-ground closures, multi-generation succession, other aspirations and all regional starts have separate acceptance work. The ten-year continuation establishes persistence and future opportunity in one pilot career. It does not measure engagement across a population of players. No online services are involved.
