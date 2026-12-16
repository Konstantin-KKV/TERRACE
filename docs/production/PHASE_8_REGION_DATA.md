# Phase 8 · Source and coverage register

The starting model is 2026–27. Future outcomes are fictional. No source establishes the current private beliefs of a specific person or group. Verify starting affiliation, competition membership, calendar and grounds independently before enabling real-world competition data. No rights inference from factual eligibility.

| Input | Meaning at intake | Limitation |
|---|---|---|
| CampaignFactory and foundry-2026 | Pilot using real place labels and fictional clubs, people, rates and events | No real association or league claim |
| veyland-exchange, veyland-league, norhaven-league | Fictional international networks and calendars | Validate transitions and guest eligibility per season |
| regional-lorvenne, regional-serrandia, regional-inland, regional-groups and regional-inland-groups | Fictional regional leagues, twelve group records including lower tier | Keep four-club scheduling scoped to these circuits |
| [Ground register](../../src/Terrace.Application/Content/verified-ground-directory.json) and [per-entry sources](../../src/Terrace.Application/Content/verified-ground-sources.json) | Nine existing reference grounds in Germany, Croatia, Poland, Czechia, United Kingdom, Spain, Argentina, Brazil and Uruguay | Original sources and Natural Earth coordinates. No independently checked 2026–27 eligibility from those links. Reference only |
| P8-011–016 and P8-541–580 | Additional country waves and cultural contexts planned | Verify context and dates against separate sources. Neutral fallback until reviewed |

Keep each content namespace, revision, effective dates, dependencies, locale fallbacks, source URL or internal author, field coverage, confidence and asset eligibility in the change record. Use aliases and date ranges for corrections. Avoid overwriting archived records. Admission to a playable tier requires an actual season, linked club and community, playable start and native persistence route.

## Registered regional start

The [v1 register](../../src/Terrace.Core/Content/circuits-v1.json) pins six content sources by digest. It covers the two existing fictional regional countries, three league catchments, two fictional associations and twelve eligible group starts across those catchments. Eight are available without the inland division. The default campaign and unsupported locations are not relabelled. The register restricts entry to dated affiliation and known cities. It does not yet support mid-career transfer to another association or remote population promotion.

In the native start menu expand setup and choose Regional circuit or Serrandia with two divisions. Open Choose city and group. Enter a city, country, region, ground, association, club or group in Russian or Latin spelling. Inspect the first opponent, date, current roster and treasury. Confirm, create the campaign, advance, save and continue. The world search also resolves Old Customs and Пуэрто-Каландра. The launch pin records the founding group independently of later selections. Unmodified older worlds keep their previous format. Tests use tools/qa/phase8_circuit_route.gd with --inland in RU and the base regional mode in EN.
