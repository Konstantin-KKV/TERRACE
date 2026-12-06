extends SceneTree

var ru: bool
var folder: String
var failed := false
var filming := false
var capture_count := 0

func _initialize() -> void:
    run.call_deferred()

func need(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func local(en: String, russian: String) -> String:
    return russian if ru else en

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func button(en: String, russian: String) -> Button:
    for item in current_scene.find_children("*", "Button", true, false):
        if item.is_visible_in_tree() and item.text == local(en, russian):
            return item
    return null

func choose(target: Button) -> bool:
    if not need(target != null and target.is_visible_in_tree() and not target.disabled, "Unavailable action " + str(target)): return false
    var scroll := named("campaign-scroll") as ScrollContainer
    target.grab_focus()
    if scroll != null and scroll.is_ancestor_of(target): scroll.ensure_control_visible(target)
    await process_frame
    var activated := [false]
    target.pressed.connect(func(): activated[0] = true, CONNECT_ONE_SHOT)
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    return need(activated[0], "Focused action did not fire " + str(target))

func shot(key: String, anchor: Control = null, filename: String = "") -> bool:
    if folder.is_empty() or DisplayServer.get_name() == "headless": return true
    for i in 3: await process_frame
    var scroll := named("campaign-scroll") as ScrollContainer
    if scroll != null:
        if anchor != null and scroll.is_ancestor_of(anchor):
            scroll.scroll_vertical += roundi(anchor.global_position.y - scroll.global_position.y) - 12
        elif anchor == null: scroll.scroll_vertical = 0
    await process_frame
    await RenderingServer.frame_post_draw
    capture_count += 1
    var file := ("%02d-%s.png" % [capture_count, key]) if filename.is_empty() else filename
    if not need(root.get_texture().get_image().save_png(folder.path_join(file)) == OK, "Could not capture " + file): return false
    if not filename.is_empty(): capture_count -= 1
    if filming:
        for i in 12: await process_frame
    return true

func save_state() -> Dictionary:
    if not await choose(button("Save", "Сохранить")): return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    return data if data is Dictionary else {}

func cash(state: Dictionary) -> float:
    return float(state["Organizations"].filter(func(group): return group["Id"] == state["SelectedOrganizationId"])[0]["Cash"])

func open_trip() -> bool:
    if not await choose(button("World & calendar", "Мир и календарь")): return false
    if not await choose(named("serrandia-station-276") as Button): return false
    var target := named("world-atlas-own-trip") as Button
    if target == null or not target.is_visible_in_tree():
        target = named("world-atlas-fixture") as Button
    return await choose(target)

func launch() -> bool:
    var change := named("start-format") as OptionButton
    if change == null: return need(false, "Missing campaign format")
    capture_count = -1
    if not await shot("season-register"): return false
    capture_count = 0
    var area := change.get_parent()
    while area != null:
        if area is FoldableContainer: (area as FoldableContainer).folded = false
        area = area.get_parent()
    change.select(change.get_item_index(5))
    change.item_selected.emit(change.selected)
    if not await shot("new-campaign-format"): return false
    var start := button("New campaign", "Новая кампания")
    if not need(start != null, "Missing new campaign"): return false
    start.pressed.emit()
    await scene_changed
    var club := named("campaign-club-identity") as Label
    return need(club != null and club.text == "Aliso Molino", "Unexpected founding group")

func exercise() -> void:
    if not await launch(): return
    var start := await save_state()
    if not await shot("new-group-room"): return
    if not await choose(named("hq-rent-room") as Button): return
    var rented := await save_state()
    if not need(cash(rented) < cash(start) and rented.get("HeadquartersDecisions", []).size() >= 1, "Tenancy did not charge deposit and first rent"): return
    if not await shot("rented-meeting-room"): return
    if not await choose(named("hq-open-week") as Button): return
    if not await shot("season-desk", named("season-desk"), "03b-club-calendar.png"): return
    var book := named("dated-calendar") as FoldableContainer
    if not need(book != null and not book.folded, "HQ did not open the current week book"): return
    if not need(button("Room rent paid  →", "Аренда комнаты оплачена  →") != null, "Week book missed the posted room rent"): return
    if not await shot("live-week-book", named("week-book-previous")): return
    if not await choose(named("week-book-next") as Button): return
    var next_rent := button("Room rent due  →", "К оплате за комнату  →")
    if not need(next_rent != null, "Next week's unpaid rent deadline did not appear in the book"): return
    if not await shot("next-week", named("week-book-previous"), "04b-next-week.png"): return
    if not await open_trip(): return
    var board := named("travel-departure-board")
    if not need(board != null and str(board.get_meta("phase")) == "Open", "The away route did not open before payment"): return
    if not await shot("away-journey-open"): return
    if not await choose(button("Compare options in the Group Room  →", "Сравнить варианты в штабе  →")): return
    var rail_label := local("Group rail tickets", "Групповые билеты на поезд")
    if not await choose(button("Group rail tickets", "Групповые билеты на поезд")): return
    var pay: Button
    for target in current_scene.find_children("*", "Button", true, false):
        if target.is_visible_in_tree() and target.text.begins_with(local("Pay ", "Оплатить ")) and rail_label in target.text: pay = target
    if not await shot("before-paying", pay, "05c-before-paying.png"): return
    if not await choose(pay) or not await open_trip(): return
    if not need(str(named("travel-departure-board").get_meta("phase")) == "Planned", "Paid trip still reads as an open trip"): return
    if not await shot("paid-rail-booking"): return
    if not await choose(named("matchday-cancel-travel") as Button): return
    var dialog := current_scene.find_child("cancel-away-travel-dialog", true, false) as ConfirmationDialog
    if not need(dialog != null and dialog.visible, "Cancellation receipt not previewed"): return
    if not await shot("cancellation-terms"): return
    dialog.get_ok_button().pressed.emit()
    await process_frame
    if not need(str(named("travel-departure-board").get_meta("phase")) == "Withdrawn", "Cancelled travel still appears booked"): return
    if not await shot("withdrawn-trip"): return
    var refunded := await save_state()
    var booked: Array = refunded["MatchdayPlans"].filter(func(plan): return plan["OrganizationId"] == refunded["SelectedOrganizationId"] and plan["OptionId"] == "away-rail")
    if not need(booked.size() == 1 and is_equal_approx(float(booked[0]["Cost"]), 81.84) and is_equal_approx(float(booked[0]["Cancellation"]["Refund"]), 40.92), "Unexpected paid amount or refund"): return
    if not await choose(button("Ledger & archive", "Касса и архив")): return
    var latest := named("cashbook-latest-posting") as Button
    var cancellation: Dictionary = booked[0]["Cancellation"]
    var refund_id := str(cancellation["RefundTransactionId"]).replace("-", "")
    var ticket_id := str(booked[0]["TransactionId"]).replace("-", "")
    if not need(str(latest.get_meta("transaction_id", "")) == refund_id, "Cashbook did not lead with the actual refund"): return
    if not await shot("balance-after-refund", named("cashbook-opening"), "08b-balance-after-credit.png"): return
    if not await choose(latest): return
    var related := named("cashbook-related-payment") as Button
    if not need(str(related.get_meta("transaction_id", "")) == ticket_id, "Credit note missing original paid ticket"): return
    if not await shot("credit-paper", named("cashbook-receipt"), "08c-credit-paper.png"): return
    if not await choose(related): return
    var source := named("ledger-open-record") as Button
    var history_id := str(booked[0]["ConfirmationHistoryId"]).replace("-", "")
    if not need(str(source.get_meta("history_id", "")) == history_id, "Wrong archived source for original fare"): return
    if not await choose(source): return
    if not need(str(named("archive-open-document").get_meta("history_id", "")) == history_id, "Archive selected a different booking"): return
    if not await shot("filed-ticket", named("archive-desk"), "08d-filed-ticket.png"): return
    if not await choose(named("archive-return-to-source") as Button): return
    var purpose: LineEdit
    for field in current_scene.find_children("*", "LineEdit", true, false):
        if field.is_visible_in_tree() and field.placeholder_text == local("Spending purpose", "Назначение расхода"): purpose = field
    if not need(purpose != null, "Cashbook expense entry missing"): return
    var amount: SpinBox
    for field in purpose.get_parent().get_children():
        if field is SpinBox: amount = field
    if not need(amount != null, "Missing group expense amount"): return
    amount.value = cash(refunded) - 1
    purpose.text = local("Replace the torn travelling cloth", "Замена порванного выездного полотна")
    if not await choose(button("Spend", "Оплатить")) or not await choose(button("Group Room", "Штаб")): return
    var notice := named("hq-tenancy-notice")
    if not need(notice != null and named("hq-rent-cashbook") != null and cash(await save_state()) < float(rented["HeadquartersDecisions"][-1]["WeeklyRent"]), "Ordinary rent shortfall was not shown"): return
    var short_balance := cash(await save_state())
    if not await shot("rent-shortfall", notice): return
    if not await choose(named("hq-rent-cashbook") as Button): return
    if not await shot("cashbook-short-week"): return
    if not await choose(button("+7 days", "+7 дней")) or not await choose(button("Group Room", "Штаб")): return
    var decision := named("hq-rent-record")
    if not need(decision != null and named("hq-rent-cashbook") == null, "Lost room remained an active tenancy"): return
    if not await shot("lost-room", named("hq-tenancy-notice")): return
    var final := await save_state()
    var ended: Array = final["History"].filter(func(entry): return entry["Type"] == "HeadquartersRoomLost")
    if not need(ended.size() >= 1, "Rent loss did not produce permanent history"): return
    if not await choose(button("Load", "Загрузить")): return
    for i in 600:
        await process_frame
        if named("campaign-loading") == null: break
    if not need(named("hq-rent-record") != null, "Lost tenancy did not survive load"): return
    print("SUPPORTERS WEEK PASS · ", start["CurrentDate"], " → ", final["CurrentDate"], " · Aliso Molino · rent ", cash(start)-cash(rented), " · paid ", booked[0]["Cost"], " · refund ", booked[0]["Cancellation"]["Refund"], " · cash before arrears ", short_balance, " · lost tenancy and loaded · size ", root.size)

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    filming = OS.get_cmdline_user_args().has("--film")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    var isolated := "terrace-codex-supporters-week-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not need(ProjectSettings.globalize_path("user://").trim_suffix("/").get_file() == isolated, "Unsafe save directory"):
        quit(1)
        return
    change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene")))
    await scene_changed
    await exercise()
    if failed:
        quit(1)
        return
    root.close_requested.emit()
