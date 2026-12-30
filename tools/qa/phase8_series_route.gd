extends "phase8_publication_route.gd"

func series_receipt(title: String, author: String, frame: String) -> bool:
    if not await ensure_press(): return false
    var credit := current_scene.find_child("print-series-receipt", true, false) as Label
    if not check(credit != null and credit.is_visible_in_tree() and title in credit.text and author in credit.text,
        "Missing issue title or the reader's signed credit"): return false
    return await capture_folio(frame, credit)

func paid_once(state: Dictionary, reply: Dictionary, order: Dictionary) -> bool:
    var costs: Array = state.Transactions.filter(func(t): return t.Category == "Personal: Independent publication")
    var fees: Array = state.Transactions.filter(func(t): return t.Category == "Personal: Column fee")
    var proof: Array = state.History.filter(func(h): return h.Id == order.Id.Value)
    return check(costs.size() == 1 and costs[0].Amount == order.Transfer and costs[0].Date == order.Day
        and fees.size() == 1 and fees[0].Amount == 2 and fees[0].Destination == reply.Reader.Value
        and proof.size() == 1 and proof[0].Type == "IndependentPrint" and proof[0].Date == order.Day
        and proof[0].RestrictedTo == [] and costs[0].Id in proof[0].RelatedEntityIds,
        "Missing private order receipt, wrong contributor or duplicate payments")

func enter_series_title(title: String) -> bool:
    var field := current_scene.find_child("print-title", true, false) as LineEdit
    if not check(field != null and field.is_visible_in_tree() and field.editable, "No editable title"): return false
    field.grab_focus()
    field.select_all()
    for i in title.length():
        var key := InputEventKey.new()
        key.unicode = title.unicode_at(i)
        key.pressed = true
        root.push_input(key)
        key = key.duplicate()
        key.pressed = false
        root.push_input(key)
    for i in 4: await process_frame
    return check(is_instance_valid(field) and field.text == title, "Title reverted on input")

