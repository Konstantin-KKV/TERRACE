# Feature Matrix

| ID | Feature | Priority | Phase | Status | Test Status | Visual Status |
|---|---|---|---|---|---|---|
| F-001 | Stable typed entity IDs | Critical | 0 | Implemented | Not yet tested | N/A |
| F-002 | Calendar and deterministic daily scheduling | Critical | 1 | Implemented | In progress | N/A |
| F-003 | Football club and fixture simulation | Critical | 1 | Implemented (seeded scores; fictional four-club pilot league) | In progress | N/A |
| F-004 | Organizations and governance | Critical | 1 | Playable organization selection and three governance choices | Independent Godot campaign check passed | Visual assessment pending |
| F-005 | Characters and membership | Critical | 1 | Playable roster, profiles, and recruitment | Independent Godot campaign check passed | Visual assessment pending |
| F-006 | Directional relationships | Critical | 1 | Foundation only | Automated tests passing (commands and event consequences) | N/A |
| F-007 | Financial transactions | Critical | 1 | Playable dues, expenses, and finance ledger | Automated and independent Godot campaign checks passed | Visual assessment pending |
| F-008 | Historical event records | Critical | 1 | Implemented | Independent Godot campaign verified that matchday and cooperation outcomes reach the historical record | Visual assessment pending |
| F-009 | Save/load | Critical | 1 | Implemented (JSON format v5, v1-v4 readable without season or choreography injection) | Automated tests passing (round trip, v1-v4 compatibility, deterministic continuation, player event decisions, matchday plans, midseason/completed league seasons, and pending/settled choreographies with organization relationships) | N/A |
| F-010 | Relationship Iceberg | Critical | 2 | Planned | Not started | Pending |
| F-011 | Choreography editor | High | 3 | Planned | Not started | Pending |
| F-012 | Personal career | High | 5 | Planned | Not started | Pending |
| F-013 | Event decisions (player pending choices, deterministic NPC resolution) | Critical | 2 | Implemented (pilot definitions; fixture events limited to home/away supporter organizations; minimal client panel) | Automated tests passing; harness month/year run; Godot headless UI smoke test (independent) | Layout not visually verified |
| F-014 | Matchday planning (home preparation, away rail/charter travel, deterministic attendance outcome) | Critical | 1 | Implemented for the fictional pilot and selected organization. One paid plan per fixture, applicable to all Red Stars league fixtures | Automated tests and headless Godot planning/save-load check passed with the league season | Visual assessment pending |
| F-015 | Pilot league season (four fictional clubs, paired-leg double round robin, projected standings with documented tie-breaks, single persisted completion record) | Critical | 1 | Implemented for one fictional season | Automated tests, two identical executable runs per harness mode, and a headless Godot season completion and reload check passed | Visual assessment pending |
| F-016 | Simple home-stand choreography | Critical | 1 | Two fictional layouts with solo and joint preparation, stored patterns and terms, and an outcome from matchday availability | Automated tests and independent headless Godot checks passed for joint preparation and solo fallback | Visual assessment pending |
| F-017 | Inter-organization proposal and organization relationship | Critical | 1 | Proposal, answer, and directional changes in trust, affinity, and reliability for organizations sharing a stand | Automated tests and independent headless Godot checks passed for acceptance, refusal, relationship changes, and reload | Visual assessment pending |
