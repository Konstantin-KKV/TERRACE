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

func click_at(control: Control, point: Vector2) -> void:
    var at := control.get_global_transform_with_canvas() * point
    var hover := InputEventMouseMotion.new()
    hover.position = at
    hover.global_position = at
    root.push_input(hover, true)
    # Dispatch one tap as a pair so unrelated desktop motion cannot turn it into a drag.
    for down in [true, false]:
        var mouse := InputEventMouseButton.new()
        mouse.position = at
        mouse.global_position = at
        mouse.button_index = MOUSE_BUTTON_LEFT
        mouse.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        mouse.pressed = down
        root.push_input(mouse, true)
    await process_frame
    await process_frame

func press(label: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == label:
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
    var path := ProjectSettings.globalize_path("user://").trim_suffix("/")
    if path.get_file() != isolated:
        fail("Unsafe atlas QA directory."); return
    var large_ui := OS.get_cmdline_user_args().has("--large-ui")
    if large_ui:
        DirAccess.make_dir_recursive_absolute(path)
        var config := ConfigFile.new()
        config.set_value("presentation", "interface_scale", "larger")
        if config.save("user://presentation.cfg") != OK:
            fail("Could not save isolated presentation scale."); return
        change_scene_to_file("res://StartScene.tscn")
        await scene_changed
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    scene = current_scene
    await process_frame
    if not is_equal_approx(root.content_scale_factor, 1.25 if large_ui else 1.0):
        fail("Atlas route did not apply the requested presentation size."); return
    if not press("Мир и календарь" if russian else "World & calendar"):
        return
    await process_frame
    await process_frame
    if not await capture("atlas-first-view"):
        return
    var directory := scene.find_child("world-ground-directory", true, false) as FoldableContainer
    var scope := scene.find_child("ground-directory-region", true, false) as OptionButton
    var registered := scene.find_child("ground-directory-list", true, false) as ItemList
    var official := scene.find_child("ground-directory-source", true, false) as LinkButton
    if directory == null or scope == null or registered == null or official == null or scope.item_count < 3:
        fail("The geographic directory did not expose its regions and primary sources.")
        return
    var open_book := scene.find_child("world-open-ground-atlas", true, false) as Button
    var scale := scene.find_child("ground-directory-scale", true, false) as OptionButton
    var view := scene.find_child("ground-directory-map", true, false) as Control
    var campaign_scroll := scene.find_child("campaign-scroll", true, false) as ScrollContainer
    if open_book == null or scale == null or scale.item_count != 4 or view == null or campaign_scroll == null:
        fail("The indexed atlas has no accessible world, region, country and city scale.")
        return
    open_book.pressed.emit()
    for i in 3: await process_frame
    if directory.folded or scale.selected != 0:
        fail("Opening the ground atlas did not open the world map.")
        return
    campaign_scroll.scroll_vertical += roundi(scale.global_position.y - campaign_scroll.global_position.y) - 5
    if not await capture("atlas-world-scale"): return
    var zoom := scene.find_child("ground-directory-in", true, false) as Button
    var reset := scene.find_child("ground-directory-reset", true, false) as Button
    var search := scene.find_child("ground-directory-search", true, false) as LineEdit
    var countries := scene.find_child("ground-directory-country", true, false) as OptionButton
    if not zoom or not reset or not search or not countries or countries.item_count < 2:
        fail("Missing ground map controls."); return
    zoom.pressed.emit()
    if float(view.call("Magnification")) < 1.4:
        fail("Zoom did not update the ground map."); return
    reset.pressed.emit()
    if not is_equal_approx(float(view.call("Magnification")), 1.0):
        fail("Reset did not restore the world."); return
    var original_count := registered.item_count
    if DisplayServer.get_name() != "headless" and (int(view.call("MarkCount")) < 1 or int(view.call("MarkCount")) >= original_count):
        fail("World view did not merge nearby cities."); return
    var nearest := scene.find_child("ground-directory-nearest", true, false) as LinkButton
    if not nearest or not nearest.is_visible_in_tree() or not nearest.text.contains("Montevideo"):
        fail("The nearest indexed city to Buenos Aires must be Montevideo."); return
    var initial_source := official.uri
    if DisplayServer.get_name() != "headless":
        await click_at(nearest, nearest.size / 2)
        if initial_source == official.uri or not nearest.text.contains("Buenos Aires"):
            fail("The nearest-city link did not select a new sourced ground."); return
        await click_at(nearest, nearest.size / 2)
        if initial_source != official.uri:
            fail("The return link lost the original city."); return
    search.text = "no such place zzz"
    search.text_changed.emit(search.text)
    if registered.item_count != 0 or not official.uri.is_empty() or nearest.visible or nearest.text or int(view.call("MarkCount")) != 0:
        fail("Empty geographic search retained a stale location."); return
    search.text = ""
    search.text_changed.emit("")
    if registered.item_count != original_count:
        fail("Clearing the place filter lost grounds."); return
    scope.select(2)
    scope.item_selected.emit(2)
    await process_frame
    if registered.item_count < 1 or not official.uri.begins_with("https://"):
        fail("The ground directory lost its source or regional entries.")
        return
    registered.select(registered.item_count - 1)
    registered.item_selected.emit(registered.item_count - 1)
    var named_ground := scene.find_child("ground-directory-name", true, false) as Label
    if named_ground == null or not registered.get_item_text(registered.item_count - 1).contains(named_ground.text):
        fail("Selecting a directory row did not update the ground dossier.")
        return
    if not capture_dir.is_empty() and DisplayServer.get_name() != "headless":
        var parent := registered.get_parent()
        while parent != null and not parent is ScrollContainer:
            parent = parent.get_parent()
        var scroller := parent as ScrollContainer
        if scroller:
            var origin := directory.global_position.y - scroller.global_position.y + scroller.scroll_vertical
            scroller.scroll_vertical = int(origin)
            await process_frame
            if not await capture("verified-ground-directory"):
                return
            scroller.scroll_vertical = 0
    if scale.selected != 1:
        fail("Choosing a region did not move to regional scale.")
        return
    var selected_source := official.uri
    scale.select(3)
    scale.item_selected.emit(3)
    if official.uri != selected_source or countries.selected == 0 or nearest.visible:
        fail("Country view lost the sourced ground."); return
    for frame in 2: await process_frame
    campaign_scroll.scroll_vertical += roundi(scale.global_position.y - campaign_scroll.global_position.y) - 5
    if not await capture("atlas-country-scale"): return
    scale.select(2)
    scale.item_selected.emit(2)
    for i in 2: await process_frame
    if official.uri != selected_source or scale.selected != 2:
        fail("Zooming to the city changed the sourced venue.")
        return
    campaign_scroll.scroll_vertical += roundi(scale.global_position.y - campaign_scroll.global_position.y) - 5
    if not await capture("atlas-city-scale"): return
    if DisplayServer.get_name() != "headless":
        var neighbour: Rect2 = view.call("CityLabelBounds", 0)
        if not bool(view.call("IsLocator")) or not neighbour.has_area() or not nearest.visible:
            fail("City locator lacks a labelled nearby city."); return
        await click_at(view, neighbour.get_center())
        if not registered.is_selected(0) or official.uri == selected_source:
            fail("Selecting a printed city label did not update its dossier."); return
        view.grab_focus()
        var event := InputEventKey.new()
        event.keycode = KEY_PAGEUP
        for down in [true, false]:
            event.pressed = down
            root.push_input(event)
            await process_frame
        if official.uri != selected_source or not registered.is_selected(registered.item_count - 1):
            fail("Keyboard browsing did not wrap to the last indexed ground."); return
    scale.select(0)
    scale.item_selected.emit(0)
    if scope.selected != 0 or official.uri != selected_source:
        fail("Returning to world view lost the selected city or kept the regional filter.")
        return
    directory.folded = true
    if DisplayServer.get_name() != "headless":
        var full := scene.find_child("world-open-grounds", true, false) as Button
        var back := scene.find_child("world-back-map", true, false) as Button
        if not full or not back:
            fail("Missing full directory tab or return button."); return
        campaign_scroll.scroll_vertical = 0
        for frame in 2: await process_frame
        await click_at(full, full.size / 2)
        for frame in 4: await process_frame
        if not back.is_visible_in_tree() or official.uri != selected_source:
            fail("Full directory did not preserve the mapped selection."); return
        registered.grab_focus()
        var home := InputEventKey.new()
        home.keycode = KEY_HOME
        for down in [true, false]:
            home.pressed = down
            root.push_input(home)
            await process_frame
        if not registered.is_selected(0) or official.uri != initial_source:
            fail("Keyboard selection in the full directory lost its corresponding source."); return
        # Wait for the short page turn so the native capture includes the full controls.
        var curl := scene.find_child("paper-curl", true, false) as Control
        for frame in 90:
            if not curl or not curl.is_visible_in_tree(): break
            await process_frame
        if OS.get_cmdline_user_args().has("--qa-draw") and not await capture("atlas-ground-tab"): return
        var workspace := root.get_visible_rect().intersection(campaign_scroll.get_global_rect())
        if not workspace.encloses(nearest.get_global_rect()) or not workspace.encloses(view.get_global_rect()):
            fail("The full directory pushes the map or nearest city below the screen."); return
        await click_at(back, back.size / 2)
        for frame in 4: await process_frame
        if back.is_visible_in_tree():
            fail("Could not return from the full directory to the campaign map."); return
    var layer := scene.find_child("world-atlas-layer", true, false) as OptionButton
    var layer_record := scene.find_child("atlas-layer-records", true, false) as Control
    if layer == null or layer.item_count != 9 or layer_record == null:
        fail("The atlas did not expose its city, known-tie, competition and travel layers.")
        return
    var plot := scene.find_child("world-atlas-map", true, false) as Control
    var plus := scene.find_child("atlas-zoom-in", true, false) as Button
    var restore := scene.find_child("atlas-zoom-reset", true, false) as Button
    if not plot or not plus or not restore:
        fail("Missing playable map zoom controls."); return
    plus.pressed.emit()
    if float(plot.call("Magnification")) < 1.4:
        fail("Could not zoom into the playable map."); return
    restore.pressed.emit()
    if not is_equal_approx(float(plot.call("Magnification")), 1.0):
        fail("Playable map did not reset."); return
    for layer_index in [1, 4, 5, 6, 8, 0]:
        layer.select(layer_index)
        layer.item_selected.emit(layer_index)
        if layer_record.visible != (layer_index != 0):
            fail("The selected atlas layer did not update its city records.")
            return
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
    var container := destination.get_parent()
    while container != null and not container is ScrollContainer:
        container = container.get_parent()
    if container is ScrollContainer:
        (container as ScrollContainer).scroll_vertical = 0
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
