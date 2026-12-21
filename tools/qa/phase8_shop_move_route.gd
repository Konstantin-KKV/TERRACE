extends "phase8_public_place_route.gd"

func shop_charges(state: Dictionary) -> Array:
    return state.Transactions.filter(func(t): return t.Category == "Personal: City session")

func moved_board(change: Dictionary, count: int, file: String) -> bool:
    if not await click("city-place-open", true): return false
    for i in 5: await process_frame
    var notice := city_control("place-condition") as Label
    var owner := city_control("place-operator") as Label
    if not check(notice != null and notice.is_visible_in_tree() and notice.get_meta("kind", "") == "ClubShop"
        and notice.get_meta("capacity", -1) == 6 and notice.get_meta("visits", -1) == count
        and owner != null and owner.is_visible_in_tree() and "Standbridge Cooperative" in owner.text
        and owner.get_meta("transfer", "") == change.TransferId.Value.replace("-", ""),
        "Wrong operating shop, transfer source or visits borrowed from the old counter"): return false
    return await capture_folio(file, notice)

func run() -> void:
    var isolated := "terrace-shop-move-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Private profile missing."): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Start scene unavailable."): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")): return
    if not await click(choose("Personal career","Личная карьера")): return
    var who := "Aida Karimova"
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(who):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as ","Начать за: ") + who): return
    for i in 6:
        if not await click("campaign-advance-day", true): return
    if not await public_calendar(5) or not await click("city-attend", true) or not await click("city-leave", true): return
    var start := await read_pointer_save()
    var first: Array = start.PersonalCareer.get("CityVisits", [])
    var original_fees := shop_charges(start)
    if not check(start.CurrentDate == "2026-07-07" and first.size() == 1 and first[0].On == start.CurrentDate
        and first[0].Activity == 4 and first[0].Capacity == 8 and first[0].get("Venue") != null
        and original_fees.size() == 1 and original_fees[0].Id == first[0].Payment and original_fees[0].Amount == -3,
        "Expected a paid visit before the ownership announcement"): return
    var previous: Dictionary = first[0]
    if not await public_board("ClubShop", 8, 1, "01-original.png"): return
    for action in ["campaign-career-mode", "nav-world", "world-open-rules", "ownership-follow", "nav-overview"]:
        if not await click(action, true): return
    var announced := await read_pointer_save()
    if not check(announced.ClubTransitions.size() == 1 and announced.ClubTransitions[0].AnnouncedOn == previous.On
        and announced.ClubTransitions[0].TransferOn == "2026-07-10" and announced.ClubTransitions[0].get("TransferId") == null,
        "Announcement was mistaken for a completed transfer"): return
    if not await click("campaign-advance-week", true) or not await click("campaign-career-mode", true): return
    if not await public_calendar(5): return
    var closed := await read_pointer_save()
    var change: Dictionary = closed.ClubTransitions[0]
    var blocked := find_button("city-attend", true)
    var next := find_button("city-alternative-0", true)
    if not check(closed.CurrentDate == "2026-07-14" and closed.PersonalCareer.CityVisits == first
        and shop_charges(closed) == original_fees and change.get("TransferId") != null
        and change.AnnouncementId == announced.ClubTransitions[0].AnnouncementId
        and closed.History.any(func(h): return h.Type == "ClubOwnershipChanged" and h.Date == "2026-07-10" and h.Id == change.TransferId.Value and change.Id.Value in h.RelatedEntityIds)
        and blocked != null and blocked.disabled and city_control("reason") != null
        and choose("Inventory", "инвентаризация") in (city_control("reason") as Label).text
        and next != null and next.get_meta("day", "") == "2026-07-21",
        "The first Tuesday after transfer was not closed, old visit changed or no reopening was offered"): return
    if not await moved_board(change, 0, "02-stocktake.png"): return
    if not await click("city-place-open", true) or not await click("city-alternative-0", true): return
    for i in 5: await process_frame
    var dates := city_control("calendar") as ItemList
    var later := find_button("city-attend", true)
    if not check(dates != null and dates.get_selected_items().size() == 1
        and dates.get_item_text(dates.get_selected_items()[0]).begins_with("21.07")
        and (city_control("group") as OptionButton).text == "North Stand Collective"
        and later != null and later.disabled and await read_pointer_save() == closed,
        "Reviewing reopening took payment, changed host group or advanced the clock"): return
    if not await click("campaign-advance-week", true) or not await public_calendar(5): return
    var ready := await read_pointer_save()
    if not check(ready.CurrentDate == "2026-07-21" and ready.PersonalCareer.CityVisits == first
        and shop_charges(ready) == original_fees, "A new receipt appeared before admission"): return
    if not await click("city-attend", true) or not await click("city-leave", true): return
    var paid := await read_pointer_save()
    var visits: Array = paid.PersonalCareer.CityVisits
    var fees := shop_charges(paid)
    if not check(visits.size() == 2 and visits[0] == previous and fees.size() == 2 and fees[0] == original_fees[0]
        and paid.Transactions.size() == ready.Transactions.size()+1, "The second shop replaced or duplicated a receipt"): return
    var visit: Dictionary = visits[1]
    if not check(visit.On == ready.CurrentDate and visit.Activity == previous.Activity and visit.Group == previous.Group
        and visit.City == previous.City and visit.Capacity == 6 and visit.get("Venue") != null and visit.Venue != previous.Venue
        and visit.Payment == fees[1].Id and fees[1].Date == visit.On and fees[1].Amount == -3
        and visit.Receipt != previous.Receipt and visit.Meeting != previous.Meeting,
        "New shop reused the old venue, fee or meeting"): return
    for row in visits:
        if not check(paid.History.any(func(h): return h.Type == "CityVisit" and h.Id == row.Receipt.Value and h.Date == row.On and row.Venue in h.RelatedEntityIds and row.Payment in h.RelatedEntityIds),
            "Visit lost its own dated source"): return
    if not await click("campaign-load-command", true) or not await public_calendar(5): return
    if not check(find_button("city-attend", true) == null and await read_pointer_save() == paid,
        "Reload reopened a paid session or changed historical terms"): return
    if not await moved_board(change, 1, "03-reopened.png"): return
    var link := find_button("city-place-previous", true)
    if not check(link != null and link.get_meta("receipt", "") == previous.Receipt.Value.replace("-", ""),
        "The former counter lost its original receipt"): return
    if not await click("city-place-previous", true): return
    for i in 5: await process_frame
    var trace := current_scene.find_child("career-path-detail", true, false) as Control
    if not check(trace != null and trace.is_visible_in_tree() and trace.get_meta("history_id", "") == previous.Meeting.Value
        and await read_pointer_save() == paid, "Previous shop opened the wrong meeting or changed the ledger"): return
    if not await capture_folio("04-original-trace.png", trace): return
    print("GODOT SHOP MOVE PASS ", choose("EN","RU"), " ", root.size, " transfer=", change.TransferId.Value,
        " old=", previous.Venue, " new=", visit.Venue, " paid=2")
    root.close_requested.emit()
