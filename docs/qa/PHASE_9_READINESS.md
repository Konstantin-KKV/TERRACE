# Which campaigns have local stories of their own?

[Standalone census](PHASE_9_READINESS.csv) · [Restored careers](PHASE_9_REGIONAL_ROLES.csv) · [Portrait coverage](PHASE_9_COUNTRY_PRINTS.csv) · [Away ground studies](PHASE_9_STADIUM_STUDIES.csv)

The opening of 1 July 2026 has 16 standalone circuit options. These supply 401 playable groups for 388 clubs, 344 home city IDs and 388 home ground IDs. Scotland and Northern Ireland have different football associations under the UK geography label. This counts installed campaigns, without asserting a sovereign country total. A group can have an eligible role, a full schedule and a valid first trip while having no authored interview. The measured coverage is **40 group interviews and 15 editorial registers**. The other 346 can consult an example from another stand. That example does not count towards their own coverage. A historical reference can be shared by multiple groups. Language options describe the pack, never an individual's nationality or language proficiency.

## Actual authority and scope

- The opening UI now filters on the exact group, club and register. It shows the interview title in both locales across separate runs, or the number of sources available in council. Mouse hover and the accessibility description explain where to follow it. Searching either title works without changing exact city precedence. A new search resets the random preview stack. Returning from the directory has no campaign side effects.
- fit196 checked 401 entries in each of RU 1280×720 and EN 1920×1080 with the 125% interface. Seven holds in both. All 55 captions had usable bounds, with 50 logical pixels minimum between the lowest label and confirmation. Each filter switched on with Space and off with the pointer. The directory tests compare selection against the actual in-game stand register even when a group has a neighbour with an interview.
- fit198 launched the linked edition four times. Selecting by title found Zadnja kola in Belgrade. Selecting by group found Hausanteil in Hamburg. Augsburg correctly returned no result with the filter on. The first test incorrectly expected an Augsburg register, corrected against the authored Hamburg records. Both selected registers matched after launch. No debit on draft. One 35-unit payment on confirmation, one completed evening and the original source on return after saving and resuming. Selecting the interview topic is a way to find the group. It does not award an interview or bypass editorial consent.
- fit200 repeated ten normal game tests in both languages combined, covering the mandate hold, Niš, Dresden, São Paulo, suggested groups, undo, escape and a confirmed start. The two shortlist saves had the same digest. The solution built with no warnings or errors. 447 simulation checks, 48 selected persistence cases and 67 Python checks passed.
- The [linked edition](../production/PHASE_8_REGION_DATA.md) reuses the 67 Serbian and German groups. The pilot, fictional two-division and exchange worlds, [local worlds](../production/PHASE_8_LOCAL_WORLDS.md), fictional regional circuit with optional lower division and [Norhaven register](PHASE_8_NORHAVEN_REGISTER.md) remain separate. The geographic lookup, a verified place reference or an unpublished pack does not create another playable country. No additional standalone Portugal, Argentina, Republic of Ireland or Nordic and Baltic campaigns were found in this census. The Russian pilot is separate.

## Career evidence

Use an unused output path for each run. After building the solution, run

```sh
dotnet run --no-build --project tools/Terrace.SimulationHarness -- --regional-readiness 5 99 "$runs"
python3 -B tools/qa/phase9_readiness.py "$runs" "$audit"
```

- readiness194 and roles195. The measured harness took 132.57 seconds. For all 16 packs, checked source file digests, membership by effective date, organization, home venue and eligibility for individual start. Each city resolved in RU and EN. Each departure matched a live fixture and journey. Fixture counts are the dates displayed at opening, excluding future draws. A charter hold precludes a collective booking, not a journey existing on the calendar. No paid trip is inferred from this census.
- Start the first listed group twice per pack. Select an eligible founding member or the actual founding chair. Both begin in personal mode with no group spending authority. On the chair path only, switch to council, book a local evening if feasible, then return to personal mode. All 16 meetings completed. Compare the same weekly personal policy from [regional budget](PHASE_9_REGIONAL_BUDGET.md). No forced succession or subsidy. The two paths differ in both actor and one collective decision. They do not measure the causal effect of the office.
- 32 five-year runs, 64 byte-identical save/load endpoints at one and five years. The verifier traces payments, meeting history, action dates, personal admission, overnight accommodation and household service. Across the 32 terminal samples, 8,352 weekly visits to the decision point, 2,226 personal admissions including 407 shared, 1,624 home and 678 away passport marks across all channels. Every run had both types of visit. No unpaid household week. The policy ignores voluntary family visits and ends at zero support in all 32 cases. The original chair held office at all sampled endpoints. Intervening office changes cannot be excluded from this snapshot. Compare household-first choices, different seeds and turnover histories before tuning.
- Run the native phase9_directory.gd with --large-ui and phase9_local_story.gd with and without --rhine. The original join remains reproducible with the checked-in portraits and stadium tables. Internal readiness requires a playable start, a local rule or authored context, viable personal and collective paths, calendar operation, successful round trip and documented gaps. Native season-end proof per region, wider role variation, independent language review and external rights are separate gates.

