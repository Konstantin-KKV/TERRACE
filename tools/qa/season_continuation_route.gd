extends SceneTree

var scene: Node
var snapshot_path: String

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func action(label: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.text == label:
            if button.disabled:
                fail("Disabled: " + label)
                return false
            button.pressed.emit()
            return true
    fail("Missing: " + label)
    return false

func save_state() -> Dictionary:
    if not action("Save"):
        return {}
    var saved := FileAccess.get_file_as_string(snapshot_path)
    var state: Variant = JSON.parse_string(saved)
    return state if state is Dictionary else {}

func visible_label(fragment: String) -> bool:
    for label in scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.contains(fragment):
            return true
    return false

func verify_archive_years() -> bool:
    if not action("Ledger & archive"):
        return false
    for dropdown in scene.find_children("*", "OptionButton", true, false):
        if not dropdown.is_visible_in_tree() or dropdown.item_count != 3 or dropdown.get_item_text(0) != "All years":
            continue
        if dropdown.get_item_text(1) != "2027" or dropdown.get_item_text(2) != "2026":
            return false
        dropdown.select(2)
        dropdown.item_selected.emit(2)
        for field in scene.find_children("*", "LineEdit", true, false):
            if field.is_visible_in_tree() and field.placeholder_text == "Search these records":
                field.text = "Pilot League 2026 completed"
                field.text_changed.emit(field.text)
                return visible_label("Showing 1 of ") and visible_label("2026-09-18")
        return false
    return false

func run() -> void:
    var isolated := "terrace-codex-season-continuation-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if snapshot_path.get_base_dir().get_file() != isolated or FileAccess.file_exists(snapshot_path):
        fail("Save destination failed isolation check.")
        return
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    for round_index in range(6):
        if not action("To next fixture"):
            return
    var first := save_state()
    if first.get("Seasons", []).size() != 2 or first.get("Fixtures", []).size() != 24:
        fail("The home calendar did not expose a following season.")
        return
    if not action("World & calendar") or not visible_label("FINAL RESULT") or not visible_label("Pilot League 2027"):
        fail("The league table must show the finished season and the next season's opening together.")
        return
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        if not destination.is_absolute_path() or not DirAccess.dir_exists_absolute(destination):
            fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
            return
        await process_frame
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(destination.path_join("season-continuation.png")) != OK:
            fail("Could not save the season continuation capture.")
            return
    if not action("Load") or not action("+1 day"):
        return
    var reloaded := save_state()
    if first["Seasons"] != reloaded["Seasons"]:
        fail("Reload/advance changed the season registration.")
        return
    for round_index in range(6):
        if not action("To next fixture"):
            return
    var second := save_state()
    if second.get("Seasons", []).size() != 3 or second.get("Fixtures", []).size() != 36:
        fail("Season three is not scheduled after playing season two.")
        return
    if second["Seasons"][0] != first["Seasons"][0]:
        fail("The first season changed.")
        return
    var champions := 0
    for event in second["History"]:
        if event["Type"] == "SeasonCompleted":
            champions += 1
    if champions != 2:
        fail("Expected exactly two separate completed seasons in history.")
        return
    if not verify_archive_years():
        fail("The archive year index did not restore the 2026 record.")
        return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT CONTINUATION PASS: 2 completed seasons, 36 distinct scheduled fixtures across 3 seasons, original record unchanged after reload.")
    quit()
