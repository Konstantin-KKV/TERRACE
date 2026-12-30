extends "phase8_scarf_route.gd"

func deposit_cash(state: Dictionary) -> int:
    for group in state.Organizations:
        if group.Id == state.SelectedOrganizationId: return int(group.Cash)
    return -1

func can_pay_balance() -> bool:
    var settle := goods("settle") as Button
    return settle != null and settle.is_visible_in_tree() and not settle.disabled

func deposit_events(state: Dictionary, run: String, kind: String) -> Array:
    return state.History.filter(func(h): return h.Type == kind and run in h.RelatedEntityIds)

func deposit_ledger(state: Dictionary, base: Dictionary, settled: bool, stopped: bool) -> bool:
    var job: Dictionary = state.GoodsRuns[0]
    var owner: String = state.SelectedOrganizationId
    var rows: Array = state.Transactions.filter(func(t): return t.Category in ["Workshop goods", "Workshop return"] and (t.Source == owner or t.Destination == owner))
    var order := deposit_events(state, job.Id, "GoodsOrdered")
    var payment := deposit_events(state, job.Id, "GoodsSettled")
    var credit := deposit_events(state, job.Id, "GoodsStopped")
    if not need(rows.size() == 1 + int(settled) + int(stopped) and rows[0].Id == job.Debit and
        rows[0].Source == owner and rows[0].Amount == -19 and rows[0].Category == "Workshop goods" and
        order.size() == 1 and gid(order[0].Id) == gid(job.Receipt) and job.Debit in order[0].RelatedEntityIds and
        (job.Deposit.get("Paid") != null) == settled and (job.get("Stop") != null) == stopped and
        payment.size() == int(settled) and credit.size() == int(stopped),
        "Missing deposit, repeated event or incorrect ledger count"): return false
    if settled:
        var balance: Dictionary = job.Deposit.Paid
        if not need(balance.On == "2026-07-02" and balance.Amount == 65 and
            rows[1].Id == balance.Debit and rows[1].Id != job.Debit and rows[1].Source == owner and
            rows[1].Category == "Workshop goods" and rows[1].Amount == -65 and rows[1].Date == balance.On and
            gid(payment[0].Id) == gid(balance.Record) and payment[0].Date == balance.On and
            balance.Debit in payment[0].RelatedEntityIds, "The balance was not paid exactly once"): return false
    var returned := 0
    if stopped:
        returned = 65 if settled else 13
        if not need(job.Stop.On == ("2026-07-03" if settled else "2026-07-05") and job.Stop.Returned == returned and
            rows[-1].Category == "Workshop return" and rows[-1].Amount == returned and rows[-1].Destination == owner and
            rows[-1].Id == job.Stop.Credit and rows[-1].Date == job.Stop.On and
            gid(credit[0].Id) == gid(job.Stop.Record) and credit[0].Date == job.Stop.On and
            job.Stop.Credit in credit[0].RelatedEntityIds, "Refund differs from paid unfinished work"): return false
    return need(deposit_cash(state) == deposit_cash(base) - 19 - (65 if settled else 0) + returned,
        "Cash failed to reconcile with the deposit, settlement and refund")

func wait_until_expiry(initial: Dictionary, base: Dictionary) -> bool:
    if not await tap_good("close"): return false
    for i in 2:
        if not await use("campaign-advance-day"): return false
    var deadline := await snapshot()
    if not need(deadline.CurrentDate == "2026-07-04" and deadline.GoodsRuns == initial.GoodsRuns,
        "Work began or expired on the inclusive deadline"): return false
    if not deposit_ledger(deadline, base, false, false) or not await open_goods(): return false
    if not need(can_pay_balance(), "The last settlement day was lost"): return false
    if not await sheet_frame("04-balance") or not await tap_good("close"): return false
    if not await use("campaign-advance-day"): return false
    var expired := await snapshot()
    if not need(expired.CurrentDate == "2026-07-05" and expired.GoodsRuns[0].Lots == [] and
        deposit_events(expired, initial.GoodsRuns[0].Id, "GoodsReceived").is_empty(),
        "Unpaid stock appeared after the deadline"): return false
    if not deposit_ledger(expired, base, false, true): return false
    if not await open_goods() or not await tap_good("orders"): return false
    if not need(not can_pay_balance() and not goods("review").visible, "Expired order still editable"): return false
    if not await sheet_frame("05-stock"): return false
    return await tap_good("close")

