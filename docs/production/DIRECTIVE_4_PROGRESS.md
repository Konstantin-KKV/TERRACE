# Directive 4 internal campaign

The source baseline was `0e21d74`. The branch is `codex/directive-4-campaign` and the executable checkpoint is `0b4647c`. The playable delivery lives under `~/Desktop/TERRACE-Directive-4-QA`. Open `builds/TERRACE.app` on the tested Intel Mac, or open `index.html` to review the native game images. The normal executable uses an isolated save directory.

| Milestone | Implemented and exercised | Evidence |
|---|---|---|
| A · Baseline and archive audit | Captured starting tests, old saves and comparable game states. Inspected nested Production libraries, validated component geometry and checked Expansion file digests. | [Starting evidence](../qa/BASELINE_RESULTS.md), [asset usage](../design/ASSET_USAGE_MATRIX.md) |
| B · Components | Exercised 17 states and six themes, including keyboard focus, disabled controls and long Russian labels. Native materials, scalable frames, type and components run in Godot. | [Component laboratory](../design/COMPONENT_LIBRARY.md) |
| C · Headquarters | Room objects open real decisions. Rent, a temporary venue, fit-out, loss and cultural-centre status have different consequences. The last requires two successful evenings and an exhibition. The staged kit room and bundled room have independent click targets. | [Room routes](../design/COMPONENT_LIBRARY.md), gallery “Штаб, матч, мастерская и компоненты” |
| D · Playable sequence | Enter the council from the room, create a banner, book a sector, run the match and reopen its paper record. A missing budget or missed rent has a visible consequence. | [Screen workflows](../design/SCREEN_WORKFLOWS.md), [native checks](../qa/REGRESSION_MATRIX.md) |
| E · Strategy | Relationship tiers, waterline, edges and dossier use the observer's evidence. Map layers distinguish real reference cities, domestic travel and simulated regional leagues. Calendar, passport and route expenses link to play. | [Atlas](../design/SCREEN_ATLAS.md), [gameplay scenarios](../qa/GAMEPLAY_SCENARIOS.md) |
| F · Personal and cultural play | Personal money, work, career commitments and passport sit alongside fan publications, exhibition objects, provenance, design layers and correspondence. Exhibiting an object can lead to a paid cross-border invitation. | [Scenarios](../qa/GAMEPLAY_SCENARIOS.md), [screen workflows](../design/SCREEN_WORKFLOWS.md) |
| G · Screen coverage | The 31 requested work areas are mapped to their entry points and actions. Some share a room or document, some have a dedicated screen. The gallery includes before/after links only for matching captured states. | [Coverage](../design/SCREEN_ACCEPTANCE_MATRIX.md), [visual review](../design/VISUAL_REVIEW.md) |
| H · World | Two additional fictional countries have playable four-club leagues and supporter organizations. A separate verified directory covers nine real clubs and their cities. Five simulated seasons produced 370 matches, eight starting groups and 32 to 64 supporters. | [Regional scenarios](../qa/GAMEPLAY_SCENARIOS.md), local receipt `terrace4-world-five-year-soak.txt` |
| I · Consequences | Factions, succession, contested branch formation, closure and refounding retain dated records. Five seasons with NPC activity produced 134 paid matchday plans and ten exchanges. Control runs and reload check the effect of autonomous decisions. | [Lifecycle and finance checks](../qa/GAMEPLAY_SCENARIOS.md), [save checks](../qa/SAVE_COMPATIBILITY.md) |
| J · Engineering | Scoped expensive UI refreshes to visible pages and indexed passport restore. A 50-year slot opened in 4.584 s, previously 16.651 s on the same host. Three dated historical saves survived next-day replay. | [Measurements](../qa/PERFORMANCE_REPORT.md), [compatibility](../qa/SAVE_COMPATIBILITY.md) |
| K · Internal build | The ordinary Mac bundle opens the launcher. A separately instrumented bundle exercises regional startup and a paid campaign across two OS processes. The CI jobs provide independent Linux and Windows results. | [Platform checks](../qa/PLATFORM_VERIFICATION.md), [handoff](HANDOFF.md) |

This table records the original Directive 4 delivery. The subsequent [career, archive and pyramid work](../qa/THREE_PLAYABLE_PATHS.md) updates the career balance, administrative workspaces and two-tier world observations below.

## Readiness by area at the executable checkpoint

| Area | Judgment for internal play |
|---|---|
| Architecture | Campaign commands and private projections remain domain-owned. Several screens still share the Godot MainScene composition root. |
| Gameplay depth | Finance, exhibits, travel, matchdays and organizational continuity now affect each other. Sustained independent players are still needed to judge which career choices dominate. |
| World content | The playable regional circuit and the verified geographic directory work. The two added leagues have a fixed roster and a single tier. Larger national pyramids and other regions are future content. |
| Visual direction | The lived-in room, stand workshop, matchday, iceberg and archive give the game an identifiable supporter culture. The cashbook and the museum before its first acquisition retain a more functional character. |
| Assets | Runtime selections, internally staged references and source/rights status are recorded separately. Authentic documentary coverage and file-level release permissions are outstanding. |
| Performance | The measured Intel Mac handles the 50-year fixture. Archive and diary entry cost rose with their new contents. A separate density trial imported 1,000 synthetic clubs and placed 1,000 selectable markers. Marker setup cost 686 ms. Other hardware needs its own measurements. |
| Stability | Automated coverage includes 389 domain/persistence tests, native Godot scenarios, failure states and replay. Native Apple Silicon and an independent sustained human playthrough remain unverified. |
| Internal build | An isolated Intel Mac build, two-language screenshot gallery, integrity checks and platform workflows support internal evaluation. Public distribution is outside this handoff. |

Claude Code contributed in separate English-language Opus and Fable sessions. The provider's five-hour limit ended those sessions. Codex completed integration and runtime review. Claude Design's installed desktop and browser entry points did not start a design session. The source does not credit a Claude Design review.
