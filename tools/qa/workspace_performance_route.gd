extends SceneTree
# Run in a native window with a compact long campaign containing an existing personal diary.
# Pass the absolute path to the benchmark snapshot as the sole Godot user argument.

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> void:
    printerr(reason)
    quit(1)

func world_button(caption: String) -> Button:
    for button in current_scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == caption:
            return button
    return null

func present() -> void:
    await process_frame
    if DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw

func open_view(caption: String, required_control: String) -> bool:
    var button := world_button(caption)
    if button == null:
        fail("Benchmark action unavailable: " + caption)
        return false
    var started := Time.get_ticks_usec()
    button.pressed.emit()
    var action_us := Time.get_ticks_usec() - started
    await present()
    var control := current_scene.find_child(required_control, true, false) as Control
    if control == null or not control.is_visible_in_tree():
        fail("Benchmark view did not open: " + required_control)
        return false
    print("WORKSPACE ", caption, " action_ms=", action_us / 1000.0, " frame_ms=", (Time.get_ticks_usec() - started) / 1000.0)
    return true

func scroll_sample(label: String, bar: ScrollBar) -> bool:
    var range_end := bar.max_value - bar.page
    if range_end < 2:
        fail("Benchmark content did not need scrolling: " + label)
        return false
    var durations: Array[float] = []
    for step in range(1, 41):
        var started := Time.get_ticks_usec()
        bar.value = range_end * step / 41.0
        await present()
        durations.append((Time.get_ticks_usec() - started) / 1000.0)
    durations.sort()
    print("SCROLL ", label, " median_ms=", (durations[19] + durations[20]) / 2.0, " p95_ms=", durations[37], " max_ms=", durations[39])
    return true

func run() -> void:
    var args := OS.get_cmdline_user_args()
    var fresh := args.has("--new")
    if args.size() != 1 or (not fresh and not args[0].is_absolute_path()):
        fail("Supply one absolute benchmark save path.")
        return
    var isolated := "terrace-codex-workspace-perf-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    DirAccess.make_dir_recursive_absolute(path.get_base_dir())
    if not path.contains(isolated) or FileAccess.file_exists(path) or (not fresh and DirAccess.copy_absolute(args[0], path) != OK):
        fail("Could not isolate the benchmark slot.")
        return
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    await present()
    print("MENU first_draw_ms=",Time.get_ticks_msec())
    var resume := current_scene.find_child("start-new" if fresh else "start-continue", true, false) as Button
    var started := Time.get_ticks_msec()
    resume.pressed.emit()
    await scene_changed
    while current_scene.has_node("campaign-loading") and Time.get_ticks_msec() < started + 60000:
        await process_frame
    var status := current_scene.find_child("campaign-status", true, false) as Label
    if status == null or (not fresh and status.text != "Campaign loaded."):
        fail("The long benchmark campaign did not load.")
        return
    await present()
    print("LOAD ready_ms=", Time.get_ticks_msec() - started, " viewport=", DisplayServer.window_get_size())
    if not await open_view("Ledger & archive", "archive-records"):
        return
    var archive := current_scene.find_child("archive-records", true, false) as ItemList
    if fresh:
        await cycle_views()
        return
    if archive.item_count != 80:
        fail("The long archive did not open a bounded 80-entry page.")
        return
    if not await scroll_sample("archive", archive.get_v_scroll_bar()):
        return
    if not await open_view("Personal career", "career-records-toggle"):
        return
    var diary := current_scene.find_child("campaign-scroll", true, false) as ScrollContainer
    if not await scroll_sample("career diary", diary.get_v_scroll_bar()):
        return
    var older := current_scene.find_child("career-records-toggle", true, false) as Button
    var page_started := Time.get_ticks_usec()
    older.pressed.emit()
    await present()
    print("PAGE diary older_ms=", (Time.get_ticks_usec() - page_started) / 1000.0)
    var organization := world_button("Organization mode")
    if organization == null:
        fail("Could not leave the diary.")
        return
    organization.pressed.emit()
    if not await open_view("World & calendar", "world-atlas-inspector"):
        return
    var map := current_scene.find_child("world-atlas-map", true, false) as Control
    if map != null and not map.is_visible_in_tree():
        # A foreign club opens its own league sheet first. Select the domestic map through the actual directory.
        var directory := current_scene.find_child("world-atlas-city-directory", true, false) as OptionButton
        if directory == null or not directory.is_visible_in_tree():
            fail("The long campaign has no return route from its regional league sheet.")
            return
        directory.select(0)
        directory.item_selected.emit(0)
        await present()
    if map == null or not map.is_visible_in_tree():
        fail("The domestic atlas did not open.")
        return
    var map_scroll := current_scene.find_child("campaign-scroll", true, false) as ScrollContainer
    if not await scroll_sample("map workspace", map_scroll.get_v_scroll_bar()):
        return
    var marker := current_scene.find_child("world-atlas-city-Saint Petersburg", true, false) as Button
    if marker == null or not marker.is_visible_in_tree():
        fail("Expected the Saint Petersburg map marker.")
        return
    var marker_started := Time.get_ticks_usec()
    marker.pressed.emit()
    await present()
    print("SELECT map city_ms=", (Time.get_ticks_usec() - marker_started) / 1000.0)
    await cycle_views()

func cycle_views() -> void:
    var targets := ["culture", "matchday", "relationships", "world", "records"]
    var views := ["design-canvas", "matchday-ticket-title", "relationship-network-chart", "world-atlas", "archive-records"]
    var memory := OS.get_static_memory_usage()
    var nodes := get_node_count()
    for i in 20:
        var index := i % targets.size()
        var nav := current_scene.find_child("nav-"+targets[index], true, false) as Button
        if nav == null or not nav.is_visible_in_tree() or nav.disabled:
            fail("Missing navigation "+targets[index])
            return
        var start := Time.get_ticks_usec()
        nav.pressed.emit()
        var dispatched := Time.get_ticks_usec()
        await present()
        var view := current_scene.find_child(views[index], true, false) as Control
        if view == null or not view.is_visible_in_tree():
            fail("Missing workspace "+views[index])
            return
        print("CYCLE ", i, " ", targets[index], " frame_ms=",(Time.get_ticks_usec()-start)/1000.0,
            " action_ms=",(dispatched-start)/1000.0)
        if i == 4:
            await present()
            print("WARM godot_bytes=", OS.get_static_memory_usage(), " nodes=",get_node_count())
    await present()
    print("MEMORY godot_bytes_start=", memory, " end=",OS.get_static_memory_usage()," nodes_start=",nodes," end=",get_node_count())
    print("GODOT WORKSPACE PERFORMANCE PASS")
    quit()
