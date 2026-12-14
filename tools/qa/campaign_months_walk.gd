extends SceneTree

var ru := false
var stopped := false
var directory: String

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, message: String) -> bool:
    if not ok:
        stopped = true
        push_error(message)
    return ok

func control(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func button(en: String, translated: String) -> Button:
    for node in current_scene.find_children("*", "Button", true, false):
        if node.is_visible_in_tree() and node.text == (translated if ru else en):
            return node
    return null

func press(target: Button) -> bool:
    if not check(target != null and target.is_visible_in_tree() and not target.disabled, "Unavailable action: " + str(target)):
        return false
    target.grab_focus()
    await process_frame
    var fired := [false]
    target.pressed.connect(func(): fired[0] = true, CONNECT_ONE_SHOT)
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    return check(fired[0], "Focused action did not fire")

func page(id: String, shot: String) -> bool:
    if not await press(control("nav-" + id) as Button): return false
    return await capture(shot)

func capture(title: String) -> bool:
    if directory.is_empty() or DisplayServer.get_name() == "headless": return true
    await process_frame
    if OS.get_cmdline_user_args().has("--qa-draw"): RenderingServer.force_draw(false)
    else: await RenderingServer.frame_post_draw
    if not check(root.get_texture().get_image().save_png(directory.path_join(title + ".png")) == OK, "Could not capture " + title): return false
    if OS.get_cmdline_user_args().has("--film"):
        for frame in 20: await process_frame
    return true

func state() -> Dictionary:
    if not await press(button("Save", "Сохранить")): return {}
    var saved = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    if not check(saved is Dictionary, "Missing saved state"): return {}
    return saved

func first_month() -> void:
    if not await page("culture", "03-workshop") or not await page("world", "04-calendar"): return
    if not await page("overview", "05-before-first-match"): return
    for week in 5:
        if not await press(button("+7 days", "+7 дней")): return
        if week == 0 and not await page("matchday", "06-matchweek"): return
        if week == 1 and not await page("group", "07-meeting"): return
        if week == 2 and not await page("relationships", "08-relationships"): return
        if week == 3 and not await page("records", "09-records"): return
    var saved := await state()
    if not check(saved.get("CurrentDate") == "2026-08-05", "Expected five playable weeks"): return
    if not await page("overview", "10-august-room"): return
    if OS.get_cmdline_user_args().has("--quarter"):
        # Thirty-five days already played. Add seven weeks and six individual days.
        for week in 7:
            if not await press(button("+7 days", "+7 дней")): return
            if week == 2 and not await page("world", "11-late-august"): return
            if week == 5 and not await page("records", "12-september-ledger"): return
        for day in 6:
            if not await press(button("+1 day", "+1 день")): return
        var quarter := await state()
        if not check(quarter.get("CurrentDate") == "2026-09-29"
                and quarter["History"].size() > saved["History"].size(), "Expected 90 played days and new records"): return
        if not await page("overview", "13-autumn-room"): return
        print("GODOT 90 DAYS PASS ", quarter["CurrentDate"])
    print("MONTH WALK PASS · ", saved["CurrentDate"], " · history ", saved["History"].size())

func history() -> void:
    for season in 2:
        for round_index in 6:
            if not await press(button("To next fixture", "К матчу")): return
        if not await page("world", "03-final-%s" % season): return
    var saved := await state()
    var completed: Array = saved.get("History", []).filter(func(item): return item["Type"] == "SeasonCompleted")
    if not check(completed.size() == 2 and saved.get("Seasons", []).size() == 3, "Expected two completed seasons, then a third calendar"): return
    if not await page("records", "04-archive"): return
    if not await press(control("cashbook-archive-index") as Button): return
    var picker := control("archive-year") as OptionButton
    if picker == null:
        for item in current_scene.find_children("*", "OptionButton", true, false):
            if item.is_visible_in_tree() and item.item_count == 3 and item.get_item_text(2) == "2026": picker = item
    if not check(picker != null and picker.item_count == 3, "Missing archive year selector"): return
    picker.select(2)
    picker.item_selected.emit(2)
    var search := control("archive-search") as LineEdit
    if not check(search != null, "Missing archive search"): return
    search.grab_focus()
    search.text = "Pilot League 2026 completed"
    search.text_changed.emit(search.text)
    await process_frame
    var detail := control("archive-open-document")
    var date := control("archive-selected-date") as Label
    if not check(detail != null and date != null and date.text.contains(completed[0]["Date"]) and str(detail.get_meta("history_id", "")) == str(completed[0]["Id"]).replace("-", ""), "The result did not match the first season's dated source"): return
    if ru:
        var translated := control("archive-selected-detail") as Label
        var wording := control("archive-original") as FoldableContainer
        if not check(translated != null and "Первое место" in translated.text and wording != null and wording.visible, "Missing Russian season result or original wording"): return
        var original := wording.get_child(0) as Label
        if not check(original != null and original.text == completed[0]["Description"], "Archived original did not match the saved record"): return
    if not await capture("05-first-season-record"): return
    if not await page("museum", "06-museum") or not await page("overview", "07-return"): return
    print("HISTORY WALK PASS · ", saved["CurrentDate"], " · completed ", completed.size(), " · fixtures ", saved["Fixtures"].size())

func exercise() -> void:
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    if not await capture("01-launcher"): return
    var seed := control("start-seed") as LineEdit
    if not check(seed != null, "Missing career seed"): return
    seed.text = "1306"
    var start := control("start-new") as Button
    if not check(start != null and not start.disabled, "Career creation unavailable"): return
    start.pressed.emit()
    await scene_changed
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
        await process_frame
    var bounds := root.get_visible_rect()
    for key in ["campaign-advance-fixture", "campaign-group", "presentation-open", "nav-records"]:
        var entry := control(key)
        if not check(entry != null and bounds.encloses(entry.get_global_rect()), "Campaign control outside viewport: " + key): return
    if not await capture("02-opening-room"): return
    if OS.get_cmdline_user_args().has("--history-walk"): await history()
    else: await first_month()

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    directory = OS.get_environment("TERRACE_CAPTURE_DIR")
    var isolated := "terrace-codex-campaign-months-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not check(ProjectSettings.globalize_path("user://").trim_suffix("/").get_file() == isolated and not FileAccess.file_exists("user://campaign-save.json"), "Save isolation failed"):
        quit(1)
        return
    await exercise()
    if stopped:
        quit(1)
        return
    root.close_requested.emit()
