extends "supporters_week_route.gd"

func compact_id(value: Variant) -> String:
    return str(value).replace("-", "").to_lower()

func select_payment(transaction: String) -> bool:
    var list := named("cashbook-movements") as ItemList
    var paper := named("cashbook-receipt")
    for row in list.item_count:
        list.select(row)
        list.item_selected.emit(row)
        if str(paper.get_meta("transaction_id", "")) == transaction:
            list.ensure_current_is_visible()
            return true
    return need(false, "Transaction missing from the current organization's cashbook")

func source_is(history: String) -> bool:
    return need(str(named("archive-open-document").get_meta("history_id", "")) == history, "Opened another history record")

func file_payment(transaction: String, history: String, name: String) -> bool:
    if not select_payment(transaction): return false
    var source := named("ledger-open-record") as Button
    if not need(str(source.get_meta("history_id")) == history, "Receipt points to another archive record"): return false
    await shot(name + "-receipt", named("cashbook-movements").get_parent().get_parent().get_parent() as Control)
    if not await choose(source) or not source_is(history): return false
    await shot(name + "-source", named("archive-desk"))
    if not await choose(named("archive-return-to-source") as Button): return false
    return need(str(named("cashbook-receipt").get_meta("transaction_id")) == transaction, "Back link changed the payment")

func add_filed_expenses() -> bool:
    var purpose: LineEdit
    for field in current_scene.find_children("*", "LineEdit", true, false):
        if field.is_visible_in_tree() and field.placeholder_text == local("Spending purpose", "Назначение расхода"):
            purpose = field
    if not need(purpose != null, "Missing expense slip"): return false
    var amount := purpose.get_parent().find_children("*", "SpinBox", false, false)[0] as SpinBox
    amount.value = 1
    for i in 15:
        purpose.text = local("Telephone call to the away supporters' railway booking desk", "Междугородний звонок в железнодорожную кассу для выездных болельщиков") + " · " + str(i + 1)
        if not await choose(button("Spend", "Оплатить")): return false
    return true

func bookmarked_return(transaction: String, history: String) -> bool:
    var area := named("campaign-scroll") as ScrollContainer
    var year := named("archive-year") as OptionButton
    var index := named("archive-records") as ItemList
    var search := named("archive-search") as LineEdit
    year.select(year.get_item_index(2026))
    year.item_selected.emit(year.selected)
    search.text = "2026-07-01"
    search.text_changed.emit(search.text)
    var selected := -1
    for row in index.item_count:
        index.select(row)
        index.item_selected.emit(row)
        if str(named("archive-open-document").get_meta("history_id", "")) == history:
            selected = row
            break
    if not need(selected > 9, "The booked document must sit below the first screen of actual records"): return false
    index.ensure_current_is_visible()
    var paper := named("archive-payment-" + transaction) as Button
    if not need(paper != null and paper.is_visible_in_tree(), "Missing typed source"): return false
    await shot("archive-before-return", named("archive-desk"))
    paper.grab_focus()
    area.ensure_control_visible(paper)
    await process_frame
    var outer := area.scroll_vertical
    var inner := index.get_v_scroll_bar().value
    if not need(inner > 0 and outer > 0, "Scroll was never exercised"): return false
    if not await choose(paper): return false
    if not need(str(named("cashbook-receipt").get_meta("transaction_id")) == transaction, "Archive selected a different payment"): return false
    if not await choose(named("ledger-return-to-index") as Button): return false
    for frame in 3: await process_frame
    if not need(source_is(history) and year.get_selected_id() == 2026 and search.text == "2026-07-01" and index.has_focus() and index.get_selected_items()[0] == selected,
        "Index row, owner, year, exact date or keyboard focus changed during return"): return false
    if not need(absf(inner-index.get_v_scroll_bar().value) < 2 and absi(outer-area.scroll_vertical) <= 1,
        "Index scroll changed: book %s→%s, list %s→%s" % [outer,area.scroll_vertical,inner,index.get_v_scroll_bar().value]): return false
    if not await choose(named("nav-overview") as Button) or not await choose(named("nav-records") as Button): return false
    for frame in 3: await process_frame
    if not need(source_is(history) and year.get_selected_id() == 2026 and search.text == "2026-07-01" and index.get_selected_items()[0] == selected and absf(inner-index.get_v_scroll_bar().value) < 2 and absi(outer-area.scroll_vertical) <= 1, "Leaving the workspace discarded the dated reading position"): return false
    print("Archive bookmark: date=", search.text, " year=", year.get_selected_id(), " row=", selected, " page scroll=", outer, " index scroll=", inner, " history=", history)
    return true

