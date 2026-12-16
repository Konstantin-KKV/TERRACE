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
