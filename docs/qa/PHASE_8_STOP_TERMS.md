
# V221 · Review the work as well as the refund

The simulation now binds each authorization to the owner, run, opening record, settlement, units ordered and received, latest delivery and sale. The same 10-unit return can mean cancelling an unpaid three-scarf reservation or stopping the last item after two deliveries. Tests submit the old terms against the latter batch and confirm no mutation, then allow one valid stop. Reopening recalculates terms. No new save fields.

On the quote, selecting an advance keeps physical size, number, material, labour, setup, production rate, amount payable, balance, deadline and latest readiness visible. The closed run and refund record distinguish an expired deposit from a manual stop.

- 52 focused tests in pages422, 19 observer checks in observer423. Native paired326 / run-2ihc7dl6 passed holdpay and holdend in both locales. Six 1550×190 mm scarves cost material 48 + labour 30 + setup 6 = 84. First payment 19. After expiry 13 comes back. With settlement 65 and one delivery, stopping returns 65 and keeps the finished serial. Reload and ledger drill-through passed.
- Native studio424 passed workshop_goods and bench in both languages. Standard order 28, three received, 12 returned, personal purchase 4, two left. Room-assisted order 87, two received, 52 returned. No duplicate money on reload.
- Cumulative observer inventory restats149 checks 702 retained case/language records and 5,182 images across multiple builds. Eight native sessions above ran against this change. Scope is the local goods printer, not a quotation for every kind of display.
