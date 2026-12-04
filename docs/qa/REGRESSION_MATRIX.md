# Regression matrix

| Area | Verification |
|---|---|
| Core and persistence | `dotnet test Terrace.sln` covers fixtures, spending, save compatibility and visibility. |
| Client | `verify_live_campaign.sh` exercises both languages with Godot and checks explicit route markers. |
| Travel settlement | Both locales cover completed and cancelled cross-border travel, including the match record and both groups’ perspectives. Persistence exercises day-two and day-one withdrawal, duplicate prevention, v22 rejection of v23 state and malformed refunds. |
| Atmosphere | The supporter-stand volume can be disabled independently, persists through a language change, and a performed chant remains readable on the match ticket. |
| Slot recovery | The save-slot route exercises an invalid slot with unsaved progress in memory, then saves that progress. Valid large slots must show a loading screen and restore the saved date. |
| Career continuity | Pointer routes cover the week away from duties, return, save/reload and resumption of workshop shifts. Persistence tests cover owner and audience checks, three-season career paths and overlapping paid tickets. The succession regression reloads a vacant office, elects a successor, then checks that a staffed cultural evening survives and that room loss leaves the printed issue with the group. Native tests page through prior payments and return to the current diary. |
| Headquarters | Pointer routes cover rental, weekly rent, six functional room links and the refund. Domain checks cover shortfalls, repossession and dated fit-out capacity and impact. Pointer routes exercise payment, v22 reload and the private receipt. |
| Multi-season simulation | Fixed seeds and byte-for-byte repeats for Northern Circuit and earlier formats. The active strategy comparison reopens a compact slot after one season. |
| Native pointer input | Dated matchday, constrained budgets, council, biography, settings, archive and cultural workflows. Career return and the rented room are also tested at 720p, 1080p and 1440p in RU and EN. |
| Package contents | Allowlist checker verifies Godot resource paths and hashes. Windows CI validates package and launches. |

The pointer route uses 1280 × 720 by default when `--expect-window` is set. Use `--window-size=1920x1080` or `--window-size=2560x1440` after Godot's `--` separator to verify and capture a different size. Capture validation checks the PNG dimensions as well as the window size printed by the route.
Evidence and platform limits are recorded separately. [Baseline](BASELINE_RESULTS.md) · [Platforms](PLATFORM_VERIFICATION.md)

Directive 4 adds the regional launcher and calendar/atlas, charter/roster/holdings folios, personal scrapbook, bylined publication, public newspaper, component laboratory, paid room states, editable layers and compact save replay. The group history, newspaper and relationship graph apply different visibility rules. A restricted result was exercised in the domain even when its category normally appears in the paper. Fixture and room routes exercise payment, cancellation, settled history, live localization and save/reopen. The local evidence bundle contains the actual logs and native captures.
