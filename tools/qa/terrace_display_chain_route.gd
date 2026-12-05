extends SceneTree

var ru: bool
var folder: String
var failed := false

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
    for node in current_scene.find_children("*", "Button", true, false):
        if node.is_visible_in_tree() and node.text == local(en, russian):
            return node
    return null

func activate(target: Button) -> bool:
    if not need(target != null and target.is_visible_in_tree() and not target.disabled, "Unavailable action: " + str(target)):
        return false
    target.grab_focus()
    await process_frame
    var sight := named("campaign-scroll") as ScrollContainer
    if sight and sight.is_ancestor_of(target):
        sight.ensure_control_visible(target)
    await process_frame
    var called := [false]
    target.pressed.connect(func(): called[0] = true, CONNECT_ONE_SHOT)
    for is_down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = is_down
        root.push_input(event)
        await process_frame
    return need(called[0], "Keyboard failed to activate " + str(target))

func shot(key: String) -> bool:
    if folder.is_empty() or DisplayServer.get_name() == "headless":
        return true
    await process_frame
    await RenderingServer.frame_post_draw
    return need(root.get_texture().get_image().save_png(folder.path_join(key + ".png")) == OK, "Could not capture " + key)

func snapshot() -> Dictionary:
    if not await activate(button("Save", "Сохранить")):
        return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    return data if data is Dictionary else {}

func move_cut(steps: int) -> void:
    var canvas := named("design-canvas")
    canvas.grab_focus()
    for i in steps:
        for down in [true, false]:
            var key := InputEventKey.new()
            key.keycode = KEY_RIGHT
            key.pressed = down
            root.push_input(key)
    await process_frame

func exercise() -> void:
    var start := button("New campaign", "Новая кампания")
    if not need(start != null, "Missing launcher action"): return
    start.pressed.emit()
    await scene_changed
    var order := named("hq-workshop-order") as Button
    if not need(order != null and order.is_visible_in_tree(), "Missing home stand plan on the headquarters table"): return
    if not await shot("01-headquarters") or not await activate(order): return
    var sector := named("design-sector") as OptionButton
    if not need(sector != null and sector.is_visible_in_tree() and sector.item_count >= 2, "Missing sector selector"): return
    sector.select(1)
    sector.item_selected.emit(1)
    var selected_sector := str(sector.get_item_metadata(1))
    var name_input := named("design-name-input") as LineEdit
    name_input.text = local("Mill Gate Colours", "Цвета заводских ворот")
    name_input.text_changed.emit(name_input.text)
    if not await activate(named("design-cut-cards") as Button): return
    await move_cut(2)
    var compare := OS.get_cmdline_user_args().has("--compare-revisions")
    var revision := 2 if compare else 1
    if compare:
        if not await activate(named("design-save") as Button): return
        if not await shot("02a-first-revision"): return
    if not await activate(named("design-cut-shape") as Button): return
    await move_cut(6)
    if not await activate(named("design-cut-flags") as Button): return
    await move_cut(11)
    var layers := named("design-layers") as ItemList
    if not need(layers.item_count == 3, "The material composition lost a layer"): return
    var preview := named("design-sector-proof")
    if not need(preview != null and preview.is_visible_in_tree(), "The edited sector has no stand mock-up"): return
    if not await activate(named("design-save") as Button): return
    if compare:
        var earlier := named("workshop-revision-proof-earlier") as OptionButton
        var changed := named("workshop-revision-proof-changed") as Label
        if not need(earlier != null and earlier.item_count == 1 and changed != null and changed.is_visible_in_tree() and not " 0 " in changed.text, "Different revisions failed their visual comparison"): return
        var scroller := named("campaign-scroll") as ScrollContainer
        scroller.ensure_control_visible(named("workshop-revision-proof-earlier-grid"))
        if not await shot("02b-earlier-grid"): return
        scroller.ensure_control_visible(changed)
        if not await shot("02c-latest-grid"): return
        print("Published comparison · ", changed.text)
    var review := named("workshop-review-saved-design") as Button
    if not need(review != null and review.is_visible_in_tree() and not review.disabled, "Saved revision is unavailable for its fixture"): return
    (named("campaign-scroll") as ScrollContainer).scroll_vertical = 0
    if not await shot("02-sector-workshop") or not await activate(review): return
    var layout := named("matchday-layout-picker") as OptionButton
    if not need(layout != null and str(layout.get_item_metadata(layout.selected)).contains("@" + str(revision)), "The match did not select the saved design revision"): return
    var payment := named("matchday-choreography-commit") as Button
    await process_frame
    if not need(root.gui_get_focus_owner() == payment, "Fixture handoff did not focus the actual payment choice"): return
    if not await activate(payment): return
    var commitment := await snapshot()
    var designs: Array = commitment.get("StandDesigns", [])
    var displays: Array = commitment.get("Choreographies", [])
    if not need(designs.size() == 1 and displays.size() == 1, "The paid selection produced an unexpected display or revision count"): return
    var revs: Array = designs[0]["Revisions"]
    if not need(revs.size() == revision and revs[-1]["Layers"].size() == 3 and (not compare or revs[0]["Layers"].size() == 1), "Saved layers do not match the two stand compositions"): return
    var terms: Dictionary = displays[0].get("Design", {})
    if not need(terms.get("DesignId") == designs[0]["Id"] and int(terms.get("Revision")) == revision and terms.get("SectorId") == selected_sector and float(displays[0]["Cost"]) > 0, "Paid terms differ from the saved sector revision"): return
    var selected_group: String = commitment["SelectedOrganizationId"]
    var pay_id: String = displays[0]["TransactionId"]
    var receipts: Array = commitment["Transactions"].filter(func(t): return t["Id"] == pay_id and t["Source"] == selected_group and is_equal_approx(float(t["Amount"]), -float(displays[0]["Cost"])))
    if not need(receipts.size() == 1, "Missing the group's exact display payment"): return
    if not await shot("03-paid-matchday"): return
    if not await activate(button("To next fixture", "К матчу")): return
    var played := await snapshot()
    var result: Dictionary = played["Choreographies"][0]["Outcome"]
    if not need(result.has("HistoryId") and result.get("Quality") != null and result["OrganizerParticipantIds"].size() > 0, "Played stand has no dated quality or participating members"): return
    var sketch := named("matchday-ground-sketch")
    if not need(sketch != null and sketch.is_visible_in_tree(), "The recorded stand is absent from the matchday"): return
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(sketch)
    if not await shot("04-played-sector"): return
    if not await activate(button("Load", "Загрузить")): return
    for wait_frame in range(600):
        await process_frame
        if named("campaign-loading") == null:
            break
    var status := named("campaign-status") as Label
    if not need(status != null and status.text == local("Campaign loaded.", "Кампания загружена."), "The saved performance did not reload"): return
    var resumed := await snapshot()
    if not need(resumed.get("Choreographies", []) == played["Choreographies"] and resumed.get("StandDesigns", []) == designs,
        "Reload changed the sector revision or its measured result"): return
    print("TERRACE DISPLAY CHAIN PASS · ", selected_sector, " · ", designs[0]["Name"], " r", revision, " · ", displays[0]["Cost"], " paid · ", result["OrganizerParticipantIds"].size(), " holders · quality ", result["Quality"], " · ", root.size)

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    var isolated := "terrace-display-chain-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not need(ProjectSettings.globalize_path("user://").trim_suffix("/").get_file() == isolated, "Unsafe save directory"):
        quit(1)
        return
    if not need(change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene"))) == OK, "Startup failed"):
        quit(1)
        return
    await scene_changed
    await exercise()
    quit(1 if failed else 0)
