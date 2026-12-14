extends SceneTree

var game: Control
var russian := false
var failure := false
var source := ""

func _initialize() -> void:
    run.call_deferred()

func expect(value: bool, message: String) -> bool:
    if not value:
        failure = true
        push_error(message)
    return value

func capture(state: String) -> void:
    if OS.get_cmdline_user_args().has("--require-phase5"):
        var expected := {"informal": "01-basement", "rented": "02-established", "fit-out": "02-established", "fitted": "03-center", "cultural-centre": "04-historic", "council": "meeting-room"}
        if expected.has(state):
            var node := "council-meeting-photo" if state == "council" else "hq-room-photograph"
            var plate := game.find_child(node, true, false) as TextureRect
            var path := OS.get_environment("TERRACE_DEV_LIBRARY").path_join("phase5/05_ENVIRONMENT_ASSETS/%s.png" % expected[state])
            var reference := Image.load_from_file(path)
            expect(plate != null and plate.texture != null and reference != null and plate.texture.get_image().get_data() == reference.get_data(), "Wrong room texture for " + state)
    var tiers := {"informal": 1, "rented": 2, "fit-out": 2, "fitted": 3, "cultural-centre": 4}
    if tiers.has(state):
        var stage := named("hq-room-environment")
        var occupied: Array[Rect2] = []
        var badges := named("hq-stage-states")
        if badges.size.y > 0:
            occupied.append(badges.get_global_rect())
        for chip in stage.find_children("*", "Button", false, false):
            var rect: Rect2 = chip.get_global_rect()
            for prior in occupied:
                expect(not prior.intersects(rect), "Room overlap " + state + ": " + str(chip.name))
            occupied.append(rect)
        var level := named("hq-infrastructure-level") as Label
        expect(level != null and level.text == "0%d / 04" % tiers[state], "Unexpected infrastructure at " + state)
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        if state != "council" and named("front-room") != null and named("front-room").is_visible_in_tree():
            if not await press(named("front-room")):
                return
            expect(named("campaign-scroll").get_global_rect().intersects(named("hq-room-environment").get_global_rect()), "Stage not visible in " + state)
        if OS.get_cmdline_user_args().has("--qa-draw"):
            RenderingServer.force_draw(false)
        else:
            await RenderingServer.frame_post_draw
        var file := "room-%s-%s-%s.png" % [state, source, "ru" if russian else "en"]
        expect(root.get_texture().get_image().save_png(destination.path_join(file)) == OK, "Could not capture room")

func inspect_room(rented: bool) -> void:
    await process_frame
    await process_frame
    var stage := game.find_child("hq-room-environment", true, false) as Control
    if not expect(stage != null and stage.is_visible_in_tree(), "Environment missing"):
        return
    var photo := stage.find_child("hq-room-photograph", true, false) as TextureRect
    expect(photo != null and photo.texture != null and photo.texture.get_width() >= 640, "Low-resolution or absent photograph")
    expect(stage.size.y >= 299, "Room image too small")
    inspect_journal(stage)
    source = str(stage.get_meta("source"))
    if OS.get_cmdline_user_args().has("--hq-shipped-art"):
        expect(source == "shipped", "Export fallback was not selected")
    if rented and OS.get_cmdline_user_args().has("--require-kit"):
        expect(source == "local-library", "Staged artwork unavailable")
    var points := ["hq-agenda", "hq-cashbook", "hq-history", "hq-steward-profile"]
    if named("hq-workshop-order") != null:
        points.append("hq-workshop-order")
    if rented:
        points.append_array(["hq-archive-cabinet", "hq-banner-shelf", "hq-travel-map", "hq-meeting-table"])
    var boxes: Array[Rect2] = []
    for key in points:
        var target := stage.find_child(key, true, false) as Button
        if not expect(target != null and not target.disabled, "Object unavailable: " + key):
            return
        var box := target.get_global_rect()
        expect(box.size.y >= 44 and target.focus_mode == Control.FOCUS_ALL, "Inaccessible object: " + key)
        expect(stage.get_global_rect().encloses(box), "Object label overflows: " + key)
        for previous in boxes:
            expect(not previous.intersects(box), "Overlapping room labels: " + key)
        boxes.append(box)
    await capture("rented" if rented else "informal")

func named(key: String) -> Control:
    return game.find_child(key, true, false) as Control

