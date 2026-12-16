# Phase 8 · Local marks in the fictional circuits

## Coverage

P8-521–529 have a playable first edition in the original Serrandia and Lorvenne campaign. The twelve two-ink plates are internal fictional game art. They make no claim to real national, political, supporter or association identity. No external image files or rights determinations are involved.

* **Home stand / Своя трибуна** pairs a dated country mark with the location and an independent union seal with the association. An empty search clears both. Unsupported jurisdictions retain text. The atlas resolves the current national plate by date.
* **Workshop / Мастерская** offers local motifs below the existing stencils. The Customs House Stand can combine the coastal pennant, retired quay pattern, Athletic arches and its own ledger. Each is an editable two-colour card layer. The card count, materials, budget, crew, paid display and printed evidence follow the normal stand design rules. Project history and annual drawings credit the source plates from the selected revision.
* **Personal career → Profile → My symbols / Личная карьера → Профиль → Мои символы** offers separate private notebook and yearbook preferences across the fictional circuit. A positive strength can place an emblem on that personal book. The latest equally strong favourite wins. Dislikes and cleared preferences cannot become covers. The closed yearbook resolves its cover on December 31. No default choices, public biography, ballot, nationality or automatic group decisions are derived from these marks.

## Preservation

A plate ID identifies one immutable mask. Add a new ID at a revision boundary and retain the prior mask. Geographic validity uses an exclusive end date. Creative availability has its own date. In the fictional timeline Serrandia's two capes retire on 1 January 2028, become historical artwork and give way to the open bay. A 2026 paid print survives the date change, later design revisions and reload.

Optional format 69 is written for campaign symbol layers or private choice history. Existing saves without either retain their earlier format. Restore checks creative eligibility on each revision date and verifies private receipts in order, including their audience. The old quorum, matchday, printing and commissioning rules remain in force.

## Verification

Run the persistence tests matching `SymbolRegistry` and the existing solution tests. The native script `tools/qa/phase8_symbols_route.gd` uses an isolated random profile. It changes countries in the picker, adds the historic quay, saves a workshop revision, starts a career as Ileana Ortúzar, selects conflicting preferences, reloads and checks both covers. The route also checks text wrapping at narrow widths. Use the existing Godot .NET QA environment with English at 1920×1080, and Russian at 1280×720 with `--keyboard`. Captures are named `01-register.png`, `02-workshop.png`, `03-personal.png` and `04-yearbook.png`.

## Remaining boundaries

The registry currently covers the fictional circuit only. Free-form citizenship labels remain neutral. Publication cover approvals, independent review of rights, venue-specific symbol decisions, member objections and appeal workflows require separate evidence. A regional stencil conveys its source, never the artist's presumed beliefs.

## Results in the isolated worktree

The solution built with zero warnings and zero errors. All 411 simulation and 672 persistence tests passed, including three symbol tests and negative cases for unavailable, future, mismatched and private records. Both Godot 4.7.2 .NET runs passed with eight local screenshots. The first 720p inspection found a single-character wrap in the notebook. The corrected route checks each title has space and occupies at most two lines. Audio was disabled. The native route covers the two countries at startup, the workshop, personal books and reload. The dated transition and paid choreography were exercised in simulation and persistence tests.
