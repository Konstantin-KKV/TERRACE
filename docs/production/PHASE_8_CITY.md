# Phase 8 · Local visits in personal career

## Playable scope

Open **In town / В городе** from the personal journal. Select a local supporter group and a two-week programme, with an optional activity filter. The next club fixture is available from the same page. Future entries preview current conditions. Only today's activity accepts a visitor and the door checks the complete offer again.

| Requirement | Production behaviour | Remaining scope |
|---|---|---|
| P8-338–341 | Local group premises, a ten-place court at the registered home ground and a members' exhibition tour. Wednesday print practice, Saturday training and Sunday tours check fixture dates, other events, seat limits, working hours, residence, tenancies and permission. | Pilot weekly pattern. The geographic directory still lacks integrated booking, city-wide search and a full set of independent locations. |
| P8-342, 346 | The available host is an interested local member. Recent contacts rotate behind other eligible residents. A two-hour commitment improves only the relationship with that host. The private visit lists the actual crew. A print session counts towards practice once each week. | Wider location-specific conversations and follow-up opportunities. |
| P8-343 | Fees enter the personal ledger at the regional materials rate. A closed group or unavailable exhibition cannot host visitors. | Independent business ownership, financial simulation and insolvency remain open. |
| P8-344–345, 347 | Existing premises, tenancy, upkeep and fit-out records supply the room and capacity. Indoor visits stop during renovations. A completed improvement increases available seats. A former room or closed exhibition remains linked to earlier visits. | Wider relocation, ownership changes, automatic event rescheduling and historic landmarks. |

The pilot charges 3 for print supplies, 5 for shared court hire or 1 for the exhibition programme before regional adjustment. These are tuning values. A sample booklet gives practice without creating a saleable issue. A private outing neither spends group funds nor adds a group decision. The player can inspect the meeting and personal debit from the visit record. The original room and exhibition references survive subsequent changes.

## Save and evidence

The first attended visit requests format 45. Browsing leaves the save unchanged. The optional personal register verifies its dated host commitment, private receipt, participant IDs, actual charge and applicable location history during load. A later same-day return or exhibition closure is resolved in history order. Existing campaigns have no inferred visits.

- `dotnet build Terrace.sln --no-restore` succeeded without warnings.
- `dotnet test Terrace.sln --no-build` passed 387 simulation and 427 persistence tests in the isolated worktree. Five new city cases in `PersonalCareerPersistenceTests.City.cs` cover practice, time, fixture and seat conflicts, refusal of stale or unaffordable offers, actual expenses, historical venue changes, regional price changes, round trips and damaged saves.
- Native Godot ran the route in Russian at 1280×720, English at 1920×1080 with keyboard activation, and Russian at 2560×1440 without the local kit. Six frames per run. Reviewed the Russian print table and English closed exhibition. The route sets candidate and filter selectors directly. It activates the on-screen visit, receipt and meeting controls, advances time, attends training, reloads and confirms denial of duplicate entry and a closed tour. The pilot recorded two visits and separate personal charges of 3 and 5.

Use an empty output directory per run. Add `--keyboard` or `--without-local-kit` after the user-argument separator to exercise the other configurations.

```sh
export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/city-ru"
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
mkdir -p "$TERRACE_CAPTURE_DIR"
"$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 \
  --rendering-method gl_compatibility --resolution 1280x720 --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_city_route.gd" --quit-after 2300 -- --language=ru --qa-draw
```

This route uses a private QA profile and does not test OS input automation, sound, physical scene hotspots or commercial clearance. Broader regional architecture, shops, pubs and staffed cultural venues need separate content and verification.

## P8-346 · Invitations after a visit

The actual host can ask the visitor to stay on the day of a recorded visit. The invitation expires without a penalty. Leaving closes it immediately. Remaining in the room requires the same person, group and premises to be available. A closed exhibition, departed host or expired day cannot start an activity. The answer remains private.

| Location | Accepted activity | Evidence and consequence |
|---|---|---|
| Print table | Volunteer shift | Three hours, existing fatigue and recognition. Practice still counts only once per week. |
| Training court | Logistics class | Three hours, 12 from personal funds, one education session. Finishing the course ends further invitations. |
| Museum | Workshop shift to help with exhibition mounts | Three hours, member eligibility, fatigue and actual service in that group. |

All three use the existing activity or commitment. Staying builds a small additional amount of trust with the host. A linked receipt opens the actual work from **My story / Мой путь**. Save validation checks the date, speaker, privacy and order of events, plus a matching activity or group shift for every accepted invitation. This uses format 45. A pre-existing visit carries no invented response.

The invitation covers one same-day exchange per visit. Longer conversations, invitations initiated days later and other local venues remain open.

After adding invitations, a clean Debug build and full managed run passed 387 simulation and 433 persistence tests in this worktree. Six new targeted cases exercise acceptance and refusal, vanished hosts, stale offers, training costs, same-day closure, save/reload and four damaged reply links. Repeating the three native configurations above produced nine frames each. The route accepts print work, opens the dated work via the visit, matches its ID to the saved historical link, declines a course and checks both decisions after reload. Reviewed the Russian 1280×720 encounter, work evidence and English 1920×1080 course invitation.

## P8-427 and P8-431 · Familiar faces at the same activity

Attendance now changes whom the visitor can choose on a later day. Two shared visits to the same activity in town over the preceding six weeks make a participant familiar. This pilot window is a tuning choice. The participant must still be interested, on the current crew, free to meet and in town. An earlier visit to a different activity does not count. When the crew has an eligible alternative to the duty host, **Whom to join / С кем заниматься** offers that person. The adjacent link opens the last shared visit with the original host and other people present.

Browsing, selecting a host, co-attendance and loading a campaign do not change trust. Only the normal paid meeting can introduce the visitor to the chosen person. A same-day direct meeting, stale offer or further attempt to attend cannot earn an extra relationship change. The normal rotation still offers a default host. Accepting a separate invitation continues to require actual work. When regulars stop attending or leave, the earlier meetings and interpersonal ties remain on record. The circle is derived from dated visits with no additional save fields.

Run the native route above with `--circle` to play Nikita Lebedev's first three Wednesdays. It verifies the first two visits offer no earned choice, reloads the campaign, follows a previous meeting by event ID, selects a returning participant in the picker and pays for one further two-hour visit. On the second reload it checks the host and prevents repeat entry. Candidate and host selectors use their item signals. The other actions use the same Godot input route as the main city scenario.

Three tests in `PersonalCareerPersistenceTests.CityCircles.cs` exercise the two-visit threshold, elapsed weeks, unrelated sports attendance, refusal after a departure or earlier personal meeting, and zero trust or cost from repeated previews. They check the paid meeting changes the chosen relationship once and leaves the other one alone. They round-trip both ordinary and compressed saves. This is a local recurring activity circle. Broader autonomous friendships, separate dimensions of respect and disagreement, promises and independent social plans remain open.

Final serial verification on this worktree used `dotnet test Terrace.sln --no-restore -m:1`. All 387 simulation and 436 persistence tests passed with no skips. The first 1280×720 capture exposed a wrapped caption that stretched the host selector vertically. After the layout fix, the native runner checks the actual picker height. It passed Russian 1280×720 and English 1920×1080 with keyboard activation, four captures each. The two regulars were Mikhail Orlov and Aida Karimova. Nikita chose Aida for his third paid visit and the selection remained after reload. The original nine-frame Russian route passed again at 1280×720 without the local kit.
