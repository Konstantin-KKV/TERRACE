extends "phase8_publication_route.gd"

func stand_name() -> String:
    return choose("Stand press", "Типография трибуны")

func stand_receipt(frame: String) -> bool:
    if not await ensure_press(): return false
    var supplier := current_scene.find_child("print-supplier-receipt", true, false) as Label
    var till := current_scene.find_child("print-stand-till", true, false) as Label
    if not check(supplier != null and supplier.is_visible_in_tree() and supplier.text.begins_with(stand_name())
        and till != null and till.is_visible_in_tree() and not till.text.is_empty()
        and till.get_meta("orders", -1) == 1 and float(till.get_meta("cash", -1.0)) >= 0.0,
        "Expected one signed order and the actual supplier till"): return false
    return await capture_folio(frame, supplier)

func press_cash() -> float:
    return float(current_scene.find_child("print-stand-till", true, false).get_meta("cash", -1.0))

func stand_funding(state: Dictionary) -> Array:
    return state.Transactions.filter(func(t): return t.Category == "Personal: Independent publication")

func run() -> void:
    var profile := "terrace-shop-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var closed := OS.get_cmdline_user_args().has("--closed")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start scene unavailable"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")):return
    if not await click("nav-records", true) or not await click("read-newspaper", true): return
    if not await click("wire-start", true): return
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
    if closed:
        if not await click("campaign-advance-day", true) or not await ensure_press(): return
    var before := await read_pointer_save()
    if not check(before.CurrentDate == ("2026-07-12" if closed else "2026-07-11") and before.get("Wire") != null
        and before.PersonalCareer.Press.get("Publication", []) == [] and stand_funding(before).is_empty(),
        "Expected the live wire, one shared report and no prior print contract"): return
    if not await choose_quote("print-supplier", 3) or not await choose_quote("print-quantity", 8): return
    if not await choose_quote("print-price", 3): return
    for i in 4: await process_frame
    var shop := current_scene.find_child("print-supplier", true, false) as OptionButton
    var status := current_scene.find_child("print-stand-status", true, false) as Label
    var button := find_button("print-order", true)
    if not check(shop != null and shop.get_selected_id() == 3 and stand_name() in shop.text
        and status != null and status.is_visible_in_tree() and not status.text.is_empty()
        and status.get_meta("open", closed) == (not closed) and status.get_meta("reserve", true) == false
        and float(status.get_meta("cash", -1.0)) >= 0.0 and button != null and button.disabled == closed,
        "Incorrect public access, availability, supplier or quote state"): return
    var initial_cash := float(status.get_meta("cash"))
    var opening_note := status.text
    var capacity := int(status.get_meta("capacity", -1))
    if not await capture_folio("01-sunday.png" if closed else "01-saturday.png", status): return
    if not check(await read_pointer_save() == before, "Reviewing the quote spent money or committed an order"): return
    if closed:
        if not check("15.07" in opening_note or choose("15 July", "15 июля") in opening_note,
            "The closed shop did not advertise Wednesday 15 July"): return
        if not await click("campaign-load-command", true) or not await ensure_press(): return
        if not check(await read_pointer_save() == before, "A blocked order or payment appeared on load"): return
        print("GODOT STAND PRESS PASS ", choose("EN","RU"), " ", root.size, " closed=true next=2026-07-15 orders=0")
        root.close_requested.emit()
        return

    var invoice := current_scene.find_child("print-invoice",true,false) as Label
    if not check(invoice != null and invoice.is_visible_in_tree() and choose("discount","скидк") not in invoice.text.to_lower(),
        "The new shop promised a discount instead of a later priority shift"):return
    if not check(capacity == 40, "Unexpected first Saturday capacity"): return
    if not await click("print-order", true) or not await stand_receipt("02-order.png"): return
    var ordered_cash := press_cash()
    if not check(not is_equal_approx(initial_cash, ordered_cash), "Order had no effect on the printer's cash"): return
    var paid := await read_pointer_save()
    var journal: Array = paid.PersonalCareer.Press.Publication
    var capital := stand_funding(paid)
    if not check(paid.FormatVersion == 182 and journal.size() == 1 and capital.size() == 1,
        "Wrong campaign version, order count or capital transfers"): return
    var order: Dictionary = journal[0]
    if not check(order.Action == 0 and order.Day == before.CurrentDate and order.Due == "2026-07-14"
        and order.get("Contract") != null and order.Contract.Supplier == 3 and order.Quantity == 8
        and order.Price == 3 and order.Stock == 0 and order.Till == 0 and order.Expense > 0
        and order.Transfer == -order.Expense and capital[0].Amount == order.Transfer
        and capital[0].Date == order.Day and capital[0].Source == paid.PersonalCareer.CharacterId.Value
        and paid.History.any(func(h): return h.Type == "IndependentPrint" and h.Id == order.Id.Value and capital[0].Id in h.RelatedEntityIds), "Missing supplier contract or personal capital receipt"): return
    if not await click("campaign-load-command", true) or not await stand_receipt("03-reload.png"): return
    if not check(is_equal_approx(press_cash(), ordered_cash) and await read_pointer_save() == paid,
        "Reload changed the order or the supplier till"): return
    for i in 2:
        if not await click("campaign-advance-day", true): return
    var waiting := await read_pointer_save()
    if not check(waiting.CurrentDate == "2026-07-13" and waiting.PersonalCareer.Press.Publication == journal,
        "The three-day contract delivered early"): return
    if not await click("campaign-advance-day", true) or not await stand_receipt("04-sale.png"): return
    var delivered := await read_pointer_save()
    var ledger: Array = delivered.PersonalCareer.Press.Publication
    if not check(delivered.CurrentDate == order.Due and ledger.size() == 2 and ledger[0] == order
        and stand_funding(delivered) == capital, "Opening sale duplicated funding or lost the order"): return
    var sale: Dictionary = ledger[1]
    if not check(sale.Action == 1 and sale.Day == order.Due and sale.Fixture == order.Fixture
        and sale.Sold == mini(8, int(sale.Demand)) and sale.Stock == 8 - sale.Sold and sale.Discarded == 0
        and sale.Revenue == sale.Sold * 3 and sale.Till == sale.Revenue, "Opening sale failed to reconcile"): return
    var settled_cash := press_cash()
    if not await click("campaign-load-command", true) or not await stand_receipt("05-restored.png"): return
    if not check(is_equal_approx(press_cash(), settled_cash) and await read_pointer_save() == delivered,
        "Reopening duplicated trading or changed sales"): return
    if not await click("print-book", true) or not await click("print-transfer-Order", true): return
    var debit := current_scene.find_child("career-cash-highlight", true, false) as Control
    if not check(debit != null and debit.is_visible_in_tree() and str(debit.get_meta("transaction_id", "")) == capital[0].Id,
        "Issue accounts linked to the wrong capital payment"): return
    if not await capture_folio("06-payment.png", debit): return
    print("GODOT STAND PRESS PASS ", choose("EN","RU"), " ", root.size, " closed=false orders=1 sold=",
        sale.Sold, " paid=",order.Expense," supplier=",ordered_cash," receipt=",order.Id.Value)
    root.close_requested.emit()
