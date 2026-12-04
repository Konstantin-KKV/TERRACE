extends SceneTree
# Selects a real host city, then opens its actual fixture in the calendar and Matchday.

var scene: Node
var russian: bool
var capture_dir: String

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func press(label: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text == label:
            button.pressed.emit()
            return true
    fail("Atlas route button unavailable: " + label)
    return false

func shows(fragment: String) -> bool:
    for label in scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.contains(fragment):
            return true
    return false

func capture(name: String) -> bool:
    if capture_dir.is_empty() or DisplayServer.get_name() == "headless":
        return true
    if not capture_dir.is_absolute_path() or not DirAccess.dir_exists_absolute(capture_dir):
        fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
        return false
    await process_frame
    await RenderingServer.frame_post_draw
    if root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png")) != OK:
        fail("Could not save " + name)
        return false
    return true

func run() -> void:
    var isolated := "terrace-codex-atlas-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    russian = OS.get_cmdline_user_args().has("--language=ru")
    capture_dir = OS.get_environment("TERRACE_CAPTURE_DIR")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if not press("Мир и календарь" if russian else "World & calendar"):
        return
    await process_frame
    await process_frame
    var cities := ["Moscow", "Saint Petersburg", "Kazan", "Yekaterinburg"]
    for city in cities:
        var marker := scene.find_child("world-atlas-city-" + city, true, false) as Button
        if marker == null or not marker.is_visible_in_tree() or marker.disabled or marker.focus_mode != Control.FOCUS_ALL:
            fail("Missing keyboard-accessible atlas city: " + city)
            return
    if scene.find_child("world-atlas-city-Northport", true, false) != null:
        fail("A fictional city was plotted as real geography.")
        return

    var unrelated := scene.find_child("world-atlas-city-Kazan", true, false) as Button
    unrelated.pressed.emit()
    var calendar_action := scene.find_child("world-atlas-fixture", true, false) as Button
    if calendar_action == null or calendar_action.disabled or not calendar_action.text.contains("в календаре" if russian else "in the calendar"):
        fail("A fixture without the selected group should open its calendar entry.")
        return
    calendar_action.pressed.emit()
    await process_frame
    if not shows("River Meadow Ground"):
        fail("The city shortcut did not select the Kazan fixture in the calendar.")
        return

    var destination := scene.find_child("world-atlas-city-Saint Petersburg", true, false) as Button
    destination.grab_focus()
    if not destination.has_focus():
        fail("Could not focus the Saint Petersburg marker.")
        return
    destination.pressed.emit()
    var fixture := scene.find_child("world-atlas-fixture", true, false) as Button
    if fixture == null or fixture.disabled or not shows("White Borough"):
        fail("Saint Petersburg did not expose its next actual fixture.")
        return
    if not await capture("01-world-atlas"):
        return
    fixture.pressed.emit()
    var match_date := scene.find_child("matchday-fixture-date", true, false) as Label
    if not shows("White Borough Oval") or match_date == null or not match_date.is_visible_in_tree() \
        or match_date.get_meta("fixture_date", "") != "2026-07-24":
        fail("Atlas city did not lead to the 24 July White Borough fixture.")
        return
    if not await capture("02-world-fixture"):
        return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT ATLAS PASS: geographic city selection and next live fixture.")
    quit()
