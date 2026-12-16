# Phase 7.2 · Council, travel and succession

## Scope and correction

This check covers the growing group and succession journeys in §39, with native interaction checks from §33. The ten-year save opens on 19 August 2036 with 17 member files, 51 characters and 766 history entries. The mature save opens on 12 April 2063 with 32 files, 155 characters and 2,545 entries. Both have 15 current members. These are selected moments in two established campaigns. They do not measure the experience of playing every preceding season.

The review caught an incorrect council total. The mature group included 17 former members in a summary of 32. The correction in `05d4328` retains those profiles in the register and reports 15 current members. The original count failed the added check on the earlier binary. The fresh runs compare the localized summary with the saved status of every member in both campaigns.

## Outcomes after saving and loading

| Route | Observed outcome |
|---|---|
| Assign | The committee could confirm 12 of 13. After Nikita Lebedev received the list, 13 travelled. The organization retained 565 after a booking already paid at 500. One confirmation appeared in the archive. |
| Leave with council | On the same trip 12 travelled. The same 500 charge and 565 balance remained. The archive explained one unconfirmed place. |
| Recall and replace | Tab reached the return action. After the council took back the list, the projection fell to 12. Choosing Irina Belova with Space, Down and Enter restored 13. The original payment and booking survived both assignments unchanged. |
| Elect | The vacancy had a pending vote. Choosing a successor installed Nikita Lebedev. After reload, one additional succession minute remained and the archive named him. |

The keyboard route checks the two people's profiles with Home and Down. The four private records retain the original appointee, the person handing back the list, the replacement and the person who actually delivered it. The delivery links to the replacement order and the actual trip. A failed search clears the previous document. Searching separately reopens the exact saved withdrawal and confirmation IDs. Enter moves from the search to the result to the document, then Escape twice returns to search.

## Layout review

The action row and seat projection remained legible at the tested sizes. The extended participant list wrapped above the vote buttons. At 720p the compact council list shows about three members at a time. The original English archive contains a legacy singular typo in “1 paid places went unused.” New records use “Missing confirmations · 1.” The archive shortens result previews and shows the full text in the selected document. A scroll aligned to the seat count can move the register heading partly above the viewport. The replacement captures use the tab strip as the scroll anchor to show the whole heading. The keyboard outline can continue below the list into the footer when the screen is scrolled back to the tabs. The visible controls remain usable. The left label names the current coordinator while the right menu proposes a replacement. They are easy to confuse when only one other candidate is available.

A separate English 1080p repeat used `Local-TERRACE/p72/verified/growth.json` with digest prefix `661f558f66f0`. It reproduced 12 passengers, the same cost and balance, and one unconfirmed place. The archive's 11 matching notices used the corrected wording. Its two PNGs are in `verified-office-en-1920x1080-delivery/`. Four separate matchday descriptions in this save still used “1 paid places went unconfirmed.” That wording belongs to the source records inspected here.

## Native timings

Each sample covers two sets of five search, result and document round trips. Each set contains twenty key presses with separate press and release frames. Nearest-rank intervals use the 80 Godot process frames in those loops. Save and load, screenshots, startup and date advancement are outside that measurement. The timing is a local interaction sample with a 75 FPS cap. It cannot establish physical keyboard latency, presentation time or performance on another machine.

| Window | Language | Median interval, ms | p95, ms | Maximum, ms |
|---|---|---:|---:|---:|
| 1280×720 | EN | 13.22 | 18.72 | 41.97 |
| 1280×720 | RU | 13.25 | 14.95 | 15.24 |
| 1920×1080 | EN | 13.30 | 15.13 | 20.52 |
| 1920×1080 | RU | 13.28 | 15.31 | 19.84 |
| 2560×1440 | EN | 13.40 | 15.17 | 21.32 |
| 2560×1440 | RU | 13.44 | 18.63 | 20.17 |

## Evidence and rerun

The four routes passed in all six language and size combinations. All 72 PNG headers matched the requested sizes. The local results under `Local-TERRACE/p72-art/verified-office-{ru,en}-{1280x720,1920x1080,2560x1440}-{assign,unstaffed,handover,recall}/` contain a log and PNGs for each run. The two campaign sources under `Local-TERRACE/p72/probes3/` retained their original SHA-256 values. The client DLL digest begins `4564d7fc49b0`. The test used Godot 4.7.2, OpenGL compatibility and the AMD Radeon Pro 5300. No OS control service was used.

Use the built client and a fresh absolute capture directory per case. Set `TERRACE_QA_CAREER_SLOT` to an absolute path for `growth.json`, or `handover.json` for the election. Run [the office route](../../tools/qa/phase72_office_route.gd) with no extra mode, `--unstaffed` or `--handover`. Run [the recall route](../../tools/qa/phase72_office_recall.gd) with `--keyboard`. Each works on a private copy. For example, with the growth source and environment paths set, use

```sh
TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client \
  --windowed --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility \
  --audio-driver Dummy --quit-after 1500 --script "$PWD/tools/qa/phase72_office_recall.gd" \
  -- --qa-draw --language=ru --keyboard
```

The pointer route injects Godot mouse events. The keyboard route seeds focus on selected controls, sends key events, and verifies focus changes. Search terms are supplied directly to the field. The pointer route opens the register programmatically and the keyboard route unfolds it with Enter. This evidence does not cover independent human discoverability, physical typing or all journeys in §39.

### Final paid-list correction

The 24-case matrix above used 05d4328. It caught an additional distinction between 20 vehicle places, 13 eligible travellers and 12 people the council could confirm. The paid passenger list now uses the same limit as the stadium forecast. Unconfirmed names and missing vehicle seats have different explanations. The replacement menu identifies its entries as candidates. New single-place match reports use the singular, and English archive display corrects the earlier sentence without modifying saved minutes.

At 2a47089 the RU and EN 720p routes opened the actual paid list with --passengers, then completed the 13-person and 12-person forks respectively. Both keyboard replacement routes and the Russian succession route passed again. The test evidence directories are ready-ru, ready-en, keyboard-ru, keyboard-en and hand-ready. The screen matrix and film retain their original capture revisions. Keyboard focus outlines at the viewport edge remain a cosmetic review item.
