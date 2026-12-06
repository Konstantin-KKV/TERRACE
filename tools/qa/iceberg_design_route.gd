extends SceneTree

var scene: Node
var russian: bool
var captures: String

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> bool:
    push_error(reason)
    quit(1)
    return false

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event, true)
        await process_frame

func pointer(at: Vector2) -> void:
    var move := InputEventMouseMotion.new()
    move.position = at
    move.global_position = at
    root.push_input(move, true)
    await process_frame
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        event.pressed = down
        root.push_input(event, true)
        await process_frame
    await process_frame

func capture(name: String) -> bool:
    if captures.is_empty() or DisplayServer.get_name() == "headless": return true
    await RenderingServer.frame_post_draw
    return root.get_texture().get_image().save_png(captures.path_join(name + ".png")) == OK or fail("Capture failed: " + name)

func film_pause() -> void:
    if OS.get_cmdline_user_args().has("--film"):
        for frame in 30: await process_frame

func has_label(parent: Node, value: String) -> bool:
    for label in parent.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and value in label.text: return true
    return false

func run() -> void:
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", "terrace-codex-ice-design-" + str(OS.get_process_id()))
    russian = OS.get_cmdline_user_args().has("--language=ru")
    captures = OS.get_environment("TERRACE_CAPTURE_DIR")
    var isolated_path := ProjectSettings.globalize_path("user://")
    if isolated_path.trim_suffix("/").get_file() != "terrace-codex-ice-design-" + str(OS.get_process_id()):
        fail("Unsafe QA presentation directory"); return
    if OS.get_cmdline_user_args().has("--large-ui"):
        DirAccess.make_dir_recursive_absolute(isolated_path)
        var config := ConfigFile.new()
        config.set_value("presentation", "interface_scale", "larger")
        if config.save("user://presentation.cfg") != OK: fail("Cannot configure the isolated scale"); return
        # The launcher applies the saved presentation to the window.
        change_scene_to_file("res://StartScene.tscn")
        await scene_changed
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    scene = current_scene
    await process_frame
    var nav: Button = null
    for b in scene.find_children("*", "Button", true, false):
        if b.is_visible_in_tree() and b.text == ("Отношения" if russian else "Relationships"): nav = b
    if not nav: fail("Cannot open relationships"); return
    await pointer(nav.get_global_rect().get_center())
    var chart := scene.find_child("relationship-network-chart", true, false) as Control
    var list := scene.find_child("relationship-network-known-list", true, false) as ItemList
    var inspector := scene.find_child("relationship-network-inspector", true, false) as Control
    if not chart.is_visible_in_tree() or inspector.is_visible_in_tree() or list.item_count != 1:
        fail("The initial map must show exactly one known group with its evidence closed."); return
    if not is_equal_approx(root.content_scale_factor, 1.25 if OS.get_cmdline_user_args().has("--large-ui") else 1.0):
        fail("Configured presentation scale was not applied"); return
    var initial_bounds := chart.get_global_rect()
    if DisplayServer.get_name() != "headless":
        var viewport := root.get_visible_rect()
        if not viewport.encloses(initial_bounds):
            fail("The entire iceberg must fit on first entry: " + str(initial_bounds) + " in " + str(viewport)); return
    var illustration: Texture2D = chart.call("IceIllustration")
    if (illustration == null) != OS.get_cmdline_user_args().has("--without-local-kit"):
        fail("Unexpected artwork in this launch mode"); return
    var export := OS.get_environment("TERRACE_QA_ICE_PLATE")
    if not export.is_empty():
        if illustration == null or illustration.get_image().save_png(export) != OK: fail("Cannot export the restored illustration"); return
    await film_pause()
    if not await capture("01-sparse"): return
    var id := str(list.get_item_metadata(0))
    var box: Rect2 = chart.call("ConnectionBounds", id)
    var point := chart.get_global_transform() * box.get_center()
    if not chart.get_global_rect().has_point(point):
        fail("Documented group is not initially reachable"); return
    await pointer(point)
    for frame in 4: await process_frame
    var evidence := inspector.find_child("relationship-evidence-source", true, false) as Label
    if not inspector.is_visible_in_tree() or not has_label(inspector, "Railway Terrace Group") or not has_label(inspector, "Pavel Morozov") or evidence == null or "2026" not in evidence.text:
        fail("Mouse selection did not disclose the actual dated evidence"); return
    if not initial_bounds.size.is_equal_approx(chart.size):
        fail("Opening a dossier resized the iceberg"); return
    await film_pause()
    if not await capture("02-selected"): return
    var back := scene.find_child("relationship-network-back", true, false) as Button
    var back_at := back.get_global_rect().get_center()
    await pointer(back_at)
    for frame in 4: await process_frame
    if inspector.is_visible_in_tree() or not chart.has_focus(): fail("Full map return left inspector=%s, focus=%s, back=%s, original pointer=%s" % [inspector.is_visible_in_tree(), root.gui_get_focus_owner(), back.get_global_rect(), back_at]); return
    # A pointer drag beginning on the same connection must pan without opening its dossier.
    box = chart.call("ConnectionBounds", id)
    point = chart.get_global_transform() * box.get_center()
    var down := InputEventMouseButton.new()
    down.position = point
    down.global_position = point
    down.button_index = MOUSE_BUTTON_LEFT
    down.button_mask = MOUSE_BUTTON_MASK_LEFT
    down.pressed = true
    root.push_input(down, true)
    await process_frame
    var motion := InputEventMouseMotion.new()
    motion.position = point + Vector2(59, 0)
    motion.global_position = motion.position
    motion.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(motion, true)
    await process_frame
    down.position = motion.position
    down.global_position = motion.position
    down.pressed = false
    down.button_mask = 0
    root.push_input(down, true)
    await process_frame
    if inspector.is_visible_in_tree(): fail("Dragging a connection opened its dossier."); return
    await key(KEY_HOME)
    await key(KEY_ENTER)
    if not inspector.is_visible_in_tree() or not chart.has_focus(): fail("Keyboard selection failed: focus=%s inspector=%s press=%s chart=%s" % [root.gui_get_focus_owner(), inspector.is_visible_in_tree(), point, chart.get_global_rect()]); return
    if not await capture("03-keyboard-focus"): return
    await key(KEY_ESCAPE)
    if inspector.is_visible_in_tree() or not chart.has_focus(): fail("Escape did not return to the full map"); return
    await film_pause()
    print("GODOT ICEBERG DESIGN PASS: sparse map, mouse hit, dated observer evidence, full-map action, keyboard selection and Escape.")
    root.close_requested.emit()