func button_named_text(label: String) -> Button:
    for candidate in game.find_children("*", "Button", true, false):
        if candidate.text == label and candidate.is_visible_in_tree():
            return candidate
    return null

func press(target: Button) -> bool:
    if not expect(target != null and target.is_visible_in_tree() and not target.disabled, "Cannot use " + str(target)):
        return false
    target.pressed.emit()
    await process_frame
    await process_frame
    return true

func roundtrip_room() -> void:
    if not OS.get_cmdline_user_args().has("--reload-room"):
        return
    var level := (named("hq-infrastructure-level") as Label).text
    var amount := (named("hq-cash") as Label).text
    var work := named("hq-stage-fit-out") != null
    var steward := (named("hq-steward-profile") as Button).icon
    var facts := {}
    for key in ["hq-record-members", "hq-record-objects", "hq-record-exhibitions"]:
        facts[key] = (named(key) as Label).text
    if not await press(button_named_text("Сохранить" if russian else "Save")):
        return
    if not await press(button_named_text("Загрузить" if russian else "Load")):
        return
    var loaded := "Кампания загружена." if russian else "Campaign loaded."
    var deadline := Time.get_ticks_msec() + 20000
    while (named("campaign-status") as Label).text != loaded and Time.get_ticks_msec() < deadline:
        await process_frame
    expect((named("campaign-status") as Label).text == loaded, "Room reload failed")
    await process_frame
    await process_frame
    expect((named("hq-infrastructure-level") as Label).text == level, "Level changed after reload")
    expect((named("hq-cash") as Label).text == amount, "Charge changed after reload")
    expect((named("hq-stage-fit-out") != null) == work, "Construction state changed after reload")
    expect(steward != null and steward == (named("hq-steward-profile") as Button).icon, "Portrait changed across reload")
    for key in facts:
        expect((named(key) as Label).text == facts[key], "Room record changed on reload: " + key)
    print("ROOM ROUNDTRIP PASS ", level, " cash ", amount, " ", facts)

func record_centre() -> void:
    if not await press(named("hq-fit-out-room")):
        return
    # Payment starts the work. The room changes only after the fit-out completes.
    await roundtrip_room()
    await capture("fit-out")
    if OS.get_cmdline_user_args().has("--fitted-only"):
        if await press(button_named_text("+7 дней" if russian else "+7 days")):
            await roundtrip_room()
            await capture("fitted")
        return
    for round_index in 2:
        if not await press(named("nav-culture")):
            return
        if not await press(named("read-programme")) or not await press(button_named_text("Запланировать событие" if russian else "Schedule community event")):
            return
        for day in 4:
            if not await press(button_named_text("+1 день" if russian else "+1 day")):
                return
        if round_index == 0:
            if not await press(named("nav-museum")):
                return
            var inventory := named("museum-list") as ItemList
            if not expect(inventory != null and inventory.item_count > 0, "Missing first evening's programme"):
                return
            inventory.select(0)
            inventory.item_selected.emit(0)
            if not await press(button_named_text("Добавить выбранный предмет" if russian else "Add selected object")):
                return
            if not await press(button_named_text("Открыть выставку" if russian else "Open exhibition")):
                return
    if not await press(named("nav-overview")):
        return
    if not expect(named("hq-cultural-centre") != null and named("hq-open-cultural-evening") != null, "Room programme did not earn a cultural centre"):
        return
    await roundtrip_room()
    expect(int((named("hq-record-exhibitions") as Label).text) > 0, "Exhibition missing from room history")
    await capture("cultural-centre")
    if not await press(named("hq-open-cultural-evening")):
        return
    expect(named("hq-open-cultural-evening") == null, "Booked evening can be charged twice")

func record_matchday_room() -> void:
    if not await press(button_named_text("+7 дней" if russian else "+7 days")):
        return
    var choice := button_named_text("Флаги по секторам" if russian else "Coordinated flags")
    if not expect(choice != null and not choice.disabled, "Flags option unavailable"):
        return
    choice.button_pressed = true
    if not await press(button_named_text("Внести 60 и утвердить «Флаги по секторам»" if russian else "Pay 60 and confirm Coordinated flags")):
        return
    var activity := named("hq-activity") as Label
    if not expect(activity != null and activity.text.contains("подготовка" if russian else "Preparing"), "No dated match preparation"):
        return
    await capture("preparing")
    for day in 2:
        if not await press(button_named_text("+1 день" if russian else "+1 day")):
            return
    activity = named("hq-activity") as Label
    if not expect(activity != null and activity.text.contains("перформанс" if russian else "stand display"), "No completed stand display to celebrate"):
        return
    await capture("celebrating")

