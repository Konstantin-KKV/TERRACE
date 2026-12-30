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
        if b.is_visible_in_tree() and b.name == &"nav-relationships": nav = b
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
    for name in ["iceberg-reading-key", "iceberg-tier-C", "iceberg-latest-note", "iceberg-review-inquiry", "iceberg-review-meeting"]:
        var item := scene.find_child(name, true, false) as Control
        if not item or not item.is_visible_in_tree() or (DisplayServer.get_name() != "headless" and not root.get_visible_rect().encloses(item.get_global_rect())):
            fail("Missing or clipped contact information: " + name); return
    var inquiry := scene.find_child("iceberg-review-inquiry", true, false) as Button
    var meeting := scene.find_child("iceberg-review-meeting", true, false) as Button
    if "30" not in inquiry.text or "970" not in inquiry.tooltip_text or "50" not in meeting.text or "950" not in meeting.tooltip_text:
        fail("Both actual tariffs and resulting balances should be available on the first contact"); return
    await film_pause()
    if not await capture("01-sparse"): return
    var id := str(list.get_item_metadata(0))
    var group := "Железнодорожная трибуна" if russian else "Railway Terrace Group"
    var leader := "Павел Морозов" if russian else "Pavel Morozov"
    var search := scene.find_child("relationship-network-search", true, false) as LineEdit
    for word in ["Railway Terrace Group","Железнодорожная трибуна",""]:
        search.text=word
        search.text_changed.emit(word)
        await process_frame
        if list.item_count!=1 or not list.get_item_text(0).begins_with(group) or str(list.get_item_metadata(0))!=id:
            fail("Alias lost the visible group or selected a different id");return
    var box: Rect2 = chart.call("ConnectionBounds", id)
    var point := chart.get_global_transform() * box.get_center()
    if not chart.get_global_rect().has_point(point):
        fail("Documented group is not initially reachable"); return
    await pointer(point)
    for frame in 4: await process_frame
    var evidence := inspector.find_child("relationship-evidence-source", true, false) as Label
    if not inspector.is_visible_in_tree() or not has_label(inspector, group) or not has_label(inspector, leader) or evidence == null or "2026" not in evidence.text:
        fail("Mouse selection did not disclose the actual dated evidence"); return
    if not initial_bounds.size.is_equal_approx(chart.size):
        fail("Opening a dossier resized the iceberg"); return
    await film_pause()
    if not await capture("02-selected"): return
    var sources := inspector.find_child("iceberg-source-open", true, false) as Button
    if not sources: fail("The selected evidence has no source link"); return
    await pointer(sources.get_global_rect().get_center())
    for frame in 5: await process_frame
    var timeline := scene.find_child("relationship-timeline", true, false) as ItemList
    if not timeline or not timeline.is_visible_in_tree() or not timeline.has_focus() or timeline.get_selected_items().is_empty():
        await capture("02-missing-source")
        fail("No focus on the matching source, focus=%s, timeline=%s, visible=%s, rows=%s" % [root.gui_get_focus_owner(), timeline, timeline.is_visible_in_tree() if timeline else false, timeline.get_selected_items() if timeline else []]); return
    var item_text := str(timeline.get_item_metadata(timeline.get_selected_items()[0]))
    if "2026" not in item_text or group not in item_text:
        fail("Source did not match the first dated public statement"); return
    if not await capture("02-source"): return
    var history := scene.find_child("relationship-history-search", true, false) as LineEdit
    if not history or not history.is_visible_in_tree():
        fail("No searchable history in the dossier."); return
    history.text = "quietly committed"
    history.text_changed.emit(history.text)
    if timeline.item_count != 1 or timeline.is_item_selectable(0) or timeline.get_item_metadata(0) != null:
        fail("Hidden motive returned a record in the history index."); return
    history.text = "Railway Terrace Group"
    history.text_changed.emit(history.text)
    if timeline.get_selected_items().is_empty() or group not in str(timeline.get_item_metadata(timeline.get_selected_items()[0])):
        fail("History could not recover the visible statement."); return
    history.text = ""
    history.text_changed.emit("")
    await key(KEY_ESCAPE)
    for frame in 4: await process_frame
    if not inspector.is_visible_in_tree() or not chart.has_focus() or not has_label(inspector, group):
        fail("Returning from the source lost the highlighted group."); return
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
    for action in ["inquiry", "meeting"]:
        var quote := scene.find_child("iceberg-review-" + action, true, false) as Button
        await pointer(quote.get_global_rect().get_center())
        for frame in 5: await process_frame
        var operation := scene.find_child("relationship-" + action, true, false) as Button
        if not operation or not operation.has_focus() or operation.disabled:
            fail("Review should focus the chosen action before any charge: " + action); return
        await key(KEY_ESCAPE)
        for frame in 5: await process_frame
        if not inspector.is_visible_in_tree() or not chart.has_focus() or not has_label(inspector, "1000"):
            fail("Review changed the budget or lost the selected group."); return
        await key(KEY_ESCAPE)
        for frame in 3: await process_frame
    await film_pause()
    print("GODOT ICEBERG DESIGN PASS: sparse map, mouse hit, dated observer evidence, full-map action, keyboard selection and Escape.")
    root.close_requested.emit()
