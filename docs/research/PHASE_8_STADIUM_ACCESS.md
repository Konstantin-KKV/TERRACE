# P8-641 · Stadium admission in the 2026 matchbook

The historical reference point is 1 July 2026. This is a bounded edition of five match notices. It is not a forecast of the real regulations or advice about buying a ticket. The home championship, cup stages and Super Cup use separate keys. A Russian place name, nationality or a match in the RPL path of the Cup does not identify a league game.

## Dates and scope

The initial men's list covers the Premier League championship at every venue, the final of the Russian Cup and the Super Cup. See the [competition list in Order 1694-р](https://www.consultant.ru/document/cons_doc_LAW_420240/6bd7db5229cd25d05b2f44a7aefea76ed801543a/), [pre-October language](https://docs.cntd.ru/document/350908087) and [the May 2025 addition of the Super Cup](https://legalacts.ru/doc/rasporjazhenie-pravitelstva-rf-ot-23052025-n-1304-r-o-vnesenii/). The [2025/26 championship regulations](https://www.rfs.ru/subject/1/documents/preview?documentId=1881#page=40) give further context.

The [22 September amendment](https://docs.cntd.ru/document/1320314435) took effect on 1 October. It retained the final and added men's Cup matches held at venues hosting Premier League championship matches. The [club notice to season ticket holders](https://www.fclm.ru/news/n/season-pass-cup-2026-27-info/) is a cross-check. The [RFU's general guide](https://www.rfs.ru/page/739) alone cannot establish the date of the change. Earlier media accreditation references have been replaced here by notices for spectators.

## Fixture evidence

| Date | Fixture and stage | Venue | Fan ID | Evidence |
| --- | --- | --- | --- | --- |
| 24 May | Spartak Moscow – Krasnodar, Cup final | Luzhniki, Moscow | Required | [RFU ticket notice](https://www.rfs.ru/news/224247?mobile=no) |
| 18 July | Zenit – Spartak Moscow, Super Cup | Nizhny Novgorod | Required | [RFU ticket notice](https://www.rfs.ru/mobile/news/view?id=224597) and [match report](https://www.rfs.ru/news/224678) |
| 25 July | Fakel – Dynamo Makhachkala, league | Fakel, Voronezh | Required | [Visiting club ticket information](https://www.dinamo-mx.ru/news/o-biletah-na-match-fakel-dinamo-2/) |
| 18 August | Rostov – Lokomotiv Moscow, Cup group match | Rostov Arena | Outside the list | [Visiting club notice](https://www.fclm.ru/news/n/info-rostov-cup-26-27/) |
| 13 October | Krasnodar – Fakel, Cup group match | Ozon Arena, Krasnodar | Required | [Host club notice](https://www.fckrasnodar.ru/team/news/object/?object_id=154219), [ground](https://fckrasnodar.ru/fan/news/object/?object_id=154227) and [league match at that venue](https://fckrasnodar.ru/fan/news/object/?object_id=154182) |

## Playable boundary

The [v1 fixture file](../../src/Terrace.Core/Content/guest-gates-v1.json) records the historical inputs and a source per match. The general evaluation returns unknown outside the reviewed interval, for unmapped competitions, other associations, an unsupported category or missing relevant venue status. There is no guess about other competitions. Preserve each released edition when adding another. The October entry becomes visible on the amendment date in this campaign. No booking is offered for the May archive example.

The personal trip, cash cost, travel window, workloads and one-hour in-game registration are fictional balancing choices. No identity data is collected. Entries neither assign a real club to a fictional league nor reuse a fictional ownership hearing as evidence for these matches. Existing configurable association rulings and local trials keep their own simulations and receipts. See [the playtest](../qa/PHASE_8_GUEST_EDITION.md).
