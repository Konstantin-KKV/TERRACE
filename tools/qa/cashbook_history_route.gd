extends "cashbook_decisions_route.gd"

# Exercise the real payment handler in a disposable campaign. No save fixtures,
# modified balances or debug-only transaction injection.
func book() -> bool:
    if not await go("nav-records") or not await go("read-audit"): return false
    var spend := button(local("Spend", "Оплатить"))
    if not verify(spend != null, "Payment action unavailable"): return false
    var amount := spend.get_parent().get_child(0) as SpinBox
    var reason := spend.get_parent().get_child(1) as LineEdit
    var prefix := local("Flyers", "Листовки")
    var start := int(text_of("cashbook-spendable"))
    amount.value = 1
    for i in 69:
        reason.text = prefix + " %03d" % (i + 1)
        if i in [0,68]:
            if not await activate(spend): return false
        else:
            spend.pressed.emit()
            if i % 4 == 0: await process_frame
    if not await go("accounts-back") or not await go("read-receipts"): return false
    var postings := named("cashbook-movements") as ItemList
    var receipt := named("cashbook-receipt")
    var period := named("cashbook-period") as OptionButton
    var category := named("cashbook-category") as OptionButton
    var query := named("cashbook-search") as LineEdit
    var scroller := named("campaign-scroll") as ScrollContainer
    if not verify(postings.item_count == 32 and "69" in text_of("cashbook-count"), "Unbounded list or missing payment " + text_of("cashbook-count")): return false
    if not verify(text_of("cashbook-spendable") == str(start - 69) and str(start - 69) in text_of("cashbook-history")
        and "69" in text_of("cashbook-spending"), "Cash, paid category total or closing balance drifted " + text_of("cashbook-history")): return false
    if not verify("069" in postings.get_item_tooltip(0), "Same-day payments not newest first"): return false
    if not await go("cashbook-older") or not await go("cashbook-older"): return false
    if not verify(named("cashbook-count").get_meta("net","") == "-69", "Last page changed the net movement of all 69 postings"): return false
    if not verify(postings.item_count == 5 and "005" in postings.get_item_tooltip(0), "Incomplete last page"): return false
    postings.grab_focus()
    await key(KEY_END)
    var oldest: String = postings.get_item_metadata(4)
    if not verify(receipt.get_meta("transaction_id") == oldest and "001" in postings.get_item_tooltip(4), "Receipt on last page mismatched"): return false
    scroller.ensure_control_visible(named("cashbook-history"))
    await process_frame
    if not await shot("cashbook-months", named("cashbook-history")): return false
    query.grab_focus()
    query.text = prefix.to_lower() + " 041"
    query.text_changed.emit(query.text)
    await process_frame
    if not verify(postings.item_count == 1 and "041" in postings.get_item_tooltip(0)
        and receipt.get_meta("transaction_id") == postings.get_item_metadata(0), "Search across pages selected wrong receipt"): return false
    if not verify(named("cashbook-count").get_meta("net","") == "-1", "Search did not narrow the cash movement"): return false
    var expense := named("cashbook-expense-0") as Button
    if not await activate(expense): return false
    if not verify(query.text == "" and postings.has_focus() and postings.item_count == 32
        and category.get_item_metadata(category.selected) == expense.get_meta("category")
        and named("cashbook-count").get_meta("net","") == "-69","Category did not reopen its complete set of receipts"): return false
    query.text = "zzz"
    query.text_changed.emit(query.text)
    if not verify(named("cashbook-count").get_meta("net","") == "0" and postings.item_count == 0 and not receipt.is_visible_in_tree() and named("cashbook-reset").is_visible_in_tree(), "Stale receipt when no matches"): return false
    if not await go("cashbook-reset"): return false
    if not verify(period.item_count == 2 and category.item_count == 2, "Unexpected initial filter options"): return false
    for picker in [period,category]:
        picker.select(1)
        picker.item_selected.emit(1)
    if not await go("cashbook-older") or not await go("cashbook-newer"): return false
    scroller.ensure_control_visible(postings)
    await process_frame
    if not await shot("cashbook-index", postings): return false
    if not await activate(button(local("Save","Сохранить"))): return false
    var path := "user://campaign-save.json"
    var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
    if not await activate(button(local("Load","Загрузить"))): return false
    if not await activate(button(local("Save","Сохранить"))): return false
    var reloaded: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
    if not verify(saved.Transactions == reloaded.Transactions, "Account changed on reload"): return false
    if not await go("nav-records") or not await go("cash-day-2026-07-01"): return false
    var breakdown := named("cashbook-breakdown")
    if not verify(breakdown.get_child_count() == 11, "Daily receipts were not bounded"): return false
    if not await go("cashbook-breakdown-older"): return false
    var daily := breakdown.get_child(0) as Button
    var target: String = daily.get_meta("transaction_id")
    if not await activate(daily) or not verify(receipt.get_meta("transaction_id") == target,
        "Daily receipt mismatch after paging"): return false
    if not await go("nav-overview"): return false
    for fixture in 3:
        if not await activate(button(local("To next fixture", "К матчу"))): return false
    if not await go("nav-records") or not await go("read-receipts"): return false
    if not (named("cashbook-reset") as Button).disabled and not await go("cashbook-reset"): return false
    if not verify(period.item_count >= 3 and category.item_count >= 3, "Missing a later month or dues category"): return false
    period.select(period.get_item_index(202608))
    period.item_selected.emit(period.selected)
    if not verify(postings.item_count > 0 and postings.item_count < 32 and "08.2026" in text_of("cashbook-history"),
        "Date filter must exclude July expenses"): return false
    var dues := -1
    for item in category.item_count:
        if category.get_item_metadata(item) == "Membership dues":
            dues = item
    if not verify(dues >= 0, "No actual membership dues in August"): return false
    category.select(dues)
    category.item_selected.emit(dues)
    if not verify(not named("cashbook-expenses").get_child_count() and int(named("cashbook-count").get_meta("net","")) > 0,
        "Expected membership income and no carried-over expenses for August"): return false
    if not verify(postings.item_count == 1 and postings.get_item_metadata(0) == receipt.get_meta("transaction_id"),
        "Month and category filters did not match one payment"): return false
    scroller.ensure_control_visible(named("cashbook-history"))
    await process_frame
    # Let the page-turn animation clear the right edge before capturing the statement.
    if not OS.get_environment("TERRACE_CAPTURE_DIR").is_empty(): await create_timer(0.45).timeout
    return await shot("cashbook-dues", named("cashbook-history"))

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var profile := "terrace-cashbook-pages-%d-%d" % [OS.get_process_id(), Time.get_ticks_usec()]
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
    var complete := await book()
    if complete and not failed: print("GODOT CASHBOOK HISTORY PASS ", local("EN", "RU"), " · 69 postings, pagination, search, filters, receipt, balances, save and reload")
    quit(0 if complete and not failed else 1)