func pay_and_stop(base: Dictionary) -> bool:
    if not await tap_good("settle"): return false
    var commit := goods("commit") as Button
    if not need(commit != null and commit.is_visible_in_tree() and not commit.disabled and "65" in commit.text,
        "Review did not identify the outstanding balance"): return false
    if not await sheet_frame("04-balance") or not await tap_good("commit"): return false
    if not need(not can_pay_balance(), "A second balance payment is available") or not await tap_good("close"): return false
    var paid := await snapshot()
    if not deposit_ledger(paid, base, true, false) or not need(paid.GoodsRuns[0].Lots == [],
        "The settlement day was counted as a production day"): return false
    if not await use("campaign-advance-day"): return false
    var delivered := await snapshot()
    var job: Dictionary = delivered.GoodsRuns[0]
    var entries := deposit_events(delivered, job.Id, "GoodsReceived")
    if not need(delivered.CurrentDate == "2026-07-03" and job.Lots.size() == 1 and job.Lots[0].Items.size() == 1
        and job.Lots[0].On == delivered.CurrentDate and entries.size() == 1 and gid(entries[0].Id) == gid(job.Lots[0].Record)
        and job.Lots[0].Items[0] in entries[0].RelatedEntityIds and delivered.Transactions == paid.Transactions,
        "Expected a single prepaid serial one day after settlement"): return false
    if not await restore() or not need(await snapshot() == delivered, "Load changed the first batch"): return false
    if not await open_goods(): return false
    var stock := goods("items") as Label
    if not need(not can_pay_balance() and stock != null and stock.is_visible_in_tree() and "1/6" in stock.text
        and gid(job.Lots[0].Items[0]).left(8) in stock.text.to_lower(), "Missing first serial on the shelf"): return false
    if not await sheet_frame("05-stock") or not await tap_good("review"): return false
    if not need("65" in (goods("commit") as Button).text, "Expected a refund for five unfinished scarves"): return false
    if not await tap_good("commit") or not await tap_good("close"): return false
    var stopped := await snapshot()
    return need(stopped.GoodsRuns[0].Lots == job.Lots and stopped.GoodsRuns[0].Deposit == job.Deposit,
        "Refund altered settlement or the delivered serial") and deposit_ledger(stopped, base, true, true)

