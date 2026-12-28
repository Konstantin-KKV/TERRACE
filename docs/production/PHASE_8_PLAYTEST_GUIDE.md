# Phase 8 · Private playtest

Start from a fresh test profile. Keep the [eleven pilot controls](PHASE_73_PLAYTEST_GUIDE.md) independent. Record revision, locale, viewport, start, seed and previous save format.

1. Choose a league and an actual community. Find the next home match and one trip. Explain origin, jurisdiction, budget and what is merely a reference ground. Reload the selected group.
2. Follow a personal career without taking office. Accept and decline voluntary work. Compare time, costs, contacts and later opportunities to the officeholder route.
3. Try a first banner, leave during practice and return. Check no fee on preview. Compare a paid print to a later revision, then inspect the match and archive.
4. Distinguish the match score from a personal report and others' reactions. Confirm costs, attribution, privacy and consequences after loading.
5. For a changing restriction compare two seeds, preserve a past decision and check how attendance and budget respond. Examine dissent and recovery over time.

Use [acceptance cases](PHASE_8_ACCEPTANCE_MATRIX.md) to determine which paths are actually available. Report missing pathways explicitly. Collect the first unclear action, any unexpected debit, reasons to replay, cultural observations and listening fatigue. Automated checks cannot establish enjoyment.

- In regional setup search Ниш and distinguish the two stands by typing Rani. Select Teodor Jović in personal mode. Compare older group prices to a short trip. Play the last regular round on 20 March 2027, inspect the title or survival pool and check the new league after 22 May.
- In Germany try Dresden and Papierkahn, choose Milan Auerbach. Compare the dates in the two divisions with the first August round. Travel reserves personal time. Follow the season from the real world panel, then return to the same group after loading.
- At the ordinary HQ press F1 and start its three-stop tour. Try ordinary navigation first. Check that only the actual object earns the step. Pause before the museum, reload, continue. In the studio compare manual placement and snapping. Leave an unsaved revision, reopen its exact parent, check locks and recover intentionally.
- [Personal reporting](PHASE_8_PRESS.md), [policy hearing](PHASE_8_ACCESS_POLICY.md) and [annual awards](PHASE_8_YEARBOOK.md) have distinct controls and outcome checks.

## Paired world and private workshop

1. Choose Serbia + Germany. Type Nis or Ниш, refine to Rani, enter the career, advance one day and save. Use Continue, advance once and open the atlas. Search Surdulica and return after zooming.
2. Open Dresden in the atlas. Confirm the background label and German plot. Focus the group menu with Space and choose Der Papierkahn with the arrows and Enter. Verify the active label and country. Save and reload, advance one week, switch back. Validate the original identity, history, budget and membership. Repeat from Dresden in English. See phase8_circuit_route.gd with --linked and either --danube or --rhine.
3. For a workshop check, use a small self-authored flat PNG only in an isolated profile. See [limits](PHASE_8_LOCAL_MOSAIC.md). Preview, decline, approve, recolor, undo, recover and order. The original and filenames stay outside the campaign.
4. See [teaching](PHASE_8_TEACHING.md) for private correspondence and reproducible late career fixtures. Compare accepting and declining. Calendar time and proof of contribution must matter.

6. In a paired itinerary try keeping the tickets at confirmation, then surrender both before departing. Check the charge, refund, released dates, available local activities and actual group admissions. In a new run keep the first stamp and give up only the second admission. Check the hours needed to come home. A cancelled game must never grant a stamp.
7. Meet a willing member after an actual shared journey. Open the private entry, follow the stamp and return. A public city activity led by the same person uses a separate receipt. Look for an experienced colleague in the annual book. Practise together after sufficient shared work and check the skill and the diary after loading.
8. Compare a coach reservation with the number admitted. Try a rehearsal with one fewer holder. Inspect crop and gap indicators, apply the centre fit and undo. The cashbook and actual ticket queue must not change.
9. Use F1 to search for a personal refund and for an order refund. Follow the guest and rehearsal links. Check keyboard focus on closing the book and that your draft survives. Repeat in the other language and record terms that still confuse you.

## First season, authorship and local decisions

Start a normal campaign and save after one day. Open Practice from the main menu. Use the private inquiry, turn off hints, save and exit, resume, return to Sources and finish the lesson. Abandon or restart a replay, then verify the original day, group, cash, drafts and receipts. Check the [other five lessons](PHASE_8_PRACTICE.md) independently.

Open Profile → In my own words. Record two cultures. Leave politics and the cultural list private. Reveal one place. Under My views choose a private opinion about club funding, ask the council, then publicly declare a different view. Check the member list and the old record. The signature sheet must not award a nickname without consent or overwrite old drafts. See [the scope](PHASE_8_SELF_RECORDS.md).

Visit Sport as a newcomer. Compare work hours and fees, withdraw from a future session and check the same entry in the cashbook. Qualify through real classes, enter the local cup and reload between rounds. Try a role without credentials, organize a voluntary session, then assist after qualification. Compare group authority before and after the role.

Take an actual incomplete public showing to the group newspaper. Verify the right to sign, evidence links and recipient count. In the Workshop pay for a solo home order, open the second sector and rotate a second placement. Exceed an edge, restore a valid position and check two receipts. Advance with too few holders. Count actual and retained copies. Compare the synchronized replay with the ledger. Repeat with a withdrawal.

## Reproducing automated native input

Build the current source with dotnet build Terrace.sln. Use the imported Godot .NET client and point GODOT_BIN at the executable. With Python 3, run the following from the Git root.

```sh
python3 -B tools/qa/test_phase8_native.py
python3 -B tools/qa/phase8_native.py --language ru --only voice coach pair reply stencils
```

With a fresh synthetic five-year slot from the [peer study](PHASE_8_PEER_TRAVEL.md) add peer to the chosen cases and supply its path using --peer-slot. Omit --only for the longer selection. The runner writes its own directory below Local-TERRACE/p8/native. It checks final route markers, language, viewport size, diagnostic cases, exit code and engine errors. Use the script's results.csv to distinguish successful rows from timeouts and inspect the captured frames. The ordinary client is never connected to a live account by this runner. Dummy audio is used here. This test is separate from the recordings.

The older direct peer invocation without --capacity selected the parent scenario and failed to provide a final result. Discard that invocation. Both corrected native runs used --capacity. A second RU pass through the new wrapper checked the correct receipt and the final balance result. The malformed practice save deliberately produces a JSON warning. Neither missing final results nor unrelated engine errors are accepted.

### Personal specialist and late-career branches

- Start as Yuri Gromov. Ask for a contributor on the lower block. Try blue over red, read the correction, save and reload the work, then revise to a light mark. Look up both names and prove a paid display uses that revision. Separately back out, decline and let a new offer lapse. Compare the three client balances.
- On a home report share your dispatch and wait for reader mail. Compare all three quotes before ordering. For a small co-op run retain the price through the second sale. Keep a second campaign with 40 copies at four and discount after delivery. Use the book to return to the exact personal transfer and article. The print balance and group treasury must stay separate.
- Keep a ticket on the museum list, attend and donate it. Compare an early withdrawal with a missed deadline. Filter the actual exhibit in a furnished room.
- Use the synthetic historian output in [archive return](../qa/PHASE_8_ARCHIVE_RETURN.md). From the journal read the successor's request, sign for one hour, then find the personal caption in the passport. Inspect the group entry without the private caption. Repeat with a refusal. Neither decision should create a new paid visit.

For automated regression use `python3 -B tools/qa/phase8_native.py --witness-slot PATH --only coop bulk express wishlist artist passbrief overdue witness private guide`. Use the generated synthetic slot above. The integrated run passed all 20 cases in both language sets combined and seven runner checks. The validator requires an actual supplier receipt and stock outcome, a correct career decision and a second signal after checking the original input.

Use the [local editor](PHASE_8_LOCAL_WORLDS.md) from the start menu for a separate, modified campaign. Open [annual credits](../qa/PHASE_8_ANNUAL_CREDITS.md) after the year changes. Compare a semifinal volunteer with the placing team and the original delivered artwork with the later editable revision. For anniversary choices use the [two types of synthetic 50-year slot](../qa/PHASE_8_MATCH_CHRONICLE.md), not a live save.

## Later campaign paths

- Start the original personal career as Mikhail. Open Sport, then Support the other sections. Compare 10 July hockey and the league fixture. Take the rink ticket and check that buying a football ticket is disabled. Choose 18 July basketball as well. On 10 July look in the ticket book. Contact availability depends on the other people's day. On 11 July choose Elena from the Railway group. On 18 July check the basketball ticket and take the joint shift. Repeat with another person, then play the opening fixture on a football ticket instead. Verify time, money, trust, workshop activity and passport differences after a save.
- In the same Sport page, return to classes. Train, take part in the local cup, record a teammate and a coach, then reopen the dated record from the yearbook. Check that removing a favourite does not rewrite the match.
- Use the dated Wednesday controls in [the shift study](../qa/PHASE_8_AWAY_SHIFTS.md). Compare buying a private ticket to applying for group travel. Check the original pay week, the evening worked and the actual stamp. A group can still lack money after the player changes work.
- Reproduce the [coupled 50-season controls](PHASE_8_HANDOVER.md). Follow the person from public intake through a witnessed lesson, then leave the person independent or begin a bid. Test refusal, a different NPC recruiter, a real attended home trial and a willing mentor separately.

The 24-route addition at 2d32457 uses the following isolated inputs. Generate the two slots first using the shift study. Set the native environment and the local artwork directory as in the other native cases.

```sh
python3 -B tools/qa/test_phase8_native.py
python3 -B tools/qa/phase8_native.py --only sandbox localportrait symbols artcredit cupcredit favourites jointcover society shift newjob pledge rail \
  --shift-slot "$OUT/opening/shift.json.gz" --league-slot "$OUT/comparison/8d000000-0001-0002-07ea-000000000089.json.gz"
```

From the pilot, select Mikhail, open Sport and choose the other sections. Buy 10 and 18 July from personal funds. Check the first game's contacts on the 10th and the following day. Meet Elena and return after basketball. Compare free hours before and after the workshop. Reload. Under the local yearbook choose the joint shift, then the introduction and original ticket. Return to the journal. Contrast this with a group print via Workshop and Projects. Track its vote, available delegate and charge to the group cashbook. Follow [My match album](../qa/PHASE_8_LIFE_CHAPTERS.md) for private and museum alternatives.

* Try the fictional Customs House Stand. Place the old quay and the open ledger side by side. Save and review for the next domestic home date. Compare submitting the original design with a single programme note or a condition on future signed work. Check which vote changed and when the treasury actually paid. Try the second sector with a different revision. Retain the single unendorsed quay as a control.
* In the pilot choose Nikita. Pay personally for a match, attend and follow the ticket to the shirt shop. Verify a vintage claim, then inspect the match-worn claim. Compare with buying a player issue before inspection. Compare your cash and free time, then return to the same shirt after auctioning the ticket.
* Compare the Civic Pilot and Classic Pilot at seed 2. Use the same access-policy hearing. Look up both fictional countries on 1 October and follow the hearing to the original edition. Check who could attend and what was actually paid. A new national report is information. Entry changes only after the association procedure.

## Optional linked cases

- Try [the four type samples](../qa/PHASE_8_TYPEFACES.md). Print one text layer and change only its draft face. Compare the paid design with the archived one.
- Use [the Turnstile dealer](PHASE_8_SHIRT_PROVENANCE.md) after a home ticket. Compare a rejected claim, a discounted sale and keeping the shirt. Trace the old and new receipts after reload.
- Try both [North Bank proposals](PHASE_8_GROUND_HERITAGE.md). Change who attends the farewell and whether the same sector is used again. Check the original ticket and the museum deed.
- On [Two Coasts](../qa/PHASE_8_TWO_COASTS.md), compare holding passage over a pause and waiting for invitations to resume. Check the actual visitor list, fees and decision date separately.
- In [the supporters’ trust](../qa/PHASE_8_CLUB_TRUST.md) compare standard licensing, a failed full guarantee and a split bid. On the workday contribute in person or leave the request open. Return to group mode. Test the same bid with and without two actual attendees. Inspect the decision, then your own receipt.
- After a successful community share, compare [reopening the reading room](../qa/PHASE_8_READING_ROOM.md) and ordinary hire. Try a late May filing, a July filing with no meeting and a witnessed evening. Inspect the 1 July outcome and book a real evening in the recovered space. Repeat with the original premises retained.

### A second club

Follow the [passport route](../qa/PHASE_8_SECOND_COLOURS.md). Try ignoring the offer, booking for your main side first, returning early or attending the third ground. Compare your cash, travel experience, recognition and the two stamped dates after a reload. Try pausing and attending the original pairing again next season.

After the third match, try leaving the visit private or mentioning it to Aida as Nikita. Compare accepting a meeting the next day with letting the invitation lapse. Try the same disclosure as Sofia to Mikhail. Check the relationship and source stamp after saving and loading each outcome.

As Vera Antonova, buy the first home ticket and advance two weeks. Visit family, open the passport and choose why you support the club. Compare the three accounts from the same starting point. Stay home with family for the return. Check the household record against the passport. Only in the family branch, decide whether to share a second interest. Staying home must never count as a trip.

In the [apprentice career](../qa/PHASE_8_INDEPENDENT_ROLE.md), compare two completed away days with a cancellation and a late replacement. Follow the source from the portrait before and after the second match. Check the original skill as well as the new one.

For the [depot timetable](../qa/PHASE_8_DEPOT.md), compare shared transport, a supported hearing and waiting. Open the council from the dispatch, compare the actual locals with the minimum of three and try founding under Vera. Retry the same proposal after the last shift.

