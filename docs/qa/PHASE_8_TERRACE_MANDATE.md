# Who can sign for the stand?

## What changes in play

1. A voting member can spend a duty hour to propose political neutrality. The group can also raise the question through the ordinary council. The internal record separates volunteered positions from the actual aggregate ballot. Taking a position does not alter anyone's beliefs.
2. A neutral decision keeps the local cultural print and excludes official appeals. The alternative authorises a hearing on a specific signed civic appeal. With no decision the existing cultural route is unchanged. The proposal asks for supporter representation on a fictional municipal grounds board. It confers no seat, money or authority.
3. The existing workshop checks visible layers, issuer, home venue, exact revision and deadline. Signing requires an organization mark and a fresh print vote. Two approvals plus one conditional on a programme note can carry the motion against one objection. A stronger objection can block it. The note needs an extra preparation day. Private convictions are never listed by name in the civic tally.
4. Only a paid print gets a receipt. The receipt includes the actual caption and opens the rule in force at purchase. A later rule change cannot revoke a paid order. It can block an unpaid appeal even when the design was already approved.
5. The member route can revisit a question after 365 days. New turnover changes the electorate. A three-round tie lapses and preserves the earlier rule. Negotiated policy commitments use the same standing rule and retain the actual question ID, including one introduced after a leadership review started.

## Reproduce

From the repository root with the approved art library and Godot 4.7.2 .NET configured, build Terrace.sln and run

```sh
dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~StandMandate
python3 -B tools/qa/test_phase8_native.py
python3 -B tools/qa/phase8_native.py --only neutral appeal signedvote signednote symbols council lapse
```

The two new paths use Puerto Calandra, seed 99, the Customs House Stand and a fresh private profile in each case. Damián files a motion on 1 July and votes for neutrality on 8 July. Compare Ileana's vote to hear appeals. Two of four members have publicly declared views. The votes are 3–1 and 1–3 respectively. Both reserve the signed Landing print for 10 July. The order costs 72, leaving 358. Both still have their cultural artwork. Inspect 01b for the ballot, 04 for the choice, 05 for conditions, 06 for the paid wording and 07 for the exact rule behind it. The routes check successful native load both while open and after payment, a single debit, historical ID, no second archive link and no untranslated agenda title. Reuse 1280×720 RU and 1920×1080 EN.

Eight automated tests compare the two paid outcomes, rejection, a tie, reversed policy in the next year, both orders of negotiation and filing, plus corrupt records. The stronger minority case changes one private simulated opinion in the test fixture. It is a sensitivity test. The annual control deliberately changes the membership status of one voter and uses the existing real review clock. Neither scenario estimates the population frequency of an outcome.

## Compatibility and observed defects

Format 98 is conditional on a motion. The previous symbol and motif versions remain 69 and 78 for their unchanged routes. The first implementation touched the pinned regional roster and failed its integrity gate. The original data was restored byte for byte. Four authored positions are attached to individual fictional IDs only during new regional setup. They are never backfilled into older campaigns. A diagnostic caught a missing archive caption, a second caught an untranslated policy heading and a third exposed a settlement associated with the wrong opening date. All three are covered by the final checks. Country or region alone supplies no political view.

This pilot has a single approved appeal and a limited inventory of organization plates. It does not simulate the municipal board's response. Further cultural configurations, faction dynamics, recruitment, splits and long-term comparisons remain open.

## Amendment and repeat display at d031a26

The council now distinguishes the rule in force, current freely declared positions and the record of each past ballot. Today’s figures count voting members. Private or withdrawn declarations count as undisclosed. Council discussion, the private vote and the subsequent workshop hearing are separate. The ballot can record an abstention on this question. It still costs the duty hour and counts in the denominator. The council cannot infer a vote from a member’s profile.

In the workshop, an objection to a civic appeal can leave a local design viable. The group may hear a single amendment on that revision. Voters reassess the work, keep a separate dated minute and retain the original objection. The cultural option never prints the declined appeal. The cash office uses the same real order with the additional day for the note. There is no second payment for a second hearing.

After a complete signed appeal, a reluctant holder can oppose repeating it. A trusted colleague from that actual display who still has a vote can make the difference. Only the last complete display in the target league season counts. Booking alone, another club and an earlier season supply no such record. Neither a dissenting vote nor an abstention ejects a member.

### Checks

Run the StandMandate test filter and the native runner with `--only amend repeat neutral appeal signedvote signednote voice council lapse`. The latter three cases ran alongside the first amendment pass. The last six print routes, including repeat, ran after the localization correction. The two sets contain 16 and 12 completed runs respectively, with 132 and 124 images, including overlapping controls.

* Inés abstains on 8 July. The split is 1 for neutrality, 2 against, 1 abstention. After reload, on 15 July the rule allowing hearings wins by 3. Her private objection does not add a name to the public distribution of 1 in favour of campaigning, 1 opposed, 0 undecided and 2 undisclosed. The proposed appeal fails 2–2. The cultural edition passes and costs 72 once for 7 August. A forged zero abstention count fails restoration.
* A second route starts with Ileana. Four people actually carry the first print on 10 July, minimum 3, score 44/100. The August hearing references this result and declines another appeal. The paid cultural amendment keeps revision 1. Both receipts and the previous outcome survive reload. A matched simulation using Inés holds the roster and dates fixed. Two meetings with Damián make a repeat possible. Waiting without meeting does not. This is a causal comparison within one fictional group.
* The first field check on actual holders used a domain property instead of the serialized participant IDs. Two test expectations read immutable objects from before payment or before settlement. Fixed the checks to read the actual order and restored outcome. A Russian screenshot also exposed an English simulation summary in the record. The final route verifies the localized headcount, minimum and achieved score in both languages.
* Twelve mandate cases and 1,311 cases across the full solution passed. Fifteen runner tests passed. Historical evidence rechecked for 112 distinct case and language pairs with 748 captures, across revisions. This is a proof inventory and does not imply 112 new live runs at this commit.

Current salience, trust and actual workload now affect a specific hearing. Broader cohesion, recruitment, informal factions, regime changes and audience diversity remain under test. The pilot cannot estimate prevalence across a population.
