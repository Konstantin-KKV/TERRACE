# P9-F01.03 and F01.04 • What the holder wrote

## Duplicate and disclosure

The same person in the same 2028 profile entered Serrandia and Серрандия. At 89b4daf8 the native route printed two copies of `symbol/serrandia-02` with identical translated captions. The earlier saved country in the member book was Spain. Switching to España withdrew that exact disclosure, with no preview of the consequence.

The profile, application, private biography and dated diary now print a single official reference per resolved country. Later spellings show the first label and their own wording. A free description remains text only. Editing one line clears a previous image, source button, tooltip and accessibility label before reuse. No additional translation dictionary, image, territory rule or dated plate was introduced. The profile warns when saving would withdraw a previously shared label. The actual consent service still compares exact spellings.

## Two private dates

The diary compares consecutive opt-in filings by sequence, including two entries on the same day. It distinguishes additions and removals from wording changes. It never uses the current citizenship as a missing predecessor or crosses a pause. A link opens the exact earlier record. Reordering unchanged labels generates no additions. Unresolved expressions remain distinct unless casing alone differs. No change to citizenship rights, residence, eligibility, club, ancestry or private marks is inferred. No new save field.

The synthetic holder changed Spain to España, removed a second spelling of Serrandia, retained Old quay and added Belarus. Only Belarus appeared under additions. The membership book no longer showed Spain and did not publish the replacement. The 1 January 2028 entry retains the new fictional bay plate. The link opens 1 July 2026 with the earlier plate on the same country. These are voluntary descriptions in a fictional save.

## Evidence

Generate `aliases.json`, `amended.json`, `first.json` and `later.json` through the `CivicAliases_` and `CitizenshipReferences_` tests with `TERRACE_QA_PRIORITIES_OUT`. For native checks use fresh isolated copies via `TERRACE_QA_CAREER_SLOT`. Run `phase9_country_labels.gd` on aliases, with and without `--text-only`. The latter changes the setting via keyboard and checks persistence after reload. The input is typed into the actual profile. Recheck old dated filings through `phase8_citizenship_route.gd` with `--later` only for the later save. All at 125% with keyboard. The control at studio383 uses `--baseline` against the older build only.

Results in studio385, RU 1280×720 and EN 1920×1080. Eight native runs, 26 PNGs and eight logs. Both the current view and a reload respected the text preference. Branch checks comprised 501 simulation and 120 filtered persistence passes, including the three filing cases. After clarifying a nullable assertion the build had zero warnings and all three passed again.

Keep wider geography, migration histories, historical naming coverage and approval for external use open. See [the rights inventory](PHASE_9_RIGHTS.md) for the separate commercial hold.