Try [Vera's move](../qa/PHASE_8_DEPOT.md) on the first Wednesday of the work lease. Compare doing two other activities first, leaving the offer open through expiry and moving to the city. Visit the print table. Later try returning with and without a recent family visit.

Select Groups on the Moscow map, then the Kalinovka entry in the local register. Check both journey directions in September. Repeat with a shared coach and after a closure starting 1 December. Compare the current count to the two annual totals.

In [the Northport exchange](../qa/PHASE_8_PRINT_RESIDENCY.md) compare one story evening against two. Check the lodging receipt, the guest's choice in September and the separate Northport affiliation after reloading.

Return to the [print table](../qa/PHASE_8_PRINT_RESIDENCY.md) on 1 September 2027. Compare the local and open options. Save after paying. Verify that only the actual open session has programme credits and that the junior editor can return independently a week later.

[Compare two uses of a community collection](../qa/PHASE_8_PANTRY.md). Keep the same household, career and dispute dates. Check the household's fourth weekly debit, the two health outcomes and the group-only aggregate slip. A second collection takes four weeks.

### A byline on the home stand

In the default campaign, host Railway Terrace Group in Relationships. Ask who will write for the stand. Try a joint amateur cup, or accept two accounts and book the next home match. Read the minutes after a week or two. In a separate career give the advance first, wait five weeks, hold a new meeting and compare the response. See [the seven routes](../qa/PHASE_8_STAND_DEBATE.md).

### When the banner needs two people

[Missing carrier](../qa/PHASE_8_STAND_RELIEF.md) covers the dated home order, cup, workshop shift and away ticket. Watch the distinction between attendance as an individual and doing group work. A personal ticket does not fill the vacant carrying position. The transfer link is available only when the replacement date has enough confirmed capacity.

### Keeping a quieter presentation

In Screen and sound choose brief health and household notices. Look at Work and match before and after a tight week. Compare the amounts and dates. On the paid stadium preview lower smoke, lighting and motion separately. Cancel once, then restore them. Follow the [paired checks](../qa/PHASE_8_ACCESSIBILITY.md) through the match and archive.

### May the group put its name to an appeal?

Choose the Customs House Stand in Puerto Calandra, seed 99. Begin a personal career as Damián, file the question under Duties, wait a week and vote for neutrality. Compare Ileana's vote to consider each appeal. In organization mode combine the old landing and the open book of the stand in the workshop. Check both choices, the programme deadline and the link from the paid receipt to the original vote. See [the complete comparison](../qa/PHASE_8_TERRACE_MANDATE.md).

### Try a second motion

Start in Puerto Calandra in the fictional circuits as Inés Calderón. Table neutrality, wait a week, abstain and reload. Check the first round and return a week later. Vote to allow separate hearings. In your profile give strong private importance to opposing public campaigning. Compare current public opinions with the historical votes. In organization mode sign a visible local print, submit it and try an appeal. Ask for the same design with just its history if the appeal loses. Check the price, the actual archive caption and the rule on the receipt. In another campaign take a first approved appeal to the ground and compare repeating it with and without meetings between actual holders.

### Follow a programme from region to city

Carry the signed quay print in Puerto Calandra. File the actual edition, then inspect the city after a week and reopen the first record. Check the football decision a week later. Compare the time needed to reprint a cultural edition with a new revision. Compare the next annual review with a second display and without one. Follow the [port and reserve controls](../qa/PHASE_8_HARBOUR.md) through the third completed season.

### Cash versus gifts

In Puerto Calandra pay for a home banner or travel. After the match open Budget and expenses, collect for the matching purpose and compare the amount recoverable today with the deadline. The group may prefer to wait for further gifts. Collecting for another purpose must leave the invoice uncovered. Check the receipt after reloading and revisit the original match.

### Return visit

Commission the same drawing for volleyball and handball, keep Aida on both dates and suspend new activities after payment. Advance past 28 July. In the private yearbook open both sources, check two shows and 34 paid. Resume and compare the August handball vote for the original edition and a redrawn one with limited cash. The football reserve must survive either decision.

After 10 July select 1 August volleyball and 14 August hockey. Compare the public game played without you against a result with your ticket. Follow the ticket link. Check that the schedule still has the same number of paid visits after reloading.

### The first game after a change of owner

In a personal pilot career attend the 10 July home game. On 15 July switch to group control, follow the domestic handover in World and advance three days. Arrange access for the group. In the personal passport choose between recording the previous visit and buying the next home ticket. Follow the links in My path and compare the passport after 7 August. Save before reloading.

### The return of the deposit

In the northern pilot try a split trust bid, register the delegation and book the home display. Let the individual share remain unfunded. Compare otherwise identical runs with and without a used personal home ticket bought under the new owner. After the refund read the licence fee breakdown. File, save, reload, advance two days and check that the club recovered international eligibility without a trust seat.

### Reader letters

Book a home banner with North Stand Collective. Begin as Aida, attend and file a short column for In the End. Publish, share and advance one day. Correct the account. Hide the witness's letters, save and reload, then show them again. Compare replying in public with meeting privately. In My path reopen the source. Switch to organization mode and verify that the newspaper contains only the public conversation.

### Local profiles

From Personal career → Press, publish a report and keep it off the board first. Check that the newspaper does not list the reporter. Share the report, pin it to the profile, save and reload. In organization mode use Accounts and archive → Terrace paper → Contributors and clubs. Check the reporter, witness, club and paper against the same result. Only the reporter pins the observation. Open a signed group statement from its profile and compare its signer after changing leadership. A dated clipping has no link to the current directory.

### Crediting a shared design

As Yuri Gromov take a joint brief and make a two-colour design. Have the client deploy the first revision. Attend, write a dispatch, share it and order the joint cover on the next day. Sell a copy before opening the portfolio action. Add the cover under the byline. Reload, switch to group mode and open the artist portfolio from the newspaper. Compare both credits with the original display. Remove the cover in personal mode and verify that the statement of sales and the report remain.

### Actual circulation

In the artist career, complete a joint sale and remove the public cover. Verify that only the personal yearbook shows stall sales. Follow the leading issue to the highlighted line in the original accounts. Compare an eight-copy issue with two days of sales on a larger run. The same issue counts once. Demand, free distribution, reader letters and paid copies have different totals.

### Which witness writes next

Ask an actual witness to give others a turn or thank them. Use a matching save for each path. Compare the next away report after the same paid rail trip. With an additional witness compare unique readers and the print estimate. A missing eligible witness can leave the column unanswered. Check a fresh letter on day 29.

### Group-only circulation

Book the home group banner and attend personally as Aida. After publishing, choose Group only and append a correction. Reload in the group and check that the paper and public directory omit the column. Open Group copies and hide it. Save and restore, unhide and switch groups. The other group must not see the copy. Return and separately check the match record and attendance links.

### An incomplete display in print

Book a home banner and confirm the striped card design without a partner. Attend in person as Aida, write a stand column and share the issue. Advance one day. Mikhail should ask about the turnout of two for a four-person design. Add a correction for one free hour or leave the request open. After a week reload and check his letters in the public directory. Follow the performance citation and the separate match record. Repeat with the other choice. Compare who writes after a second shared visit.

### Reading a century

In the public directory open Club results. Use the first year link in the left index to jump to the earliest available year. Check wins, draws, losses and the goals from this club's perspective including away games. Go to the older page and open the earliest source. Return to the year selector and choose All years. The club file always refers to the current observer's club.

### Photograph a performance

Use an actual stamp from a home display with raised material. In the personal passport choose the frame or open Press. Switch between the wide view with the crew count and the pattern detail. Develop one frame by the day after the match for one free hour. Follow the stamp to the passport and return to the print. A paid article is optional. When sharing an issued column choose text only or publication with the photograph. Verify the resulting reader question, author profile, performance record and the match result separately.

### The ground hearing

Pay for a visit to Northport, follow its ground review and book the trip. Compare no travel, two actual visitors and a third recruit. After the match inspect the field account on the exchange desk. Pay the shortfall or wait for the hearing. Save and reopen the decision in the archive. Check the original group and the earlier visit on either path. After closure look for any stale offers to play the dissolved club.

### Two different claims

After the hearing dissolves the club, read both bids on the exchange desk. File in either order. Inspect the new registrations and the hearing separately. Invite one group for 40. Compare a separate 80 home booking with no matchday booking. The earlier visit must stay in the register. In the new year visit the other ground and check the new result, original programme owner and both clubs’ history.

### Where Erik stands

Begin a personal career as Erik Vale after the visit is booked and before the hearing, or after the decision. For an original ticket, buy it before 11 July. Following dissolution, use the personal fixture page to attend the meeting. Save and return the next day. Keep the old club, or leave its association and choose a successor. Compare access to the scheduled match and both diary links. Apply separately for membership. Ask for a recommendation after one meeting or two and allow a week for review. Check promotion after a workshop shift before and after the new fixture.

### Two flags and an observer

Enter Aida's personal career, open the world exchange desk and arrange the national match with a group booking. Before buying a personal ticket, choose a stand on the personal fixture page. Compare home support, opposition with a personal fare and a neutral observer without a ticket. Save and advance a week. Follow the choice in the profile and check the stamp and eligible group on the match record. Nobody declining the group's allocation should count as refused.

### Two Coasts · interrupted season

In the civic pilot select the final coast option. Open World → Exchanges. Compare paying 80 with keeping the money. Revisit the dates after three and eight weeks. Try to make a foreign visit. Select Northport Stand Assembly after the new programme appears and buy the home banner. Verify the actual places, then read the result from the exchange desk. Reopen an older civic campaign as a control.

### Return to Harbour Field

Use civic seed 15 and the paid reservation. After the two games switch to Northport Stand Assembly on 7 October. Compare signing for 45, staying in Millhaven and leaving the decision to the council on 15 October by keeping control of Red Stars. Repeat with seed 1 for a deferral. Follow the signed notice, both scores and the current civic review. Check that Erik is still based in Millhaven.

### The readers stay in Millhaven

In civic seed 15 reserve Mill Yard. After 12 August switch to the assembly. From the exchange desk hold a story evening and advance a week. Share Erik's programme. Repeat with a different meeting and reader. Return home on 7 October and propose a local branch. Compare the two levels of autonomy, open the charter and select the new group. Follow the first remittance on 1 November.

### First programme, next generation

Keep control of the Millhaven branch to the first letter's twenty-fifth anniversary. In the exchange desk nominate Liv Halm. Check the effect of the admission waiver, hold an evening with Erik and compare the copy, oral and file choices. Leave both participants in place for three weeks. Read the resulting record and revisit the original notice and letter.

### The October call

In the 2051 reading room check Budget and expenses before inviting Liv. Read the next due amount, share and retained cash. Admit her, hold the evening and make a copy. Compare the September and October books under both constitutions. On the supervised route open the last payment directly from the budget. The posting must name Northport Stand Assembly and show a debit of 20.

### Archive exercises

In Profile enter Донецк or Lugansk as a birthplace and optionally link it. Save the private description. In My town open Match reports and find 14828 or 14941. Try the club city first. Then compare the actual ground. Verify the fee, free time and course progress. Check the same sheet in the group atlas to confirm it shows no private lesson.

### Minsk and Slutsk

Choose Belarus in the new campaign list. Search for Минск or Slutsk, open the group and check the first fixture. Find the city in the atlas and switch to a member's personal career. The first draw runs from July through November. Check the tables in December for the next spring draw.

### Before returning to the stand

In Minsk or Slutsk open the minutes from headquarters. A story evening costs 35. Wait 14 to 42 days after it happens. Keep the decision or ask volunteers. In Minsk on seed 99 repeat after an initial agreement. Check the names and vote counts, reload and look up the first decision. Repeat in Slutsk and compare the split. In a separate career buy an individual home ticket and check personal savings and loyalty. No ticket is required for archive work.

### Check a founder

Open the group book and select a member by keyboard. Compare the picture with the council, save and reload. The same number must follow the person. Without the private library expect initials. A paused group shows the council link in place of a travel forecast.

### Two different symbols

In the Belarus start inspect the country mark. In the workshop save the historical three-band layer. Open a personal career. The citizenship field starts empty. Typing Belarus displays the country identifier. In My symbols assign different preferences to the notebook and yearbook. Save, reload and check both covers against the unchanged council decision.

### A contested print

In a Berezina game with seed 99, select Gomel, create a single historical stencil and open its next home order. Submit and vote as drawn. Check that the charge is unavailable. Try a programme note for one match, pay and follow the receipt. Repeat in Vitebsk. Look for an actual refusal, no debit and no ordinary appeal on that revision.

### Programme exchange

Choose Novopolotsk. Open the council minutes and book a story evening. Advance three weeks. Send a copy to Berlin, then keep the existing stand decision. Do this twice. Appoint the keeper under the preferred remittance terms. Give the room a budget of 35, switch to Berlin and arrange a local evening. After two weeks post the Berlin programme back. Switch to Novopolotsk and open the reply from the council after reload.

### Berlin roster

Open the Berlin reading room from the council after the two replies. Check all three seats and the speaking card. Compare the same roster with the developer library disabled. The header should identify Berlin while the club remains Dvina Letters.

### One edition per year

Start in Minsk or Slutsk. Book a story evening in the council, advance seven days and return to the minutes. Try the state mark and the historic insert in opposite orders. Inspect the 12 paid to the printer, then save and reload. Open the annual summary in Records. Check that the story evening and the publication account for 47 together. A private cover choice in a personal career must leave the group's edition intact.

### Hamburg · who pays for the back page

Start in Germany. Search for Hamburg Fleetbogen and choose one of the three groups. Open the council and its participants, pay for a story evening and advance one week. Read the names before putting a motion. The group pays for the first approved issue. Compare an ad, a share of room costs, an open letter on ticket prices and an independent issue. Advance one day before booking the next local evening. Check attendance and money after the event. Save and reopen the annual figures to follow the printer's receipt.

### Read a regional source

In Hamburg or a Berezina group, open the members in Council. Hover the historical paragraph for the publishers and dates. The statements below belong to people in this campaign. Compare different votes within the same club and check that assuming personal control never adds your signature to a public demand.

### Two clubs in Mostar

Choose Bosnia and Herzegovina and search for Mostar. Start with Druga obala or Stara slova. Compare grounds, budgets and people. Open the world directory and choose Zenica. Check your route and the next away date. Enter personal career, choose a local member and reopen the city diary after saving. Tuzla starts in the short second tier. The two highest teams move up.

### Names on a ticket

Start in Mostar with Druga obala and choose Mirna Pehar. In Profile, choose optional cultural descriptions. Use the private and public controls independently of citizenship and faith. Visit the print table on a free Wednesday. Keep one memory to yourself, or spend four on a second voice if both people agree. You can still simply fold programmes or go home.

Switch to the organization to book a story evening in the next six weeks. Confirm the cost and attendance forecast. Look for the programme in the museum after the evening. Return to your meeting in the personal diary. Compare a second play as Toni Zukić with Stara slova, keeping only the notebook. Try a shift with only one witness in Sarajevo.

### Follow the interviewee

Open Council → Group register → Membership. Select Maja Ivanković and Nermin Selak in Druga obala. Check their different descriptions and illustrations. Start a personal career as Mirna Pehar and compare the person actually present on Wednesday with the membership sheet. The same words should appear when the local illustration kit is unavailable.

### Try both civilian postings

As Aida, take a four-week job under Work and Match. Check the coming Wednesday in the city after lessons. Try to stay longer at the print table and inspect the next Monday's actual pay. Repeat with the other job and compare availability and money. Change employment before the end of the month and check the old appointment stays closed.

### Remain a member without holding office

From Group and people, step down as Mikhail. Wait a week and return to active duties. Decline leadership, save and try a workshop shift after loading. The successor remains in office. Allowing a future nomination reopens consideration without forcing an election.

### Pass on a trade while on a break

Meet Aida as Mikhail. Work shifts in two weeks or attend a paid home match, log it under ticket collection and learn logistics. Step back. Look under Group and people on a later day. Choose an example to teach instead of the usual mentoring session. Check the recipient, diary and My work on My path, then return after a week.

### Follow the depot disruption from both sides

Take the parcel post as Aida, advance a week and follow the depot crisis in the group world economy. Return to Work and match. Check the original job, cancellation date, new payroll and private history. On Friday try the library, then compare the next two payslips with a run keeping regular hours.

### Compare notes with a friend after leaving

Buy the home ticket as Mikhail, meet Aida, advance two weeks and open Work and match. Promise a personal account or pass. Leave the group and try writing early or on the 23rd. A saved draft is still a draft. If you miss the date, read the separate records before and after sending it late.

### When a letter is late

In Work and match send a late account, then check the reader's reply tomorrow. If asked to meet at the ground, actually attend with them. A phone call takes two hours and preserves the missed deadline. In My Path, open the conversation and choose Our history. All entries clears the filter.

### Keep a shared page or a separate account

Keep a promise to someone who also attended. Check Work and match over the next week. Preview both captions, then choose a two-hour joint entry, a one-hour independent result or leave it unanswered. In Passport → Personal albums find the saved item and follow the link to My Path → Our history. If you disagreed, compare a subsequent solo trip with another shared match.

### Two ends of Barcelona

Choose Spain · two regions and type Barcelona. Compare Rotlle with Corda before selecting. Check Girona in World, then start with a member of the chosen group. Compare with Getxo in the second tier. Jump to June after completing the season to check movement.

### Ibai · personal marks

Change the atlas search from Barcelona to Eibar. Keep the route zoom. Inspect the new regional strip. In a Bilbao career, keep a Catalan notebook mark and a different yearbook choice. Reload and verify the profile. Check that the local workshop offers its own print regardless of the notebook.

### Two voices in Ibai

Start as Laia Grau or Unai Larrea. Spend Wednesday at the print table. Compare the joint copy with the extra hour when Català or Euskara is listed in the profile. Check the original and translation in the meeting. Arrange a local story evening with both speakers within six weeks. Inspect the museum and the personal payment. A different Barcelona group can decline all public copies.

### Checking Ibai illustrations

With the review kit installed, compare Marta Puig in the Barcelona register and at the print table in Laia's career. Try the same checks in Bilbao. Reopen the campaign. Without the kit each record identifies the initials fallback.

### Two starts in the United Kingdom

Search Glasgow for the Gantry Readers or The Shuttle End, or Belfast for three separate groups. Check Perth or Larne on the map. After round 33 the first six play for the title and the other six play for survival. Both keep all points. The last club drops a division and the feeder winner moves up.

### Watching the cut

In the last two regular rounds look for the points gap on the world calendar. Play the match, open the next five fixtures, save and reload. The original pre-match atmosphere should still reflect the race that brought you there.

### Read a public charter

Start in Glasgow or Belfast. Find Perth or Larne in the atlas. Scroll below the fixture details to read the public account. Try the other interface language and verify the same club and route remain selected.

### Follow the two half-programmes

Start at Belfast Shuttle as Orla Kane and attend the print table on 15 July. Buy two separate slips. Switch to the group calendar and book a story evening. Compare the archive and personal diary after the event. In Glasgow repeat as Eilidh Mason with the shopping list and a food drive. Expect only a count of the extra bags in the museum. Try the other two tables for a private entry.

### Follow the split

Open a Kosovo career and try Priština or Prishtinë, then Peć in the city search. Open a separate Albanian campaign. Follow the club before and after the 27th round in March. The top six gain ten games. The other four gain nine. Check the half-point rule and save and reload after the draw.

### Follow the club while inspecting a city

With the league table open, switch between the home city and another ground. Scroll to the bottom of the map. The ticket should still belong to the selected group and its next away date. Compare its action and amount to the corresponding group journey.

### Two editors

Open the Pristina, Belgrade or Tirana individual career and go to the print table. Check the languages and personal hours before reserving. Keep the two original passages, reload and schedule a story evening in group mode. Check both readers in the museum. Try the less expensive solo version with a spare hour and both languages.

### Check a translated meeting place

In the Belgrade workshop verify «Киоск на конечной» above the interview and on the receipt. Open the same saved visit in English. Its original description should appear.

### A letter while visits are closed

Start civic life, seed 56, with the exchange agreement suspended. Open the international desk. Ask for separate editions and read both at home one week later. Wait four weeks and compare the signatures again. Share the next masthead, save and reload after delivery, then inspect the correspondent in Relationships. A missed named reader should affect the other side’s assessment of reliability.

### Follow the summer correspondence

Use the linked Serbian and German leagues. After both seasons open World and calendar → Exchanges in July. Read the two reported scores and open a named correspondent. A reply is your own agreement. Check the original title and your new receipt after reloading. A single register should never sell an unavailable trip.

### Two shifts despite the unpaid advance

Open the Railway Terrace dossier, meet and approve the 150 advance. Wait five weeks, hold another meeting and open the byline question. Compare the cup with the depot shift in separate saves. At the depot look for four names and a charge of 60. After the week, inspect the minutes, reliability, unpaid amount and complaint.

### Two trips from Frankfurt

Use the rail and coach slots from TERRACE_QA_BYLINE_OUT. Open the Belgrade partner on the exchanges page. One rail traveller missed the match. The group can accept a separate issue or use its majority. After a week check the third reading, friendship and dated objection. Compare with the coach slot.

### Try the island

Select Mesaoria, Keras or Two Tables. Search for Lefkoşa or Πύλα and browse Paphos. Return to your own away game and compare four scheduled seats with a charter. Check the bill again after reload. Follow the table through March and May.

### Pick a proofreader

Start as Fikret Yilmaz at Two Tables or Aris Savva at To Roloï. Add Türkçe and visit the Wednesday print table. With Ελληνικά too, choose between an extra hour and paying a reader. Inspect the personal receipt. Reserve a story evening with the group and compare the resulting museum copy with the originals.

### Bench and clock

As Fikret, attend the Wednesday print shift at Two Tables and buy both copies of the team rotation. Switch back to the group and pick the local five-a-side cup in four days. Compare with a story evening. Inspect the final place on the museum badge and check the private text stayed in the journal.

### Two different captions

As Nikos at Stoa 17, attend the Wednesday print shift and pay six for the derby. Follow the journal link into the correct match. The group can choose to organise the day or leave the page blank. Read the programme before and after the November game and check the names against the actual travelling or home roster.

### The third promotion place

Choose Türkiye, enter a lower-tier stand and follow the May table in World. After 8 May the first two are promoted, third waits and fourth to seventh contest the remaining final place. Open a game involving your club. Both finalists need travel and share the gate. Save before the final, replay the week and check the promoted team against next season’s division. An unplayed tie has no winner.

### Home and away ticket pools

Start in Diyarbakır, enter World and keep the next away game selected while searching İzmir. Review the away board. The bus takes four and the charter eight. Buy the affordable option, enter a personal career and reload. The group receipt must survive unchanged. Try a trip between two different rail hubs and verify the alternative personal timetable.

### Two editors in Diyarbakır

Choose Narin Bulut after booking the group bus. Choose Kurmancî, leave citizenship empty and visit İki Defter on a print day. Rojda and Murat disagree on campaigning. Their joint edition is available for five with help, or two with an extra hour and both languages. Keep a private note to avoid public use. After a public edition schedule a story evening with both writers within six weeks. Inspect the archived contribution after loading.

### Come back to a story evening

Hold two story evenings and file the programmes. After a long gap, inspect the next workshop quote with only old readers present. Bring a younger member who missed the previous event back to active status. Compare the forecast, settle the night and open the result in the museum. Follow Previous programme and check the date of the edition that carried the tradition. Losing someone after booking must affect the result.

### Send one member to the playoff

In a Turna playoff away by road, compare the block and the single seat in the programme. The right column names who would travel. Confirming one seat uses the only group booking. After the match, open the programme again and compare the named attendees with the debit, the result and the album. Replay from before payment and leave the trip unbooked to compare.

### Vatra · two addresses

Start Ukraine. Search Львів then Донецьк. Check that Дві адреси meets in Lviv. Search for Луцьк in the match atlas and inspect the trip from Lviv. In a separate career select Після дзвінка in Kyiv to start in the lower league. Follow the first two places and the two pairs in May. After 27 May, open both legs in the world calendar. Advance beyond 31 May and compare the totals with the new divisions after reloading.

### Keep both addresses

Choose Дві адреси in Lviv. Begin as Olena Horova. Add Українська under languages. Visit the printing table. Compare the price of bringing a reader with the hour needed to prepare both versions yourself. Switch to the group for a story evening and compare the programme with the museum. Repeat with Marko Holub at Лиштва or Larysa Bondar at Після дзвінка.

### Print sizes only

Choose Kyiv · Після дзвінка. Begin as Larysa Bondar. On 15 July help at the printing table. Print only sizes. Switch to group control, schedule a local charity drive four days ahead, advance a week, then schedule a local cup four days ahead. Look at the forecast and both museum receipts. Compare a save where you spend the first week playing a cup instead. Other debutants can change later outcomes.

### Filigrana · the third place

Choose Italy and search for Turin. Use Telaio to separate the two clubs. Search for Terni in the atlas and compare the selected town with the next away booking. In a separate career start at Livorno and play to 8 May 2027. Check the lead over fourth. At fourteen or fewer, follow the preliminary winners and then both legs of the final through 30 May. Compare the league table and the next division after reloading.

### Filigrana · four voices at each table

Begin as Viola Mori in Livorno on 3 July. Set Italian as the only interview language. Open the print table on 15 July and compare Enzo and Giada. Fund the shared proof, return to group mode and book a local reading within 42 days. Reload and read both originals in the museum. Repeat in Pisa as Livia Landi with Italian and Albanian to edit the parallel version personally.

### From letters to a collection

In Turin open World, Exchanges and the letter for Filo Comune. Vote on the heading and advance a week. Follow the collection link to the workshop. Check both the editor and the forecast before paying. Reload after the drive and inspect its thank-you in the museum. Try the same in Livorno. Two delivered separate issues and recent correspondence are needed to seek joint credit there.

### Carmel · independent divisions

Start Israel. Search for חיפה, then Ropewalk. Compare the next away day and the town of Akko. Start again with The Blue Bench in Nazareth and advance to 1 April 2027. Check the first division has split, then move one day. Save and load. Inspect seven additional opponents, the retained points and the programme for the first new game.

### Two languages at the table

Choose Tamar Naveh in Haifa, Dalia Daher in Sakhnin or Nour Salim in Nazareth. Enter only the languages you wish to claim. On Wednesday meet both authors. Either spend an extra hour on two original texts or ask the second reader to help. Inspect the personal receipt and open the resulting meeting in the museum. A private entry about your own practice should remain private.

### Take both sheets to practice

Use Tamar in Haifa. Give her Hebrew and ask Samir for help proofreading on Wednesday. On Thursday check the terms and bring both sheets to training. Return to group mode and compare the cultural programme with the local five-a-side cup. Check the estimated place against the souvenir. In another run hold the reading first and check that the second Thursday disappears.

### Two budgets on derby day

Start with Banco Comprido in Porto Alegre. Reserve a group coach for the trip across town. As Noemi compare her ticket prices, health thresholds and available hours five days before the derby. Buy a seat, save, reopen and inspect both balances. Play past the fixture and find the individual and group outcomes. Later in the year watch second division places three through six and check that winning a tie precedes entry in the new table.

### Check a conflict before printing

In Porto Alegre start with Noemi. Add Portuguese and visit on Wednesday 15 July. Ask Breno to proofread. Inspect the personal debit, meeting and two statements. Switch to the group programme. On 19 July the club plays, so review 20 July without paying. Confirm the new quote and compare both originals with the museum. Repeat on the opposing side with Caio and Portuguese plus English for a solo proof.

### Two scarves

At either Porto Alegre print table choose the invitation instead of publishing both accounts. Follow it to the September derby. Confirm the group booking, watch the other party make its own decision and compare the programme before and after the game. Repeat with a withdrawal. The two personal ties and next meeting change only if both arrive. Check that the transcript stays in the journal.

### Two routes to the top

Choose Zellij and try both Rabat clubs. Compare the trip across town to the rail corridor from Casablanca. Load a late May campaign. Open the two fixtures under each tie in the atlas. For 1–0 at home followed by 4–3 away, the visiting scorer wins the 4–4 tie. Check the division on the next calendar. Equal away goals instead require a shootout.

### The last tram

Play Lina, Nadia, Sara or Salim. Choose Arabic and optionally French in the private profile. Open the print table. Read the source underneath the question, point at the publication date and compare the authors' permission with their own views. Save an hour by paying for help or edit both languages yourself. Keep personal costs apart from the group event and inspect the journal after the reading.

### One more or two together

Use Faixa de Pano and book the charter for Campinas. Open Matchday while two passengers are waiting. Try requesting one seat, then try a pair from the same starting file. Save before advancing. Check the home club letter the next morning, the release of the unused individual ticket and the final passenger list. Search the archive for the letter. Follow the filing fee to the original vote and open the paid match.

### One membership, two kinds of admission

Start a Várzea career with Luana Prado. On 15 July compare the single price and card. Join, then compare the member ticket to the prepaid choice. Reserve the first two home games on the pass and check the profile before and after each match. Compare personal cash, group cash and passport. Try spending money on a distant away fixture first and see whether the prepaid option is still affordable.

### A changed condition

Use Mikhail before the opening home fixture. Reserve after buying a three-date pass. In group mode follow the transfer and advance to registration opening. In personal mode compare an 8-unit credential and a 13-unit refund. Back out before choosing. After the match inspect the pass, passport and cash. In the alternate run pay for the credential and verify one stamp.

### Price vote

With Faixa de Pano, book the opening home display on 11 July. Try the two price proposals separately. Open the following morning's reply and check the link to the original display receipt. Switch to the personal career and compare the price with and without a club card. Book and advance to 19 July. After three or more supporters actually attend, try the deeper cut on 25 July for the next home match.

### Two signatures and one separate seat

Start the ownership change with North Stand Collective. On 4 July recruit Dmitri, register the group and order the home display. In Mikhail’s career obtain a card and pay for 10 July. In group mode pass the boycott, then return to the career and save. Try each reply separately. Compare the reserved hours, the passport, the count at the gate and the local policy after the game.

### Follow the ruling

Advance either personal boycott branch to 25 July. Compare the club rules and the archive entry dated 22 July, before the 5 August change takes effect. Try returning a single prepaid place after the transfer announcement instead. The amount retained on that visit must now be zero and the other prepaid places must remain available.

### One occupied or unused place

After the first July match, return from the career to the group, pick 10 July and open the stand review. Move forward to the teams entering and then into play. Compare the number of people who followed the boycott, the ordinary admission and the organized group. Close the replay and confirm the ledger, stamps, vote and booking are unchanged.

### One platform in Porto Alegre

With Banco Comprido on 14 September, reserve the group bus and buy a personal bus place for the derby. In the personal ticket exchange one paid place for step-free access. Try keeping it, then in a second run release it before switching to group mode. Confirm that only the second run offers the group an exchange. After the game open the 20 September ground survey and compare issued tickets and actual admissions.

### The final place on a coach

On 20 July book the Faixa de Pano charter to Campinas. On the guest list select Rosa instead of Dora and reload. Let the match pass and check the names in the ground report. Repeat with a successful request for one extra guest ticket. Compare the manifest, payments and admitted supporters. Open the receipt from the travel record.

### One more day in the darkroom

Take the 5 July paid slot. Choose the gallery under the 10 July match. In group mode reserve step-free access on the ground survey. Save and advance a week. Check that the design had two of four holders. Switch to your own press desk, develop a private print and follow the link to your passport. Repeat with a public seat or return the level place before the group claims it. Compare the number of people holding the display and the availability of the negative.

### A second attempt at home

Open 10 July after a short-handed display. Review the smaller job at HQ and check the ledger before buying. Pay 60 for the flags, reload and follow the old match to the new order. Check that the archive has one receipt and the 7 August holders lift both flags. Try the same steps after a cancellation, a missed admission and a withdrawn programme.

### Withdrawal and attendance

Keep the show after entering a reason and check that the next dialog starts blank. Withdraw with a new note. Follow it into the public match record. Reload, play through the match and check that attendance survives while the design stays down. Verify the proposed order is for another date. Repeat with a blank reason in the other language.

### One fixture from both ends

Open the record for the 19:00 fixture. Watch the opening flags, interval and final response, then try a manual daytime study. Re-select the kickoff entry. Follow the score into the archive and check the same record after reload. Compare a wet night with a clear one and check crowd motion and lighting settings.

### Follow the front line

Open the dated match. Look at the supporters at entry, the lift, the interval and the response. The two bearers should keep their places and lower their hands. Switch to wide view and compare the paid cut with the archived one. Try a short-handed group and one whose order was withdrawn.

### Home and home again

Inspect the paid July win. Check the next home date before and after playing to 7 August. Compare the score, sky, artwork, crowd and score link. Load and go back to 10 July. In the review use Tab and Space, then check replay stepping and focus on return.

### Work the entrance

Start with the three-person banner plan and an individual home ticket. Compare taking a shift and releasing it. Check the hour, remaining crew, fee and gallery availability. Play through the following Sunday. Open the shift under My path → Matches and follow the stamp and charge.

### Try the same meeting three ways

Select a member on the paid home post. Reload and play on with the group, with an earlier welcome shift, or after exchanging to the gallery. Compare each receipt with both names at the gate and the relationship history. Only a genuine encounter changes affinity.

### Follow the same match through the journal

On My path → Matches select an attended ticket and open Watch my match. Step through entry, display, interval and the response. Return, reopen with Space and use Escape. Confirm the same row and button have focus. Check that the closed match never offers a new invitation.

### Follow the first draft after a second revision

Pay for revision one. Compare a 20-card order with two people, a 30-card order with only two, the first order after a Fan ID change and a voluntary withdrawal. Inspect the material lot, deployed picture, cause and both receipts after reload.

### Tie a note to the day

In Passport → Personal scrapbooks choose a stamped home match. Pick a confirmed encounter, service or public performance. Write a private caption, file once and reload. Open it from Matches. Compare the original event, your wording and stamp. Check that a missed encounter is absent.

### Follow the scarf

Approve a private scarf, receive one, buy it at the member counter, then take it on an already paid home ticket. Reload, play and inspect Matches, passport and the counter. Let work prevent a rail trip on the second branch. Check that the serial stays the same and only actual admission wears it.

### Mend a worn scarf

From the following day open My story, Matches and the stamped visit. Check the original condition, spend one free hour and reload. The same receipt still shows the matchday wear followed by the dated repair. Verify the next reservation and today's remaining time.

### Two orders on one rail

With two members book a pair of 6 m banners on the same day. Inspect the second carrier forecast, play, reload and reuse the unraised piece away. Repeat with two 3 m banners. Both should be visible with distinct lettering and one credit per person. Try moving a large roll to a date already promised to a different crew.

### Fill the working shelf

Make a 12 × 3 m painted cloth. Enter a second 3 × 1 m order and reload before purchase. The quote must show the three missing metres squared. Archive the first item, order the next one and verify 3/36 after reloading. The museum keeps the old paid object.

### Print before the next game

Rent a room and compare six long scarves with and without preparation. Review the fee, date and rate before signing. Stop after the first two arrive, reopen the credit and check the same two serials the next day. Repeat after the current fit-out is ready.

### Deposit and cutoff

On the group bench select six large scarves. Reserve with 19, leave the bench, open the HQ alert. Check the original order and balance of 65. Compare a paid run stopped after one delivery against a second save advanced past the cutoff without paying. Trace the payment and refund receipts. Reload both.

### After a failed order

Leave the second print unpaid through its last day. Load on 6 July, trace the credit and purchase the remaining original scarf as a member. Take it to the match. Compare its serial at the counter, in the passport and after load.

### One drawing, two editions

Make and book a banner. Copy it under another inventory name. Copy again with changed lettering. Verify three receipts and two editions. Unlink a fourth draft and load. Only the first piece should be raised or worn.

### Flag or rail

Make a 2 × 1 painted piece. On a confirmed home plan choose the flag action. Check the lettering above one pair of hands. Use the same item on the next paid trip, open the visiting end and reload both results. Compare a separate save where the second use was on the rail.

### Live frame check

Follow the V208a report. Keep resize stimuli and offline capture outside live frame timing. Verify the paid design and holder positions after each run.

### Empty stands

Turn off the public overlay. Check all six venues at zero occupancy. Inspect each lower bank and upper tier for baked spectators, then compare five and 1,008 projected figures. Reset the proof and replay the booked print.

### Historical sound

Select a past ticket with a recorded chant while the upcoming fixture has no song. Open the stand review and play Entrance. Pause, resume and exit while the chant is playing. Repeat with the other motif and with no voices. Confirm no song bleeds into a silent recording.

### Home exchanges

Select different sections on separate copies of the same ticket. After kickoff inspect the entry count in the history and in the full review. Releasing the swap before kickoff should restore group attendance without increasing total entries.

### Read long names and listen

Replay the two-venue flag journey in RU and EN at all three supported sizes. Check the full name in both venue receipts and the workshop controls. Play the private recording with ordinary listening equipment. Check that the exchange is distinct from the bed and that the pause leaves no song behind.

### Move a set

Mark two cuts under the alignment controls. Drag one by its middle, rotate the set, then undo. Lock one and confirm the set stays still. Clear the group to move just the selected cut.

### Follow a drawing

Accept a collaboration, open the original edition and inspect both names. Check the register before delivery and after a sale. Compare the next revision, then return to the artist and read the actual display history.

### Compare a printed word

Switch the lower word to PT Serif, undo and redo. Compare the selected thumbnail and the projected caption. Pin the layer to check the property locks, then save and follow the paid print into the archive.

### Follow the pole

Book a two metre hand flag and a two-person display at home. Compare entrance, deployment and play, then reload the same game and verify that the banner condition is unchanged.

### Reuse a palette

Name two different colours, save, then select a local motif. A palette that erases its second colour explains the conflict before apply. Try the second recipe, undo, redo and reopen the saved work.

### A destination sign

Choose Templates on a blank board. Try Station, undo, switch to club colours, then insert Floodlights. Change the lettering and save a second version. Point at each layer for its origin.

### Move the print to another home game

Try Station four days after starting. Compare the time warning on each of the first two home dates. Check the crew in rehearsal, then review and pay for the chosen match. Reopen that date and check the existing booking.

### Two crews

Book a primary and two extra copies with only two people. Compare the projected shortfall with the end and press after playing. Reopen from the ticket. On another save withdraw before print finishes and advance two days to see storage become available.

### Lettering in context

Open the away rehearsal with two text layers. Select the right view then restore wide. Switch to sparse attendance. Check that the advice and counts differ and that returning to the editor makes no changes.

### Print settlement

Switch a six-scarf proof to deposit. Compare costs. Settle from headquarters or wait beyond the deadline. After one delivery stop remaining work, reopen, inspect the credit and payment records.

### Two duties for the same person

Book a six-metre banner on 10 July. Pay for six large scarves on 8 July using one of its two carriers. Check the warning, cross matchday, inspect the postponement and follow the debit to the original due date. Load the next morning, then advance through delivery. Contrast a booking with too few actual carriers.

### Away artwork

Save a named drawing, select an away rehearsal, fit it to the crew and review. Give the copy a unique name. Load again and inspect both projects, their source credits, usage and venue. Confirm no fare or print payment.

### An independent proposal

As a nonmember, open the personal artist book, scope a compact job and propose checks. Compare the date, offered pay and hours. Return to the client notice before committing. Then sign, send a block, inspect feedback, reload and send checks. Reopen both proofs from the portfolio.

### Choosing a cut

Compare a painted horizontal strip with a vertical drop. Check cost and hands at equal area. Select vinyl, switch to a hand flag, then return to a custom size. Buy the vertical cut. Review the real serial and assigned carrier after the fixture and after reload.

### Grid limits

Toggle the sector description, safe area and grid separately. Move a wide cut from the centre section to the smaller lower block. Try to order it off the right edge, then align it to fit and save. Check the original physical sheet and inspect the second sector with and without a fit.

### Card anchors

Compare two separated flat runs to the centred sparse visitor cut. Look for actual occupied grips and empty gaps. Replay a hand flag before and after the main display and check that no card line persists.

### Three payers

As an independent artist compare the group, club and publisher on the same personal desk. Change the club emblem to left placement, submit and withdraw after feedback. In another campaign try colour on a publisher proof, then correct it and inspect the credit and payment after reload.

### Choosing an artist

Start a fresh sector drawing and choose a current artist next to the title. Change language, save the game, recover the unsaved work and save the drawing. Order a display and edit the next revision. Inspect the first receipt and the duplicate. Confirm that the original signature and paid artwork survive.

### Joint evening

Use the civic pilot and two coasts with seed 15. Complete the visit, pay for lodging and save a new original under a current member. Review its first edition in international exchanges, revoke consent and verify payment is unavailable. Authorize and book once. Change the work before the evening. Return after the event and open the catalogue. The first picture, author and visitor remain separate credits.

### Matchday reprint

After a paid design runs successfully, change the drawing. In club goods choose the played match, then compare the old and new revisions. Only the displayed edition offers the commemorative stamp. Print one card, inspect its source fixture and buy the numbered copy on the member counter. Reload and compare the mark.

### Follow the serial

Use a hand flag at home and away. In the museum compare the two wear entries and their named carriers. Return to the workshop and pay for conservation. Reopen after saving and compare origin, authorization, dated repair and both past appearances.

### Private images

Import an original image in a private profile, approve its local use and reopen the saved pattern. The source remains in that profile. Use the isolated packaging tests to verify that copying private data into the game source would block packaging.

### Conservation quote

Compare the repair cost and remaining treasury before payment. Reload and verify the dated amount and both pre-repair conditions on the same physical flag.

### Vote on an imprint

Make an original design by hand and save it. In Club goods open Group mark, name it and use contrasting inks. Confirm your group's original work and vote. Apply the mark, check that the order still needs separate approval and print three. Reload the delivered lot. Inspect the approved signature and the undisturbed club record.

### Pause a tutorial beside a live draft

Leave a locked workbench drawing unsaved. Pause the first banner at Text, go to the menu and choose a different practice module. Make another independent drawing, exit and resume. Continue the live campaign, recover the original and save it. Only this last drawing should enter the live design register.

### Sound and shortcuts

Remap workspace keys in Screen and sound. Try all eight, disable them and use the sidebar, then cancel a further change. With the stand playing, lower music to zero. Check the printed beat, crowd and independent controls. Restore music and reopen the same paid fixture with reduced effects.

### Long names and window focus

Use the longest allowed imprint, raise the content scale to 125%, vote, order and reload. Tab to a chapter, resize the window and switch chapters by keyboard.

### Follow the monthly press

Start the papers from Records, advance five weeks, compare the scores and opinions. Unfollow the club, pass four weeks, save and reload. Check the digest, then open both monthly club editions and compare July against the original archive.

### Newsstand

Follow and unfollow the club. The monthly count and its list of titles should change immediately and stay in sync after a reload. Open the paper in winter and look for the autumn issues in the digest.

### Follow a byline

Open the papers and enable public contributions. Publish a supporter report, share it, answer a reader and clarify the original before month end. Find the fan paper. Check the original plus clarification and expand the correspondence. A privately circulated report must stay private.

### Compare the back issues

Open the papers, follow a transfer on July 2, open the national issue in August and read the investigation. Compare September and go back to the July ruling after reloading. The separate international licence should still be unconfirmed.

### Verify the federation file

After reading the first monthly inquiry, submit a licensing request from the rules page. Compare the next issue with the original. Each dated source should open its own record.

### Print a periodical

Share an article in your personal career. After a reader replies, name a periodical, select a beat and choose the reader's column. Compare opening dates and break-even counts before paying. Reload on the opening day. Read the order and return to the original. Try a second article on a later issue.

### Read a disputed reprint

Start the papers, accept public posts, and organize an incomplete display. Publish a supporter report. Leave the letter open in one career and clarify it in the other. Compare the first recommended paper, the local rating and the actual turnout. Follow the evidence back to the archive.

### Plan a second cut

Hover over copy, then focus remove with the mouse still. Read the estimate before duplicating a layer, pin its neighbour, try to move past it and inspect the reason. Unpin, remove and undo. Compare the estimate to the order page before paying.

### Compare articles

Once two monthly issues have appeared, choose an earlier report covered elsewhere. Read the other editor in the right column, open that issue and return. Confirm the date, score and subscription status. Then open the supporting record.

### Another place to meet

Rent and fit out North Stand's room. In Aida's personal career, open the print table. Visit Elena today in the station cafe or wait. In a separate career as Elena, filter to printing and inspect the first date after refitting. Compare both receipts and times after reload.

### Follow the local calendar

Start as Aida and return to group mode. Select Moscow on the map and open personal meetings. Search for Orlov, an unknown name and White Borough. Clear the query, hide unavailable dates, then attend once. Reload and verify the receipt. Kazan should have no link to Moscow meetings.

### Try a different printer

Publish a match report and compare an eight-copy run on Saturday with Sunday. Visit the print table in another career and try the following Friday. Collect a paid run before returning, then compare access after an early closure. Check the original receipt and supplier till on the first of a new month.

### Follow the notice board

During the refit, open the notice on the meeting photograph. Choose the next print date or the other host. After attending, reload, open the next date for that place, and follow the older meeting. Compare it with the original host and payment.

### Follow the club counter

As Aida, select North Stand and choose the club shop in City. Attend July 7. Follow the club transfer in group mode. Return to the personal shop on July 14, open the board and inspect July 21. Advance to that date separately and attend. After loading, follow the previous operator back to the first meeting and verify the two independent receipts.

### Edit and join

Use Aida’s profile. Fill personal details, publish a location and keep the practice private. Change a single opinion from private to public. Load and go to the print table. Join the one shift and verify that the journal keeps the same three revisions and a single charge.

### Offer two shirts

As Nikita visit the July 10 and July 24 games. Buy a replica from each admission and request both register checks. Sell July 18, then examine the second offer on July 29. Compare price and net, cancel once and then accept. Load, inspect the former owner and open the two dealer receipts.

### Follow the club print

In a Várzea start try Banco Comprido, then Margem de Lá. Open the print-table notice and choose training. Check the different grounds, dates and drawings. Return via the activity filter and interview the actual participants.

### Compare an item

Open a replica after buying the player issue. In the personal shelf, filter to unconfirmed pieces and compare against the player issue. Inspect number, cost, condition and proof. Close and reopen the same item from the filtered list. A dealer sale removes it from comparisons.

### Follow the gift

Donate a used ticket. In group mode fit the room, display the accession, find it in HQ and reload. Return it, repeat the placement, then move it to the exhibition. Open the two pages of earlier moves. Reopen a return receipt and verify the same object is selected on return.

### Make and trace a poster

Use a saved drawing. Open goods and choose a wall poster. Compare standard A3 and larger A2. Review six A3 sheets, cancel, then reopen and pay 29. Load the next day after two deliveries by serial, wait for the other four sheets and open the project and receipt.

### Verify collection custody

Inspect a private ticket under My collection. Donate it to the museum, switch to the organization and open Objects and print stock in the register. Match the serial and fixture and verify that the donor no longer holds the ticket. Filter a completed poster batch, inspect the run and confirm that browsing leaves quantities and cash unchanged.

### Follow the original programme

Visit Passport → Programme fair after a match. Compare Wednesday and Saturday, cancel a purchase and check cash, then buy. Wait for another match and exchange the copy. Follow the receipt in My path and verify that the old copy is unavailable. In a separate career select Family after a family visit and a home match. Spend time with family four weeks later, accept the bequest and reopen it in My collection.

### Away purchases

Buy a programme before a trip. On the away match date inspect the copy. A gift must be unavailable. Try again after returning. An old purchase should remain attached to its original fixture.

### Meet someone through your work

On two different days volunteer or collect programmes from two fixtures. In My path, try a suggestion and record it only if you like it. On a later free day choose a local contact and spend two hours together. Open the meeting in the record and follow both source dates. Save, load and choose a different ambition. Earlier work should still be there.

### Choose what appears in the membership book

Record two languages, complete a volunteer shift, open Profile → Visibility, then choose just one language and the volunteering field. Apply changes and save. Load, compare with My views, clear the two choices, apply and save again. Check both private languages and the original shift are still available after loading.

### Read a biography in date order

In My path open Biography, choose the year of a visit, then check the club, home and age alongside the ticket. Home and End take you to the first and last entries in that filter. Use Back to goals to return to the newest-first view. For the long pointer route add `--second-page` to `career_path_route.gd`.

### Record a campaign portrait

Choose a portrait in Profile. When the character already has a device-specific selector, switch to campaign mode first. Select an illustration and save. Choose a second one, save and load. In My path → Biography, revisit the first receipt and the opening entry. Restore to leave the choice in the archive and use the earlier device setting.

### Read or correct an earlier home

In Profile → In my own words expand Before the career. Country of origin is optional. Add homes from oldest to newest, leaving unknown years blank between ranges. Record the description. Check Visibility and then My path → Biography. The actual address and private earlier homes should remain distinct.

### Start with your own particulars

Choose a supporter and open Personal details and first goal. Leave the form closed for the classic start. A public signature requires a nickname. Preview a work arrangement and a portrait, then start. Confirm the chosen goal, private name and signature in My path. Correct a private name later under Profile → In my own words → Before the career.

### Read the evidence for standing

Volunteer on four different days without taking office. Open My Story, expand recognition, pick the oldest shift and open its original entry. Check that the annual cap still allows inspecting every shift. Visit a match and connect a scrapbook entry to its dated witness.

### Follow two versions of one life

Compare the two handover routes. Inspect age, club, name and photograph in the opening and closing entries. Check the first trainees and the actual successor. Save a week later and reopen. A private profile change should have no impact on the seasonal organization ledger.

### Archive an order

Compare a shirt and a sticker on one drawing. Change size and check quantity constraints before signing. Let the printer deliver one day, reload, finish the order and inspect the stock register. From a serial return to the original drawing revision. A printed shirt must not claim any player's match provenance.

### Price a batch

Produce six shirts, go to finished stock and open Local shop. Compare the three prices and change the quantity. Review the date and expected range, sign and load the campaign again. After seven days follow the proceeds to the cashbook. On another run withdraw early and check rent and the return of unsold copies.

### Follow the first copy

Approve three patches as a limited run. Switch to a member and reserve before delivery. Load, cancel or let the first batch arrive. Compare both ledgers and the private diary. Check that the signed quantity stays fixed. Repeat with a standard run and renew the order from stock with a fresh signature.

### Timed shop reduction

Sign a premium shop contract, advance one day, reduce the price, then save and load. Inspect both prices on the receipt after settlement. Repeat with a withdrawal and verify the rent remains paid.

### Try a kiosk

Attend a match. Develop a display photo before publishing. Share the signed report with the picture and advance one day. Compare the studio at home with a kiosk, including hours and sales needed to recover costs. Open a second release in the same line and compare the equipment cost with a move.

### Transfer a stall

Use the co-op to print eight copies at 3. After the first sales, look for a same-end reader offer. Compare remaining stock and prepaid period against closing early. Sign, reload, advance one week and compare the two receipts. The original owner cannot withdraw again.

### Compare an unbranded sample

Open a new goods order. Toggle Plain sample, then return to the private proof. Edit the lettering and repeat. Compare size, shape and caption. Approval is still required to order the actual private proof.

### Follow the exchange receipts

Arrange a Breakwater visit in the expanded world. Compare the agreement with the rail booking. Attend or cancel, reload and open the two dated archive links from the exchange register. Switch to the other organisation to verify that its record does not reproduce the organiser’s private cash book.

### Try a post-match invitation

Arrange an international visit, pay for travel and open the exchange register. Choose a story table or the cup. Change to the invited organisation. Compare declining with a home booking and an acceptance. After matchday check the two groups’ records and return pricing.

### Festival honours

Complete the exchange with two booked sides. Open Records → Honours → International, choose the cup entry and follow its citation. Verify the pair score. Repeat with a declined invitation. Advance through 1 January before comparing winners.

### After the hearing

Choose Northport, enrol in the lease hearing and book the visiting pair. Run the cup and leave the outstanding 20 unpaid. After the hearing, follow the cup citation in International honours. Compare the original participants with a funded replay.

### Two-colour print duel

Book a cross-border trip and select a cut in the receipt register before paying for the press. Take the other side and book its match, then submit a different cut. Compare both prints after the match. In Aida's annual contribution follow the passport stamp. Check the winning scope in January. Try the host edition with more ink or decline the invitation.

### Two different return visits

As Aida, print checks against a wedge. Follow your stamp from My contribution. On the following day open the yearbook again and learn or teach the other printer. Check the three hours, health and private receipt. Reverse the venue and compare which contestant benefits on the second visit.

### After-match roles

As Aida, open Work and match after a group books a festival. Open the dated invitation, prepare, decline or withdraw. Play the match with both sides booked. Compare who took the role against both passenger lists. Leave the counterpart unbooked to check a match-only outcome.

### Across the missing year

Open the 2031 exchange register. Look at the 2027 host and 2028 refusal. In the 2031 entry compare Previous edition and Last completed meeting. The 2027 national award must link to the receiving stand's edition.

### V281 · After the print contest

Book Breakwater by rail, reserve the room and switch to the other group. Try refusing or paying for a banner and accepting. In another campaign cancel the train. Play through the fixture, save and load. Open the match programme, read both counts, follow hire to the 18 debit, return to the match, open the closing report and check the same net again.

### V282 · Under load

Use the paid club print route on a live viewport. Replay at full detail, tighten the trace deadline and confirm the same grip coordinates, audience and receipt. Afterward the archived print should regain the requested detail. Compare the three normal runs and matched pressure run with phase8_verify_replay_budget.py.

### V283 · Both ends of the final

Play a neutral final to the end of the week. Inspect the new top tier. Switch groups, open the bracket and the visiting end, then select the last scene of each review. Only the promoted side should celebrate. A 0–0 shootout should have no goals in the replay.

### V284 · The next home chant

Perform in unison, then book the next home match. Open rehearsal from its ticket, inspect the pair and compare the price. Return to unison or pay for the pair. Save and advance past the date. Compare the performance, the original match, the exact cost and who sang.

### V285 · Listen to the apprentice

In the Council portrait register, open the independent learner after one paid appearance. Ask to compare notes or hand over the review. Check who actually travelled and which direction trust changed. Follow the private source, reload and play the second paid match.

### Two matches in one issue

Meet the reader before each shared match, reply on time and co-sign both passport pages three or more weeks apart. Reopen Work and match on the following day. Compare doing the edit yourself with asking the reader. Reload, follow both links in My path and compare the time spent and the editor credit. Check that the next day does not sell or offer the same originals again.

### Independent local outings

In the September 2026 Nikita fixture, open My town on the first. Advance one week, compare the roll call to the original announcement, save and reload. Advance one day and meet the contributor. Check the two hours in the diary and reload. In the alternate fixture two residents moved away. No meeting or follow-up should be credited.

### After leaving a group

On Work and match compare a former teammate who met you twice, a colleague who remembers your workshop shift and a reader whose letter was never delivered. Reload and follow the response to its source. In Northport compare switching clubs before or after speaking to the colleague. A club change must never appear in the old group's message.

### Returning hosts

Open Workshop and the programme in the January 2036 fixture. Compare the host named for an evening of stories with the proposed organizer of the food drive or cup. Pay once, reload the pending booking, advance a week and check both the collectible and the original transaction. Inactive hosts cannot earn joint credit.

### What changed between us?

In My path open a co-edited issue, then Our history. Check the editor and each source. Compare neutral and unknown cases. Reading must never generate a meeting or reveal the other side’s hidden trust.

### An independent start

Choose a supporter route. Check the actual person, group, known contacts and proposed job. Change the suggested aim, start, reload and open the first personal entry in My path. Compare with free choice. Try Yuri’s paid commission or Nikita’s home ticket and two volunteer days a week apart without joining.

### First day back

Teach from a ticket or two weeks of service during a break. Return after at least a week. Compare the workshop choices before taking a shift. Check hours, fatigue, the current leader and the saved record. Repeat after already meeting the pupil that day.

### Petition a parent group

Choose Vera. Ask Aida to vouch for the application. After admission, work a shift. On the next day open Local branch and compare obligations. Check which wallet was charged, who leads and what happened to the parent roster after reloading.

### Follow-up after a departure

Meet the same person twice on different dates, work a shift and leave. Compare the next morning with the eighth day. Try opting out of public credit. Reopen the personal record after loading. Check a transfer separately with and without a recent service reference.

### Paid work from a portfolio

Complete two local sports classes on separate dates. On the next day compare the sports hall, counter and library on Work and match. Sign, reload and follow the four paydays. Check the original session dates in the personal archive and verify that the same activities cannot renew the job.

### An introduction in town

Meet one of the residents, then call before the advertised meeting. Read the words and source separately from the roll. Compare with a changed residence. Only a later conversation should create a record of meeting the requested contributor.

### Work on the day of a photo walk

Open My Town on 1 September 2026. Compare the same notice a week later, reload and advance one day. Try meeting someone who was working. After a later trip check who was able to participate in October. Group cash must stay independent of these shifts.

### Two active calendars

Load the one-year Dresden samples. Switch between membership and town, advance a week and reload. Confirm the same person, previous appointments and paid visits. Switch the followed organization in group mode and check which country gets the monthly digest.

### Two different successors

Open the democratic and support saves from TERRACE_QA_VACANCY_OUT. Compare the group register on 10 and 11 July. The same two candidates stand in each case. Read the actual holder and the count. Compare the council tie and weighted vacancy. Review the outgoing member's veteran status.

### Follow the second job

Read the group register on 7 November. Check that the job is booked. Advance to 8 November, save and reload. The same worker can finish locally or lose the shift after a move. Compare the next call and keep payment private.

### A first birthday

Found the Kalinovka branch and select it. In the last month of its first year, open Council → Group register → Charter. Compare expected volunteers and cost. Pay once and save. Load before the event, withdraw helpers or keep the roster, then open the report on the chosen date. Revisit in year five.

### Follow the edition

Open the charter in the month before the anniversary. Choose the twenty-copy issue, write your own title and account, pay and reload before the event. Keep the organizer or stand them down. Compare the outcome and open the issue. Repeat with a drawing, revise it after booking, and check the first print. A later birthday can display the object from a past gathering.

### Follow the founding party

From Cash and archive open the index, then Timeline. Pick a person, group, club or city. Select the anniversary presentation and enter 2027-07-01..2027-07-01. Compare against a June cutoff. Reset, follow the editor, reverse chronology, visit Council and return.

### Find a teacher

Open Cash and archive → Honours → Members only. Choose a volume and a contributor in People in our history. Follow an actual source. Compare the 2061 volume with October 2067 after teaching or declining. Check the original group record and the absence of the private roll on public pages.

### Follow two accounts

After a paid home match, wait one week. In the archive open the attendance report. Record a private memory, then choose another speaker and a different reading the next day. Check the original after saving. In a long career look for a retired contributor with earlier attendance and verify their roster status remains unchanged.

### Temporary print

Open a personal match negative, review the byline and last display date and consent to a copy. Switch to the photographed group and search for Print on loan. Recall in personal mode, save, reopen and check that the original remains personal and the group has only the receipt.

### Follow the old group

At the port, search New club registration and open Original group. Return to the registration and follow a second claimant. In a separated branch use Before independence. In a dissolved association open Assembly minutes before and after reconvening. Compare the old record and treasury.

### Restore the gate

Win protection by returning with the witness and another display. Open the venue decision under World. Compare opening dates with the anniversary window and commission work. Reload, advance, compare the cost of the new issue and follow both prints to their real matches.

### Archive a season

Choose a past year in Yearbook. Open the season album, select a cover, file it and reload. Open the archived issue and follow Source record. Repeat with the separate charter anniversary. In a photographer's personal annual review check the private image. Switch to the group and compare the public design.

### Trace an object

Use Object in the archive and select a donated ticket. Follow the three dated records, then use Fixture to find the original game. In a long career type a date and a club fragment and press Enter.

### Public and internal sources

Follow an old performance in the current paper and open the old clipping. A dated cutting cannot acquire this month’s material. Check the original ground on the map and return to the private gate work from headquarters. Open the celebration report and a dated teaching source from an older member's biography.

### V312 · Two winning seasons

Use the regional honours fixture with the inland pyramid. Open the 2027 district and follow both club and peer clippings. In reliability compare the international field with the regional title. Open the previous title and verify its original 2026 evidence. Check that the Hamburg start offers a national scope without a duplicate.

### V313 · Follow the seat

Open the 2026 group yearbook in both movement fixtures. Select the departure and open its original record. Check expulsion in the first case, former member in the second and no personal reason on either page.

### V314 · A closed year

In the annual wallet fixture select 2026 and compare against 2027. Follow wages and the ticket to their own cashbook lines. Reopen the year and check the change of schedule, shared time, attended game and published article against their dated entries. Return to group mode and confirm that private payments and film disappear.

### V315 · Add a league

Open the Aldern copy. Rename its competition. Try adding Aldern a second time and check the draft. Select Soltria, add it and launch. Verify both local schedules, original founding title, cash and unchanged source files.

### V316 · First edition

Set both titles and choose the artist of a numbered end. Complete a round and read the local newspaper from that country. After a later round open the first one again and follow a score into the archive.

### V317 · Same opening, different campaign

Test identical starts with intake and automatic bookings on and off. Compare 2026, 2027 and 2028 with a two-season gathering interval. Check that the player can still buy a place, the result settles on time and the next season opens.

### Choosing what the group can read

Enter two citizenships in Profile and signature and two cultures in In my own words. Open Visibility, mark one of each and apply. Save and reload, compare My views with the book, revoke both, save and reload again. All original terms should remain editable in private.

### Profile at the time

Save personal particulars, start their history and enter a public view. Replace the citizenships and make the view private. Reload and select earlier and later records in My path → Biography. The earlier page should retain its original list and open view. Pause, edit and restart. During the gap there is no dated citizenship claim.

### Testing voluntary representation

Start as Aida. In My views choose community ownership, a firm favourable position, medium importance and open disclosure. Explicitly turn on voting, record and save. In group mode follow the club transfer. Three days later inspect the full offer. Compare a position for private ownership and a character with no instruction. Review the rolls and check both accounts.

### Work through a disagreement

As Nikita, record strong opposition to club independence at medium importance. Attend the first Wednesday print table and help. Read the host’s open position. Compare a moderate-confidence career with a high-confidence one. After revising, save and inspect My path. The earlier view and shared work remain, the new position stays private.

### Read a declaration

Open the Customs House Stand register after the neutrality vote. Compare a dissenting speaker, a member who favoured the decision and a person without a declaration. Follow the dated minutes. A current private position must remain undisclosed.

### Read the private name in both languages

Under In my own words expand Names and earlier homes. Fill a given name, family name and both spellings, then choose family-first order. In Biography compare the first and most recent entries. The public book and club records must still use only authorized details.

### Earlier homes and away days

Visit the first home match in a new Vera career. Add two earlier addresses in Profile, including Saint Petersburg, Russia. In Passport choose the second address when recording a club memory. Spend the return game at home. Check that the host becomes optional and the away end stays blank. Buy the later trip and revisit both earlier sources after reloading.

### A signature is a separate choice

Use the workshop to open the saved Landing drawing, review the proposal and ask for a programme note. Compare the three disclosure profiles. Check the named response, payment availability, minutes and order count after reopening the campaign.

### The stand after a match

Read the current rule, opinions and display history in Council → Minutes. Compare an actual signed campaign with the programme after a rejected appeal, then check the neutral group. Open the dated exhibition source. Pay attention to who showed up and to existing trust between people who disagreed.

### Two evenings, then a second vote

Compare keeping the group dormant and supporting the pair under the same treasury. Open the previous meeting, reload and fund the next story evening. Return to the council after the review window opens. Check the original minute and the individual holdout before booking a group trip.

### A minority returns

Start the request slot, open the agenda in personal duties, and compare the ordinary motion with filing together. Let discussion run for a week. Vote for individual hearings and compare both results. Reopen Council → Minutes in group mode and follow the link to the original decision.

### Same club, different decisions

Open the chooser on Red Stars. Compare North Stand Collective and Railway Terrace Group, press Escape, then use the keys to switch. Confirm the other rule, save and reload. An order without attendance must never appear as an earlier visit.

### P8-510 and P8-516 · Member priorities

Compare the seven application files in both languages under a neutrality rule. Open Nikita with and without a public position. Nominate him in both, save and reload. Replay the 2027 eve with a close and a clear sponsor lead. Compare the 2031 seat review at 19 and 20 trust. A private ballot may defeat its projection. An identical ordinary home banner must have identical cost and turnout irrespective of declared campaigning preference.

### P8-517 · Work together without adopting the other charter

From the same-club save select a home match, partner and flags. Compare the rules above the payment slip with the receipt after reload. In the signed-appeal test select the neutral guest. Ask once, check zero debits, price the joint flags without committing, then confirm. The refusal remains in the book. Each group pays once.

### P8-519 and P8-520 · Read an old rule

Open the July council minutes for a group that put its name to an appeal. Follow the proposed question back to the vote. Read the August showing, compare a direct reissue and a negotiated compromise and reload. On a second save check a leadership settlement, the dated partner receipt and its two contributions. Repeat a year later to separate the standing record from the permanent archive.

### P8-518 · Across two desks

Open the world exchange after a civic appeal at the Customs House ground. Approach The Lockkeepers and compare two readers asking for separate titles with a separate case where the group itself requires neutrality. Keep both readings. Repeat with readers who know the other editorial desk and with private views. Check the original issue after a week, after reloading and after another print.

### Resign after a lost vote

On the day after a stand vote, open Group and people. Compare the private reasons after supporting and opposing the decision. Stay or choose the dispute and leave. Verify the decision in the group and the personal reason only in the private diary after reopening.

### Follow the split

Open Council → Branches. Compare a matched charter with a conflicting one, then try a refused local banner request. Choose what to do with the remaining 200. Vote and reload. Open the settlement, then follow the founding minutes and the local cloth. Check the other group retains its own original.

### Resolve a disputed grant

In Council → Branches, host an open meeting after a contested separation. Propose a joint display, wait for the fixture and return the next day. Check both settlement choices. If the founding group hosted instead it can demand full restitution. Compare the receipt and remaining balance, then follow the meeting and the original objection after resuming.

### Read the earlier citizenships

Use the two dates from CitizenshipReferences. Visit Profile, then My path and the chronological view. Select the first private filing and unfold its details. Compare the earlier national mark with both the current one and the privately preferred historic motif. No edits are needed.

### Source-drawn marks

Hide samples and inspect the Old quay record, then enable samples and repeat. Check that the meaning, source review date, edition, venue warning and commercial hold stay visible. Apply the design privately, reload and verify that changing display settings does not change the selected artwork.

### Two clubs, two tables

Open Volta and publish a parallel transcript. In a separate career in Belgrade, share a proof and check who has volunteered a text before paying. Reload each career and inspect the reader credits and the saved languages. The editor's own words and consent remain separate from the hosts.

### Historical sources at the print table

Visit the Bilbao table and compare the year in the account with the date of the retrospective. In Belfast inspect the citations for the museum. In Salvador check that the fictional ramp belongs to the participants’ own account. Save the selected edition and verify both testimony and payments after reload.

### Compare an evening with the archive

Open Council → Charter and roll → Local history and story evenings. Compare the dates, readers, predicted stories and cost. Open a proposal and leave without paying. Reopen, book, advance beyond the event and reload. Check the original programme, last date and actual outcome in the same section.

### Establish a group

Start in Gomel and deliver a home banner twice on different matchdays. Bring at least two people each time, including a returning supporter. Open Council → charter and roll after each reload. Compare the original entry with the dated activity line. Check that paying in advance alone leaves the group new.

### Try a first shift

Open Brest, Minsk, Novopolotsk or the founded Berlin reading room. Choose the corresponding opening in Personal career and open Group and people. Meet the proposed partner, save, and advance a day. Compare a solo shift and a joint shift on separate copies. Check health, hours, the private receipt, and the original attendance decision.

### Try the Berlin invitation

Finish all three letters. In Novopolotsk open the roll and book a programme exchange. Compare the same meeting with and without a shortfall grant. Switch to Berlin and accept or decline. Reload on the printed meeting date. Check both ledgers, the visit report and the original letters. A football stamp must never be issued for the visit.

### Follow the train invoice

After an association announces a league-wide extension, open World → club rules. Compare registering the two eligible supporters for 16 with opening the previously paid train and reclaiming 45 before the deadline. The original 90 payment must remain in both cases. Continue through matchday on the first path and compare attendance with the unregistered control.

### Follow the entry rule

Open World → Rules. Check the effect of a gate report before submitting it. Expand Entry rules and choose an older decision. Open the consultation and compare its date with adoption and implementation. Follow the earlier rule for a replacement. A pending ruling should have no implementation link.

### Return after repeal

In World → Rules read the prior boycott. Compare the next home roster before paying, after booking and after the evening has happened. Repeat after the earlier witness leaves. Hosting an evening with just the two former boycotters should not bring either back. Invite the new supporter and compare two completed evenings.

### Permit notice

Start a civic campaign with Partnership and seed 34. On 1 October 2026 open World → Exchanges and check the link to the change effective 8 October. Arrange a visit. Save a copy. Try the rail order on 6 October, then compare the same trip without a booking through 7 October. Check the attendance record after 11 October.

### Check a displaced home game

In the Interrupted opening try Mill Yard with the town allocation and with a paid share. Open Northport's draft. Compare foil and light paper. A refused design can still be revised. In Matchday try flags with either one or two places, then check the recorded crew after the fixture.

### Speak for a seated cooperative

Open a consultation under a public mandate after a paid voluntary boycott. Inspect the mandate and seat. File once and follow all three dated links after reloading. Compare seed 189 with abstention on the same day. Check the different review years.

### Follow a stranded exchange

At World → Exchanges compare the fare refund with the review deadline. Apply on 13 July or 14 July in seed 34 after the 4 July handover. On the 15th check actual attendance. After restoration open the decision, paid filing and transfer. Compare a voluntary withdrawal and an unpaid national fixture.

### Return to the print table after a fee waiver

On 7 October read the announced terms. Wait a day to see the July visit reopen the table. Compare housing plus one evening with two, leave the opportunity to expire or repeat with an unused rail booking. Follow the dated invitation back to both sources.

### Find both sides of the agreement

In the archive open the chronology and choose Country. Compare both domestic reports on 2026-10-01, then keep the date and switch to Two Coasts. Select the printmaker's return and move the end of the range from 18 to 19 November. Clear the filters.

### Tune the fictional world

Choose Civic Life and compare rare reforms with high volatility against frequent reforms with low volatility. On 7 October reopen both reports. Return to the default preset and verify earlier results. Open a 2076 generation save, study and compare the two accounts.

### Read a ruling together

After two boycotts in seed 18, compare the press on July 29 and July 30, 2027. In World → Club rules after the new intake joins, pay for the reading. Save after advancing a week. Check attendance and confirm no early opening. On August 13 book a follow-up and compare the September home attendance with an ordinary evening and with the only newcomer leaving.

### Follow the July trip through October

Open World → Exchange → Two Coasts on October 8. Inspect the latest group report. Compare the invitation, booked train, clearance, original application and transfer. Open the two payments and return through their exact source documents. Contrast July 15 with July 16 clearance.

### Follow the September evening

Load September 24 with the fanzine and home plan in seed 99. In World → Chronicle check both countries. Book the evening for 35, advance seven days, save and reload. Open the dated local receipts. In 2051 jump back one cabinet, forward to the successor and back to the opening issue. Its association source must still be the original hearing's ruling.

### Compare the paid and missed crossing

With the October 10 save open World → Exchange → Two Coasts. Check the credited pair and dated letter count. Use correspondence to inspect the failed trip. Choose two separate copies. Save, advance a week and reload. The two desks should be friends, the earlier issue still records one reading, and no visit was added. Compare with the honoured paid train.

### Compare a suspension with an existing order

In Two Coasts use the suspended start and seed 56. Inspect the October 7 sources and check that October 8 permits a new purchase. In the permit opening with seed 15 reserve before October 1. Check that the existing journey still works after the announcement, while new applications show the restriction.

### Try the local shop during a club exchange

Open Workshop → Club goods → Orders → Shop in the October 9 case. Enable the listing, compare rent and range, sign, then advance one week and reload. Open the dated terms from the paid receipt. Compare the same stock without home coordinators and try the earlier permit period.

### Port mandate

Carry an approved signed revision with a holder of the original display. Revisit Puerto Calandra on the fifth anniversary of football recognition. Read the ruling and open the earlier decision. Check the original and the revised deadlines before and after the next fortnight. Compare the next five-year decision after repeating or skipping the amended display.

### Read the port album

Open the ruling in Puerto Calandra and follow the match to the paper and album. Compare the filing with the later qualifying display. Check that the old year shows the two capes while the later date has the open bay. A crew without paid attendance cannot open an invented ticket.

### Ferrybank Park

Allow the late Harbour Cup restart. As the Northport assembly, buy the group train to Ferrybank before the first score. Open exchanges on 2 September and compare retaining the weekday with moving to Saturday. Reopen the original timetable, compare the rail paper, cancel on the fifteenth or ride, and check the final score and attendance.

### Liv’s application

After the loaned programme has been taught, inspect Liv’s career application and enter a personal career. Open Profile → In my own words. Choose one place or both. Pick a team independently and revisit after loading. Check personal savings, family support and the dated result.

### Millhaven after the lesson

Hold the readers' evening with Liv and an earlier reader. Save before printing. Try either column. Compare pending and admitted applicants at an open evening ten days later. Repeat with a collection. Check the original cup result, the restricted application and the branch cash after loading.

### Atlas and long careers

Load a decade or century run. Open World, Groups, Moscow. Compare new adults with recorded moves. Choose 2026 and the worker's home town. Verify a repeat save preserves the archive. Disable future intake and confirm old contacts remain available manually.

### Two clubs on the quay

Play Milica at Šest Lukova or Ivan at Crveni Tramvaj. Compare the 8 and 15 July personal offers. Pause before advancing. Check the ticket book after both dates. In group mode on 5 July submit the same design to the folding desk and the ribbon desk. Confirm only the latter can take money.

### A meeting outside the football circle

Use both Tri mola tickets at seed 99. In the first ticket book choose a supporter from the other club. Spend two hours exchanging programmes. After the second date take the joint shift. Reload and verify the diary, clubs, time and the missing duplicate offer.

### Following at a distance

After a secondary away trip, keep the comparison appointment. The following day send notes from the passport. Pause the secondary club and save. Reload, advance to its next match against a third side and read the private reply. Trace the letter and meeting. Compare with waiting longer than 14 days to send.

### Choose a section to preserve

After two different home designs on different dates, visit the world rules desk. Compare the first witnesses, switch the petition to centre and check the gate conditions. With two repeated lower prints, revise the design, move, then price the earlier edition. Open the sections drawer before and after the return. Select Wharf Park and inspect the date, crew and artwork.

### Walk or take the shuttle

Use the first transferred Friday ticket. With three free hours the walk will not fit. If tired, rest the day before. Compare the bus debit with pass ownership. Arrange a half-time meeting on a separate run with four hours, walk and compare with a supporter from the old gallery.

### The first match at the new ground

After the farewell, open the placement discussion in world rules. Request the gallery after a repeat, and compare with a request after no repeat. From the same repeated display request the ramp instead. Check the artwork quote before moving a copy. Open the venue ruling and the actual date of the new match.

### The last step-free place

Reserve the opening gallery trial, book a paid home group plan and take its step-free exchange. Return to the transferred pass and apply to wait. Try releasing the group place, keeping it or choosing the gallery before release. Check the original pass and exactly one entry on matchday.

### V374 · Organise one evening

Open Workshop → Events and collection and reserve a local story evening for July 5. Try artwork and photography. Check both receipts and look at the same names after July 5. Reduce the active roster below two before the event on a second run. Expenses stay, delivered work does not. Look for an unwilling volunteer after a missed shift.

### V375 · The first photograph

Keep Aida on photography over three staffed evenings spanning a year. In the members' yearbook, select Aida and open her earliest entry. After a private meeting with her and a week of trust, check the personal lesson offer with Mikhail and inspect that year's entry after training.

### V376 · Ask the sponsor later

In the council, nominate a candidate whose sponsor has a three-hour assignment due within the week. Check the stated reason, wait for that date and ask again. In the member register compare the last shift of a person working alone with someone who has a trusted partner.

### V377 · Opening registers

Open campaign settings and choose Stand stories. Try the Berlin grant, then the drummers on 64. Reserve a local evening and reload. Look up the initial figures in the group archive after the treasury changes.

### V378 · Continuation

In 2036 check the 2026 register. Open the council and match calendar, then the museum, world, books and workshop. Book a new date and verify the same payment and event after reload.

### Two seasons

In a Stand Stories campaign, open headquarters and start the question above the room. Finish a first date before the end of June. After July 1 complete the return condition. Click a date to read its source and file both together. A pause does not move the deadline. The personal path has a separate offer after you choose an interest such as volunteering. Do real work in both seasons. Your group cannot read your private file.

### Budget planning after three seasons

As Tidegate or the Drummers, check the budget before the first of a month. While ordinary reserves cover the work and the buffer, members stop paying. Operating costs still fall due. Compare the next bill with the balance after a trip and use the two reserve levels to judge when collections will restart.

### Restricted food collection

Open the audit page in Records. Collect for food only. In the workshop programme, try a story evening and a tournament. Neither can use this fund. Switch to the food drive and select Food drives only. Verify its balance in Records. A second collection may have to wait for the next eligible date or use of the existing balance.

### Follow the season’s records

In Records, open the season book and choose Review the group’s season. Select the earlier period. Pick a line under people, matches, finished work or cash, then open its source. A ticket order is spending now. A visit appears only after attendance. Restricted expenses are visible in their own accounts.

### Find two volunteers

Workshop → Events and collection. Select an open reading with only two members, then find two volunteers. Compare the smaller room, date, two names and costs. Confirm the pair, save, reopen and advance. With two earlier meetings booked, check that a new tournament moves to a free day. Only the event fee can use an eligible appeal.

### Compare the same part of two seasons

Cash and archive → season book → group review. Pick a year after the first. Compare with the prior period. Check both dates before interpreting figures, then return to the sources. A receipt can predate the work. Look for visits after travel and for volunteer hours only after delivery.

### Follow the final round

In the lower division staff a story evening before the final round. After promotion seek the same photographer within 28 days. Compare ordinary and expanded materials. After relegation the equivalent opportunity needs a previous delivery shift. Check the ruling and earlier work from the completed event.

### Work from the result sheet

Personal career → Work and match → an away date within 28 days. Choose a match brief. After the match find it in My story → Life. Complete two different games, wait until the following day and look for the copy desk job. A placement or an existing contract can delay the start.

### Follow first visits

My story → choose the new ground goal → Passport. Open the suggested ticket and review the actual cost. Saving a reservation leaves the counter alone. Visit, then select an earlier ground and open its original stamp. A visit while the goal is inactive cannot be earned again.

### Pay for an extra night or return the ticket

After entering the first match of a linked trip, open the second paid fixture in the personal career. Compare the hours on the two dates and the price of a non-refundable room. Move the journey home, save and reload. The return date should appear once. Surrendering the second ticket keeps the room and return travel. Play through the date and compare actual passport stamps with the private match journal.

### Two guaranteed places or one more on the waiting list

On a domestic rail trip with two eligible people or two open group places, compare Train for two with the ordinary block. Check the per-person price and the cost to the group. In the block case, observe which group has priority if the private ticket expires unsold. Play through the match, inspect the passport entries and try a cancellation from the original save.

### Vote on extra interviews

Book a stand story evening with two volunteers. In the event archive read who is deciding and compare support for one or two interviews. A tie or missing quorum prevents payment. Check the original minutes after reloading. Play through the event and open the interview report. In a cooperative try the same action after its representative has actually been seated.

### Respond to an objection

On a story evening with a recent disputed stand rule, compare the same volunteer on artwork and photography. Give the organiser the artwork, settle the day, then reopen the shift report. The linked vote should be the one that governed this assignment. Compare an evening with the photography shift alone.

### Two crews at one meeting

Schedule two local evenings and two food drives. Give each pair at least seven days between shifts. After the second drive, assign the evening volunteers again. Read both requests before voting. Compare the next evening and follow the first shift back to the archive on a retained copy.

### Try a second application

In the recurring league, nominate two people. Let a club fixture pass without a booking. Attend the next home match with the group, admit one candidate and reopen the other. When a regular has missed two paid trips in the previous season, compare a real return visit with asking the leader for a waiver on a copy.

### Find someone to vouch

In a group with more than four possible sponsors, select a pending application. Search a surname and inspect the known tie before asking. Check the same signer after a refusal, then use a different name. The two responses belong to the same application.

### Two stands at the same club competing for a member

In Kalinovka, advance from 8 to 9 July 2027 on the controlled competition fixture. Save and reopen before the next day. Inspect the two inviting groups separately. Only the group that filed the application should see the eventual admission link.

### Follow two invitations back to their hosts

From Council → Applications in a long North or Railway campaign, follow either meeting date under the last invitation. Check the host, newcomer and fixture against the other date. Search the archive for Matchday duty or New responsibility to follow actual work. The initial conversation alone earns neither attendance nor a place in the group.

### Replay a contested decision

Run `python3 -B tools/qa/phase8_native.py --membership` with the internal art library and Godot .NET configured. The printed folder contains synthetic inputs, outcomes, captures and checksums. Inspect both the losing council and the uninvolved branch before accepting a new rule.

### Follow the private return

Use the recentrail and recentnorth fixtures in the native membership runner. On 10 July 2037 open Council → Applications. Railway can open the deciding meeting and the admission. North has its own two meetings. Kalinovka has no access to the invitation.

### Recover a week

In a private slot name the campaign, save and advance two separate weeks. Open the older date under Name and copies. Cancel a manual replacement and verify all dates before explicitly confirming. Damage only disposable QA files.

### First day

Choose an empty slot and start as a supporter. Inspect work, goals and contacts before committing. Repeat through headquarters. In Practice try activity, admission and its alternatives, a council vote, rent and the match rehearsal. Return to the ordinary slot and check the date.

### Pause and price a new world

Use the arrow by To decision. Run slowly, press Space, save, reload and choose the faster speed. Try resuming twice at an unpaid deadline. In the world editor compare 75% and 150% with the same 180 opening cash, then enter 115 manually and check the other country.

### Follow a hidden bill

Rent a room and hide its reminder. Restore it, book the July 10 banner from the journal, open the payment from the grouped menu and enable deadlines and results only. On July 10 check that the rent still posted on July 8.

### Verify the price barrier

In the editor give Lock Four 180. Compare low and severe prices. Buy the home banner, then try the July train. Use Review the budget, check the exact refusal and return via the dated trip. Save and reload.

### Return to search results

In Archives, bookmark a document, restrict to pins and read a linked receipt. Return, switch group and continue the original observer. In a local world with two added leagues, search the atlas for a, move to page two, open Río Cobre, return and press Enter on rio cobre.

### Try an adult hall class

Open Sport as Nikita, choose boxing, wrestling and judo. Compare eligible dates. Revoke consent before reserving. Reload, then either withdraw or attend. Compare private cash and the selected discipline with football and the organizer desk. Check the original payment through My path.

### Compare an assessment with an ordinary booking

Choose a discipline with two earlier attendances. Compare recent workload, select the extra hour and confirm again. Withdraw or attend. Read the result through My path. On a setback select the final blocked day and the return date.

### Follow the invitation trail

From Sport, open invitations after a successful assessment. Compare qualification records with a player who placed fourth. Enter and withdraw, then reload the saved entry and play through the result. In the permit world, try five and four days before the international competition.

### Check a shirt against the club records

After a paid admission, request a manufacturer trace. If it is a player issue, inspect the return record for one private hour. Compare the guide and seller before and after the reply. Try both a verified shirt and an unused spare. Reopen the original trace from My path.

### Follow the footballer on the return

After a paid visit, research the shirt and check the club book. Select the player, enter a memory, save, then open the next date. Follow the interest link back to the yearbook and original club record. Stop following and confirm the next fixture loses the marker while the earlier page survives.

### Two plans for Saturday

Begin as Nikita. Advance one week and select 11 July in town. Compare wrestling, accept the class rules and reserve. Reload. Select the same day and follow the next meeting to July 18. Check the original booking. Alternatively withdraw before Saturday, return to July 11, wait until the day and pay for supporters’ training once.

### Direct the proceeds

Buy the home ticket as Nikita and advance two weeks. Open the passport auction. Choose football or fitness and list. Verify no prepayment, recall the order, then advance one week and inspect the buyer. Check again in August. Repeat with the collector minimum a day later for an unsold lot.

### Check tomorrow's collection

Use the four-member Tidegate group. Select a food drive for the whole stand six days out. Compare the signed amount with the target. Authorize the smaller distribution, save and return from HQ the following day. Follow the receipt. Repeat with strict terms or cancel before advancing. There should be no debit in either case.

### V413 · From workshop to stand

Settle an actual sale at the shop and keep the first item. Complete a food distribution. In Workshop → Programme select its past entry and a volunteer. Check the original serial, the artist and the shop figures after saving. Try the same distribution twice. In a separate career as the recipient, inspect the member counter and pack a gifted scarf before a home match.

### V414 · A refused home price ballot

With a paid banner, seek the larger cut without a previous qualifying display. After the club declines, read both alternatives at Matchday. Compare a delegate from a recent distribution with a group lacking a witness. Save, inspect both decisions, then switch to an individual and compare a single ticket with club card pricing from the next day. Check the original debit after play.

### V415 · Last delivery before closure

On the closing notice compare completed stock with a late-order campaign. Inspect the original contract, advance a week and check the stock and settlement. At the next monthly review inspect the closed workroom. Follow its paper to the original debit. Reconvene after a fresh intake and compare the same items, balance, leadership and minutes after reload.

### Joint assembly

After the room loss and a new intake, open Headquarters. Compare independent revival with the proposed host. Back out before voting, check balances, then submit. Follow joint minutes to the original closure and the posting. Open the host register and compare the other receipt. A lost vote permits independent revival.

### Carry a price appeal into a new season

On the second home order compare the small cut and the large request. Check the named volunteer, both dates and whether the club has changed hands. Vote, advance one day and follow the original reply and distributions in the archive. Compare the price on a private ticket to the control without a second drive.

### The other home end

At the July trial, leave Railway autonomous through the booking deadline. Compare the public quote with the refusal. Switch groups after payment, follow the Fan ID slip to preparation and back, then compare the name with actual entry after the match.

### Two days for flags

From Matchday open bookings, partners and designs, choose Railway and coordinated flags. Compare the three-person print with a four-person unscored display. Check the credited date, ask, advance two days and see who actually took part.

### V420 · Which rule applied?

Resolve the entry question before nomination. Compare a member’s word with an attended home match. Keep a second bid open and spend the one trial place. In a separate career apply seven days before the fixture and enter on your own ticket. Repeat without going and compare the dated decision in the register.

### V421 · An introduction and two possible replies

In the personal register compare North Stand with the station café. After the July 10 home date, talk to Mikhail on July 11, apply and ask him to sign. Check the July 17 cutoff. Advance one week and inspect the source of the decision. Repeat without buying a home ticket.

### V422 · Who can book a room?

From Workshop choose the open story evening six days out. Compare the strict instruction with a smaller local event authorized. Check the reply the following day and the stories after the meeting. Return to the draft and reopen the same instruction. Switch to a supporter to compare what is public.

### Verify the books once

Open Records → Audit in the tournament fixture. Compare signing with Aida against checking without a signature. Read the report from the budget. The branch must never see the signer's shifts. Reopen after 28 days and compare the unconfirmed expense with the already established one.

### Two cups

Take the register in Council after Mikhail's first tournament. Choose the training goal. Repeat the same task with the same learner on August 4 or 5. On August 5 open the tournament programme, ask Aida to book and check the following day. Visit as an outsider and compare the two groups without altering either.

### Local charter

In the world editor enter 2021-07-07 and a founding purpose in both languages. In Council open the charter and the original source. Book a reading for the fifth anniversary, advance one week and reopen. A group with no supplied founding record has no such anniversary.

### Two clubs on a Saturday

Search for Belfast, Glasgow or Beograd in the atlas. Choose Clubs, change teams, switch layers and return. Open a home date outside your own club's calendar and check its ID. A visit to the atlas must never book a ticket.

### Two different home matches

In Beograd, meet a supporter of the neighbouring club at a shared basketball match. Attend separate home games on 18 July. The next day check In town for the pair of grounds. Compare the programmes, reload and follow First meeting and My visit. Check the original result, own payment and absence of an extra passport stamp.

### Back at the kiosk

Choose the visiting national team, pay for an independent seat and attend while a colleague travels with the home group. File a match memory. At the next paid club home game, compare an ordinary invitation with bringing that memory. Move to a different end in the second run. In My path follow the half-time outcome back to the national selection and the original note.

### Return to Novopolotsk

Bring both readers to the evening, observe the room change interval, then move the host. Next January compare invitation dates and both financial decisions. Change desks to Berlin. Pay with its own funds and revisit the original evening through the earlier appointment. Compare with declining the first journey.

### Follow the international admission

Open the national choice from the personal profile after five seasons. Check the original fare and passport, save, reload and play another day. In the ground-transfer case check Common Field, North Bank Ground and Wharf Park. In the local modules confirm both leagues still have the right participants and dates.

### V431 · A winter reprint

Load the Belgrade Break input and search for two volunteers on the programme page. Compare the quoted remainder with the regular shifts. Spend four more, save and advance one week. Inspect the artist's entry in the completed evening and open the February fixture from the same record.

### V432 · Before the hearing

Compare ready and short in the transport bulletin. Both groups have two current supporters. Verify the delivery slip or the missed deadline, petition, save, reload and advance seven days. The minutes must show 3/3 for 29 July or 2/3 for 12 August. Repeat without filing to retain the original date.

### V433 · Printed date and active date

Use cup-press on the exchange page. Print the first result, then move the game and train. Compare 16 September at 20:00 on the page with the live distribution appointment on 19 September at 14:00. Advance two weeks and check no distribution has taken place. Three days later inspect the readers and open the match. Repeat without moving the date.

### Crossing alone

Check the bulletin before paying. Compare a busy permit day with a facilitated crossing. Confirm that booking consumes hours today and on match day separately, save, reload and surrender the reservation. Verify time, refund and access in both journals.

### A season in a new division

After the final round, compare a normal meeting with an eligible photo issue or food drive. Inspect the first game, follow both links, then reopen after kickoff. Check the effect has expired by game four.

### The second leg

At Mill Yard read the return date before the opening match. On the train order, check the margin, follow the first report, print once and try the Saturday switch. Compare the final decision with both games.

### Entering the shield

Use seed 3 and the North Stand. Finish the September league, arrange a foreign exchange and inspect the qualifying table. Compare entry or the ordinary game. Check entry alone before paying for the train and reopen the final decision from Matchday.

### Follow the third nation

In the two-division campaign arrange a national friendly. Before booking the opener add the cup. Compare the three dates at the match desk. Buy the home stand and international rail separately. In personal play follow Veyland, visit Northport independently, then open the profile on 22 July. Select 15 July and check the focused stamp. Reload the final and compare the same table and player club.

### Follow the club book

In World → Clubs, select Belfast and switch from home dates to Club record. Compare two opponents, open the past score or the last completed table. Change the club and follow its group. In Moscow check the same controls when there is one club. Compare the day of the last North Bank game with the following morning.

### Ground plan and ticket availability

In Matchday open By stand. Compare the lower and centre sections with the workshop holder limits. Switch to wide view and floodlights. Check the same allocation after returning to fixture lighting. In the Rhine visitor example two travelling groups and the independent buyer share six entries.

### Pay for rail at the depot

In a fresh campaign follow the depot case and advance seven days. Check the first departure and full cash impact. Compare Rail only and Sign and buy in separate careers. At five weeks check the branch roll. At nine weeks check the outward and return records and compare the two months in the atlas.

### Rival columns

In Relationships open a dossier after a close local match with paid attendance or a signed exchange. Host an open meeting. Compare the score and actual authors with the minutes after three days. Try a separate edition or mediation on another playthrough.

### Cup register

As the visiting group, check a programme date already reserved for the joint cup. Compare moving the date against keeping the conflict. After a documented short side, read the host dossier. Try an eligible volunteer shift and then a new open meeting before day 14, or let 28 days pass. Check new tournament registration and the original minutes.

### City correspondence

Open a local rival dossier after a joint account or successful mediation. On the following day open Readings across town. Each desk funds a local reading. After successful delivery, wait 28 days and compare the signatures and terms. Reopen the original report from the score.

### Relationship sources

Open a dossier. Ask discreetly, wait a day and check another source. Open the chronology, search both dates, then follow each row to its original statement. Compare a report-only history with a meeting or a delivered letter. The recorded contact days stay independent of the tier.

### V446 · Check a recommendation

In the workshop view Fyodor's references on 16 July. Follow a shift and the story evening separately. Send the local order, advance one day and check for one debit of 35. Save, reopen and inspect the same evidence.

### V447 · Return to the food drive

Compare the two-interview refusal with the single-interview compromise. After July 20 select Nikita for deliveries on July 27. Try packing when he declines. Pair him with Mikhail or leave the other role open. Check the report and follow the vote link.

### V448 · Invite a reader

Open a staffed story evening after two local dates. Compare one interview, two interviews and a reading with a willing witness. Follow both source links, try a vote, save and return after delivery. Compare an absent reader with the original interview order.

### V449 · Check a different pair of editors

At the Belfast byline discussion compare the original names against the proposed witnesses. Accept the substitution, advance a week and check the exact two authors. In another branch choose the sporting alternative and verify the host fee.

### V450 · Keep Friday free

Start with the overlapping cup and banner. Cover the workshop on July 8, volunteer the next day and check both community desk schedules on July 10. Compare Friday capacity and the July 24 passenger list. After five weeks compare the four full payments.

### After the interruption

Start Stand stories → After the interruption. Open the Railway Terrace Group dossier. Choose separate letters and then hold a local story evening with Mikhail, or complete the joint cup. File by July 17 under the sitting chair. Check the original booking on July 24. Compare against keeping the pause and cancelling the train.

### Returning visitors

Meet Railway Terrace Group again after July 15. Compare a local reading, an open reading with too few volunteers, a short reading followed by a full one and no event. Check the stated assessment before paying. Reload and verify the repeat cooldown.

### One calendar, seven choices

Compare no answer, separate letters, early cancellation, local reading, open reading, depot and cup. Use the same paid July 15 meeting. The dossier should stop suggesting a response after expiry. Check the original fare and the actual July 24 party before comparing balances.

### Find a recorded chant

Use the workshop rehearsal page. Compare the free sample with a paid match performance. Mute during playback. Search by ground, year, motif or project credit. Try an empty result and clear it. A sample must never buy a rehearsal.

### At a booked chorus

Start the career of a member expected at the paid home rehearsal. Buy a personal ticket, choose to listen, reload and compare with rejoining before the game. Verify two places in the stamp record, then read the match entry under My path for the actual number singing.

### Two marks on the same scarf rail

Save two original drawings. Vote for a group mark. Return after attending a home game and open the club series. Try reusing the first drawing. Choose the other design, two contrasting dyes and a separate title. Approve, order three, save, reload and inspect both marks at headquarters. Change the club edition, then check the first delivery retains its original name and colours.

### Read a previous showing

Pay for a priority print and a rotated second cut. Save a newer revision before the game. After the final whistle, select the earlier edition in Projects and open Showings. Check original art against the deployed copy, the venue, the named hands and the unissued stock. Open the source report and verify the newer work has no such date.

### Follow a joint commission

As Yuri, submit a joint design, make the correction and save. In group mode order the first version and play the match. With the press running, inspect the independent issue and follow the stand report from another group. Check both credited people and verify that the reviewer and payment records remain private.

### Who still knows the design?

Choose the old end in the ground petition. Compare its dated shows, forecast carriers at Wharf Park, review the first edition, pay and reload before playing. Compare the actual crew after the fixture. A later edition and an unraised copy earn no inherited standing.

### V460 · Match art without a local kit

Compare the same played fixture in Workshop → Projects with the private library enabled and disabled. Look for a labelled diagram on both sectors in the second run. Compare credits, holders and the exact issue before following the report.

### V461 · Find the right print

Search for Red Stars circle under stencils and accept the ink. Under Projects, compare Columns shown and r2 unused. An archive search for ordered stock should change only on delivery. Clear the query and verify the edition.

### V462 · Type samples

Compare ЩW repeated 24 times in the five samples. Check substitute markers for ǿ, then try entering another letter. Reduce the line to the stencil width before saving. Reload and verify the original text.

### V463 · Two end sizes

Set the four first-league sides to Small end. Pay for the home banner, reserve a step-free place and book the July 24 train. Compare immediate guarantees with Large end. Verify the July 22 release, both scans, full reload and unchanged transport charge.

### A second licence decision

After registering both port successors, host one club and visit the other with the same sponsor. Take two people on the visit. File the reports in Exchanges after the second match. Compare covering the balance with waiting seven days. Try a return fixture and follow the decision back to the original records.

### Five fields in one campaign

Workshop → Tier board. Give a food drive a different grade from its result. Switch to art, revisit the banner appearance, then load the campaign again. Compare the aid result and grade and open the league table from football.

### A lesson after returning

Teach from a work sample as a veteran. Return and share a shift with the learner. The following day open My path → Groups and select the shift. Follow the earlier lesson and review the work for two hours. Compare a solo shift and reload to check the review cannot be taken twice.

### A council order

Assign two volunteers to an evening of stories. Open Council → Minutes, choose the date, follow the request to the workshop and vote. Reopen after the event. The delivery link goes to the event report. The paid receipt points back to the original decision. Compare with a rejected larger order.

### A room or an immediate upgrade

Rent a room and check the remaining cash after work and the next rent. Compare 225 with 240 from the same start. With 225, also defer the work and advance one week. Inspect the room and compare the last weekly receipt with the work payment.

### Follow the first match of an old paper

Open the local newspaper, select the first round, open its lead and read the clipping. The headline must reopen that record. Its table link must pick the league and year in which that match was played. Check both editors.

### Follow the club across divisions

After a two-division season, select the outgoing table and follow your club's linked destination. Reopen the old table and choose its next first match. Check the support response and open the original decision. Repeat from the opposite division. After the opening game the table remains reachable and the offer to prepare that game disappears.

### Read a leadership ballot

Open Council and the leadership file. Put at least two eligible members on the ballot. The estimate can differ from the actual vote. Compare a council tie with an open members' vote. Check the original minutes and, only on a transfer, the handover. Advance several years and select the earlier count in the register.

### Try a change of government

In Council open Charter and roll. Select a different form of government in a four-member group after the first day. Compare the votes needed with support and review the date before submitting. Retain the old charter through day six. On day seven check the implementation or its recorded reason for lapse. After a later change open the earlier hearing and its separate decision.

### Charter reconsideration

In Council open the charter and reject a proposal for a single leader. Compare July 9 before the show with July 11 after everyone helped. Keep 280 available, then compare a separate save one cent short. Follow the earlier roll, the display and the party from the second hearing. Reopen the accepted roll in 2031.

### Two addresses

In the two-coast partnership arrange a Northport away exchange. Use Aida's own express ticket. Sign for a shared room on August 5. On August 12 choose the move in the day book, visit the city table and file a private shift. Compare visiting family at lease end and moving back with staying in Northport. In My path follow the preceding move to the original ticket and check the profile on that date.

### Competing recommendations

Under leadership select Mikhail and Nikita during a neutrality dispute following the two crews' July shifts. Compare 19 and 20 trust in Sofia. Inspect the aggregate count after the vote and open the work dates below each signature. Select Sofia as an additional candidate to see the signature withdrawn before polling.

### Joint letters

World → Exchanges → select the other editor. Open the source of a dispute and compare the outgoing charter with the threshold. Leave the question open or vote. After ending the series, hold a new paid local story evening with at least two people and return the following day. Reopening restores an offer only.

### Paper trail

Under Records open the supporter newspaper for the second performance. Follow the earlier display link. Open the clipping on the first date and check that it contains only its own appeal.

### The private editor

Personal career → Duties → Council ballot. Leave the question open. Volunteer once in each of three weeks. Save each time. Check the original tally, then prepare and print a new signed issue on a day with enough free hours.

### Time away from home games

World → Club rules after the takeover. Pick the actual source and compare the two voting thresholds. If your character has a seat, try adding or withdrawing their support before the decision. Compare an already booked order and a new order. Return after a paid story evening and 28 days. Check the original minute again after several seasons.

### Rebuilding the home party

After a split decision to resume, inspect the number still away in club rules. Book a story evening and advance to its date. Compare prior trust against the possibility of meeting the same person twice. Check the original decision and the party at the next match.

### Two different trial grounds

In the classic pilot file an end preservation plan with a completed home design. Follow the ownership case before the move or after its settlement. Check Club rules on the new site. Open the dated move and the original notice. On the September home match compare the cost of admitting two.

### Public readings

In civic seed 0 open the programme on 1 October 2026. Choose the open evening four days away. Compare the filing notice and the two-person option on the same day. Inspect the October source and confirm that the desk has spent nothing until a booking is made.

### Reading room fare

After a shared visit book the Berlin evening with ordinary cash and ensure both travellers attend. In January compare a regular invitation with the earlier one. Spend 60 on a food drive with 108 available and try paying for the two travellers. Follow both receipts after the journey.

### Visiting supporters

Start a Moscow career as Aida. In My town open the 2026 visiting supporters on 11 July and inspect the Super Cup. Try the league on 18 July, the August Cup on 11 August and the October Cup on 6 October. Compare the August trip before and after a switch to full-time work. The group balance should stay untouched by the reservation.

### Northport and the national side

Choose Norhaven · the national side. Arrange a club exchange with Northport and try sending two visitors or leaving the tickets unpaid. Look up Harbour District on 1 August and compare the two authorities. After the first season, check the clearance date. Arrange a national friendly the day before, choose a side privately and return to the organization. On the displayed date file the cup entry for 35. After reloading, compare the private note and public draw.

### Recovery after a bad geographic link

Use an isolated test directory with a valid October slot and an August autosave. Replace the test input with the malformed copy while the game stays open. Check the warning after Load, advance two weeks and open the earlier copy from the menu. Check the date before explicitly confirming replacement in the test slot.

### Check a private art installation

Use the optional --check-library and --identity-report arguments in the illustration preflight. Review the source key, edition hash and credit status on the map references and local portrait edition before comparing an internal and a fallback capture.

### Verify the stand at larger scale

Select larger text with reduced motion, enter the national cup at Common Field and check the phase label and both booking dates. Keep the camera controls together. Switch to a smaller window, check the historic map alias and read the earlier council document.

### Follow the person through a country switch

Begin in Dresden or Niš with linked leagues. Enter personal mode on 10 July, buy the home ticket and attend Saturday training. Switch back to the group, observe the other country into July 2027, reload and return to the original group. Match the first biography result with its stamp and debit. Expect one entry even if the group also travelled.

### Follow the volunteer after a quiet season

The hostshift route opens the 2035 food drive in North's archive. Search for “No story evening in” or “вечера историй не было”. Compare the two shared matches with the later trip and both names. The hostgenerations route checks two programmes from different decades. A separate observer must not see the private booking.

### V491 · Reading room

Start the linked world from Niš (99, ordinary national reviews). On 1 October check Serbia and Germany, then price the open evening six days out. Compare the paid shortfall with the local draft on the same day. Inspect the till and archive after the 7th.

### V492 · Opening fare

At seed 99 compare the first away fare across Mesaoria, Rhine and Berezina. Check the difference between a missing mandate and a shortfall. After travel compare the new roster, receipt and actual stamp.

### V493 · Resume a verified block

Run the ledger against the latest recovery. Inspect later references, retain the issue list and choose the next ready row recorded in the campaign state.

### V494 · Local stencil

Start the linked game in Niš or Dresden. Search for clock or barge in the workshop templates. Undo the whole drawing, reinsert, name it and pay for a home display. Follow the match, switch stands and return to check the original query and receipt.

### V495 · Home and away

Use seed 99, pick a listed city, confirm the home ground in the directory and select the local template. Compare timing and total price against travel before paying. Reopen after matchday to inspect the named holders.

### A return before four weeks

Load the Aug 22 correspondent case. Open the earlier issue, compare both desk positions and pay 35 each or wait. Reopen the August 25 receipt from Relationships in both languages and compare the signatures with July. Repeat with matching, absent and different mandates.

### Internal Mac repeat

Match source.txt against the intended commit. Run the internal verifier with an isolated slot. Confirm two save and reload cycles. File machine architecture and any failed route separately. No invitations or uploads.

### Missing plates

Run phase8_circuit_route.gd with --rhine and --danube and again with no circuit argument. Empty the results and select again. Open phase8_citizenship_route.gd on first and later profiles. Compare both official captions and the free text entry against the earlier diary.

### Compare two addresses

Use the papers scenario with --mixed. Return to Moscow, reopen the Northport entry and compare the two citizenships filed at the time with the single current entry. Open the original ticket. Repeat on the five-year save.

### Check an effective date

Open an old score, follow the league filing and compare both clubs' new fixtures. In the port archive compare the municipal imprint, football clearance and old album. Confirm the original group and the dated result still resolve.
