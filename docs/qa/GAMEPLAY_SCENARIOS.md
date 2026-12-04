# Gameplay scenarios

- Start from the headquarters as a group organizer. Read the steward's list, resolve the council item and open the next home fixture. Draw a stand design, undo a change, restore it, save it and confirm the same dated fixture. Advance to the result and read its history.
- Start in the lowest-budget group. Compare available plans and study which dues, time and attendance constraints change the outcomes.
- Start a personal career. Book a study activity, move time forward and reopen the saved biography by keyboard.
- Start the Northern Circuit. Inspect Norhaven competitions and away travel, run an exchange and continue into a new season.
- Print a fictional small-run issue. Inspect the ledger and file, reopen the save and switch to an unrelated group.
- Open the relationship dossier as two separate groups. Search known claims by content and confidence and confirm that inaccessible claims never enter the result list.


- Make a new banner and pay for a home fixture. Book the banner, advance to the match, inspect wear, then pay to restore it. Reopen the campaign and inspect its original appearance and restoration receipt.

## Regional campaigns and organizational continuity

| Scenario | What to exercise | Verified result |
|---|---|---|
| Launch and navigate | Choose Regional circuit, start in Puerto Calandra, save and open the atlas. | Native Godot routes in English and Russian open the correct club, save six calendars and show Puerto Calandra and Coraine. Run `veyland_campaign_route.gd` with `--regional-circuit`. |
| Compare regional budgets | Inspect the regional rates and rent a room. Compare deposit, recurring rent, fit-out, travel, income and group dues. | Serrandia starts with transport/materials/income/dues multipliers of 1.18/0.92/0.89/0.92. Lorvenne uses 0.96/1.14/1.12/1.08. These are authored game-balance assumptions. A tenancy keeps its original deposit and rent. Each new fit-out receives its own current quote. |
| Follow an independent exchange | Advance without managing the other groups through a regional season. Inspect the agreement, both groups' paid bookings and their attendance. | Host and visitor check funds, prior trust, other commitments and membership. Each pays its own matchday costs. The selected association and its affiliated branch remain under player control. `RegionalCampaignContinuationTests` checks the agreement, payments and later intake after reload. |
| Follow a governed split | Found a self-governing branch, give it a restricted allocation, refuse repeated redesignations and switch to an unrelated group. Advance to the monthly accounts date after the disagreement has persisted for at least 14 days. | The ordinary branch vote decides the outcome. An NPC proposal seeks to return unspent allocations. Member backing, accounts, prior votes and the historical identity of both groups persist. Controlling the parent prevents an autonomous split. `BranchesFinancePersistenceTests` covers both paths and a negotiated repayment after a manual split. |
| Close and reconvene | Allow every participating member of an NPC association to leave active work and its leadership to become vacant. Follow monthly minutes and later local intake. | A 90-day notice precedes closure. Open obligations, funds, bookings, tenure and unresolved governance can defer it. Refounding requires a new local intake, a returning convener and two willing supporters with recorded ties. The same group ID, treasury, ownership and previous roster survive. `OrganizationContinuityTests` checks ordinary commands, reload and reconstitution. |
| Build on a museum exhibition | Hold a cultural event, keep its souvenir and attend a cross-border exchange with a partner. Exhibit the souvenir for at least seven days and close the exhibition. | A named attendee can receive a letter. Fourteen days later an eligible partner with sufficient trust may send an invitation. The owner can decline or pay for a shared evening from a valid account. The resulting community event, receipt and relationship evidence survive reload. A third group cannot read the correspondence. `ExhibitionExchangeTests` exercises the paid route. |

A campaign with explicit country economic profiles or the new lifecycle/correspondence records requires save format 25 or a later applicable format. Previous campaigns keep their existing economics and their historical ledgers. The two fictional regional leagues have fixed four-club rosters. Real-world catalog entries do not imply a simulated season or invented supporter history.
