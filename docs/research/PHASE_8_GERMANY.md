# P8-012 and P8-573 · Germany, opening season 2026/27

Reviewed for the 16 December 2026 campaign. Start epoch 1 July 2026. Competitions below refer to men's football. The content pack is regional-rhine version 1. Its companion regional-rhine-groups follows the existing supporter array schema. Only the country and host municipalities in the pack have verified provenance.

## Calendar evidence

- The [DFB framework](https://www.dfb.de/rahmenterminkalender) and [adopted DFL calendar, 6 November 2025](https://media.dfl.de/sites/2/2025/11/CswTJmUV_Rahmenterminkalender_2026_2027.pdf) identify two tiers of 18, a winter interval after rounds 14 and 16 on 18–20 December, a January extra round in the top tier, and no league weekend around 1 May. International breaks run 21 September–6 October, 9–17 November and 22–30 March. [League announcement, 6 November 2025](https://www.bundesliga.com/en/bundesliga/news/calendar-for-2026-27-season-world-cup-34676).
- Each tier needs 34 rounds with 306 fixtures, 17 home and 17 away per club. Automatic interchange covers two clubs each way. A separate two-leg playoff pairs the top tier's 16th with the second tier's third. Check post-season qualification before scheduling it. [League fixture construction](https://www.bundesliga.com/en/bundesliga/news/how-the-bundesliga-fixture-list-is-made-bayern-munich-borussia-dortmund-20316) and [playoff explanation](https://www.bundesliga.com/en/faq/what-are-the-rules-and-regulations-of-soccer/how-does-promotion-and-relegation-work-in-the-bundesliga-10645).
- The complete real pairings were [published 2 July 2026](https://www.bundesliga.com/en/bundesliga/news/2026-27-fixture-lists-now-available-38068), after the start epoch. Exact times followed in batches, including the [5 November scheduling notice](https://www.bundesliga.com/en/bundesliga/news/confirmed-kick-off-times-dates-2026-27-fixtures-23955). Keep all generated opponents, times, results and future seasons fictional. Never import real outcomes into a new career.

| Opening round | Friday | Saturday | Sunday | Return in January | Final league round |
| --- | --- | --- | --- | --- | --- |
| [Tier 1](https://www.bundesliga.com/en/bundesliga/matchday/2026-2027/1) | 28 Aug · 1 | 29 Aug · 6 | 30 Aug · 2 | 8–10 Jan | 22 May 2027 |
| [Tier 2](https://www.bundesliga.com/en/2bundesliga/matchday/2026-2027/1) | 7 Aug · 1 | 8 Aug · 5 | 9 Aug · 3 | 15–17 Jan | 23 May 2027 |

The counts above describe observed dates. The following **authored simulation anchors** choose a single date per round inside the 2026/27 official framework. Months 08–12 belong to 2026, 01–05 to 2027. Saturdays in tier 1 and Sundays in tier 2 are design choices. Midweek dates use Wednesdays. These are test inputs, independent of actual match pairings or publication times.

```text
DE1 08-29 09-05 09-12 09-19 10-10 10-17 10-24 10-31 11-07 11-21 11-28 12-05 12-12 12-19 01-09 01-13 01-16 01-23 01-30 02-06 02-13 02-20 02-27 03-03 03-06 03-13 03-20 04-03 04-10 04-17 04-24 05-08 05-15 05-22
DE2 08-09 08-16 08-30 09-06 09-13 09-20 10-11 10-18 10-25 11-01 11-08 11-22 11-29 12-06 12-13 12-20 01-17 01-24 01-31 02-07 02-14 02-21 02-28 03-03 03-07 03-14 03-21 04-04 04-11 04-18 04-25 05-09 05-16 05-23
```

## Geography and provenance

The [2026/27 league directory](https://www.bundesliga.com/en/bundesliga/clubs), [stadium guide of 2 July](https://www.bundesliga.com/en/bundesliga/news/stadiums-germany-2026-27-munich-dortmund-37962) and [second tier directory](https://www.bundesliga.com/en/2bundesliga/clubs) identify the club and its season ground. Cross-checked the host municipality by ground using [tier 1 venue records](https://www.fussballtransfers.com/deutschland/bundesliga/stadien) and [tier 2 venue records](https://www.fussballtransfers.com/deutschland/2-bundesliga/stadien). Secondary venue lists can include older grounds and disagree on capacity. Only their municipality fields were used to resolve host names. Treat these season references as observations. Check club notices separately before attributing any particular fixture to an alternate ground.

- Hoffenheim is the football label. The [league's venue guide](https://www.bundesliga.com/en/bundesliga/news/stadiums-germany-2026-27-munich-dortmund-37962) locates the stadium in Sinsheim. Schalke's [club travel page](https://schalke04.de/die-veltins-arena/anreise-und-stadionplan/) places its ground in Gelsenkirchen. The [28 May promotion note](https://www.bundesliga.com/en/bundesliga/news/what-s-new-2026-27-germany-s-top-flight-rules-match-ball-name-37628) confirms the municipality of Spiesen-Elversberg and the promoted trio.
- St. Pauli's [16 May relegation](https://www.bundesliga.com/en/bundesliga/news/st-pauli-relegated-second-division-blessin-wolfsburg-37362) and [Paderborn's 26 May playoff result](https://www.bundesliga.com/en/bundesliga/news/paderborn-win-play-off-wolfsburg-relegation-promotion-37559/) are pre-start facts. Respect separate grounds within shared cities. Slots 2 and 19 use Berlin, 8 and 27 Hamburg. Dortmund also exists in the project's read-only verified-ground-directory.json. Its real-world catalogue ID stays separate from the playable fictional club.

The reference label below identifies only the source of a municipal slot. The final column is the invented playable club. Russian search aliases are editorial transliterations. Club and venue IDs use decimal slots rendered as twelve hexadecimal digits. The first 18 slots belong to tier 1. The next 18 belong to tier 2. City IDs reuse the first occurrence of each municipality.

| Slot | Football reference | Ground municipality | Search alias | TERRACE club |
| ---: | --- | --- | --- | --- |
| 1 | Augsburg | Augsburg | Аугсбург | Augsburg Fadenlauf |
| 2 | Union Berlin | Berlin | Берлин | Berlin Schleusenhof |
| 3 | Werder Bremen | Bremen | Бремен | Bremen Treibholz |
| 4 | Dortmund | Dortmund | Дортмунд | Dortmund Hüttentor |
| 5 | Eintracht Frankfurt | Frankfurt am Main | Франкфурт-на-Майне | Frankfurt Bogenbrücke |
| 6 | Freiburg | Freiburg im Breisgau | Фрайбург-им-Брайсгау | Freiburg Bachbogen |
| 7 | Schalke | Gelsenkirchen | Гельзенкирхен | Gelsenkirchen Kranich |
| 8 | Hamburger SV | Hamburg | Гамбург | Hamburg Kontorrot |
| 9 | Köln | Köln | Кёльн | Köln Bogenrot |
| 10 | Leipzig | Leipzig | Лейпциг | Leipzig Druckwerk |
| 11 | Leverkusen | Leverkusen | Леверкузен | Leverkusen Uferlauf |
| 12 | Mainz | Mainz | Майнц | Mainz Satzspiegel |
| 13 | Mönchengladbach | Mönchengladbach | Мёнхенгладбах | Gladbach Kettfaden |
| 14 | Bayern München | München | Мюнхен | München Kiesbank |
| 15 | Paderborn | Paderborn | Падерборн | Paderborn Quelltor |
| 16 | Hoffenheim | Sinsheim | Зинсхайм | Sinsheim Hangwind |
| 17 | Elversberg | Spiesen-Elversberg | Шписен-Эльверсберг | Spiesen Höhenblick |
| 18 | Stuttgart | Stuttgart | Штутгарт | Stuttgart Gleisbogen |
| 19 | Hertha BSC | Berlin | Берлин | Berlin Morgenbahn |
| 20 | Arminia Bielefeld | Bielefeld | Билефельд | Bielefeld Flachsrot |
| 21 | Bochum | Bochum | Бохум | Bochum Stahlbogen |
| 22 | Eintracht Braunschweig | Braunschweig | Брауншвейг | Braunschweig Brückenzug |
| 23 | Energie Cottbus | Cottbus | Котбус | Cottbus Spreesteg |
| 24 | Darmstadt | Darmstadt | Дармштадт | Darmstadt Rasterrot |
| 25 | Dynamo Dresden | Dresden | Дрезден | Dresden Fährbogen |
| 26 | Greuther Fürth | Fürth | Фюрт | Fürth Spiegelhof |
| 27 | St. Pauli | Hamburg | Гамбург | Hamburg Fleetbogen |
| 28 | Hannover | Hannover | Ганновер | Hannover Ufergrün |
| 29 | Heidenheim | Heidenheim an der Brenz | Хайденхайм-ан-дер-Бренц | Heidenheim Tuchwerk |
| 30 | Kaiserslautern | Kaiserslautern | Кайзерслаутерн | Lautern Waldhorn |
| 31 | Karlsruhe | Karlsruhe | Карлсруэ | Karlsruhe Fächerzug |
| 32 | Holstein Kiel | Kiel | Киль | Kiel Seitenwind |
| 33 | Magdeburg | Magdeburg | Магдебург | Magdeburg Schleusentor |
| 34 | Nürnberg | Nürnberg | Нюрнберг | Nürnberg Messingtor |
| 35 | Osnabrück | Osnabrück | Оснабрюк | Osnabrück Radspur |
| 36 | Wolfsburg | Wolfsburg | Вольфсбург | Wolfsburg Kanalwerk |

## Supporters and costs

The [league's 50+1 explainer](https://www.bundesliga.com/en/faq/what-are-the-rules-and-regulations-of-soccer/50-1-fifty-plus-one-german-football-soccer-rule-explained-ownership-22832/) describes member control, structures and exceptions. Internal voting in a supporters' association is independent of club control. A [3 April 2026 league feature](https://www.bundesliga.com/en/bundesliga/news/germany-s-cult-clubs-explained-st-pauli-union-berlin-and-co-19103) associates St. Pauli with Hamburg's alternative left-wing culture. [The club's 9 May 2025 report](https://leichtesprache.fcstpauli.com/news-blog/genossenschaft-nimmt-%C3%BCber-29-millionen-euro-ein?hs_amp=true) describes cooperative fundraising toward a stadium stake. This historical fundraising report alone cannot certify later ownership. These themes inform invented questions about collective space, paid advertising and affordability. Never infer an individual's beliefs, legal status or behavior from the city or club.

The 48 fictional groups include 19 democratic, 17 council-led and 12 single-leader organizations. Members, birth dates, roles, skills, cash, principles and meeting places are fictional. Compare three groups at Hamburg Fleetbogen. Hausanteil proposes member consultation on financing a hall, Hinterhofdruck prioritizes editorial independence, and Die Klappstühle prioritizes ticket funds. Their governance, cash, membership and skills are operative. Their principles are authored context. The operative local decisions below concern use of a hall. Ownership remains outside this ballot.

The [league's 30 July 2026 retrospective](https://www.bundesliga.com/en/bundesliga/news/german-football-ticket-sales-record-bayern-dortmund-38417) reports 41,562 distributed tickets per top-tier match in 2025/26, including complimentary tickets. Its mean matchday ticket prices were €30.77 in the top tier and €24.34 in the second. These are historical aggregate references. The [Munich club's 2026/27 tariff](https://fcbayern.com/de/tickets/info/preise-und-ermaessigungen) gives full-price league categories from €15 to €80. No universal German tariff follows. The four economy multipliers use design assumptions relative to the pilot baseline and do not claim a conversion into euros.

Pack validation must cover 34 municipalities, 36 distinct fictional grounds and clubs, 48 organizations and 207 fictional supporters. Slots 201–236 provide the first group at each club and slots 237–248 add local alternatives. Native start, all fixtures, locality-aware prices, live voting, translations, relegation, persistence and multi-season progression require integration checks. Research supplies no licences for trademarks, artwork or distribution.

## Fleetbogen editorial choices · 17 December 2026

The league profile and the club’s dated fundraising account above are the limited historical context. The start uses **one fictional club** and independent, named, fictional declarations on three separate questions. Support for collective funding, consent to commercial print and a public campaign about access to tickets can coexist in any combination. A volunteer can help a group without backing its letter. No city, nationality, name, job, supporter generation, or real club determines these positions. The real club provides no licence or endorsement.

The four editions, local fees, voting rules and interview effects are authored scenarios. The hall contribution pays for a temporary community use agreement. It conveys no ownership or financial return. Commercial participation applies to local story sessions, never to the purchase of a ticket. The public appeal concerns affordable admissions, and has no automatic effect on club policy. Only the group can decide how to spend its own money.
