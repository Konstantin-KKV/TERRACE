# World and calendar · reading the four papers

From the world workspace, open a paper using the row above the next fixture. The map and calendar stay mounted behind the paper. Return by the map button or Escape. Keyboard focus and scroll should land on the originating link. Selecting a primary department starts at its normal entry point.

| Paper | Campaign data | Action to check |
| --- | --- | --- |
| League table | Competition and season pickers, ranking, next round or last scores | Open the club's next scheduled fixture. Check completed results alongside the new season opening. A campaign with no seasons hides this link. |
| Exchanges | Organizing and attendance quotes, offers, available cash and the programme register | Compare hosting and travelling for one partner. Follow the proposed decision to the actual booking. |
| Club access | Ground, home fixtures, owner, federation review and boycott status | Follow the transfer. Read the resulting notice and open a home fixture. |
| Regional economy | Depot dates, current rates, dues and the next away quote | Compare the dated ticket with the one in the season desk. Both call the same preview. |

The two development photographs of the railway and the two ground views are optional. The runtime can draw the station clock and stand in Godot without the private library. Any time shown by the drawn clock is illustrative. The dates and prices on the paper are authoritative.

## Regression routes

- The inner route in `tools/qa/document_reading_route.gd` opens all four links, tests returning from the calendar with Escape, follows both notices, checks the away fixture identity and opens a home plan.
- The full `screen_catalogue.gd` route visits these papers explicitly. Its frame count depends on scroll height and language.
- The season continuation and two-division routes open the table before reading results. The low-budget pointer route tests an exchange from a different campaign group.

The [previous inspection map](MAC_DESIGN_260.md) covers adjacent areas. Candidate files, relationships, the workshop, personal duties, accounts and museum records still use their earlier layouts.
