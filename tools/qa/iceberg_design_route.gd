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
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)
        await process_frame
    await process_frame

func capture(name: String) -> bool:
    if captures.is_empty() or DisplayServer.get_name() == "headless": return true
    await RenderingServer.frame_post_draw
    return root.get_texture().get_image().save_png(captures.path_join(name + ".png")) == OK or fail("Capture failed: " + name)

func has_label(parent: Node, value: String) -> bool:
    for label in parent.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and value in label.text: return true
    return false

func run() -> void:
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", "terrace-codex-ice-design-" + str(OS.get_process_id()))
    russian = OS.get_cmdline_user_args().has("--language=ru")
    captures = OS.get_environment("TERRACE_CAPTURE_DIR")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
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
    var illustration: Texture2D = chart.call("IceIllustration")
    if (illustration == null) != OS.get_cmdline_user_args().has("--without-local-kit"):
        fail("Unexpected artwork in this launch mode"); return
    var export := OS.get_environment("TERRACE_QA_ICE_PLATE")
    if not export.is_empty():
        if illustration == null or illustration.get_image().save_png(export) != OK: fail("Cannot export the restored illustration"); return
    if not await capture("01-sparse"): return
    var id := str(list.get_item_metadata(0))
    var box: Rect2 = chart.call("ConnectionBounds", id)
    var point := chart.get_global_transform() * box.get_center()
    if not chart.get_global_rect().has_point(point):
        fail("Documented group is not initially reachable"); return
    await pointer(point)
    if not inspector.is_visible_in_tree(): print("Pointer ", point, " chart ", chart.get_global_rect(), " box ", box, " current bounds ", chart.call("ConnectionBounds", id), " hover ", root.gui_get_hovered_control(), " scroll ", chart.find_parent("ScrollContainer"))
    if not inspector.is_visible_in_tree() or not has_label(inspector, "Railway Terrace Group") or not has_label(inspector, "Pavel Morozov"):
        print("Visible inspector labels ", inspector.find_children("*", "Label", true, false).filter(func(label): return label.is_visible_in_tree()).map(func(label): return label.text))
        fail("Mouse selection did not disclose the actual dated evidence"); return
    if not await capture("02-selected"): return
    var back := scene.find_child("relationship-network-back", true, false) as Button
    await pointer(back.get_global_rect().get_center())
    if inspector.is_visible_in_tree() or not chart.has_focus(): fail("Full map did not restore the map and its focus"); return
    await key(KEY_HOME)
    await key(KEY_ENTER)
    if not inspector.is_visible_in_tree() or not chart.has_focus(): fail("Keyboard selection failed"); return
    if not await capture("03-keyboard-focus"): return
    await key(KEY_ESCAPE)
    if inspector.is_visible_in_tree() or not chart.has_focus(): fail("Escape did not return to the full map"); return
    print("GODOT ICEBERG DESIGN PASS: sparse map, mouse hit, dated observer evidence, full-map action, keyboard selection and Escape.")
    scene.queue_free()
    await process_frame
    await process_frame
    quit()