func record_temporary_room() -> void:
    if not await press(named("nav-culture")) or not await press(named("read-programme")) or not await press(button_named_text("Запланировать событие" if russian else "Schedule community event")):
        return
    for day in 4:
        if not await press(button_named_text("+1 день" if russian else "+1 day")):
            return
    if not await press(named("nav-overview")):
        return
    if not expect(named("hq-temporary-venue") != null, "Booked evening has no temporary meeting location"):
        return
    source = "shipped"
    await capture("one-day-meeting")
    if not await press(button_named_text("+1 день" if russian else "+1 day")):
        return
    expect(named("hq-temporary-venue") == null, "The single-day venue was treated as a permanent room")

func record_loss() -> void:
    (named("nav-records") as Button).pressed.emit()
    await process_frame
    var spend := button_named_text("Оплатить" if russian else "Spend")
    if not expect(spend != null, "Could not open group spending"):
        return
    var amount := spend.get_parent().get_child(0) as SpinBox
    var purpose := spend.get_parent().get_child(1) as LineEdit
    amount.value = amount.max_value
    purpose.text = "Print run" if not russian else "Печать тиража"
    spend.pressed.emit()
    (named("nav-overview") as Button).pressed.emit()
    await process_frame
    await process_frame
    var at_risk := named("hq-activity") as Label
    if not expect(at_risk != null and at_risk.text.contains("аренд" if russian else "rent"), "No recorded rent risk"):
        return
    await capture("risk")
    var advance := button_named_text("+7 дней" if russian else "+7 days")
    if not expect(advance != null, "Could not advance to rent collection"):
        return
    advance.pressed.emit()
    await process_frame
    await process_frame
    var lost := named("hq-activity") as Label
    var stage := named("hq-room-environment")
    if not expect(lost != null and lost.text.contains("потеряла" if russian else "lost") and stage.find_child("hq-archive-cabinet", true, false) == null,
        "Expected dated loss of the premises and removal of the cabinet"):
        return
    inspect_journal(stage)
    source = str(stage.get_meta("source"))
    await capture("lost")

func inspect_journal(stage: Control) -> void:
    var journal := named("hq-journal")
    expect(stage.size.x >= root.get_visible_rect().size.x * 0.67, "Decision panel dominates room")
    expect(journal != null and journal.get_global_rect().end.x <= root.get_visible_rect().end.x, "Journal clipped")
    var tabs := named("hq-priority-tabs")
    if tabs != null:
        var edge := tabs.global_position.x
        for tab in tabs.get_children():
            var bounds: Rect2 = tab.get_global_rect()
            expect(bounds.position.x >= edge - 1 and bounds.end.x <= journal.get_global_rect().end.x + 1, "Priority overflow or wrap")
            expect(bounds.size.y >= 44 and tab.focus_mode != Control.FOCUS_NONE, "Small or unfocusable priority")
            edge = bounds.end.x

func check_tab_order() -> void:
    var path := ["nav-overview", "nav-group", "nav-matchday", "nav-relationships", "nav-culture", "nav-museum", "nav-world", "nav-records", "campaign-main-menu",
        "campaign-save-command", "campaign-load-command", "campaign-tools"]
    named(path.front()).grab_focus()
    for backward in [false, true]:
        if backward:
            path.reverse()
        for destination in path.slice(1):
            for down in [true, false]:
                var event := InputEventKey.new()
                event.keycode = KEY_TAB
                event.shift_pressed = backward
                event.pressed = down
                root.push_input(event, true)
            await process_frame
            if not expect(root.gui_get_focus_owner() == named(destination), "Tab sequence failed at " + destination):
                return
    expect((named("nav-overview") as Button).button_pressed, "Tab moved selection")