func run() -> void:
    var profile := "terrace-series-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start scene unavailable"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")):return
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true):return
    if not await click("campaign-career-mode",true):return
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(choose("Aida Karimova","Аида Каримова")):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as Aida Karimova","Начать за: Аида Каримова")):return
    if not await click("read-reporting",true) or not await click("press-next",true):return
    if not await click("trip-HomeTicket",true) or not await click(choose("To next fixture","К матчу")):return
    if not await click("read-reporting",true):return
    if not await write_note(choose("Our row stayed until the lights went out.","Наш ряд остался, пока не погас свет.")):return
    if not await click("press-draft",true) or not await click("press-publish",true):return
    if not await click("press-share",true):return
    var now := find_button("print-order",true)
    if not check(now!=null and now.disabled,"Sold an issue before overnight reader mail"):return
    if not await click(choose("+1 day","+1 день")) or not await ensure_press():return
    var before := await read_pointer_save()
    var dispatch: Dictionary = before.PersonalCareer.Press.Reports[0]
    if not check(before.CurrentDate == "2026-07-11" and dispatch.Post.get("Reply") != null
        and before.PersonalCareer.Press.get("Publication", []) == [], "Expected an unsolicited public letter"): return
    var reply: Dictionary = dispatch.Post.Reply
    var title := choose("After the whistle", "После свистка")
    if not await click("print-series", true) or not await enter_series_title(title): return
    if not await choose_quote("print-delay", 2) or not await choose_quote("print-column", 1): return
    if not await choose_quote("print-supplier", 0) or not await choose_quote("print-quantity", 8): return
    if not await choose_quote("print-price", 3): return
    if not await capture_folio("01-series.png", current_scene.find_child("print-series", true, false) as Control): return
    if not await click("print-order", true): return
    var initial := await read_pointer_save()
    var ledger: Array = initial.PersonalCareer.Press.Publication
    if not check(ledger.size() == 1 and ledger[0].get("Series") != null, "Missing first issue on the print order"): return
    var order: Dictionary = ledger[0]
    var series: Dictionary = order.Series
    if not check(series.Plan.Title == title and series.Plan.Delay == 2 and series.Number == 1
        and series.Fee == 2 and series.Byline == reply.Byline and order.Readers == 1
        and series.Contributor == reply.Reader and series.Plan.Letter == reply.Id and reply.Voice != 2
        and order.Price == 3 and order.Quantity == 8 and order.Stock == 0 and order.get("Contract") == null
        and order.Day == "2026-07-11" and order.Due == "2026-07-15" and is_equal_approx(order.Expense, 15.60 + 5.0)
        and order.Transfer == -order.Expense and order.Till == 0 and initial.PersonalCareer.Press.Reports[0] == dispatch,
        "Wrong author, edition, charge, due date or rewritten article"): return
    if not paid_once(initial, reply, order): return
    if not await click("campaign-load-command", true) or not await series_receipt(title, reply.Byline, "02-paid.png"): return
    if not check(await read_pointer_save() == initial, "Loading an undelivered issue changed the order"): return
    for i in 3:
        if not await click("campaign-advance-day", true): return
    var waiting := await read_pointer_save()
    if not check(waiting.CurrentDate == "2026-07-14" and waiting.PersonalCareer.Press.Publication == ledger,
        "Copies arrived on the old delivery date"): return
    if not await click("campaign-advance-day", true): return
    if not await series_receipt(title, reply.Byline, "03-delivery.png"): return
    var delivered := await read_pointer_save()
    var register: Array = delivered.PersonalCareer.Press.Publication
    if not check(register.size() == 2 and register[0] == order and register[1].Action == 1,
        "Expected a single opening sale without repricing the order"): return
    var sale: Dictionary = register[1]
    if not check(delivered.CurrentDate == order.Due and sale.Day == order.Due and sale.Fixture == order.Fixture
        and sale.Sold == mini(8, int(sale.Demand)) and sale.Stock == 8 - sale.Sold and sale.Discarded == 0
        and sale.Revenue == sale.Sold * 3 and sale.Till == sale.Revenue and
        (sale.get("Due") == ("2026-07-21" if sale.Stock > 0 else null)), "Stock, till or next stall date do not balance"): return
    if not paid_once(delivered, reply, order): return
    if not await click("campaign-load-command", true) or not await series_receipt(title, reply.Byline, "04-restored.png"): return
    if not check(await read_pointer_save() == delivered, "Opening sale rerolled on load"): return
    if not await click("print-book", true) or not await click("print-transfer-Order", true): return
    var debit := current_scene.find_child("career-cash-highlight", true, false) as Control
    var cash: Dictionary = delivered.Transactions.filter(func(t): return t.Category == "Personal: Independent publication")[0]
    if not check(debit != null and debit.is_visible_in_tree() and str(debit.get_meta("transaction_id", "")) == cash.Id,
        "Issue accounts linked to the wrong capital payment"): return
    if not await capture_folio("05-order.png", debit) or not await click("read-career-path", true): return
    if not await click("career-path-Life", true): return
    var list := current_scene.find_child("career-path-events", true, false) as ItemList
    if not check(list != null and list.is_visible_in_tree(), "Missing private history"): return
    var selected := -1
    for i in list.item_count:
        if choose("Printer paid", "Типография оплачена") in list.get_item_text(i): selected = i
    if not check(selected >= 0, "Paid print order absent from history"): return
    list.select(selected)
    list.item_selected.emit(selected)
    for i in 5: await process_frame
    var receipt := current_scene.find_child("career-path-detail", true, false) as Control
    if not check(receipt != null and str(receipt.get_meta("history_id", "")).replace("-", "") == order.Id.Value.replace("-", ""),
        "Career archive opened a different order"): return
    if not await capture_folio("06-history.png", receipt): return
    if not await click("career-source-reporting", true) or not await ensure_press(): return
    if not check(text_visible(choose("Our row stayed", "Наш ряд остался")) and await read_pointer_save() == delivered,
        "Missing original dispatch or altered ledger on archive return"): return
    print("GODOT SERIES PASS ", choose("EN","RU"), " ", root.size, " issue=1 fee=2 author=", reply.Byline,
        " paid=", order.Expense, " due=", order.Due, " sold=", sale.Sold, " stock=", sale.Stock)
    root.close_requested.emit()
