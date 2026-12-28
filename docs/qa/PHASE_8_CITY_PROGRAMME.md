# V426 · Two games at the same time in different parts of town

P8-065. On the Clubs layer, choose a local club. Its official ground, active supporter groups, number of home games with actual group attendance and completed community events in the last 365 days are separate from its next two home dates in this city. A relocation leaves the usual address intact. A match elsewhere drops off the local listing. No visitor can inspect private ties or the groups' books here.

## Evidence

- 427 simulation and 48 related persistence tests, including the two existing Belgrade football circles sharing a hall. The resident still backs their own club when making a personal contact at the other. Belfast has three grounds and Glasgow has two in the tested scenarios. Planned work did not count before attendance. The first date rolled off after resolution and reload. A controlled venue change in the Belgrade fixture list removed just the relocated date.
- Generate Belfast, Glasgow and Beograd with City_programme_ and TERRACE_QA_PRIORITIES_OUT. Run phase8_city_programme.gd with --capacity, adding --scotland or --serbia as appropriate. Fixed an initial multiline GDScript comparison. Studio1063 passed six RU/EN routes. Visual review found the generic city ticket repeated beside the season lead and the selected name could scroll out of view. Studio1064 repeated all six after keeping the chosen club label and filter, with an extra layer switch. Each route opened an unrelated club's actual fixture by ID in the calendar and left the save unchanged. RU 1280×720 and EN 1920×1080.
- The clean 466f6353 recovery predates the city and charter changes. Git verification, file hashes, 427 + 2418 tests and two exported save and reload cycles on Intel passed.
