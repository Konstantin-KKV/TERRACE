extends "cashbook_museum_route.gd"
# Default campaign. Exercise the same quote through the accounts, calendar, depot and group room.

func go(id: String) -> bool:
    var target := named(id) as Button
    if not verify(target != null and target.is_visible_in_tree() and not target.disabled, "Cannot use " + id): return false
    return await activate(target)

func text_of(id: String) -> String:
    var label := named(id) as Label
    return label.text if label != null and label.is_visible_in_tree() else ""

func match_date(day: String) -> bool:
    var label := named("matchday-fixture-date")
    return verify(label != null and label.is_visible_in_tree() and label.get_meta("fixture_date", "") == day, "Wrong matchday, expected " + day)

func estimate(cash: int, left: int) -> bool:
    var balance := text_of("cashbook-spendable")
    var result := text_of("cashbook-estimated-balance")
    var sum := text_of("cashbook-estimate-working")
    if not verify(sum.begins_with(str(cash) + " − ") and sum.ends_with(" = " + str(left)),
        "Cash, commitments and quoted options should reconcile on the same line: " + sum): return false
    var wanted := local("Left ", "Остаток ") + str(left) if left >= 0 else local("Short by ", "Не хватает ") + str(-left)
    return verify(balance == str(cash) and result == wanted, "Expected %s / %s, got %s / %s" % [cash, wanted, balance, result])

func omit(option: String, price: int) -> bool:
    var picker := named("cashbook-quote-" + option) as OptionButton
    if not verify(picker != null and picker.selected == 1 and picker.text.begins_with(str(price) + " ") and
        local("Decide by ", "Решить до ") in picker.tooltip_text, "Missing cheapest quote or deadline: " + option): return false
    picker.select(0)
    picker.item_selected.emit(0)
    return true

func city_and_press() -> bool:
    if not await go("nav-world"): return false
    for city in ["Kazan", "Saint Petersburg", "Moscow"]:
        if not await go("world-atlas-city-" + city): return false
        var translated := local(city, {"Kazan":"Казань", "Saint Petersburg":"Санкт-Петербург", "Moscow":"Москва"}[city])
        var cover := named("atlas-city-cutting")
        if not verify(cover != null and translated in cover.accessibility_name, "Stale city cover: " + city): return false
        if not await go("atlas-city-cutting"): return false
        if not verify(text_of("atlas-city-file") == translated and named("atlas-city-file").has_focus(), "City file mismatch: " + city): return false
    var neighbour := named("atlas-neighbour-cutting")
    if not verify(neighbour != null and not neighbour.accessibility_description.is_empty(), "Missing local public note"): return false
    var byline := neighbour.accessibility_name
    if not await go("atlas-neighbour-cutting"): return false
    var subject := named("relationship-subject") as OptionButton
    if not verify(subject != null and subject.is_visible_in_tree() and byline.begins_with(subject.text + " "), "Wrong local group dossier"): return false
    if not await go("nav-records") or not await go("read-newspaper"): return false
    var voices := named("news-other-stands")
    if not verify(voices != null and voices.is_visible_in_tree(), "Missing other stands in paper"): return false
    var sources := voices.find_children("news-dossier-*", "Button", true, false)
    # The pilot has two Red Stars groups, but no White Borough group. Its opponent cannot be quoted.
    if not verify(sources.size() == 1 and "Railway Terrace Group" in sources[0].text, "Expected just the neighbouring group"): return false
    for label in voices.find_children("*", "Label", true, false):
        if not verify("700" not in label.text and "620" not in label.text, "Private finances in public paper"): return false
    var author := str(sources[0].name).trim_prefix("news-dossier-")
    if not await activate(sources[0]): return false
    return verify(subject.is_visible_in_tree() and str(subject.get_item_metadata(subject.selected)).replace("-", "") == author,
        "Paper opened a dossier for a different group")

func week(offset: int) -> bool:
    if not await go("nav-world") or not await go("world-open-week") or not await go("week-book-today"): return false
    for step in offset:
        if not await go("week-book-next"): return false
    return true

func deadlines() -> bool:
    if not await week(1): return false
    var rent := button(local("Room rent due  →", "К оплате за комнату  →"))
    if not verify(rent != null, "Room rent missing from following week"): return false
    var amounts := rent.get_parent().find_children("*", "Label", true, false)
    if not verify(amounts.size() == 1 and amounts[0].text.begins_with("15 ") and amounts[0].text.ends_with(" 850"), "Unreconciled rent in calendar"): return false
    var home := named("week-deadline-*")
    if not verify(home != null, "Missing preparation deadline"): return false
    var order := home.find_children("*", "Button", true, false)
    if not verify(order.size() == 1 and local("Last preparation day", "Последний день для заказа оформления") in order[0].text, "Wrong order deadline"): return false
    if not await activate(order[0]) or not match_date("2026-07-10"): return false
    if not await week(3): return false
    var travel := named("week-deadline-*")
    if not verify(travel != null, "Missing travel deadline"): return false
    var tickets := travel.find_children("*", "Button", true, false)
    if not verify(tickets.size() == 1 and local("Last booking day", "Последний день брони") in tickets[0].text, "Wrong travel deadline"): return false
    return await activate(tickets[0]) and match_date("2026-07-24")

