# Relationships, assembly and the supporting campaign routes

The reference pairs are Design Kit plate 08 with the live Relationships page and plate 05 with the live Assembly page from revision `3148794`. Compare the sparse pilot on 1 July 2026 in Russian at 1280 × 720 before judging later states. Repeat in English and at 1920 × 1080. The private library setup is documented in [the asset usage matrix](ASSET_USAGE_MATRIX.md#playable-local-art-edition).

| Screen | Problem visible in the earlier frame | Native composition and interaction |
|---|---|---|
| Relationships | A preselected dossier removed map width even when the observer had one public tie. Filter rows and the lower register competed with the waterline. | The chart opens across the workspace, showing the documented Railway Terrace Group tie. Existing evidence determines the tiers and labels. Pointer selection or keyboard activation opens the dossier. Escape and the map button restore the overview. Source badges and baked connectors are removed from the plate. |
| Assembly | The photograph sat below a roster and competed with charter and recruitment forms. It was hard to find the current question. | A 1.85:1 horizontal spread pairs the photo and named seats with the question, decision rule and available commands. The source rectangle on plate 05 is (209,154,1034,277). Actual positions, vote weights and candidate status come from governance. The participant roll and administration each open separately. |
| Stand preparation | Reaching the right match and checking a saved composition required changing contexts and reselecting it. | A fixture-specific desk action opens the sector editor. The material workbench and preview use the same editable layers. The selected revision can be booked for the fixture. The played fixture reads the attendance and outcome persisted by the simulation. |
| Cashbook, away ticket and archive | A payment opened the fixture, but the ticket did not identify its original booking record. | The selected receipt names the fixture. A paid booking shows its funding source and links to the actual confirmation record. A cancelled booking retains a separate cancellation record. |
| Career, fanzine and museum | A signed issue could be published and read, but the museum did not expose a paper collection. | A printed issue opens the museum's edition archive filtered to its actual signer. The archive uses the publishing group's issues, supports collectively signed editions and links back to the original publication record. Accession counts for banners and souvenirs stay independent. |

## Checks

- `tools/qa/iceberg_design_route.gd` exercises the single known connection, selection, evidence and focus return. `relationship_iceberg_route.gd` and the dense archive route cover later evidence and observer changes.
- `tools/qa/assembly_table_route.gd` covers the starting assembly, a declared position, silence, an actual nonvoting candidate and declared indecision. The existing assembly pointer route follows the matter from proposal to campaign outcome.
- `tools/qa/terrace_display_chain_route.gd` builds a three-layer stand design from the Group Room, books its saved sector revision and checks the result and campaign reload.
- `tools/qa/veyland_campaign_route.gd --serrandia-pyramid` follows a real rail payment from the cashbook through the ticket to the archived confirmation. The archive's selected ID must equal the booking's saved confirmation ID.
- `tools/qa/career_duties_route.gd --edition-walk` publishes as a named supporter, opens the signed museum copy and the original publication record, and returns to the edition. The route compares issue, signer and history identifiers against the isolated campaign save.

The editable visual studies, private source comparisons, captured windows and test build are delivered locally in `TERRACE-Design-Pass-2`. No source photographs are embedded in these repository changes.