func inspect_shell() -> void:
    var nav := named("campaign-navigation") as HBoxContainer
    var content := named("campaign-scroll") as ScrollContainer
    if not expect(nav != null and content != null, "Missing navigation or workspace"):
        return
    var viewport := root.get_visible_rect()
    expect(nav.size.x >= viewport.size.x * 0.93, "Navigation does not span the pitch")
    expect(content.size.x >= viewport.size.x * 0.93, "Workspace lost width to a rail")
    expect(content.global_position.y >= nav.get_global_rect().end.y - 1, "Navigation overlaps workspace")
    expect(content.size.y >= viewport.size.y * 0.69, "Chrome consumes too much of the viewport")
    for id in ["campaign-files", "campaign-identity", "campaign-advance", "campaign-tools"]:
        var control := named(id)
        expect(control != null and viewport.encloses(control.get_global_rect()), "Header outside viewport: " + id)
    expect(content.global_position.y <= viewport.size.y * 0.145, "Closed campaign header should occupy only two rows")
    expect(not named("campaign-system").is_visible_in_tree(), "Preferences should be folded on entry")
    var edge := nav.global_position.x
    var selected := 0
    for key in ["overview", "group", "matchday", "relationships", "culture", "museum", "world", "records", "menu"]:
        var target := named("campaign-main-menu" if key == "menu" else "nav-" + key) as Button
        if not expect(target != null and target.is_visible_in_tree(), "Inaccessible destination: " + key):
            continue
        if target.icon != null and not target.text.is_empty():
            expect(target.icon_alignment != HORIZONTAL_ALIGNMENT_CENTER, "Icon painted over chapter title: " + key)
        var bounds := target.get_global_rect()
        expect(bounds.position.x >= edge - 1 and bounds.end.x <= viewport.end.x + 1, "Clipped or overlapping destination: " + key)
        expect(bounds.size.y >= 44 and target.focus_mode != Control.FOCUS_NONE, "Small or unfocusable destination: " + key)
        for state in ["normal", "hover", "pressed", "hover_pressed"]:
            var style := target.get_theme_stylebox(state) as StyleBoxFlat
            if style == null:
                continue
            var ink := target.get_theme_color("font_color" if state == "normal" else "font_" + state + "_color")
            var fg := ink.srgb_to_linear().get_luminance()
            var bg := style.bg_color.srgb_to_linear().get_luminance()
            expect((maxf(fg, bg) + 0.05) / (minf(fg, bg) + 0.05) >= 4.5, "Low contrast: " + key + " " + state)
        edge = bounds.end.x
        if target.button_pressed: selected += 1
    expect(selected == 1, "Exactly one destination must be selected")

func check_room_objects() -> void:
    var balance := (named("hq-cash") as Label).text
    var steward_icon := (named("hq-steward-profile") as Button).icon
    var targets := {
        "hq-cashbook": "records", "hq-history": "museum", "hq-steward-profile": "group",
        "hq-banner-shelf": "culture", "hq-archive-cabinet": "records",
        "hq-meeting-table": "group", "hq-travel-map": "world", "hq-workshop-order": "culture"
    }
    var first := named("hq-agenda")
    first.grab_focus()
    var visited := []
    for step in 16:
        var owner := root.gui_get_focus_owner()
        if owner == null or owner.get_parent() != named("hq-room-environment"):
            break
        visited.append(str(owner.name))
        for down in [true, false]:
            var tab := InputEventKey.new()
            tab.keycode = KEY_TAB
            tab.pressed = down
            root.push_input(tab, true)
        await process_frame
    for id in targets:
        expect(visited.has(id), "Missing keyboard target " + id)
        var target := named(id) as Button
        if not expect(target != null and target.is_visible_in_tree(), "Missing room target " + id):
            return
        var scroll := named("campaign-scroll") as ScrollContainer
        scroll.scroll_vertical = 0
        await process_frame
        if not await press(named("front-room")):
            return
        var point := target.get_global_rect().get_center()
        if not expect(scroll.get_global_rect().has_point(point), "Offscreen room target " + id):
            return
        for down in [true, false]:
            var click := InputEventMouseButton.new()
            click.position = point
            click.button_index = MOUSE_BUTTON_LEFT
            click.pressed = down
            root.push_input(click, true)
        await process_frame
        await process_frame
        if not expect((named("nav-" + targets[id]) as Button).button_pressed, "Wrong destination " + id):
            return
        if id == "hq-banner-shelf":
            expect((named("workshop-tabs") as TabContainer).current_tab == 1, "Banner inventory unavailable")
        elif id == "hq-workshop-order":
            expect(named("design-sector").is_visible_in_tree(), "Sector editor unavailable")
        elif id == "hq-steward-profile":
            var roster := named("assembly-member-list") as ItemList
            if not expect(roster.get_selected_items().size() == 1, "Steward not selected"):
                return
            var row := roster.get_selected_items()[0]
            var steward_id := str(roster.get_item_metadata(row))
            expect(roster.get_item_icon(row) == steward_icon, "HQ and roster portraits differ")
            var seen := {}
            for list in [roster, named("assembly-recruitment-list")]:
                for index in list.item_count:
                    var icon: Texture2D = list.get_item_icon(index)
                    expect(icon != null, "Missing identity icon")
                    if icon is AtlasTexture:
                        var crop: Rect2 = icon.region
                        var identity := str(list.get_item_metadata(index))
                        expect(seen.get(crop, identity) == identity, "Same portrait assigned to distinct people")
                        seen[crop] = identity
            var matched := false
            for photo in game.find_children("*", "TextureRect", true, false):
                if photo.has_meta("portrait_id") and str(photo.get_meta("portrait_id")) == steward_id:
                    expect(photo.texture == steward_icon, "Inconsistent named portrait")
                    matched = true
            expect(matched, "Missing steward portrait in member views")
        elif id == "hq-archive-cabinet":
            expect(named("archive-search").has_focus(), "No archive focus")
        if not await press(named("nav-overview")):
            return
        expect((named("hq-cash") as Label).text == balance, "Room shortcut spent money: " + id)