func exercise() -> void:
    var expire := OS.get_cmdline_user_args().has("--expire")
    if not await activate(button("New campaign", "Новая кампания")): return
    if current_scene.find_child("nav-culture", true, false) == null: await scene_changed
    if not await use("nav-culture"): return
    (named("workshop-tabs") as TabContainer).current_tab = 0
    for i in 4: await process_frame
    var title := named("design-name-input") as LineEdit
    title.text = local("Six on the rail", "Шесть на перилах")
    title.text_changed.emit(title.text)
    if not await use("design-cut-cards"): return
    await move_cut(2)
    if not await use("design-save"): return
    var base := await snapshot()
    if not need(base.CurrentDate == "2026-07-01" and base.get("GoodsRuns", []) == [] and
        base.get("HeadquartersDecisions", []) == [] and deposit_cash(base) >= 84,
        "Expected a fresh campaign without a rented room"): return
    if not await open_goods() or not await pick("kind", 2) or not await pick("size", 1) or not await pick("qty", 0): return
    if not need(goods("deposit") == null or not goods("deposit").is_visible_in_tree(),
        "A single scarf incorrectly offers a deposit"): return
    if not await pick("qty", 2) or not await tap_good("deposit"): return
    var terms := (goods("details") as Label).text + " " + (goods("status") as Label).text + " " + (goods("deposit") as Button).text
    if not need((goods("deposit") as Button).button_pressed and "19" in terms and "65" in terms
        and "48" in terms and "84" in terms and local("labour 30","работа 30") in terms and local("setup 6","запуск 6") in terms
        and goods("sample").get_meta("mm") == Vector2i(1550, 190), "Missing initial or deferred amount"): return
    if not await sheet_frame("01-terms") or not await tap_good("private") or not await tap_good("review"): return
    if not need("19" in (goods("commit") as Button).text, "The confirmation charges the full run"): return
    if not await sheet_frame("02-deposit") or not await tap_good("commit") or not await tap_good("close"): return
    var initial := await snapshot()
    var order: Dictionary = initial.GoodsRuns[0]
    if not need(initial.FormatVersion == 169 and initial.GoodsRuns.size() == 1 and order.get("Bench") == null
        and order.get("Deposit") != null and order.Deposit.Due == "2026-07-04" and order.Quantity == 6 and order.PrivateUse
        and order.Proof.Kind == 2 and order.Proof.Large and gid(order.Proof.Design) == gid(base.StandDesigns[0].Id)
        and order.Rate.Setup == 6 and order.Rate.Material == 8 and order.Rate.Labour == 5 and order.Rate.DailyCapacity == 1
        and order.Lots == [], "Wrong order, artwork, rate or due date"): return
    if not deposit_ledger(initial, base, false, false) or not await use("campaign-advance-day"): return
    var pending := await snapshot()
    if not need(pending.CurrentDate == "2026-07-02" and pending.GoodsRuns == initial.GoodsRuns and
        pending.Transactions == initial.Transactions, "Goods were made or billed before settlement"): return
    if not await restore() or not need(await snapshot() == pending, "Loading changed the deposit"): return
    if not await use("nav-overview"): return
    var notice := named("hq-goods-balance") as Button
    if not need(notice != null and notice.is_visible_in_tree() and "65" in notice.text,
        "Missing balance in the headquarters"): return
    if not await shot("03-hq", notice) or not await use("hq-goods-balance"): return
    desk = current_scene.find_child("goods-desk",true,false) as Window
    if not need(desk != null and desk.visible and can_pay_balance(), "HQ opened a different order"): return
    if not await tap_good("close") or not await use("nav-culture"): return
    if not await open_goods() or not need(can_pay_balance(), "Missing warehouse settlement choice"): return
    if not await sheet_frame("03-pending"): return
    if expire:
        if not await wait_until_expiry(initial, base): return
    elif not await pay_and_stop(base): return
    var stopped := await snapshot()
    if not await restore() or not need(await snapshot() == stopped, "Loading repeated a debit or refund"): return
    if not await open_goods() or not await tap_good("orders"): return
    if not need(not can_pay_balance() and not goods("review").visible and not goods("commit").visible and
        goods("refund").is_visible_in_tree(), "A stopped run still allows a payment or repeated refund"): return
    var credit := goods("refund") as Button
    var payment_link := goods("balance") as Button
    if not need(credit.text == local("Refund slip","Чек возврата") and not credit.tooltip_text.is_empty()
        and payment_link.is_visible_in_tree() == (not expire), "Unclear refund or wrong payment link"): return
    if not expire:
        if not need(payment_link.text == local("View final payment receipt","Открыть чек доплаты") and
            local("Copy no. ", "Экземпляр № ") in (goods("items") as Label).text, "Unlabelled receipt or copy"): return
        if not await tap_good("balance",true): return
        var doc := named("archive-open-document")
        if not need(doc != null and doc.get_meta("history_id","") == gid(stopped.GoodsRuns[0].Deposit.Paid.Record)
            and await snapshot() == stopped, "Opening a receipt charged again or opened the wrong instalment"): return
        if not await use("nav-culture") or not await open_goods() or not await tap_good("orders"): return
    var overdue := local("Payment overdue","Срок доплаты истёк") in (goods("details") as Label).text
    if not need(overdue == expire, "Mixed up manual stop and overdue deposit"): return
    if not await sheet_frame("06-reloaded") or not await tap_good("refund"): return
    var archive := named("archive-open-document")
    if not need(archive != null and archive.get_meta("history_id", "") == gid(stopped.GoodsRuns[0].Stop.Record)
        and archive.get_meta("paper_kind", "") == "workshop-goods", "Wrong stopped batch receipt"): return
    if not await shot("07-credit", named("archive-desk")): return
    var run: Dictionary = stopped.GoodsRuns[0]
    var payment: String = run.Debit if expire else run.Deposit.Paid.Debit
    var note: String = gid(run.Receipt) if expire else gid(run.Deposit.Paid.Record)
    if not await use("archive-payment-"+gid(payment)) or not await use("ledger-open-record"): return
    var paid_record := named("archive-open-document")
    if not need(paid_record != null and paid_record.get_meta("history_id","")==note and
        paid_record.get_meta("paper_kind","")=="workshop-goods","The ledger opened the wrong instalment"): return
    if not await shot("08-payment",named("archive-desk")) or not await use("nav-overview"): return
    var gone := named("hq-goods-balance") as Button
    if not need(gone==null or not gone.is_visible_in_tree(),"Payment reminder survived closure"): return
    if not await use("campaign-advance-day"): return
    var final := await snapshot()
    if not need(final.GoodsRuns == stopped.GoodsRuns, "A stopped order resumed production"): return
    if not deposit_ledger(final, base, not expire, true): return
    print("GODOT DEPOSIT PASS ", local("EN", "RU"), " ", root.size, " initial=19 ",
        "balance=0 delivered=0 refund=13 kept=6 reload=2" if expire else "balance=65 delivered=1 refund=65 kept=19 reload=3")
