# V366 · What happens to a hundred intakes

The existing institutional review settings, seasonal intake switch and community planning intervals remain authoritative. The next opening and its eve are the only recruitment windows. An unsolicited first meeting now considers at most five recent intake records per club, within the current calendar year and the previous four. One first guest per group per season remains the limit. Unfinished introductions, real recommendations, ongoing work, voluntary player contact and former members stay independent. The tests exercise 2031 versus 2032 for the last 2027 intake with further intake disabled. All records remain available for manual use.

Long advances build a temporary book of eligible dates, club arrivals and recorded meetings. Recommendations start from actual sponsor ties. A live negative or private tie still overrides an old background. The active invitation list is bounded. The archive, roster and named relationships are deliberately retained. The atlas counts the public adult intake separately from migration and does not expose a person's invitation or household.

## Measured campaigns

Run Terrace.SimulationHarness with `--cohort-profile <unused directory>`. See the [full measurements](PHASE_8_COHORT_COST.csv). Each row measures only the advance since the previous checkpoint. Process CPU and allocated MB are cumulative work within that interval. Allocation is not peak RAM. Windows cover years 1, 5, 10, 25, 50 and 100. Native display, save and reload are outside the clock. Runs use the debug runtime on this Intel Mac, seed 7 first including warm-up. Two final repeats and one earlier baseline do not establish a portable speed guarantee.

| Seed | Baseline CPU ms | Two final CPU totals ms | Baseline allocations MB | Final allocations MB | Compressed bytes at Y100 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 7 | 7720 | 6582 / 6514 | 700 | 564 / 564 | 5,924,328 |
| 99 | 4960 | 4125 / 3984 | 705 | 569 / 569 | 6,124,068 |

The last half of seed 7 varied from 4337 to 3880 ms against 4011 before. Short intervals can also regress. Each century ends with 407 people, 396 adult arrivals, and 6,574 or 6,650 historical entries. All 12 compressed saves matched byte for byte against both final runs. Each reload also reproduced the original bytes. No change to the save schema.

Build clean, 427 simulation tests, 56 targeted persistence tests. In studio875 all four RU 1280×720 and EN 1920×1080 routes used actual pre-change decade and century saves. The atlas showed 9 and 99 new adults at Moscow clubs respectively, one round trip, none in the rural home town and zero entrants in 2026. Saving kept each campaign intact. An earlier runner expected plain JSON for large saves and was corrected to read compressed slots as well.
