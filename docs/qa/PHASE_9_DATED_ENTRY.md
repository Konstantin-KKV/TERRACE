# Why home dates stopped appearing in one passport

See PHASE_9_DATED_ENTRY.csv, PHASE_9_RULINGS.md, PHASE_9_HOME_CLOCK.md and PHASE_9_SENIORS.md. This is one fictional Danube circuit with dated legislation and a fixed weekly spending policy. The seed measured here says nothing about actual national policy.

## Matched decisions

The 101 / 2026 road supporter had 45 home visits after 10 years and still had 45 at year 50. The archive was intact. Log the identification predicate, the application blocker, the actual decision, the predicate after it and the subsequent ticket offers at each review. Branch only at an eligible registration when there is enough cash for both the fee and a week of essentials. Keep the existing fare policy in both arms. Every week looks at the earliest applicable match in the next seven days. It does not attend every match on the sporting calendar.

Both started from the same bytes on 29 September 2032 (first applicable quote for the fixture of 3 October). All preceding decision lines and all 965 fixture/date pairs match. The control matched the earlier uninstrumented road saves in economy216 for all five years sampled. The comparison used the instrumented harness in economy226 before the explanation changed. Both arms were repeated after the change through 10 years in economy230. The initial gate save and all six 1, 5 and 10 year saves matched byte for byte. The control's quote trace now identified 20 specific Fan ID refusals. The text of the refusal is outside the save.

| Through 1 July 2076 | No application | Personal application |
|---|---:|---:|
| Unmet credential on a home / away quote | 418 / 63 | 0 / 0 |
| Unavailable offers for all reasons | 503 | 53 |
| Available but outside spending policy | 85 | 411 |
| Personal tickets used | 377 | 501 |
| Stamps from other attendance | 1 | 12 |
| Home / away visits | 45 / 333 | 356 / 157 |
| Grounds | 18 | 17 |
| Ticket spend | 11529.43 | 12379.64 |
| Credential spend | 0 | 8 |
| Balance | 923.37 | 65.16 |

The first price is 8 from the supporter's own money and one hour today. The ticket costs 22.66 separately. After 62.78 at the start, registration leaves 54.78 and buying both leaves 32.12. More visits draw down the travel budget. The registered supporter misses more away games and finishes with one fewer ground. Neither path missed a household payment. This is an opportunity cost for this strategy. It cannot establish an ideal play style.

## Implementation and reproduction

Quote the selected fixture using the existing entry predicate. A voluntary absence, suspended club or applicable boycott takes priority over an identity charge. Distinguish the host's document from a card available here. The personal ticket sheet shows the stadium, match date, registration time, separate cost, combined budget including the fee and the household shortfall when relevant. Only an explicit registration can charge the fee. The supporting association never pays for a personal application. A first draft understated the total by 8 on the blocked quote. The revised screenshot and the saved ledger must agree. Keep the earlier return path for previously purchased tickets.

Use `--regional-budget 50 101 2026 road ROOT/101-2026-road` and the same command with `registered-road` for the policy and directory suffix. Run `python3 -B tools/qa/phase9_dated_entry.py ROOT fresh.csv`. The reader verifies identity, money, one hour, commitment, issue, policy, transaction and held card alongside the weekly decisions, stamps and compressed reloads. No personal player data is used.

## Native paths and regression

In studio230 both locales resumed a copy of the pre-decision save. One route deliberately did nothing. The other made the two independent purchases. On 3 October exactly the paid arm earned a stamp. Reloading preserved the outcome. The 2026 pilot regression also recovered the 22-unit fare or kept the prepaid pass by registering. Eight runs and 18 captures. The initial September routes used standard type, independent of launch flags. Only the July return route requested and applied larger type here.

In studio231 the updated week can open the same requirement directly from the selected Sunday. It is an informational link. The user can reread the actual ticket without triggering a deadline, spending money or placing keyboard focus on a payment. Both pointer and keyboard routes asserted the date, focus on the heading, full visibility of the heading and registration control and identical saved state. Another two purchased a ticket from a fresh isolated copy and repeated the admission check. Actual scale logged at 1.0 and 1.25, RU 1280×720 and EN 1920×1080. Six runs and 14 captures.

Solution and follow-up client builds passed. 449 simulation, 423 focused persistence and 80 Python checks passed including wrong payer, expiry of the quote window, missing command, forged sponsor and an incorrect charge. Other regional pairs and broader controls remain separate work.