## Existing sources and next work

These links point to the earlier source reviews. No live fact verification or new license determination was done. Treat all stand voices and game outcomes as fictional. License status in the census is intentionally pending even when an asset is available internally.

| Local registers | Current evidence and next playable difference |
|---|---|
| [Danube, Drini, Lana](../research/PHASE_8_DRINI_LANA.md) | One authored table per pack. Start with Danube, where a second local group can be compared on the same calendar. Test permission and speaker availability independently of the club. |
| [Rhine](../research/PHASE_8_GERMANY.md) | Three Hamburg editorial groups for 48 starts. Test ordinary groups without their own sources alongside the register. |
| [Berezina](../research/PHASE_8_BELARUS.md) | Twelve editorial groups, seven travel holds. Test individual attendance, collective abstention and changed mandates separately. |
| [Neretva](../research/PHASE_8_BOSNIA.md) and [Ibai](../research/PHASE_8_IBAI.md) | Five and four local tables. Compare language choices and consent at one club before extending to another. |
| [Firth and Lough](../research/PHASE_8_FIRTH_LOUGH.md) | Two tables each. Preserve separate associations, local spelling and shared geography labels. |
| [Mesaoria](../research/PHASE_8_MESAORIA.md), [Turna](../research/PHASE_8_TURNA.md), [Filigrana](../research/PHASE_8_FILIGRANA.md) | Compare split calendars and changes after the initial fixture list. Verify ability to attend a late draw. |
| [Vatra](../research/PHASE_8_VATRA.md) and [Carmel](../research/PHASE_8_CARMEL.md) | Compare the three tables in each campaign with another club's example. Keep dated venue use separate from home and identity. |
| [Várzea](../research/PHASE_8_VARZEA.md) and [Zellij](../research/PHASE_8_ZELLIJ.md) | Four tables each. Contrast an extreme long trip with the local rail corridors. Protect the option to stay home. |

## Phase 8 reconciliation

The [earlier ledger](../production/PHASE_8_ACCEPTANCE_MATRIX.md) is unchanged. Earlier scoped passes apply only to their tested scenarios.

| P8 | New evidence and work retained |
|---|---|
| 002–006 | Rechecked group, club and venue keys, dated affiliation (003), pack dependency bytes and opening calendars. Rename history, remote simulation equivalence, all split seasons and importer validation remain partial. |
| 007–010 | Existing single and linked scope retained. Directory and two confirmed returns extend 009 and 010. Wider promotion, background, performance and native regression remain. |
| 011–016 | Source table above and exact installed inventory. No implied new geography or blanket cross-border parity. |
| 017–021 | Sixteen five-year paths in both roles. Season-end native evidence in every pack, selector coverage labels, dated venue registers, changes of division and full map checks still required. |
| 022–026 | Keep prior local economies, recognition contexts, map, symbol fallbacks and dated personal identities. This run exercises calendar, household and travel. No new claim on disputed symbols or citizenship. |
| 027–028 | 443 illustrated founders of 1,610. 85 city IDs with explicit secondary lookup forms. Original and Russian menu names tested. Portrait and alternate spelling coverage remain incomplete. |
| 307, 348, 417 | New filter takes one row with search. No new art licenses, venue studies or architecture inferred from directory coverage. |
| 572, 576, 577 | Earlier Russian access study and local research remain limited. Expansion and dated verification stay open. |
| 583, 589 | A sourced example is separate from simulated history. A paid local evening cannot verify cross-group ties, exhibitions, charity or competition. |