func exercise() -> void:
    if not await launch(): return
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
    var start := await save_state()
    if not await choose(named("nav-records") as Button): return
    await shot("opening", named("cashbook-opening"))
    if not await open_trip() or not await choose(button("Compare options in the Group Room  →", "Сравнить варианты в штабе  →")): return
    if not await choose(button("Group rail tickets", "Групповые билеты на поезд")): return
    var pay: Button
    for candidate in current_scene.find_children("*", "Button", true, false):
        if candidate.is_visible_in_tree() and candidate.text.begins_with(local("Pay ", "Оплатить ")) and local("Group rail tickets", "Групповые билеты на поезд") in candidate.text:
            pay = candidate
    if not await choose(pay) or not await open_trip(): return
    var paid := await save_state()
    var plan: Dictionary = paid["MatchdayPlans"][0]
    var booking_id := compact_id(plan["ConfirmationHistoryId"])
    var ticket_id := compact_id(plan["TransactionId"])
    if not need(is_equal_approx(float(plan["Cost"]), 81.84) and is_equal_approx(cash(start)-cash(paid),81.84), "Paid fare differs from opening cash less 81.84"): return
    if not await choose(named("nav-records") as Button) or not await file_payment(ticket_id, booking_id, "paid-ticket"): return
    if not await open_trip() or not await choose(named("matchday-cancel-travel") as Button): return
    var confirm := current_scene.find_child("cancel-away-travel-dialog", true, false) as ConfirmationDialog
    if not need(confirm != null and confirm.visible, "Cancellation preview missing"): return
    confirm.get_ok_button().pressed.emit()
    await process_frame
    var settled := await save_state()
    var cancelled: Dictionary = settled["MatchdayPlans"][0]["Cancellation"]
    var refund_id := compact_id(cancelled["RefundTransactionId"])
    var credit_history := compact_id(cancelled["HistoryId"])
    if not need(ticket_id != refund_id and credit_history != booking_id and is_equal_approx(float(cancelled["Refund"]),40.92)
        and is_equal_approx(cash(settled),cash(start)-81.84+40.92), "Refund does not match the saved cash movement"): return
    if not await choose(named("nav-records") as Button): return
    if not need(str(named("cashbook-latest-posting").get_meta("transaction_id")) == refund_id, "Opening posted a different latest transaction"): return
    var display := (named("cashbook-spendable") as Label).text.replace(",", ".").to_float()
    if not need(is_equal_approx(display,cash(settled)), "Spendable cash doesn't match saved balance"): return
    await shot("cash-after-refund", named("cashbook-opening"))
    if not await file_payment(refund_id, credit_history, "refund"): return
    var twin := named("cashbook-related-payment") as Button
    if not need(str(twin.get_meta("transaction_id")) == ticket_id and "81.84" in twin.text.replace(",", "."), "Credit note lacks its original ticket"): return
    if not await choose(twin) or not need(str(named("cashbook-receipt").get_meta("transaction_id")) == ticket_id and str(twin.get_meta("transaction_id")) == refund_id, "Credit did not open its original debit"): return
    if not await choose(twin): return
    var form := named("cashbook-payment-paper")
    if not need(form.is_visible_in_tree() and str(form.get_meta("paper_form")) == "credit-note" and
        str(form.get_meta("transaction_id")) == refund_id and str(form.get_meta("original_transaction_id")) == ticket_id and
        str(form.get_meta("booked_fare")) == "81.84" and str(form.get_meta("returned")) == "40.92" and
        str(form.get_meta("kept")) == "40.92" and named("payment-credit-kept").is_visible_in_tree(),
        "Credit note did not reconcile the saved fare, refund, retained value and original receipt"): return
    if not await choose(named("nav-overview") as Button) or not await choose(named("hq-rent-room") as Button) or not await choose(named("nav-records") as Button): return
    await shot("next-commitment", named("cashbook-opening"))
    if not need(named("cashbook-after-next-payment") != null or named("cashbook-shortfall") != null, "Missing balance following the next commitment"): return
    if not await add_filed_expenses() or not await bookmarked_return(refund_id, credit_history): return
    if not failed: print("GODOT DATED RECEIPTS PASS ", local("EN","RU"), " opening=",cash(start)," paid=",float(plan["Cost"])," refund=",cancelled["Refund"]," cash=",cash(settled)," ticket=",ticket_id," refund_tx=",refund_id," booking_history=",booking_id," credit_history=",credit_history)
