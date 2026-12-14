extends SceneTree

var failed := false

func _initialize() -> void:
    run.call_deferred()

func expect(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func settle() -> void:
    for frame in 5:
        await process_frame

func click(id: String) -> bool:
    var button := named(id) as Button
    if not expect(button != null and button.is_visible_in_tree() and not button.disabled, "No button " + id):
        return false
    var centre := button.get_global_rect().get_center()
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = centre
        event.global_position = centre
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)
    await settle()
    return true

func capture(id: String) -> void:
    var directory := OS.get_environment("TERRACE_CAPTURE_DIR")
    if directory.is_empty() or DisplayServer.get_name() == "headless":
        return
    RenderingServer.force_draw(false)
    expect(root.get_texture().get_image().save_png(directory.path_join(id + ".png")) == OK, "Capture failed")

func run() -> void:
    var isolated := "terrace-front-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not expect(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == isolated, "Unsafe test folder"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
    await settle()
    var cash := (named("hq-cash") as Label).text
    for layout in ["Club", "Press", "Match"]:
        if layout != "Club" and not await click("front-" + layout):
            break
        var unique := {"Club":"front-room", "Press":"front-roster", "Match":"front-compare"}
        if not expect(named(unique[layout]) != null, "Wrong layout " + layout):
            break
        var viewport := named("campaign-scroll").get_global_rect().grow(1)
        var page := named("hq-front")
        if not expect(page != null and viewport.encloses(page.get_global_rect()), "Front outside viewport " + layout):
            break
        var buttons: Array[Rect2] = []
        for child in page.get_children():
            if child is Button:
                var rect: Rect2 = child.get_global_rect()
                expect(viewport.encloses(rect) and child.focus_mode == Control.FOCUS_ALL, "Inaccessible " + child.name)
                for previous in buttons:
                    expect(not previous.intersects(rect.grow(-1)), "Overlapping " + child.name)
                buttons.append(rect)
        capture(layout)
        if not await click("front-quote1"):
            break
        var choice := root.gui_get_focus_owner() as Button
        expect(choice != null and choice.name.begins_with("hq-choice-") and choice.button_pressed, "No journal selection")
        capture(layout + "-journal")
        expect(viewport.has_point(named("hq-journal").global_position), "Journal not aligned " + str(named("hq-journal").global_position) + " / " + str(viewport))
        expect((named("hq-cash") as Label).text == cash, "Opening a quote charged cash")
        if not await click("nav-overview"):
            break
    if not failed:
        named("front-Club").grab_focus()
        for down in [true, false]:
            var key := InputEventKey.new()
            key.keycode = KEY_ENTER
            key.pressed = down
            root.push_input(key, true)
        await settle()
        expect(named("front-room") != null, "Keyboard did not switch back to the club")
    if not failed:
        for destination in ["contacts", "match", "atlas", "workshop", "cash", "council"]:
            var tab := {"contacts":"relationships", "match":"matchday", "atlas":"world",
                "workshop":"culture", "cash":"records", "council":"group"}
            if not await click("front-" + destination):
                break
            expect((named("nav-" + tab[destination]) as Button).button_pressed, "Wrong destination " + destination)
            if not await click("nav-overview"):
                break
    if not failed:
        print("GODOT HQ FRONT PASS")
    quit(1 if failed else 0)