func depot_total(left: int) -> bool:
    var lines := named("depot-travel-estimate").find_children("*", "Label", true, false)
    var balance := local("Left ", "Остаток ") + str(left)
    return verify(lines.any(func(label): return label.is_visible_in_tree() and label.text == balance),
        "Expected " + balance + " after known commitments and all unbooked trips")

func shortfall() -> bool:
    if not await go("nav-records") or not await go("read-audit"): return false
    var spend := button(local("Spend", "Оплатить"))
    if not verify(spend != null, "Budget has no expense action"): return false
    var amount := spend.get_parent().get_child(0) as SpinBox
    var reason := spend.get_parent().get_child(1) as LineEdit
    amount.value = 640
    reason.text = local("Printing costs", "Печать тиража")
    var after := 775 - int(amount.value)
    if not await activate(spend): return false
    return estimate(after, after - 165) and omit("trip", 90) and estimate(after, after - 75)

func last_result() -> void:
    if not await go("nav-overview"): return
    for day in 6:
        if not await activate(button(local("To next fixture", "К матчу"))): return
    if not await go("nav-world") or not await go("world-atlas-city-Saint Petersburg"): return
    var local_match := named("atlas-local-fixture")
    if not verify(local_match != null and local("Last here", "Последняя игра") in local_match.accessibility_name,
        "No local result on the final matchday"): return
    if not await go("atlas-local-fixture"): return
    verify("White Borough" in text_of("archive-selected-detail") and named("archive-open-document").has_focus(),
        "A past result should open its published archive entry")

func costs() -> void:
    if not await go("nav-records") or not estimate(1000, 850): return
    if not omit("trip", 90) or not estimate(1000, 940) or not omit("stand", 60) or not estimate(1000, 1000): return
    if not await go("cashbook-open-stand") or not match_date("2026-07-10"): return
    if not await go("nav-overview") or not await go("hq-rent-room") or not await go("nav-records"): return
    if not estimate(865, 700) or not verify(text_of("cashbook-committed-balance").ends_with(" 850"), "Next rent ignored"): return
    if not await deadlines(): return
    if not await go("nav-world") or not await go("world-open-economy"): return
    var depot := named("depot-travel-estimate")
    if not verify(depot != null and depot.is_visible_in_tree(), "Depot travel estimate missing"): return
    if not depot_total(580): return
    var rows := depot.find_children("depot-date-*", "Button", true, false)
    if not verify(rows.size() == 3 and local("Saint Petersburg", "Санкт-Петербург") in rows[0].text, "Unexpected depot schedule"): return
    var first := str(rows[0].name)
    var fixture := first.trim_prefix("depot-date-")
    if not await go("depot-review-cash") or not estimate(865, 700): return
    if not await go("cashbook-open-trip") or not match_date("2026-07-24"): return
    if not await go("nav-overview") or not await go("hq-priority-travel") or not await go("hq-choice-away-rail"): return
    if not await go("hq-confirm-choice") or not await go("nav-records"): return
    if not estimate(775, 610) or not verify(local("Kazan", "Казань") in (named("cashbook-open-trip") as Button).text, "Paid ticket was quoted twice"): return
    if not await go("read-receipts"): return
    var postings := named("cashbook-movements") as ItemList
    var statement := named("cashbook-receipt")
    if not verify(postings != null and postings.item_count >= 3 and statement != null, "Missing postings for the room and trip"): return
    postings.grab_focus()
    for edge in [KEY_END, KEY_HOME]:
        await key(edge)
        var row := postings.item_count - 1 if edge == KEY_END else 0
        if not verify(postings.get_selected_items().size() == 1 and postings.get_selected_items()[0] == row and
            statement.get_meta("transaction_id") == postings.get_item_metadata(row),
            "Home/End must select and disclose the same posting"): return
    if not await go("accounts-back"): return
    if not await week(3) or not verify(named("week-deadline-" + fixture + "-*") == null, "Paid trip still has a booking deadline"): return
    if not await go("world-open-economy"): return
    var paid := named(first) as Button
    if not verify(paid != null and paid.is_visible_in_tree(), "Paid trip disappeared from the depot"): return
    if not depot_total(580): return
    var terms := paid.get_parent().find_children("*", "Label", true, false)
    if not verify(terms.size() == 2 and local("Paid", "Оплачено") in terms[1].text and terms[1].text.ends_with(" 90"), "Depot did not mark the paid ticket"): return
    if not await go(first) or not match_date("2026-07-24"): return
    if not verify(str(named("travel-departure-board").get_meta("phase", "")) == "Planned", "Depot did not lead to the booked journey"): return
    if await shortfall(): await last_result()

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var profile := "terrace-cashbook-decisions-%d-%d" % [OS.get_process_id(), Time.get_ticks_usec()]
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    if not verify(path.get_base_dir().get_file() == profile and not FileAccess.file_exists(path), "Unsafe test folder"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    game = current_scene
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
    if await city_and_press(): await costs()
    if not failed: print("GODOT CASHBOOK DECISIONS PASS ", local("EN", "RU"), " · city files, press, quotes, rent, deadlines, paid travel")
    quit(1 if failed else 0)
