# Feature Matrix

| ID | Feature | Priority | Phase | Status | Test Status | Visual Status |
|---|---|---|---|---|---|---|
| F-001 | Stable typed entity IDs | Critical | 0 | Implemented | Not yet tested | N/A |
| F-002 | Calendar and deterministic daily scheduling | Critical | 1 | Implemented | In progress | N/A |
| F-003 | Football club and fixture simulation | Critical | 1 | Implemented | In progress | N/A |
| F-004 | Organizations and governance | Critical | 1 | Foundation only | Not yet tested | N/A |
| F-005 | Characters and membership | Critical | 1 | Foundation only | Not yet tested | N/A |
| F-006 | Directional relationships | Critical | 1 | Foundation only | Automated tests passing (commands and event consequences) | N/A |
| F-007 | Financial transactions | Critical | 1 | Foundation only | Not yet tested | N/A |
| F-008 | Historical event records | Critical | 1 | Implemented | In progress | N/A |
| F-009 | Save/load | Critical | 1 | Implemented (JSON format v3, v1/v2 readable) | Automated tests passing (round trip, v1/v2 compatibility, deterministic continuation, player event decisions, and matchday plans) | N/A |
| F-010 | Relationship Iceberg | Critical | 2 | Planned | Not started | Pending |
| F-011 | Choreography editor | High | 3 | Planned | Not started | Pending |
| F-012 | Personal career | High | 5 | Planned | Not started | Pending |
| F-013 | Event decisions (player pending choices, deterministic NPC resolution) | Critical | 2 | Implemented (pilot definitions; fixture events limited to home/away supporter organizations; minimal client panel) | Automated tests passing; harness month/year run; Godot headless UI smoke test (independent) | Layout not visually verified |
| F-014 | Matchday planning (home preparation, away rail/charter travel, deterministic attendance outcome) | Critical | 1 | Implemented for the fictional pilot and selected organization. One paid plan per fixture | Automated tests passing, identical month/year harness repeats, and a headless Godot planning and save/load check | Visual assessment pending |