func run() -> void:
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var isolated := "terrace-physical-room-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not expect(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == isolated, "Unsafe test folder"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    game = current_scene
    await inspect_room(false)
    inspect_shell()
    if OS.get_cmdline_user_args().has("--resize-shell"):
        var original := root.size
        var balance := (named("hq-cash") as Label).text
        for target in [Vector2i(1920, 1080), original]:
            root.size = target
            for frame in 8:
                await process_frame
            expect(root.size == target, "Window did not reach requested size")
            inspect_shell()
            await check_tab_order()
            for destination in ["group", "matchday", "relationships", "culture", "museum", "world", "records", "overview"]:
                var destination_id: String = "nav-" + destination
                if not await press(named(destination_id)):
                    quit(1)
                    return
                inspect_shell()
                expect((named(destination_id) as Button).button_pressed, "Wrong destination after resize: " + destination)
            expect((named("hq-cash") as Label).text == balance, "Resize changed cash")
    if OS.get_cmdline_user_args().has("--temporary"):
        await record_temporary_room()
    var rent := game.find_child("hq-rent-room", true, false) as Button
    if expect(rent != null and not rent.disabled, "Cannot rent test room"):
        rent.pressed.emit()
        await inspect_room(true)
        if OS.get_cmdline_user_args().has("--objects"):
            await check_room_objects()
        if OS.get_cmdline_user_args().has("--matchday-states"):
            await record_matchday_room()
        if OS.get_cmdline_user_args().has("--centre"):
            await record_centre()
        if OS.get_cmdline_user_args().has("--loss"):
            await record_loss()
    if OS.get_cmdline_user_args().has("--council"):
        await check_tab_order()
        var point := named("nav-group").get_global_rect().get_center()
        for down in [true, false]:
            var click := InputEventMouseButton.new()
            click.position = point
            click.button_index = MOUSE_BUTTON_LEFT
            click.pressed = down
            root.push_input(click, true)
        await process_frame
        await process_frame
        var members := game.find_children("council-member-*", "Button", true, false)
        expect(members.size() >= 2, "Two pilot council members expected")
        for member in members:
            expect(root.get_visible_rect().has_point(member.get_global_rect().get_center()), "Initial council profile below fold")
        await capture("council")
        inspect_shell()
        named("nav-overview").grab_focus()
        for down in [true, false]:
            var key := InputEventKey.new()
            key.keycode = KEY_ENTER
            key.pressed = down
            root.push_input(key, true)
        await process_frame
        await process_frame
        expect(named("hq-journal") != null and (named("nav-overview") as Button).button_pressed, "Keyboard return to HQ failed")
        inspect_shell()
    if not failure:
        print("GODOT ROOM ENVIRONMENT PASS: real tenancy, object bounds, source ", source, ", ", "RU" if russian else "EN")
    quit(1 if failure else 0)
