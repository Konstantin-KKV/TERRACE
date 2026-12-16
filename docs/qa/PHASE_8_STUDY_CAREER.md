# Personal practice in the pilot

Evidence for P8-291, 16 December 2026. These exercises use the shared practice menu and isolated bookmarks. Both start through the existing personal career command on a seed 99 classic world. Neither module grants money, attendance, membership or a recommendation.

## Career

Aida finds her home fixture, checks the personal cashbook and work register, studies logistics and books a ticket. The checks require the education activity with its real hours and debit, then the ticket transaction against the same person. On the tested opening day the course used three hours and 12 units and the ticket cost 22. She had 66 units left from 100.

After saving and returning, advancing to the fixture settled the reservation. My story had to show its actual outcome in Matches. Finding the matching passport stamp completed the attended route. A different page at the opening step could not advance it. The code accepts an absent supporter’s settled outcome without expecting a stamp. That alternative was not exercised in this run.

## Joining

Nikita opens North Stand Collective, meets Aida, applies and saves before requesting a recommendation. After resuming, he asks, waits for a decision, spends time on a workshop shift and finds that same commitment in My story under Groups. An independent run let the application lapse without seeking support. The group declined it on 8 July. Reopening its register completed this branch without access to the workshop shift. The register stores unsuccessful applicants under the same terminal status as former members. The personal view checks the matching bid, decision and dated resignation before describing that status. The three outcomes tested in both languages were a group refusal, voluntary withdrawal while still a candidate, and resignation after full admission. Only the last one displays former membership. The application control warns before a withdrawal that the supporter cannot reapply. This presentation change leaves eligibility and saved records untouched.

## Reproduction

Build the client with the shared practice framework and import the project in Godot .NET. Run from the repository root with a fresh capture directory per case.

```sh
"$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
  --rendering-method gl_compatibility --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_study_career_route.gd" -- --language=ru --qa-draw
```

Append `--join` for membership, `--join --lapse` for the missed deadline, `--join --withdraw` to revoke the pending application and `--keyboard` for focused Space activation. Set `TERRACE_CAPTURE_DIR` to an existing folder for screenshots. Each run uses a random user directory, verifies a real mid-lesson save and menu resume, checks the completed bookmark and requires the ordinary campaign slot to remain absent.

Native Godot 4.7.2 passed career with RU 1280×720 pointer and EN 1920×1080 keyboard, joining with EN 1920×1080 pointer and RU 1280×720 keyboard, and lapse and withdrawal in both languages at those sizes. Input tests use the Godot viewport. Keyboard tests focus each target directly. They do not measure tab order. The solution test run passed 406 simulation and 557 persistence cases. These checks cover two modules, not every tutorial or every possible career path.
